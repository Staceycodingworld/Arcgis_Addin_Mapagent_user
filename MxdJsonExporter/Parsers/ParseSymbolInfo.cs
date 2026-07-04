using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.IO;
using ESRI.ArcGIS.Carto;
using ESRI.ArcGIS.Geometry;
using Newtonsoft.Json; // 需要通过 NuGet 安装此库
using ESRI.ArcGIS.Geodatabase;
using ESRI.ArcGIS.Display;
using System.Diagnostics;
using System.Drawing; // 需要引入这个命名空间

namespace MxdJsonExporter
{
    class ParseSymbolInfo
    {
        // 构造一个针对数据提取的数据类
        public class ParseAnnotationResult
        {
            public List<DataModel.ExportUniqueValueInfo> Classes { get; set; } = new List<DataModel.ExportUniqueValueInfo>();
            public string FieldName { get; set; } = "TextString";
        }

        // 【作为公用的方法】针对颜色层的调整--需识别:RGB以外的
        public static string GetColorString(IColor pColor)
        {
            // 1. 如果颜色为空，或者颜色被设置为透明(NullColor)
            if (pColor == null || pColor.NullColor)
            {
                return "Unknown";
            }

            // 2. pColor.RGB 会自动把无论 CMYK 还是 HSV 都转换成底层的 OLE 颜色整型值
            int oleColor = pColor.RGB;

            // 3. 使用 C# 自带的翻译器，把 OLE 颜色转为标准的 System.Drawing.Color
            Color sysColor = ColorTranslator.FromOle(oleColor);

            // 4. 拼接成你想要的字符串
            return $"RGB({sysColor.R},{sysColor.G},{sysColor.B})";
        }

        // 辅助方法： 多层符号信息提取
        public static List<DataModel.ExportSymbolInfo> ExtractMultiSymbolInfo(ISymbol symbol, string geometryType)
        {
            var symbolInfo = new List<DataModel.ExportSymbolInfo>();
            // 1. 如果是多层填充符号
            if (symbol is IMultiLayerFillSymbol)
            {
                IMultiLayerFillSymbol multiFill = symbol as IMultiLayerFillSymbol;
                for (int i = 0; i < multiFill.LayerCount; i++)
                {
                    // 获取子层，并转换为 ISymbol 以便复用你的函数
                    ISymbol layerSymbol = multiFill.get_Layer(i) as ISymbol;
                    if (layerSymbol != null)
                    {
                        symbolInfo.Add(ExtractSymbolInfo(layerSymbol, geometryType)); // 调用你之前处理 ISymbol 的函数
                    }
                }
                return symbolInfo;
            }
            // 2. 如果是多层线符号
            else if (symbol is IMultiLayerLineSymbol)
            {
                IMultiLayerLineSymbol multiLine = symbol as IMultiLayerLineSymbol;
                for (int i = 0; i < multiLine.LayerCount; i++)
                {
                    ISymbol layerSymbol = multiLine.get_Layer(i) as ISymbol;
                    if (layerSymbol != null)
                    {
                        symbolInfo.Add(ExtractSymbolInfo(layerSymbol, geometryType)); // 复用
                    }
                }
                return symbolInfo;
            }
            // 3. 如果是多层点符号
            else if (symbol is IMultiLayerMarkerSymbol)
            {
                IMultiLayerMarkerSymbol multiMarker = symbol as IMultiLayerMarkerSymbol;
                for (int i = 0; i < multiMarker.LayerCount; i++)
                {
                    ISymbol layerSymbol = multiMarker.get_Layer(i) as ISymbol;
                    if (layerSymbol != null)
                    {
                        symbolInfo.Add(ExtractSymbolInfo(layerSymbol, geometryType)); // 复用
                    }
                }
                return symbolInfo;
            }
            return symbolInfo;
        }

