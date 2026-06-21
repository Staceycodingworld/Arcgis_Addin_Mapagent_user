using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MxdJsonExporter
{
    public partial class SettingPage : UserControl
    {
        // 用来接收传递上下文的
        private readonly MapRuntimeContext _runtime;
        private readonly MapStateManager _stateManager; // 用来设置状态的
        public SettingPage(MapRuntimeContext runtime)
        {
            InitializeComponent();
            if (runtime == null)
            {
                MessageBox.Show("MxdDockWindow: runtime is null (页面无法初始化)");
                return;
            }
            _runtime = runtime;            
            _stateManager = _runtime.StateManager;
        }

        private void background_CheckedChanged(object sender, EventArgs e)
        {
            // 将 sender 转换为 CheckBox 并获取当前勾选状态-- 这个是为了之后多check条件控制一件事使用
            bool isChecked = ((CheckBox)sender).Checked;

            if (isChecked)
            {
                // ✅ 已勾选，执行对应功能
                _stateManager.BackgroundAdded();
            }
            else
            {
                // ❌ 未勾选
                _stateManager.BackgroundRemoved();
            }
        }
    }
}
