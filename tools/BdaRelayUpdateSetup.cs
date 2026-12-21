using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

internal static class BdaRelayUpdateSetup
{
    private const string UpdateResource = "BdaRelayUpdate.zip";

    private static int Main(string[] args)
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }

        var noPause = false;
        var yes = false;
        var checkOnly = false;
        var enableDev = true;
        string forcedTarget = null;

        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--no-pause", StringComparison.OrdinalIgnoreCase)) noPause = true;
            else if (string.Equals(args[i], "--yes", StringComparison.OrdinalIgnoreCase)) yes = true;
            else if (string.Equals(args[i], "--check", StringComparison.OrdinalIgnoreCase)) checkOnly = true;
            else if (string.Equals(args[i], "--no-dev", StringComparison.OrdinalIgnoreCase)) enableDev = false;
            else if (args[i].StartsWith("--target=", StringComparison.OrdinalIgnoreCase))
                forcedTarget = args[i].Substring("--target=".Length).Trim('"');
        }

        try
        {
            Console.WriteLine("LMP 客户端增量更新安装器");
            Console.WriteLine("BdaRelay 0.6.11（Dev 测试版，不包含完整模组包）");
            Console.WriteLine();

            if (checkOnly) return CheckUpdate();

            Console.WriteLine("正在检查 KSP 是否运行...");
            if (Process.GetProcessesByName("KSP_x64").Length > 0)
            {
                Console.WriteLine("检测到 KSP_x64.exe 正在运行，请先关闭游戏再安装。");
                Pause(noPause);
                return 2;
            }

            Console.WriteLine("正在搜索本地 KSP 实例...");
            List<string> found;
            if (!string.IsNullOrWhiteSpace(forcedTarget))
            {
                found = new List<string> { Path.GetFullPath(forcedTarget) };
                Console.WriteLine("目标: " + found[0]);
            }
            else
            {
                found = FindAllKsp();
            }

            if (found.Count == 0)
            {
                Console.WriteLine("没有找到带 GameData 的 KSP 实例（KSP_x64.exe）。");
                Pause(noPause);
                return 1;
            }

            if (string.IsNullOrWhiteSpace(forcedTarget))
            {
                Console.WriteLine("找到 " + found.Count + " 个 KSP 实例：");
                for (var i = 0; i < found.Count; i++) Console.WriteLine("  [" + (i + 1) + "] " + found[i]);
            }

            var selected = string.IsNullOrWhiteSpace(forcedTarget) ? ChooseInstance(found) : found[0];
            if (string.IsNullOrWhiteSpace(selected))
            {
                Console.WriteLine("已取消安装。");
                Pause(noPause);
                return 0;
            }

            var gameData = Path.Combine(selected, "GameData");
            if (!Directory.Exists(gameData))
            {
                Console.WriteLine("目标没有 GameData，无法安装：" + selected);
                Pause(noPause);
                return 1;
            }

            Console.WriteLine();
            Console.WriteLine("目标 KSP: " + selected);
            Console.WriteLine("将只更新：GameData\\BdaRelay 和 KSP_x64_Data\\Managed\\KSPUtil");
            Console.WriteLine("不会删除 Squad、SquadExpansion 或其他模组。");
            Console.WriteLine("会先备份旧 BdaRelay 文件。");
            if (enableDev)
            {
                Console.WriteLine("安装后会启用 Dev 测试模式（devTest=true, devFailure=true）。");
                Console.WriteLine("游戏内 LeftAlt+F 调试菜单密码：260167");
            }
            else
            {
                Console.WriteLine("将关闭 Dev 测试模式（devTest=false, devFailure=false）。");
            }

            if (!yes)
            {
                Console.Write("按回车开始安装，输入 N 取消：");
                var input = Console.ReadLine();
                if (input != null && string.Equals(input.Trim(), "N", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("已取消安装。");
                    Pause(noPause);
                    return 0;
                }
            }

            var success = InstallUpdate(selected, enableDev);
            Console.WriteLine(success ? "更新完成。" : "更新失败。");
            if (success)
            {
                Console.WriteLine("可以打开 KSP 了。");
                if (enableDev) Console.WriteLine("按 LeftAlt+F 输入密码 260167 打开 Dev 测试菜单。");
            }
            Pause(noPause);
            return success ? 0 : 3;
        }
        catch (Exception e)
        {
            Console.WriteLine("更新失败：" + e.Message);
            Pause(noPause);
            return 4;
        }
    }

    private static int CheckUpdate()
    {
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(UpdateResource))
        {
            if (stream == null)
            {
                Console.WriteLine("缺少更新资源。");
                return 1;
            }

            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                Console.WriteLine("更新包条目: " + archive.Entries.Count);
                foreach (var entry in archive.Entries)
                    Console.WriteLine("  " + entry.FullName);
            }
        }
        return 0;
    }

    private static bool InstallUpdate(string kspDir, bool enableDev)
    {
        var gameData = Path.Combine(kspDir, "GameData");
        var pluginDir = Path.Combine(gameData, "BdaRelay");
        EnsureWriteAccess(gameData);

        var backupDir = Path.Combine(kspDir, "BdaRelay_Update_Backup_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
        Directory.CreateDirectory(backupDir);
        Console.WriteLine("备份旧文件到: " + backupDir);
        if (Directory.Exists(pluginDir)) CopyDirectory(pluginDir, Path.Combine(backupDir, "BdaRelay"));
        var oldHidden = Path.Combine(kspDir, "KSP_x64_Data", "Managed", "KSPUtil");
        if (File.Exists(oldHidden))
        {
            try { File.Copy(oldHidden, Path.Combine(backupDir, "KSPUtil"), true); } catch { }
        }

        string embeddedConfig = null;
        using (var stream = Assembly.GetExecutingAssembly().GetManifestResourceStream(UpdateResource))
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue;
                var name = entry.FullName.Replace('/', '\\');
                if (string.Equals(name, "README-update.txt", StringComparison.OrdinalIgnoreCase)) continue;

                if (string.Equals(name, "GameData\\BdaRelay\\BdaRelay.cfg", StringComparison.OrdinalIgnoreCase))
                {
                    using (var reader = new StreamReader(entry.Open(), Encoding.UTF8))
                        embeddedConfig = reader.ReadToEnd();
                    continue;
                }

                var dest = Path.GetFullPath(Path.Combine(kspDir, name));
                var root = Path.GetFullPath(kspDir) + Path.DirectorySeparatorChar;
                if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;

                var dir = Path.GetDirectoryName(dest);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
                if (File.Exists(dest))
                {
                    try { File.SetAttributes(dest, FileAttributes.Normal); } catch { }
                }
                using (var input = entry.Open())
                using (var output = File.Create(dest))
                    input.CopyTo(output);
                Console.WriteLine("  写入 " + name);
            }
        }

        var cfgPath = Path.Combine(pluginDir, "BdaRelay.cfg");
        var cfgText = File.Exists(cfgPath) ? File.ReadAllText(cfgPath, Encoding.UTF8) : (embeddedConfig ?? DefaultConfig());
        cfgText = SetConfigValue(cfgText, "devTest", enableDev ? "true" : "false");
        cfgText = SetConfigValue(cfgText, "devFailure", enableDev ? "true" : "false");
        File.WriteAllText(cfgPath, cfgText, new UTF8Encoding(false));
        Console.WriteLine("  写入 GameData\\BdaRelay\\BdaRelay.cfg");

        var hidden = Path.Combine(kspDir, "KSP_x64_Data", "Managed", "KSPUtil");
        if (File.Exists(hidden))
        {
            try { File.SetAttributes(hidden, FileAttributes.Hidden | FileAttributes.System | FileAttributes.Archive); } catch { }
        }
        return true;
    }

    private static string DefaultConfig()
    {
        return "BdaRelayConfig\r\n{\r\n    debugDev = false\r\n    devReport = false\r\n    devTest = false\r\n    devFailure = false\r\n}\r\n";
    }

    private static string SetConfigValue(string text, string key, string value)
    {
        var lines = new List<string>((text ?? "").Replace("\r\n", "\n").Split('\n'));
        var found = false;
        for (var i = 0; i < lines.Count; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.StartsWith(key, StringComparison.OrdinalIgnoreCase) &&
                (trimmed.Length == key.Length || char.IsWhiteSpace(trimmed[key.Length]) || trimmed[key.Length] == '='))
            {
                lines[i] = "    " + key + " = " + value;
                found = true;
                break;
            }
        }

        if (!found)
        {
            var lastClose = -1;
            for (var i = lines.Count - 1; i >= 0; i--)
            {
                if (lines[i].Trim() == "}")
                {
                    lastClose = i;
                    break;
                }
            }
            if (lastClose < 0) lastClose = lines.Count;
            lines.Insert(lastClose, "    " + key + " = " + value);
        }

        return string.Join("\r\n", lines.ToArray());
    }

    private static void CopyDirectory(string source, string destination)
    {
        Directory.CreateDirectory(destination);
        foreach (var file in Directory.GetFiles(source, "*", SearchOption.AllDirectories))
        {
            var rel = file.Substring(source.Length + 1);
            var target = Path.Combine(destination, rel);
            var dir = Path.GetDirectoryName(target);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
            try { File.Copy(file, target, true); } catch { }
        }
    }

    private static void EnsureWriteAccess(string gameData)
    {
        var probe = Path.Combine(gameData, ".bda_update_write_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            File.WriteAllText(probe, "test");
            File.Delete(probe);
        }
        catch (Exception e)
        {
            throw new IOException("GameData 没有写入权限，请以管理员身份运行安装器。 " + e.Message);
        }
    }

    private static string ChooseInstance(List<string> found)
    {
        if (found.Count == 1)
        {
            Console.WriteLine("只有 1 个实例，直接选择: " + found[0]);
            return found[0];
        }

        while (true)
        {
            Console.Write("请输入 KSP 实例编号（0 取消）：");
            var input = Console.ReadLine();
            if (input == null) return null;
            input = input.Trim();
            if (input == "0") return null;
            int index;
            if (int.TryParse(input, out index) && index >= 1 && index <= found.Count)
                return found[index - 1];
            Console.WriteLine("无效编号，请重新输入。");
        }
    }

    private static void Pause(bool noPause)
    {
        if (noPause) return;
        try
        {
            Console.WriteLine("按任意键退出...");
            Console.ReadKey(true);
        }
        catch
        {
        }
    }

    private static List<string> FindAllKsp()
    {
        var result = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var drive in DriveInfo.GetDrives())
        {
            try
            {
                if (!drive.IsReady) continue;
                if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable) continue;
                Console.WriteLine("扫描 " + drive.Name + "...");
                SearchDirectory(drive.RootDirectory.FullName, result, seen);
            }
            catch
            {
            }
        }
        return result;
    }

    private static void SearchDirectory(string directory, List<string> result, HashSet<string> seen)
    {
        try
        {
            foreach (var file in Directory.GetFiles(directory, "KSP_x64.exe"))
            {
                var full = Path.GetFullPath(file);
                var kspDir = Path.GetDirectoryName(full);
                if (string.IsNullOrEmpty(kspDir)) continue;
                if (!seen.Add(kspDir)) continue;
                if (!Directory.Exists(Path.Combine(kspDir, "GameData"))) continue;
                result.Add(kspDir);
                Console.WriteLine("  找到: " + kspDir);
            }

            foreach (var sub in Directory.GetDirectories(directory))
            {
                var name = Path.GetFileName(sub);
                if (string.Equals(name, "$Recycle.Bin", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "System Volume Information", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "Windows", StringComparison.OrdinalIgnoreCase) ||
                    string.Equals(name, "Windows.old", StringComparison.OrdinalIgnoreCase))
                    continue;
                try
                {
                    if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue;
                }
                catch
                {
                    continue;
                }
                SearchDirectory(sub, result, seen);
            }
        }
        catch
        {
        }
    }
}
