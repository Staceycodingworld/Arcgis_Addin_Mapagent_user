using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Drawing;
using System.Data;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;
using ESRI.ArcGIS.ArcMapUI;
using System.IO;
using System.Runtime.InteropServices;

namespace MxdJsonExporter
{
    public partial class MainTabControl : UserControl
    {
        private MxdDockWindow aiPage;
        private StyleTransfer styleTransferPage;
        private IMxDocument _mxDoc;
        //private ImageLibraryPage imagePage = new ImageLibraryPage();
        private SettingPage settingPage;
        private UserControl currentPage = new UserControl();
        // 加载两个全局管理事件和状态；之后的状态要向下传递到这里，由他们管理起来
        private MapStateManager _stateManager;
        private MapEventWatcher _watcher;
        private MapRuntimeContext _runtime;
        private MapDesignerClient _mapClient;
        private MapDesignManager _mapDesigner;
        private object Hook;

        // 用来做UI中的停靠显示
        private System.Windows.Forms.ToolTip _toolTip;


        public MainTabControl()
        {
            InitializeComponent();
            _toolTip = new ToolTip
            {
                ShowAlways = true,
                AutoPopDelay = 8000,
                InitialDelay = 400,
                ReshowDelay = 200
            };

            _toolTip.SetToolTip(button1, "一语成图");
            _toolTip.SetToolTip(button3, "风格迁移");
            _toolTip.SetToolTip(button4, "设置");
        } 
        
        // ArcGIS运行时用,在构造函数中初始化MxDocument
        public MainTabControl(object hook) : this() // ← 复用无参构造，避免重复 InitializeComponent
        {
            //if (DesignMode) return;
            if (LicenseManager.UsageMode == LicenseUsageMode.Designtime)
                return;
            // 通过hook传递应用上下文，
            this.Hook = hook;
            _mxDoc = ArcMap.Application.Document as IMxDocument;            
            
        }

        private async void MainTabControl_Load(object sender, EventArgs e)
        {
            // 防止重复执行（有些情况下控件会重复触发 Load）
            try
            {
                if (_runtime == null)
                    await InitializeRuntimeAsync();
                else if (aiPage == null)
                    aiPage = new MxdDockWindow(_runtime, _mapDesigner, _mapClient);

                ShowPage(aiPage);
                button1.BackColor = SystemColors.ScrollBar;   // 当前按钮变深灰
                button3.BackColor = SystemColors.Control;  // 其他按钮恢复
                button4.BackColor = SystemColors.Control;

                FileLogger.Info(
                  $"Panel1 controls: {splitContainer1.Panel1.Controls.Count}\n" +
                  $"Top control: {(splitContainer1.Panel1.Controls.Count > 0 ? splitContainer1.Panel1.Controls[0].GetType().FullName : "none")}\n" +
                  $"aiPage size: {aiPage.Width}x{aiPage.Height}"
                );
                var proc = System.Diagnostics.Process.GetCurrentProcess();
                FileLogger.Info($"[GDI] 初始句柄数: {proc.HandleCount}");
                

            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "MainTabControl_Load Exception");
            }
        }

        private void LogGdiCount(string label)
        {
            var proc = System.Diagnostics.Process.GetCurrentProcess();
            FileLogger.Info($"[GDI] {label}: {proc.HandleCount}");
        }

