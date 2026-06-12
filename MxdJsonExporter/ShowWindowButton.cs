using System;
using System.Runtime.InteropServices;
using ESRI.ArcGIS.ArcMapUI;
using ESRI.ArcGIS.Carto;
using ESRI.ArcGIS.Desktop.AddIns;
using ESRI.ArcGIS.esriSystem;
using ESRI.ArcGIS.Framework;

namespace MxdJsonExporter
{
    public class ShowWindowButton : ESRI.ArcGIS.Desktop.AddIns.Button
    {
        public ShowWindowButton()
        {
        }

        protected override void OnClick()
        {
            //
            //  TODO: Sample code showing how to access button host
            //
            try
            {
                // 创建 UID，其 Value 必须与 Config.esriaddinx 中的 DockableWindow id 匹配
                UID dockWinID = new UIDClass();
                dockWinID.Value = "WHU_MxdJsonExporter_MapAgent";

                // 从 ArcMap 应用程序获取停靠窗口管理器，并找到对应的窗口
                IDockableWindow dockWindow = ArcMap.DockableWindowManager.GetDockableWindow(dockWinID);

                if (dockWindow != null)
                {
                    // 显示窗口，true 表示激活窗口
                    dockWindow.Show(true);
                }
                else
                {
                    System.Windows.Forms.MessageBox.Show("错误：无法找到停靠窗口。请检查配置文件 ID 是否正确。", "错误", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
                }
            }
            catch (Exception ex)
            {
                System.Windows.Forms.MessageBox.Show($"打开窗口时发生错误: {ex.Message}", "错误", System.Windows.Forms.MessageBoxButtons.OK, System.Windows.Forms.MessageBoxIcon.Error);
            }
        }
        protected override void OnUpdate()
        {
            Enabled = ArcMap.Application != null;
        }
    }

}
