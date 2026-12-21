using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace BdaRelay
{
    /// <summary>
    /// 调试模式。BdaRelay.cfg 中 debugDev=true 时启用，
    /// 游戏内 LeftAlt+D 打开密码框，输入 260167 后显示调试面板。
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class BdaRelayDebugAddon : MonoBehaviour
    {
        private const string Password = "260167";
        private const int PromptWindowId = 0x42A1;
        private const int DebugWindowId = 0x42A2;

        private bool _debugDev;
        private bool _devReport;
        private bool _showPrompt;
        private bool _authenticated;
        private bool _showHud;
        private string _password = "";
        private string _passwordError = "";
        private string _notice = "";
        private string _pluginDir;
        private string _gameDataDir;
        private string _kspRoot;
        private string _configPath;
        private Rect _promptRect = new Rect(220, 160, 380, 190);
        private Rect _debugRect = new Rect(100, 100, 520, 620);
        private float _fps;

        private void Awake()
        {
            ResolvePaths();
            LoadConfig();
        }

        private void Start()
        {
            ResolvePaths();
            LoadConfig();
        }

        private void ResolvePaths()
        {
            try
            {
                var dllPath = Assembly.GetExecutingAssembly().Location;
                _pluginDir = Path.GetDirectoryName(dllPath);
                var gameData = string.IsNullOrEmpty(_pluginDir) ? null : Directory.GetParent(_pluginDir);
                _gameDataDir = gameData == null ? "" : gameData.FullName;
                _kspRoot = gameData == null || gameData.Parent == null ? "" : gameData.Parent.FullName;
                _configPath = string.IsNullOrEmpty(_pluginDir) ? "" : Path.Combine(_pluginDir, "BdaRelay.cfg");
            }
            catch
            {
                _pluginDir = "";
                _gameDataDir = "";
                _kspRoot = "";
                _configPath = "";
            }
        }

        private void LoadConfig()
        {
            _debugDev = false;
            _devReport = false;
            try
            {
                if (string.IsNullOrEmpty(_configPath) || !File.Exists(_configPath)) return;
                var node = ConfigNode.Load(_configPath);
                if (node == null) return;
                var value = node.GetValue("debugDev");
                _debugDev = string.Equals(value, "true", StringComparison.OrdinalIgnoreCase) ||
                            string.Equals(value, "1", StringComparison.OrdinalIgnoreCase);
                var reportValue = node.GetValue("devReport");
                _devReport = string.Equals(reportValue, "true", StringComparison.OrdinalIgnoreCase) ||
                             string.Equals(reportValue, "1", StringComparison.OrdinalIgnoreCase);
            }
            catch (Exception e)
            {
                Debug.LogWarning("[BdaRelay] 读取 BdaRelay.cfg 失败: " + e.Message);
            }

            BdaRelayCheckLoader.DevJsonReportEnabled = _devReport;
            BdaDevConfig.Reload();

            if (!_debugDev)
            {
                _showPrompt = false;
                _authenticated = false;
                _showHud = false;
                _password = "";
            }
        }

        private void Update()
        {
            _fps = Time.deltaTime > 0f ? 1f / Time.deltaTime : 0f;

            if (!_debugDev) return;
            if (!Input.GetKey(KeyCode.LeftAlt) || !Input.GetKeyDown(KeyCode.D)) return;
            if (_authenticated || _showPrompt) return;

            _showPrompt = true;
            _showHud = false;
            _password = "";
            _passwordError = "";
            _notice = "";
        }

        private void OnGUI()
        {
            if (!_debugDev) return;

            if (_showPrompt)
                _promptRect = GUILayout.Window(PromptWindowId, _promptRect, DrawPromptWindow, "BdaRelay Debug & Dev");

            if (_authenticated)
                _debugRect = GUILayout.Window(DebugWindowId, _debugRect, DrawDebugWindow, "BdaRelay Debug & Dev");

            if (_showHud && _authenticated)
                DrawHud();
        }

        private void DrawPromptWindow(int id)
        {
            GUILayout.Space(6);
            GUILayout.Label("请输入调试密码");
            GUILayout.Space(4);
            _password = GUILayout.PasswordField(_password, '*', 20, GUILayout.Width(240));
            if (!string.IsNullOrEmpty(_passwordError))
                GUILayout.Label(_passwordError);

            if (Event.current.type == EventType.KeyDown && Event.current.keyCode == KeyCode.Return)
            {
                SubmitPassword();
                Event.current.Use();
            }

            GUILayout.BeginHorizontal();
            if (GUILayout.Button("确认")) SubmitPassword();
            if (GUILayout.Button("取消"))
            {
                _showPrompt = false;
                _password = "";
                _passwordError = "";
            }
            GUILayout.EndHorizontal();
            GUI.DragWindow();
        }

        private void SubmitPassword()
        {
            if (string.Equals(_password, Password, StringComparison.Ordinal))
            {
                _authenticated = true;
                _showPrompt = false;
                _password = "";
                _passwordError = "";
                _notice = "已进入调试模式";
                Debug.Log("[BdaRelay] Debug & Dev 已解锁");
            }
            else
            {
                _password = "";
                _passwordError = "密码错误";
            }
        }

        private void DrawDebugWindow(int id)
        {
            GUILayout.Label("BdaRelay " + (Assembly.GetExecutingAssembly().GetName().Version ?? new Version(0, 0)));
            GUILayout.Label("场景: " + HighLogic.LoadedScene);
            GUILayout.Label("FPS: " + Mathf.RoundToInt(_fps));
            GUILayout.Label("KSP: " + _kspRoot);
            GUILayout.Label("GameData: " + _gameDataDir);
            GUILayout.Label("配置: " + _configPath);
            GUILayout.Label("校验组件已加载: " + BdaRelayCheckLoader.IsCheckLoaded);
            GUILayout.Label("校验状态: " + (BdaRelayCheckLoader.LastCheckPassed ? "通过" : "未通过") +
                            (string.IsNullOrEmpty(BdaRelayCheckLoader.LastCheckMessage)
                                ? ""
                                : " - " + BdaRelayCheckLoader.LastCheckMessage));
            GUILayout.Space(6);

            var oldEnabled = GUI.enabled;
            GUI.enabled = BdaRelayCheckLoader.IsCheckLoaded;

            if (GUILayout.Button("客户端模组校验: " + (BdaRelayCheckLoader.ModCheckEnabled ? "开" : "关")))
                BdaRelayCheckLoader.ModCheckEnabled = !BdaRelayCheckLoader.ModCheckEnabled;

            if (GUILayout.Button("定时复查: " + (BdaRelayCheckLoader.PeriodicCheckEnabled ? "开" : "关")))
                BdaRelayCheckLoader.PeriodicCheckEnabled = !BdaRelayCheckLoader.PeriodicCheckEnabled;

            if (GUILayout.Button("立即执行模组校验"))
            {
                BdaRelayCheckLoader.ForceModCheck();
                _notice = "已请求立即校验";
            }

            GUI.enabled = oldEnabled;

            if (GUILayout.Button("内存看门狗: " + (BdaRelayCheckLoader.WatchdogEnabled ? "开" : "关")))
                BdaRelayCheckLoader.WatchdogEnabled = !BdaRelayCheckLoader.WatchdogEnabled;

            if (GUILayout.Button("调试 HUD: " + (_showHud ? "开" : "关")))
                _showHud = !_showHud;

            if (GUILayout.Button("Dev JSON 报告: " + (_devReport ? "开" : "关")))
            {
                _devReport = !_devReport;
                BdaRelayCheckLoader.DevJsonReportEnabled = _devReport;
            }

            GUI.enabled = !string.IsNullOrEmpty(_pluginDir);
            if (GUILayout.Button("清理 ModuleManager 缓存"))
            {
                ClearModuleManagerCaches();
                _notice = "已清理 ModuleManager 缓存";
            }
            if (GUILayout.Button("打开 BdaRelay 目录"))
            {
                try
                {
                    System.Diagnostics.Process.Start("explorer.exe", "\"" + _pluginDir + "\"");
                }
                catch (Exception e)
                {
                    _notice = "打开目录失败: " + e.Message;
                }
            }
            if (GUILayout.Button("打开 KSP 日志"))
            {
                try
                {
                    var log = Path.Combine(_kspRoot, "KSP.log");
                    if (File.Exists(log)) System.Diagnostics.Process.Start("notepad.exe", "\"" + log + "\"");
                    else _notice = "未找到 KSP.log";
                }
                catch (Exception e)
                {
                    _notice = "打开日志失败: " + e.Message;
                }
            }
            if (GUILayout.Button("重新加载配置"))
            {
                LoadConfig();
                _notice = "配置已重新加载";
            }
            GUI.enabled = oldEnabled;

            if (!string.IsNullOrEmpty(_notice)) GUILayout.Label(_notice);
            GUILayout.Space(6);
            if (GUILayout.Button("关闭调试界面"))
            {
                _authenticated = false;
                _showPrompt = false;
                _showHud = false;
            }
            GUI.DragWindow();
        }

        private void DrawHud()
        {
            var text = "BdaRelay Debug | " + HighLogic.LoadedScene +
                       " | FPS " + Mathf.RoundToInt(_fps) +
                       " | 校验 " + (BdaRelayCheckLoader.ModCheckEnabled ? "开" : "关") +
                       " | 定时 " + (BdaRelayCheckLoader.PeriodicCheckEnabled ? "开" : "关") +
                       " | 看门狗 " + (BdaRelayCheckLoader.WatchdogEnabled ? "开" : "关");
            GUI.Label(new Rect(10, 10, 900, 24), text);
        }

        private void ClearModuleManagerCaches()
        {
            try
            {
                if (string.IsNullOrEmpty(_gameDataDir)) return;
                var names = new[]
                {
                    "ModuleManager.ConfigCache",
                    "ModuleManager.ConfigSHA",
                    "ModuleManager.Physics",
                    "ModuleManager.TechTree"
                };
                foreach (var name in names)
                {
                    var path = Path.Combine(_gameDataDir, name);
                    if (File.Exists(path)) File.Delete(path);
                }
            }
            catch (Exception e)
            {
                _notice = "清理缓存失败: " + e.Message;
            }
        }
    }
}
