using ESRI.ArcGIS.ArcMapUI;
using ESRI.ArcGIS.Carto;
using ESRI.ArcGIS.Framework;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MxdJsonExporter
{
    public class MapRuntimeContext
    {
        // 这里现在要形成一个统一依赖入口

        public MapEventWatcher EventWatcher { get; }
        public IApplication ArcMapApp { get; }
        public IMxDocument MxDocument { get; }
        public string WorkspaceDir { get; }
        public MapStateManager StateManager { get; }

        public MapRuntimeContext(
            IApplication app,
            IMxDocument mxDoc,
            MapStateManager stateManager,
            string workspace,
            MapEventWatcher watcher)
        {
            ArcMapApp = app;
            MxDocument = mxDoc;
            StateManager = stateManager;
            WorkspaceDir = workspace;
            EventWatcher = watcher;
        }

        // 涉及到上下文的修改的这种，这是一个刷新地图的
        //public void RefreshMap()
        //{
        //    MxDocument.ActiveView.Refresh();
        //    MxDocument.UpdateContents();
        //}
        public void RefreshMap()
        {
            try
            {
                MxDocument.UpdateContents();

                // ❌ 删除 ActiveView.Refresh() — 这会创建一个新的"缓存代"
                //     ArcMap 只允许 ≈3 代，超过则显示缓存崩溃。
                //
                // ✅ 改用 PartialRefresh，它不会创建新的缓存代，
                //    只是让 ArcMap 用当前渲染器重新绘制已失效的 tile。

                IActiveView av = MxDocument.ActiveView;
                av.PartialRefresh(esriViewDrawPhase.esriViewGeography, null, null);

            }
            catch (Exception ex)
            {
                System.Diagnostics.Trace.WriteLine($"[RefreshMap] 刷新失败: {ex.Message}");
            }
        }
    }
}
