using ESRI.ArcGIS.ArcMapUI;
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
        public void RefreshMap()
        {
            MxDocument.ActiveView.Refresh();
            MxDocument.UpdateContents();
        }
    }
}
