using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using LmpClient.Events;
using LmpClient.Systems.ModApi;
using LmpClient.Network;
using LmpCommon.Message.Data;
using UnityEngine;

namespace BdaRelay
{
    /// <summary>
    /// 严格模组校验：扫描本地 GameData 的模组文件夹和 DLL 哈希，
    /// 通过 LMP ModApi 发给服务端比对；不一致则全屏警告并 30 秒后退出。
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, false)]
    public class BdaRelayModCheck : MonoBehaviour
    {
        public static string GameDataPath = "";
        public static bool Enabled = true;
        public static bool PeriodicEnabled = true;
        public static bool ForceRequested = false;
        public static bool DevJsonReport = false;
        public static bool LastPassed = false;
        public static string LastMessage = "";
        private const string Channel = "ModCheck";
        private const float SendIntervalSeconds = 5f;
        private const float RecheckIntervalSeconds = 30f;
        private const float TimeoutSeconds = 90f;
        private const float QuitDelaySeconds = 30f;

        private float _nextSendTime;
        private float _deadline;
        private float _quitAt;
        private bool _failed;
        private bool _passed;
        private bool _subscribed;
        private string _message = "";
        private byte[] _request;
        private GUIStyle _titleStyle;
        private GUIStyle _bodyStyle;

        private void Start()
        {
            try
            {
                EnsureSubscribed();
                _request = BuildManifest();
                _deadline = Time.realtimeSinceStartup + TimeoutSeconds;
                SendRequest();
            }
            catch (Exception e)
            {
                RetryLater("模组校验初始化失败，稍后重试: " + e.Message);
            }
        }

        private void EnsureSubscribed()
        {
            if (_subscribed) return;
            ModApiEvent.onModMessageReceived.Add(OnModMessageReceived);
            _subscribed = true;
        }

        private void OnDestroy()
        {
            try
            {
                if (_subscribed) ModApiEvent.onModMessageReceived.Remove(OnModMessageReceived);
                _subscribed = false;
            }
            catch
            {
            }
        }

        private void RetryLater(string message)
        {
            Debug.LogWarning("[BdaRelay] " + message);
            _request = null;
            _passed = false;
            _nextSendTime = Time.realtimeSinceStartup + 10f;
            _deadline = Time.realtimeSinceStartup + TimeoutSeconds;
        }

        private void Update()
        {
            if (_failed)
            {
                if (Time.realtimeSinceStartup >= _quitAt)
                    Application.Quit();
                return;
            }

            if (!Enabled) return;

            if (ForceRequested)
            {
                ForceRequested = false;
                _nextSendTime = Time.realtimeSinceStartup;
            }

            if (_passed && !PeriodicEnabled) return;

            if (Time.realtimeSinceStartup >= _nextSendTime)
            {
                try
                {
                    EnsureSubscribed();
                    _request = BuildManifest();
                    SendRequest();
                }
                catch (Exception e)
                {
                    RetryLater("模组定时校验失败，稍后重试: " + e.Message);
                    return;
                }
            }

            if (!_passed && Time.realtimeSinceStartup >= _deadline)
                RetryLater("无法连接服务器完成模组校验，稍后重试。请确认 LMP 已连接，且服务器已配置 modlist.json。");
        }

        private void SendRequest()
        {
            _nextSendTime = Time.realtimeSinceStartup + (_passed ? RecheckIntervalSeconds : SendIntervalSeconds);
            _deadline = Time.realtimeSinceStartup + TimeoutSeconds;
            if (_request == null || _request.Length == 0) return;

            try
            {
                // 14KB 的清单必须可靠传输；ModApiSystem 的 3 参重载默认 unreliable。
                var msgData = NetworkMain.CliMsgFactory.CreateNewMessageData<ModMsgData>();
                msgData.ModName = Channel;
                msgData.Relay = false;
                msgData.Reliable = true;
                msgData.Data = _request;
                msgData.NumBytes = _request.Length;
                ModApiSystem.Singleton.MessageSender.SendMessage(msgData);
            }
            catch
            {
                // 未连接时静默，稍后重试
            }
        }

        private void OnModMessageReceived(string modName, byte[] data)
        {
            if (_failed || !Enabled || modName != Channel || data == null || data.Length == 0) return;

            if (data[0] == 1)
            {
                if (!_passed) Debug.Log("[BdaRelay] 模组列表校验通过，之后每 30 秒复查");
                _passed = true;
                LastPassed = true;
                LastMessage = "校验通过";
                _deadline = float.MaxValue;
                _nextSendTime = Time.realtimeSinceStartup + RecheckIntervalSeconds;
                return;
            }

            var raw = data.Length > 1 ? Encoding.UTF8.GetString(data, 1, data.Length - 1) : "服务端拒绝";
            const string marker = "\n<<<BDARELAY_JSON>>>\n";
            var markerIndex = raw.IndexOf(marker, StringComparison.Ordinal);
            var message = markerIndex >= 0 ? raw.Substring(0, markerIndex) : raw;
            if (DevJsonReport && markerIndex >= 0)
            {
                try
                {
                    var json = raw.Substring(markerIndex + marker.Length);
                    var kspRoot = string.IsNullOrEmpty(GameDataPath)
                        ? null
                        : (Directory.GetParent(GameDataPath) == null ? null : Directory.GetParent(GameDataPath).FullName);
                    if (!string.IsNullOrEmpty(kspRoot))
                    {
                        var reportPath = Path.Combine(kspRoot, "BdaRelay-modcheck-report.json");
                        File.WriteAllText(reportPath, json, new UTF8Encoding(false));
                        Debug.LogWarning("[BdaRelay] 已写入模组差异报告: " + reportPath);
                    }
                }
                catch (Exception e)
                {
                    Debug.LogWarning("[BdaRelay] 写入模组差异报告失败: " + e.Message);
                }
            }
            LastPassed = false;
            LastMessage = message;
            Fail(message, true);
        }

        private void Fail(string message, bool launchUpdater)
        {
            if (_failed) return;

            if (launchUpdater && TryLaunchUpdater())
            {
                _failed = true;
                Debug.LogWarning("[BdaRelay] 模组校验失败，已启动自动更新器并退出 KSP。");
                Application.Quit();
                return;
            }

            _failed = true;
            _message = message;
            _quitAt = Time.realtimeSinceStartup + QuitDelaySeconds;
            DontDestroyOnLoad(gameObject);
            Debug.LogWarning("[BdaRelay] 模组校验失败: " + message);
        }

        private static bool TryLaunchUpdater()
        {
            try
            {
                var dllPath = Assembly.GetExecutingAssembly().Location;
                var pluginDir = string.IsNullOrEmpty(GameDataPath)
                    ? Path.GetDirectoryName(dllPath)
                    : Path.Combine(GameDataPath, "BdaRelay");
                if (string.IsNullOrEmpty(pluginDir)) return false;

                var gameData = string.IsNullOrEmpty(GameDataPath)
                    ? Directory.GetParent(pluginDir)
                    : new DirectoryInfo(GameDataPath);
                if (gameData == null || gameData.Parent == null) return false;

                var kspRoot = gameData.Parent.FullName;
                var updater = Path.Combine(pluginDir, "BdaRelayUpdater.exe");
                if (!File.Exists(updater)) return false;

                var args = "--target=\"" + kspRoot.TrimEnd('\\') + "\" --yes --restart --wait-exit --no-pause";
                var info = new System.Diagnostics.ProcessStartInfo
                {
                    FileName = updater,
                    Arguments = args,
                    WorkingDirectory = kspRoot,
                    UseShellExecute = true,
                    Verb = "runas"
                };
                System.Diagnostics.Process.Start(info);
                return true;
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BdaRelay] 启动自动更新器失败: " + e.Message);
                return false;
            }
        }

        private void OnGUI()
        {
            if (!_failed) return;

            GUI.depth = -10000;

            var old = GUI.color;
            GUI.color = new Color(0.08f, 0f, 0f, 0.96f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = old;

            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    fontSize = Math.Max(26, Screen.height / 26),
                    fontStyle = FontStyle.Bold
                };
                _titleStyle.normal.textColor = new Color(1f, 0.85f, 0.25f);

                _bodyStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.UpperCenter,
                    wordWrap = true,
                    fontSize = Math.Max(16, Screen.height / 56)
                };
                _bodyStyle.normal.textColor = Color.white;
            }

            var remaining = Math.Max(0, Mathf.CeilToInt(_quitAt - Time.realtimeSinceStartup));
            var margin = Math.Max(28, Screen.width / 14);
            var width = Screen.width - margin * 2;
            var titleRect = new Rect(margin, Screen.height * 0.12f, width, Math.Max(90f, Screen.height * 0.16f));
            var bodyRect = new Rect(margin, titleRect.yMax + 14f, width, Screen.height * 0.46f);
            var footerRect = new Rect(margin, Screen.height * 0.80f, width, Screen.height * 0.12f);

            GUI.Label(titleRect, "模组校验失败\nMod list verification failed", _titleStyle);
            GUI.Label(bodyRect,
                _message + "\n\n请按服务器提供的模组列表安装，多一个或少一个都不行。", _bodyStyle);
            GUI.Label(footerRect, "KSP 将在 " + remaining + " 秒后自动退出。", _bodyStyle);
        }

        private static byte[] BuildManifest()
        {
            var dllPath = Assembly.GetExecutingAssembly().Location;
            var pluginDir = Path.GetDirectoryName(dllPath);
            var gameData = string.IsNullOrEmpty(GameDataPath)
                ? (pluginDir == null ? null : Directory.GetParent(pluginDir))
                : new DirectoryInfo(GameDataPath);
            if (gameData == null || !Directory.Exists(gameData.FullName))
                throw new DirectoryNotFoundException("找不到 GameData 目录");

            var excluded = new HashSet<string>(StringComparer.OrdinalIgnoreCase)
            {
                "Squad", "SquadExpansion"
            };

            var mods = new List<string>();
            foreach (var dir in Directory.GetDirectories(gameData.FullName))
            {
                var name = Path.GetFileName(dir);
                if (!excluded.Contains(name)) mods.Add(name);
            }
            mods.Sort(StringComparer.OrdinalIgnoreCase);

            var dlls = new SortedDictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (var file in Directory.GetFiles(gameData.FullName, "*.dll", SearchOption.AllDirectories))
            {
                var relative = file.Substring(gameData.FullName.Length + 1).Replace('\\', '/');
                var topDir = relative.Split('/')[0];
                if (excluded.Contains(topDir)) continue;
                dlls[relative] = Sha256(file);
            }

            var sb = new StringBuilder();
            sb.Append("{\"version\":1,\"mods\":[");
            for (var i = 0; i < mods.Count; i++)
            {
                if (i > 0) sb.Append(',');
                sb.Append('"').Append(JsonEscape(mods[i])).Append('"');
            }
            sb.Append("],\"dlls\":{");
            var first = true;
            foreach (var pair in dlls)
            {
                if (!first) sb.Append(',');
                first = false;
                sb.Append('"').Append(JsonEscape(pair.Key)).Append("\":\"")
                    .Append(pair.Value).Append('"');
            }
            sb.Append("}}");
            return Encoding.UTF8.GetBytes(sb.ToString());
        }

        private static string Sha256(string path)
        {
            using (var sha = SHA256.Create())
            using (var stream = File.OpenRead(path))
                return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
        }

        private static string JsonEscape(string value)
        {
            return (value ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"");
        }
    }
}
