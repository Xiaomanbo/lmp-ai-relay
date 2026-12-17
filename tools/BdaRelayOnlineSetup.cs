using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Linq;
using System.Net;
using System.Reflection;
using System.Security.Cryptography;
using System.Text;
using System.Threading;
using System.Web.Script.Serialization;

internal static class BdaRelayOnlineSetup
{
    private const string DefaultUrl = "http://xiaomanbolmp.seven-cloud.cn/file/LMP-pack-v17-trimmed.zip";
    private const string DefaultManifestUrl = "http://xiaomanbolmp.seven-cloud.cn/file/LMP-pack-manifest.json";
    private const string OverlayResource = "BdaRelayOverlay.zip";

    private static int Main(string[] args)
    {
        try { Console.OutputEncoding = Encoding.UTF8; } catch { }

        var noPause = false;
        var yes = false;
        var checkOnly = false;
        var waitExit = false;
        var restart = false;
        var url = DefaultUrl;
        var manifestUrl = DefaultManifestUrl;
        string forcedTarget = null;
        string tempDir = null;

        for (var i = 0; i < args.Length; i++)
        {
            if (string.Equals(args[i], "--no-pause", StringComparison.OrdinalIgnoreCase)) noPause = true;
            else if (string.Equals(args[i], "--yes", StringComparison.OrdinalIgnoreCase)) yes = true;
            else if (string.Equals(args[i], "--check", StringComparison.OrdinalIgnoreCase)) checkOnly = true;
            else if (string.Equals(args[i], "--wait-exit", StringComparison.OrdinalIgnoreCase)) waitExit = true;
            else if (string.Equals(args[i], "--restart", StringComparison.OrdinalIgnoreCase)) restart = true;
            else if (args[i].StartsWith("--url=", StringComparison.OrdinalIgnoreCase))
                url = args[i].Substring("--url=".Length).Trim('"');
            else if (args[i].StartsWith("--manifest=", StringComparison.OrdinalIgnoreCase))
                manifestUrl = args[i].Substring("--manifest=".Length).Trim('"');
            else if (args[i].StartsWith("--target=", StringComparison.OrdinalIgnoreCase))
                forcedTarget = args[i].Substring("--target=".Length).Trim('"');
            else if (args[i].StartsWith("--temp=", StringComparison.OrdinalIgnoreCase))
                tempDir = args[i].Substring("--temp=".Length).Trim('"');
        }

        try
        {
            try
            {
                ServicePointManager.SecurityProtocol = SecurityProtocolType.Tls12;
                ServicePointManager.ServerCertificateValidationCallback = delegate { return true; };
            }
            catch { }

            Console.WriteLine("LMP 客户端模组包在线安装器");
            Console.WriteLine("完整包地址: " + url);
            Console.WriteLine("文件清单地址: " + manifestUrl);

            if (checkOnly)
                return CheckManifest(manifestUrl, url);

            Console.WriteLine("正在检查 KSP 是否运行...");
            var kspRunning = Process.GetProcessesByName("KSP_x64").Length > 0;
            if (kspRunning && !waitExit)
            {
                Console.WriteLine("检测到 KSP_x64.exe 正在运行，请先关闭游戏再安装。");
                return 2;
            }
            if (kspRunning && waitExit)
            {
                Console.WriteLine("等待 KSP 退出...");
                var deadline = DateTime.UtcNow.AddSeconds(120);
                while (Process.GetProcessesByName("KSP_x64").Length > 0 && DateTime.UtcNow < deadline)
                    Thread.Sleep(500);
                if (Process.GetProcessesByName("KSP_x64").Length > 0)
                {
                    Console.WriteLine("等待 KSP 退出超时。");
                    Pause(noPause);
                    return 2;
                }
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
            Console.WriteLine("将把完整客户端模组包安装到: " + Path.Combine(selected, "GameData"));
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

            Console.WriteLine("获取文件清单...");
            var manifest = TryLoadManifest(manifestUrl);
            if (manifest != null && manifest.files != null && manifest.files.Count > 0)
            {
                Console.WriteLine("清单文件: " + manifest.files.Count + "，比对本地 GameData...");
                long missingBytes;
                var missing = FindMissing(selected, manifest, out missingBytes);
                Console.WriteLine("本地缺失/变化: " + missing.Count + " 个文件，" +
                                  FormatBytes(missingBytes));

                if (missing.Count <= manifest.files.Count * 3 / 5)
                {
                    var ok = InstallIncremental(selected, manifest, missing);
                    return Finish(selected, ok, restart, noPause);
                }

                Console.WriteLine("缺少文件超过一半，改用完整包下载。");
            }
            else
            {
                Console.WriteLine("无法获取文件清单，回退到完整包下载。");
            }

            var tempDirectory = string.IsNullOrWhiteSpace(tempDir) ? Path.GetTempPath() : Path.GetFullPath(tempDir);
            var tempZip = Path.Combine(tempDirectory, "LMP-Modpack-v17-" + Guid.NewGuid().ToString("N") + ".zip");
            try
            {
                Console.WriteLine("开始下载完整包（约 2.87 GB）...");
                Download(url, tempZip);
                Console.WriteLine("下载完成，开始解压...");
                var ok = InstallFullPack(selected, tempZip);
                return Finish(selected, ok, restart, noPause);
            }
            finally
            {
                try { if (File.Exists(tempZip)) File.Delete(tempZip); } catch { }
            }
        }
        catch (Exception e)
        {
            Console.WriteLine("安装失败：" + e.Message);
            Pause(noPause);
            return 4;
        }
    }

    private static int CheckUrl(string url)
    {
        try
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "HEAD";
            req.Timeout = 30000;
            using (var resp = (HttpWebResponse)req.GetResponse())
            {
                Console.WriteLine("HTTP " + (int)resp.StatusCode + "，Content-Length=" + resp.ContentLength);
            }
            return 0;
        }
        catch (Exception e)
        {
            Console.WriteLine("URL 不可用：" + e.Message);
            return 1;
        }
    }

