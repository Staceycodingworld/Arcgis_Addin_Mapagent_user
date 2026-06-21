using ESRI.ArcGIS.ArcMapUI;
using ESRI.ArcGIS.Carto;
using ESRI.ArcGIS.Geometry;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MxdJsonExporter
{
    public class ParseMxdui
    {        
        private string GetWorkspaceDir()
        {
            // 推荐：LocalAppData 下做一个应用专属工作区
            string baseDir = System.IO.Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MxdJsonExporter",
                "workspace"
            );

            Directory.CreateDirectory(baseDir);
            return baseDir;
        }

        private string SaveJsonToTempFile(string json)
        {
            string workspace = GetWorkspaceDir();

            // 文件名：MapName + 时间戳，避免覆盖
            string ts = DateTime.Now.ToString("yyyyMMdd_HHmmss");
            string fileName = $"mxd_export_{ts}.json";

            string fullPath = System.IO.Path.Combine(workspace, fileName);
            File.WriteAllText(fullPath, json, System.Text.Encoding.UTF8);
            return fullPath;
        }
        // 用于后台计算结果返回
        private sealed class ExportResult
        {
            public string JsonString { get; set; }
            public string DefaultFileName { get; set; }
            public string InitialDirectory { get; set; }
        }
        private void ConsoleLog(string msg)
        {
            Console.Write(msg);
        }
        public static object ParseMxdToStructure(IMxDocument mxDoc)
        {          

            // 兜底 ArcMap.Document
            if (mxDoc == null)
            {
                try { mxDoc = ArcMap.Document as IMxDocument; } catch { }
            }

            if (mxDoc == null || mxDoc.FocusMap == null)
            {
                Console.WriteLine("错误: 当前没有活动的地图文档。\n");
                return null;
            }

            IMap map = mxDoc.FocusMap;

            Console.WriteLine($"开始解析地图 '{map.Name}'...\n");

            IEnvelope totalEnvelope = CalculateTotalExtent(map);

            var mxdStructure = new
            {
                MapName = map.Name,
                spatial_reference = map.SpatialReference?.Name ?? "Unknown",
                extent = new
                {
                    xmin = totalEnvelope == null || totalEnvelope.IsEmpty ? (double?)null : totalEnvelope.XMin,
                    ymin = totalEnvelope == null || totalEnvelope.IsEmpty ? (double?)null : totalEnvelope.YMin,
                    xmax = totalEnvelope == null || totalEnvelope.IsEmpty ? (double?)null : totalEnvelope.XMax,
                    ymax = totalEnvelope == null || totalEnvelope.IsEmpty ? (double?)null : totalEnvelope.YMax
                },
                Layers = new List<object>()
            };

            for (int i = 0; i < map.LayerCount; i++)
            {
                ILayer layer = map.get_Layer(i);

                var layerInfo = ParseLayerInfo.ExtractLayerInfo(layer);
                if (layerInfo != null)
                    mxdStructure.Layers.Add(layerInfo);

                Console.WriteLine($"已解析图层 {i}: {layer.Name} ({ParseLayerInfo.GetLayerType(layer)})\n");
            }
            // ★ 硬编码完整的底图图层（等价于一个有面符号的 feature layer）
            // 这里可以用一个全局的状态变量通过设置来判断是否需要加底图
            mxdStructure.Layers.Add(new
            {
                name = "basemap",
                type = "FeatureLayer",
                visible = true,
                children = new List<object>(),
                feature_count = 0,
                geometry_type = "polygon",
                renderer = new
                {
                    types = "Simple",
                    fill_color = "RGB(255,255,255)",     // 默认白色，AI 可以改
                    fill_outline_color = "Unknown",
                    fill_outline_width = 0.0
                }
            });

            return mxdStructure;
        }        


        private static IEnvelope CalculateTotalExtent(IMap map)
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
                    Console.WriteLine($"  - 图层 '{layer.Name}' 无有效范围或AreaOfInterest为空，跳过。\n");
                }
            }

            // 如果没有任何图层有有效范围，则返回一个空的Envelope
            if (!hasValidExtent)
            {
                totalEnv.SetEmpty();
            }

            return totalEnv;
        }

    }
}
