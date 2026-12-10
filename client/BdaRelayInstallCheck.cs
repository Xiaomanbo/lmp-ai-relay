using System;
using System.IO;
using System.Reflection;
using UnityEngine;

namespace BdaRelay
{
    /// <summary>
    /// 启动时检查插件是否安装在 GameData/BdaRelay/BdaRelay.dll。
    /// 如果装错位置，显示全屏警告并在 30 秒后退出 KSP，避免玩家带着坏安装进服务器。
    /// </summary>
    [KSPAddon(KSPAddon.Startup.Instantly, false)]
    public class BdaRelayInstallCheck : MonoBehaviour
    {
        private const float QuitDelaySeconds = 30f;

        private bool _badInstall;
        private string _actualPath = "";
        private string _expectedPath = "";
        private float _quitAt;
        private GUIStyle _titleStyle;
        private GUIStyle _bodyStyle;

        private void Start()
        {
            if (IsCorrectInstall(out _actualPath, out _expectedPath))
            {
                Destroy(this);
                return;
            }

            _badInstall = true;
            _quitAt = Time.realtimeSinceStartup + QuitDelaySeconds;
            DontDestroyOnLoad(gameObject);
        }

        private void Update()
        {
            if (!_badInstall) return;

            if (Time.realtimeSinceStartup >= _quitAt)
                Application.Quit();
        }

        private void OnGUI()
        {
            if (!_badInstall) return;

            GUI.depth = -10000;

            var oldColor = GUI.color;
            GUI.color = new Color(0.08f, 0f, 0f, 0.96f);
            GUI.DrawTexture(new Rect(0, 0, Screen.width, Screen.height), Texture2D.whiteTexture);
            GUI.color = oldColor;

            if (_titleStyle == null)
            {
                _titleStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    fontSize = Math.Max(26, Screen.height / 24),
                    fontStyle = FontStyle.Bold
                };
                _titleStyle.normal.textColor = new Color(1f, 0.85f, 0.25f);

                _bodyStyle = new GUIStyle(GUI.skin.label)
                {
                    alignment = TextAnchor.MiddleCenter,
                    wordWrap = true,
                    fontSize = Math.Max(16, Screen.height / 48)
                };
                _bodyStyle.normal.textColor = Color.white;
            }

            var remaining = Math.Max(0, Mathf.CeilToInt(_quitAt - Time.realtimeSinceStartup));
            var margin = Math.Max(24, Screen.width / 20);
            var rect = new Rect(margin, Screen.height * 0.18f,
                Screen.width - margin * 2, Screen.height * 0.64f);

            GUI.Label(rect, "BdaRelay 安装路径错误\nBdaRelay installed in the wrong folder", _titleStyle);

            var body = "当前 DLL：\n" + _actualPath +
                       "\n\n正确位置：\n" + _expectedPath +
                       "\n\n请把整个 BdaRelay 文件夹放到 KSP 的 GameData 下：\n" +
                       "GameData\\BdaRelay\\BdaRelay.dll" +
                       "\n\nKSP 将在 " + remaining + " 秒后自动退出。\n" +
                       "KSP will close automatically in " + remaining + " seconds.";

            GUI.Label(new Rect(rect.x, rect.y + rect.height * 0.28f, rect.width, rect.height * 0.7f),
                body, _bodyStyle);
        }

        private static bool IsCorrectInstall(out string actualPath, out string expectedPath)
        {
            actualPath = "";
            expectedPath = "";

            try
            {
                var location = Assembly.GetExecutingAssembly().Location;
                if (string.IsNullOrEmpty(location))
                {
                    var codeBase = Assembly.GetExecutingAssembly().CodeBase;
                    if (!string.IsNullOrEmpty(codeBase) && codeBase.StartsWith("file://", StringComparison.OrdinalIgnoreCase))
                        location = new Uri(codeBase).LocalPath;
                }

                if (string.IsNullOrEmpty(location)) return true; // 无法判断时不阻塞玩家

                actualPath = Path.GetFullPath(location);
                var pluginDir = Path.GetDirectoryName(actualPath);
                if (string.IsNullOrEmpty(pluginDir)) return true;

                DirectoryInfo gameDataDir = null;
                var cursor = new DirectoryInfo(pluginDir);
                while (cursor != null)
                {
                    if (string.Equals(cursor.Name, "GameData", StringComparison.OrdinalIgnoreCase))
                    {
                        gameDataDir = cursor;
                        break;
                    }
                    cursor = cursor.Parent;
                }

                if (gameDataDir == null) return true;

                var expectedDir = Path.Combine(gameDataDir.FullName, "BdaRelay");
                expectedPath = Path.Combine(expectedDir, "BdaRelay.dll");

                return string.Equals(
                    Path.GetFullPath(pluginDir).TrimEnd(Path.DirectorySeparatorChar),
                    Path.GetFullPath(expectedDir).TrimEnd(Path.DirectorySeparatorChar),
                    StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
                return true; // 路径检查本身不能导致误退出
            }
        }
    }
}
