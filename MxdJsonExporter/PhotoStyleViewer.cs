using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Data;
using System.Drawing;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MxdJsonExporter
{
    public partial class PhotoStyleViewer : Form
    {
        private readonly StyleImageInfo _info;
        private readonly MapDesignManager _mapDesigner;
        private readonly MapStateManager _mapState;
        // 定义要传输出去选中的imageid  
        public string SelectedImageId { get; private set; }
        // 定义一个事件，当用户点击应用时触发

        public PhotoStyleViewer(StyleImageInfo imageinfo, MapDesignManager mapDesigner, MapStateManager stateManager)
        {
            InitializeComponent();
            this.StartPosition = FormStartPosition.CenterParent;  // ← 加这一行

            _info = imageinfo;
            _mapDesigner = mapDesigner;
            _mapState = stateManager;
            // ✅ 绑定 Load 事件
            this.Load -= PhotoStyleViewer_Load; // 防重复绑定
            this.Load += PhotoStyleViewer_Load;
        }

        private void PhotoStyleViewer_Load(object sender, EventArgs e)
        {
            LoadData();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing)
            {
                try
                {
                    // 解绑 Load 事件（你在构造函数中绑定了）
                    this.Load -= PhotoStyleViewer_Load;
                    if (pictureBox1 != null)
                    {
                        pictureBox1.LoadCompleted -= PictureBox1_LoadCompleted;

                        pictureBox1.CancelAsync();

                        if (pictureBox1.Image != null)
                        {
                            pictureBox1.Image = null; //先置空再释放，防止GDI残留
                            pictureBox1.Image.Dispose();
                            
                        }
                    }
                }
                catch { }

                components?.Dispose();
            }

            base.Dispose(disposing);
        }

        /// <summary>
        /// 改为私有函数，由内部的load事件加载；此方法来填充预览窗体的数据
        /// </summary>
        private void LoadData()
        {
            if (_info == null) return;

            

            // 1. 优先立即填充文本内容（属于同步操作，瞬间完成）
            map_region.Text = $"制图区域：{_info.MapRegion ?? "暂无"}";
            // MapScene 是 List<string>，需要用 string.Join 拼接
            map_scene.Text = $"地图使用场景：{(_info.MapScene != null && _info.MapScene.Count > 0 ? string.Join("、", _info.MapScene): "暂无")}";
            map_dimision.Text = $"地图维度：{_info.MapDimension ?? "暂无"}";
            map_design.Text = $"地图设计风格：{_info.StyleDescription ?? "暂无"}";
            map_color.Text = $"地图主题颜色：{_info.StyleColor ?? "暂无"}";
            styledesc.Text = $"{_info.MapDescription ?? "暂无"}";

            // 2. 异步加载网络图片
            if (!string.IsNullOrEmpty(_info.PreviewUrl))
            {
                pictureBox1.SizeMode = PictureBoxSizeMode.Zoom;

                // 绑定加载完成事件（防止重复绑定，先移除再添加）
                pictureBox1.LoadCompleted -= PictureBox1_LoadCompleted;
                pictureBox1.LoadCompleted += PictureBox1_LoadCompleted;

                // 发起异步加载
                pictureBox1.LoadAsync(_info.PreviewUrl);
            }
        }

        /// <summary>
        /// 图片加载完成后的回调
        /// </summary>
        private void PictureBox1_LoadCompleted(object sender,AsyncCompletedEventArgs e)
        {
            if (IsDisposed)
                return;

            if (pictureBox1 == null)
                return;

            if (pictureBox1.IsDisposed)
                return;

            if (e.Cancelled)
                return;

            if (e.Error != null)
            {
                MessageBox.Show(
                    $"图片加载失败: {e.Error.Message}"
                );
            }
        }

        private void tableLayoutPanel1_Paint(object sender, PaintEventArgs e)
        {

        }

        private void applybutton_Click(object sender, EventArgs e)
        {
            //这个button在点击之后会把当前图片的image_id发送给服务器端，让服务器端可以应用
            string image_id = _info.ImageId;
            // 2. 【核心改动】不再在这里触发事件！
            // 而是将需要的参数暴露出去，然后安全关闭对话框
            this.SelectedImageId = image_id;
            // ✅ 2. 设置对话框结果并关闭（这会唤醒 StyleTransfer 中的 ShowDialog）
            this.DialogResult = DialogResult.OK;
            //if (string.IsNullOrEmpty(_mapState.CurrentStyleJsonPath))
            //{
            //    FileLogger.Info("\n⚠️ 错误: 请先点击提取 MXD 数据！");
            //    return;
            //}
            //if (string.IsNullOrEmpty(image_id))
            //{
            //    FileLogger.Info("不存在image_id，不能执行风格迁移");
            //    return;
            //}         


            //string sessionId = _mapState.CurrentSessionId;
            //if (string.IsNullOrEmpty(sessionId))
            //{
            //    // ✅ 可能是时序问题，尝试短暂等待后重新获取
            //    await Task.Delay(500);
            //    sessionId = _mapState.CurrentSessionId;

            //    if (string.IsNullOrEmpty(sessionId))
            //    {
            //        FileLogger.Info("\n⚠️ 错误: 会话尚未就绪，请稍等...");
            //        return;
            //    }
            //}
            //try
            //{
            //    if (!_mapState.HasStartedChat)
            //    {
            //        // 用户第一次发送消息，AI正式开始对话
            //        await _mapDesigner.StartStyleTransfer(image_id);

            //        // 标记对话已开始
            //        _mapState.MarkChatStarted();
            //    }
            //    else
            //    {
            //        // 已经开始过风格迁移，现在是继续迁移
            //        await _mapDesigner.ContinueStyleTransfer(image_id);
            //    }
            //    // ✅ 风格迁移成功后，自动关闭当前弹窗
            //    this.Close();
            //}
            //catch (Exception ex)
            //{

            //    FileLogger.Error("发生错误：" + ex.Message);
            //}

        }

        private void pictureBox1_Click(object sender, EventArgs e)
        {

        }
    }
}
