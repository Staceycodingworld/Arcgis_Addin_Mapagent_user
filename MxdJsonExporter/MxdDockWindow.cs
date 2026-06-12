using System;
using System.Collections.Generic;
using System.Windows.Forms;
using System.IO;
using System.Linq;
using System.Threading.Tasks;
using ESRI.ArcGIS.ArcMapUI;
using ESRI.ArcGIS.Carto;
using ESRI.ArcGIS.Desktop.AddIns;
using ESRI.ArcGIS.Geometry;
using Newtonsoft.Json; // 需要通过 NuGet 安装此库
using ESRI.ArcGIS.Framework;
using ESRI.ArcGIS.ADF.CATIDs;
using System.Net.Http;
using Newtonsoft.Json.Linq;
using ESRI.ArcGIS.Geodatabase;
using System.Drawing;

namespace MxdJsonExporter
{
    /// <summary>
    /// Designer class of the dockable window add-in. It contains user interfaces that
    /// make up the dockable window.
    /// </summary>
    public partial class MxdDockWindow : UserControl
    {
        // 添加这行：定义一个全局的 HttpClient 实例
        private static readonly HttpClient httpClient = new HttpClient();
        // 定义一个私有标志位，记录当前是否处于“风格迁移”返回模式
        private bool _isStyleTransferMode = false;
        private string _currentImageId; // 用于暂存传过来的 image_id
        private readonly MapStateManager _stateManager;
        private readonly IMxDocument _mxDoc;
        // 用来接收传递上下文的
        private readonly MapRuntimeContext _runtime;
        private readonly MapDesignManager _mapDesigner;
        public MxdDockWindow(MapRuntimeContext runtime, MapDesignManager mapDesigner)
        {

            InitializeComponent();
            FileLogger.Info("MxdDockWindow Controls.Count = " + this.Controls.Count);
            if (runtime == null)
            {
                MessageBox.Show("MxdDockWindow: runtime is null (页面无法初始化)");
                return;
            }
            _runtime = runtime;
            _mxDoc = _runtime.MxDocument;
            _stateManager = _runtime.StateManager;
            _mapDesigner = mapDesigner;
            // ✅ UI 订阅基础设施的事件
            _runtime.EventWatcher.DocumentClosed += OnDocumentClosedAsync;

            // 绑定窗口缩放的自适应
            this.flowLayoutPanel1.Resize += (s, e) => {
                // 窗口大小变化时，重新计算所有气泡的MaximumSize
                int maxW = flowLayoutPanel1.ClientSize.Width - flowLayoutPanel1.Padding.Horizontal - 20;
                if (maxW < 100) maxW = 100;

                foreach (Panel p in flowLayoutPanel1.Controls.OfType<Panel>())
                {
                    p.Width = maxW + 10;
                    if (p.Controls.Count > 0 && p.Controls[0] is Label lbl)
                    {
                        lbl.MaximumSize = new Size(maxW, 0);
                    }
                }
            };
            // ⚠️ 注意：不要在构造函数里写依赖 Hook 的逻辑
            // 因为此时 Hook 还是 null，且 DesignMode 判断在嵌套控件中可能不准确
        }

        private void OnDocumentClosedAsync(object sender, EventArgs e)
        {
            // ✅ 使用你已封装的安全方法，自动处理跨线程、Dispose、句柄未创建
            SafeBeginInvoke(async () =>
            {
                try
                {
                    await _mapDesigner.ResetDesignSessionAsync();
                    FileLogger.Info("[UI] 文档关闭事件已处理，会话已清理");
                }
                catch (Exception ex)
                {
                    // ⚠️ async void 中的异常必须手动捕获，否则会导致进程崩溃
                    FileLogger.Error("[UI] 处理文档关闭事件时发生异常", ex);
                }
            });
        }

        // ✅ 【至关重要】防止内存泄漏和野指针
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                // 取消订阅，否则 DockWindow 关闭后 Watcher 仍持有引用
                if (_runtime?.EventWatcher != null)
                    _runtime.EventWatcher.DocumentClosed -= OnDocumentClosedAsync;

