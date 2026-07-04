using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using ESRI.ArcGIS.ArcMapUI;
using ESRI.ArcGIS.Carto;
using ESRI.ArcGIS.Display;
using ESRI.ArcGIS.Geodatabase;
using ESRI.ArcGIS.Geometry;

namespace MxdJsonExporter
{
    class ParseLayoutElements
    {
        /// <summary>
        /// 解析 PageLayout 中的整饰内容（标题、文本、指北针、比例尺、图框等）
        /// </summary>
        public static List<object> ExportLayoutElements(IMapDocument mapDoc)
        {
            var layoutElements = new List<object>();
            if (mapDoc == null)
                throw new InvalidOperationException("MXD 为空");
            try
            {
                // 获取 PageLayout
                IPageLayout pageLayout = mapDoc.PageLayout;
                if (pageLayout == null)
                {
                    Console.WriteLine("警告: 无法获取 PageLayout。\n");
                    return layoutElements;
                }

                // 通过 IGraphicsContainer 遍历所有布局元素
                IGraphicsContainer container = pageLayout as IGraphicsContainer;
                if (container == null)
                {
                    Console.WriteLine("警告: 无法获取 IGraphicsContainer。\n");
                    return layoutElements;
                }

                // ============ 第一遍：收集所有 MapFrame 的包络范围 ============
                var mapFrameEnvelopes = new List<IEnvelope>();
                container.Reset();
                IElement tempElement = container.Next();
                while (tempElement != null)
                {
                    if (tempElement is IMapFrame)
                    {
                        IEnvelope frameEnv = tempElement.Geometry?.Envelope;
                        if (frameEnv != null)
                        {
                            mapFrameEnvelopes.Add(frameEnv);
                        }
                    }
                    tempElement = container.Next();
                }

                // ============ 第二遍：遍历并提取元素 ============
                container.Reset();
                IElement element = container.Next();

                while (element != null)
                {
                    try
                    {
                        // 获取元素的基本属性
                        IEnvelope envelope = element.Geometry?.Envelope;
                        var elementInfo = new Dictionary<string, object>
                        {
                            ["element_type"] = GetElementType(element),
                            ["name"] = GetElementName(element),
                        };

                        // ============ 1️⃣ 文本/标题 ============
                        if (element is ITextElement textElement)
                        {
                            // 判断该文本元素是否位于某个数据框（MapFrame）内部
                            IEnvelope textEnvelope = element.Geometry?.Envelope;
                            bool isInsideMapFrame = false;
                            // 计算中心点
                            double centerX = (textEnvelope.XMin + textEnvelope.XMax) / 2.0;
                            double centerY = (textEnvelope.YMin + textEnvelope.YMax) / 2.0;

                            IPoint centerPoint = new PointClass();
                            centerPoint.PutCoords(centerX, centerY);
                            // 这里是通过手动的坐标比较计算
                            foreach (IEnvelope frameEnv in mapFrameEnvelopes)
                            {
                                if (centerPoint.X >= frameEnv.XMin && centerPoint.X <= frameEnv.XMax &&
                                    centerPoint.Y >= frameEnv.YMin && centerPoint.Y <= frameEnv.YMax)
                                {
                                    isInsideMapFrame = true;
                                    break;
                                }
                            }

                            // 如果文本在数据框内部，跳过不提取
                            if (isInsideMapFrame)
                            {
                                element = container.Next();
                                continue;
                            }

                            elementInfo["category"] = "TextElement";
                            elementInfo["text"] = textElement.Text;

                            // 直接通过 Symbol 属性获取 ITextSymbol（无需额外 QI）
                            ITextSymbol textSymbol = textElement.Symbol;

                            if (textSymbol != null)
                            {
                                stdole.IFontDisp font = textSymbol.Font;
                                elementInfo["font_name"] = font?.Name ?? "Unknown";
                                elementInfo["font_size"] = textSymbol.Size;
                                elementInfo["font_bold"] = font?.Bold ?? false;
                                elementInfo["font_italic"] = font?.Italic ?? false;
                                IRgbColor rgbColor = textSymbol.Color as IRgbColor;
                                elementInfo["font_color"] = textSymbol.Color != null
                                    ? $"RGB({rgbColor.Red},{rgbColor.Green},{rgbColor.Blue})"
                                    : "Unknown";

                                // 额外有用的格式属性
                                elementInfo["horizontal_alignment"] = textSymbol.HorizontalAlignment.ToString();
                                elementInfo["vertical_alignment"] = textSymbol.VerticalAlignment.ToString();
                            }
                        }
                        //  // ============ 2️⃣ 地图整饰要素 (North Arrow / Scale Bar / Legend 等) ============
                        else if (element is IMapSurroundFrame surroundFrame)
                        {
                            elementInfo["category"] = "MapSurround";
                            elementInfo["surround_type"] = surroundFrame.GetType().Name;

                            // 通用尺寸
                            if (envelope != null)
                            {
                                elementInfo["width"] = envelope.Width;
                                elementInfo["height"] = envelope.Height;
                            }

                            // 关联的 Map
                            if (surroundFrame.MapFrame.Map.Name != null)
                                elementInfo["associated_map"] = surroundFrame.MapFrame.Map.Name;

                            // ⭐ 根据内部 MapSurround 具体类型区分
                            if (surroundFrame.MapSurround is INorthArrow)
                            {
                                elementInfo["sub_category"] = "NorthArrow";
                                elementInfo["arrow_style"] = surroundFrame.MapSurround.Name ?? "Unknown";
                            }
                            else if (surroundFrame.MapSurround is IScaleBar scaleBar)
                            {
                                elementInfo["sub_category"] = "ScaleBar";
                                elementInfo["scale_bar_name"] = scaleBar.Name ?? "";
                                elementInfo["units"] = scaleBar.Units.ToString();
                                elementInfo["divisions"] = scaleBar.Divisions;
                                elementInfo["label_position"] = scaleBar.LabelPosition.ToString();
                            }
                            else if (surroundFrame.MapSurround is IScaleText scaleText)
                            {
                                elementInfo["sub_category"] = "ScaleText";
                                elementInfo["text"] = scaleText.Text ?? "";
                            }
                            else if (surroundFrame.MapSurround is ILegend legend)
                            {
                                elementInfo["sub_category"] = "Legend";
                                elementInfo["title"] = legend.Title ?? "";
                                elementInfo["item_count"] = legend.ItemCount;
                            }
                            else
                            {
                                elementInfo["sub_category"] = "Other";
                                elementInfo["internal_type"] = surroundFrame.MapSurround?.GetType().Name ?? "Null";
                            }
                        }
                        // ============ 3  图框/框架 (Map Frame / Neatline) ============
                        else if (element is IMapFrame mapFrame)
                        {
                            elementInfo["category"] = "MapFrame";
                            elementInfo["map_name"] = mapFrame.Map?.Name ?? "Unknown";

                            IBorder border = mapFrame.Border;

                            if (border == null)
                            {
                                elementInfo["border_style"] = "None";
                            }
                            else if (border is ISymbolBorder symbolBorder)
                            {
                                elementInfo["border_style"] = "SymbolBorder";
                                elementInfo["border_corner_rounding"] = symbolBorder.CornerRounding;
                                elementInfo["border_gap"] = symbolBorder.Gap;
                                elementInfo["border_name"] = symbolBorder.Name;

                                if (symbolBorder.LineSymbol is ILineSymbol lineSym)
                                {
                                    elementInfo["border_width"] = lineSym.Width;
                                    if (lineSym.Color is IRgbColor rgbColor)
                                    {
                                        elementInfo["border_color"] = $"RGB({rgbColor.Red},{rgbColor.Green},{rgbColor.Blue})";
                                    }

                                    if (lineSym is ICartographicLineSymbol cartLine)
                                    {
                                        elementInfo["border_line_cap"] = cartLine.Cap.ToString();
                                        elementInfo["border_line_join"] = cartLine.Join.ToString();
                                    }
                                }
                            }
                            else
                            {
                                string comTypeName = border.GetType().FullName ?? border.GetType().Name;
                                elementInfo["border_style"] = $"Unknown:{comTypeName}";
                            }

                            IBackground background = mapFrame.Background;
                            if (background == null)
                            {
                                elementInfo["background_style"] = "None";
                            }
                            else if (background is ISymbolBackground symbolBg)
                            {
                                elementInfo["background_style"] = "SymbolBackground";

                                if (symbolBg.FillSymbol is IFillSymbol fillSym)
                                {
                                    if (fillSym.Color is IRgbColor rgb)
                                    {
                                        elementInfo["background_color"] = $"RGB({rgb.Red},{rgb.Green},{rgb.Blue})";
                                    }
                                    if (fillSym is ISimpleFillSymbol simpleFill)
                                    {
                                        elementInfo["background_outline_width"] = simpleFill.Outline?.Width ?? 0;
                                    }
                                }
                            }
                            else
                            {
                                string bgTypeName = background.GetType().FullName ?? background.GetType().Name;
                                elementInfo["background_style"] = $"Unknown:{bgTypeName}";
                            }
                        }

                        // ============ 4️⃣ 统计图表 (Chart Frame) ============
                        
                        // ============ 其他元素 ============
                        else
                        {
                            elementInfo["category"] = "Other";
                        }

                        layoutElements.Add(elementInfo);
                        Console.WriteLine($"  整饰元素: {elementInfo["category"]} - {elementInfo["name"]}\n");
                    }
                    catch (Exception ex)
                    {
                        Console.WriteLine($"  解析整饰元素时出错: {ex.Message}\n");
                    }

                    element = container.Next();
                }

                Console.WriteLine($"共解析 {layoutElements.Count} 个整饰元素。\n");
            }
            catch (Exception ex)
            {
                Console.WriteLine($"解析整饰内容时出错: {ex.Message}\n");
            }

            return layoutElements;
        }


