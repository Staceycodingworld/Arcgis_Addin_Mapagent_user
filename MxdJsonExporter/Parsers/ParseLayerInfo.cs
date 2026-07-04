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

namespace MxdJsonExporter
{
    class ParseLayerInfo
    {
        private void ConsoleLog(string msg)
        {
            Console.Write(msg);
        }

        // 递归解包符号
        /// <summary>
        /// 从任意符号（含多层嵌套）推断几何类型
        /// </summary>
        private static string InferGeometryFromSymbol(ISymbol symbol)
        {
            if (symbol == null) return "unknown";

            // 直接匹配基础符号类型
            if (symbol is IMarkerSymbol) return "point";
            if (symbol is ILineSymbol) return "polyline";
            if (symbol is IFillSymbol) return "polygon";


            // 解包 MultiLayerLineSymbol → 内部包含多个 ILineSymbol
            if (symbol is IMultiLayerLineSymbol mlLine)
            {
                for (int i = 0; i < mlLine.LayerCount; i++)
                {
                    // ✅ 显式转换为 ISymbol
                    ISymbol innerSymbol = (ISymbol)mlLine.get_Layer(i);
                    string inner = InferGeometryFromSymbol(innerSymbol);
                    if (inner != "unknown") return inner;
                }
            }

            // 解包 MultiLayerMarkerSymbol
            if (symbol is IMultiLayerMarkerSymbol mlMarker)
            {
                for (int i = 0; i < mlMarker.LayerCount; i++)
                {
                    // ✅ 显式转换为 ISymbol
                    ISymbol innerSymbol = (ISymbol)mlMarker.get_Layer(i);
                    string inner = InferGeometryFromSymbol(innerSymbol);
                    if (inner != "unknown") return inner;
                }
            }

            // 解包 MultiLayerFillSymbol（同样需要修改）
            if (symbol is IMultiLayerFillSymbol mlFill)
            {
                for (int i = 0; i < mlFill.LayerCount; i++)
                {
                    // ✅ 显式转换为 ISymbol
                    ISymbol innerSymbol = (ISymbol)mlFill.get_Layer(i);
                    string inner = InferGeometryFromSymbol(innerSymbol);
                    if (inner != "unknown") return inner;
                }
            }

            return "unknown";
        }

