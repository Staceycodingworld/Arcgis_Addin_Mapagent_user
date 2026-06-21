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
using System.Threading;
using System.IO;

namespace MxdJsonExporter
{
    public partial class StyleTransfer : UserControl
    {
        private readonly MapStateManager _stateManager;
        private readonly IMxDocument _mxDoc;
        // 用来接收传递上下文的
        private readonly MapRuntimeContext _runtime;
        private readonly MapDesignManager _mapDesigner;
        // 定义当前页码和页大小（作为类的字段，方便分页时使用）
        private int _currentPage = 1;
        private const int _pageSize = 8;
        private const int MaxPage = 30;
        // 先最开始给一个示意值，后面调整
        private int total_page = 30;
        private string _currentCategory = null;
        private string _currentKeyword = null;
        private bool _isLoading = false; // 增加一个加载状态锁


        // 新增：定义在 StyleTransfer 类内部的私有辅助类（替代 Tuple）
        //private class ImageDownloadResult
        //{
        //    public StyleImageInfo Item { get; set; } // ⚠️ 请替换为你实际的数据模型类型名
        //    public byte[] Bytes { get; set; }
        //}

        private class ImageDownloadResult
        {
            public StyleImageInfo Item { get; set; }
            public Bitmap IndependentBitmap { get; set; } // ✅ 改为直接持有独立位图
        }

        // 在构造函数或 Load 事件中绑定
        private System.Windows.Forms.Timer _resizeTimer;
        // 使用 Action<string> 表示这个事件触发时会携带一个 string 类型的数据（image_id）
        public event Action<string> OnSwitchToChatRequested;

        public StyleTransfer(MapRuntimeContext runtime, MapDesignManager mapDesigner)
        {
            InitializeComponent();
            if (runtime == null)
            {
                MessageBox.Show("MxdDockWindow: runtime is null (页面无法初始化)");
                return;
            }
            _runtime = runtime;
            _mxDoc = _runtime.MxDocument;
            _stateManager = _runtime.StateManager;
            _mapDesigner = mapDesigner;
            // ✅ 手动确保事件绑定
            this.Load -= StyleTransfer_Load; // 防重复
            this.Load += StyleTransfer_Load;
            // ✅ UI 订阅基础设施的事件
            _runtime.EventWatcher.DocumentClosed += OnDocumentClosedAsync;            
            // ⚠️ 注意：不要在构造函数里写依赖 Hook 的逻辑
            // 因为此时 Hook 还是 null，且 DesignMode 判断在嵌套控件中可能不准确
        }

        // 确保类中已声明：private Timer _resizeTimer;

