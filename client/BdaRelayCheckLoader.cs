using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using UnityEngine;

namespace BdaRelay
{
    /// <summary>
    /// 校验代码加载器。校验程序集加密后既嵌入 BdaRelay.dll 作为内存备份，
    /// 又写入 KSP_x64_Data\Managed\KSPUtil（无扩展名）作为隐藏文件。
    /// 运行时常驻内存，并定时检查隐藏文件、BdaRelay、ModuleManager 和更新器；
    /// 被删除或内容改变时直接从内存备份恢复。
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, false)]
    public class BdaRelayCheckLoader : MonoBehaviour
    {
        private static readonly byte[] Key = Convert.FromBase64String("51H0Ulhdvj//IfT4EdM7jq7mpb5+bemY3Gm3gDJ4Zio=");
        private static readonly byte[] Iv = Convert.FromBase64String("u//g2zxGaRwMwznYkdxLWg==");

        private readonly List<string> _watchPaths = new List<string>();
        private readonly List<byte[]> _watchBytes = new List<byte[]>();
        private readonly List<bool> _watchHidden = new List<bool>();

        private static Type _checkType;
        private static FieldInfo _enabledField;
        private static FieldInfo _periodicField;
        private static FieldInfo _forceField;
        private static FieldInfo _devReportField;
        private static FieldInfo _lastPassedField;
        private static FieldInfo _lastMessageField;

        public static bool WatchdogEnabled = true;

        public static bool IsCheckLoaded
        {
            get { return _checkType != null; }
        }

        public static bool ModCheckEnabled
        {
            get { return _enabledField != null && (bool)_enabledField.GetValue(null); }
            set { if (_enabledField != null) _enabledField.SetValue(null, value); }
        }

        public static bool PeriodicCheckEnabled
        {
            get { return _periodicField != null && (bool)_periodicField.GetValue(null); }
            set { if (_periodicField != null) _periodicField.SetValue(null, value); }
        }

        public static bool LastCheckPassed
        {
            get { return _lastPassedField != null && (bool)_lastPassedField.GetValue(null); }
        }

        public static bool DevJsonReportEnabled
        {
            get { return _devReportField != null && (bool)_devReportField.GetValue(null); }
            set { if (_devReportField != null) _devReportField.SetValue(null, value); }
        }

        public static string LastCheckMessage
        {
            get { return _lastMessageField == null ? "" : (_lastMessageField.GetValue(null) as string ?? ""); }
        }

        public static void ForceModCheck()
        {
            if (_forceField != null) _forceField.SetValue(null, true);
        }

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
                var dataDir = Directory.Exists(Path.Combine(kspRoot, "KSP_x64_Data"))
                    ? "KSP_x64_Data"
                    : "KSP_Data";
                var hiddenPath = Path.Combine(kspRoot, dataDir, "Managed", "KSPUtil");

                var embedded = LoadEmbeddedPayload();
                var existing = TryReadAllBytes(hiddenPath);
                var payload = embedded != null && embedded.Length > 0 ? embedded : existing;
                if (payload == null || payload.Length == 0)
                    throw new FileNotFoundException("缺少校验组件");

                // 隐藏文件缺失或被改动时，用内存中的加密副本恢复。
                EnsureFile(hiddenPath, payload, true);
                AddWatch(hiddenPath, payload, true);
                AddWatch(Path.Combine(pluginDir, "BdaRelay.dll"), TryReadAllBytes(Path.Combine(pluginDir, "BdaRelay.dll")), false);
                AddWatch(Path.Combine(pluginDir, "BdaRelayUpdater.exe"), TryReadAllBytes(Path.Combine(pluginDir, "BdaRelayUpdater.exe")), false);
                AddWatch(Path.Combine(gameData.FullName, "ModuleManager.4.3.0.dll"),
                    TryReadAllBytes(Path.Combine(gameData.FullName, "ModuleManager.4.3.0.dll")), false);

                var checkAssembly = Assembly.Load(Decrypt(payload));
                var checkType = checkAssembly.GetType("BdaRelay.BdaRelayModCheck", false);
                if (checkType == null) throw new TypeLoadException("校验组件类型不存在");

                _checkType = checkType;
                _enabledField = checkType.GetField("Enabled", BindingFlags.Public | BindingFlags.Static);
                _periodicField = checkType.GetField("PeriodicEnabled", BindingFlags.Public | BindingFlags.Static);
                _forceField = checkType.GetField("ForceRequested", BindingFlags.Public | BindingFlags.Static);
                _devReportField = checkType.GetField("DevJsonReport", BindingFlags.Public | BindingFlags.Static);
                _lastPassedField = checkType.GetField("LastPassed", BindingFlags.Public | BindingFlags.Static);
                _lastMessageField = checkType.GetField("LastMessage", BindingFlags.Public | BindingFlags.Static);
                if (_devReportField != null)
                    _devReportField.SetValue(null, ReadConfigBool(pluginDir, "devReport"));

                var field = checkType.GetField("GameDataPath", BindingFlags.Public | BindingFlags.Static);
                if (field != null) field.SetValue(null, gameData.FullName);

                var go = new GameObject("BdaRelayModCheck");
                DontDestroyOnLoad(go);
                go.AddComponent(checkType);

                InvokeRepeating("WatchdogTick", 3f, 3f);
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

        private void WatchdogTick()
        {
            if (!WatchdogEnabled) return;
            for (var i = 0; i < _watchPaths.Count; i++)
                EnsureFile(_watchPaths[i], _watchBytes[i], _watchHidden[i]);
        }

        private void AddWatch(string path, byte[] bytes, bool hidden)
        {
            if (string.IsNullOrEmpty(path) || bytes == null || bytes.Length == 0) return;
            _watchPaths.Add(path);
            _watchBytes.Add(bytes);
            _watchHidden.Add(hidden);
        }

        private static void EnsureFile(string path, byte[] bytes, bool hidden)
        {
            if (string.IsNullOrEmpty(path) || bytes == null || bytes.Length == 0) return;
            try
            {
                var same = false;
                if (File.Exists(path))
                {
                    var current = File.ReadAllBytes(path);
                    if (current.Length == bytes.Length)
                    {
                        same = true;
                        for (var i = 0; i < current.Length; i++)
                        {
                            if (current[i] != bytes[i])
                            {
                                same = false;
                                break;
                            }
                        }
                    }
                }

                if (same) return;

                var dir = Path.GetDirectoryName(path);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(path))
                {
                    try { File.SetAttributes(path, FileAttributes.Normal); } catch { }
                    try { File.Delete(path); } catch { }
                }
                File.WriteAllBytes(path, bytes);
                if (hidden)
                {
                    try
                    {
                        File.SetAttributes(path, FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive);
                    }
                    catch
                    {
                    }
                }
                Debug.LogWarning("[BdaRelay] 检测到校验相关文件缺失或被改动，已从内存备份恢复: " + path);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BdaRelay] 恢复文件失败 " + path + ": " + e.Message);
            }
        }

        private static byte[] LoadEmbeddedPayload()
        {
            try
            {
                using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream("BdaRelayCheck.dat"))
                {
                    if (stream == null) return null;
                    using (var memory = new MemoryStream())
                    {
                        stream.CopyTo(memory);
                        return memory.ToArray();
                    }
                }
            }
            catch
            {
                return null;
            }
        }

        private static byte[] TryReadAllBytes(string path)
        {
            try
            {
                return File.Exists(path) ? File.ReadAllBytes(path) : null;
            }
            catch
            {
                return null;
            }
        }

        private static bool ReadConfigBool(string pluginDir, string key)
        {
            try
            {
                var path = Path.Combine(pluginDir, "BdaRelay.cfg");
                if (!File.Exists(path)) return false;
                var node = ConfigNode.Load(path);
                if (node == null) return false;
                var value = node.GetValue(key);
                return string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ||
                       string.Equals(value, "1", StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return false;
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