                components?.Dispose();
            }
            base.Dispose(disposing);
        }

        // ----------------------------
        // UI 安全调用封装（防 Dispose/未创建句柄）
        // ----------------------------
        private void SafeInvoke(Action action)
        {
            if (action == null) return;
            if (IsDisposed) return;

            try
            {
                if (InvokeRequired)
                {
                    if (IsHandleCreated) Invoke(action);
                }
                else
                {
                    action();
                }
            }
            catch (ObjectDisposedException)
            {
                // 控件已销毁，忽略
            }
            catch (InvalidOperationException)
            {
                // 句柄未创建/线程已退出等，忽略或记录
            }
        }
        private void SafeBeginInvoke(Action action)
        {
            if (action == null) return;
            if (IsDisposed) return;

            try
            {
                if (IsHandleCreated)
                    BeginInvoke(action);
            }
            catch (ObjectDisposedException) { }
            catch (InvalidOperationException) { }
        }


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
        /// <summary>
        /// Implementation class of the dockable window add-in. It is responsible for 
        /// creating and disposing the user interface class of the dockable window.
        /// </summary>

        /// <summary>
        /// 供外部调用的方法：设置AI页面的特定状态
        /// </summary>
        public void ActivateStyleTransferMode(string imageId)
        {
            _isStyleTransferMode = true;
            _currentImageId = imageId; // ✅ 保存 image_id

            // ✅ 1. 改变输入框的情况

            if (txtUserInput != null) // 假设你的输入框叫 txtInput
            {
                txtUserInput.Text = "应用当前图片的风格迁移...";
                txtUserInput.Focus();
            }
        }       

        private void ConsoleLog(string msg)
        {
            Console.Write(msg);
        }

        // 这个部分是动态添加数据形成bubble效果
        private Panel CreateChatBubble(string text, bool isUser)
        {
            // ✅ 动态计算最大宽度：面板可用宽度 - 左右Padding - 左右Margin - 安全余量
            int maxBubbleWidth = flowLayoutPanel1.ClientSize.Width
                                 - flowLayoutPanel1.Padding.Horizontal
                                 - 20; // 20为Panel.Margin.Horizontal + 安全余量

            // 防止窗口过窄时出现负数或极小值
            if (maxBubbleWidth < 100) maxBubbleWidth = 100;

            // 1️⃣ 创建 Label
            Label lbl = new Label();
            lbl.Text = text;
            lbl.AutoSize = true;
            lbl.MaximumSize = new Size(maxBubbleWidth, 0); // ✅ 动态宽度，杜绝溢出
            lbl.Padding = new Padding(10);
            lbl.BackColor = isUser ? Color.LightGray : Color.LightGreen;
            lbl.ForeColor = isUser ? Color.Black : Color.Black;
            lbl.Font = new Font("Segoe UI", 10F);
            lbl.TextAlign = ContentAlignment.MiddleLeft;

            // 2️⃣ 创建 Panel 包裹 Label
            Panel panel = new Panel();
            panel.AutoSize = true;
            panel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            panel.Padding = new Padding(5);
            panel.Margin = new Padding(5);
            panel.Controls.Add(lbl);

            // ✅ 关键：让Panel占满整行宽度，这样内部Label才能正确换行
            panel.Width = maxBubbleWidth + 10;
            panel.Controls.Add(lbl);

            // ✅ 通过Dock实现左右对齐（FlowLayoutPanel中Dock会占据当前行的剩余空间）
            panel.Dock = isUser ? DockStyle.Right : DockStyle.Left;

            return panel;
        }
       
        
        private void UpdateSendButtonState()
        {
            // SessionId 没准备好 => 禁用
            bool sessionReady = !string.IsNullOrEmpty(_stateManager?.CurrentSessionId);

            // 你也可以叠加其他条件
            bool styleReady = !string.IsNullOrEmpty(_stateManager?.CurrentStyleJsonPath);

            btnSend.Enabled = sessionReady && styleReady;
        }


        // 注意Manager必须是类级别的字段，绝不能放在
        private async void btnSend_Click(object sender, EventArgs e)
        {
            string userMessage = this.txtUserInput.Text.Trim();
            //string _pythonExePath = "D:/python3/python.exe";
            //string _adapterScriptPath = @"D:\项目\广东省地图院\一阶段测试code\carto_map\Adapter\CartoStyleConverter.py";
            if (string.IsNullOrEmpty(_stateManager.CurrentStyleJsonPath))
            {
                FileLogger.Info("\n⚠️ 错误: 请先点击提取 MXD 数据！");
                return;
            }
            if (string.IsNullOrEmpty(userMessage))
            {
                FileLogger.Info("\n⚠️ 错误: 请输入制图需求！");
                return;
            }
            // SessionId 还没准备好，按钮理应被禁用
            string sessionId = _runtime.StateManager.CurrentSessionId;
            if (string.IsNullOrEmpty(sessionId))
            {
                // ✅ 可能是时序问题，尝试短暂等待后重新获取
                await Task.Delay(500);
                sessionId = _runtime.StateManager.CurrentSessionId;

                if (string.IsNullOrEmpty(sessionId))
                {
                    FileLogger.Info("\n⚠️ 错误: 会话尚未就绪，请稍等...");
                    return;
                }
            }
            // 1. 用户消息
            Panel userBubble = CreateChatBubble(userMessage, true);
            flowLayoutPanel1.Controls.Add(userBubble);
            flowLayoutPanel1.ScrollControlIntoView(userBubble);

            // 在这里应该再清理一下输入框
            txtUserInput.Clear();
            this.btnSend.Enabled = false;

            FileLogger.Info($"\n我: {userMessage}");
            FileLogger.Info("系统: 正在思考并呼叫 Python 后端...");

            // 1. 直接调用写好的类发送usermessage
            try
            {
                // ==========================================
                // 【关键修改】：这种部分通过runtime上下文传递
                // ==========================================
                var arcMapApp = _runtime.ArcMapApp;

                // 确保你已经把 MapDesignManager 的构造函数改成了接收 IApplication (见上一条回复)
                //var manager = new MapDesignManager(_runtime);

                // 添加占位气泡
                Panel aiBubble = CreateChatBubble("正在构建，请稍等.....", false);
                flowLayoutPanel1.Controls.Add(aiBubble);
                flowLayoutPanel1.ScrollControlIntoView(aiBubble);
                // 承接bubble中要放的信息
                string aiReply;
                // 【打补丁】这里是全流程串起来的
                // 所有关于状态管理的都放在statemanager
                // 所有button click之后的逻辑都放在这里
                if (_isStyleTransferMode && !string.IsNullOrEmpty(_currentImageId))
                {
                    if (!_stateManager.HasStartedChat)
                    {
                        // 用户第一次发送消息，AI正式开始对话
                        aiReply = await _mapDesigner.StartStyleTransfer(_currentImageId);

                        // 标记对话已开始
                        _stateManager.MarkChatStarted();
                        // 每次执行完要给这两个重新置空，只有在其它页面点击触发了才会再传入值
                        _isStyleTransferMode = false;
                        _currentImageId = null;

                    }
                    else
                    {
                        // 已经开始过风格迁移，现在是继续迁移
                        aiReply = await _mapDesigner.ContinueStyleTransfer(_currentImageId);
                        _isStyleTransferMode = false;
                        _currentImageId = null;
                    }
                }
                else
                {
                    if (!_stateManager.HasStartedChat)
                    {
                        // 用户第一次发送消息，AI正式开始对话
                        aiReply = await _mapDesigner.RunFullPipelineAsync(userMessage);

                        // 标记对话已开始
                        _stateManager.MarkChatStarted();
                    }
                    else
                    {
                        // 已经开始对话，后续消息继续 refine
                        aiReply = await _mapDesigner.RefineMapStyleAsync(userMessage);
                    }
                }


                // AI气泡
                // 确保在UI线程上执行，增加防御性编程
                SafeInvoke(() =>
                {
                    if (aiBubble.Controls.Count > 0 && aiBubble.Controls[0] is Label lbl)
                    {
                        int maxW = flowLayoutPanel1.ClientSize.Width - flowLayoutPanel1.Padding.Horizontal - 20;
                        if (maxW < 100) maxW = 100;

                        lbl.MaximumSize = new Size(maxW, 0);
                        lbl.Text = aiReply;
                        lbl.AutoSize = true;
                    }
                    flowLayoutPanel1.ScrollControlIntoView(aiBubble);
                });
                // 4️⃣ 滚动到最新消息
                flowLayoutPanel1.ScrollControlIntoView(aiBubble);

            }
            catch (Exception ex)
            {
                Panel errorBubble =
                CreateChatBubble(
                    "发生错误：" + ex.Message,
                    false);

                flowLayoutPanel1.Controls.Add(errorBubble);
            }
            finally
            {
                btnSend.Enabled = true;               
            }

        }

        private void txtLog_TextChanged(object sender, EventArgs e)
        {

        }

        private void txtUserInput_TextChanged(object sender, EventArgs e)
        {

        }

        private void flowLayoutPanel1_Paint(object sender, PaintEventArgs e)
        {

        }

        private void txtUserInput_TextChanged_1(object sender, EventArgs e)
        {

        }
    }
}
