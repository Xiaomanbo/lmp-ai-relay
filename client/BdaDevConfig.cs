using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;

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

        // 只保存 SHA-256 摘要，不在源码/文档/安装器中保存或打印明文密码。
        private const string PasswordHash = "8552e76af16e9cd50373d4463093e2217d8bafc5dd896a99fc776ad94b72c4d8";

        public static bool VerifyPassword(string input)
        {
            try
            {
                using (var sha = SHA256.Create())
                {
                    var bytes = sha.ComputeHash(Encoding.UTF8.GetBytes(input ?? ""));
                    var hex = BitConverter.ToString(bytes).Replace("-", "").ToLowerInvariant();
                    return string.Equals(hex, PasswordHash, StringComparison.Ordinal);
                }
            }
            catch
            {
                return false;
            }
        }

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