        private void ShowPage(UserControl page)
        {
            // ✅ 防御性检查：防止异步初始化未完成时被调用
            if (page == null || splitContainer1?.Panel1 == null)
            {
                FileLogger.Warn($"[ShowPage] 忽略无效调用: page={page?.GetType().Name ?? "NULL"}");
                return;
            }

            if (currentPage == page) return;

            var oldPage = currentPage;
            currentPage = page;

            this.BeginInvoke(new Action(() =>
            {
                // ✅ 二次检查：BeginInvoke 延迟执行期间控件可能已释放
                if (page.IsDisposed || !IsHandleCreated) return;

                try
                {
                    splitContainer1.Panel1.SuspendLayout();
                    if (oldPage != null && splitContainer1.Panel1.Controls.Contains(oldPage))
                        splitContainer1.Panel1.Controls.Remove(oldPage);

                    page.Dock = DockStyle.Fill;
                    if (!splitContainer1.Panel1.Controls.Contains(page))
                        splitContainer1.Panel1.Controls.Add(page);

                    page.Visible = true;
                    splitContainer1.Panel1.ResumeLayout(true);

                    LogGdiCount("ShowPage 完成");
                }
                catch (ObjectDisposedException ex)
                {
                    FileLogger.Error("[ShowPage] 控件已释放", ex);
                }
            }));
        }

        // 初始化Runtime

