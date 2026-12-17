using System.Diagnostics;
using System.IO;
using System.Runtime.InteropServices;
using System.Text;
using System.Windows;
using System.Windows.Threading;
using StarAtlas.Models;
using StarAtlas.Services;

namespace StarAtlas;

public partial class App : Application
{
    public static string? PendingAtlasImportPath { get; set; }
    private static int _handlingCrash;

    private void Application_Startup(object sender, StartupEventArgs e)
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        AppDomain.CurrentDomain.UnhandledException += OnDomainUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        foreach (var arg in e.Args)
        {
            if (!string.IsNullOrWhiteSpace(arg) &&
                arg.EndsWith(AppVersionInfo.AtlasExtension, StringComparison.OrdinalIgnoreCase) &&
                File.Exists(arg))
            {
                PendingAtlasImportPath = arg;
                break;
            }
        }
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        if (Interlocked.Exchange(ref _handlingCrash, 1) != 0)
            return;

        try
        {
            var logPath = WriteCrashLog("UI Thread", e.Exception);
            var isEn = string.Equals(Loc.CurrentLanguage, "en-US", StringComparison.Ordinal);

            var msg = isEn
                ? $"AstralAtlas ({AppVersionInfo.DisplayBadge}) encountered an unexpected error.\n" +
                  $"Your saved world data is safe in your independent data folder.\n\n" +
                  $"Error: {e.Exception.Message}\n" +
                  $"Crash log saved to:\n{logPath}\n\n" +
                  "Would you like to open the crash log folder and GitHub Issues to report this bug to LKfukurou?"
                : $"「星图 · AstralAtlas ({AppVersionInfo.DisplayBadge})」遇到了一个未预期的错误。\n" +
                  $"您已保存的世界观数据安全存放在独立目录中，不会丢失。\n\n" +
                  $"错误信息：{e.Exception.Message}\n" +
                  $"崩溃日志已自动保存至：\n{logPath}\n\n" +
                  "是否打开日志所在文件夹并前往 GitHub Issues 向作者 LKfukurou 反馈此问题？";

            var title = isEn ? "AstralAtlas · Unexpected Error" : "星图 · 异常捕获与日志报告";
            var res = MessageBox.Show(msg, title, MessageBoxButton.YesNo, MessageBoxImage.Error);
            if (res == MessageBoxResult.Yes)
            {
                TryOpenLogAndIssues(logPath);
            }
            e.Handled = true;
        }
        catch
        {
            // Avoid cascading failure during crash reporting
        }
        finally
        {
            Interlocked.Exchange(ref _handlingCrash, 0);
        }
    }

    private static void OnDomainUnhandledException(object sender, UnhandledExceptionEventArgs e)
    {
        if (e.ExceptionObject is Exception ex)
            WriteCrashLog("AppDomain", ex);
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs e)
    {
        WriteCrashLog("BackgroundTask", e.Exception);
        e.SetObserved();
    }

    private static string WriteCrashLog(string source, Exception ex)
    {
        var baseDir = Environment.GetEnvironmentVariable("STARATLAS_CONFIG_DIR");
        if (string.IsNullOrWhiteSpace(baseDir))
            baseDir = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StarAtlas");

        var logDir = Path.Combine(baseDir, "logs");
        try
        {
            Directory.CreateDirectory(logDir);
        }
        catch
        {
            logDir = Path.GetTempPath();
        }

        var logPath = Path.Combine(logDir, $"crash_{DateTime.Now:yyyyMMdd_HHmmss}.log");
        var sb = new StringBuilder();
        sb.AppendLine("=== 星图 · AstralAtlas Crash Report ===");
        sb.AppendLine($"Time        : {DateTime.Now:yyyy-MM-dd HH:mm:ss zzz}");
        sb.AppendLine($"App Version : {AppVersionInfo.DisplayBadge} (Schema v{WorldProject.CurrentSchemaVersion})");
        sb.AppendLine($"Author      : {AppVersionInfo.AuthorName}");
        sb.AppendLine($"Language    : {Loc.CurrentLanguage}");
        sb.AppendLine($"Source      : {source}");
        sb.AppendLine($"OS          : {RuntimeInformation.OSDescription} ({RuntimeInformation.OSArchitecture})");
        sb.AppendLine($".NET        : {RuntimeInformation.FrameworkDescription}");
        sb.AppendLine("----------------------------------------");
        sb.AppendLine(ex.ToString());

        try
        {
            File.WriteAllText(logPath, sb.ToString(), new UTF8Encoding(false));
        }
        catch
        {
            // Ignore write errors on read-only paths
        }

        return logPath;
    }

    private static void TryOpenLogAndIssues(string logPath)
    {
        try
        {
            if (File.Exists(logPath))
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{logPath}\"") { UseShellExecute = true });
        }
        catch { }

        try
        {
            Process.Start(new ProcessStartInfo(AppVersionInfo.GitHubIssuesUrl) { UseShellExecute = true });
        }
        catch { }
    }
}
