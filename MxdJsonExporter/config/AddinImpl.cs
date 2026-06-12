using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MxdJsonExporter
{
    public class AddinImpl : ESRI.ArcGIS.Desktop.AddIns.DockableWindow
    {
        //private MxdDockWindow m_windowUI;
        private MainTabControl m_windowUI;

        public AddinImpl()
        {
        }

        protected override IntPtr OnCreateChild()
        {
            //m_windowUI = new MxdDockWindow(this.Hook);
            m_windowUI = new MainTabControl(this.Hook);
            return m_windowUI.Handle;
        }

        protected override void Dispose(bool disposing)
        {
            if (m_windowUI != null)
                m_windowUI.Dispose();

            base.Dispose(disposing);
        }

    }
}
