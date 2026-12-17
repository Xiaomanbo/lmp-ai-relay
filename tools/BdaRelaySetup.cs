using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Text;

internal static class BdaRelaySetup
{
    private const string OverlayResource = "BdaRelayOverlay.zip";
    private const int TrailerSize = 16;
    private const string PayloadMarker = "BDARLY01";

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
        var yes = false;
        var checkOnly = false;
        string forcedTarget = null;
        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--no-pause", StringComparison.OrdinalIgnoreCase))
                noPause = true;
            else if (string.Equals(args[i], "--yes", StringComparison.OrdinalIgnoreCase))
                yes = true;
            else if (string.Equals(args[i], "--check", StringComparison.OrdinalIgnoreCase))
                checkOnly = true;
            else if (args[i].StartsWith("--target=", StringComparison.OrdinalIgnoreCase))
                forcedTarget = args[i].Substring("--target=".Length).Trim('"');
        }

        try
        {
            Console.WriteLine("LMP 客户端模组包自解压安装器");
            Console.WriteLine("完整模组包 + BdaRelay 0.6.5（离线，不联网）");

            if (checkOnly)
                return CheckPayload();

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

            var selected = string.IsNullOrWhiteSpace(forcedTarget) ? ChooseInstance(found) : found[0];
            if (string.IsNullOrWhiteSpace(selected))
            {
                Console.WriteLine("已取消安装。");
                Pause(noPause);
                return 0;
            }

            Console.WriteLine();
            Console.WriteLine("目标实例: " + selected);
            Console.WriteLine("将把完整客户端模组包解压到: " + Path.Combine(selected, "GameData"));
            Console.WriteLine("同名模组目录会被整体替换；未包含在包内的模组会移动到 GameData_Installer_Removed_* 备份目录。");
            if (!yes)
            {
                Console.Write("输入 YES 继续，其他任意输入取消：");
                var confirm = Console.ReadLine();
                if (!string.Equals((confirm ?? "").Trim(), "YES", StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("已取消安装。");
                    Pause(noPause);
                    return 0;
                }
            }

            var success = InstallFullPack(selected);
            Console.WriteLine(success ? "安装完成。" : "安装失败。");
            Console.WriteLine("注意：GameData 根目录的旧压缩包不会自动删除。");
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

    private static int CheckPayload()
    {
        using (var stream = OpenPayload())
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
        {
            var dirs = GetTopLevelDirs(archive);
            Console.WriteLine("完整包条目: " + archive.Entries.Count);
            Console.WriteLine("完整包顶级目录: " + dirs.Count);

            var overlay = Assembly.GetExecutingAssembly().GetManifestResourceStream(OverlayResource);
            if (overlay == null)
            {
                Console.WriteLine("缺少 BdaRelay 叠加包资源。");
                return 1;
            }
            using (overlay)
            using (var overlayArchive = new ZipArchive(overlay, ZipArchiveMode.Read))
                Console.WriteLine("BdaRelay 叠加文件: " + overlayArchive.Entries.Count);
        }
        return 0;
    }

    private static Stream OpenPayload()
    {
        var self = Assembly.GetExecutingAssembly().Location;
        var file = new FileStream(self, FileMode.Open, FileAccess.Read, FileShare.Read);
        if (file.Length < TrailerSize || file.Length < 1024)
        {
            file.Dispose();
            throw new InvalidDataException("安装器文件不完整。");
        }

        file.Seek(-TrailerSize, SeekOrigin.End);
        using (var reader = new BinaryReader(file, Encoding.UTF8, true))
        {
            var length = reader.ReadInt64();
            var marker = Encoding.ASCII.GetString(reader.ReadBytes(8));
            if (!string.Equals(marker, PayloadMarker, StringComparison.Ordinal))
            {
                file.Dispose();
                throw new InvalidDataException("没有找到内嵌模组包。");
            }

            var offset = file.Length - TrailerSize - length;
            if (offset < 0 || length <= 0)
            {
                file.Dispose();
                throw new InvalidDataException("内嵌模组包长度无效。");
            }

            return new SubStream(file, offset, length);
        }
    }

    private static bool InstallFullPack(string kspDir)
    {
        try
        {
            var gameData = Path.Combine(kspDir, "GameData");
            Directory.CreateDirectory(gameData);
            EnsureWriteAccess(gameData);

            using (var stream = OpenPayload())
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                var packageDirs = GetTopLevelDirs(archive);
                Console.WriteLine("包内模组目录: " + packageDirs.Count + "，开始替换目标目录...");

                foreach (var dir in packageDirs)
                {
                    var target = Path.Combine(gameData, dir);
                    if (Directory.Exists(target))
                    {
                        Console.WriteLine("  替换 " + dir);
                        Directory.Delete(target, true);
                    }
                }

                var count = ExtractArchive(archive, gameData, null);
                Console.WriteLine("  已解压完整包 " + count + " 个文件。");
            }

            using (var overlay = Assembly.GetExecutingAssembly().GetManifestResourceStream(OverlayResource))
            {
                if (overlay == null) throw new InvalidDataException("缺少 BdaRelay 叠加包。");
                using (var overlayArchive = new ZipArchive(overlay, ZipArchiveMode.Read))
                {
                    var overlayCount = ExtractArchive(overlayArchive, kspDir, null);
                    Console.WriteLine("  已叠加 BdaRelay 0.6.5：" + overlayCount + " 个文件。");
                }
            }

            MoveExtraMods(kspDir, gameData);
            RemoveObsoleteFiles(gameData);
            ClearModuleManagerCaches(gameData);
            Console.WriteLine("  已清除 ModuleManager 缓存，首次启动会重新生成（可能几分钟，请不要强退）。");
            Console.WriteLine("  安装路径: " + Path.Combine(gameData, "BdaRelay"));
            return true;
        }
        catch (Exception e)
        {
            Console.WriteLine("  安装失败：" + e.Message);
            return false;
        }
    }

    private static HashSet<string> GetTopLevelDirs(ZipArchive archive)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            var slash = name.IndexOf('/');
            if (slash <= 0) continue;
            var first = name.Substring(0, slash);
            if (!string.IsNullOrWhiteSpace(first)) result.Add(first);
        }
        return result;
    }

    private static int ExtractArchive(ZipArchive archive, string destRoot, string requiredRoot)
    {
        var root = Path.GetFullPath(destRoot) + Path.DirectorySeparatorChar;
        var count = 0;

        foreach (var entry in archive.Entries)
        {
            if (string.IsNullOrEmpty(entry.Name)) continue;

            var relative = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
            if (!string.IsNullOrEmpty(requiredRoot))
            {
                var prefix = requiredRoot.Replace('/', Path.DirectorySeparatorChar) + Path.DirectorySeparatorChar;
                if (!relative.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
                relative = relative.Substring(prefix.Length);
                if (string.IsNullOrEmpty(relative)) continue;
            }

            var appDataPrefix = "APPDATA" + Path.DirectorySeparatorChar;
            if (relative.StartsWith(appDataPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var appDataRoot = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)) + Path.DirectorySeparatorChar;
                var appDataDest = Path.GetFullPath(Path.Combine(appDataRoot, relative.Substring(appDataPrefix.Length)));
                if (!appDataDest.StartsWith(appDataRoot, StringComparison.OrdinalIgnoreCase)) continue;
                WriteEntry(entry, appDataDest);
                count++;
                continue;
            }

            var dest = Path.GetFullPath(Path.Combine(destRoot, relative));
            if (!dest.StartsWith(root, StringComparison.OrdinalIgnoreCase)) continue;

            var dir = Path.GetDirectoryName(dest);
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            using (var input = entry.Open())
            using (var output = File.Create(dest))
                input.CopyTo(output);

            count++;
        }

        return count;
    }

    private static void WriteEntry(ZipArchiveEntry entry, string dest)
    {
        var dir = Path.GetDirectoryName(dest);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using (var input = entry.Open())
        using (var output = File.Create(dest))
            input.CopyTo(output);
    }

    private static void MoveExtraMods(string kspDir, string gameData)
    {
        HashSet<string> packageDirs = null;
        using (var stream = OpenPayload())
        using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            packageDirs = GetTopLevelDirs(archive);
        packageDirs.Add("BdaRelay");
        packageDirs.Add("Squad");
        packageDirs.Add("SquadExpansion");
        packageDirs.Add("Custom");

        string backupRoot = null;
        foreach (var dir in Directory.GetDirectories(gameData))
        {
            var name = Path.GetFileName(dir);
            if (packageDirs.Contains(name)) continue;

            if (backupRoot == null)
            {
                backupRoot = Path.Combine(kspDir, "GameData_Installer_Removed_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                Directory.CreateDirectory(backupRoot);
            }

            try
            {
                var dest = Path.Combine(backupRoot, name);
                Directory.Move(dir, dest);
                Console.WriteLine("  未包含的模组已移动到备份: " + name);
            }
            catch (Exception e)
            {
                Console.WriteLine("  无法移动额外模组 " + name + "：" + e.Message);
            }
        }
    }

    private static void EnsureWriteAccess(string gameData)
    {
        var probe = Path.Combine(gameData, ".bda_write_test_" + Guid.NewGuid().ToString("N"));
        try
        {
            File.WriteAllText(probe, "test");
            File.Delete(probe);
        }
        catch (Exception e)
        {
            throw new IOException("GameData 没有写入权限，请右键以管理员身份运行安装器。(" + e.Message + ")");
        }
    }

    private static void RemoveObsoleteFiles(string gameData)
    {
        try
        {
            var old = Path.Combine(gameData, "BDArmory", "Plugins", "BahaTurret.dll");
            if (File.Exists(old))
            {
                File.Delete(old);
                Console.WriteLine("  已移除遗留的 BDArmory/Plugins/BahaTurret.dll（旧版 KSPUtil 依赖）。");
            }
        }
        catch (Exception e)
        {
            Console.WriteLine("  移除 BahaTurret.dll 失败：" + e.Message);
        }
    }

    private static void ClearModuleManagerCaches(string gameData)
    {
        var names = new[]
        {
            "ModuleManager.ConfigCache",
            "ModuleManager.ConfigSHA",
            "ModuleManager.Physics",
            "ModuleManager.TechTree"
        };

        foreach (var name in names)
        {
            try
            {
                var path = Path.Combine(gameData, name);
                if (File.Exists(path)) File.Delete(path);
            }
            catch
            {
            }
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
        catch
        {
        }
    }

    private sealed class SubStream : Stream
    {
        private readonly Stream _base;
        private readonly long _start;
        private readonly long _length;
        private long _position;

        public SubStream(Stream baseStream, long start, long length)
        {
            _base = baseStream;
            _start = start;
            _length = length;
        }

        public override bool CanRead { get { return true; } }
        public override bool CanSeek { get { return true; } }
        public override bool CanWrite { get { return false; } }
        public override long Length { get { return _length; } }

        public override long Position
        {
            get { return _position; }
            set { Seek(value, SeekOrigin.Begin); }
        }

        public override int Read(byte[] buffer, int offset, int count)
        {
            if (_position >= _length) return 0;
            var remaining = _length - _position;
            if (count > remaining) count = (int)remaining;
            _base.Position = _start + _position;
            var read = _base.Read(buffer, offset, count);
            _position += read;
            return read;
        }

        public override long Seek(long offset, SeekOrigin origin)
        {
            long target;
            if (origin == SeekOrigin.Begin) target = offset;
            else if (origin == SeekOrigin.Current) target = _position + offset;
            else target = _length + offset;

            if (target < 0) target = 0;
            if (target > _length) target = _length;
            _position = target;
            return _position;
        }

        public override void Flush()
        {
        }

        public override void SetLength(long value)
        {
            throw new NotSupportedException();
        }

        public override void Write(byte[] buffer, int offset, int count)
        {
            throw new NotSupportedException();
        }

        protected override void Dispose(bool disposing)
        {
            if (disposing) _base.Dispose();
            base.Dispose(disposing);
        }
    }
}
