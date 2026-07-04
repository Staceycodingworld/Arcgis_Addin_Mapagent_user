using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using Newtonsoft.Json.Linq;
using Newtonsoft;
using ESRI.ArcGIS.ArcMapUI;
using ESRI.ArcGIS.Carto;
using ESRI.ArcGIS.Display;
using ESRI.ArcGIS.Geodatabase;

namespace MxdJsonExporter
{
    class ApplyRenderer
    {
        // 构建点符号的样式具体的
        /// <summary>
        /// 构建点符号 (MarkerSymbol)，专为你最新的 JSON 字段设计
        /// </summary>
        private static ISymbol BuildPointSymbol(JToken config)
        {
            ISimpleMarkerSymbol markerSymbol = new SimpleMarkerSymbolClass();
            markerSymbol.Style = esriSimpleMarkerStyle.esriSMSCircle;

            // 1. 设置颜色
            // 优先找 icon_color，为了兼容性也保留对 color 的查找
            string colorHex = config["icon_color"]?.ToString() ?? config["color"]?.ToString();
            if (!string.IsNullOrEmpty(colorHex))
            {
                markerSymbol.Color = ParseColor(colorHex);
            }

            // 2. 设置大小
            // 优先找 icon_size，兼容 size
            if (config["icon_size"] != null)
            {
                markerSymbol.Size = (double)config["icon_size"];
            }
            else if (config["size"] != null)
            {
                markerSymbol.Size = (double)config["size"];
            }

            // 去掉丑陋的默认黑边
            markerSymbol.Outline = false;

            return (ISymbol)markerSymbol;
        }

        /// <summary>
        /// 工具方法：HEX 转 RGB
        /// </summary>
        public static IRgbColor ParseColor(string colorStr)
        {
            IRgbColor rgbColor = new RgbColorClass();
            if (string.IsNullOrEmpty(colorStr)) return rgbColor;

            // 去除首尾空格，防止格式判断出错
            colorStr = colorStr.Trim();

            try
            {
                // 情况一：处理十六进制 HEX 格式 (例如 "#000000")
                if (colorStr.StartsWith("#"))
                {
                    string hex = colorStr.Substring(1);
                    if (hex.Length == 6)
                    {
                        rgbColor.Red = Convert.ToInt32(hex.Substring(0, 2), 16);
                        rgbColor.Green = Convert.ToInt32(hex.Substring(2, 2), 16);
                        rgbColor.Blue = Convert.ToInt32(hex.Substring(4, 2), 16);
                    }
                }
                // 情况二：处理 RGB 字符串格式 (例如 "RGB(0,0,0)" 或 "rgb(255, 128, 0)")
                else if (colorStr.StartsWith("RGB(", StringComparison.OrdinalIgnoreCase))
                {
                    // 提取括号内的内容 "0,0,0"
                    int start = colorStr.IndexOf('(');
                    int end = colorStr.IndexOf(')');
                    if (start > -1 && end > start)
                    {
                        string[] rgbValues = colorStr.Substring(start + 1, end - start - 1).Split(',');
                        if (rgbValues.Length >= 3)
                        {
                            // 依次解析 R、G、B 三个数值
                            rgbColor.Red = Convert.ToInt32(rgbValues[0].Trim());
                            rgbColor.Green = Convert.ToInt32(rgbValues[1].Trim());
                            rgbColor.Blue = Convert.ToInt32(rgbValues[2].Trim());
                        }
                    }
                }
                else if (colorStr.StartsWith("C:", StringComparison.OrdinalIgnoreCase))
                {
                    int c = 0;
                    int m = 0;
                    int y = 0;
                    int k = 0;

                    string[] parts = colorStr.Split(new char[] { ' ' }, StringSplitOptions.RemoveEmptyEntries);

                    foreach (string part in parts)
                    {
                        string[] kv = part.Split(':');
                        if (kv.Length != 2)
                            continue;

                        string key = kv[0].Trim().ToUpper();
                        int value;

                        if (!int.TryParse(kv[1].Trim(), out value))
                            continue;

                        switch (key)
                        {
                            case "C":
                                c = value;
                                break;
                            case "M":
                                m = value;
                                break;
                            case "Y":
                                y = value;
                                break;
                            case "K":
                                k = value;
                                break;
                        }
                    }

                    double cd = c / 100.0;
                    double md = m / 100.0;
                    double yd = y / 100.0;
                    double kd = k / 100.0;

                    rgbColor.Red = (int)Math.Round(255 * (1 - cd) * (1 - kd));
                    rgbColor.Green = (int)Math.Round(255 * (1 - md) * (1 - kd));
                    rgbColor.Blue = (int)Math.Round(255 * (1 - yd) * (1 - kd));
                }
            }
            catch (Exception ex)
            {
                Console.WriteLine($"颜色解析失败: {colorStr}, 错误: {ex.Message}");
                // 实际开发中建议加上日志记录，比如：Console.WriteLine($"颜色解析失败: {colorStr}, 错误: {ex.Message}");
                // 解析失败时返回默认黑色，避免程序崩溃
            }

            return rgbColor;
        }

