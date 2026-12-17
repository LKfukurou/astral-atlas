using System.IO;
using System.Windows;
using System.Windows.Media;
using StarAtlas.Helpers;
using StarAtlas.Models;
using StarAtlas.Services;

namespace StarAtlas.Views.Dialogs;

public partial class AtlasImportDialog : Window
{
    private sealed class WorldPreviewRow
    {
        public string Name { get; init; } = string.Empty;
        public string DetailLine { get; init; } = string.Empty;
        public string StatusBadge { get; init; } = string.Empty;
        public Brush BadgeBg { get; init; } = Brushes.Transparent;
        public Brush BadgeBorder { get; init; } = Brushes.Transparent;
        public Brush BadgeFg { get; init; } = Brushes.White;
    }

    public AtlasImportConflictMode SelectedConflictMode { get; private set; } = AtlasImportConflictMode.ImportAsCopy;

    public AtlasImportDialog(string atlasFilePath, AtlasPackageManifest manifest)
    {
        InitializeComponent();
        UiLocalizer.AttachWindow(this);

        bool isFull = string.Equals(manifest.PackageType, "FullLibrary", StringComparison.OrdinalIgnoreCase)
                      || manifest.Worlds.Count > 1;
        PkgTypeText.Text = isFull ? Loc.F("整库备份包 · {0} 个世界", manifest.Worlds.Count) : Loc.Tr("单世界档案包");

        var fi = new FileInfo(atlasFilePath);
        string sizeStr = fi.Length >= 1024 * 1024
            ? $"{fi.Length / (1024.0 * 1024.0):F2} MB"
            : $"{Math.Max(1, fi.Length / 1024.0):F1} KB";

        FileSummaryText.Text = Loc.F(
            "文件：{0}（{1}）  ·  导出版本：v{2}  ·  导出时间：{3}",
            fi.Name, sizeStr, manifest.AppVersion, manifest.ExportedAt.ToString("yyyy-MM-dd HH:mm"));

        var rows = new List<WorldPreviewRow>();
        bool hasConflict = false;

        foreach (var w in manifest.Worlds)
        {
            if (w.ExistsLocally) hasConflict = true;
            rows.Add(new WorldPreviewRow
            {
                Name = w.Name,
                DetailLine = Loc.F("角色 {0} · 词条 {1} · 事件 {2} · 地图 {3} · 图片 {4} · Schema v{5}",
                    w.CharacterCount, w.LoreCount, w.EventCount, w.MapCount, w.ImageCount, w.SchemaVersion),
                StatusBadge = Loc.Tr(w.ExistsLocally ? "⚠ 本地已有同 ID" : "✦ 全新导入"),
                BadgeBg = new SolidColorBrush(w.ExistsLocally
                    ? Color.FromArgb(45, 245, 158, 11)
                    : Color.FromArgb(42, 52, 211, 153)),
                BadgeBorder = new SolidColorBrush(w.ExistsLocally
                    ? Color.FromArgb(140, 245, 158, 11)
                    : Color.FromArgb(140, 52, 211, 153)),
                BadgeFg = new SolidColorBrush(w.ExistsLocally
                    ? Color.FromRgb(252, 211, 77)
                    : Color.FromRgb(110, 231, 183))
            });
        }

        WorldsList.ItemsSource = rows;
        ConflictPanel.Visibility = hasConflict ? Visibility.Visible : Visibility.Collapsed;
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        if (OptOverwrite.IsChecked == true)
            SelectedConflictMode = AtlasImportConflictMode.OverwriteExisting;
        else if (OptSkip.IsChecked == true)
            SelectedConflictMode = AtlasImportConflictMode.SkipExisting;
        else
            SelectedConflictMode = AtlasImportConflictMode.ImportAsCopy;

        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e) => DialogResult = false;
}
