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
        // 定义跳转事件
        public event Action OnApplyAndSwitchRequested;

        public PhotoStyleViewer(StyleImageInfo imageinfo, MapDesignManager mapDesigner, MapStateManager stateManager)
        {
            InitializeComponent();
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
        private void PictureBox1_LoadCompleted(object sender, AsyncCompletedEventArgs e)
        {
            if (e.Error != null)
            {
                // 如果下载失败，可以显示一个占位图或提示
                MessageBox.Show($"图片加载失败: {e.Error.Message}");
            }
            // 加载成功的话，PictureBox 会自动显示图片，无需额外代码
        }
        private void tableLayoutPanel1_Paint(object sender, PaintEventArgs e)
        {

        }

        private async void applybutton_Click(object sender, EventArgs e)
        {
            //这个button在点击之后会把当前图片的image_id发送给服务器端，让服务器端可以应用
            string image_id = _info.ImageId;
            if (string.IsNullOrEmpty(_mapState.CurrentStyleJsonPath))
            {
                FileLogger.Info("\n⚠️ 错误: 请先点击提取 MXD 数据！");
                return;
            }
            if (string.IsNullOrEmpty(image_id))
            {
                FileLogger.Info("不存在image_id，不能执行风格迁移");
                return;
            }
            // 2. 触发事件
            OnApplyAndSwitchRequested?.Invoke();
            this.Close();
            // string sessionId = _mapState.CurrentSessionId;
            // if (string.IsNullOrEmpty(sessionId))
            // {
            //     // ✅ 可能是时序问题，尝试短暂等待后重新获取
            //     await Task.Delay(500);
            //     sessionId = _mapState.CurrentSessionId;

            //     if (string.IsNullOrEmpty(sessionId))
            //     {
            //         FileLogger.Info("\n⚠️ 错误: 会话尚未就绪，请稍等...");
            //         return;
            //     }
            // }
            // try
            // {
            //     if (!_mapState.HasStartedChat)
            //     {
            //         // 用户第一次发送消息，AI正式开始对话
            //         await _mapDesigner.StartStyleTransfer(image_id);

            //         // 标记对话已开始
            //         _mapState.MarkChatStarted();
            //     }
            //     else
            //     {
            //         // 已经开始过风格迁移，现在是继续迁移
            //         await _mapDesigner.ContinueStyleTransfer(image_id);
            //     }
            //     // ✅ 风格迁移成功后，自动关闭当前弹窗
            //     this.Close();
            // }
            //catch (Exception ex)
            // {

            //     FileLogger.Error("发生错误：" + ex.Message);
            // }

        }

        private void pictureBox1_Click(object sender, EventArgs e)
        {

        }
    }
}