        // 点的renderer
        private static void ApplyPointStyle(JToken visualConfig, ILayer layer, string type)
        {
            if (!(layer is IGeoFeatureLayer geoLayer)) return;
            // 1. 简单渲染器 (所有点共享同一个样式)
            if (type == "simple")
            {
                ISymbol symbol = BuildPointSymbol(visualConfig);
                if (symbol != null)
                {
                    //if (geoLayer.Renderer is ISimpleRenderer existingRenderer)
                    //{
                    //    FileLogger.Info($"[Renderer] 替换符号: 旧Symbol Type={existingRenderer.Symbol?.GetType().Name}, 新Symbol Type={symbol?.GetType().Name}");
                    //    // ✅ 重用同一个 Renderer COM 对象，只换符号
                    //    existingRenderer.Symbol = symbol;
                    //}
                    //else
                    //{
                    //    // 首次才创建
                    //    ISimpleRenderer simpleRenderer = new SimpleRendererClass();
                    //    simpleRenderer.Symbol = symbol;
                    //    geoLayer.Renderer = (IFeatureRenderer)simpleRenderer;
                    //}
                    // 每次都重建renderer
                    // 每次都创建新的 COM 对象（避免 Symbology 属性页缓存冲突）
                    ISimpleRenderer simpleRenderer = new SimpleRendererClass();
                    simpleRenderer.Symbol = symbol;
                    geoLayer.Renderer = (IFeatureRenderer)simpleRenderer;
                }
            }
            // 2. 唯一值分类渲染器 (根据字段值显示不同样式)
            else if (type == "categorical")
            {
                // 获取用于分类的字段名
                string fieldName = visualConfig["by_field"]?.ToString();
                if (string.IsNullOrEmpty(fieldName)) return;

                // ========== 新增：从旧渲染器中提取 Value->Label 映射 ==========
                Dictionary<string, string> existingLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (geoLayer.Renderer is IUniqueValueRenderer oldUvRenderer)
                {
                    try
                    {
                        int count = oldUvRenderer.ValueCount;
                        for (int i = 0; i < count; i++)
                        {
                            string val = oldUvRenderer.get_Value(i);
                            string lbl = oldUvRenderer.get_Label(val);
                            if (!string.IsNullOrEmpty(val) && !existingLabels.ContainsKey(val))
                            {
                                existingLabels[val] = lbl ?? val;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        FileLogger.Warn($"[ApplyLineStyle] 读取旧渲染器Label失败: {ex.Message}");
                    }
                }

                IUniqueValueRenderer uvRenderer = new UniqueValueRendererClass();
                uvRenderer.FieldCount = 1;
                uvRenderer.set_Field(0, fieldName);
                uvRenderer.UseDefaultSymbol = false;

                // 处理分类配置 (stops)--根据每个stops中的value数量来识别
                JArray stops = visualConfig["stops"] as JArray;
                if (stops != null)
                {
                    foreach (var stop in stops)
                    {
                        JArray valueArray = stop["value"] as JArray;
                        if (valueArray == null || valueArray.Count == 0) continue;

                        // 构建线符号 (包含单一线和复合线的处理)
                        ISymbol symbol = BuildPointSymbol(stop);

                        if (symbol != null)
                        {

                            // 收集所有值和对应的旧标签
                            List<string> vals = new List<string>();
                            foreach (var vToken in valueArray) vals.Add(vToken.ToString());

                            // 【关键步骤 A】取第一个值作为“主值”，构建合并后的 Label
                            string mainValue = vals[0];
                            string combinedLabel;
                            if (existingLabels.TryGetValue(mainValue, out string savedLbl) && !string.IsNullOrEmpty(savedLbl))
                            {
                                // 旧渲染器已经存了合并后的 Label，直接用！
                                combinedLabel = savedLbl;
                            }
                            else
                            {
                                // 兜底：如果主值没有旧 Label，才尝试拼接（通常不会走到这里）
                                combinedLabel = string.Join("; ", vals);
                            }

                            // 添加主值并显式设置合并后的 Label
                            //uvRenderer.AddValue(mainValue, combinedLabel, symbol);
                            // 1. 添加主值（Label 留空，避免污染 Heading）
                            uvRenderer.AddValue(mainValue, "", symbol);
                            // 2. 设置主值的 Label（这才是图例中显示的文本）
                            uvRenderer.set_Label(mainValue, combinedLabel);

                            // 【关键步骤 B】将其余值作为“引用值”指向主值
                            for (int i = 1; i < vals.Count; i++)
                            {
                                uvRenderer.AddReferenceValue(vals[i], mainValue);
                                // ⚠️ 绝对不要在这里调用 set_Label(vals[i], ...)！
                            }
                        }
                        // 【必须】清除 Heading（在所有 AddValue 之后！）
                        if (uvRenderer is ILegendInfo li && li.LegendGroupCount > 0)
                        {
                            var lg = li.get_LegendGroup(0);
                            if (lg != null) lg.Heading = ""; // 这行是解决你截图问题的关键！
                        }
                    }
                }


                // 处理默认符号（同样保留旧默认标签）
                JToken defaultToken = visualConfig["default"];
                if (defaultToken != null && defaultToken.Type != JTokenType.Null)
                {
                    ISymbol defaultSymbol = BuildPointSymbol(defaultToken);
                    if (defaultSymbol != null)
                    {
                        uvRenderer.DefaultSymbol = defaultSymbol;
                        uvRenderer.UseDefaultSymbol = true;

                        if (geoLayer.Renderer is IUniqueValueRenderer oldDefRenderer
                            && !string.IsNullOrEmpty(oldDefRenderer.DefaultLabel))
                        {
                            uvRenderer.DefaultLabel = oldDefRenderer.DefaultLabel;
                        }
                    }
                }
                geoLayer.Renderer = (IFeatureRenderer)uvRenderer;
            }

        }


        /// 构造简单的线符号
        /// 【有补充】
        private static ILineSymbol CreateLineSymbol(JToken config)
        {
            if (config == null) return null;

            // 注意：必须使用制图线符号，才能支持 Cap, Join 和 DashArray
            ICartographicLineSymbol cartoLine = new CartographicLineSymbolClass();

            // 1. 解析颜色 (支持 HEX 和 RGB格式)
            string colorStr = config["line_color"]?.ToString();
            if (!string.IsNullOrEmpty(colorStr))
            {
                cartoLine.Color = ParseColor(colorStr);
            }

            // 2. 解析线宽
            if (config["line_width"] != null)
            {
                cartoLine.Width = (double)config["line_width"];
            }

            // 3. 解析端点样式 (Line Cap)
            string capStr = config["line_cap"]?.ToString()?.ToLower();
            if (!string.IsNullOrEmpty(capStr))
            {
                switch (capStr)
                {
                    case "round": cartoLine.Cap = esriLineCapStyle.esriLCSRound; break;
                    case "square": cartoLine.Cap = esriLineCapStyle.esriLCSSquare; break;
                    case "butt": default: cartoLine.Cap = esriLineCapStyle.esriLCSButt; break;
                }
            }

            // 4. 解析拐角样式 (Line Join)
            string joinStr = config["line_join"]?.ToString()?.ToLower();
            if (!string.IsNullOrEmpty(joinStr))
            {
                switch (joinStr)
                {
                    case "round": cartoLine.Join = esriLineJoinStyle.esriLJSRound; break;
                    case "bevel": cartoLine.Join = esriLineJoinStyle.esriLJSBevel; break;
                    case "miter": default: cartoLine.Join = esriLineJoinStyle.esriLJSMitre; break;
                }
            }

            // 5. 解析虚线模板 (Line DashArray)
            JArray dashArrayToken = config["line_dasharray"] as JArray;
            if (dashArrayToken != null && dashArrayToken.Count > 0)
            {
                // 创建一个全新的 Template 对象
                ITemplate template = new TemplateClass();

                // Template 的设置是成对的，比如 [5, 2] 代表 (线长5，空白2)
                // 遍历前端传来的 dashArray 数组
                for (int i = 0; i < dashArrayToken.Count - 1; i += 2)
                {
                    double mark = (double)dashArrayToken[i];     // 实线部分
                    double gap = (double)dashArrayToken[i + 1];  // 空白部分
                    template.AddPatternElement(mark, gap);
                }

                // 把组装好的模板挂载到线属性上
                if (cartoLine is ILineProperties lineProps)
                {
                    lineProps.Template = template;
                }
            }

            return cartoLine as ILineSymbol;
        }

        /// <summary>
        /// 构建线符号 (包含单一线和复合线的逻辑)----目前只有线有composite复合
        /// </summary>
        private static ISymbol BuildLineSymbol(JToken config)
        {
            if (config == null) return null;

            // 如果包含 sub_layers，则是复合线符号 (MultiLayerLineSymbol)
            JArray subLayers = config["sub_layers"] as JArray;
            if (subLayers != null && subLayers.Count > 0)
            {
                IMultiLayerLineSymbol multiLineSymbol = new MultiLayerLineSymbolClass();
                // BuildLineSymbol 中，发现 sub_layers 时
                FileLogger.Info($"[MultiLine] 创建复合线符号，sub_layer数={subLayers.Count}");
                // 【重要】顺序要反序添加
                for (int i = subLayers.Count - 1; i >= 0; i--)
                {
                    var subLayerToken = subLayers[i];
                    ILineSymbol simpleLine = CreateLineSymbol(subLayerToken);
                    if (simpleLine != null)
                    {
                        multiLineSymbol.AddLayer(simpleLine);
                    }
                }

                return (ISymbol)multiLineSymbol;
            }
            // 否则是单一线符号 (SimpleLineSymbol)
            else
            {
                return (ISymbol)CreateLineSymbol(config);
            }
        }

        //线的renderer
        private static void ApplyLineStyle(JToken visualConfig, ILayer layer, string type)
        {
            if (!(layer is IGeoFeatureLayer geoLayer)) return;

            // 1. 简单渲染器 (Simple)
            if (type.Equals("simple", StringComparison.OrdinalIgnoreCase))
            {
                ISymbol symbol = BuildLineSymbol(visualConfig);
                if (symbol != null)
                {
                    //if (geoLayer.Renderer is ISimpleRenderer existingRenderer)
                    //{
                    //    FileLogger.Info($"[Renderer] 替换符号: 旧Symbol Type={existingRenderer.Symbol?.GetType().Name}, 新Symbol Type={symbol?.GetType().Name}");
                    //    // ✅ 重用同一个 Renderer COM 对象，只换符号
                    //    existingRenderer.Symbol = symbol;
                    //}
                    //else
                    //{
                    //    // 首次才创建
                    //    ISimpleRenderer simpleRenderer = new SimpleRendererClass();
                    //    simpleRenderer.Symbol = symbol;
                    //    geoLayer.Renderer = (IFeatureRenderer)simpleRenderer;
                    //}
                    // 每次都创建新的 COM 对象（避免 Symbology 属性页缓存冲突）
                    ISimpleRenderer simpleRenderer = new SimpleRendererClass();
                    simpleRenderer.Symbol = symbol;
                    geoLayer.Renderer = (IFeatureRenderer)simpleRenderer;
                }
            }
            // 2. 唯一值分类渲染器 (Categorical)
            else if (type.Equals("categorical", StringComparison.OrdinalIgnoreCase))
            {
                string fieldName = visualConfig["by_field"]?.ToString();
                if (string.IsNullOrEmpty(fieldName)) return;

                // ========== 新增：从旧渲染器中提取 Value->Label 映射 ==========
                Dictionary<string, string> existingLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (geoLayer.Renderer is IUniqueValueRenderer oldUvRenderer)
                {
                    try
                    {
                        int count = oldUvRenderer.ValueCount;
                        for (int i = 0; i < count; i++)
                        {
                            string val = oldUvRenderer.get_Value(i);
                            string lbl = oldUvRenderer.get_Label(val);
                            if (!string.IsNullOrEmpty(val) && !existingLabels.ContainsKey(val))
                            {
                                existingLabels[val] = lbl ?? val;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        FileLogger.Warn($"[ApplyLineStyle] 读取旧渲染器Label失败: {ex.Message}");
                    }
                }

                IUniqueValueRenderer uvRenderer = new UniqueValueRendererClass();
                uvRenderer.FieldCount = 1;
                uvRenderer.set_Field(0, fieldName);
                uvRenderer.UseDefaultSymbol = false;

                // 处理分类配置 (stops)--根据每个stops中的value数量来识别
                JArray stops = visualConfig["stops"] as JArray;
                if (stops != null)
                {
                    foreach (var stop in stops)
                    {
                        JArray valueArray = stop["value"] as JArray;
                        if (valueArray == null || valueArray.Count == 0) continue;

                        // 构建线符号 (包含单一线和复合线的处理)
                        ISymbol symbol = BuildLineSymbol(stop);

                        if (symbol != null)
                        {
                            
                            // 收集所有值和对应的旧标签
                            List<string> vals = new List<string>();
                            foreach (var vToken in valueArray) vals.Add(vToken.ToString());

                            // 【关键步骤 A】取第一个值作为“主值”，构建合并后的 Label
                            string mainValue = vals[0];
                            string combinedLabel;
                            if (existingLabels.TryGetValue(mainValue, out string savedLbl) && !string.IsNullOrEmpty(savedLbl))
                            {
                                // 旧渲染器已经存了合并后的 Label，直接用！
                                combinedLabel = savedLbl;
                            }
                            else
                            {
                                // 兜底：如果主值没有旧 Label，才尝试拼接（通常不会走到这里）
                                combinedLabel = string.Join("; ", vals);
                            }

                            // 添加主值并显式设置合并后的 Label
                            //uvRenderer.AddValue(mainValue, combinedLabel, symbol);
                            // 1. 添加主值（Label 留空，避免污染 Heading）
                            uvRenderer.AddValue(mainValue, "", symbol);
                            // 2. 设置主值的 Label（这才是图例中显示的文本）
                            uvRenderer.set_Label(mainValue, combinedLabel);

                            // 【关键步骤 B】将其余值作为“引用值”指向主值
                            for (int i = 1; i < vals.Count; i++)
                            {
                                uvRenderer.AddReferenceValue(vals[i], mainValue);
                                // ⚠️ 绝对不要在这里调用 set_Label(vals[i], ...)！
                            }
                        }
                        // 【必须】清除 Heading（在所有 AddValue 之后！）
                        if (uvRenderer is ILegendInfo li && li.LegendGroupCount > 0)
                        {
                            var lg = li.get_LegendGroup(0);
                            if (lg != null) lg.Heading = ""; // 这行是解决你截图问题的关键！
                        }
                    }
                }

                // 处理默认符号 (default)

                JToken defaultToken = visualConfig["default"];
                if (defaultToken != null && defaultToken.Type != JTokenType.Null)
                {
                    ISymbol defaultSymbol = BuildLineSymbol(defaultToken);
                    if (defaultSymbol != null)
                    {
                        uvRenderer.DefaultSymbol = defaultSymbol;
                        uvRenderer.UseDefaultSymbol = true;

                        // 尝试保留旧的默认标签
                        if (geoLayer.Renderer is IUniqueValueRenderer oldDefRenderer
                            && !string.IsNullOrEmpty(oldDefRenderer.DefaultLabel))
                        {
                            uvRenderer.DefaultLabel = oldDefRenderer.DefaultLabel;
                        }
                    }
                }

                geoLayer.Renderer = (IFeatureRenderer)uvRenderer;
            }

        }


        /// <summary>
        /// 创建面符号
        /// </summary>
        /// <param name="visualConfig"></param>
        /// <param name="layer"></param>
        /// <param name="type"></param>
        private static ISymbol BuildPolygonSymbol(JToken config)
        {
            if (config == null) return null;

            ISimpleFillSymbol fillSymbol = new SimpleFillSymbolClass();
            fillSymbol.Style = esriSimpleFillStyle.esriSFSSolid;

            // 1. 解析填充颜色
            string fillColorStr = config["fill_color"]?.ToString();
            if (!string.IsNullOrEmpty(fillColorStr) && !fillColorStr.Equals("Unknown", StringComparison.OrdinalIgnoreCase))
            {
                fillSymbol.Color = ParseColor(fillColorStr);
            }
            else
            {
                // 如果填充颜色是 Unknown，可以设置为透明 (Hollow)
                fillSymbol.Style = esriSimpleFillStyle.esriSFSHollow;
            }

            // 2. 解析外边框
            string outlineColorStr = config["fill_outline_color"]?.ToString();
            double outlineWidth = config["fill_outline_width"] != null ? (double)config["fill_outline_width"] : 0;

            if (!string.IsNullOrEmpty(outlineColorStr) && !outlineColorStr.Equals("Unknown", StringComparison.OrdinalIgnoreCase) && outlineWidth > 0)
            {
                ISimpleLineSymbol outlineSymbol = new SimpleLineSymbolClass();
                outlineSymbol.Style = esriSimpleLineStyle.esriSLSSolid;
                outlineSymbol.Color = ParseColor(outlineColorStr);
                outlineSymbol.Width = outlineWidth;

                fillSymbol.Outline = outlineSymbol;
            }
            else
            {
                // 如果是 Unknown 或者线宽为 0，去掉边框
                fillSymbol.Outline = null;
            }

            return (ISymbol)fillSymbol;
        }

        // 面的Renderer
        private static void ApplyPolygonStyle(JToken visualConfig, ILayer layer, string type)
        {
            if (!(layer is IGeoFeatureLayer geoLayer)) return;

            // 1. 简单渲染器 (Simple)
            if (type.Equals("simple", StringComparison.OrdinalIgnoreCase))
            {
                ISymbol symbol = BuildPolygonSymbol(visualConfig);
                if (symbol != null)
                {
                    //if (geoLayer.Renderer is ISimpleRenderer existingRenderer)
                    //{
                    //    // ✅ 重用同一个 Renderer COM 对象，只换符号
                    //    FileLogger.Info($"[Renderer] 替换符号: 旧Symbol Type={existingRenderer.Symbol?.GetType().Name}, 新Symbol Type={symbol?.GetType().Name}");
                    //    existingRenderer.Symbol = symbol;
                    //}
                    //else
                    //{
                    //    // 首次才创建
                    //    ISimpleRenderer simpleRenderer = new SimpleRendererClass();
                    //    simpleRenderer.Symbol = symbol;
                    //    geoLayer.Renderer = (IFeatureRenderer)simpleRenderer;
                    //}
                    // 每次都创建新的 COM 对象（避免 Symbology 属性页缓存冲突）
                    ISimpleRenderer simpleRenderer = new SimpleRendererClass();
                    simpleRenderer.Symbol = symbol;
                    geoLayer.Renderer = (IFeatureRenderer)simpleRenderer;
                }
            }
            // 2. 唯一值分类渲染器 (Categorical)
            else if (type.Equals("categorical", StringComparison.OrdinalIgnoreCase))
            {
                string fieldName = visualConfig["by_field"]?.ToString();
                if (string.IsNullOrEmpty(fieldName)) return;

                // ========== 新增：从旧渲染器中提取 Value->Label 映射 ==========
                Dictionary<string, string> existingLabels = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                if (geoLayer.Renderer is IUniqueValueRenderer oldUvRenderer)
                {
                    try
                    {
                        int count = oldUvRenderer.ValueCount;
                        for (int i = 0; i < count; i++)
                        {
                            string val = oldUvRenderer.get_Value(i);
                            string lbl = oldUvRenderer.get_Label(val);
                            if (!string.IsNullOrEmpty(val) && !existingLabels.ContainsKey(val))
                            {
                                existingLabels[val] = lbl ?? val;
                            }
                        }
                    }
                    catch (Exception ex)
                    {
                        FileLogger.Warn($"[ApplyLineStyle] 读取旧渲染器Label失败: {ex.Message}");
                    }
                }

                IUniqueValueRenderer uvRenderer = new UniqueValueRendererClass();
                uvRenderer.FieldCount = 1;
                uvRenderer.set_Field(0, fieldName);
                uvRenderer.UseDefaultSymbol = false;

                // 处理分类配置 (stops)--根据每个stops中的value数量来识别
                JArray stops = visualConfig["stops"] as JArray;
                if (stops != null)
                {
                    foreach (var stop in stops)
                    {
                        JArray valueArray = stop["value"] as JArray;
                        if (valueArray == null || valueArray.Count == 0) continue;

                        // 构建线符号 (包含单一线和复合线的处理)
                        ISymbol symbol = BuildPolygonSymbol(stop);

                        if (symbol != null)
                        {

                            // 收集所有值和对应的旧标签
                            List<string> vals = new List<string>();
                            foreach (var vToken in valueArray) vals.Add(vToken.ToString());

                            // 【关键步骤 A】取第一个值作为“主值”，构建合并后的 Label
                            string mainValue = vals[0];
                            string combinedLabel;
                            if (existingLabels.TryGetValue(mainValue, out string savedLbl) && !string.IsNullOrEmpty(savedLbl))
                            {
                                // 旧渲染器已经存了合并后的 Label，直接用！
                                combinedLabel = savedLbl;
                            }
                            else
                            {
                                // 兜底：如果主值没有旧 Label，才尝试拼接（通常不会走到这里）
                                combinedLabel = string.Join("; ", vals);
                            }

                            // 添加主值并显式设置合并后的 Label
                            //uvRenderer.AddValue(mainValue, combinedLabel, symbol);
                            // 1. 添加主值（Label 留空，避免污染 Heading）
                            uvRenderer.AddValue(mainValue, "", symbol);
                            // 2. 设置主值的 Label（这才是图例中显示的文本）
                            uvRenderer.set_Label(mainValue, combinedLabel);

                            // 【关键步骤 B】将其余值作为“引用值”指向主值
                            for (int i = 1; i < vals.Count; i++)
                            {
                                uvRenderer.AddReferenceValue(vals[i], mainValue);
                                // ⚠️ 绝对不要在这里调用 set_Label(vals[i], ...)！
                            }
                        }
                        // 【必须】清除 Heading（在所有 AddValue 之后！）
                        if (uvRenderer is ILegendInfo li && li.LegendGroupCount > 0)
                        {
                            var lg = li.get_LegendGroup(0);
                            if (lg != null) lg.Heading = ""; // 这行是解决你截图问题的关键！
                        }
                    }
                }

                // 处理默认符号 (default)
                JToken defaultToken = visualConfig["default"];
                if (defaultToken != null && defaultToken.Type != JTokenType.Null)
                {
                    ISymbol defaultSymbol = BuildPolygonSymbol(defaultToken);
                    if (defaultSymbol != null)
                    {
                        uvRenderer.DefaultSymbol = defaultSymbol;
                        uvRenderer.UseDefaultSymbol = true;
                        // 尝试保留旧的默认标签
                        if (geoLayer.Renderer is IUniqueValueRenderer oldDefRenderer
                            && !string.IsNullOrEmpty(oldDefRenderer.DefaultLabel))
                        {
                            uvRenderer.DefaultLabel = oldDefRenderer.DefaultLabel;
                        }
                    }
                }

                geoLayer.Renderer = (IFeatureRenderer)uvRenderer;
            }
        }

        // 创建注记符号
        private static ITextSymbol BuildTextSymbol(JToken config)
        {
            if (config == null) return null;
            ITextSymbol textSymbol = new TextSymbolClass();

            // 1. 解析文字颜色
            string colorStr = config["text_color"]?.ToString();
            if (!string.IsNullOrEmpty(colorStr))
            {
                textSymbol.Color = ParseColor(colorStr); // 假设你已有 ParseColor 方法
            }

            // 2. 解析文字大小
            if (config["text_size"] != null)
            {
                textSymbol.Size = (double)config["text_size"];
            }

            // 3. 解析字体名称
            string fontName = config["text_font"]?.ToString();
            if (!string.IsNullOrEmpty(fontName))
            {
                // ArcObjects 中必须使用 stdole.StdFontClass 来设置字体
                stdole.IFontDisp font = new stdole.StdFontClass() as stdole.IFontDisp;
                font.Name = fontName;
                textSymbol.Font = font;
            }

            // 4. 解析对齐方式 (text_anchor)
            string anchor = config["text_anchor"]?.ToString();
            if (!string.IsNullOrEmpty(anchor))
            {
                switch (anchor)
                {
                    case "esriTHALeft":
                        textSymbol.HorizontalAlignment = esriTextHorizontalAlignment.esriTHALeft;
                        break;
                    case "esriTHARight":
                        textSymbol.HorizontalAlignment = esriTextHorizontalAlignment.esriTHARight;
                        break;
                    case "esriTHACenter":
                    default:
                        textSymbol.HorizontalAlignment = esriTextHorizontalAlignment.esriTHACenter;
                        break;
                }
            }

            return textSymbol;
        }
        // 动态标注的注记的Renderer（普通类型图层上标注注记0
        private static void ApplyAnnotationStyle(JToken visualConfig, ILayer layer, string type)
        {
            // 只有 IGeoFeatureLayer 才支持高级标注功能
            FileLogger.Info("应用注记样式");

            // ✅ 修复：显式排除注记图层，防止误入
            if (layer is IAnnotationLayer)
            {
                FileLogger.Warn("⚠️ ApplyAnnotationStyle 收到注记图层，此方法仅适用于普通要素图层的动态标注，已跳过");
                return;
            }

            IGeoFeatureLayer geoLayer = layer as IGeoFeatureLayer;
            if (geoLayer == null || visualConfig == null) return;

            // 获取图层默认的展示字段，作为智能兜底
            string defaultDisplayField = ((IFeatureLayer)geoLayer).DisplayField;
            if (string.IsNullOrEmpty(defaultDisplayField))
            {
                defaultDisplayField = "NAME"; // 最后的最后才用写死的 NAME
            }

            // 1. 开启图层标注
            geoLayer.DisplayAnnotation = true;

            // 2. 获取图层的标注属性集合，并清空旧的标注类
            IAnnotateLayerPropertiesCollection annoPropsCollection = geoLayer.AnnotationProperties;
            annoPropsCollection.Clear();

            string renderType = visualConfig["type"]?.ToString() ?? "simple"; // 默认按 simple 处理
            string byField = visualConfig["by_field"]?.ToString(); // 分类字段，如 "NAME"
            JArray stops = visualConfig["stops"] as JArray;

            // 3.情况 A：简单统一标注 (Simple Renderer)
            // ==========================================
            if (renderType == "simple")
            {
                // 检查当前样式是否可见
                bool isVisible = visualConfig["visible"] == null || (bool)visualConfig["visible"];

                // 创建标注引擎
                ILabelEngineLayerProperties labelEngine = new LabelEngineLayerPropertiesClass();
                IAnnotateLayerProperties annoProps = labelEngine as IAnnotateLayerProperties;

                // 【解决蒸发问题】：必须把它赋值给引擎的 DisplayAnnotation
                annoProps.DisplayAnnotation = isVisible;

                // A1. 设置显示的文字字段 (优先找 text_field，没有就随便找个 Name 字段兜底)
                string textField = visualConfig["text_field"]?.ToString();
                if (string.IsNullOrEmpty(textField))
                {

                    textField = defaultDisplayField; // 智能兜底策略
                }
                labelEngine.Expression = $"[{textField}]";

                // A2. 构建并绑定文字符号
                labelEngine.Symbol = BuildTextSymbol(visualConfig);

                // 无论是否可见都必须添加到集合中
                annoPropsCollection.Add(annoProps);
            }
            // 3. 情况 B：解析 Categorical (分类) 标注
            if (renderType == "categorical" && stops != null)
            {
                foreach (JToken stop in stops)
                {
                    // 检查当前 stop 是否可见
                    bool isVisible = stop["visible"] == null || (bool)stop["visible"];

                    // 创建新的标注引擎和属性类
                    ILabelEngineLayerProperties labelEngine = new LabelEngineLayerPropertiesClass();
                    IAnnotateLayerProperties annoProps = labelEngine as IAnnotateLayerProperties;

                    // 【解决蒸发问题】：必须把它赋值给引擎的 DisplayAnnotation
                    annoProps.DisplayAnnotation = isVisible;

                    // --- A. 设置要显示的文字字段 ---
                    // 如果 stops 里的 text_field 为空，就默认使用大类的 by_field 作为显示内容
                    string textField = stop["text_field"]?.ToString();
                    if (string.IsNullOrEmpty(textField))
                        textField = !string.IsNullOrEmpty(byField) ? byField : defaultDisplayField;

                    // 表达式必须用中括号包起来，比如 "[NAME]"
                    labelEngine.Expression = $"[{textField}]";

                    // --- B. 组装 SQL 过滤条件 (WhereClause) ---
                    JArray values = stop["value"] as JArray;
                    if (values != null && values.Count > 0 && !string.IsNullOrEmpty(byField))
                    {
                        List<string> sqlValues = new List<string>();
                        foreach (var val in values)
                        {
                            sqlValues.Add($"'{val.ToString()}'");
                        }
                        // 生成类似: NAME IN ('省级政府驻地', '地级政府驻地')
                        string whereClause = $"{byField} IN ({string.Join(",", sqlValues)})";
                        annoProps.WhereClause = whereClause;
                    }

                    // --- C. 构建并绑定样式 ---
                    labelEngine.Symbol = BuildTextSymbol(stop);

                    // --- D. 将配置好的标注类添加到图层中 ---
                    annoPropsCollection.Add(annoProps);
                }
            }
        }

        // 注记层类型的renderer
        public static void ApplyTrueAnnotationStyle(IFeatureLayer featureLayer, JObject layerConfig)
        {
            if (featureLayer == null || layerConfig == null) return;

            IAnnotationClassExtension annoExt = featureLayer.FeatureClass?.Extension as IAnnotationClassExtension;
            if (annoExt == null)
            {
                FileLogger.Warn("[ApplyAnnoStyle] ⚠️ 非注记要素类或 Extension 为空");
                return;
            }

            string rendererType = layerConfig["renderer"]?.ToString()?.ToLower();
            JObject visual = layerConfig["visual"] as JObject;
            bool layerVisible = layerConfig["visible"]?.ToObject<bool>() ?? true;

            if (visual == null) return;

            // ============================================================
            // 分支 A：Simple Renderer
            // ============================================================
            if (rendererType == "simple")
            {
                // 【修正】通过 SymbolCollection 获取默认符号，而非不存在的 DefaultSymbol
                ITextSymbol defaultSymbol = null;
                ISymbolCollection symbolColl = annoExt.SymbolCollection;
                if (symbolColl != null)
                {
                    // Simple 注记的默认符号 ID 始终为 0
                    ISymbol rawSymbol = symbolColl.get_Symbol(0);
                    defaultSymbol = rawSymbol as ITextSymbol;
                }

                if (defaultSymbol == null)
                {
                    FileLogger.Warn("[ApplyAnnoStyle] ⚠️ Simple 注记 SymbolCollection 为空或 ID=0 不是 TextSymbol");
                    return;
                }

                // Simple 的样式直接在 visual 节点下
                ApplySymbolFromVisualConfig(defaultSymbol, visual);

                // Simple 注记没有子图层，可见性由图层本身 + visual.visible 共同决定
                //bool symbolVisible = ParseVisibleString(visual["visible"]?.ToString());
                //featureLayer.Visible = layerVisible && symbolVisible;

                FileLogger.Info($"[ApplyAnnoStyle] ✔️ Simple 注记已应用, Visible={featureLayer.Visible}");
            }
            // ============================================================
            // 分支 B：Categorical Renderer
            // ============================================================
            else if (rendererType == "categorical")
            {
                JArray stops = visual["stops"] as JArray;
                if (stops == null || stops.Count == 0) return;

                IAnnotateLayerPropertiesCollection annoPropsColl = annoExt.AnnoProperties;
                if (annoPropsColl == null || annoPropsColl.Count == 0)
                {
                    FileLogger.Warn("[ApplyAnnoStyle] ⚠️ Categorical 但 AnnoProperties 为空");
                    return;
                }

                // 构建 value[0] -> stop config 查找表
                Dictionary<string, JObject> stopMap = new Dictionary<string, JObject>(StringComparer.OrdinalIgnoreCase);
                foreach (JObject stop in stops.OfType<JObject>())
                {
                    JArray values = stop["value"] as JArray;
                    if (values != null && values.Count > 0)
                    {
                        string className = values[0]?.ToString();
                        if (!string.IsNullOrEmpty(className))
                            stopMap[className] = stop;
                    }
                }

                // 遍历注记类并匹配 stop
                for (int i = 0; i < annoPropsColl.Count; i++)
                {
                    IAnnotateLayerProperties annoProps;
                    IElementCollection placed, unplaced;
                    annoPropsColl.QueryItem(i, out annoProps, out placed, out unplaced);
                    if (annoProps == null) continue;

                    string className = annoProps.Class;
                    if (!stopMap.ContainsKey(className)) continue;

                    JObject stopConfig = stopMap[className];
                    ITextSymbol textSymbol = (annoProps as ILabelEngineLayerProperties)?.Symbol;
                    ApplySymbolFromVisualConfig(textSymbol, stopConfig);

                    // Categorical 可见性写入 TOC 子图层
                    bool symbolVisible = ParseVisibleString(stopConfig["visible"]?.ToString());
                    if (featureLayer is ICompositeLayer compLayer)
                    {
                        for (int j = 0; j < compLayer.Count; j++)
                        {
                            ILayer sub = compLayer.get_Layer(j);
                            if (string.Equals(sub.Name, className, StringComparison.OrdinalIgnoreCase))
                            {
                                // 子图层可见性 = 图层级visible AND 符号级visible
                                sub.Visible = layerVisible && symbolVisible;
                                break;
                            }
                        }
                    }
                    FileLogger.Info($"[ApplyAnnoStyle] ✔️ Categorical: {className}");
                    FileLogger.Info($"[Anno] QueryItem i={i}, placed==null={placed == null}, unplaced==null={unplaced == null}");
                }
            }
            else
            {
                FileLogger.Warn($"[ApplyAnnoStyle] ⚠️ 不支持的 renderer 类型: {rendererType}");
            }
        }

        /// <summary>
        /// 从 visual 或 stop 节点写入 ITextSymbol（统一处理两种结构的字段名）
        /// </summary>
        private static void ApplySymbolFromVisualConfig(ITextSymbol textSymbol, JToken configNode)
        {
            if (textSymbol == null || configNode == null) return;

            double? fontSize = configNode["text_size"]?.ToObject<double>();
            if (fontSize.HasValue) textSymbol.Size = fontSize.Value;

            string fontName = configNode["text_font"]?.ToString();
            if (!string.IsNullOrEmpty(fontName) && textSymbol.Font != null)
            {
                stdole.IFontDisp font = textSymbol.Font;
                font.Name = fontName;
                textSymbol.Font = font;
            }

            string textColor = configNode["text_color"]?.ToString();
            if (!string.IsNullOrEmpty(textColor))
            {
                IColor color = ParseColor(textColor);
                if (color != null) textSymbol.Color = color;
            }

            string anchor = configNode["text_anchor"]?.ToString();
            if (!string.IsNullOrEmpty(anchor) &&
                Enum.TryParse<esriTextHorizontalAlignment>(anchor, out var hAlign))
            {
                textSymbol.HorizontalAlignment = hAlign;
            }

            // 应用文字光晕 (Halo)
            // ==========================================
            double? haloWidth = configNode["text_halo_width"]?.ToObject<double>();
            string haloColorStr = configNode["text_halo_color"]?.ToString();

            // 只要配置了宽度且大于0，就应用光晕
            if (haloWidth.HasValue && haloWidth.Value > 0)
            {
                // 1. 获取光晕颜色
                IColor haloColor = !string.IsNullOrEmpty(haloColorStr)
                    ? ParseColor(haloColorStr)
                    : ParseColor("#FFFFFF");

                // 2. 关键：将 TextSymbol 转换为 IMask 接口
                // TextSymbolClass 实现了 IMask 接口，专门用于处理光晕
                IMask textMask = textSymbol as IMask;

                if (textMask != null)
                {
                    // 3. 设置遮罩样式为光晕（Halo）
                    textMask.MaskStyle = esriMaskStyle.esriMSHalo;

                    // 4. 设置光晕的大小
                    textMask.MaskSize = (double)haloWidth.Value;

                    // 5. 创建光晕的填充符号（决定光晕的颜色）
                    // ✅ 关键改动：重用已有的 MaskSymbol 对象
                    ISimpleFillSymbol haloFill = textMask.MaskSymbol as ISimpleFillSymbol;
                    if (haloFill == null)
                    {
                        // 首次：需要创建
                        haloFill = new SimpleFillSymbolClass();
                        textMask.MaskSymbol = haloFill;
                    }
                    // 后续：只修改颜色，不替换指针
                    haloFill.Color = haloColor;
                    haloFill.Style = esriSimpleFillStyle.esriSFSSolid;
                    // 注意 Outline 也可以一次创建后续只改颜色
                    if (haloFill.Outline == null)
                    {
                        var nullLine = new SimpleLineSymbolClass();
                        nullLine.Style = esriSimpleLineStyle.esriSLSNull;
                        haloFill.Outline = nullLine;
                    }
                }
            }
        }

        /// <summary>
        /// 解析 "True"/"False" 字符串为布尔值
        /// </summary>
        private static bool ParseVisibleString(string visibleStr)
        {
            if (string.IsNullOrEmpty(visibleStr)) return true;
            return !string.Equals(visibleStr.Trim(), "false", StringComparison.OrdinalIgnoreCase);
        }


        // 这个部分是把地图风格化智能设计系统style.json中的内容写入进来
        public static void ApplyMapRenderer(JToken layerConfig, ILayer targetLayer)
        {
            string rendererType = layerConfig["renderer"]?.ToString();
            JToken visualConfig = layerConfig["visual"];
            string type = layerConfig["type"]?.ToString();
            switch (type)
            {
                case "point":
                    ApplyPointStyle(visualConfig, targetLayer, rendererType);
                    break;
                case "line":
                    ApplyLineStyle(visualConfig, targetLayer, rendererType);
                    break;
                case "polygon":
                    ApplyPolygonStyle(visualConfig, targetLayer, rendererType);
                    break;
                case "annotation":
                    // 临时跳过：用于诊断 endless drawing 问题
                    FileLogger.Info($"[诊断] >>>> 跳过 ApplyAnnotationStyle，图层: {targetLayer?.Name}");
                    ApplyAnnotationStyle(visualConfig, targetLayer, rendererType);
                    break;
            }


        }
    }
}