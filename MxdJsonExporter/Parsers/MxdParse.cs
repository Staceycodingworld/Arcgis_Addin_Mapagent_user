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
    public partial class MxdParse
    {
        private string _currentMxdJson = "";
        private void ConsoleLog(string msg)
        {
            Console.Write(msg);
        }
        // 辅助方法：计算地图中所有图层的总范围
        private IEnvelope CalculateTotalExtent(IMap map)
        {
            IEnvelope totalEnv = new EnvelopeClass() as IEnvelope; // 创建一个新的空Envelope
            bool hasValidExtent = false; // 标记是否至少找到一个有效范围

            for (int i = 0; i < map.LayerCount; i++)
            {
                ILayer layer = map.get_Layer(i);

                // 检查图层是否有有效的地理范围
                if (layer.AreaOfInterest != null && !layer.AreaOfInterest.IsEmpty)
                {
                    // Union 将当前图层的范围合并到总范围内
                    if (!hasValidExtent)
                    {
                        // 如果是第一个有范围的图层，直接复制其范围
                        totalEnv.SetEmpty();
                        totalEnv.Union(layer.AreaOfInterest);
                        hasValidExtent = true;
                    }
                    else
                    {
                        // 否则，将其范围与已有总范围进行合并
                        totalEnv.Union(layer.AreaOfInterest);
                    }
                }
                else
                {
                    ConsoleLog($"  - 图层 '{layer.Name}' 无有效范围或AreaOfInterest为空，跳过。\n");
                }
            }

            // 如果没有任何图层有有效范围，则返回一个空的Envelope
            if (!hasValidExtent)
            {
                totalEnv.SetEmpty();
            }

            return totalEnv;
        }


        public void ParseAndExportMxd(string mxd_path)
        {
            if (string.IsNullOrEmpty(mxd_path))
                throw new ArgumentException("MXD 路径不能为空");
            if (!File.Exists(mxd_path))
                throw new FileNotFoundException($"MXD 文件不存在: {mxd_path}");
            object totalenvelope = null;
            ConsoleLog($"开始打开 MXD 文件: {mxd_path}");
            // 2. 获取当前文档
            IMapDocument mapDoc = new MapDocumentClass();
            try
            {
                mapDoc.Open(mxd_path);
                if (mapDoc.MapCount == 0)
                    throw new InvalidOperationException("MXD 中没有地图");

                // 这里默认取第一个地图，你也可以根据名称选择
                IMap map = mapDoc.get_Map(0);
                ConsoleLog($"成功打开地图: {map.Name}");
                // 3. 计算地图总范围 (Envelope) - 使用新方法
                IEnvelope totalEnvelope = CalculateTotalExtent(map);
                if (totalEnvelope.IsEmpty)
                {
                    ConsoleLog("警告: 无法计算地图范围，可能是所有图层都为空或未定义范围。\n");
                }
                else
                {
                    ConsoleLog($"计算得到地图范围: XMin={totalEnvelope.XMin}, YMin={totalEnvelope.YMin}, XMax={totalEnvelope.XMax}, YMax={totalEnvelope.YMax}\n");
                }

                // 4. 创建一个简单的数据结构来存储 MXD 信息
                var mxdStructure = new
                {
                    MapName = map.Name,
                    spatial_reference = map.SpatialReference?.Name ?? "Unknown",
                    extent = new // 使用计算出的范围
                    {
                        xmin = totalEnvelope.IsEmpty ? (double?)null : totalEnvelope.XMin,
                        ymin = totalEnvelope.IsEmpty ? (double?)null : totalEnvelope.YMin,
                        xmax = totalEnvelope.IsEmpty ? (double?)null : totalEnvelope.XMax,
                        ymax = totalEnvelope.IsEmpty ? (double?)null : totalEnvelope.YMax
                    },
                    Layers = new List<object>(),
                    LayoutElements = new List<object>(),
                    Graph = new List<object>()
                };


                // 5. 遍历图层并收集信息
                for (int i = 0; i < map.LayerCount; i++)
                {
                    ILayer layer = map.get_Layer(i);
                    var layerInfo = ParseLayerInfo.ExtractLayerInfo(layer);
                    if (layerInfo != null)
                    {
                        mxdStructure.Layers.Add(layerInfo);
                    }
                    ConsoleLog($"已解析图层 {i}: {layer.Name} ({ParseLayerInfo.GetLayerType(layer)})\n");
                }

                // 5.1 提取整饰样式要素
                mxdStructure.LayoutElements.Add(ParseLayoutElements.ExportLayoutElements(mapDoc));

                // 5.2 提取统计图表添加
                mxdStructure.Graph.Add(ParseLayoutElements.ExtractChartRenderers(mapDoc));

                // 6. 生成 JSON 字符串
                string jsonString = JsonConvert.SerializeObject(mxdStructure, Formatting.Indented);
                _currentMxdJson = jsonString;

                //// 7. 获取当前文档的路径
                //string mxdPath = "";
                //ESRI.ArcGIS.Framework.ITemplates templates = ArcMap.Application.Templates;
                //if (templates != null && templates.Count > 0)
                //{
                //    // Templates 集合的第一个项（索引0）通常是当前打开的 MXD 文档的完整路径
                //    mxdPath = templates.get_Item(0);
                //}

                // 8. 判断是否是新建未保存的文档（未保存时它会返回 .mxt 模板文件，通常是 Normal.mxt）
                string defaultFileName = @"E:\Arcgis10.8\MXD_parse\广州地图(整饰和图表）.json";
                //string initialDirectory = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
                File.WriteAllText(defaultFileName, _currentMxdJson);
                //if (!string.IsNullOrEmpty(mxdPath) && mxdPath.EndsWith(".mxd", StringComparison.OrdinalIgnoreCase))
                //{
                //    // 已经保存过的合法 MXD
                //    defaultFileName = $"{System.IO.Path.GetFileNameWithoutExtension(mxdPath)}.json";
                //    initialDirectory = System.IO.Path.GetDirectoryName(mxdPath);
                //}
                //this.Invoke(new Action(() =>
                //{
                //    SaveFileDialog saveFileDialog = new SaveFileDialog
                //    {
                //        Filter = "JSON files (*.json)|*.json|All files (*.*)|*.*",
                //        FileName = defaultFileName,
                //        InitialDirectory = initialDirectory,
                //        Title = "导出 MXD 结构为 JSON"
                //    };

                //    if (saveFileDialog.ShowDialog() == DialogResult.OK)
                //    {
                //        try
                //        {
                //            File.WriteAllText(saveFileDialog.FileName, jsonString, System.Text.Encoding.UTF8);
                //            ConsoleLog($"\n✅ 解析完成! JSON 文件已保存至:\n{saveFileDialog.FileName}\n");
                //        }
                //        catch (Exception ex)
                //        {
                //            ConsoleLog($"❌ 保存文件时发生错误: {ex.Message}\n");
                //        }
                //    }
                //    else
                //    {
                //        ConsoleLog($"用户取消了保存操作。\n");
                //    }
                //}));
            }
            finally
            {
                if (mapDoc != null)
                    // COM对象需要释放资源
                    Marshal.ReleaseComObject(mapDoc);
            }

            

            

        }

        
    }
}
