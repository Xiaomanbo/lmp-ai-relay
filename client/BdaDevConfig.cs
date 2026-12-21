using System;
using System.IO;
using System.Reflection;

namespace BdaRelay
{
    /// <summary>
    /// BdaRelay.cfg 的 Dev 测试开关。devTest 打开右键立即故障和 LeftAlt+F 菜单，
    /// devFailure 打开快速随机故障。
    /// </summary>
    public static class BdaDevConfig
    {
        public static bool DevTest { get; private set; }
        public static bool DevFailure { get; private set; }

        public static void Reload()
        {
            var devTest = false;
            var devFailure = false;
            try
            {
                var dllPath = Assembly.GetExecutingAssembly().Location;
                var pluginDir = Path.GetDirectoryName(dllPath);
                if (!string.IsNullOrEmpty(pluginDir))
                {
                    var node = ConfigNode.Load(Path.Combine(pluginDir, "BdaRelay.cfg"));
                    if (node != null)
                    {
                        devTest = IsTrue(node.GetValue("devTest"));
                        devFailure = IsTrue(node.GetValue("devFailure"));
                    }
                }
            }
            catch
            {
            }

            DevTest = devTest;
            DevFailure = devFailure;
        }

        public static void SetDevTest(bool value)
        {
            DevTest = value;
        }

        private static bool IsTrue(string value)
        {
            return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ||
                   string.Equals(value, "1", StringComparison.OrdinalIgnoreCase);
        }
    }
}