        private void MiddlePanel_Resize(object sender, EventArgs e)
        {
            // 1. 替代 ??= 运算符，仅初始化一次
            if (_resizeTimer == null)
            {
                _resizeTimer = new System.Windows.Forms.Timer();
                _resizeTimer.Interval = 100;

                // 2. 事件只在初始化时订阅一次，避免重复叠加
                _resizeTimer.Tick += (s, args) =>
                {
                    _resizeTimer.Stop();

                    int newWidth = GetCardWidth();
                    MiddlePanel.SuspendLayout();

                    foreach (Control c in MiddlePanel.Controls)
                    {
                        PictureBox pb = c as PictureBox;
                        if (pb != null && pb.Width != newWidth)
                        {
                            pb.Width = newWidth;
                        }
                    }

                    MiddlePanel.ResumeLayout(true);
                };
            }

            // 3. 每次 Resize 只负责重置计时器
            _resizeTimer.Stop();
            _resizeTimer.Start();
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

        // 【重要】防止内存泄漏和野指针
        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                ClearImageCards();
                // 取消订阅，否则 DockWindow 关闭后 Watcher 仍持有引用
                if (_runtime?.EventWatcher != null)
                    _runtime.EventWatcher.DocumentClosed -= OnDocumentClosedAsync;
                // 释放timer资源
                if (_resizeTimer != null)
                {
                    _resizeTimer.Stop();
                    _resizeTimer.Dispose();
                    _resizeTimer = null;
                }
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

        // 在 Load 事件中调用加载图片（此时控件已初始化完毕，MiddlePanel.Width 才是准确值）
        private async void StyleTransfer_Load(object sender, EventArgs e)
        {
            FileLogger.Info("[UI] StyleTransfer_Load 已触发");
            _currentPage = 1;
            await LoadGalleryData(); // 不传参 = 加载第1页、全部分类
            // 2. 数据加载完成后，立即调用此方法初始化 UI 状态
            // ✅ 使用 SafeInvoke 确保在 UI 线程上更新 LinkLabel 状态，修复跨线程异常
            SafeInvoke(UpdatePageLinkState);
        }


        /// <summary>
        /// 根据面板当前可用宽度计算单张卡片宽度（保证恰好两列）
        /// </summary>
        private int GetCardWidth()
        {
            int available = MiddlePanel.ClientSize.Width
                          - MiddlePanel.Padding.Left
                          - MiddlePanel.Padding.Right;

            // 扣除垂直滚动条宽度，防止滚动条出现时挤成三列或换行错乱
            if (MiddlePanel.VerticalScroll.Visible)
                available -= SystemInformation.VerticalScrollBarWidth;

            const int cardMargin = 10; // 与下方 Margin 保持一致
            return (available / 2) - cardMargin * 2;
        }

        /// <summary>
        /// 创建单个图片卡片控件
        /// </summary>
        private PictureBox CreateImageCard(ImageDownloadResult result, int imgWidth)
        {
            //int imgWidth = GetCardWidth();

            var pb = new PictureBox
            {
                Width = imgWidth,
                Height = 150,
                SizeMode = PictureBoxSizeMode.Zoom,
                Margin = new Padding(10),
                BorderStyle = BorderStyle.FixedSingle,
                Tag = result.Item,
                Cursor = Cursors.Hand,
                //Image = result.IndependentBitmap // ✅ 直接赋值，零耗时
            };

            // ✅ 安全加载图片：使用 Bitmap 深拷贝，避免 MemoryStream 释放后图片失效
            //if (result.Bytes != null && result.Bytes.Length > 0)
            //{
            //    byte[] imageBytes = result.Bytes;
            //    try
            //    {
            //        using (var ms = new MemoryStream(result.Bytes))
            //        {
            //            // 从流中创建临时 Bitmap，此时它仍然依赖这个流
            //            using (var tempBitmap = new Bitmap(ms))
            //            {
            //                // 【关键步骤】：创建一个新的 Bitmap 副本（深拷贝）
            //                // 这会强制 GDI+ 将像素数据完全读入内存，
            //                // 从而让新对象彻底脱离 MemoryStream 和 tempBitmap
            //                pb.Image = new Bitmap(tempBitmap);
            //            }
            //            // tempBitmap 在这里被自动 Dispose，释放底层 GDI 句柄
            //        }
            //    }
            //    catch (Exception ex)
            //    {
            //        FileLogger.Error($"[UI] 图片解码失败: {result.Item?.ThumbnailUrl}", ex);
            //    }
            //}
            if(result.IndependentBitmap != null)
            {
                pb.Image = result.IndependentBitmap;
                // ✅ 绑定具名方法（替代原来的 Lambda）
                pb.Click += ImageCard_Click;
            }
            else
            {
                // ✅ 无图时，利用 Text 属性显示占位提示
                pb.Font = new Font("Microsoft YaHei", 9f);
                pb.ForeColor = Color.Gray;
                //pb.TextAlign = ContentAlignment.MiddleCenter;
                pb.Text = "加载中...";
            }



            return pb;
        }

        // 不使用匿名函数，防止内存泄露
        private void ImageCard_Click(object sender, EventArgs e)
        {
            // ✅ 安全转换：如果类型不匹配，结果为 null
            var pb = sender as PictureBox;
            var item = pb?.Tag as StyleImageInfo;

            if (pb == null || item == null)
            {
                return;
            }

            this.Cursor = Cursors.WaitCursor;
            try
            {
                string selectedImageId = null;

                // ❌ 删除了原来的 viewer.OnApplyAndSwitchRequested += ... 
                // ✅ 改为标准的模态对话框数据获取模式
                using (var viewer = new PhotoStyleViewer(item, _mapDesigner, _stateManager))
                {
                    var arcMapOwner = Control.FromHandle(new IntPtr(ArcMap.Application.hWnd));
                    var dialogResult = viewer.ShowDialog(arcMapOwner);

                    // 只有当用户明确点击"应用/确认"且 ID 有效时才记录
                    if (dialogResult == DialogResult.OK && !string.IsNullOrEmpty(viewer.SelectedImageId))
                    {
                        selectedImageId = viewer.SelectedImageId;
                        FileLogger.Info($"[StyleTransfer] 用户确认应用风格，ID: {selectedImageId}");
                    }
                    else
                    {
                        FileLogger.Info($"[StyleTransfer] 预览窗口关闭，DialogResult: {dialogResult}, SelectedId: {viewer.SelectedImageId ?? "null"}");
                    }
                } // ← viewer 在此处被安全 Dispose，不会有任何事件残留

                // ✅ 在 using 块外部触发上层事件
                // 这样无论点击多少次卡片，都是干净的同步调用，永远不会失效
                if (!string.IsNullOrEmpty(selectedImageId))
                {
                    OnSwitchToChatRequested?.Invoke(selectedImageId);
                }
            }
            catch (Exception ex)
            {
                FileLogger.Error($"[UI] 打开预览窗体失败: {ex.Message}", ex);
                MessageBox.Show($"打开预览窗体失败: {ex.Message}", "错误", MessageBoxButtons.OK, MessageBoxIcon.Error);
            }
            finally
            {
                this.Cursor = Cursors.Default;
            }
        }

        // 【有修改】 主要是为了能够把图片资源释放
        private void ClearImageCards()
        {
            foreach (PictureBox pb in MiddlePanel.Controls.OfType<PictureBox>().ToList())
            {
                // ✅ 【关键】解除事件订阅，彻底切断委托链，允许 GC 回收
                pb.Click -= ImageCard_Click;
                pb.Image?.Dispose();
                pb.Image = null;

                MiddlePanel.Controls.Remove(pb);
                pb.Dispose();
            }
        }


        /// <summary>
        /// 异步加载图库数据
        /// </summary>
        /// <param name="category">分类</param>
        /// <param name="keyword">关键词</param>
        private async Task LoadGalleryData(string category = null, string keyword = null)
        {
            FileLogger.Info(
                $"Before Load: {MiddlePanel.Controls.Count}"
            );
            // ✅ 防止重复点击导致的并发加载
            if (_isLoading) return;
            _isLoading = true;

            FileLogger.Info($"[UI] LoadGalleryData 开始执行, category={category}, page={_currentPage}");
            // 先显示加载状态（避免并发下载期间界面空白假死）
            //SafeInvoke(() =>
            //{
            //    MiddlePanel.SuspendLayout();
            //    try
            //    {
            //        ClearImageCards();
            //        MiddlePanel.Controls.Add(new Label
            //        {
            //            Text = "正在加载图库...",
            //            Dock = DockStyle.Fill,
            //            TextAlign = ContentAlignment.MiddleCenter
            //        });
            //    }
            //    finally
            //    {
            //        MiddlePanel.ResumeLayout(true);
            //    }
            //});
            try
            {
                // 1. 获取分页数据
                StyleGalleryResponse styleGallery = await _mapDesigner.FetchStyleGalleryAsync(
                    page: _currentPage,
                    pageSize: _pageSize,
                    category: category,
                    keyword: keyword
                );
                total_page = styleGallery?.TotalPages ?? 0;
                if (styleGallery != null && styleGallery.Success && styleGallery.Items != null && styleGallery.Items.Count > 0)
                {
                    

                    // 3. ✅ 并发下载缩略图（限制最大并发数为6）这里GDI+操作移至线程池
                    var semaphore = new SemaphoreSlim(6);
                    var downloadTasks = styleGallery.Items.Select(async item =>
                    {
                        await semaphore.WaitAsync();
                        try
                        {
                            byte[] bytes = await _mapDesigner.DownloadImageBytesAsync(item.ThumbnailUrl);
                            Bitmap bmp = null;

                            if (bytes != null && bytes.Length > 0)
                            {
                                using (var ms = new MemoryStream(bytes))
                                using (var temp = new Bitmap(ms))
                                {
                                    // ✅ 在后台线程完成深拷贝，UI 线程只负责赋值
                                    bmp = new Bitmap(temp);
                                }
                            }
                            return new ImageDownloadResult { Item = item, IndependentBitmap = bmp };
                        }
                        catch (Exception ex)
                        {
                            FileLogger.Error($"[UI] 下载缩略图失败: {item.ThumbnailUrl}", ex);
                            return new ImageDownloadResult { Item = item, IndependentBitmap = null };
                        }
                        finally
                        {
                            semaphore.Release();
                        }
                    }).ToList();

                    var results = await Task.WhenAll(downloadTasks);

                    // 4. ✅ 回到 UI 线程批量构建控件
                    SafeInvoke(() =>
                    {
                        // ⚡ 关键：挂起布局，确保清理和添加是一个原子操作
                        MiddlePanel.SuspendLayout();
                        try
                        {
                            ClearImageCards(); // 此时不会触发重排，Loading Label 也被一并清除

                            bool hasValidImages = results.Any(r => r.IndependentBitmap != null);

                            if (hasValidImages)
                            {
                                int imgWidth = GetCardWidth();
                                foreach (var result in results)
                                {
                                    MiddlePanel.Controls.Add(CreateImageCard(result, imgWidth));
                                }
                            }
                            else
                            {
                                MiddlePanel.Controls.Add(new Label
                                {
                                    Text = "暂无图片数据",
                                    Dock = DockStyle.Fill,
                                    TextAlign = ContentAlignment.MiddleCenter
                                });
                            }
                        }
                        finally
                        {
                            MiddlePanel.ResumeLayout(true); // ⚡ 恢复布局，一次性重绘
                        }
                    });
                    // ✅ 兜底：如果 SafeInvoke 未执行（页面已销毁），释放后台生成的 Bitmap
                    if (IsDisposed || !IsHandleCreated)
                    {
                        foreach (var r in results)
                            r.IndependentBitmap?.Dispose();
                    }
                    FileLogger.Info(
                        $"After Load: {MiddlePanel.Controls.Count}"
                    );
                }
                else
                {
                    // 无数据或请求失败时的提示
                    SafeInvoke(() =>
                    {
                        ClearImageCards();
                        MiddlePanel.Controls.Add(new Label
                        {
                            Text = "暂无图片数据",
                            Dock = DockStyle.Fill,
                            TextAlign = ContentAlignment.MiddleCenter
                        });
                    });
                }

            }
            catch (Exception ex)
            {
                FileLogger.Error("[UI] LoadGalleryData 异常", ex);
                SafeInvoke(() =>
                {
                    MessageBox.Show($"加载出错: {ex.Message}", "错误",
                        MessageBoxButtons.OK, MessageBoxIcon.Error);
                });
            }
            finally
            {
                _isLoading = false; // 确保无论成功失败都解锁
            }
        }

        private void UpdatePageLinkState()
        {
            // 到达最后一页时，禁用链接并改变颜色，给用户明确的视觉反馈
            // ✅ 使用接口返回的真实总页数
            bool canGoNext = _currentPage < total_page;
            NextPage.Enabled = canGoNext;
            NextPage.LinkBehavior = canGoNext ? LinkBehavior.AlwaysUnderline : LinkBehavior.NeverUnderline;

            bool canGoPrev = _currentPage > 1;
            PreviousPage.Enabled = canGoPrev;
            PreviousPage.LinkBehavior = canGoPrev ? LinkBehavior.AlwaysUnderline : LinkBehavior.NeverUnderline;

            pageLabel.Text = $"{_currentPage} / {total_page}";
        }


        private async void PreviousPage_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            if(_currentPage > 1)
            {
                _currentPage --;
                UpdatePageLinkState();
                await LoadGalleryData(_currentCategory, _currentKeyword);
            }                     
        }