        // 辅助方法： 提取注记符号信息
        public static ParseAnnotationResult ParseAnnotationFeatures(ILayer layer)
        {
            //var classInfos = new List<DataModel.ExportUniqueValueInfo>();
            IAnnotateLayerPropertiesCollection annoPropsColl = null;
            var result = new ParseAnnotationResult();
            // 【核心新增】：用来记录 GDB 注记的子图层在 TOC 中的真实打勾状态
            Dictionary<string, bool> gdbSubLayerVisibility = new Dictionary<string, bool>();

            // 【核心修复】：判断是 GDB 注记还是普通动态注记
            if (layer is IFDOGraphicsLayer fdoLayer)
            {
                // 1. 如果是地理数据库注记
                IFeatureLayer featureLayer = layer as IFeatureLayer;
                if (featureLayer != null && featureLayer.FeatureClass != null)
                {
                    IAnnotationClassExtension annoExt = featureLayer.FeatureClass.Extension as IAnnotationClassExtension;
                    if (annoExt != null)
                    {
                        // 从扩展中拿到注记分类集合！
                        annoPropsColl = annoExt.AnnoProperties;
                    }
                }
                // 【核心提取】：将 GDB 注记层视为“图层组”，获取用户在左侧列表点掉的勾！
                if (layer is ICompositeLayer compositeLayer)
                {
                    for (int i = 0; i < compositeLayer.Count; i++)
                    {
                        ILayer subLayer = compositeLayer.get_Layer(i);
                        // 子图层的名称就是 注记类的类名
                        gdbSubLayerVisibility[subLayer.Name] = subLayer.Visible;
                    }
                }
            }

            else if (layer is IGeoFeatureLayer geoLayer)
            {
                // 2. 如果是地图里的动态注记,它的集合和arcmap状态绑定
                annoPropsColl = geoLayer.AnnotationProperties;
            }

            // 如果没拿到集合，直接返回
            if (annoPropsColl == null || annoPropsColl.Count == 0) return result;

            // 2. 直接使用 Count 和 QueryItem 遍历，完美避开 IEnumAnnotateLayerProperties 报错
            for (int i = 0; i < annoPropsColl.Count; i++)
            {
                IAnnotateLayerProperties annoProps;
                IElementCollection placedElements;
                IElementCollection unplacedElements;

                // 这一步把索引 i 位置的注记属性提取到 annoProps 变量中
                annoPropsColl.QueryItem(i, out annoProps, out placedElements, out unplacedElements);

                if (annoProps != null)
                {
                    string className = annoProps.Class;
                    // 提取当前注记类的可见性
                    bool isClassVisible;
                    if (layer is IFDOGraphicsLayer)
                    {
                        // 如果是 GDB 注记，去我们刚才抓取的子图层字典里找真正的状态
                        if (gdbSubLayerVisibility.ContainsKey(className))
                        {
                            isClassVisible = gdbSubLayerVisibility[className];
                        }
                        else
                        {
                            isClassVisible = true; // 兜底
                        }
                    }
                    else
                    {
                        // 如果是动态注记，直接用自带的属性就是准确的;即当前的这个图层layer的可见性，而不是layer下的注记类
                        isClassVisible = annoProps.DisplayAnnotation;
                    }

                    ILabelEngineLayerProperties labelProps = annoProps as ILabelEngineLayerProperties;
                    if (labelProps != null && labelProps.Symbol != null)
                    {
                        ITextSymbol textSymbol = labelProps.Symbol;

                        var symbolInfo = new DataModel.ExportSymbolInfo();
                        symbolInfo.FontSize = Math.Round(textSymbol.Size, 4);
                        // 把当前uniquevalue中的单个简单符号的visible写出来
                        symbolInfo.Visible = isClassVisible.ToString();
                        if (textSymbol.Font != null)
                        {
                            symbolInfo.FontName = textSymbol.Font.Name;
                        }

                        // 【修改点】：直接调用万能转换器，再也不用 as IRgbColor 了！
                        symbolInfo.FontColor = GetColorString(textSymbol.Color);
                        

                        symbolInfo.HorizontalAlignment = textSymbol.HorizontalAlignment.ToString();
                        //symbolInfo.VerticalAlignment = textSymbol.VerticalAlignment.ToString();
                        // 这里是获取注记显示的文本字段/表达式
                        string textField = "TextString"; // 默认给 GDB 注记的值
                        if (!string.IsNullOrEmpty(labelProps.Expression))
                        {
                            // 动态注记通常有表达式，比如 "[Name]"
                            // 简单清洗：去掉两边的方括号，方便前端使用
                            result.FieldName = labelProps.Expression.Replace("[", "").Replace("]", "").Trim();
                        }
                        // 这里注意注记都有text_field
                        symbolInfo.TextField = textField;
                        var field_name = textField;
                        var exportInfo = new DataModel.ExportUniqueValueInfo
                        {
                            //Label = className,
                            Value = new List<string>(),
                            Symbol = new List<DataModel.ExportSymbolInfo> { symbolInfo },
                            
                        };
                        exportInfo.Value.Add(className);
                        result.Classes.Add(exportInfo);
                    }
                }
            }

            return result;
        }


