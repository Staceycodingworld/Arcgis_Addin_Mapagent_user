using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace MxdJsonExporter
{
    // 静态类不需要被初始化， C# 的运行时（CLR）自动隐式完成的
    // 这里是静态类的自动加载特性和文件夹的按需创建
    internal static class FileLogger
    {
        private static readonly object _lock = new object();

        // 不放在临时文件夹下，因为会被清理：%LOCALAPPDATA%\MapDesigner\logs\addin.log
        public static string LogDir =>
            Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                         "MapDesigner", "logs");

        public static string LogFile => Path.Combine(LogDir, "addin.log");

        public static void Info(string message) => Write("INFO", message);
        public static void Warn(string message) => Write("WARN", message);
        public static void Error(string message, Exception ex = null)
            => Write("ERROR", ex == null ? message : $"{message}\r\n{ex}");

        private static void Write(string level, string message)
        {
            try
            {
                Directory.CreateDirectory(LogDir);
                var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{level}] {message}\r\n";
                lock (_lock)
                {
                    File.AppendAllText(LogFile, line, Encoding.UTF8);
                }
            }
            catch
            {
                // 日志写入失败不能影响业务流程（可选择忽略）
            }
        }
    }
}
