using ESRI.ArcGIS.ArcMapUI;
using ESRI.ArcGIS.Carto;
using ESRI.ArcGIS.Geodatabase;
using Newtonsoft.Json;
using Newtonsoft.Json.Linq;
using System;
using System.Diagnostics;
using System.IO;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MxdJsonExporter
{
    public class MapDesignManager
    {
        // 配置临时工作目录 (这个应该是状态管理传入）
        //private readonly MapStateManager _mapstate;
        // 获取这个运行时的上下文中（其实就是每次操作的都是这个）
        private readonly MapRuntimeContext _runtime;
     
        // 后端 AI 智能体的客户端
        private readonly MapDesignerClient _aiClient;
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
        
        //应用智能设计的样式到当前MXD上
        private void ApplyJsonToMap(IMap map, string aiResultJson)
        {
            // 日志点1：记录原始输入长度
            FileLogger.Info($"[ApplyJsonToMap] 收到JSON，长度: {aiResultJson?.Length ?? 0}");

            if (string.IsNullOrWhiteSpace(aiResultJson) || map == null) return;

            JObject cartoMap;
            try
            {
                cartoMap = JObject.Parse(aiResultJson);
            }
            catch (JsonReaderException ex)
            {
                Console.WriteLine($"❌ JSON解析失败: {ex.Message}");
                FileLogger.Error($"[ApplyJsonToMap] Parse Error: {ex.Message} | 预览: {aiResultJson.Substring(0, Math.Min(200, aiResultJson.Length))}");
                return;
            }

            // 安全获取 layers
            JToken layersToken = cartoMap["layers"];
            if (layersToken == null || layersToken.Type != JTokenType.Array)
            {
                FileLogger.Warn($"[ApplyJsonToMap] 'layers' 非数组，实际类型: {layersToken?.Type}, 值: {layersToken}");
                return;
            }

            JArray layersArray = (JArray)layersToken;
            FileLogger.Info($"[ApplyJsonToMap] 共发现 {layersArray.Count} 个图层配置");

            bool mapChanged = false;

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

                    // 找图层
                    //string type = configObj["type"].ToString();
                    //if ( type == "annotation")
                    //{
                        
                    //}
                    ILayer targetLayer = null;
                    for (int i = 0; i < map.LayerCount; i++)
                    {
                        targetLayer = FindLayerByName(map.get_Layer(i), layerId);
                        if (targetLayer != null) break;
                    }
                    // 这里要把查找图层，设置可见性，应用渲染器逻辑解耦
                    if (targetLayer != null)
                    {
                        FileLogger.Info($"[ApplyJsonToMap] 🎯 找到图层: '{layerId}' (Type: {targetLayer.GetType().Name})");

                        // 1. 【通用】安全读取并设置 visible（ILayer 均支持）
                        JToken visToken = configObj["visible"];
                        if (visToken != null)
                        {
                            bool isVisible = true;
                            if (visToken.Type == JTokenType.Boolean)
                                isVisible = (bool)visToken;
                            else if (visToken.Type == JTokenType.String)
                                bool.TryParse(visToken.ToString(), out isVisible);

                            targetLayer.Visible = isVisible;
                            mapChanged = true; // 可见性改变也算地图变更
                        }

                        // 2. 【区分】根据图层类型分别处理渲染器
                        JToken visualConfig = configObj["visual"];
                        if (visualConfig != null)
                        {
                            if (targetLayer is IGeoFeatureLayer geoFeatureLayer)
                            {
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
                        FileLogger.Warn($"[ApplyJsonToMap] ⚠️ 没找到对应的图层 -> '{layerId}'");
                    }
                }
                catch (Exception ex)
                {
                    FileLogger.Error($"[ApplyJsonToMap] ❌ 处理 '{layerId}' (索引{idx}) 时崩溃: {ex.GetType().Name}: {ex.Message}");
                    FileLogger.Error($"[ApplyJsonToMap]    堆栈: {ex.StackTrace}");
                }
            }

            // 刷新地图
            if (mapChanged)
            {
                _runtime.RefreshMap();
                Console.WriteLine("✅ 样式应用完毕，地图已重绘！");
                FileLogger.Info("[ApplyJsonToMap] ✅ 样式应用完毕，地图已重绘！");
            }
        }

        // 由于现在直接传json
        private string ApplyAiResultToMapFromJson(string aiResultJson)
        {
            IMap currentMap = _runtime.MxDocument.FocusMap;
            FileLogger.Info("获取了当前地图准备应用样式；。");
            ApplyJsonToMap(currentMap, aiResultJson);

            return "任务执行完成！";
        }

        // 一个公共的提取当前MXD并应用
        private string ApplyAiResultToMap(string aiResultFilePath)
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
        public async Task<string> RunFullPipelineAsync(string userPrompt)
        {
            if (!Directory.Exists(_runtime.WorkspaceDir)) Directory.CreateDirectory(_runtime.WorkspaceDir);
        
            // 注意：因为你的 API 接收的是 output_dir，所以我们在临时目录下建个子文件夹
            string msg = null;

            try
            {             
                // ==========================================
                // 通过 MapDesignerClient 调用 AI 智能体！
                // ==========================================
                Console.WriteLine("[流程] 3. 正在呼叫 AI 大脑进行设计...");
                // ✔ 读取 JSON 内容（不是路径）
                string cartoJson = File.ReadAllText(
                    _runtime.StateManager.CurrentStyleJsonPath,
                    Encoding.UTF8
                );
                // 注意这里：传给 AI 的 json_path 是经过 Adapter 转换后的标准 JSON！
                // 封装请求参数
                FileLogger.Info($"sessionid is:{_runtime.StateManager.CurrentSessionId} ");
                var startRequest = new ChatStartRequest
                {
                    SessionId = _runtime.StateManager.CurrentSessionId,
                    LlmModel = "deepseek - chat",
                    ApiKey = "sk-7f56a5c4cd8b4bcea95685131e8cde33",
                    UserPrompt = userPrompt,
                    CartoStyleJsonStr = cartoJson,
                    LayerSemanticJsonStr = ""
                };

                // ✔ 调用 AI
                AiAgentResponse aiResponse = await _aiClient.StartChatAsync(startRequest);

                //FileLogger.Info(aiResponse.ToString());
                // ❌ 失败处理
                if (!aiResponse.Success)
                {
                    string errorMsg = aiResponse.ErrorCode != 0
                        ? aiResponse.ErrorCode.ToString()
                        : aiResponse.Message;

                    FileLogger.Info($"[C# Client] 开启对话失败: {errorMsg}");
                    return errorMsg;
                }


                // ✔ 正确获取结果
                string respContent = aiResponse.Content;

                if (respContent == null)
                {
                    FileLogger.Info("AI 返回内容为空");
                    return "AI 返回内容为空";
                }

                // ✔ 这里直接应用结果（不再依赖 outputFiles）

                FileLogger.Info("[流程] 4. 正在写入 ArcMap...");

                msg = ApplyAiResultToMapFromJson(respContent);

                return msg;


            }
            catch (Exception ex)
            {
                MessageBox.Show($"流程中断: {ex.Message}", "发生错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                throw;
                
            }
        }

        /// <summary>
        /// 测试：多轮对话 (微调样式)
        /// </summary>
        public async Task<string> RefineMapStyleAsync(string followUpPrompt)
        {
            // 假设用户看了一下生成的地图，觉得颜色太亮了，输入了 "让所有的颜色变暗一点"
            //Console.WriteLine("[流程] 正在发送修改指令给 AI...");
            //await _aiClient.ContinueChatAsync(followUpPrompt);
            if (!_runtime.StateManager.IsConversationStarted)
                throw new InvalidOperationException("请先开启新对话！");

            try
            {
                Console.WriteLine("[流程] 正在发送继续对话请求...");
                var continueRequest = new ChatContinueRequest
                {
                    SessionId = _runtime.StateManager.CurrentSessionId,
                    ApiKey = "",
                    UserPrompt = followUpPrompt
                };
                
                // ✔ 调用 continue API（返回 AiAgentResponse）
                AiAgentResponse aiResponse = await _aiClient.ContinueChatAsync(continueRequest);

                if (!aiResponse.Success)
                {
                    return $"继续对话失败: {aiResponse.Message}";
                }

                // ✔ 获取 AI 返回的 JSON
                string resultJson = aiResponse.Content;

                if (resultJson == null)
                {
                    return "AI 返回内容为空";
                }


                Console.WriteLine("[流程] 正在应用更新样式到地图...");

                // ✔ 直接应用 JSON，不再走文件
                string msg = ApplyAiResultToMapFromJson(resultJson);

                return msg;
            }
            catch (Exception ex)
            {
                return $"继续对话异常: {ex.Message}";
            }
        }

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
            await _aiClient.ClearChatAsync(currentSessionId);         

            Console.WriteLine("[流程] 对话已清空，系统重置。");
        }

        // --- 辅助方法：调用 Python CLI ---
        // 这里风格迁移应用会在这里有函数接口
        public async Task<string> StartStyleTransfer(string image_id)
        {

            try
            {
                FileLogger.Info(" 初次使用风格迁移进行设计...");
                // ✔ 读取 JSON 内容（不是路径）
                string cartoJson = File.ReadAllText(
                    _runtime.StateManager.CurrentStyleJsonPath,
                    Encoding.UTF8
                );
                // 注意这里：传给 AI 的 json_path 是经过 Adapter 转换后的标准 JSON！
                // 封装请求参数
                FileLogger.Info($"sessionid is:{_runtime.StateManager.CurrentSessionId} ");
                var startRequest = new StyleTransferRequest
                {
                    SessionId = _runtime.StateManager.CurrentSessionId,
                    LlmModel = "deepseek - chat",
                    ApiKey = "sk-7f56a5c4cd8b4bcea95685131e8cde33",
                    ImageId = image_id,
                    CartoStyleJsonStr = cartoJson,
                    LayerSemanticJsonStr = ""
                };

                // ✔ 调用 AI
                AiAgentResponse aiResponse = await _aiClient.StyleTransferStart(startRequest);
                // ❌ 失败处理
                if (!aiResponse.Success)
                {
                    string errorMsg = aiResponse.ErrorCode != 0
                        ? aiResponse.ErrorCode.ToString()
                        : aiResponse.Message;

                    FileLogger.Info($"风格迁移失败: {errorMsg}");                  
                }


                // ✔ 正确获取结果
                string respContent = aiResponse.Content;

                if (respContent == null)
                {
                    FileLogger.Info("风格迁移返回内容为空");
                }

                // ✔ 这里直接应用结果（不再依赖 outputFiles）

                FileLogger.Info("[流程] 4. 正在写入 ArcMap...");

                string msg = ApplyAiResultToMapFromJson(respContent);
                return msg;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"流程中断: {ex.Message}", "发生错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                throw;
            }

        }

        // 风格迁移继续对话接口
        public async Task<string> ContinueStyleTransfer(string image_id)
        {
            try
            {
                FileLogger.Info(" 继续使用风格迁移进行设计...");
                FileLogger.Info($"当前的session_id为{_runtime.StateManager.CurrentSessionId}");
                var continueRequest = new StyleTransferContiRequest
                {
                    SessionId = _runtime.StateManager.CurrentSessionId,
                    ImageId = image_id

                };
                // ✔ 调用 AI   
                AiAgentResponse aiResponse = await _aiClient.StyleTransferContinue(continueRequest);
             
                // ❌ 失败处理
                if (!aiResponse.Success)
                {
                    string errorMsg = aiResponse.ErrorCode != 0
                        ? aiResponse.ErrorCode.ToString()
                        : aiResponse.Message;

                    FileLogger.Info($"风格迁移失败: {errorMsg}");
                }


                // ✔ 正确获取结果
                string respContent = aiResponse.Content;

                if (respContent == null)
                {
                    FileLogger.Info("风格迁移返回内容为空");
                }

                // ✔ 这里直接应用结果（不再依赖 outputFiles）

                FileLogger.Info("[流程] 4. 正在写入 ArcMap...");

                string msg = ApplyAiResultToMapFromJson(respContent);
                return msg;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"流程中断: {ex.Message}", "发生错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
                throw;
            }
        }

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
            return await _aiClient.GetStyleGalleryAsync(page, pageSize, category, keyword);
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
