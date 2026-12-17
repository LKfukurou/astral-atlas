using System.Diagnostics;
using System.IO;
using System.IO.Compression;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using Microsoft.Win32;

namespace StarAtlasInstaller;

public sealed class InstallOptions
{
    public string InstallDirectory { get; set; } = InstallerEngine.GetDefaultInstallDirectory();
    public bool CreateDesktopShortcut { get; set; } = true;
    public bool CreateStartMenuShortcut { get; set; } = true;
    public bool AssociateAtlasExtension { get; set; } = true;
    public bool RegisterWindowsUninstall { get; set; } = true;
}

public sealed record InstallProgress(int Percent, string StepMessage, string? DetailLog = null);

public sealed class InstallManifest
{
    public string ProductName { get; set; } = "星图 · AstralAtlas";
    public string Version { get; set; } = InstallerEngine.VersionLabel;
    public string InstallDirectory { get; set; } = string.Empty;
    public DateTime InstalledAt { get; set; } = DateTime.Now;
    public string? DesktopShortcutPath { get; set; }
    public string? StartMenuFolderPath { get; set; }
    public bool AssociatedAtlasExtension { get; set; }
    public List<string> InstalledFiles { get; set; } = new();
}

public static class InstallerEngine
{
    public const string VersionLabel = "Beta 0.1";
    public const string AuthorName = "LKfukurou";
    public const string GitHubRepoUrl = "https://github.com/LKfukurou/astral-atlas";
    public const string MainExeName = "星图.exe";
    public const string UninstallerExeName = "星图卸载程序.exe";
    public const string PayloadResourceName = "StarAtlas.Payload.zip";
    private const string UninstallRegSubKey = @"Software\Microsoft\Windows\CurrentVersion\Uninstall\StarAtlas";
    private const string AtlasProgId = "StarAtlas.Archive";

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    public static string GetDefaultInstallDirectory()
    {
        var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localApp, "Programs", "StarAtlas");
    }

    public static string GetUserDataDirectory()
    {
        var localApp = Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData);
        return Path.Combine(localApp, "StarAtlas");
    }

    public static long EstimateRequiredBytes()
    {
        try
        {
            using var stream = OpenPayloadStream();
            using var archive = new ZipArchive(stream, ZipArchiveMode.Read);
            long total = 0;
            foreach (var entry in archive.Entries)
                total += entry.Length;

            var selfExe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(selfExe) && File.Exists(selfExe))
                total += new FileInfo(selfExe).Length;
            else
                total += 4 * 1024 * 1024;

            return total + 2 * 1024 * 1024;
        }
        catch
        {
            return 5 * 1024 * 1024;
        }
    }

    public static long? GetAvailableFreeSpace(string targetDirectory)
    {
        try
        {
            var root = Path.GetPathRoot(Path.GetFullPath(targetDirectory));
            if (string.IsNullOrWhiteSpace(root)) return null;
            var di = new DriveInfo(root);
            return di.IsReady ? di.AvailableFreeSpace : null;
        }
        catch
        {
            return null;
        }
    }

    public static string FormatBytes(long bytes)
    {
        if (bytes >= 1024L * 1024 * 1024)
            return $"{bytes / (1024.0 * 1024.0 * 1024.0):F2} GB";
        if (bytes >= 1024L * 1024)
            return $"{bytes / (1024.0 * 1024.0):F1} MB";
        return $"{Math.Max(1, bytes / 1024.0):F0} KB";
    }

    private static Stream OpenPayloadStream()
    {
        var asm = Assembly.GetExecutingAssembly();
        return asm.GetManifestResourceStream(PayloadResourceName)
               ?? throw new InvalidOperationException("安装包内部载体缺失，请重新获取完整安装程序。");
    }

    public static async Task<InstallManifest> InstallAsync(
        InstallOptions options,
        IProgress<InstallProgress>? progress = null)
    {
        return await Task.Run(async () =>
        {
            var targetDir = Path.GetFullPath(options.InstallDirectory.Trim());
            if (string.IsNullOrWhiteSpace(targetDir))
                throw new ArgumentException("安装路径不能为空。");

            progress?.Report(new InstallProgress(8, "正在校验目标磁盘空间与目录权限…", $"目标安装路径：{targetDir}"));
            await Task.Delay(180);

            var required = EstimateRequiredBytes();
            var free = GetAvailableFreeSpace(targetDir);
            if (free.HasValue && free.Value < required)
                throw new IOException($"目标磁盘剩余空间不足（需要约 {FormatBytes(required)}，当前可用 {FormatBytes(free.Value)}）。");

            Directory.CreateDirectory(targetDir);

            // Check write access
            var probe = Path.Combine(targetDir, $".install_probe_{Guid.NewGuid():N}");
            File.WriteAllText(probe, "ok");
            File.Delete(probe);

            // Gracefully close any running instance strictly from THIS target install dir
            var targetExePath = Path.Combine(targetDir, MainExeName);
            StopRunningInstanceAt(targetExePath);

            var manifest = new InstallManifest
            {
                InstallDirectory = targetDir,
                InstalledAt = DateTime.Now
            };

            // Extract clean Beta 0.1 payload
            progress?.Report(new InstallProgress(22, "正在镌刻全新纯净版「星图 · Beta 0.1」主程序…", "校验压缩载体：0 测试数据，纯净发行环境"));
            await Task.Delay(160);

            using (var payloadStream = OpenPayloadStream())
            using (var archive = new ZipArchive(payloadStream, ZipArchiveMode.Read))
            {
                var files = archive.Entries.Where(e => !string.IsNullOrEmpty(e.Name)).ToList();
                int total = Math.Max(1, files.Count);

                for (int i = 0; i < files.Count; i++)
                {
                    var entry = files[i];
                    var relPath = entry.FullName.Replace('/', Path.DirectorySeparatorChar);
                    var destPath = Path.GetFullPath(Path.Combine(targetDir, relPath));
                    if (!destPath.StartsWith(targetDir, StringComparison.OrdinalIgnoreCase))
                        continue;

                    var parent = Path.GetDirectoryName(destPath);
                    if (!string.IsNullOrWhiteSpace(parent))
                        Directory.CreateDirectory(parent);

                    entry.ExtractToFile(destPath, overwrite: true);
                    manifest.InstalledFiles.Add(relPath);

                    int pct = 24 + (int)Math.Round(((i + 1) / (double)total) * 38);
                    progress?.Report(new InstallProgress(pct, $"正在写入程序文件 ({i + 1}/{total})…", $"已部署：{relPath}"));
                    await Task.Delay(90);
                }
            }

            // Copy self as Uninstaller into targetDir
            progress?.Report(new InstallProgress(68, "正在配置本地卸载程序与版本清单…"));
            var uninstallerPath = Path.Combine(targetDir, UninstallerExeName);
            var selfExe = Environment.ProcessPath;
            if (!string.IsNullOrWhiteSpace(selfExe) &&
                File.Exists(selfExe) &&
                !string.Equals(Path.GetFullPath(selfExe), Path.GetFullPath(uninstallerPath), StringComparison.OrdinalIgnoreCase))
            {
                File.Copy(selfExe, uninstallerPath, overwrite: true);
                manifest.InstalledFiles.Add(UninstallerExeName);
            }
            await Task.Delay(120);

            // Desktop shortcut
            if (options.CreateDesktopShortcut)
            {
                progress?.Report(new InstallProgress(76, "正在创建桌面快捷方式…"));
                var desktop = Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory);
                var lnkPath = Path.Combine(desktop, "星图.lnk");
                CreateShortcut(
                    lnkPath,
                    targetExePath,
                    targetDir,
                    "星图 · AstralAtlas — 世界观与 OC 创作工坊 (Beta 0.1)",
                    arguments: null);
                manifest.DesktopShortcutPath = lnkPath;
                progress?.Report(new InstallProgress(79, "已创建桌面快捷方式", $"桌面图标：{lnkPath}"));
                await Task.Delay(100);
            }

            // Start Menu shortcuts
            if (options.CreateStartMenuShortcut)
            {
                progress?.Report(new InstallProgress(83, "正在添加到 Windows「开始」菜单…"));
                var programs = Environment.GetFolderPath(Environment.SpecialFolder.Programs);
                var menuDir = Path.Combine(programs, "星图");
                Directory.CreateDirectory(menuDir);

                CreateShortcut(
                    Path.Combine(menuDir, "星图.lnk"),
                    targetExePath,
                    targetDir,
                    "启动 星图 · AstralAtlas (Beta 0.1)",
                    arguments: null);

                if (File.Exists(uninstallerPath))
                {
                    CreateShortcut(
                        Path.Combine(menuDir, "卸载星图.lnk"),
                        uninstallerPath,
                        targetDir,
                        "卸载 星图 · AstralAtlas",
                        arguments: "--uninstall");
                }

                manifest.StartMenuFolderPath = menuDir;
                progress?.Report(new InstallProgress(86, "已添加至「开始」菜单", $"菜单路径：{menuDir}"));
                await Task.Delay(100);
            }

            // .atlas file association (user-scope HKCU, no admin required)
            if (options.AssociateAtlasExtension)
            {
                progress?.Report(new InstallProgress(90, "正在关联 .atlas 专属世界档案包…"));
                RegisterAtlasAssociation(targetExePath);
                manifest.AssociatedAtlasExtension = true;
                progress?.Report(new InstallProgress(92, "已关联 .atlas 文件双击打开", "双击 .atlas 世界包即可直接导入星图"));
                await Task.Delay(90);
            }

            // Register in Windows Apps & Features (HKCU)
            if (options.RegisterWindowsUninstall)
            {
                progress?.Report(new InstallProgress(95, "正在写入 Windows 应用与功能注册信息…"));
                RegisterWindowsUninstallEntry(targetDir, targetExePath, uninstallerPath, required);
                await Task.Delay(90);
            }

            // Write manifest last
            var manifestPath = Path.Combine(targetDir, "install_manifest.json");
            File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest, JsonOptions), Encoding.UTF8);

            progress?.Report(new InstallProgress(100, "✦ 安装完成！星图已准备就绪", "用户世界数据独立存放，未来更新不丢失历史内容。"));
            return manifest;
        });
    }

    public static async Task UninstallAsync(
        string installDir,
        bool removeUserData,
        IProgress<InstallProgress>? progress = null)
    {
        await Task.Run(async () =>
        {
            var fullDir = Path.GetFullPath(installDir);
            var targetExe = Path.Combine(fullDir, MainExeName);
            var manifestPath = Path.Combine(fullDir, "install_manifest.json");

            InstallManifest? manifest = null;
            if (File.Exists(manifestPath))
            {
                try
                {
                    manifest = JsonSerializer.Deserialize<InstallManifest>(
                        File.ReadAllText(manifestPath, Encoding.UTF8), JsonOptions);
                }
                catch { }
            }

            progress?.Report(new InstallProgress(15, "正在检测并关闭运行中的星图进程…"));
            StopRunningInstanceAt(targetExe);
            await Task.Delay(180);

            progress?.Report(new InstallProgress(35, "正在移除桌面与开始菜单快捷方式…"));
            var desktopLnk = manifest?.DesktopShortcutPath
                             ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.DesktopDirectory), "星图.lnk");
            TryDeleteFile(desktopLnk);

            var startMenuDir = manifest?.StartMenuFolderPath
                               ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Programs), "星图");
            TryDeleteDirectory(startMenuDir);
            await Task.Delay(140);

            progress?.Report(new InstallProgress(55, "正在清理注册表与 .atlas 关联…"));
            UnregisterAtlasAssociationIfMatches(targetExe);
            try { Registry.CurrentUser.DeleteSubKeyTree(UninstallRegSubKey, throwOnMissingSubKey: false); } catch { }
            await Task.Delay(120);

            progress?.Report(new InstallProgress(78, "正在移除星图程序文件…"));
            var knownFiles = manifest?.InstalledFiles ?? new List<string>
            {
                MainExeName, "星图.dll", "星图.deps.json", "星图.runtimeconfig.json"
            };

            foreach (var rel in knownFiles)
            {
                if (string.Equals(rel, UninstallerExeName, StringComparison.OrdinalIgnoreCase))
                    continue;
                TryDeleteFile(Path.Combine(fullDir, rel));
            }
            TryDeleteFile(manifestPath);

            if (removeUserData)
            {
                progress?.Report(new InstallProgress(90, "正在清除本地用户世界观数据…"));
                TryDeleteDirectory(GetUserDataDirectory());
            }
            else
            {
                progress?.Report(new InstallProgress(90, "已完整保留您的历史世界观与 OC 数据"));
            }

            await Task.Delay(140);
            progress?.Report(new InstallProgress(100, "✦ 卸载已完成"));
        });
    }

    public static void ScheduleSelfCleanupIfInside(string installDir)
    {
        try
        {
            var selfExe = Environment.ProcessPath;
            if (string.IsNullOrWhiteSpace(selfExe)) return;
            var fullSelf = Path.GetFullPath(selfExe);
            var fullDir = Path.GetFullPath(installDir);
            if (!fullSelf.StartsWith(fullDir, StringComparison.OrdinalIgnoreCase))
                return;

            var cmd = $"/C ping 127.0.0.1 -n 3 > nul & del /F /Q \"{fullSelf}\" & rmdir \"{fullDir}\"";
            Process.Start(new ProcessStartInfo("cmd.exe", cmd)
            {
                CreateNoWindow = true,
                UseShellExecute = false,
                WindowStyle = ProcessWindowStyle.Hidden
            });
        }
        catch { }
    }

    public static string? DetectExistingInstallDirectory()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(UninstallRegSubKey);
            var loc = key?.GetValue("InstallLocation") as string;
            if (!string.IsNullOrWhiteSpace(loc) && Directory.Exists(loc))
                return loc;
        }
        catch { }

        var selfDir = Path.GetDirectoryName(Environment.ProcessPath);
        if (!string.IsNullOrWhiteSpace(selfDir) && File.Exists(Path.Combine(selfDir, "install_manifest.json")))
            return selfDir;

        return null;
    }

    private static void StopRunningInstanceAt(string exePath)
    {
        try
        {
            var fullTarget = Path.GetFullPath(exePath);
            foreach (var proc in Process.GetProcessesByName(Path.GetFileNameWithoutExtension(MainExeName)))
            {
                try
                {
                    var procPath = proc.MainModule?.FileName;
                    if (!string.IsNullOrWhiteSpace(procPath) &&
                        string.Equals(Path.GetFullPath(procPath), fullTarget, StringComparison.OrdinalIgnoreCase))
                    {
                        proc.CloseMainWindow();
                        if (!proc.WaitForExit(2500))
                            proc.Kill();
                    }
                }
                catch { }
            }
        }
        catch { }
    }

    private static void CreateShortcut(
        string shortcutPath,
        string targetPath,
        string workingDirectory,
        string description,
        string? arguments)
    {
        var shellType = Type.GetTypeFromProgID("WScript.Shell")
                        ?? throw new InvalidOperationException("无法初始化 Windows 快捷方式服务。");
        dynamic shell = Activator.CreateInstance(shellType)!;
        try
        {
            dynamic shortcut = shell.CreateShortcut(shortcutPath);
            shortcut.TargetPath = targetPath;
            shortcut.WorkingDirectory = workingDirectory;
            shortcut.IconLocation = $"{targetPath},0";
            shortcut.Description = description;
            if (!string.IsNullOrWhiteSpace(arguments))
                shortcut.Arguments = arguments;
            shortcut.Save();
            Marshal.FinalReleaseComObject(shortcut);
        }
        finally
        {
            Marshal.FinalReleaseComObject(shell);
        }
    }

    private static void RegisterAtlasAssociation(string exePath)
    {
        using (var extKey = Registry.CurrentUser.CreateSubKey(@"Software\Classes\.atlas"))
        {
            extKey.SetValue(null, AtlasProgId);
            extKey.SetValue("Content Type", "application/vnd.staratlas.archive");
        }
        using (var progKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{AtlasProgId}"))
        {
            progKey.SetValue(null, "星图世界档案包 (.atlas)");
        }
        using (var iconKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{AtlasProgId}\DefaultIcon"))
        {
            iconKey.SetValue(null, $"\"{exePath}\",0");
        }
        using (var cmdKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{AtlasProgId}\shell\open\command"))
        {
            cmdKey.SetValue(null, $"\"{exePath}\" \"%1\"");
        }
        SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
    }

    private static void UnregisterAtlasAssociationIfMatches(string exePath)
    {
        try
        {
            using var cmdKey = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{AtlasProgId}\shell\open\command");
            var val = cmdKey?.GetValue(null) as string;
            if (string.IsNullOrWhiteSpace(val) || !val.Contains(exePath, StringComparison.OrdinalIgnoreCase))
                return;

            Registry.CurrentUser.DeleteSubKeyTree(@"Software\Classes\.atlas", throwOnMissingSubKey: false);
            Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{AtlasProgId}", throwOnMissingSubKey: false);
            SHChangeNotify(0x08000000, 0, IntPtr.Zero, IntPtr.Zero);
        }
        catch { }
    }

    private static void RegisterWindowsUninstallEntry(
        string installDir, string mainExePath, string uninstallerPath, long estimatedBytes)
    {
        using var key = Registry.CurrentUser.CreateSubKey(UninstallRegSubKey);
        key.SetValue("DisplayName", $"星图 · AstralAtlas ({VersionLabel})");
        key.SetValue("DisplayVersion", VersionLabel);
        key.SetValue("Publisher", AuthorName);
        key.SetValue("URLInfoAbout", GitHubRepoUrl);
        key.SetValue("HelpLink", $"{GitHubRepoUrl}/issues");
        key.SetValue("InstallLocation", installDir);
        key.SetValue("DisplayIcon", $"\"{mainExePath}\",0");
        key.SetValue("UninstallString", $"\"{uninstallerPath}\" --uninstall");
        key.SetValue("EstimatedSize", (int)Math.Max(1024, estimatedBytes / 1024), RegistryValueKind.DWord);
        key.SetValue("NoModify", 1, RegistryValueKind.DWord);
        key.SetValue("NoRepair", 1, RegistryValueKind.DWord);
        key.SetValue("InstallDate", DateTime.Now.ToString("yyyyMMdd"));
    }

    private static void TryDeleteFile(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try { if (File.Exists(path)) File.Delete(path); } catch { }
    }

    private static void TryDeleteDirectory(string? path)
    {
        if (string.IsNullOrWhiteSpace(path)) return;
        try { if (Directory.Exists(path)) Directory.Delete(path, recursive: true); } catch { }
    }
}