        // 辅助方法： 获取符号的信息
        public static DataModel.ExportSymbolInfo ExtractSymbolInfo(ISymbol symbol, string geometryType)
        {
            if (symbol == null) return null;
            var symbolInfo = new DataModel.ExportSymbolInfo();

            // 1. 处理文本符号 (注记层传进来的)
            if (symbol is ITextSymbol textSymbol)
            {
                // symbolInfo.Type = "TextSymbol"; // 如果你的类里有 Type 字段
                symbolInfo.FontSize = textSymbol.Size;

                if (textSymbol.Font != null)
                {
                    symbolInfo.FontName = textSymbol.Font.Name;
                }

                if (textSymbol.Color != null)
                {
                    IRgbColor rgbColor = textSymbol.Color as IRgbColor;
                    symbolInfo.FontColor = rgbColor != null ? $"RGB({rgbColor.Red},{rgbColor.Green},{rgbColor.Blue})" : "Unknown";
                    Debug.WriteLine(symbolInfo.FontColor);
                }

                symbolInfo.HorizontalAlignment = textSymbol.HorizontalAlignment.ToString();
                //symbolInfo.VerticalAlignment = textSymbol.VerticalAlignment.ToString();
            }
            // 1. 提取共有的颜色 (如果有)
            else if (symbol is IFillSymbol fillSym)
                symbolInfo.FillColor = GetColorString(fillSym.Color);
            else if (symbol is ILineSymbol lineSym)
                symbolInfo.LineColor = GetColorString(lineSym.Color);
            else if (symbol is IMarkerSymbol markerSym)
                symbolInfo.IconColor = GetColorString(markerSym.Color);

            // 2、根据集合类型提取特定属性
            switch (geometryType.ToLower())
            {
                case "point":
                    if (symbol is IMarkerSymbol markerSym)
                    {
                        symbolInfo.IconSize = Math.Round(markerSym.Size, 4);
                        // 尝试获取标记样式（需要进一步判断实际对象类型，例如 ISimpleMarkerSymbol）
                        if (markerSym is ISimpleMarkerSymbol simpleMarker) symbolInfo.IconImage = simpleMarker.Style.ToString();
                    }
                    break;
                case "polyline":
                    if (symbol is ILineSymbol lineSym)
                    {
                        // 1、获取线的宽度；使用 Math.Round 保留 4 位小数（推荐）
                        symbolInfo.LineWidth = Math.Round(lineSym.Width, 4);
                        // 2. 如果是高级制图线，提取 Cap 和 Join
                        if (lineSym is ICartographicLineSymbol cartoLine)
                        {
                            // 提取 Line Cap (端点样式)
                            switch (cartoLine.Cap)
                            {
                                case esriLineCapStyle.esriLCSRound: symbolInfo.LineCap = "round"; break;
                                case esriLineCapStyle.esriLCSSquare: symbolInfo.LineCap = "square"; break;
                                case esriLineCapStyle.esriLCSButt: default: symbolInfo.LineCap = "butt"; break;
                            }

                            // 提取 Line Join (拐角样式)
                            switch (cartoLine.Join)
                            {
                                case esriLineJoinStyle.esriLJSRound: symbolInfo.LineJoin = "round"; break;
                                case esriLineJoinStyle.esriLJSBevel: symbolInfo.LineJoin = "bevel"; break;
                                case esriLineJoinStyle.esriLJSMitre: default: symbolInfo.LineJoin = "miter"; break;
                            }
                        }
                        // 尝试获取简单线线样式
                        //else if (lineSym is ISimpleLineSymbol simpleLine)
                        //    symbolInfo.LineStyle = simpleLine.Style.ToString();
                        // 3. 提取虚线模式 (line_dasharray)
                        // 任何实现了 ILineProperties 接口的线都可以有自定义虚线模板
                        if (lineSym is ILineProperties lineProps && lineProps.Template != null)
                        {
                            ITemplate template = lineProps.Template;
                            List<double> dashArray = new List<double>();

                            // Template 里面是由 (mark, gap) 组成的对，代表 (划线长度, 空白长度)
                            for (int i = 0; i < template.PatternElementCount; i++)
                            {
                                template.GetPatternElement(i, out double mark, out double gap);
                                dashArray.Add(Math.Round(mark, 4));
                                dashArray.Add(Math.Round(gap, 4));
                            }

                            symbolInfo.LineDashArray = dashArray;
                        }
                        // 如果没有自定义模板，但它是简单线符号里的虚线枚举，给它一个默认翻译
                        else if (lineSym is ISimpleLineSymbol sls)
                        {
                            switch (sls.Style)
                            {
                                case esriSimpleLineStyle.esriSLSDash:
                                    symbolInfo.LineDashArray = new List<double> { 4, 4 }; break;
                                case esriSimpleLineStyle.esriSLSDot:
                                    symbolInfo.LineDashArray = new List<double> { 1, 3 }; break;
                                case esriSimpleLineStyle.esriSLSDashDot:
                                    symbolInfo.LineDashArray = new List<double> { 4, 3, 1, 3 }; break;
                                case esriSimpleLineStyle.esriSLSDashDotDot:
                                    symbolInfo.LineDashArray = new List<double> { 4, 3, 1, 3, 1, 3 }; break;
                                case esriSimpleLineStyle.esriSLSSolid:
                                default:
                                    symbolInfo.LineDashArray = null; break; // 实线为空
                            }
                        }
                    }
                    break;
                case "polygon":
                    if (symbol is IFillSymbol fillSymTemp)
                    {
                        try
                        {
                            ILineSymbol outline = fillSymTemp.Outline;
                            if (outline != null)
                            {
                                symbolInfo.OutlineColor = GetColorString(outline.Color);
                                symbolInfo.OutlineWidth = Math.Round(outline.Width, 4);
                            }
                        }
                        catch (NotImplementedException)
                        {
                            // 捕获预期的异常：说明这种类型的面符号（如图片填充、栅格色块）没有边框
                            // 忽略即可，不需要做任何处理，JSON里就不会有 Outline 的属性
                        }
                        catch (Exception ex)
                        {
                            // 捕获其他未知错误，防止程序崩溃
                            System.Diagnostics.Debug.WriteLine($"警告: 获取面符号边框失败 - {ex.Message}");
                        }
                        // 尝试获取填充样式
                        //if (fillSymTemp is ISimpleFillSymbol simpleFill)
                        //    symbolInfo.Style = simpleFill.Style.ToString();
                    }
                    break;
            }
            return symbolInfo;
        }

    }
}