        private async void NextPage_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            // ✅ 使用 total_page 而不是硬编码的 MaxPage
            if (_currentPage < total_page)
            {
                _currentPage++;
                UpdatePageLinkState();
                // 直接传入当前记录的 category 和 keyword，无需 if-else
                await LoadGalleryData(_currentCategory, _currentKeyword);
            }


        }

        private void MiddlePanel_Paint(object sender, PaintEventArgs e)
        {

        }

        private async void TotalColor_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            // 在点击全部link的时候，就跳转回初始化第一页，同时这里要把category置空，否则点击下一页会进入有类别的下一页
            _currentPage = 1;
            _currentCategory = null;
            _currentKeyword = null;
            UpdatePageLinkState();        // ✅ currentpage变了，更新分页按钮状态
            await LoadGalleryData();
        }

        private async void WarmColor_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            // 暖色系
            _currentPage = 1;
            _currentCategory = "暖色系";
            _currentKeyword = null;       // ✅ 清空搜索词
            SearchBox.Text = "";          // ✅ 清空搜索框UI
            UpdatePageLinkState();        // ✅ 别忘了更新分页按钮状态
            await LoadGalleryData(category: _currentCategory);
        }

        private async void ColdColor_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            // 冷色系
            _currentPage = 1;
            _currentCategory = "冷色系";
            _currentKeyword = null;       // ✅ 清空搜索词
            SearchBox.Text = "";          // ✅ 清空搜索框UI
            UpdatePageLinkState();        // ✅ 别忘了更新分页按钮状态
            await LoadGalleryData(category: _currentCategory);
        }

        private async void MixedColor_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            // 混合色系
            _currentPage = 1;
            _currentCategory = "混合色系";
            _currentKeyword = null;       // ✅ 清空搜索词
            SearchBox.Text = "";          // ✅ 清空搜索框UI
            UpdatePageLinkState();        // ✅ 别忘了更新分页按钮状态
            await LoadGalleryData(category: _currentCategory);
        }

        private async void MiddleColor_LinkClicked(object sender, LinkLabelLinkClickedEventArgs e)
        {
            // 中性色系
            _currentPage = 1;
            _currentCategory = "中性色系";
            _currentKeyword = null;       // ✅ 清空搜索词
            SearchBox.Text = "";          // ✅ 清空搜索框UI
            UpdatePageLinkState();        // ✅ 别忘了更新分页按钮状态
            await LoadGalleryData(category: _currentCategory);
        }

        private void SearchBox_TextChanged(object sender, EventArgs e)
        {            
        }

        // 参数类型必须是 KeyEventArgs
        private async void SearchBox_KeyDown(object sender, KeyEventArgs e)
        {
            if (e.KeyCode == Keys.Enter)
            {
                e.SuppressKeyPress = true; // 阻止"叮"提示音
                _currentPage = 1;
                _currentKeyword = SearchBox.Text.Trim();
                // ⚠️ 搜索时清空分类，避免 category + keyword 组合查不到数据
                // 还是不组合查询了，可以保留 _currentCategory
                _currentCategory = null;
                UpdatePageLinkState();
                await LoadGalleryData(_currentCategory, _currentKeyword);
            }
        }


    }
}
