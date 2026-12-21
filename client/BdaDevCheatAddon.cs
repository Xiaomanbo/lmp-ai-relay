using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace BdaRelay
{
    /// <summary>
    /// Dev 作弊/测试菜单。BdaRelay.cfg 的 devTest=true 时，
    /// LeftAlt+F 弹出密码框，输入 260167 后打开。
    /// </summary>
    [KSPAddon(KSPAddon.Startup.MainMenu, true)]
    public class BdaDevCheatAddon : MonoBehaviour
    {
        private const string Password = "260167";
        private const int PromptWindowId = 0x42B1;
        private const int MenuWindowId = 0x42B2;

        private bool _showPrompt;
        private bool _authenticated;
        private bool _showHud;
        private string _password = "";
        private string _passwordError = "";
        private string _notice = "";
        private string _pluginDir;
        private string _kspRoot;
        private Rect _promptRect = new Rect(240, 180, 380, 190);
        private Rect _menuRect = new Rect(120, 120, 500, 560);
        private float _fps;

        private void Awake()
        {
            ResolvePaths();
            BdaDevConfig.Reload();
        }

        private void Start()
        {
            ResolvePaths();
            BdaDevConfig.Reload();
        }

        private void ResolvePaths()
        {
            try
            {
                var dllPath = Assembly.GetExecutingAssembly().Location;
                _pluginDir = Path.GetDirectoryName(dllPath);
                var gameData = string.IsNullOrEmpty(_pluginDir) ? null : Directory.GetParent(_pluginDir);
                _kspRoot = gameData == null || gameData.Parent == null ? "" : gameData.Parent.FullName;
            }
            catch
            {
                _pluginDir = "";
                _kspRoot = "";
            }
        }

        private void Update()
        {
            _fps = Time.deltaTime > 0f ? 1f / Time.deltaTime : 0f;

            if (!BdaDevConfig.DevTest)
            {
                _showPrompt = false;
                _authenticated = false;
                _showHud = false;
                return;
            }

            if (!Input.GetKey(KeyCode.LeftAlt) || !Input.GetKeyDown(KeyCode.F)) return;
            if (_authenticated || _showPrompt) return;

            _showPrompt = true;
            _showHud = false;
            _password = "";
            _passwordError = "";
            _notice = "";
        }

        private void OnGUI()
        {
            if (!BdaDevConfig.DevTest) return;

            if (_showPrompt)
                _promptRect = GUILayout.Window(PromptWindowId, _promptRect, DrawPrompt, "BdaRelay Dev Test");

            if (_authenticated)
                _menuRect = GUILayout.Window(MenuWindowId, _menuRect, DrawMenu, "BdaRelay Dev Test");

            if (_showHud && _authenticated) DrawHud();
        }

        private void DrawPrompt(int id)
        {
            GUILayout.Space(6);
            GUILayout.Label("请输入 Dev 测试密码");
            GUILayout.Space(4);
            _password = GUILayout.PasswordField(_password, '*', 20, GUILayout.Width(240));
            if (!string.IsNullOrEmpty(_passwordError)) GUILayout.Label(_passwordError);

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
                _notice = "Dev 测试已解锁";
            }
            else
            {
                _password = "";
                _passwordError = "密码错误";
            }
        }

        private void DrawMenu(int id)
        {
            GUILayout.Label("BdaRelay Dev Test");
            GUILayout.Label("场景: " + HighLogic.LoadedScene);
            GUILayout.Label("FPS: " + Mathf.RoundToInt(_fps));
            var vessel = FlightGlobals.ActiveVessel;
            if (vessel != null)
            {
                var failed = 0;
                if (vessel.parts != null)
                {
                    for (var i = 0; i < vessel.parts.Count; i++)
                    {
                        var part = vessel.parts[i];
                        if (part != null && part.GetComponent<MechanicalFailure>() != null) failed++;
                    }
                }
                GUILayout.Label("飞船: " + vessel.vesselName + " | 部件 " +
                                (vessel.parts == null ? 0 : vessel.parts.Count) + " | 故障 " + failed);
            }
            GUILayout.Space(6);

            if (GUILayout.Button("随机部件立即故障"))
            {
                _notice = MechanicalFailureSystem.ForceRandomFailure() ? "已触发随机故障" : "没有可用部件";
            }
            if (GUILayout.Button("全部部件立即故障"))
            {
                MechanicalFailureSystem.FailAllParts();
                _notice = "已让全部部件故障";
            }
            if (GUILayout.Button("清除故障组件"))
            {
                MechanicalFailureSystem.ClearFailures();
                _notice = "已清除故障组件";
            }
            if (GUILayout.Button("快速随机故障: " + (MechanicalFailureSystem.FastFailureEnabled ? "开" : "关")))
            {
                MechanicalFailureSystem.FastFailureEnabled = !MechanicalFailureSystem.FastFailureEnabled;
                _notice = "快速随机故障已" + (MechanicalFailureSystem.FastFailureEnabled ? "开启" : "关闭");
            }
            if (GUILayout.Button("补满当前飞船资源"))
            {
                MechanicalFailureSystem.RefillResources();
                _notice = "已补满当前飞船资源";
            }
            if (GUILayout.Button("调试 HUD: " + (_showHud ? "开" : "关")))
                _showHud = !_showHud;

            GUILayout.Space(4);
            GUI.enabled = !string.IsNullOrEmpty(_pluginDir);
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
            if (GUILayout.Button("重新加载配置"))
            {
                BdaDevConfig.Reload();
                _notice = "配置已重新加载";
            }
            GUI.enabled = true;
            if (!string.IsNullOrEmpty(_notice)) GUILayout.Label(_notice);
            GUILayout.Space(4);
            if (GUILayout.Button("关闭 Dev 测试菜单"))
            {
                _authenticated = false;
                _showPrompt = false;
                _showHud = false;
            }
            GUI.DragWindow();
        }

        private void DrawHud()
        {
            var failed = 0;
            var parts = 0;
            var vessel = FlightGlobals.ActiveVessel;
            if (vessel != null && vessel.parts != null)
            {
                parts = vessel.parts.Count;
                for (var i = 0; i < vessel.parts.Count; i++)
                {
                    if (vessel.parts[i] != null && vessel.parts[i].GetComponent<MechanicalFailure>() != null)
                        failed++;
                }
            }
            GUI.Label(new Rect(10, 34, 900, 24),
                "BdaRelay Dev | FPS " + Mathf.RoundToInt(_fps) + " | 部件 " + parts + " | 故障 " + failed +
                " | 快速随机 " + (MechanicalFailureSystem.FastFailureEnabled ? "开" : "关"));
        }
    }
}
