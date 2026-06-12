using System;
using System.IO;
using System.Reflection;
namespace MxdJsonExporter
{
    internal static class ExeResourceExtractor
    {
        /// <summary>
        /// 从嵌入资源中提取EXE到用户AppData目录（避免权限问题和重复解压）
        /// </summary>
        public static string GetExePath()
        {
            // 使用 AppData\Local 而非 Temp，避免被系统清理且无需管理员权限
            string targetDir = Path.Combine(
                Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
                "MxdJsonExporter"); // 用你的插件名作为子文件夹

            Directory.CreateDirectory(targetDir);

            string targetPath = Path.Combine(targetDir, "CartoStyleConverter.exe");

            // 可选：通过版本号判断是否需要重新释放，避免每次启动都IO
            if (!File.Exists(targetPath))
            {
                string resourceName = "MxdJsonExporter.CartoStyleConverter.exe"; // ⚠️ 注意：命名空间.文件名
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(resourceName))
                {
                    if (stream == null)
                        throw new FileNotFoundException($"找不到嵌入资源: {resourceName}");

                    using (var fs = new FileStream(targetPath, FileMode.Create, FileAccess.Write))
                    {
                        stream.CopyTo(fs);
                    }
                }
            }

            return targetPath;
        }
    }
}
