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

namespace MxdJsonExporter.DataModel
{
    // 关于图层解析信息的定义
    public class ExportLayerInfo
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("type")]
        public string Type { get; set; }

        [JsonProperty("visible")]
        public bool Visible { get; set; }

        [JsonProperty("children", NullValueHandling = NullValueHandling.Ignore)]
        public List<ExportLayerInfo> Children { get; set; } = new List<ExportLayerInfo>();

        // 以下为 FeatureLayer 特有的属性
        [JsonProperty("feature_count")]
        public int FeatureCount { get; set; }

        [JsonProperty("geometry_type")]
        public string GeometryType { get; set; }

        [JsonProperty("renderer", NullValueHandling = NullValueHandling.Ignore)]
        public ExportRendererInfo Renderer { get; set; } = new ExportRendererInfo();

    }
    // 关于渲染的信息
    public class ExportRendererInfo
    {
        [JsonProperty("types", NullValueHandling = NullValueHandling.Ignore)]
        public string Type { get; set; }
        
        // 这里其实就是原来的简单符号里的symbol。
        [JsonProperty("sub_layers", NullValueHandling = NullValueHandling.Ignore)]
        public List<ExportSymbolInfo> Symbol { get; set; } = new List<ExportSymbolInfo>();

        // 这个后续再处理一下
        //[JsonProperty("default_symbol", NullValueHandling = NullValueHandling.Ignore)]
        //public ExportSymbolInfo DefaultSymbol { get; set; } = new ExportSymbolInfo();

        [JsonProperty("by_field", NullValueHandling = NullValueHandling.Ignore)]
        public string FieldName { get; set; }

        [JsonProperty("stops", NullValueHandling = NullValueHandling.Ignore)]
        public List<ExportUniqueValueInfo> UniqueValues { get; set; } = new List<ExportUniqueValueInfo>();

        // 只要simple不存在默认符号的情况
        [JsonProperty("default", NullValueHandling = NullValueHandling.Ignore)]
        public ExportUniqueValueInfo Default { get; set; }

        [JsonProperty("class_breaks", NullValueHandling = NullValueHandling.Ignore)]
        public List<ExportClassBreakInfo> ClassBreaks { get; set; } = new List<ExportClassBreakInfo>();
        // 其他渲染器待定属性之后找

        // 这里要处理一个互斥问题
        // 这里的方法是Newtonsoft.Json有特定控制方法
        public bool ShouldSerializeSymbol()
        {
            // 如果是唯一值渲染器就不输出外层单个symbol
            if (Type == "UniqueValue") return false;
            // 其他情况，只有复合符号才输出
            return Symbol != null && Symbol.Count > 1;
        }
        // 动态展平区域
        // 判断当前是否是简单符号（只有1层）
        private bool IsSimpleSymbol => Symbol != null && Symbol.Count == 1;
        // -- 面状属性映射 --
        [JsonProperty("fill_color", NullValueHandling = NullValueHandling.Ignore)]
        public string FillColor => IsSimpleSymbol ? Symbol[0].FillColor : null;

        [JsonProperty("fill_outline_color", NullValueHandling = NullValueHandling.Ignore)]
        public string OutlineColor => IsSimpleSymbol ? Symbol[0].OutlineColor : null;

        [JsonProperty("fill_outline_width", NullValueHandling = NullValueHandling.Ignore)]
        public double? OutlineWidth => IsSimpleSymbol ? Symbol[0].OutlineWidth : null;

        // -- 线状属性映射 --
        [JsonProperty("line_color", NullValueHandling = NullValueHandling.Ignore)]
        public string LineColor => IsSimpleSymbol ? Symbol[0].LineColor : null;

        [JsonProperty("line_width", NullValueHandling = NullValueHandling.Ignore)]
        public double? LineWidth => IsSimpleSymbol ? Symbol[0].LineWidth : null;

        //[JsonProperty("line_style", NullValueHandling = NullValueHandling.Ignore)]
        //public string LineStyle => IsSimpleSymbol ? Symbol[0].LineStyle : null;
        
        // -- 线的端头样式 --
        [JsonProperty("line_cap", NullValueHandling = NullValueHandling.Ignore)]
        public string LineCap => IsSimpleSymbol ? Symbol[0].LineCap : null;

        // 线的转角样式
        [JsonProperty("line_join", NullValueHandling = NullValueHandling.Ignore)]
        public string LineJoin => IsSimpleSymbol ? Symbol[0].LineJoin : null;

        // -- 虚线还是实线
        [JsonProperty("line_dasharray", NullValueHandling = NullValueHandling.Ignore)]
        public List<double> LineDasharray => IsSimpleSymbol ? Symbol[0].LineDashArray : null;

        // -- 点状属性映射 --
        [JsonProperty("icon_color", NullValueHandling = NullValueHandling.Ignore)]
        public string IconColor => IsSimpleSymbol ? Symbol[0].IconColor : null;

        [JsonProperty("icon_size", NullValueHandling = NullValueHandling.Ignore)]
        public double? IconSize => IsSimpleSymbol ? Symbol[0].IconSize : null;

        [JsonProperty("icon_image", NullValueHandling = NullValueHandling.Ignore)]
        public string IconImage => IsSimpleSymbol ? Symbol[0].IconImage : null;

        // -- 文本注记映射 --
        [JsonProperty("text_font", NullValueHandling = NullValueHandling.Ignore)]
        public string FontName => IsSimpleSymbol ? Symbol[0].FontName : null;

        [JsonProperty("text_size", NullValueHandling = NullValueHandling.Ignore)]
        public double? FontSize => IsSimpleSymbol ? Symbol[0].FontSize : null;

        [JsonProperty("text_color", NullValueHandling = NullValueHandling.Ignore)]
        public string FontColor => IsSimpleSymbol ? Symbol[0].FontColor : null;

        [JsonProperty("text_halo_color", NullValueHandling = NullValueHandling.Ignore)]
        public string TextHaloColor => IsSimpleSymbol ? Symbol[0].TextHaloColor : null; // 对应描边(光晕)颜色

        [JsonProperty("text_halo_width", NullValueHandling = NullValueHandling.Ignore)]
        public double? TextHaloWidth => IsSimpleSymbol ? Symbol[0].TextHaloWidth : null; // 对应描边(光晕)宽度

        [JsonProperty("text_anchor", NullValueHandling = NullValueHandling.Ignore)]
        public string HorizontalAlignment => IsSimpleSymbol ? Symbol[0].HorizontalAlignment : null;

        [JsonProperty("visible", NullValueHandling = NullValueHandling.Ignore)]
        public string Visible => IsSimpleSymbol ? Symbol[0].Visible : null;
        /// <summary>
        // 控制 "unique_values" 节点是否输出到 JSON
        /// </summary>
        public bool ShouldSerializeUniqueValues()
        {
            // 只有当类型是 UniqueValue (或者注记层的分类)，且列表里有数据时才输出
            return (Type == "UniqueValue" || Type == null) && UniqueValues != null && UniqueValues.Count > 0;
        }
        public bool ShouldSerializeDefault()
        {
            return (Type == "UniqueValue") && Default != null;
        }
        /// <summary>
        // 控制 "field_name" 节点是否输出
        /// </summary>
        public bool ShouldSerializeFieldName()
        {
            // 只有唯一值渲染器才需要字段名
            return Type == "UniqueValue" && !string.IsNullOrEmpty(FieldName);
        }

        // 控制是否输出到 JSON
        public bool ShouldSerializeClassBreaks()
        {
            return Type == "ClassBreaks" && ClassBreaks != null && ClassBreaks.Count > 0;
        }
    }

    // 新建一个数据类型即分级渲染的情况
    public class ExportClassBreakInfo
    {
        [JsonProperty("min_value", NullValueHandling = NullValueHandling.Ignore)]
        public double MinValue { get; set; }

        [JsonProperty("max_value", NullValueHandling = NullValueHandling.Ignore)]
        public double MaxValue { get; set; }

        [JsonProperty("label", NullValueHandling = NullValueHandling.Ignore)]
        public string Label { get; set; }

        [JsonProperty("symbol", NullValueHandling = NullValueHandling.Ignore)]
        public List<ExportSymbolInfo> Symbol { get; set; } = new List<ExportSymbolInfo>();

    }

    // 用于表示唯一值渲染器中的每个分类
    public class ExportUniqueValueInfo
    {
        [JsonProperty("value", NullValueHandling = NullValueHandling.Ignore)]
        public List<string> Value { get; set; } = new List<string>();
        //[JsonProperty("label", NullValueHandling = NullValueHandling.Ignore)]
        //public string Label { get; set; }
        // 【保留集合】，但加入了控制序列化的条件
        [JsonProperty("sub_layers", NullValueHandling = NullValueHandling.Ignore)]
        public List<ExportSymbolInfo> Symbol { get; set; } = new List<ExportSymbolInfo>();
        
        public bool ShouldSerializeValue()
        {
            return Value != null && Value.Count > 0;
        }
        // 只有当符号数量大于1（复合符号）时，才在 JSON 中输出 "symbol": [{...}, {...}] 数组
        public bool ShouldSerializeSymbol()
        {
            return Symbol != null && Symbol.Count > 1;
        }
        // 动态展平区域
        // 判断当前是否是简单符号（只有1层）
        private bool IsSimpleSymbol => Symbol != null && Symbol.Count == 1;
        // -- 面状属性映射 --
        [JsonProperty("fill_color", NullValueHandling = NullValueHandling.Ignore)]
        public string FillColor => IsSimpleSymbol ? Symbol[0].FillColor : null;

        [JsonProperty("fill_outline_color", NullValueHandling = NullValueHandling.Ignore)]
        public string OutlineColor => IsSimpleSymbol ? Symbol[0].OutlineColor : null;

        [JsonProperty("fill_outline_width", NullValueHandling = NullValueHandling.Ignore)]
        public double? OutlineWidth => IsSimpleSymbol ? Symbol[0].OutlineWidth : null;

        // -- 线状属性映射 --
        [JsonProperty("line_color", NullValueHandling = NullValueHandling.Ignore)]
        public string LineColor => IsSimpleSymbol ? Symbol[0].LineColor : null;

        [JsonProperty("line_width", NullValueHandling = NullValueHandling.Ignore)]
        public double? LineWidth => IsSimpleSymbol ? Symbol[0].LineWidth : null;

        //[JsonProperty("line_style", NullValueHandling = NullValueHandling.Ignore)]
        //public string LineStyle => IsSimpleSymbol ? Symbol[0].LineStyle : null;

        // -- 线的端头样式 --
        [JsonProperty("line_cap", NullValueHandling = NullValueHandling.Ignore)]
        public string LineCap => IsSimpleSymbol ? Symbol[0].LineCap : null;

        // 线的转角样式
        [JsonProperty("line_join", NullValueHandling = NullValueHandling.Ignore)]
        public string LineJoin => IsSimpleSymbol ? Symbol[0].LineJoin : null;

        // -- 虚线还是实线
        [JsonProperty("line_dasharray", NullValueHandling = NullValueHandling.Ignore)]
        public List<double> LineDasharray => IsSimpleSymbol ? Symbol[0].LineDashArray : null;

        // -- 点状属性映射 --
        [JsonProperty("icon_color", NullValueHandling = NullValueHandling.Ignore)]
        public string IconColor => IsSimpleSymbol ? Symbol[0].IconColor : null;

        [JsonProperty("icon_size", NullValueHandling = NullValueHandling.Ignore)]
        public double? IconSize => IsSimpleSymbol ? Symbol[0].IconSize : null;

        [JsonProperty("icon_image", NullValueHandling = NullValueHandling.Ignore)]
        public string IconImage => IsSimpleSymbol ? Symbol[0].IconImage : null;

        // -- 文本注记映射 --
        [JsonProperty("text_font", NullValueHandling = NullValueHandling.Ignore)]
        public string FontName => IsSimpleSymbol ? Symbol[0].FontName : null;

        [JsonProperty("text_size", NullValueHandling = NullValueHandling.Ignore)]
        public double? FontSize => IsSimpleSymbol ? Symbol[0].FontSize : null;

        [JsonProperty("text_color", NullValueHandling = NullValueHandling.Ignore)]
        public string FontColor => IsSimpleSymbol ? Symbol[0].FontColor : null;

        [JsonProperty("text_halo_color", NullValueHandling = NullValueHandling.Ignore)]
        public string TextHaloColor => IsSimpleSymbol ? Symbol[0].TextHaloColor : null; // 对应描边(光晕)颜色

        [JsonProperty("text_halo_width", NullValueHandling = NullValueHandling.Ignore)]
        public double? TextHaloWidth => IsSimpleSymbol ? Symbol[0].TextHaloWidth : null; // 对应描边(光晕)宽度

        [JsonProperty("text_anchor", NullValueHandling = NullValueHandling.Ignore)]
        public string HorizontalAlignment => IsSimpleSymbol ? Symbol[0].HorizontalAlignment : null;

        [JsonProperty("visible", NullValueHandling = NullValueHandling.Ignore)]
        public string Visible => IsSimpleSymbol ? Symbol[0].Visible : null;
    }

    // 关于符号的信息
    public class ExportSymbolInfo
    {
        // =====================================
        // 【面状符号 (Polygon) 对齐】
        // =====================================
        [JsonProperty("fill_color", NullValueHandling = NullValueHandling.Ignore)]
        public string FillColor { get; set; }  // 对应 Python 面要素颜色

        [JsonProperty("fill_outline_color", NullValueHandling = NullValueHandling.Ignore)]
        public string OutlineColor { get; set; } // 对应面的描边颜色

        [JsonProperty("fill_outline_width", NullValueHandling = NullValueHandling.Ignore)]
        public double? OutlineWidth { get; set; } // 对应面的描边宽度

        // =====================================
        // 【线状符号 (Line) 对齐】
        // =====================================
        [JsonProperty("line_color", NullValueHandling = NullValueHandling.Ignore)]
        public string LineColor { get; set; } // 对应 Python 线要素颜色

        [JsonProperty("line_width", NullValueHandling = NullValueHandling.Ignore)]
        public double? LineWidth { get; set; } // 对应线宽

        //[JsonProperty("line_style", NullValueHandling = NullValueHandling.Ignore)]
        //public string LineStyle { get; set; } // 对应线型 (实线、虚线等)

        [JsonProperty("line_dasharray", NullValueHandling = NullValueHandling.Ignore)]
        public List<double> LineDashArray { get; set; } // 对应线型 (实线、虚线等)
        // 重点：这个方法告诉序列化器，什么时候才序列化 LineDashArray 字段
        public bool ShouldSerializeLineDashArray()
        {
            // 只有当列表不为 null 且 数量大于 0 时，才在 JSON 中显示该字段
            return LineDashArray != null && LineDashArray.Count > 0;
        }

        [JsonProperty("line_cap", NullValueHandling = NullValueHandling.Ignore)]
        public string LineCap { get; set; } // 对应线型 (实线、虚线等)

        [JsonProperty("line_join", NullValueHandling = NullValueHandling.Ignore)]
        public string LineJoin { get; set; } // 对应线型 (实线、虚线等)

        // =====================================
        // 【点状符号 (Point) 对齐】
        // =====================================
        [JsonProperty("icon_color", NullValueHandling = NullValueHandling.Ignore)]
        public string IconColor { get; set; } // 对应 Python 点颜色

        [JsonProperty("icon_size", NullValueHandling = NullValueHandling.Ignore)]
        public double? IconSize { get; set; } // 对应点大小

        [JsonProperty("icon_image", NullValueHandling = NullValueHandling.Ignore)]
        public string IconImage { get; set; } // 对应点形状 ("esriSMSCircle" -> "circle")

        // =====================================
        // 【文本注记 (Label/Annotation) 对齐】
        // =====================================
        [JsonProperty("text_font", NullValueHandling = NullValueHandling.Ignore)]
        public string FontName { get; set; }

        [JsonProperty("text_size", NullValueHandling = NullValueHandling.Ignore)]
        public double? FontSize { get; set; }

        [JsonProperty("text_color", NullValueHandling = NullValueHandling.Ignore)]
        public string FontColor { get; set; }

        [JsonProperty("text_halo_color", NullValueHandling = NullValueHandling.Ignore)]
        public string TextHaloColor { get; set; } // 对应描边(光晕)颜色

        [JsonProperty("text_halo_width", NullValueHandling = NullValueHandling.Ignore)]
        public double? TextHaloWidth { get; set; } // 对应描边(光晕)宽度

        [JsonProperty("text_anchor", NullValueHandling = NullValueHandling.Ignore)]
        public string HorizontalAlignment { get; set; }

        [JsonProperty("visible", NullValueHandling = NullValueHandling.Ignore)]
        public string Visible { get; set; }
        // [JsonProperty("vertical_alignment", NullValueHandling = NullValueHandling.Ignore)]
        // public string VerticalAlignment { get; set; } // 如果 Python 不需要可以不导

        // =====================================
        // 【通用控制信息】
        // =====================================
        // 注意：如果你把 textField 提到了 Renderer 外层，这里就不用导出了。
        // 如果你的逻辑还需要在每个 Symbol 里存一份，就保留这行
        [JsonProperty("text_field", NullValueHandling = NullValueHandling.Ignore)]
        public string TextField { get; set; }
    }

    // 这里是记录每轮对话信息的
    public class ConversationSnapshot
    {
        [JsonProperty("round")]
        public int Round { get; set; }

        [JsonProperty("session_id")]
        public string SessionId { get; set; }

        [JsonProperty("user_message")]
        public string UserMessage { get; set; }

        [JsonProperty("ai_reply")]
        public string AiReply { get; set; }

        [JsonProperty("style_json")]
        public string StyleJsonContent { get; set; }

        [JsonProperty("timestamp")]
        public DateTime Timestamp { get; set; }
    }
}
