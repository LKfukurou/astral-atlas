using System.Diagnostics;
using System.IO;
using System.Windows;
using StarAtlas.Services;

namespace StarAtlas.Helpers;

/// <summary>
/// Unified export completion prompt offering one-click Explorer reveal (/select) for exported files.
/// </summary>
public static class ExportFeedbackHelper
{
    public static void ShowExportSuccess(Window? owner, string filePath, string summaryMessage, string title = "星图 · 导出成功")
    {
        var fullMsg = $"{summaryMessage}\n\n{Loc.Tr("是否立即在资源管理器中定位该文件？")}";
        var res = owner is not null
            ? MessageBox.Show(owner, fullMsg, Loc.Tr(title), MessageBoxButton.YesNo, MessageBoxImage.Information)
            : MessageBox.Show(fullMsg, Loc.Tr(title), MessageBoxButton.YesNo, MessageBoxImage.Information);

        if (res == MessageBoxResult.Yes)
            RevealInExplorer(filePath);
    }

    public static void RevealInExplorer(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                Process.Start(new ProcessStartInfo("explorer.exe", $"/select,\"{filePath}\"")
                {
                    UseShellExecute = true
                });
            }
            else
            {
                var dir = Path.GetDirectoryName(filePath);
                if (!string.IsNullOrWhiteSpace(dir) && Directory.Exists(dir))
                {
                    Process.Start(new ProcessStartInfo("explorer.exe", dir)
                    {
                        UseShellExecute = true
                    });
                }
            }
        }
        catch
        {
            // Non-fatal if Explorer cannot be launched
        }
    }
}
