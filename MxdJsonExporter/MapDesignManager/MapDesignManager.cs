using ESRI.ArcGIS.ArcMapUI;
using ESRI.ArcGIS.Carto;
using ESRI.ArcGIS.Display;
using ESRI.ArcGIS.Geodatabase;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MxdJsonExporter
{
    public class MapDesignManager
    {       
        // 获取这个运行时的上下文中（其实就是每次操作的都是这个）
        private readonly MapRuntimeContext _runtime;
     
        // 后端 AI 智能体的客户端
        private readonly MapDesignerClient _aiClient;
        // 图层名→COM对象 缓存，避免每轮 ApplyJsonToMap 都全量遍历 COM 树（~750ms 开销）
        private Dictionary<string, ILayer> _layerIndexCache = null;
        private int _lastLayerCount = 0;

        // 【修改】构造函数里面接收运行时的上下文
        public MapDesignManager(MapRuntimeContext runtime, MapDesignerClient aiClient)
        {
            _runtime = runtime;

            _aiClient = aiClient;
        }

        // ！！！这个部分现在是重点
        /// <summary>
        /// 根据 layer_id (图层名) 在整个地图中寻找对应的图层 (自动钻入图层组)
        /// </summary>
        public ILayer FindLayerByName(ILayer currentLayer, string targetName)
        {
            // 1. 如果名字直接命中了，直接返回！
            if (currentLayer.Name == targetName)
            {
                return currentLayer;
            }

            // 2. 如果是图层组，递归进去找
            if (currentLayer is IGroupLayer groupLayer)
            {
                ICompositeLayer compLayer = (ICompositeLayer)groupLayer;
                for (int i = 0; i < compLayer.Count; i++)
                {
                    // 递归查找内部
                    ILayer foundLayer = FindLayerByName(compLayer.get_Layer(i), targetName);
                    if (foundLayer != null)
                    {
                        return foundLayer; // 在内部找到了，层层返回
                    }
                }
            }

            // 3. 没找到，返回 null
            return null;
        }
        /// <summary>
        /// 当 ArcMap 中图层增删时，由外部调用此方法强制下次重建缓存
        /// </summary>
        public void InvalidateLayerIndexCache()
        {
            _layerIndexCache = null;
            _lastLayerCount = 0;
        }

        //应用智能设计的样式到当前MXD上
        private string ApplyJsonToMap(IMap map, string aiResultJson)
        {
            string msg = "";
            // 日志点1：记录原始输入长度
            FileLogger.Info($"[ApplyJsonToMap] 收到JSON，长度: {aiResultJson?.Length ?? 0}");
            // 诊断D：在处理前清空 Windows 消息队列，看是否能缓解
            Application.DoEvents();
            FileLogger.Info("[诊断D] DoEvents 完成");
            if (string.IsNullOrWhiteSpace(aiResultJson) || map == null)
            {
                msg = "执行失败：AI返回结果为空或没有加载mxd！";
            }

            JObject cartoMap;
            try
            {
                cartoMap = JObject.Parse(aiResultJson);
            }
            catch (JsonReaderException ex)
            {
                Console.WriteLine($"❌ JSON解析失败: {ex.Message}");
                FileLogger.Error($"[ApplyJsonToMap] Parse Error: {ex.Message} | 预览: {aiResultJson.Substring(0, Math.Min(200, aiResultJson.Length))}");
                msg = $"❌ JSON解析失败: {ex.Message}";
                return msg;
            }

            // 安全获取 layers
            JToken layersToken = cartoMap["layers"];
            if (layersToken == null || layersToken.Type != JTokenType.Array)
            {
                FileLogger.Warn($"[ApplyJsonToMap] 'layers' 非数组，实际类型: {layersToken?.Type}, 值: {layersToken}");
                msg = $"[ApplyJsonToMap] 'layers' 非数组，实际类型: {layersToken?.Type}, 值: {layersToken}";
                return msg;
            }

            JArray layersArray = (JArray)layersToken;
            FileLogger.Info($"[ApplyJsonToMap] 共发现 {layersArray.Count} 个图层配置");

            bool mapChanged = false;
            // 预构建图层名→COM对象索引（缓存复用，避免每轮750ms COM开销）
            if (_layerIndexCache == null || _lastLayerCount != map.LayerCount)
            {
                _layerIndexCache = new Dictionary<string, ILayer>(StringComparer.OrdinalIgnoreCase);
                for (int i = 0; i < map.LayerCount; i++)
                    IndexLayerByName(_layerIndexCache, map.get_Layer(i));
                _lastLayerCount = map.LayerCount;
                FileLogger.Info($"[计时] 图层索引缓存构建完成，共 {_layerIndexCache.Count} 个图层");
            }
            var layerIndex = _layerIndexCache;

            // 在 JObject.Parse 之后，for 循环之前
            FileLogger.Info($"[计时] JSON解析完成，准备处理 {layersArray.Count} 个图层");
            var sw = System.Diagnostics.Stopwatch.StartNew();
            
            for (int idx = 0; idx < layersArray.Count; idx++)
            {
                var layerConfig = layersArray[idx];

                string layerId = $"[无ID_索引{idx}]";
                try
                {
                    layerId = layerConfig?["layer_id"]?.ToString() ?? layerId;
                }
                catch { }

                FileLogger.Info($"[ApplyJsonToMap] >>> 处理第 {idx}/{layersArray.Count} 个, ID='{layerId}', Type={layerConfig?.Type}");

                try
                {
                    // ====== 老版本写法，代替 'is not JObject configObj' ======
                    JObject configObj = layerConfig as JObject;
                    if (configObj == null)
                    {
                        FileLogger.Warn($"[ApplyJsonToMap] ⚠️ '{layerId}' 不是有效对象(Type={layerConfig?.Type})，跳过");
                        continue;
                    }
                    //ILayer targetLayer = null;
                    //for (int i = 0; i < map.LayerCount; i++)
                    //{
                    //    targetLayer = FindLayerByName(map.get_Layer(i), layerId);
                    //    if (targetLayer != null) break;
                    //}
                    ILayer targetLayer = layerIndex.TryGetValue(layerId, out var found) ? found : null;
                    // 这里要把查找图层，设置可见性，应用渲染器逻辑解耦
                    if (targetLayer != null)
                    {
                        FileLogger.Info($"[ApplyJsonToMap] 🎯 找到图层: '{layerId}' (Type: {targetLayer.GetType().Name})");

                        // 1. 【通用】安全读取并设置 visible（ILayer 均支持）
                        //JToken visToken = configObj["visible"];
                        //if (visToken != null)
                        //{
                        //    var t0 = sw.ElapsedMilliseconds;
                        //    bool isVisible = true;
                        //    if (visToken.Type == JTokenType.Boolean)
                        //        isVisible = (bool)visToken;
                        //    else if (visToken.Type == JTokenType.String)
                        //        bool.TryParse(visToken.ToString(), out isVisible);

                        //    targetLayer.Visible = isVisible;
                        //    FileLogger.Info($"[Visible] 图层 '{layerId}' 设置 Visible={isVisible}, 当前Visible={targetLayer.Visible}, 实际变更={(targetLayer.Visible != isVisible)}");
                        //    mapChanged = true; // 可见性改变也算地图变更
                        //    FileLogger.Info($"[计时] visible设置: 图层'{layerId}'; 耗时={sw.ElapsedMilliseconds - t0}ms; 累计={sw.ElapsedMilliseconds}ms");
                        //}                       
                        // 2. 【区分】根据图层类型分别处理渲染器
                        JToken visualConfig = configObj["visual"];                       
                        if (visualConfig != null)
                        {
                            if (targetLayer is IGeoFeatureLayer geoFeatureLayer)
                            {
                                // 在 ApplyRenderer.ApplyMapRenderer 调用前加
                                var oldRenderer = geoFeatureLayer.Renderer;
                                FileLogger.Info($"[Check] 图层 '{layerId}' 原有Renderer类型={oldRenderer?.GetType().Name}, 新Renderer类型={configObj["renderer"]}");
                                // 如果是categorical，原有Renderer已经是IUniqueValueRenderer，看ArcObjects内部有没有变化处理
                                // 普通要素图层（点/线/面）
                                // 这里如果是动态注记也可以进入这个判断逻辑，走另一套注记应用
                                ApplyRenderer.ApplyMapRenderer(configObj, targetLayer);
                                mapChanged = true;
                            }
                            else if (targetLayer is IAnnotationLayer annotationLayer)
                            {
                                // ✅ 直接转换 + 调用，移除所有冗余判断
                                // IAnnotationLayer 必定也是 IFeatureLayer，无需额外检查
                                ApplyRenderer.ApplyTrueAnnotationStyle((IFeatureLayer)annotationLayer, configObj);

                                mapChanged = true;
                                FileLogger.Info($"[ApplyJsonToMap] ✔️ 注记图层 '{layerId}' 样式已应用");
                            }
                            else
                            {
                                FileLogger.Warn($"[ApplyJsonToMap] ⚠️ 图层 '{layerId}' 不支持当前渲染器类型 ({targetLayer.GetType().Name})");
                            }
                        }
                    }
                    else
                    {
                        if (layerId == "basemap")
                        {
                            // 通过 GraphicsContainer.FindFrame 获取当前地图的 MapFrame
                            IGraphicsContainer gc = (IGraphicsContainer)_runtime.MxDocument.PageLayout;
                            IMapFrame mapFrame = gc.FindFrame(_runtime.MxDocument.FocusMap) as IMapFrame;
                            if (_runtime.StateManager.Hasbackground)
                            {
                                FileLogger.Info("进行背景色设置");
                                // ⭐ 硬编码底图：设置地图背景色
                                string rendererType = configObj["renderer"]?.ToString();
                                JToken visualConfig = configObj["visual"];
                                string fillColor = visualConfig["fill_color"]?.ToString();
                                
                                if (!string.IsNullOrEmpty(fillColor) && !fillColor.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
                                {                                    
                                    if (mapFrame != null)
                                    {
                                        FileLogger.Info("获取颜色，现在开始设置背景色");
                                        IRgbColor rgbColor = ApplyRenderer.ParseColor(fillColor);

                                        ISimpleFillSymbol fillSymbol = new SimpleFillSymbolClass();
                                        fillSymbol.Color = rgbColor as IColor;
                                        fillSymbol.Style = esriSimpleFillStyle.esriSFSSolid;
                                        fillSymbol.Outline = null;

                                        ISymbolBackground bg = new SymbolBackgroundClass();
                                        bg.FillSymbol = fillSymbol as IFillSymbol;

                                        mapFrame.Background = bg as IBackground;

                                        FileLogger.Info($"[ApplyJsonToMap] 🎨 数据框背景色已设置为: {fillColor}");
                                    }
                                }                                
                            }
                            else
                            {
                                FileLogger.Info("用户取消了背景色设置，背景色默认设置为白色");
                                mapFrame.Background = null;  // 恢复默认背景
                            }
                            mapChanged = true;
                            continue;
                        }
                            
                        
                        
                        FileLogger.Warn($"[ApplyJsonToMap] ⚠️ 没找到对应的图层 -> '{layerId}'");
                    }
                }
                catch (Exception ex)
                {
                    FileLogger.Error($"[ApplyJsonToMap] ❌ 处理 '{layerId}' (索引{idx}) 时崩溃: {ex.GetType().Name}: {ex.Message}");
                    FileLogger.Error($"[ApplyJsonToMap]    堆栈: {ex.StackTrace}");
                }
            }
            var proc = System.Diagnostics.Process.GetCurrentProcess();
            FileLogger.Info($"[GDI] ApplyJsonToMap 前 GDI句柄数: {proc.HandleCount}");
            // 刷新地图
            if (mapChanged)
            {
                var t1 = sw.ElapsedMilliseconds;
                _runtime.RefreshMap();
                FileLogger.Info($"[计时] RefreshMap 耗时={sw.ElapsedMilliseconds - t1}ms; 累计={sw.ElapsedMilliseconds}ms");
            }
            FileLogger.Info($"[计时] ApplyJsonToMap 总耗时={sw.ElapsedMilliseconds}ms");
            FileLogger.Info($"[GDI] RefreshMap 后 GDI句柄数: {proc.HandleCount}");
            msg = "任务执行完成！";
            return msg;
        }

        // 建立索引去查找
        private void IndexLayerByName(Dictionary<string, ILayer> index, ILayer layer)
        {
            if (layer == null) return;
            if (!string.IsNullOrEmpty(layer.Name) && !index.ContainsKey(layer.Name))
                index[layer.Name] = layer;
            if (layer is IGroupLayer groupLayer)
            {
                ICompositeLayer comp = (ICompositeLayer)groupLayer;
                for (int i = 0; i < comp.Count; i++)
                    IndexLayerByName(index, comp.get_Layer(i));
            }
        }

        // 由于现在直接传json
        public string ApplyAiResultToMapFromJson(string aiResultJson)
        {
            IMap currentMap = _runtime.MxDocument.FocusMap;
            FileLogger.Info("获取了当前地图准备应用样式；。");
            string msg = "";
            msg = ApplyJsonToMap(currentMap, aiResultJson);

            return msg;
        }

        // 一个公共的提取当前MXD并应用
        public string ApplyAiResultToMap(string aiResultFilePath)
        {
            string msg = null;
            if (File.Exists(aiResultFilePath))
            {
                string newStyleJson = File.ReadAllText(aiResultFilePath);
                // 【修改】获取当前的 Map 并传入
                if (_runtime.MxDocument != null)
                {
                    IMap currentMap = _runtime.MxDocument.FocusMap;
                    ApplyJsonToMap(currentMap, newStyleJson);
                    msg = "任务执行完成！";
                    FileLogger.Info("制图完成！新样式已生成并准备写入地图。");
                    return msg;
                }
                else
                {
                    msg = "任务执行失败：请查看原因";
                    FileLogger.Info("未能获取当前 ArcMap 文档，样式应用失败！");
                    return msg;
                    
                }
                
            }
            else
            {
                msg = "任务执行失败：请查看原因";
                FileLogger.Info("AI 接口调用完成，但未在输出目录找到结果文件，请检查后端日志！");
                return msg;               
            }
        }     

        /// <summary>
        /// 全流程启动制图 - 这里是初次开启对话要调用的
        /// </summary>
        //public async Task<string> RunFullPipelineAsync(string userPrompt)
        //{
        //    if (!Directory.Exists(_runtime.WorkspaceDir)) Directory.CreateDirectory(_runtime.WorkspaceDir);
        
        //    // 注意：因为你的 API 接收的是 output_dir，所以我们在临时目录下建个子文件夹
        //    string msg = null;

        //    try
        //    {             
        //        // ==========================================
        //        // 通过 MapDesignerClient 调用 AI 智能体！
        //        // ==========================================
        //        Console.WriteLine("[流程] 3. 正在呼叫 AI 大脑进行设计...");
        //        // ✔ 读取 JSON 内容（不是路径）
        //        string cartoJson = File.ReadAllText(
        //            _runtime.StateManager.CurrentStyleJsonPath,
        //            Encoding.UTF8
        //        );
        //        // 注意这里：传给 AI 的 json_path 是经过 Adapter 转换后的标准 JSON！
        //        // 封装请求参数
        //        FileLogger.Info($"sessionid is:{_runtime.StateManager.CurrentSessionId} ");
        //        var startRequest = new ChatStartRequest
        //        {
        //            SessionId = _runtime.StateManager.CurrentSessionId,
        //            LlmModel = "deepseek - chat",
        //            ApiKey = "sk-2ef5be252f474ac79d98dd4610f5028b",
        //            UserPrompt = userPrompt,
        //            CartoStyleJsonStr = cartoJson,
        //            LayerSemanticJsonStr = ""
        //        };

        //        // ✔ 调用 AI
        //        AiAgentResponse aiResponse = await _aiClient.StartChatAsync(startRequest);

        //        //FileLogger.Info(aiResponse.ToString());
        //        // ❌ 失败处理
        //        if (!aiResponse.Success)
        //        {
        //            string errorMsg = aiResponse.ErrorCode != 0
        //                ? aiResponse.ErrorCode.ToString()
        //                : aiResponse.Message;

        //            FileLogger.Info($"[C# Client] 开启对话失败: {errorMsg}");
        //            return errorMsg;
        //        }


        //        // ✔ 正确获取结果
        //        string respContent = aiResponse.Content;
                
        //        if (respContent == null)
        //        {
        //            FileLogger.Info("AI 返回内容为空");
        //            return "AI 返回内容为空";
        //        }

        //        _runtime.StateManager.SetCurrentStyleJson(respContent);
        //        // ✔ 这里直接应用结果（不再依赖 outputFiles）

        //        FileLogger.Info("[流程] 4. 正在写入 ArcMap...");

        //        msg = ApplyAiResultToMapFromJson(respContent);

        //        return msg;


        //    }
        //    catch (Exception ex)
        //    {
        //        MessageBox.Show($"流程中断: {ex.Message}", "发生错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        //        throw;
                
        //    }
        //}

        ///// <summary>
        ///// 测试：多轮对话 (微调样式)
        ///// </summary>
        //public async Task<string> RefineMapStyleAsync(string followUpPrompt)
        //{
        //    if (!_runtime.StateManager.IsConversationStarted)
        //        throw new InvalidOperationException("请先开启新对话！");

        //    try
        //    {
        //        Console.WriteLine("[流程] 正在发送继续对话请求...");
        //        var continueRequest = new ChatContinueRequest
        //        {
        //            SessionId = _runtime.StateManager.CurrentSessionId,
        //            ApiKey = "",
        //            UserPrompt = followUpPrompt
        //        };
                
        //        // ✔ 调用 continue API（返回 AiAgentResponse）
        //        AiAgentResponse aiResponse = await _aiClient.ContinueChatAsync(continueRequest);

        //        if (!aiResponse.Success)
        //        {
        //            return $"继续对话失败: {aiResponse.Message}";
        //        }

        //        // ✔ 获取 AI 返回的 JSON
        //        string resultJson = aiResponse.Content;

        //        if (resultJson == null)
        //        {
        //            return "AI 返回内容为空";
        //        }
        //        _runtime.StateManager.SetCurrentStyleJson(resultJson);

        //        Console.WriteLine("[流程] 正在应用更新样式到地图...");

        //        // ✔ 直接应用 JSON，不再走文件
        //        string msg = ApplyAiResultToMapFromJson(resultJson);

        //        return msg;
        //    }
        //    catch (Exception ex)
        //    {
        //        return $"继续对话异常: {ex.Message}";
        //    }
        //}

        /// <summary>
        /// 测试：重置/清空上下文
        /// </summary>
        public async Task ResetDesignSessionAsync()
        {
            // 先获取当前 session_id
            string currentSessionId = _runtime.StateManager.CurrentSessionId;

            if (string.IsNullOrWhiteSpace(currentSessionId))
            {
                Console.WriteLine("[流程] 当前不存在有效会话，无法清空。");
                return;
            }

            // 调用新的 ClearChatAsync，传入 session_id
            _aiClient.ClearChatAsync(currentSessionId, _runtime.StateManager._portUrl);         

            Console.WriteLine("[流程] 对话已清空，系统重置。");
        }

        // --- 辅助方法：调用 Python CLI ---
        // 这里风格迁移应用会在这里有函数接口
        //public string StartStyleTransfer(string image_id)
        //{

        //    try
        //    {
        //        FileLogger.Info(" 初次使用风格迁移进行设计...");
        //        // ✔ 读取 JSON 内容（不是路径）
        //        //string cartoJson = File.ReadAllText(
        //        //    _runtime.StateManager.CurrentStyleJsonPath,
        //        //    Encoding.UTF8
        //        //);
        //        // 注意这里：传给 AI 的 json_path 是经过 Adapter 转换后的标准 JSON！
        //        // 封装请求参数
        //        FileLogger.Info($"sessionid is:{_runtime.StateManager.CurrentSessionId} ");
        //        var startRequest = new StyleTransferRequest
        //        {
        //            SessionId = _runtime.StateManager.CurrentSessionId,
        //            LlmModel = "deepseek - chat",
        //            ApiKey = "sk-2ef5be252f474ac79d98dd4610f5028b",
        //            ImageId = image_id,
        //            CartoStyleJsonStr = _runtime.StateManager.CurrentStyleJson,
        //            LayerSemanticJsonStr = ""
        //        };

        //        // ✔ 调用 AI
        //        //AiAgentResponse aiResponse = _aiClient.StyleTransferStartSync(startRequest);
        //        // ✅ 核心改动：在后台线程池执行异步 HTTP，并在当前主线程同步阻塞等待结果
        //        // 这样既不会冻结 UI 消息循环（如果配合 BackgroundWorker 使用），
        //        // 又彻底避免了 await 恢复时破坏 ArcMap 渲染上下文
        //        AiAgentResponse aiResponse = Task.Run(() => _aiClient.StyleTransferStart(startRequest))
        //            .GetAwaiter()
        //            .GetResult();


        //        // ❌ 失败处理
        //        if (!aiResponse.Success)
        //        {
        //            string errorMsg = aiResponse.ErrorCode != 0
        //                ? aiResponse.ErrorCode.ToString()
        //                : aiResponse.Message;

        //            FileLogger.Info($"风格迁移失败: {errorMsg}");
        //        }


        //        //// ✔ 正确获取结果
        //        string respContent = aiResponse.Content;

        //        // 用本地文件替代（验证渲染本身不导致循环）
        //        //string respContent = File.ReadAllText(
        //        //    @"E:\Arcgis10.8\0606dist\dist\output\design_plan.json",
        //        //    Encoding.UTF8
        //        //);
        //        if (respContent == null)
        //        {
        //            FileLogger.Info("风格迁移返回内容为空");
        //        }
        //        _runtime.StateManager.SetCurrentStyleJson(respContent);

        //        // ✔ 这里直接应用结果（不再依赖 outputFiles）

        //        FileLogger.Info("[流程] 4. 正在写入 ArcMap...");

        //        string msg = ApplyAiResultToMapFromJson(respContent);
        //        return msg;
        //    }
        //    catch (Exception ex)
        //    {
        //        MessageBox.Show($"流程中断: {ex.Message}", "发生错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        //        throw;
        //    }

        //}

        //// 风格迁移继续对话接口
        //public string ContinueStyleTransfer(string image_id)
        //{
        //    try
        //    {
        //        FileLogger.Info(" 继续使用风格迁移进行设计...");
        //        FileLogger.Info($"当前的session_id为{_runtime.StateManager.CurrentSessionId}");
        //        var continueRequest = new StyleTransferContiRequest
        //        {
        //            SessionId = _runtime.StateManager.CurrentSessionId,
        //            ImageId = image_id

        //        };
        //        // ✔ 调用 AI   
        //        AiAgentResponse aiResponse = Task.Run(() => _aiClient.StyleTransferContinue(continueRequest))
        //            .GetAwaiter()
        //            .GetResult();

        //        // ❌ 失败处理
        //        if (!aiResponse.Success)
        //        {
        //            string errorMsg = aiResponse.ErrorCode != 0
        //                ? aiResponse.ErrorCode.ToString()
        //                : aiResponse.Message;

        //            FileLogger.Info($"风格迁移失败: {errorMsg}");
        //        }


        //        // ✔ 正确获取结果
        //        string respContent = aiResponse.Content;

        //        // 用本地文件替代（验证渲染本身不导致循环）
        //        //string respContent = File.ReadAllText(
        //        //    @"E:\Arcgis10.8\0606dist\dist\output\design_plan.json",
        //        //    Encoding.UTF8
        //        //);
        //        if (respContent == null)
        //        {
        //            FileLogger.Info("风格迁移返回内容为空");
        //        }
        //        _runtime.StateManager.SetCurrentStyleJson(respContent);
        //        // ✔ 这里直接应用结果（不再依赖 outputFiles）

        //        FileLogger.Info("[流程] 4. 正在写入 ArcMap...");

        //        string msg = ApplyAiResultToMapFromJson(respContent);
        //        return msg;
        //    }
        //    catch (Exception ex)
        //    {
        //        MessageBox.Show($"流程中断: {ex.Message}", "发生错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
        //        throw;
        //    }
        //}

        /// <summary>
        /// 业务方法：获取风格图库
        /// </summary>
        public async Task<StyleGalleryResponse> FetchStyleGalleryAsync(
            int page = 1,
            int pageSize = 30,
            string category = null,
            string keyword = null)
        {
            // 在这里，你可以加入任何业务逻辑，比如：
            // 1. 检查当前 Session 是否有效
            // 2. 记录日志
            // 3. 缓存处理
            return await _aiClient.GetStyleGalleryAsync(_runtime.StateManager._portUrl, page, pageSize, category, keyword);
        }

        // MapDesignManager.cs

        /// <summary>
        /// 业务方法：下载图片
        /// </summary>
        public async Task<byte[]> DownloadImageBytesAsync(string imageUrl)
        {
            return await _aiClient.DownloadImageBytesAsync(imageUrl);
        }
    }
}
