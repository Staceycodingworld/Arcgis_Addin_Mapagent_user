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
        private bool _isLoadingSettings = false;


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

            // ✅ 启动时：从 Settings 读取上次保存的值，回填到 UI
            LoadSettings();
        }

        /// <summary>
        /// 从持久化存储读取设置，回填到控件和 _stateManager
        /// </summary>
        private void LoadSettings()
        {
            _isLoadingSettings = true;
            try
            {
                textBox1.Text = Properties.Settings.Default.ApiKey ?? "";
                llmModel_textBox.Text = Properties.Settings.Default.LlmModel ?? "";
                llmUrl_textBox.Text = Properties.Settings.Default.LlmUrl ?? "";
                portSet_textBox.Text = Properties.Settings.Default.PortUrl ?? "";

                _stateManager._apiKey = textBox1.Text;
                _stateManager._llmodel = llmModel_textBox.Text;
                _stateManager._llmUrl = llmUrl_textBox.Text;
                _stateManager._portUrl = portSet_textBox.Text;
            }
            finally
            {
                _isLoadingSettings = false;
            }
        }

        /// <summary>
        /// 保存设置到持久化存储
        /// </summary>
        private void SaveSettings()
        {
            Properties.Settings.Default.ApiKey = textBox1.Text;
            Properties.Settings.Default.LlmModel = llmModel_textBox.Text;
            Properties.Settings.Default.LlmUrl = llmUrl_textBox.Text;
            Properties.Settings.Default.PortUrl = portSet_textBox.Text;
            Properties.Settings.Default.Save();  // ✅ 关键：写入磁盘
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

        private void textBox1_TextChanged(object sender, EventArgs e)
        {
            if (_isLoadingSettings) return;
            _stateManager._apiKey = textBox1.Text;
            SaveSettings();  // ✅ 每次修改都保存

        }

        

        private void llmModel_textBox_TextChanged(object sender, EventArgs e)
        {
            if (_isLoadingSettings) return;
            _stateManager._llmodel = llmModel_textBox.Text;
            SaveSettings();
        }

        private void default_button_Click(object sender, EventArgs e)
        {

            llmModel_textBox.Text = "deepseek-chat";
            llmUrl_textBox.Text = "https://api.deepseek.com/v1";          
        }

        private void llmUrl_textBox_TextChanged(object sender, EventArgs e)
        {
            if (_isLoadingSettings) return;
            _stateManager._llmUrl = llmUrl_textBox.Text;
            SaveSettings();
        }

        private void portSet_textBox_TextChanged(object sender, EventArgs e)
        {
            if (_isLoadingSettings) return;
            _stateManager._portUrl = portSet_textBox.Text;
            SaveSettings();
        }
    }
}