        /// <summary>
        /// 递归收集渲染器中所有符号（兼容 Simple/UniqueValue/ClassBreaks/Proportional）
        /// </summary>
        private static void CollectAllSymbols(IFeatureRenderer renderer, List<ISymbol> symbols)
        {
            if (renderer is ISimpleRenderer sr && sr.Symbol != null)
                symbols.Add(sr.Symbol);

            else if (renderer is IUniqueValueRenderer uvr)
            {
                for (int i = 0; i < uvr.ValueCount; i++)
                {
                    ISymbol s = uvr.get_Symbol(uvr.get_Value(i));
                    if (s != null) symbols.Add(s);
                }
                if (uvr.DefaultSymbol != null) symbols.Add(uvr.DefaultSymbol);
            }

            else if (renderer is IClassBreaksRenderer cbr)
            {
                for (int i = 0; i < cbr.BreakCount; i++)
                {
                    ISymbol s = cbr.get_Symbol(i);
                    if (s != null) symbols.Add(s);
                }
                
            }

            else if (renderer is ISymbolArray sa)
            {
                for (int i = 0; i < sa.SymbolCount; i++)
                {
                    ISymbol s = sa.get_Symbol(i);
                    if (s != null) symbols.Add(s);
                }
            }
        }
        // 辅助方法： 获取图层的信息
        public static DataModel.ExportLayerInfo ExtractLayerInfo(ILayer layer)
        {
            if (layer == null) return null;

            var layerinfo = new DataModel.ExportLayerInfo
            {
                Name = layer.Name,
                Visible = layer.Visible,
                Children = new List<DataModel.ExportLayerInfo>(),
                Renderer = new DataModel.ExportRendererInfo()
            };

            // ==========================================================
            // 拦截器 1：注记图层---因为它底层也是compositeLayer，这也是为什么会把注记类读出来
            // ==========================================================
            if (layer is IAnnotationLayer || layer is IFDOGraphicsLayer)
            {
                layerinfo.Type = "AnnotationLayer";
                layerinfo.GeometryType = "Annotation";

                var result = ParseSymbolInfo.ParseAnnotationFeatures(layer);
                List<DataModel.ExportUniqueValueInfo> annoClasses = result.Classes;
                // 注记任何情况都有field_name
                layerinfo.Renderer.FieldName = result.FieldName;

                if (annoClasses != null && annoClasses.Count == 1)
                {
                    // 全部图层注记共用一个样式，归为simple
                    layerinfo.Renderer.Type = "Simple";
                    layerinfo.Renderer.Symbol = annoClasses[0].Symbol;                    
                }
                else if (annoClasses != null && annoClasses.Count > 1)
                {
                    // 有多个，归为 UniqueValue
                    layerinfo.Renderer.Type = "UniqueValue";

                    // 地理数据库注记在底层通常是依靠 "SymbolID" 或 "AnnotationClassID" 字段来区分分类的
                    //layerinfo.Renderer.FieldName = "SymbolID";
                    layerinfo.Renderer.UniqueValues = annoClasses;
                }

                return layerinfo;
            }

            // ==========================================================
            // 拦截器 2：组图层
            // ==========================================================
            ICompositeLayer compositeLayer = layer as ICompositeLayer;
            if (compositeLayer != null)
            {
                layerinfo.Type = "GroupLayer";
                layerinfo.GeometryType = "Group";

                for (int i = 0; i < compositeLayer.Count; i++)
                {
                    ILayer subLayer = compositeLayer.get_Layer(i);
                    var subLayerInfo = ExtractLayerInfo(subLayer);
                    if (subLayerInfo != null)
                    {
                        layerinfo.Children.Add(subLayerInfo);
                    }
                }

                return layerinfo;
            }

            // ==========================================================
            // 拦截器 3：普通要素图层 (不论数据源是否存在，强行读取样式！)
            // ==========================================================
            if (layer is IFeatureLayer featureLayer)
            {
                layerinfo.Type = "FeatureLayer";

                // 加个保护，有数据源读数量，没数据源给 0
                layerinfo.FeatureCount = featureLayer.FeatureClass != null ? featureLayer.FeatureClass.FeatureCount(null) : 0;

                // 优先从 IFeatureLayer 获取几何类型（MXD缓存，不依赖数据源实时连接）
                string geometryType = "unknown";

                if (featureLayer != null)
                {
                    // 【安全访问】先判断 FeatureClass 是否为 null
                    if (featureLayer.FeatureClass != null)
                    {
                        esriGeometryType fcShapeType = featureLayer.FeatureClass.ShapeType;
                        switch (fcShapeType)
                        {
                            case esriGeometryType.esriGeometryPoint: geometryType = "point"; break;
                            case esriGeometryType.esriGeometryPolyline: geometryType = "polyline"; break;
                            case esriGeometryType.esriGeometryPolygon: geometryType = "polygon"; break;
                            case esriGeometryType.esriGeometryMultipoint: geometryType = "multipoint"; break;
                            case esriGeometryType.esriGeometryMultiPatch: geometryType = "multipatch"; break;
                            default: geometryType = "unknown"; break;
                        }
                    }

                    // 【兜底】FeatureClass 为 null 时，从渲染器推断（MXD缓存，不依赖数据源）
                    // 【兜底】FeatureClass 为 null 时，从渲染器推断
                    if (geometryType == "unknown")
                    {
                        IGeoFeatureLayer geoFeatLayer = featureLayer as IGeoFeatureLayer;
                        if (geoFeatLayer?.Renderer != null)
                        {
                            // 收集渲染器中的所有符号（包括 UniqueValue/ClassBreaks 的各分类符号）
                            List<ISymbol> allSymbols = new List<ISymbol>();
                            CollectAllSymbols(geoFeatLayer.Renderer, allSymbols);

                            foreach (ISymbol sym in allSymbols)
                            {
                                string inferred = InferGeometryFromSymbol(sym);
                                if (inferred != "unknown")
                                {
                                    geometryType = inferred;
                                    break;
                                }
                            }
                        }
                    }
                }

                layerinfo.GeometryType = geometryType;

                // 核心！只要它是 IGeoFeatureLayer，就有 Renderer 属性可以读！
                if (featureLayer is IGeoFeatureLayer geoFeatureLayer && geoFeatureLayer.Renderer != null)
                {
                    IFeatureRenderer renderer = geoFeatureLayer.Renderer;

                    // 处理简单渲染器
                    if (renderer is ISimpleRenderer simpleRenderer && simpleRenderer.Symbol != null)
                    {
                        layerinfo.Renderer.Type = "Simple";
                        ISymbol symbol = simpleRenderer.Symbol;

                        if (symbol is IMultiLayerFillSymbol || symbol is IMultiLayerLineSymbol || symbol is IMultiLayerMarkerSymbol)
                        {
                            layerinfo.Renderer.Symbol = ParseSymbolInfo.ExtractMultiSymbolInfo(symbol, geometryType);
                        }
                        else
                        {
                            layerinfo.Renderer.Symbol.Add(ParseSymbolInfo.ExtractSymbolInfo(symbol, geometryType));
                        }
                    }
                    // 处理唯一值渲染器
                    else if (renderer is IUniqueValueRenderer uniqueRenderer)
                    {
                        layerinfo.Renderer.Type = "UniqueValue";
                        // 【新增代码】：获取分类依据的字段名（如果有多个字段联合分类，这里用逗号拼起来）
                        List<string> fields = new List<string>();
                        for (int f = 0; f < uniqueRenderer.FieldCount; f++)
                        {
                            fields.Add(uniqueRenderer.get_Field(f));
                        }
                        // 把字段名存入 Renderer (例如："Type" 或 "Type, Status")
                        layerinfo.Renderer.FieldName = string.Join(", ", fields);
                        // 【新增聚合字典】：用来把同一个 Label (即同一个组合/符号) 下的所有 Value 收集起来
                        // Key: Label 名称, Value: ExportUniqueValueInfo 对象
                        Dictionary<string, DataModel.ExportUniqueValueInfo> groupedInfos = new Dictionary<string, DataModel.ExportUniqueValueInfo>();

                        int valueCount = uniqueRenderer.ValueCount;
                        for (int i = 0; i < valueCount; i++)
                        {
                            string uniqueValue = uniqueRenderer.get_Value(i);
                            string label = uniqueRenderer.get_Label(uniqueValue);

                            // 如果 Label 为空（有时被 Group 之后非首个元素会这样），我们可以回退用 ReferenceValue
                            if (string.IsNullOrEmpty(label))
                            {
                                label = uniqueRenderer.get_ReferenceValue(uniqueValue) ?? uniqueValue;
                            }

                            // 如果字典里还没有这个分组，就创建一个新的
                            if (!groupedInfos.ContainsKey(label))
                            {
                                var uniqueInfo = new DataModel.ExportUniqueValueInfo
                                {
                                    
                                    Value = new List<string>(),
                                    // Label = label, // 如果需要可以保存 Label
                                    Symbol = new List<DataModel.ExportSymbolInfo>(),                
                                };
                                uniqueInfo.Value.Add(uniqueValue);
                                ISymbol uniSymbol = uniqueRenderer.get_Symbol(uniqueValue);
                                if (uniSymbol != null)
                                {
                                    if (uniSymbol is IMultiLayerFillSymbol || uniSymbol is IMultiLayerLineSymbol || uniSymbol is IMultiLayerMarkerSymbol)
                                    {
                                        uniqueInfo.Symbol = ParseSymbolInfo.ExtractMultiSymbolInfo(uniSymbol, geometryType);
                                    }
                                    else
                                    {
                                        uniqueInfo.Symbol.Add(ParseSymbolInfo.ExtractSymbolInfo(uniSymbol, geometryType));
                                    }
                                }

                                // 存入字典
                                groupedInfos.Add(label, uniqueInfo);
                            }
                            else
                            {
                                // 【核心修复】：如果字典里已经有这个 Label 的组了，说明当前 value 是被 Group 的
                                // 把当前这个 uniqueValue 拼接到已有的记录里即可。                             
                                groupedInfos[label].Value.Add(uniqueValue); 
                            }
                        }
                        // 最后，把聚合好的字典转换回列表，添加进外层的 UniqueValues 中
                        foreach (var groupInfo in groupedInfos.Values)
                        {
                            layerinfo.Renderer.UniqueValues.Add(groupInfo);
                        }
                        // 3) 提取 “其他所有值” (Default)
                        ISymbol defaultSymbol = uniqueRenderer.DefaultSymbol;
                        string defaultLabel = uniqueRenderer.DefaultLabel;
                        
                        // 只有真的设置了 defaultSymbol，才导出
                        if (defaultSymbol != null)
                        {
                            var defaultInfo = new DataModel.ExportUniqueValueInfo();
                            if (defaultSymbol is IMultiLayerFillSymbol || defaultSymbol is IMultiLayerLineSymbol || defaultSymbol is IMultiLayerMarkerSymbol)
                            {                                
                                defaultInfo.Symbol = ParseSymbolInfo.ExtractMultiSymbolInfo(defaultSymbol, geometryType);
                            }
                            else
                            {                                
                                defaultInfo.Symbol.Add(ParseSymbolInfo.ExtractSymbolInfo(defaultSymbol, geometryType));

                            }
                            layerinfo.Renderer.Default = defaultInfo;
                        }
                    }
                    else if (renderer is IClassBreaksRenderer cbRenderer)
                    {
                        layerinfo.Renderer.Type = "ClassBreaks";
                        layerinfo.Renderer.FieldName = cbRenderer.Field; // 分级依据的字段，比如 "Elevation"

                        int breakCount = cbRenderer.BreakCount;
                        // 获取全局的最小值作为第一个区间的起点
                        double currentMin = cbRenderer.MinimumBreak;

                        for (int i = 0; i < breakCount; i++)
                        {
                            // get_Break 拿到的是该区间的【上限值】
                            double currentMax = cbRenderer.get_Break(i);
                            string label = cbRenderer.get_Label(i); // 拿到截图里的 "0 - 50", "50.00000001 - 100" 等
                            ISymbol symbol = cbRenderer.get_Symbol(i);

                            var breakInfo = new DataModel.ExportClassBreakInfo
                            {
                                MinValue = currentMin,
                                MaxValue = currentMax,
                                Label = label,
                                Symbol = new List<DataModel.ExportSymbolInfo>()
                            };

                            if (symbol != null)
                            {
                                if (symbol is IMultiLayerFillSymbol || symbol is IMultiLayerLineSymbol || symbol is IMultiLayerMarkerSymbol)
                                {
                                    breakInfo.Symbol = ParseSymbolInfo.ExtractMultiSymbolInfo(symbol, geometryType);
                                }
                                else
                                {
                                    breakInfo.Symbol.Add(ParseSymbolInfo.ExtractSymbolInfo(symbol, geometryType));
                                }
                            }

                            layerinfo.Renderer.ClassBreaks.Add(breakInfo);

                            // 【关键】：把当前的上限值，赋给下一个区间的下限值
                            currentMin = currentMax;
                        }
                    }
                }

                return layerinfo;
            }

            else if(layer is IRasterLayer rasterLayer)
            {
                layerinfo.Type = "RasterLayer";
                layerinfo.GeometryType = "Raster";
                if (rasterLayer.Renderer is IRasterClassifyColorRampRenderer rasterClassRenderer)
                {
                    layerinfo.Renderer.Type = "ClassBreaks";
                    // 栅格图层也是通过 class_breaks 来记录的

                    int classCount = rasterClassRenderer.ClassCount;

                    for (int i = 0; i < classCount; i++)
                    {
                        var breakInfo = new DataModel.ExportClassBreakInfo
                        {
                            // 栅格的 break 也是上限值，下限值逻辑如果需要也可以用类似上面的推导
                            MaxValue = rasterClassRenderer.get_Break(i),
                            Label = rasterClassRenderer.get_Label(i),
                            Symbol = new List<DataModel.ExportSymbolInfo>()
                        };

                        ISymbol symbol = rasterClassRenderer.get_Symbol(i);
                        if (symbol != null)
                        {
                            breakInfo.Symbol.Add(ParseSymbolInfo.ExtractSymbolInfo(symbol, "Polygon")); // 栅格一般用面填充色表示
                        }

                        layerinfo.Renderer.ClassBreaks.Add(breakInfo);
                    }
                }
                return layerinfo;
            }

            // ==========================================================
            // 拦截器 4：未知图层兜底
            // ==========================================================
            layerinfo.Type = "UnknownLayer";
            layerinfo.GeometryType = layer.GetType().Name;
            return layerinfo;
        }


        // 辅助方法对几何信息进行简化提取
        public static string GetSimplifiedGeometryType(string fullGeometryType)
        {
            if (string.IsNullOrEmpty(fullGeometryType)) return "unknown";

            if (fullGeometryType.Contains("Point")) return "point";
            if (fullGeometryType.Contains("Polyline")) return "polyline";
            if (fullGeometryType.Contains("Polygon")) return "polygon";
            if (fullGeometryType.Contains("Multipoint")) return "multipoint";
            // 根据需要添加其他
            return "unknown";
        }

        

        // 辅助方法 (GetLayerType, GetFeatureCount, ConsoleLog) 保持不变...
        public static string GetLayerType(ILayer layer)
        {
            if (layer is IFeatureLayer) return "Feature Layer";
            else if (layer is IRasterLayer) return "Raster Layer";
            else if (layer is IGroupLayer) return "Group Layer";
            return layer.GetType().Name;
        }
    }
}
