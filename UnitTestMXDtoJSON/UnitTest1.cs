using System;
using System.IO;
using Microsoft.VisualStudio.TestTools.UnitTesting;
using MxdJsonExporter;
using ESRI.ArcGIS.esriSystem;

namespace UnitTestMXDtoJSON
{
    [TestClass]
    public class UnitTest1
    {
        private static AoInitialize _aoInit;

        [ClassInitialize]
        public static void ClassInitialize(TestContext context)
        {
            // 绑定 ArcGIS 许可（根据你的版本选择 ProductCode）
            ESRI.ArcGIS.RuntimeManager.Bind(ESRI.ArcGIS.ProductCode.Desktop);
            _aoInit = new AoInitializeClass();
            _aoInit.Initialize(esriLicenseProductCode.esriLicenseProductCodeAdvanced);
        }

        [ClassCleanup]
        public static void ClassCleanup()
        {
            _aoInit?.Shutdown();
        }

        [TestMethod]
        public void TestMethod1()
        {
            // --- 1. 准备：拼接测试MXD的路径 ---
            string mxdPath = @"E:\地图风格化智能设计工具测试数据\地图风格化智能设计工具测试数据\标准地图测试数据\广州市地图2025模板_test.mxd";

            // 确保测试文件存在
            Assert.IsTrue(File.Exists(mxdPath), $"测试MXD文件不存在: {mxdPath}");

            // --- 2. 执行：调用你的核心提取函数 ---
            // 假设你的提取函数在 MxdHelper 类中，是静态方法
            var parse = new MxdParse();
            parse.ParseAndExportMxd(mxdPath);
        }
    }
}
