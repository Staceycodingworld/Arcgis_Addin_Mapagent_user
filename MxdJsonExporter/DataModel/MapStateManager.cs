using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows.Forms;

namespace MxdJsonExporter
{
    /// <summary>
    /// 将地图数据状态与UI彻底解耦，作为全局单一事实来源
    /// 职责：监听插件生成的数据状态、调度 Parse + Adapter、对外提供标准 JSON 路径
    /// </summary>
    public class MapStateManager
    {
        private string _standardCartoPath;
        private string _rawMxdPath;
        // Python CLI 适配器的配置  【待修改】这个之后要和插件放一个相对路径      
        private string _adapterExePath = ExeResourceExtractor.GetExePath();
        // 【新增】标识当前是否已经开启了一轮对话
        public bool IsConversationStarted => !string.IsNullOrEmpty(CurrentSessionId);
        public bool HasStartedChat { get; private set; }
        // 核心：对外暴露的只读属性，所有 Tab 和 AI 模块都从这里拿数据
        public string CurrentStyleJsonPath => _standardCartoPath;
        // 用来对需求进行控制；可以控制按钮是否可按
        public bool IsDataReady => !string.IsNullOrEmpty(_standardCartoPath) && File.Exists(_standardCartoPath);
        public string CurrentRawMxdPath => _rawMxdPath;
        public string CurrentSessionId{get; private set;}
        public string CurrentStyleJson { get; private set; }
        // 本地图片风格迁移
        public string UploadImage;
        private readonly string _workspaceDir;
        // 用于全局控制是否要加入背景层
        public bool Hasbackground { get; private set; } = false;
        // 用于记录对话相关的信息
        public int CurrentRound;
        public string SnapshotsDir;

        // 在这里应该包含一些变量用于获取设置页的信息
        public string _apiKey = "";
        public string _llmodel = "";
        public string _llmUrl = "";
        public string _portUrl = "";

        public MapStateManager(string workspaceDir)
        {
            _workspaceDir = workspaceDir;
        }

        // 用于获取每次对话的最新生成的json，方便开启新对话使用
        public void SetCurrentStyleJson(string stylejson)
        {
            CurrentStyleJson = stylejson;
        }

        // 每次对话完成后调用，保存相关的信息
        public void SaveSnapshotAsync(int round, string styleJson)
        {
            FileLogger.Info("workspace=" + _workspaceDir);
            if (!Directory.Exists(_workspaceDir)) Directory.CreateDirectory(_workspaceDir);
            //【待删除】 这是调试用的
            FileLogger.Info("exists=" + Directory.Exists(_workspaceDir));
            string snapStyleJsonPath = Path.Combine(_workspaceDir, $"{round}.json");
            // 保存样式快照
            File.WriteAllText(snapStyleJsonPath, CurrentStyleJson);
        }

        // 读取对应轮次的JSON反序列化
        public void LoadSnapshotAsync(int round)
        {

        }

        // 用来给控制是否设置背景层的变量设置状态
        public void BackgroundAdded()
        {
            Hasbackground = true; 
        }
        public void BackgroundRemoved()
        {
            Hasbackground = false;
        }

        // 为每次会话生成全球唯一id
        public string GenerateSessionId()
        {
            return Guid.NewGuid().ToString();
        }

        // 用来标识和AI的对话是否开始
        public void MarkChatStarted()
        {
            CurrentRound = 1;
            HasStartedChat = true;
        }

        // 开启新会话时分配的session_id
        public void StartNewSession()
        {
            // 这里可以考虑是否要把用户名一起分配上去
            CurrentSessionId = Guid.NewGuid().ToString();
            HasStartedChat = false;
            FileLogger.Info($"新会话开始，ID: {CurrentSessionId}");
        } 

        // 一个专门用于获取工作区间的函数
        public string getWorkspaceDir()
        {
            return _workspaceDir;
        }
       
        // 把调用转换器的部分也放在状态管理里面
        public async Task PrepareMapDataAsync(string rawMxdJsonString)
        {
            //【待删除】 这是调试用的
            FileLogger.Info("PrepareMapDataAsync workspace=" + _workspaceDir);
            if (!Directory.Exists(_workspaceDir)) Directory.CreateDirectory(_workspaceDir);
            //【待删除】 这是调试用的
            FileLogger.Info("exists=" + Directory.Exists(_workspaceDir));
            // 规范化文件命名；这两个文件主要就维护如果mxd或者mxd图层发生变化后的状态，以便于在变化后触发了新对话后使用
            // 这个rawMxdPath是存储解析出的包含layer.josn
            _rawMxdPath = Path.Combine(_workspaceDir, "1_raw_mxd.json");
            _standardCartoPath = Path.Combine(_workspaceDir, "2_standard_carto.json");          

            try
            {
                // ==========================================
                // Step 1: 提取 ArcMap 数据 
                // ==========================================
                Console.WriteLine("[流程] 1. 正在保存提取的原始地图数据...");
                // 将外面传进来的实时 JSON 字符串写入临时文件夹，供 Python Adapter 读取
                await Task.Run(() => File.WriteAllText(_rawMxdPath, rawMxdJsonString));


                // ==========================================
                // Step 2: 唤起 Python CLI 运行 Adapter，展平数据
                // ==========================================
                Console.WriteLine("[流程] 2. 正在清洗格式 (调用 Adapter)...");
                bool adapterSuccess = await Task.Run(() => RunPythonAdapter(_rawMxdPath, _standardCartoPath));
                string cartoJson = File.ReadAllText(
                    _standardCartoPath,
                    Encoding.UTF8
                );
                SetCurrentStyleJson(cartoJson);
                if (!adapterSuccess) return;
            }
            catch (Exception ex)
            {
                // 🔑 修复点4：不要在底层业务类里弹 MessageBox！
                // 应该抛出异常，由 UI 层决定如何展示
                Console.WriteLine($"[流程] 数据准备失败: {ex.Message}");
                throw;
            }
        }
        // --- 辅助方法：调用 Python CLI ---
        private bool RunPythonAdapter(string inputPath, string outputPath)
        {
            ProcessStartInfo psi = new ProcessStartInfo
            {
                FileName = _adapterExePath,
                // 2. Arguments 只传两个用引号包裹的路径，中间用空格隔开
                Arguments = $"\"{inputPath}\" \"{outputPath}\"",

                UseShellExecute = false,
                RedirectStandardOutput = true,
                RedirectStandardError = true,
                CreateNoWindow = true
            };

            using (Process process = Process.Start(psi))
            {
                // 读取标准输出（为了打印转换成功的日志）
                string output = process.StandardOutput.ReadToEnd();
                // 读取错误输出
                string error = process.StandardError.ReadToEnd();

                process.WaitForExit();

                if (process.ExitCode != 0)
                {
                    MessageBox.Show($"Adapter 转换失败！\n\n退出码: {process.ExitCode}\n\n报错信息:\n{error}", "转换错误");
                    return false;
                }
                else
                {
                    // 可选：将转换成功的日志打印到界面的文本框中
                    // AppendToLog($"Adapter 转换完成:\n{output}");
                    return true;
                }
            }
        }

        /// <summary>
        /// 由 ArcMap 事件触发（如 IActiveViewEvents.ItemAdded / ItemDeleted / ContentsChanged）
        /// 内部自动完成 ParseMXD -> Adapter 的全链路
        /// </summary>
    }
}