        private async Task InitializeRuntimeAsync()
        {
            // 创建一个存储临时文件的文件夹
            string tempDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),"MxdAI");
            _stateManager = new MapStateManager(tempDir);
            // ✅ 先生成 sessionId，保证初始化就有会话
            _stateManager.StartNewSession();
            _watcher = new MapEventWatcher(_mxDoc, _stateManager);
            // 这个是用来在整个应用中传递上下文的
            _runtime = new MapRuntimeContext(
                ArcMap.Application,
                _mxDoc,
                _stateManager,
                tempDir,
                _watcher);           
       
            // 注册对于Arcmap事件的监听；
            _watcher.Bind(_mxDoc.FocusMap);
            _mapClient = new MapDesignerClient();
            // ✅ 主动做一次首次解析（不要等 OpenDocument）这里会创建会话id
            //// 这里加一个加载等待
            //// 先等 MXD 就绪
            //await WaitForMxdReadyAsync(10);
            //await _watcher.RefreshNowAsync(0);
            FileLogger.Info(
                "SessionId = " + _runtime.StateManager.CurrentSessionId
            );
            FileLogger.Info("currentMxdJson=" + _runtime.StateManager.CurrentStyleJson);
            // ✅ 2. 在 Runtime 完全就绪后，创建无状态业务服务
            // MapDesignManager 接收 Runtime 作为唯一的环境依赖
            _mapDesigner = new MapDesignManager(_runtime, _mapClient);
            // 所有对象就绪后，反向注入清理能力
            _watcher.ClearSessionAction = () => _mapDesigner.ResetDesignSessionAsync();
            
            // ✅ 3. 将 Manager 和 Runtime 都传给 UI
            // UI 通过 Manager 执行业务，通过 Runtime 读取当前状态（如 SessionId）
            // ✅ 一次性把所有页面挂载到 Panel1，而不只是当前页
            splitContainer1.Panel1.Controls.Clear();

            aiPage = new MxdDockWindow(_runtime, _mapDesigner, _mapClient);
            aiPage.Dock = DockStyle.Fill;

            styleTransferPage = new StyleTransfer(_runtime, _mapDesigner);
            styleTransferPage.Dock = DockStyle.Fill;

            settingPage = new SettingPage(_runtime);
            settingPage.Dock = DockStyle.Fill;

            // 全部加上，但只显示 aiPage
            splitContainer1.Panel1.Controls.Add(aiPage);
            splitContainer1.Panel1.Controls.Add(styleTransferPage);
            splitContainer1.Panel1.Controls.Add(settingPage);

            aiPage.Visible = true;
            styleTransferPage.Visible = false;
            settingPage.Visible = false;

            currentPage = aiPage;

            // 为这个风格迁移页定义事件
            SetupStyleTransferEvents();

            //// ====== 第二阶段：UI 就绪后，再安全地解析 MXD ======
            //try
            //{
            //    FileLogger.Info("[Init] 阶段2开始: 解析当前 MXD...");
            //    await _watcher.RefreshNowAsync(0);

            //    FileLogger.Info($"[Init] SessionId = {_runtime.StateManager.CurrentSessionId}");
            //    FileLogger.Info($"[Init] currentMxdJson length = {_runtime.StateManager.CurrentStyleJson?.Length ?? 0}");
            //}
            //catch (Exception ex)
            //{
            //    FileLogger.Error($"[Init] MXD 解析失败(非致命): {ex.Message}\n{ex.StackTrace}");
            //    // UI 已经展示，可以在界面上提示用户"地图数据加载失败，请手动刷新"
            //}

            // 【调试用】
            FileLogger.Info("_mxDoc is " + (_mxDoc == null ? "NULL" : "OK"));

            FileLogger.Info("FocusMap is " + (_mxDoc?.FocusMap == null ? "NULL" : "OK"));
        }
              

        /// <summary>
        /// 为 StyleTransfer 页面订阅 OnSwitchToChatRequested 事件
        /// 每次新创建 StyleTransfer 实例时都必须调用，否则事件失效
        /// </summary>
        private void SetupStyleTransferEvents()
        {
            styleTransferPage.OnSwitchToChatRequested += (imageId) =>
            {
                ShowPage(aiPage);
                button1.BackColor = SystemColors.ScrollBar;   // 当前按钮变深灰
                button3.BackColor = SystemColors.Control;  // 其他按钮恢复
                button4.BackColor = SystemColors.Control;

                aiPage?.ActivateStyleTransferMode(imageId);
            };
        }
        private void mxdDockWindow1_Load(object sender, EventArgs e)
        {

        }
       

        private void splitContainer1_Panel2_Paint(object sender, PaintEventArgs e)
        {

        }

        private void splitContainer1_Panel1_Paint(object sender, PaintEventArgs e)
        {

        }

        private void splitContainer1_Panel1_Paint_1(object sender, PaintEventArgs e)
        {

        }


        // ai页
        private void button1_Click(object sender, EventArgs e)
        {
            if (_runtime == null || string.IsNullOrEmpty(_runtime.StateManager?.CurrentSessionId))
            {
                MessageBox.Show("系统正在初始化，请稍后再试...");
                return;
            }

            ShowPage(aiPage);
            button1.BackColor = SystemColors.ScrollBar;   // 当前按钮变深灰
            button3.BackColor = SystemColors.Control;  // 其他按钮恢复
            button4.BackColor = SystemColors.Control;
        }

        // 风格迁移页
        private void button3_Click(object sender, EventArgs e)
        {
            if (_runtime == null) return;

            ShowPage(styleTransferPage);
            button3.BackColor = SystemColors.ScrollBar;
            button1.BackColor = SystemColors.Control;
            button4.BackColor = SystemColors.Control;

        }
        // 设置页
        private void button4_Click(object sender, EventArgs e)
        {
            if (_runtime == null || string.IsNullOrEmpty(_runtime.StateManager?.CurrentSessionId))
            {
                MessageBox.Show("系统正在初始化，请稍后再试...");
                return;
            }

            ShowPage(settingPage);
            button4.BackColor = SystemColors.ScrollBar;
            button1.BackColor = SystemColors.Control;
            button3.BackColor = SystemColors.Control;

        }

        private async void newchat_btn_Click(object sender, EventArgs e)
        {
            try
            {
                if (_stateManager == null || !_stateManager.HasStartedChat)
                    return;

                // ✅ 1. 先清空【旧】会话的服务端上下文
                if (_mapDesigner != null)
                    await _mapDesigner.ResetDesignSessionAsync(); // ⚠️ 注意这里必须加 await

                // ✅ 2. 再创建【新】会话
                _stateManager.StartNewSession();

                LogGdiCount("ClearChatPanel 前");
                aiPage?.ClearChatPanel();
                LogGdiCount("ClearChatPanel 后");
            }
            catch (Exception ex)
            {
                FileLogger.Error("[newchat_btn_Click] 异常", ex);
            }
        }
    }
}
