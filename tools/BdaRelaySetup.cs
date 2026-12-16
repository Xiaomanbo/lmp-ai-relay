using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

internal static class BdaRelaySetup
{
    private const string PayloadResource = "BdaRelayPayload.zip";

    private static int Main(string[] args)
    {
        try
        {
            Console.OutputEncoding = Encoding.UTF8;
        }
        catch
        {
        }

        var noPause = false;
        string forcedTarget = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--no-pause", StringComparison.OrdinalIgnoreCase))
                noPause = true;
            else if (args[i].StartsWith("--target=", StringComparison.OrdinalIgnoreCase))
                forcedTarget = args[i].Substring("--target=".Length).Trim('"');
        }

        try
        {
            Console.WriteLine("BdaRelay 自解压安装器");
            Console.WriteLine("正在检查 KSP 是否运行...");

            if (Process.GetProcessesByName("KSP_x64").Length > 0)
            {
                Console.WriteLine("检测到 KSP_x64.exe 正在运行，请先关闭游戏再安装。");
                Pause(noPause);
                return 2;
            }

            Console.WriteLine("正在搜索所有本地磁盘的 KSP_x64.exe...");
            List<string> found;
            if (!string.IsNullOrWhiteSpace(forcedTarget))
            {
                found = new List<string> { Path.GetFullPath(forcedTarget) };
                Console.WriteLine("测试目标: " + found[0]);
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
                Console.WriteLine("找到 " + found.Count + " 个带 GameData 的 KSP 实例：");
                for (var i = 0; i < found.Count; i++) Console.WriteLine("  [" + (i + 1) + "] " + found[i]);
            }

            string selected;
            if (!string.IsNullOrWhiteSpace(forcedTarget))
            {
                selected = found[0];
            }
            else
            {
                selected = ChooseInstance(found);
            }

            if (string.IsNullOrWhiteSpace(selected))
            {
                Console.WriteLine("已取消安装。");
                Pause(noPause);
                return 0;
            }

            var success = InstallTo(selected);
            Console.WriteLine(success ? "安装完成。" : "安装失败。");
            Pause(noPause);
            return success ? 0 : 3;
        }
        catch (Exception e)
        {
            Console.WriteLine("安装失败：" + e.Message);
            Pause(noPause);
            return 4;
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
        var drives = DriveInfo.GetDrives();

        for (var i = 0; i < drives.Length; i++)
        {
            var drive = drives[i];
            try
            {
                if (!drive.IsReady) continue;
                if (drive.DriveType != DriveType.Fixed && drive.DriveType != DriveType.Removable) continue;

                Console.WriteLine("扫描 " + drive.Name + "...");
                SearchDirectory(drive.RootDirectory.FullName, result, seen);
            }
            catch (Exception)
            {
                // 单个磁盘不可访问时继续
            }
        }

        return result;
    }

    private static void SearchDirectory(string directory, List<string> result, HashSet<string> seen)
    {
        try
        {
            var files = Directory.GetFiles(directory, "KSP_x64.exe");
            for (var i = 0; i < files.Length; i++)
            {
                var full = Path.GetFullPath(files[i]);
                var kspDir = Path.GetDirectoryName(full);
                if (string.IsNullOrEmpty(kspDir)) continue;
                if (!seen.Add(kspDir)) continue;
                if (!Directory.Exists(Path.Combine(kspDir, "GameData")))
                {
                    Console.WriteLine("  跳过（没有 GameData）: " + kspDir);
                    continue;
                }
                result.Add(kspDir);
                Console.WriteLine("  找到: " + kspDir);
            }

            var dirs = Directory.GetDirectories(directory);
            for (var i = 0; i < dirs.Length; i++)
            {
                var sub = dirs[i];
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
        catch (Exception)
        {
            // 权限不足/目录被占用时跳过
        }
    }

    private static string ChooseInstance(List<string> found)
    {
        if (found.Count == 1)
        {
            Console.WriteLine("只有 1 个实例，直接安装到: " + found[0]);
            return found[0];
        }

        while (true)
        {
            Console.Write("请输入要安装的实例编号（0 取消）：");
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

    private static bool InstallTo(string kspDir)
    {
        try
        {
            Console.WriteLine("安装到 " + kspDir + " ...");
            var gameData = Path.Combine(kspDir, "GameData");
            Directory.CreateDirectory(gameData);

            using (var resource = Assembly.GetExecutingAssembly().GetManifestResourceStream(PayloadResource))
            {
                if (resource == null)
                {
                    Console.WriteLine("  错误：安装器内嵌的压缩包丢失。");
                    return false;
                }

                using (var archive = new ZipArchive(resource, ZipArchiveMode.Read))
                {
                    var root = Path.GetFullPath(kspDir) + Path.DirectorySeparatorChar;
                    var count = 0;

                    foreach (var entry in archive.Entries)
                    {
                        if (string.IsNullOrEmpty(entry.Name)) continue;

                        var relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                        var dest = Path.GetFullPath(Path.Combine(kspDir, relative));
                        if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase))
                            continue;

                        var dir = Path.GetDirectoryName(dest);
                        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                        if (File.Exists(dest) &&
                            dest.EndsWith("BdaRelay.dll", StringComparison.OrdinalIgnoreCase))
                        {
                            try
                            {
                                File.Copy(dest, dest + ".bak", true);
                            }
                            catch
                            {
                            }
                        }

                        using (var input = entry.Open())
                        using (var output = File.Create(dest))
                        {
                            input.CopyTo(output);
                        }

                        count++;
                    }

                    Console.WriteLine("  解压 " + count + " 个文件 -> " + Path.Combine(kspDir, "GameData", "BdaRelay"));
                }
            }

            return true;
        }
        catch (Exception e)
        {
            Console.WriteLine("  安装失败：" + e.Message);
            return false;
        }
    }
}