        // 专门获取统计图表的，他不属于整饰
        // 1. 这个是通过图层创建的
        public static List<Dictionary<string, object>> ExtractChartRenderers(IMapDocument mapDoc)
        {
            var results = new List<Dictionary<string, object>>();
            if (mapDoc == null)
                throw new InvalidOperationException("MXD 为空");

            IMap map = mapDoc.Map[0]; // 或遍历所有 map
            IFeatureLayer featureLayer = null;
            FileLogger.Info("开始提取，查找是否有统计图表。");
            for (int i = 0; i < map.LayerCount; i++)
            {
                ILayer layer = map.get_Layer(i);

                if (layer is IFeatureLayer fl)
                {
                    featureLayer = fl;

                    IGeoFeatureLayer geoFL = featureLayer as IGeoFeatureLayer;
                    if (geoFL == null) continue;

                    IFeatureRenderer renderer = geoFL.Renderer;
                    if (renderer == null) continue;

                    if (renderer is IChartRenderer chartRenderer)
                    {                        
                        var info = new Dictionary<string, object>
                        {
                            ["layer_name"] = featureLayer.Name,
                            ["renderer_type"] = "ChartRenderer",
                            ["chart_label"] = chartRenderer.Label ?? "",
                            ["use_overposter"] = chartRenderer.UseOverposter,
                            ["color_scheme"] = chartRenderer.ColorScheme,
                        };              

                        // 获取 IChartSymbol — 仅有 MaxValue 和 Value 两个属性
                        IChartSymbol chartSymbol = chartRenderer.ChartSymbol;
                        IRendererFields rendererFields = chartRenderer as IRendererFields;
                        ISymbolArray symbolArray = chartSymbol as ISymbolArray;

                        if (chartSymbol != null)
                        {
                            FileLogger.Info("当前MXD是有图表的");
                            info["max_value"] = chartSymbol.MaxValue;        
                            // chartSymbol.Value 需要传入索引来获取对应值
                            // 注意：这里需要知道有多少个字段
                            // 具体索引取决于 Renderer 使用的字段数量
                            // 根据具体符号类型提取差异化样式
                            string chartType = "Unknown";
                            var symbolStyle = new Dictionary<string, object>();

                            if (chartSymbol is IPieChartSymbol pieSym)
                            {
                                FileLogger.Info("当前是饼图");
                                chartType = "Pie";
                                
                                // 提取图表的外轮廓
                                if (pieSym.UseOutline && pieSym.Outline != null)
                                {
                                    ILineSymbol outlineSym = pieSym.Outline;
                                    symbolStyle["outline_color"] = ParseSymbolInfo.GetColorString(outlineSym.Color);
                                    symbolStyle["outline_width"] = outlineSym.Width;

                                    // 如果还需要线型样式（虚线等），可进一步转换
                                    if (outlineSym is ICartographicLineSymbol cartLine)
                                        symbolStyle["outline_cap"] = cartLine.Cap.ToString();
                                }
                                else
                                {
                                    symbolStyle["outline_color"] = "None (UseOutline=false)";
                                    symbolStyle["outline_width"] = 0;
                                }                               

                                // 检查是否为3D饼图
                                if (pieSym is I3DChartSymbol pie3d)
                                    symbolStyle["is_3d"] = true;

                                // 提取每个扇区的填充颜色
                                // ⭐ 核心：字段 + 颜色 合并提取
                                var slices = new List<Dictionary<string, object>>();
                                int valueCount = rendererFields?.FieldCount ?? 0;
                                // 从 ChartRenderer 获取配色方案
                                // IPieChartSymbol 实现了 ISymbolArray                            
                                for (int v = 0; v < valueCount; v++)
                                {
                                    var slice = new Dictionary<string, object>();

                                    // 绑定字段（安全处理索引越界）
                                    if (rendererFields != null && v < rendererFields.FieldCount)
                                    {
                                        slice["field_name"] = rendererFields.get_Field(v);
                                        slice["field_alias"] = rendererFields.get_FieldAlias(v);
                                    }
                                    else
                                    {
                                        slice["field_name"] = $"Unknown_Field_{v}";
                                        slice["field_alias"] = "";
                                    }

                                    // 绑定该扇区的填充颜色
                                    try
                                    {
                                        if (symbolArray != null && v < symbolArray.SymbolCount)
                                        {
                                            ISymbol sym = symbolArray.get_Symbol(v);
                                            if (sym is IFillSymbol fillSym)
                                            {
                                                slice["fill_color"] = ParseSymbolInfo.GetColorString(fillSym.Color);
                                            }
                                            else
                                            {
                                                slice["fill_color"] = $"Non-FillSymbol: {sym?.GetType().Name ?? "null"}";
                                            }
                                        }
                                        else
                                        {
                                            slice["fill_color"] = "N/A (index out of range)";
                                        }
                                    }
                                    catch { slice["fill_color"] = "Error"; }

                                    slices.Add(slice);
                                }
                                symbolStyle["slices"] = slices;
                            }
                            else if (chartSymbol is IBarChartSymbol barSym)
                            {
                                FileLogger.Info("当前是柱状图");
                                // chartSymbol 为 IBarChartSymbol 实例                      
                                int fieldCount = rendererFields?.FieldCount ?? 0;

                                var bars = new List<Dictionary<string, object>>();

                                for (int v = 0; v < fieldCount; v++)
                                {
                                    var bar = new Dictionary<string, object>();

                                    // 1. 字段信息
                                    bar["field_name"] = rendererFields.get_Field(v);
                                    bar["field_alias"] = rendererFields.get_FieldAlias(v);
                                    
                                    // 2. ⭐ 通过 ISymbolArray.SymbolCount + get_Symbol() 获取柱体填充颜色
                                    try
                                    {
                                        if (symbolArray != null && v < symbolArray.SymbolCount)
                                        {
                                            ISymbol sym = symbolArray.get_Symbol(v);
                                            if (sym is IFillSymbol fillSym)
                                            {
                                                bar["fill_color"] = ParseSymbolInfo.GetColorString(fillSym.Color);
                                            }
                                            else
                                            {
                                                bar["fill_color"] = $"Non-FillSymbol: {sym?.GetType().Name ?? "null"}";
                                            }
                                        }
                                        else
                                        {
                                            bar["fill_color"] = "N/A (index out of range)";
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        bar["fill_color"] = $"Error: {ex.Message}";
                                    }

                                    // 3. 柱体宽度（IBarChartSymbol 特有属性）
                                    try
                                    {                     
                                        bar["bar_width"] = barSym?.Width ?? 0.0;
                                    }
                                    catch { bar["bar_width"] = "Error"; }

                                    // 4. get_Value(v) 返回 double（数据值），与颜色无关
                                    try { bar["data_value"] = chartSymbol.get_Value(v); }
                                    catch { bar["data_value"] = 0.0; }

                                    bars.Add(bar);
                                }
                                symbolStyle["bars"] = bars;
                            }
                            else if (chartSymbol is IStackedChartSymbol stackSym)
                            {
                                FileLogger.Info("当前是stack图表");
                                chartType = "Stacked";
                                symbolStyle["width"] = stackSym.Width;
                                //1. 提取图表边框颜色
                                if (stackSym.UseOutline && stackSym.Outline != null)
                                {
                                    ILineSymbol outlineSym = stackSym.Outline;
                                    symbolStyle["outline_color"] = ParseSymbolInfo.GetColorString(outlineSym.Color);
                                    symbolStyle["outline_width"] = outlineSym.Width;

                                    // 如果还需要线型样式（虚线等），可进一步转换
                                    if (outlineSym is ICartographicLineSymbol cartLine)
                                        symbolStyle["outline_cap"] = cartLine.Cap.ToString();
                                }
                                else
                                {
                                    symbolStyle["outline_color"] = "None (UseOutline=false)";
                                    symbolStyle["outline_width"] = 0;
                                }

                                // 2. 提取每个块的填充颜色
                                int fieldCount = rendererFields?.FieldCount ?? 0;

                                var stacks = new List<Dictionary<string, object>>();
                                for (int v = 0; v < fieldCount; v++)
                                {
                                    var stack = new Dictionary<string, object>();

                                    // 字段元数据
                                    stack["field_name"] = rendererFields.get_Field(v);
                                    stack["field_alias"] = rendererFields.get_FieldAlias(v);

                                    // 获取该字段的填充符号及颜色
                                    try
                                    {
                                        if (symbolArray != null && v < symbolArray.SymbolCount)
                                        {
                                            ISymbol sym = symbolArray.get_Symbol(v);
                                            if (sym is IFillSymbol fillSym)
                                            {
                                                stack["fill_color"] = ParseSymbolInfo.GetColorString(fillSym.Color);
                                            }
                                            else
                                            {
                                                stack["fill_color"] = $"Non-FillSymbol: {sym?.GetType().Name ?? "null"}";
                                            }
                                        }
                                        else
                                        {
                                            stack["fill_color"] = "N/A (index out of range)";
                                        }
                                    }
                                    catch (Exception ex)
                                    {
                                        stack["fill_color"] = $"Error: {ex.Message}";
                                    }

                                    // get_Value(v) 返回 double（数据值/权重）
                                    try { stack["data_value"] = chartSymbol.get_Value(v); }
                                    catch { stack["data_value"] = 0.0; }

                                    stacks.Add(stack);
                                }
                                symbolStyle["stacks"] = stacks;
                            }

                            // 这里是把提取的总信息放进去
                            info["chart_type"] = chartType;
                            info["symbol_style"] = symbolStyle;                                            
                 
                        }

                        // 获取图层渲染使用的字段
                        // ChartRenderer 有 GetSymbolArray 方法
                        // 但该方法可能在不同版本中有差异

                        results.Add(info);
                        FileLogger.Info($"  图表渲染图层: {featureLayer.Name}\n");
                    }
                }
            }

            FileLogger.Info($"共发现 {results.Count} 个使用图表渲染的图层。\n");
            return results;
        }

        // 2. 这个是通过创建图表向导得到的
        

        /// <summary>
        /// 获取元素的通用类型名称
        /// </summary>
        private static string GetElementType(IElement element)
        {
            if (element is ITextElement) return "TextElement";
            if (element is INorthArrow) return "NorthArrow";
            if (element is IScaleBar) return "ScaleBar";
            if (element is IScaleText) return "ScaleText";
            if (element is IMapFrame) return "MapFrame";
            if (element is ITableFrame) return "TableFrame";
            if (element is IFrameElement) return "FrameElement";
            if (element is IPictureElement) return "PictureElement";
            if (element is IGroupElement) return "GroupElement";
            return element.GetType().Name;
        }

        /// <summary>
        /// 获取元素名称（优先用 CustomProperties，否则用类型名）
        /// </summary>
        private static string GetElementName(IElement element)
        {
            try
            {
                // 尝试从 IElementProperties 获取名称
                if (element is IElementProperties elemProps && !string.IsNullOrEmpty(elemProps.Name))
                {
                    return elemProps.Name;
                }

                // 尝试从 ITextElement 获取文本作为名称
                if (element is ITextElement textElem && !string.IsNullOrEmpty(textElem.Text))
                {
                    return textElem.Text.Length > 50
                        ? textElem.Text.Substring(0, 50) + "..."
                        : textElem.Text;
                }
            }
            catch { }

            return GetElementType(element);
        }
    }
}
