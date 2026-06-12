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

namespace MxdJsonExporter
{
    public partial class MainTabControl : UserControl
    {
        private MxdDockWindow aiPage;
        private StyleTransfer styleTransferPage;
        private IMxDocument _mxDoc;
        //private ImageLibraryPage imagePage = new ImageLibraryPage();
        //private SettingPage settingPage = new SettingPage();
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
            //// ✅ 核心：将 Hook 传递给设计器拖入的子控件          
            //if (mxdDockWindow1 != null)
            //{
            //    mxdDockWindow1.Hook = hook;
            //}

            // TODO: 其他依赖 Hook 的 Tab 初始化逻辑放这里
            // InitializeTabs();
        }

        private async void MainTabControl_Load(object sender, EventArgs e)
        {
            // 防止重复执行（有些情况下控件会重复触发 Load）
            try
            {
                if (_runtime == null)
                    await InitializeRuntimeAsync();
                else if (aiPage == null)
                    aiPage = new MxdDockWindow(_runtime, _mapDesigner);

                ShowPage(aiPage);
                MessageBox.Show(
                  $"Panel1 controls: {splitContainer1.Panel1.Controls.Count}\n" +
                  $"Top control: {(splitContainer1.Panel1.Controls.Count > 0 ? splitContainer1.Panel1.Controls[0].GetType().FullName : "none")}\n" +
                  $"aiPage size: {aiPage.Width}x{aiPage.Height}"
                );
            }
            catch (Exception ex)
            {
                MessageBox.Show(ex.ToString(), "MainTabControl_Load Exception");
            }
        }

        private void ShowPage(UserControl page)
        {
            if (currentPage == page)
                return;

            splitContainer1.Panel1.Controls.Clear();
            // 页面自适应容器的思想
            page.Dock = DockStyle.Fill;
            splitContainer1.Panel1.Controls.Add(page);
            currentPage = page;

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
            //// 将事件监听器注册到runtime
            //_runtime.EventWatcher = _watcher;
            // 注册对于Arcmap事件的监听；
            _watcher.Bind(_mxDoc.FocusMap);
            _mapClient = new MapDesignerClient();
            // ✅ 主动做一次首次解析（不要等 OpenDocument）这里会创建会话id
            await _watcher.RefreshNowAsync(0);
            FileLogger.Info(
                "SessionId = " + _runtime.StateManager.CurrentSessionId
            );
            // ✅ 2. 在 Runtime 完全就绪后，创建无状态业务服务
            // MapDesignManager 接收 Runtime 作为唯一的环境依赖
            _mapDesigner = new MapDesignManager(_runtime, _mapClient);
            // 所有对象就绪后，反向注入清理能力
            _watcher.ClearSessionAction = () => _mapDesigner.ResetDesignSessionAsync();
            // ✅ 3. 将 Manager 和 Runtime 都传给 UI
            // UI 通过 Manager 执行业务，通过 Runtime 读取当前状态（如 SessionId）
            if (aiPage == null)
                aiPage = new MxdDockWindow(_runtime, _mapDesigner);
            // 在这里先实例化一下风格迁移页只是还没加载。
            styleTransferPage = new StyleTransfer(_runtime, _mapDesigner);

            ShowPage(aiPage);

            // 为这个风格迁移页定义事件
            styleTransferPage.OnSwitchToChatRequested += (imageId) =>
            {
                // 执行切换
                ShowPage(aiPage);
                // 2. 切换后，通知 aiPage 更新自身状态，并将 imageId 传递进去
                aiPage?.ActivateStyleTransferMode(imageId);
            };

            // 【调试用】
            FileLogger.Info("_mxDoc is " + (_mxDoc == null ? "NULL" : "OK"));

            FileLogger.Info("FocusMap is " + (_mxDoc?.FocusMap == null ? "NULL" : "OK"));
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
            // ✅ 防御性检查：确保 runtime 和 aiPage 都已就绪
            if (_runtime == null || string.IsNullOrEmpty(_runtime.StateManager?.CurrentSessionId))
            {
                MessageBox.Show("系统正在初始化，请稍后再试...");
                return;
            }

            if (aiPage == null)
                aiPage = new MxdDockWindow(_runtime, _mapDesigner);

            ShowPage(aiPage);

        }
        // 风格迁移页
        private void button3_Click(object sender, EventArgs e)
        {
            if (styleTransferPage == null)
                styleTransferPage = new StyleTransfer(_runtime, _mapDesigner);

            ShowPage(styleTransferPage);

        }
        // 设置页
        private void button4_Click(object sender, EventArgs e)
        {

        }
    }
}
