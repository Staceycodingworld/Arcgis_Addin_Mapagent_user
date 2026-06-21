using ESRI.ArcGIS.ArcMap;
using ESRI.ArcGIS.ArcMapUI;
using ESRI.ArcGIS.Carto;
using Newtonsoft.Json;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;

namespace MxdJsonExporter
{
    public class MapEventWatcher
    {
        /// <summary>     
        /// 职责：监听Arcmap的数据状态
        /// </summary>
        /// 
        // 这里只是声明了这些变量
        // ✅ 新增：对外暴露的纯净事件，UI 层订阅这个
        public event EventHandler DocumentClosed;
        private readonly MapStateManager _stateManager;
        private readonly IMxDocument _mxDoc;
        //private IDocumentEvents_Event _documentEvents;
        // 新增的为了防止出现解析不及时，以及事件连续触发-- 防抖
        private readonly object _sync = new object();
        private bool _refreshing = false;
        private bool _pending = false;
        private IActiveViewEvents_Event _activeViewEvents;
        private bool _isClosing = false; // 状态锁：防止清理逻辑被多次执行
        private CancellationTokenSource _closeCts;
        // 应用程序级别事件（生命周期）
        private IDocumentEvents_Event _appDocEvents;   
        // 新增一个标志位，用于记录是否有新文档正在打开
        private bool _isNewDocOpening = false;


        public MapEventWatcher(IMxDocument mxDoc, MapStateManager stateManager)
        {
            _stateManager = stateManager;
            _mxDoc = mxDoc;
            // ✅ 核心修改：在构造函数中绑定【应用程序级别】的文档事件，全局只绑定一次！
            // 这样它监听的是 ArcMap 整体的打开/关闭，而不是某个具体 Map 的打开/关闭
            _appDocEvents = ArcMap.Application.Document as IDocumentEvents_Event;            
            if (_appDocEvents != null)
            {
                _appDocEvents.OpenDocument += OnOpenDocument;
                _appDocEvents.CloseDocument += OnCloseDocument;
            }
            // ✅ 监听 WinForms 应用程序级别的退出事件
            System.Windows.Forms.Application.ApplicationExit += OnApplicationExit;

        }

        // ✅ 只依赖一个动作，不依赖具体类
        public Func<Task> ClearSessionAction { get; set; }

        private void OnApplicationExit(object sender, EventArgs e)
        {
            try
            {
                FileLogger.Info("ArcMap 进程正在退出，执行最终 Session 清理...");

                if (ClearSessionAction == null)
                {
                    FileLogger.Warn("清理委托未绑定，跳过退出清理。");
                    return;
                }

                // ✅ 同步阻塞等待，最多给 3 秒，防止卡死退出流程
                var task = ClearSessionAction();
                bool completed = task.Wait(TimeSpan.FromSeconds(3));

                if (!completed)
                    FileLogger.Warn("退出清理超时(3s)，放弃等待。");
                else
                    FileLogger.Info("退出清理完成。");
            }
            catch (Exception ex)
            {
                // 退出阶段的异常只能记录，不能抛出
                FileLogger.Error("退出时清理失败", ex);
            }
        }

        public async Task RefreshNowAsync(int delayMs = 200)
        {
            // 简单的“合并触发”：如果正在刷新，则标记 pending，等当前结束后再跑一次
            lock (_sync)
            {
                if (_refreshing)
                {
                    _pending = true;
                    return;
                }
                _refreshing = true;
            }

            try
            {
                if (delayMs > 0)
                    await Task.Delay(delayMs);

                // 1) UI线程：解析 ArcObjects（这里必须是调用者所在STA线程；事件一般在UI线程触发）
                object structure = ParseMxdui.ParseMxdToStructure(_mxDoc);

                // 2) 后台：序列化
                string json = await Task.Run(() => JsonConvert.SerializeObject(structure, Formatting.Indented));

                // 3) 写入状态
                await _stateManager.PrepareMapDataAsync(json);
            }
            finally
            {
                bool runAgain = false;
                lock (_sync)
                {
                    _refreshing = false;
                    runAgain = _pending;
                    _pending = false;
                }

                if (runAgain)
                    await RefreshNowAsync(delayMs: 200);
                
            }
        }

