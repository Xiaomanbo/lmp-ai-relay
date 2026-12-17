using System;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using UnityEngine;

namespace BdaRelay
{
    /// <summary>
    /// 校验代码加载器。真正的模组校验程序集经过 AES 加密，隐藏在
    /// KSP_x64_Data\Managed\KSPUtil（无扩展名）中，由 BdaRelay 在运行时解密加载。
    /// 隐藏文件缺失或解密失败时直接结束 KSP，防止通过删除校验绕过。
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, false)]
    public class BdaRelayCheckLoader : MonoBehaviour
    {
        private static readonly byte[] Key = Convert.FromBase64String("51H0Ulhdvj//IfT4EdM7jq7mpb5+bemY3Gm3gDJ4Zio=");
        private static readonly byte[] Iv = Convert.FromBase64String("u//g2zxGaRwMwznYkdxLWg==");
        private static readonly string[] HiddenFileNames =
        {
            "KSP_x64_Data\\Managed\\KSPUtil",
            "KSP_Data\\Managed\\KSPUtil"
        };

        private void Start()
        {
            try
            {
                var dllPath = Assembly.GetExecutingAssembly().Location;
                var pluginDir = Path.GetDirectoryName(dllPath);
                if (string.IsNullOrEmpty(pluginDir)) throw new DirectoryNotFoundException("找不到 BdaRelay 目录");

                var gameData = Directory.GetParent(pluginDir);
                if (gameData == null || gameData.Parent == null)
                    throw new DirectoryNotFoundException("找不到 KSP 根目录");

                var kspRoot = gameData.Parent.FullName;
                string hiddenPath = null;
                foreach (var name in HiddenFileNames)
                {
                    var candidate = Path.Combine(kspRoot, name);
                    if (File.Exists(candidate))
                    {
                        hiddenPath = candidate;
                        break;
                    }
                }

                if (hiddenPath == null)
                    throw new FileNotFoundException("缺少校验组件");

                var payload = Decrypt(File.ReadAllBytes(hiddenPath));
                var checkAssembly = Assembly.Load(payload);
                var checkType = checkAssembly.GetType("BdaRelay.BdaRelayModCheck", false);
                if (checkType == null) throw new TypeLoadException("校验组件类型不存在");

                var field = checkType.GetField("GameDataPath", BindingFlags.Public | BindingFlags.Static);
                if (field != null) field.SetValue(null, gameData.FullName);

                var go = new GameObject("BdaRelayModCheck");
                DontDestroyOnLoad(go);
                go.AddComponent(checkType);
            }
            catch (Exception e)
            {
                Debug.LogError("[BdaRelay] 校验组件加载失败，KSP 即将退出: " + e.Message);
                try
                {
                    ScreenMessages.PostScreenMessage("BdaRelay 校验组件缺失或损坏，KSP 即将退出。", 4f,
                        ScreenMessageStyle.UPPER_CENTER);
                }
                catch
                {
                }
                Invoke("QuitNow", 3f);
            }
        }

        private void QuitNow()
        {
            Application.Quit();
        }

        private static byte[] Decrypt(byte[] data)
        {
            using (var aes = Aes.Create())
            {
                aes.Key = Key;
                aes.IV = Iv;
                aes.Mode = CipherMode.CBC;
                aes.Padding = PaddingMode.PKCS7;
                using (var input = new MemoryStream(data))
                using (var crypto = new CryptoStream(input, aes.CreateDecryptor(), CryptoStreamMode.Read))
                using (var output = new MemoryStream())
                {
                    crypto.CopyTo(output);
                    return output.ToArray();
                }
            }
        }
    }
}