    private static void Download(string url, string dest)
    {
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = "GET";
        req.UserAgent = "LMP-Modpack-Setup";
        req.Timeout = 30000;
        req.ReadWriteTimeout = 600000;
        req.AllowAutoRedirect = true;

        using (var resp = (HttpWebResponse)req.GetResponse())
        using (var input = resp.GetResponseStream())
        using (var output = File.Create(dest))
        {
            if (input == null) throw new IOException("服务器没有返回数据。");

            var total = resp.ContentLength;
            long done = 0;
            var buffer = new byte[1024 * 1024];
            var lastDraw = DateTime.MinValue;

            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                output.Write(buffer, 0, read);
                done += read;

                var now = DateTime.UtcNow;
                if ((now - lastDraw).TotalMilliseconds >= 250)
                {
                    DrawProgress("下载", done, total);
                    lastDraw = now;
                }
            }

            if (total > 0 && done != total)
                throw new IOException("下载不完整：" + done + "/" + total);
            DrawProgress("下载", done, total > 0 ? total : done);
            Console.WriteLine();
        }
    }

    private static bool InstallFullPack(string kspDir, string zipPath)
    {
        try
        {
            var gameData = Path.Combine(kspDir, "GameData");
            Directory.CreateDirectory(gameData);
            EnsureWriteAccess(gameData);

            using (var stream = File.OpenRead(zipPath))
            using (var archive = new ZipArchive(stream, ZipArchiveMode.Read))
            {
                var packageDirs = GetTopLevelDirs(archive);
                Console.WriteLine("包内模组目录: " + packageDirs.Count + "，开始替换目标目录...");

                foreach (var dir in packageDirs)
                {
                    var target = Path.Combine(gameData, dir);
                    if (string.Equals(dir, "BdaRelay", StringComparison.OrdinalIgnoreCase))
                        continue;
                    if (Directory.Exists(target))
                    {
                        Console.WriteLine("  替换 " + dir);
                        Directory.Delete(target, true);
                    }
                }

                var total = 0;
                foreach (var e in archive.Entries) if (!string.IsNullOrEmpty(e.Name)) total++;
                var count = ExtractArchive(archive, gameData, null, total);
                Console.WriteLine("  已解压完整包 " + count + " 个文件。");
            }

            using (var overlay = Assembly.GetExecutingAssembly().GetManifestResourceStream(OverlayResource))
            {
                if (overlay == null) throw new InvalidDataException("缺少 BdaRelay 叠加包。");
                using (var overlayArchive = new ZipArchive(overlay, ZipArchiveMode.Read))
                {
                    var overlayCount = ExtractArchive(overlayArchive, kspDir, null, 0);
                    Console.WriteLine("  已叠加 BdaRelay 0.6.2：" + overlayCount + " 个文件。");
                }
            }

            EnsureUpdaterCopied(kspDir, gameData);

            MoveExtraMods(kspDir, gameData, zipPath);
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
            throw new IOException("GameData 没有写入权限，请先以管理员身份运行。(" + e.Message + ")");
        }
    }

    private static HashSet<string> GetTopLevelDirs(ZipArchive archive)
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var entry in archive.Entries)
        {
            var name = entry.FullName.Replace('\\', '/');
            var slash = name.IndexOf('/');
            if (slash > 0) result.Add(name.Substring(0, slash));
        }
        return result;
    }

    private static int ExtractArchive(ZipArchive archive, string destRoot, string requiredRoot, int total)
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
            }

            var appDataPrefix = "APPDATA" + Path.DirectorySeparatorChar;
            if (relative.StartsWith(appDataPrefix, StringComparison.OrdinalIgnoreCase))
            {
                var appDataRoot = Path.GetFullPath(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData)) + Path.DirectorySeparatorChar;
                var appDataDest = Path.GetFullPath(Path.Combine(appDataRoot, relative.Substring(appDataPrefix.Length)));
                if (!appDataDest.StartsWith(appDataRoot, StringComparison.OrdinalIgnoreCase)) continue;
                WriteEntry(entry, appDataDest);
                count++;
                if (total > 0 && count % 10 == 0) DrawProgress("解压", count, total);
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
            if (total > 0 && count % 10 == 0)
                DrawProgress("解压", count, total);
        }

        if (total > 0)
        {
            DrawProgress("解压", total, total);
            Console.WriteLine();
        }
        return count;
    }

    private static void MoveExtraMods(string kspDir, string gameData, string zipPath)
    {
        HashSet<string> packageDirs;
        using (var stream = File.OpenRead(zipPath))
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
                Directory.Move(dir, Path.Combine(backupRoot, name));
                Console.WriteLine("  未包含的模组已移动到备份: " + name);
            }
            catch (Exception e)
            {
                Console.WriteLine("  无法移动额外模组 " + name + "：" + e.Message);
            }
        }
    }

    private static void EnsureUpdaterCopied(string kspDir, string gameData)
    {
        try
        {
            var self = Assembly.GetExecutingAssembly().Location;
            var dest = Path.Combine(gameData, "BdaRelay", "BdaRelayUpdater.exe");
            if (string.IsNullOrWhiteSpace(self) || !File.Exists(self)) return;
            if (string.Equals(Path.GetFullPath(self), Path.GetFullPath(dest), StringComparison.OrdinalIgnoreCase))
                return;

            Directory.CreateDirectory(Path.GetDirectoryName(dest));
            File.Copy(self, dest, true);
            Console.WriteLine("  已安装自动更新器: " + dest);
        }
        catch (Exception e)
        {
            Console.WriteLine("  安装自动更新器失败：" + e.Message);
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
                Console.WriteLine("  已移除遗留的 BDArmory/Plugins/BahaTurret.dll。");
            }
        }
        catch (Exception e)
        {
            Console.WriteLine("  移除 BahaTurret.dll 失败：" + e.Message);
        }
    }

    private static void ClearModuleManagerCaches(string gameData)
    {
        foreach (var name in new[] { "ModuleManager.ConfigCache", "ModuleManager.ConfigSHA", "ModuleManager.Physics", "ModuleManager.TechTree" })
        {
            try
            {
                var path = Path.Combine(gameData, name);
                if (File.Exists(path)) File.Delete(path);
            }
            catch { }
        }
    }

    private static PackManifest TryLoadManifest(string url)
    {
        try
        {
            var req = (HttpWebRequest)WebRequest.Create(url);
            req.Method = "GET";
            req.Timeout = 30000;
            req.UserAgent = "LMP-Modpack-Setup";
            using (var resp = (HttpWebResponse)req.GetResponse())
            using (var reader = new StreamReader(resp.GetResponseStream(), Encoding.UTF8))
            {
                var json = reader.ReadToEnd();
                var serializer = new JavaScriptSerializer();
                serializer.MaxJsonLength = int.MaxValue;
                return serializer.Deserialize<PackManifest>(json);
            }
        }
        catch (Exception e)
        {
            Console.WriteLine("读取文件清单失败: " + e.Message);
            return null;
        }
    }

    private static int CheckManifest(string manifestUrl, string fullUrl)
    {
        var manifest = TryLoadManifest(manifestUrl);
        if (manifest == null || manifest.files == null)
            return 1;
        Console.WriteLine("清单文件数: " + manifest.files.Count);
        Console.WriteLine("文件基地址: " + manifest.baseUrl);
        return CheckUrl(fullUrl);
    }

    private static void WriteEntry(ZipArchiveEntry entry, string dest)
    {
        var dir = Path.GetDirectoryName(dest);
        if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);
        using (var input = entry.Open())
        using (var output = File.Create(dest))
            input.CopyTo(output);
    }

    private static string ResolveLocalPath(string kspDir, string relative)
    {
        if (relative.StartsWith("APPDATA/", StringComparison.OrdinalIgnoreCase))
        {
            var appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            return Path.Combine(appData, relative.Substring("APPDATA/".Length).Replace('/', Path.DirectorySeparatorChar));
        }
        var rel = relative.Replace('/', Path.DirectorySeparatorChar);
        if (relative.StartsWith("KSP_x64_Data/", StringComparison.OrdinalIgnoreCase) ||
            relative.StartsWith("KSP_Data/", StringComparison.OrdinalIgnoreCase))
            return Path.Combine(kspDir, rel);
        return Path.Combine(kspDir, "GameData", rel);
    }

    private static List<PackFile> FindMissing(string kspDir, PackManifest manifest, out long missingBytes)
    {
        missingBytes = 0;
        var result = new List<PackFile>();
        var gameData = Path.Combine(kspDir, "GameData");

        foreach (var file in manifest.files)
        {
            if (file == null || string.IsNullOrWhiteSpace(file.path)) continue;
            var local = ResolveLocalPath(kspDir, file.path);
            var ok = false;
            try
            {
                var info = new FileInfo(local);
                if (info.Exists && info.Length == file.size)
                    ok = string.Equals(HashFile(local), file.sha256, StringComparison.OrdinalIgnoreCase);
            }
            catch
            {
            }

            if (!ok)
            {
                result.Add(file);
                missingBytes += Math.Max(0, file.size);
            }
        }

        return result;
    }

    private static bool InstallIncremental(string kspDir, PackManifest manifest, List<PackFile> missing)
    {
        try
        {
            var gameData = Path.Combine(kspDir, "GameData");
            Directory.CreateDirectory(gameData);
            EnsureWriteAccess(gameData);

            CleanupIncremental(kspDir, gameData, manifest);

            var total = missing.Sum(f => Math.Max(0, f.size));
            long done = 0;
            var downloaded = 0;
            var self = Path.GetFullPath(Assembly.GetExecutingAssembly().Location);

            foreach (var file in missing)
            {
                var local = ResolveLocalPath(kspDir, file.path);
                if (string.Equals(Path.GetFullPath(local), self, StringComparison.OrdinalIgnoreCase))
                {
                    Console.WriteLine("  跳过正在运行的更新器自身: " + file.path);
                    continue;
                }

                var dir = Path.GetDirectoryName(local);
                if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

                var temp = local + ".bda_tmp_" + Guid.NewGuid().ToString("N");
                try
                {
                    DownloadTo(manifest.baseUrl.TrimEnd('/') + "/" + EncodePath(file.path), temp,
                        delegate(long readBytes)
                        {
                            done += readBytes;
                            DrawProgress("下载", done, total);
                        });

                    var actual = HashFile(temp);
                    if (!string.Equals(actual, file.sha256, StringComparison.OrdinalIgnoreCase))
                        throw new IOException("文件校验失败: " + file.path);

                    if (File.Exists(local)) File.Delete(local);
                    File.Move(temp, local);
                    downloaded++;
                }
                finally
                {
                    try { if (File.Exists(temp)) File.Delete(temp); } catch { }
                }
            }

            if (total > 0)
            {
                DrawProgress("下载", total, total);
                Console.WriteLine();
            }

            RemoveObsoleteFiles(gameData);
            ClearModuleManagerCaches(gameData);
            Console.WriteLine("  增量更新完成：下载 " + downloaded + " 个文件，共 " + FormatBytes(total) + "。");
            Console.WriteLine("  已清除 ModuleManager 缓存，首次启动会重新生成（可能几分钟，请不要强退）。");
            return true;
        }
        catch (Exception e)
        {
            Console.WriteLine("  增量更新失败：" + e.Message);
            return false;
        }
    }

    private static void DownloadTo(string url, string dest, Action<long> onProgress)
    {
        var req = (HttpWebRequest)WebRequest.Create(url);
        req.Method = "GET";
        req.Timeout = 30000;
        req.ReadWriteTimeout = 600000;
        req.UserAgent = "LMP-Modpack-Setup";

        using (var resp = (HttpWebResponse)req.GetResponse())
        using (var input = resp.GetResponseStream())
        using (var output = File.Create(dest))
        {
            if (input == null) throw new IOException("服务器没有返回文件: " + url);
            var buffer = new byte[1024 * 1024];
            int read;
            while ((read = input.Read(buffer, 0, buffer.Length)) > 0)
            {
                output.Write(buffer, 0, read);
                if (onProgress != null) onProgress(read);
            }
        }
    }

    private static void CleanupIncremental(string kspDir, string gameData, PackManifest manifest)
    {
        var paths = new HashSet<string>(
            manifest.files.Where(f => f != null && !string.IsNullOrWhiteSpace(f.path))
                .Select(f => f.path.Replace('\\', '/')),
            StringComparer.OrdinalIgnoreCase);

        var topDirs = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        foreach (var p in paths)
        {
            var slash = p.IndexOf('/');
            if (slash > 0) topDirs.Add(p.Substring(0, slash));
        }
        topDirs.Add("BdaRelay");
        topDirs.Add("Squad");
        topDirs.Add("SquadExpansion");
        topDirs.Add("Custom");

        string backupRoot = null;
        foreach (var dir in Directory.GetDirectories(gameData))
        {
            var name = Path.GetFileName(dir);
            if (topDirs.Contains(name)) continue;

            if (backupRoot == null)
            {
                backupRoot = Path.Combine(kspDir, "GameData_Installer_Removed_" + DateTime.Now.ToString("yyyyMMdd_HHmmss"));
                Directory.CreateDirectory(backupRoot);
            }

            try
            {
                Directory.Move(dir, Path.Combine(backupRoot, name));
                Console.WriteLine("  未包含的模组已移动到备份: " + name);
            }
            catch (Exception e)
            {
                Console.WriteLine("  无法移动额外模组 " + name + "：" + e.Message);
            }
        }

        foreach (var top in topDirs)
        {
            var topDir = Path.Combine(gameData, top);
            if (!Directory.Exists(topDir)) continue;

            foreach (var file in Directory.GetFiles(topDir, "*", SearchOption.AllDirectories))
            {
                var rel = file.Substring(gameData.Length + 1).Replace('\\', '/');
                if (paths.Contains(rel)) continue;
                try
                {
                    File.Delete(file);
                    Console.WriteLine("  删除包外文件: " + rel);
                }
                catch (Exception e)
                {
                    Console.WriteLine("  无法删除包外文件 " + rel + "：" + e.Message);
                }
            }
        }
    }

    private static string EncodePath(string path)
    {
        var parts = path.Replace('\\', '/').Split('/');
        for (var i = 0; i < parts.Length; i++) parts[i] = Uri.EscapeDataString(parts[i]);
        return string.Join("/", parts);
    }

    private static string HashFile(string path)
    {
        using (var sha = SHA256.Create())
        using (var stream = File.OpenRead(path))
            return BitConverter.ToString(sha.ComputeHash(stream)).Replace("-", "").ToLowerInvariant();
    }

    private static int Finish(string selected, bool ok, bool restart, bool noPause)
    {
        Console.WriteLine(ok ? "安装完成。" : "安装失败。");
        Console.WriteLine("注意：GameData 根目录的旧压缩包不会自动删除。");
        if (ok && restart)
        {
            var kspExe = Path.Combine(selected, "KSP_x64.exe");
            if (File.Exists(kspExe))
            {
                Console.WriteLine("正在重启 KSP...");
                Process.Start(new ProcessStartInfo
                {
                    FileName = kspExe,
                    WorkingDirectory = selected,
                    UseShellExecute = true
                });
            }
        }
        Pause(noPause);
        return ok ? 0 : 3;
    }

    private static void DrawProgress(string label, long current, long total)
    {
        const int width = 36;
        var percent = total > 0 ? Math.Min(100, (int)(current * 100 / total)) : 0;
        var filled = width * percent / 100;
        if (filled < 0) filled = 0;
        if (filled > width) filled = width;
        var bar = new string('#', filled) + new string('.', width - filled);
        Console.Write("\r" + label + " [" + bar + "] " + percent.ToString("0") + "%  " + FormatBytes(current));
        if (total > 0) Console.Write(" / " + FormatBytes(total));
        Console.Write("   ");
    }

    private static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024) return (bytes / (1024.0 * 1024 * 1024)).ToString("0.00") + " GB";
        if (bytes >= 1024L * 1024) return (bytes / (1024.0 * 1024)).ToString("0.0") + " MB";
        if (bytes >= 1024) return (bytes / 1024.0).ToString("0.0") + " KB";
        return bytes + " B";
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
        catch { }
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
            catch { }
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
                if (!Directory.Exists(Path.Combine(kspDir, "GameData")))
                {
                    Console.WriteLine("  跳过（没有 GameData）: " + kspDir);
                    continue;
                }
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
                try { if ((File.GetAttributes(sub) & FileAttributes.ReparsePoint) != 0) continue; }
                catch { continue; }
                SearchDirectory(sub, result, seen);
            }
        }
        catch { }
    }
}

public sealed class PackManifest
{
    public List<PackFile> files { get; set; }
    public string baseUrl { get; set; }
    public string fullPackUrl { get; set; }
}

public sealed class PackFile
{
    public string path { get; set; }
    public string sha256 { get; set; }
    public long size { get; set; }
}
