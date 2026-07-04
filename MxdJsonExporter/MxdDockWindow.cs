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
using System.Threading;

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
        // 由于所有的交互都在这个页面，所以在这个页面定义是什么交互模式，现在是本地图片风格迁移
        private bool _isUploadStyleTransfer = false;
        private readonly MapStateManager _stateManager;
        private readonly IMxDocument _mxDoc;
        // 用来接收传递上下文的
        private readonly MapRuntimeContext _runtime;
        private readonly MapDesignManager _mapDesigner;
        // 后端 AI 智能体的客户端
        private readonly MapDesignerClient _aiClient;

        public MxdDockWindow(MapRuntimeContext runtime, MapDesignManager mapDesigner, MapDesignerClient aiClient )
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
            _aiClient = aiClient;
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

            // 2. 更新 UI (防御性编程)
            SafeInvoke(() =>
            {
                if (txtUserInput != null)
                {
                    txtUserInput.Text = $"[风格迁移指令] 已选图片: {imageId}";
                    txtUserInput.Focus();
                }
                // 这里可以触发自动发送，或者仅仅等待用户点击发送按钮
                // 如果要自动发送，调用 PerformSendMessageAsync()
            });
        }       

        private void ConsoleLog(string msg)
        {
            Console.Write(msg);
        }

        // 这个部分是动态添加数据形成bubble效果
        private Panel CreateChatBubble(string text, bool isUser, int? round = null)
        {
            int maxBubbleWidth = flowLayoutPanel1.ClientSize.Width
                                 - flowLayoutPanel1.Padding.Horizontal
                                 - 50;

            // 1️⃣ 创建消息 Label
            Label lbl = new Label();
            lbl.Text = text;
            lbl.AutoSize = true;
            lbl.MaximumSize = new Size(maxBubbleWidth, 0);
            lbl.Padding = new Padding(8);
            lbl.Margin = new Padding(0);              // ✅ 改为0，不额外占宽度
            lbl.BackColor = isUser ? Color.LightGray : Color.Green;
            lbl.ForeColor = isUser ? Color.Black : Color.White;
            lbl.Font = new Font("Segoe UI", 10F);
            lbl.TextAlign = ContentAlignment.MiddleLeft;

            // 2️⃣ 创建头像
            PictureBox avatar = new PictureBox();
            avatar.Image = isUser ? Properties.Resources.label_user : Properties.Resources.label_robot2;
            avatar.Size = new Size(25, 25);
            avatar.SizeMode = PictureBoxSizeMode.Zoom;
            avatar.BackColor = Color.Transparent;
            avatar.Margin = new Padding(0, 3, 0, 3);

            // 3️⃣ 内容区
            TableLayoutPanel contentPanel = new TableLayoutPanel();
            contentPanel.AutoSize = true;
            contentPanel.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            contentPanel.Padding = new Padding(0);    // ✅ 改为0
            contentPanel.Margin = new Padding(0);     // ✅ 改为0
            contentPanel.ColumnCount = 1;
            contentPanel.RowCount = isUser ? 1 : 2;
            contentPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            if (!isUser)
            {
                contentPanel.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            }
            contentPanel.Controls.Add(lbl, 0, 0);

            if (!isUser)
            {
                LinkLabel linkRollback = new LinkLabel();
                linkRollback.Text = "重置";
                linkRollback.AutoSize = true;
                linkRollback.Font = new Font("Segoe UI", 10F);

                // ✅ 新增：默认禁用，防止在请求完成前被误点
                linkRollback.Enabled = false;
                linkRollback.LinkColor = Color.Gray;       // 灰色表示不可用
                linkRollback.DisabledLinkColor = Color.Gray;

                linkRollback.LinkColor = Color.Blue;
                linkRollback.ActiveLinkColor = Color.DarkBlue;
                linkRollback.LinkBehavior = LinkBehavior.HoverUnderline;
                linkRollback.Margin = new Padding(0);
                linkRollback.Padding = new Padding(10, 0, 10, 2);
                linkRollback.Dock = DockStyle.Right;
                contentPanel.Controls.Add(linkRollback, 0, 1);

                // ✅ 核心改动：直接把 round 存在 LinkLabel 自己的 Tag 里
                linkRollback.Tag = round.Value;
                // ✅ 增加 Tag 空值防护
                // ✅ Click 事件不再需要爬 Parent 树
                linkRollback.Click += (s, e) =>
                {
                    var link = (LinkLabel)s;
                    if (!link.Enabled || link.Tag == null) return;

                    int targetRound = (int)((LinkLabel)s).Parent.Parent.Parent.Tag;
                    RollbackToRound(targetRound);
                };
            }

            // 4️⃣ 头像 + 内容区
            TableLayoutPanel bubbleContent = new TableLayoutPanel();
            bubbleContent.AutoSize = true;
            bubbleContent.AutoSizeMode = AutoSizeMode.GrowAndShrink;
            bubbleContent.ColumnCount = 1;
            bubbleContent.RowCount = 2;
            bubbleContent.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bubbleContent.RowStyles.Add(new RowStyle(SizeType.AutoSize));
            bubbleContent.Margin = new Padding(0);
            bubbleContent.Padding = new Padding(0);

            // ✅ 两边都是：头像在上面一行，内容在下面一行
            bubbleContent.Controls.Add(avatar, 0, 0);       // 第0行：头像
            bubbleContent.Controls.Add(contentPanel, 0, 1);  // 第1行：消息内容

            // ✅ 对齐方式：通过 Anchor 控制
            if (isUser)
            {
                // 用户：都右对齐
                avatar.Anchor = AnchorStyles.Right;
                contentPanel.Anchor = AnchorStyles.Right;
            }
            else
            {
                // AI：都左对齐
                avatar.Anchor = AnchorStyles.Left;
                contentPanel.Anchor = AnchorStyles.Left;
            }

            // 5️⃣ 全宽行容器
            Panel rowContainer = new Panel();
            rowContainer.AutoSize = true;
            rowContainer.AutoSizeMode = AutoSizeMode.GrowOnly;
            //rowContainer.Height = bubbleContent.Height + 2;
            rowContainer.Margin = new Padding(0, 2, 0, 4);
            rowContainer.Padding = new Padding(0);
            rowContainer.BackColor = Color.Transparent;

            bubbleContent.Location = new System.Drawing.Point(0, 0);
            rowContainer.Controls.Add(bubbleContent);

            if (isUser)
            {
                rowContainer.Paint += (s, e) =>
                {
                    int x = rowContainer.ClientSize.Width - bubbleContent.Width;
                    bubbleContent.Location = new System.Drawing.Point(Math.Max(0, x), 0);
                };
                
            }
            else
            {
                bubbleContent.Location = new System.Drawing.Point(0, 0);
                //bubbleContent.Location = System.Drawing.Point.Empty;
            }

            int scrollBarWidth = SystemInformation.VerticalScrollBarWidth;
            rowContainer.Width = flowLayoutPanel1.ClientSize.Width - scrollBarWidth - 20;

            FileLogger.Info($"Text: '{text}', LabelHeight: {lbl.Height}, PanelHeight: {bubbleContent.Height}");
            return rowContainer;
        }

        // 回滚到上次的stylejson
        private void RollbackToRound(int round)
        {
            string workspaceDir = _stateManager.getWorkspaceDir();
            string snapStyleJsonPath = System.IO.Path.Combine(workspaceDir, $"{round}.json");
            // ⭐ 核心防御：检查文件是否存在，不存在则安全跳过
            if (!System.IO.File.Exists(snapStyleJsonPath))
            {
                FileLogger.Warn($"[回滚] 第{round}轮快照文件不存在，跳过回滚");
                return;
            }

            try
            {
                _mapDesigner.ApplyAiResultToMap(snapStyleJsonPath);
                FileLogger.Info($"[回滚] 成功回滚到第{round}轮样式");
            }
            catch (Exception ex)
            {
                // ⭐ 即使文件存在，ApplyAiResultToMap 仍可能因JSON损坏等原因失败
                FileLogger.Error($"[回滚] 应用第{round}轮快照失败: {ex.Message}");
            }
        }

        private void UpdateSendButtonState()
        {
            // SessionId 没准备好 => 禁用
            bool sessionReady = !string.IsNullOrEmpty(_stateManager?.CurrentSessionId);

            // 你也可以叠加其他条件
            bool styleReady = !string.IsNullOrEmpty(_stateManager?.CurrentStyleJsonPath);

            btnSend.Enabled = sessionReady && styleReady;
        }

        // 清理 flowLayoutPanel 中的所有内容
        public void ClearChatPanel()
        {
            FileLogger.Info($"[清理] 开始清理 FlowLayoutPanel，当前控件数: {flowLayoutPanel1.Controls.Count}");
            while (flowLayoutPanel1.Controls.Count > 0)
            {
                var ctrl = flowLayoutPanel1.Controls[0];
                flowLayoutPanel1.Controls.RemoveAt(0);
                DisposeControlAndChildren(ctrl);
            }
        }

        private void DisposeControlAndChildren(Control ctrl)
        {
            // 先递归处理子控件
            while (ctrl.Controls.Count > 0)
            {
                var child = ctrl.Controls[0];
                ctrl.Controls.RemoveAt(0);
                DisposeControlAndChildren(child);
            }

            // 释放 Font（这是你泄漏的主要来源）
            if (ctrl.Font != null && !ctrl.Font.IsSystemFont)
            {
                ctrl.Font.Dispose();
            }

            // 如果是 PictureBox，释放 Image
            if (ctrl is PictureBox pb)
            {
                pb.Image?.Dispose();
            }

            ctrl.Dispose();
        }

        private void UpdateAiBubble(Panel rowContainer, string text, bool canReset = false)
        {
            if (rowContainer == null || rowContainer.IsDisposed) return; // ✅ 防御已销毁控件
            // rowContainer → bubbleContent → [avatar, contentPanel] → contentPanel → [lbl, linkRollback]
            Label lbl = null;
            LinkLabel linkRollback = null;

            // rowContainer 的第一个子控件是 bubbleContent
            // 一次遍历同时找到 Label 和 LinkLabel
            foreach (Control ctrl in rowContainer.Controls)
            {
                if (ctrl is TableLayoutPanel bubble)
                {
                    foreach (Control child in bubble.Controls)
                    {
                        if (child is TableLayoutPanel content)
                        {
                            // ✅ 移除 break，一次遍历找齐所有目标控件
                            foreach (Control c in content.Controls)
                            {
                                if (c is Label l && lbl == null)
                                    lbl = l;
                                else if (c is LinkLabel ll && linkRollback == null)
                                    linkRollback = ll;
                            }
                        }
                    }
                }
            }

            // 1️⃣ 更新文本
            if (lbl != null)
            {
                int maxW = flowLayoutPanel1.ClientSize.Width - flowLayoutPanel1.Padding.Horizontal - 40;
                if (maxW < 100) maxW = 100;
                lbl.MaximumSize = new Size(maxW, 0);
                lbl.Text = text;
                lbl.AutoSize = true;
            }

            // 2️⃣ ✅ 现在 linkRollback 不再是 null，状态可以正确更新了
            if (linkRollback != null)
            {
                linkRollback.Enabled = canReset;
                linkRollback.LinkColor = canReset ? Color.Blue : Color.Gray;
                linkRollback.DisabledLinkColor = Color.Gray;
                // ✅ 强制重绘，防止颜色更新不刷新
                linkRollback.Invalidate();
            }

            // 3️⃣ 更新高度并滚动
            if (rowContainer.Controls.Count > 0 && rowContainer.Controls[0] is TableLayoutPanel bc)
            {
                rowContainer.Height = bc.Height + 10;
            }

            flowLayoutPanel1.PerformLayout();
            flowLayoutPanel1.ScrollControlIntoView(rowContainer);
        }

        private void WaitForArcMapIdle()
        {
            FileLogger.Info("[等待] 等待 ArcMap 渲染稳定...");
            for (int i = 0; i < 30; i++)
            {
                Application.DoEvents();
                System.Threading.Thread.Sleep(100);
                var sw = System.Diagnostics.Stopwatch.StartNew();
                Application.DoEvents();
                Application.DoEvents();
                sw.Stop();
                if (sw.ElapsedMilliseconds < 2)
                {
                    FileLogger.Info($"[等待] 渲染稳定，耗时 {i * 100 + 100}ms");
                    break;
                }
            }
        }

        // ✅ 统一的滚动到底部方法
        /// <summary>
        /// 强制将 FlowLayoutPanel 滚动到最底部
        /// </summary>
        private void ScrollToBottom()
        {
            // ⚠️ 必须用 BeginInvoke，确保在 UI 线程的下一个消息循环执行
            // 此时 FlowLayoutPanel 才完成了真正的布局计算
            if (flowLayoutPanel1.InvokeRequired)
            {
                flowLayoutPanel1.BeginInvoke(new Action(ScrollToBottom));
                return;
            }

            // 关键：先挂起布局，避免中间态触发不必要的重绘
            flowLayoutPanel1.SuspendLayout();
            try
            {
                // 强制立即重新计算布局（这是核心！）
                flowLayoutPanel1.PerformLayout();

                // 计算最大可滚动距离
                int maxScroll = flowLayoutPanel1.DisplayRectangle.Height
                              - flowLayoutPanel1.ClientSize.Height;

                if (maxScroll > 0)
                {
                    // ⚠️ AutoScrollPosition 的值必须是负数！这是 WinForms 的历史设计
                    flowLayoutPanel1.AutoScrollPosition = new System.Drawing.Point(0, maxScroll);
                }
            }
            finally
            {
                flowLayoutPanel1.ResumeLayout(true);
            }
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
                MessageBox.Show("\n⚠️ 错误: 请输入制图需求！");
                return;
            }
            var missingFields = new List<string>();
            if (string.IsNullOrWhiteSpace(_stateManager._apiKey)) missingFields.Add("API Key");
            if (string.IsNullOrWhiteSpace(_stateManager._llmodel)) missingFields.Add("模型名称");
            if (string.IsNullOrWhiteSpace(_stateManager._llmUrl)) missingFields.Add("API 地址");
            if (string.IsNullOrWhiteSpace(_stateManager._portUrl)) missingFields.Add("端口地址");
            if (missingFields.Count > 0)
            {
                MessageBox.Show(
                    $"以下配置项缺失，请在设置页补充：\n• {string.Join("\n• ", missingFields)}",
                    "配置不完整", MessageBoxButtons.OK, MessageBoxIcon.Warning);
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
            /*flowLayoutPanel1.ScrollControlIntoView(userBubble);*/  // ✅ 替换原来的 ScrollControlIntoView            
            ScrollToBottom(); // ✅

            // 2. AI消息占位
            Panel aiBubble = CreateChatBubble("正在构建，请稍等.....", false, _stateManager.CurrentRound);
            flowLayoutPanel1.Controls.Add(aiBubble);
            ScrollToBottom(); // ✅

            // 3. 强制 FlowLayoutPanel 完成布局计算
            //flowLayoutPanel1.PerformLayout();
            //flowLayoutPanel1.Update();

            //// ✅ 关键：在添加真实控件之前，先临时撑大内容高度
            //// 预估两条气泡的最大可能高度（例如 300px）
            //int estimatedHeight = 300;
            //flowLayoutPanel1.AutoScrollMinSize = new Size(
            //    0,
            //    flowLayoutPanel1.VerticalScroll.Maximum + estimatedHeight
            //);

            //// ✅ 挂起布局 → 批量添加 → 强制同步布局 → 恢复 → 滚动
            //flowLayoutPanel1.SuspendLayout();
            //try
            //{
            //    flowLayoutPanel1.Controls.Add(userBubble);
            //    flowLayoutPanel1.Controls.Add(aiBubble);
            //}
            //finally
            //{
            //    flowLayoutPanel1.ResumeLayout(false); // ✅ 先恢复但不立即布局
            //}

            //// ✅ 移除预撑高度，让真实内容接管
            //flowLayoutPanel1.AutoScrollMinSize = Size.Empty;

            //// 等待布局引擎基于真实内容完成最终结算
            //await Task.Delay(50);
            //flowLayoutPanel1.PerformLayout();

            //// ✅ 手动滚动到底部（此时坐标一定是准确的）
            //int targetY = Math.Max(0,
            //    flowLayoutPanel1.VerticalScroll.Maximum - flowLayoutPanel1.ClientSize.Height + 2);
            //flowLayoutPanel1.AutoScrollPosition = new System.Drawing.Point(0, targetY);

            // 4. 延迟一帧再滚动，确保布局已经稳定
            //this.BeginInvoke((MethodInvoker)delegate
            //{
            //    flowLayoutPanel1.ScrollControlIntoView(aiBubble);
            //});

            // 在这里应该再清理一下输入框
            txtUserInput.Clear();
            this.btnSend.Enabled = false;
            this.photoButton.Enabled = false;
            //flowLayoutPanel1.Controls.Add(aiBubble);
            /*flowLayoutPanel1.ScrollControlIntoView(aiBubble); */ // ✅ 替换原来的刷新+滚动

            //// 3. 强制布局计算完成后再滚动
            //flowLayoutPanel1.PerformLayout();
            //flowLayoutPanel1.Update();

            //this.BeginInvoke((MethodInvoker)delegate
            //{
            //    flowLayoutPanel1.ScrollControlIntoView(aiBubble);
            //    flowLayoutPanel1.PerformLayout();
            //});           
            FileLogger.Info($"\n我: {userMessage}");
            FileLogger.Info("系统: 正在思考并呼叫 Python 后端..."); 

            // ====== 路由到不同场景 ======
            if (_isStyleTransferMode && !string.IsNullOrEmpty(_currentImageId))
            {
                DispatchStyleTransfer(aiBubble);
            }
            else if (_isUploadStyleTransfer )
            {
                DispatchUploadImage(aiBubble);
            }
            else
            {
                DispatchChat(userMessage, aiBubble);
            }

        }


        /// <summary>
        /// 统一管理对话轮次、快照保存与超轮次清理
        /// 返回 true 表示触发了清理（UI 已更新），false 表示正常递增
        /// </summary>
        private bool ManageRoundAndSnapshot(Panel aiBubble, string currentStyleJson)
        {
            int round = _stateManager.CurrentRound;

            // ⚠️ 关键修复：无论是否超限，都必须先保存当前轮的快照
            if (round <= 20)
            {
                _stateManager.SaveSnapshotAsync(round, currentStyleJson);
                _stateManager.CurrentRound++;
                if (aiBubble != null)
                    aiBubble.Tag = round;
                return false; // 未触发清理
            }
            else
            {
                // 超过20轮：先保存第20轮的最终状态作为新会话起点
                _stateManager.SaveSnapshotAsync(20, currentStyleJson);

                // ⭐  异步通知服务端重置会话（不阻塞 UI）
                string sessionId = _stateManager.CurrentSessionId;
                string portUrl = _stateManager._portUrl;
                ThreadPool.QueueUserWorkItem(async _ =>
                {
                    try
                    {
                        await _mapDesigner.ResetDesignSessionAsync();
                    }
                    catch (Exception ex)
                    {
                        FileLogger.Error($"[轮次管理] 服务端会话重置异常: {ex.Message}");
                    }
                });

                // ⭐ 用 MessageBox 替代气泡，强制用户确认，同时给 UI 刷新留出时间
                MessageBox.Show(
                    "对话已超过20轮，历史记录已自动清理以保障性能。\n\n当前样式已保留为新会话起点，请继续输入新的制图需求。",
                    "会话已重置",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Information
                );

                // 清理 UI
                ClearChatPanel();

                // 重置轮次为1，并将当前样式设为新的基准
                _stateManager.CurrentRound = 1;
                _stateManager.SetCurrentStyleJson(currentStyleJson);

                

                FileLogger.Info($"[轮次管理] 已清理历史，从第1轮重新开始，基准样式已更新");
                return true; // 触发了清理
            }
        }

        private void DispatchStyleTransfer(Panel aiBubble)
        {
            bool isFirst = !_stateManager.HasStartedChat;
            string imgId = _currentImageId;

            // 保存 UI 线程需要恢复的状态
            string sessionId = _runtime.StateManager.CurrentSessionId;
            string currentStyleJson = _runtime.StateManager.CurrentStyleJson;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                // ✅ 【核心修复1】剥离同步上下文，防止 HttpClient 回调尝试 Post 回 UI 线程导致死锁
                var originalContext = SynchronizationContext.Current;
                SynchronizationContext.SetSynchronizationContext(null);
                try
                {
                    // ====== 后台线程：只做 HTTP ======
                    string aiReply;

                    if (isFirst)
                    {
                        var startRequest = new StyleTransferRequest
                        {
                            SessionId = sessionId,
                            LlmModel = string.IsNullOrEmpty(_stateManager._llmodel)
                            ? "deepseek-chat"
                            : _stateManager._llmodel,
                            LlmUrl = string.IsNullOrEmpty(_stateManager._llmUrl)      // ✅ 判断 _llmUrl 而非 _llmodel
                            ? "https://api.deepseek.com/v1"
                            : _stateManager._llmUrl,
                            //ApiKey = "sk-2ef5be252f474ac79d98dd4610f5028b",
                            ApiKey = _stateManager._apiKey,
                            ImageId = imgId,
                            CartoStyleJsonStr = _runtime.StateManager.CurrentStyleJson,
                            LayerSemanticJsonStr = ""
                        };
                        AiAgentResponse resp = _aiClient.StyleTransferStart(startRequest, _stateManager._portUrl).GetAwaiter().GetResult();

                        if (!resp.Success)
                            aiReply = $"风格迁移失败: {resp.Message}";
                        else
                            aiReply = resp.Content;
                    }
                    else
                    {
                        var request = new StyleTransferContiRequest
                        {
                            SessionId = sessionId,
                            LlmModel = string.IsNullOrEmpty(_stateManager._llmodel)
                            ? "deepseek-chat"
                            : _stateManager._llmodel,
                            LlmUrl = string.IsNullOrEmpty(_stateManager._llmUrl)      // ✅ 判断 _llmUrl 而非 _llmodel
                            ? "https://api.deepseek.com/v1"
                            : _stateManager._llmUrl,
                            //ApiKey = "sk-2ef5be252f474ac79d98dd4610f5028b",
                            ApiKey = _stateManager._apiKey,
                            ImageId = imgId
                        };
                        AiAgentResponse resp = _aiClient.StyleTransferContinue(request, _stateManager._portUrl).GetAwaiter().GetResult();

                        if (!resp.Success)
                            aiReply = $"风格迁移失败: {resp.Message}";
                        else
                            aiReply = resp.Content;
                    }

                    // ====== 回到 UI 线程：只做 ArcMap COM ======
                    this.Invoke((MethodInvoker)delegate
                    {
                        try
                        {
                            if (string.IsNullOrEmpty(aiReply))
                            {
                                UpdateAiBubble(aiBubble, "风格迁移返回内容为空");
                                return;
                            }

                            _runtime.StateManager.SetCurrentStyleJson(aiReply);
                            FileLogger.Info("[流程] 4. 正在写入 ArcMap...");
                            string msg = _mapDesigner.ApplyAiResultToMapFromJson(aiReply);

                            if (isFirst)
                                _stateManager.MarkChatStarted();
                            WaitForArcMapIdle();
                            _isStyleTransferMode = false;
                            _currentImageId = null;

                            // ====== round 快照逻辑（放这里） ======
                            // ====== 统一轮次管理（替换原重复代码）======
                            bool wasCleared = ManageRoundAndSnapshot(aiBubble, aiReply);

                            // 如果刚触发了清理，UpdateAiBubble 仍然需要执行（显示本次操作结果）
                            // 但注意：ClearChatPanel() 已移除所有控件，aiBubble 引用可能已失效
                            // 因此仅在未清理时更新原气泡；若已清理，结果已通过系统气泡+新基准体现
                            if (!wasCleared && aiBubble != null && !aiBubble.IsDisposed)
                            {
                                UpdateAiBubble(aiBubble, msg, true);
                            }
                            else if (wasCleared)
                            {
                                // 清理后，可选择性地将本次操作结果追加到新会话的第一条消息
                                // （上面 ManageRoundAndSnapshot 中已添加系统提示，此处可省略）
                                FileLogger.Info("[轮次管理] 清理后跳过原气泡更新");
                            }
                        }
                        catch (Exception ex)
                        {
                            UpdateAiBubble(aiBubble, "ArcMap 错误：" + ex.Message);
                        }
                        finally
                        {
                            btnSend.Enabled = true;
                            photoButton.Enabled = true;
                        }
                    });
                }
                catch (Exception ex)
                {
                    // HTTP 层面的异常，也需要回 UI 线程报错
                    this.Invoke((MethodInvoker)delegate
                    {
                        UpdateAiBubble(aiBubble, "请求错误：" + ex.Message);
                        btnSend.Enabled = true;
                        photoButton.Enabled = true;
                    });
                }
                finally
                {
                    // ✅ 恢复同步上下文（良好实践）
                    SynchronizationContext.SetSynchronizationContext(originalContext);
                }
            });
        }

        private void DispatchChat(string userMessage, Panel aiBubble)
        {
            bool isFirst = !_stateManager.HasStartedChat;
            string sessionId = _runtime.StateManager.CurrentSessionId;
            string currentStyleJson = _runtime.StateManager.CurrentStyleJson;

            ThreadPool.QueueUserWorkItem(_ =>
            {
                // ✅ 【核心修复1】剥离同步上下文，防止 HttpClient 回调尝试 Post 回 UI 线程导致死锁
                var originalContext = SynchronizationContext.Current;
                SynchronizationContext.SetSynchronizationContext(null);
                try
                {
                    // ====== 后台线程：只做 HTTP ======
                    string aiReply;

                    if (isFirst)
                    {
                        var request = new ChatStartRequest
                        {
                            SessionId = sessionId,
                            LlmModel = string.IsNullOrEmpty(_stateManager._llmodel)
                            ? "deepseek-chat"
                            : _stateManager._llmodel,
                            LlmUrl = string.IsNullOrEmpty(_stateManager._llmUrl)      // ✅ 判断 _llmUrl 而非 _llmodel
                            ? "https://api.deepseek.com/v1"
                            : _stateManager._llmUrl,
                            //ApiKey = "sk-2ef5be252f474ac79d98dd4610f5028b",
                            ApiKey = _stateManager._apiKey,
                            UserPrompt = userMessage,
                            CartoStyleJsonStr = currentStyleJson,
                            LayerSemanticJsonStr = ""
                        };
                        AiAgentResponse resp = _aiClient.StartChatAsync(request, _stateManager._portUrl).GetAwaiter().GetResult();
                        aiReply = resp.Success ? resp.Content : $"对话失败: {resp.Message}";
                    }
                    else
                    {
                        var request = new ChatContinueRequest
                        {
                            SessionId = sessionId,
                            LlmModel = string.IsNullOrEmpty(_stateManager._llmodel)
                            ? "deepseek-chat"
                            : _stateManager._llmodel,
                            LlmUrl = string.IsNullOrEmpty(_stateManager._llmUrl)      // ✅ 判断 _llmUrl 而非 _llmodel
                            ? "https://api.deepseek.com/v1"
                            : _stateManager._llmUrl,
                            //ApiKey = "sk-2ef5be252f474ac79d98dd4610f5028b",
                            ApiKey = _stateManager._apiKey,
                            UserPrompt = userMessage
                        };
                        AiAgentResponse resp = _aiClient.ContinueChatAsync(request, _stateManager._portUrl).GetAwaiter().GetResult();
                        aiReply = resp.Success ? resp.Content : $"对话失败: {resp.Message}";
                    }

                    // ====== 回到 UI 线程：只做 ArcMap COM ======
                    this.Invoke((MethodInvoker)delegate
                    {
                        try
                        {
                            if (string.IsNullOrEmpty(aiReply))
                            {
                                UpdateAiBubble(aiBubble, "AI 返回内容为空");
                                return;
                            }

                            _runtime.StateManager.SetCurrentStyleJson(aiReply);
                            FileLogger.Info("[流程] 正在写入 ArcMap...");
                            string msg = _mapDesigner.ApplyAiResultToMapFromJson(aiReply);

                            if (isFirst)
                                _stateManager.MarkChatStarted();

                            // ====== round 快照逻辑（放这里） ======
                            //int round = _stateManager.CurrentRound;
                            //if (round <= 20)
                            //{
                            //    _stateManager.SaveSnapshotAsync(round, _stateManager.CurrentStyleJson);
                            //    _stateManager.CurrentRound++;
                            //    if (aiBubble != null)
                            //        aiBubble.Tag = round;
                            //}
                            //else
                            //{
                            //    ClearChatPanel();
                            //    _stateManager.CurrentRound = 1;
                            //}

                            //UpdateAiBubble(aiBubble, msg);
                            // ====== 统一轮次管理（替换原重复代码）======
                            bool wasCleared = ManageRoundAndSnapshot(aiBubble, aiReply);

                            // 如果刚触发了清理，UpdateAiBubble 仍然需要执行（显示本次操作结果）
                            // 但注意：ClearChatPanel() 已移除所有控件，aiBubble 引用可能已失效
                            // 因此仅在未清理时更新原气泡；若已清理，结果已通过系统气泡+新基准体现
                            if (!wasCleared && aiBubble != null && !aiBubble.IsDisposed)
                            {
                                UpdateAiBubble(aiBubble, msg, true);
                            }
                            else if (wasCleared)
                            {
                                // 清理后，可选择性地将本次操作结果追加到新会话的第一条消息
                                // （上面 ManageRoundAndSnapshot 中已添加系统提示，此处可省略）
                                FileLogger.Info("[轮次管理] 清理后跳过原气泡更新");
                            }
                        }
                        catch (Exception ex)
                        {
                            UpdateAiBubble(aiBubble, "ArcMap 错误：" + ex.Message);
                        }
                        finally
                        {
                            btnSend.Enabled = true;
                            photoButton.Enabled = true;
                        }
                    });
                }
                catch (Exception ex)
                {
                    this.Invoke((MethodInvoker)delegate
                    {
                        UpdateAiBubble(aiBubble, "请求错误：" + ex.Message);
                        btnSend.Enabled = true;
                        photoButton.Enabled = true;
                    });
                }
                finally
                {
                    // ✅ 恢复同步上下文（良好实践）
                    SynchronizationContext.SetSynchronizationContext(originalContext);
                }
            });
        }

        private void DispatchUploadImage(Panel aiBubble)
        {
            bool isFirst = !_stateManager.HasStartedChat;
            string sessionId = _runtime.StateManager.CurrentSessionId;
            string currentStyleJson = _runtime.StateManager.CurrentStyleJson;
            ThreadPool.QueueUserWorkItem(_ =>
            {
                // ✅ 【核心修复1】剥离同步上下文，防止 HttpClient 回调尝试 Post 回 UI 线程导致死锁
                var originalContext = SynchronizationContext.Current;
                SynchronizationContext.SetSynchronizationContext(null);
                try
                {
                    string aiReply;

                    if (isFirst)
                    {
                        var request = new UploadStyleImageInitRequest
                        {
                            SessionId = sessionId,
                            LlmModel = string.IsNullOrEmpty(_stateManager._llmodel)
                            ? "deepseek-chat"
                            : _stateManager._llmodel,
                            LlmUrl = string.IsNullOrEmpty(_stateManager._llmUrl)      // ✅ 判断 _llmUrl 而非 _llmodel
                            ? "https://api.deepseek.com/v1"
                            : _stateManager._llmUrl,
                            //ApiKey = "sk-2ef5be252f474ac79d98dd4610f5028b",
                            ApiKey = _stateManager._apiKey,
                            StyleImage = _stateManager.UploadImage,              // base64 字符串
                            CartoStyleJsonStr = currentStyleJson,
                            LayerSemanticJsonStr = "{}"
                        };
                        // ====== 日志：看清请求体 ======
                        FileLogger.Info($"[发送] session_id={request.SessionId}");
                        FileLogger.Info($"[发送] llm_model={request.LlmModel}");
                        FileLogger.Info($"[发送] style_image length={request.StyleImage?.Length}");
                        FileLogger.Info($"[发送] carto_style_json_str length={request.CartoStyleJsonStr?.Length}");
                        FileLogger.Info($"[发送] layer_semantic_json_str={request.LayerSemanticJsonStr}");
                        AiAgentResponse resp = _aiClient.UploadStyleImageStart(request, _stateManager._portUrl)
                            .GetAwaiter().GetResult();
                        aiReply = resp.Success ? resp.Content : $"失败: {resp.Message}";
                    }
                    else
                    {
                        var request = new UploadStyleImageContinueRequest
                        {
                            SessionId = sessionId,
                            LlmModel = string.IsNullOrEmpty(_stateManager._llmodel)
                            ? "deepseek-chat"
                            : _stateManager._llmodel,
                            LlmUrl = string.IsNullOrEmpty(_stateManager._llmUrl)      // ✅ 判断 _llmUrl 而非 _llmodel
                            ? "https://api.deepseek.com/v1"
                            : _stateManager._llmUrl,
                            //ApiKey = "sk-2ef5be252f474ac79d98dd4610f5028b",
                            ApiKey = _stateManager._apiKey,
                            StyleImage = _stateManager.UploadImage             // base64 字符串
                        };
                        AiAgentResponse resp = _aiClient.UploadStyleImageContinue(request, _stateManager._portUrl)
                            .GetAwaiter().GetResult();
                        aiReply = resp.Success ? resp.Content : $"失败: {resp.Message}";
                    }

                    // ====== 回到 UI 线程：只做 ArcMap COM ======
                    this.Invoke((MethodInvoker)delegate
                    {
                        try
                        {
                            if (string.IsNullOrEmpty(aiReply))
                            {
                                UpdateAiBubble(aiBubble, "本地照片风格迁移返回内容为空");
                                return;
                            }
                            FileLogger.Info($"返回的结果{aiReply}");
                            _runtime.StateManager.SetCurrentStyleJson(aiReply);
                            FileLogger.Info("[流程] 4. 正在写入 ArcMap...");
                            string msg = _mapDesigner.ApplyAiResultToMapFromJson(aiReply);

                            if (isFirst)
                                _stateManager.MarkChatStarted();
                            WaitForArcMapIdle();
                            _isUploadStyleTransfer = false;
                            _currentImageId = null;

                            // ====== round 快照逻辑（放这里） ======
                            // ====== 统一轮次管理（替换原重复代码）======
                            bool wasCleared = ManageRoundAndSnapshot(aiBubble, aiReply);

                            // 如果刚触发了清理，UpdateAiBubble 仍然需要执行（显示本次操作结果）
                            // 但注意：ClearChatPanel() 已移除所有控件，aiBubble 引用可能已失效
                            // 因此仅在未清理时更新原气泡；若已清理，结果已通过系统气泡+新基准体现
                            if (!wasCleared && aiBubble != null && !aiBubble.IsDisposed)
                            {
                                UpdateAiBubble(aiBubble, msg, true);
                            }
                            else if (wasCleared)
                            {
                                // 清理后，可选择性地将本次操作结果追加到新会话的第一条消息
                                // （上面 ManageRoundAndSnapshot 中已添加系统提示，此处可省略）
                                FileLogger.Info("[轮次管理] 清理后跳过原气泡更新");
                            }                           
                        }
                        catch (Exception ex)
                        {
                            UpdateAiBubble(aiBubble, "ArcMap 错误：" + ex.Message);
                        }
                        finally
                        {
                            btnSend.Enabled = true;
                            photoButton.Enabled = true;
                        }
                    });                
                }
                catch (Exception ex)
                {
                    this.Invoke((MethodInvoker)delegate
                    {
                        UpdateAiBubble(aiBubble, "请求错误：" + ex.Message);
                        btnSend.Enabled = true;
                        photoButton.Enabled = true;
                    });
                }
                finally
                {
                    // ✅ 恢复同步上下文（良好实践）
                    SynchronizationContext.SetSynchronizationContext(originalContext);
                }
            });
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

        // 这个button主要是为了选择图片数据（用一个全局状态变量承载这个image文件）
        private void photoButton_Click(object sender, EventArgs e)
        {
            var dialog = new OpenFileDialog();
            dialog.Filter = "图片文件|*.jpg;*.jpeg;*.png;*.webp";

            if (dialog.ShowDialog() != DialogResult.OK)
                return;  // 用户取消，直接退出

            try
            {
                byte[] imageBytes = File.ReadAllBytes(dialog.FileName);
                if (imageBytes == null || imageBytes.Length == 0)
                {
                    MessageBox.Show("读取文件为空", "提示", MessageBoxButtons.OK, MessageBoxIcon.Warning);
                    return;
                }

                string styleImageBase64 = Convert.ToBase64String(imageBytes);
                _stateManager.UploadImage = styleImageBase64;

                string fileName = System.IO.Path.GetFileNameWithoutExtension(dialog.FileName);

                SafeInvoke(() =>
                {
                    if (txtUserInput != null)
                    {
                        txtUserInput.Text = $"[本地图片风格迁移指令] 已选图片：{fileName}";
                        txtUserInput.Focus();
                    }
                });
                _isUploadStyleTransfer = true;
            }
            catch (Exception ex)
            {
                MessageBox.Show($"文件读取失败: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
        }
    }
}