        // 这样改，加了delay是为了防止在contents_changed之后疯狂触发事件
        private async void OnOpenDocument()
        {
            Console.WriteLine("MXD已打开");
            // ✅ 标记新文档正在打开
            _isNewDocOpening = true;
            _isClosing = false; // 重置关闭状态锁

            await Task.Delay(500);

            // 这是为了防止如果新打开了mxd之后还绑定在旧的上面
            // ✅ 重新绑定新 FocusMap 的 ActiveViewEvents
            try { Bind(_mxDoc.FocusMap); } catch { }

            await RefreshNowAsync(0);

            // ✅ 新文档加载完毕，重置标志位
            _isNewDocOpening = false;
        }

        private async void OnMapChanged(object item)
        {
            await RefreshNowAsync(delayMs: 200);
        }

        private async void OnCloseDocument()
        {
            if (_isClosing) return;
            _isClosing = true;

            _closeCts?.Cancel();
            _closeCts?.Dispose();

            var cts = new CancellationTokenSource();
            _closeCts = cts;

            try
            {
                await Task.Delay(500, cts.Token);
                // ✅ 核心优化：如果 500ms 后发现有新文档正在打开，说明这是 ArcMap 的“假关闭”
                if (_isNewDocOpening)
                {
                    FileLogger.Info("MXD 关闭被拦截：检测到新文档正在打开，属于文档切换，跳过清理");
                    _isClosing = false; // 重置状态锁
                    return;
                }
                // ✅ 同步阻塞等待，最多给 3 秒，防止卡死退出流程
                var task = ClearSessionAction();
                bool completed = task.Wait(TimeSpan.FromSeconds(3));
                FileLogger.Info("MXD 已真正关闭，触发 DocumentClosed 事件");
                DocumentClosed?.Invoke(this, EventArgs.Empty);
            }
            catch (TaskCanceledException)
            {
                _isClosing = false;
                FileLogger.Info("MXD 关闭被取消，属于文档切换异动，已保护");
                return;
            }
            finally
            {
                if (_closeCts == cts) { _closeCts.Dispose(); _closeCts = null; }
            }
        }
        // 细化事件粒度
        //private async void OnContentsChanged()
        //{
        //    await RefreshNowAsync(delayMs: 200);
        //}
        //  这里是绑定这些事件，本质是吧函数挂到ArcMap生命周期上，Arcmap内部有mxd变化就会触发这个
        public void Bind(IMap map)
        {
            Unbind();

            //_documentEvents = _mxDoc as IDocumentEvents_Event;
            //if (_documentEvents != null)
            //{
            //    _documentEvents.OpenDocument += OnOpenDocument;
            //    _documentEvents.CloseDocument += OnCloseDocument; // ⭐新增
            //}             
            _activeViewEvents = map as IActiveViewEvents_Event;
            if (_activeViewEvents != null)
            {
                _activeViewEvents.ItemAdded += OnMapChanged;
                _activeViewEvents.ItemDeleted += OnMapChanged;
            }
        }
        // 清理订阅，当dispose释放资源的时候调用
        public void Unbind()
        {
            //if (_documentEvents != null)
            //{
            //    _documentEvents.OpenDocument -= OnOpenDocument;
            //    _documentEvents.CloseDocument -= OnCloseDocument;
            //}              
            if (_activeViewEvents != null)
            {
                _activeViewEvents.ItemAdded -= OnMapChanged;
                _activeViewEvents.ItemDeleted -= OnMapChanged;
            }

            //_documentEvents = null;
            _activeViewEvents = null;
        }
    }
}
