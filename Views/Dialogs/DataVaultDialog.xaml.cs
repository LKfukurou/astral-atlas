using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using Microsoft.Win32;
using StarAtlas.Helpers;
using StarAtlas.Models;
using StarAtlas.Services;
using StarAtlas.ViewModels;

namespace StarAtlas.Views.Dialogs;

public partial class DataVaultDialog : Window
{
    private readonly MainViewModel _vm;

    public DataVaultDialog(MainViewModel vm, string initialTab = "Archive")
    {
        InitializeComponent();
        UiLocalizer.AttachWindow(this, RefreshState);
        _vm = vm;
        RefreshState();
        SwitchTab(initialTab);
    }

    private void Header_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void RefreshState()
    {
        VersionBadgeText.Text = $"{AppVersionInfo.DisplayBadge} · Schema v{WorldProject.CurrentSchemaVersion}";

        var w = _vm.CurrentWorld;
        CurrentWorldExportDesc.Text =
            $"将当前世界「{w.Name}」的完整设定（{w.Characters.Count} 位角色、{w.LoreEntries.Count} 条词条、{w.TimelineEvents.Count} 条事件、{w.Maps.Count} 张舆图及全部本地立绘配图）打包为单个 .atlas 文件，方便归档与分享。";

        AllWorldsExportDesc.Text =
            $"将本机星图库中的全部 {_vm.Worlds.Count} 个世界及其全部图片资源一次性打包为单个 .atlas 整库档案，换电脑或重装系统时一键完整还原。";

        DataDirBox.Text = _vm.Storage.RootDataDirectory;
        bool isDefault = _vm.Storage.SettingsService.IsUsingDefaultDirectory;
        DirModeText.Text = isDefault ? "默认独立用户目录（更新安全）" : "自定义独立数据目录";
        ResetDefaultDirBtn.Visibility = isDefault ? Visibility.Collapsed : Visibility.Visible;

        var report = _vm.Storage.LastUpgradeReport;
        if (report.Notices.Count > 0)
        {
            UpgradeLogPanel.Visibility = Visibility.Visible;
            UpgradeLogText.Text = string.Join("\n", report.Notices.Select(n => "• " + n));
        }
        else
        {
            UpgradeLogPanel.Visibility = Visibility.Collapsed;
        }

        RefreshAssociationStatus();
        RefreshBackupsList();
        FooterHintText.Text = $"✦ 数据受独立目录保护 · 当前库共 {_vm.Worlds.Count} 个世界";
    }

    private void RefreshAssociationStatus()
    {
        bool associated = AtlasFileAssociationService.IsAssociatedWithCurrentExe();
        if (associated)
        {
            AssocStatusText.Text = "已关联";
            AssocStatusText.Foreground = new SolidColorBrush(Color.FromRgb(110, 231, 183));
            AssocStatusBadge.Background = new SolidColorBrush(Color.FromArgb(45, 52, 211, 153));
            ToggleAssocBtn.Content = "解除 .atlas 关联";
        }
        else
        {
            AssocStatusText.Text = "未关联";
            AssocStatusText.Foreground = new SolidColorBrush(Color.FromRgb(163, 177, 214));
            AssocStatusBadge.Background = new SolidColorBrush(Color.FromArgb(40, 105, 120, 158));
            ToggleAssocBtn.Content = "一键关联 .atlas";
        }
    }

    private void RefreshBackupsList()
    {
        var w = _vm.CurrentWorld;
        BackupWorldTitle.Text = $"「{w.Name}」历史快照";
        var backups = _vm.Storage.ListWorldBackups(w.Id);
        BackupsList.ItemsSource = backups;
        EmptyBackupsHint.Visibility = backups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SwitchTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tag)
            SwitchTab(tag);
    }

    private void SwitchTab(string tab)
    {
        var goldStyle = (Style)FindResource("GoldPrimaryButtonStyle");
        var ghostStyle = (Style)FindResource("GhostButtonStyle");

        TabArchiveBtn.Style = tab == "Archive" ? goldStyle : ghostStyle;
        TabStorageBtn.Style = tab == "Storage" ? goldStyle : ghostStyle;
        TabBackupsBtn.Style = tab == "Backups" ? goldStyle : ghostStyle;

        PanelArchive.Visibility = tab == "Archive" ? Visibility.Visible : Visibility.Collapsed;
        PanelStorage.Visibility = tab == "Storage" ? Visibility.Visible : Visibility.Collapsed;
        PanelBackups.Visibility = tab == "Backups" ? Visibility.Visible : Visibility.Collapsed;

        if (tab == "Backups")
            RefreshBackupsList();
    }

    private void ExportCurrentWorld_Click(object sender, RoutedEventArgs e)
    {
        if (ExportSingleWorldFlow(this, _vm))
            RefreshState();
    }

    private void ExportAllWorlds_Click(object sender, RoutedEventArgs e)
    {
        _vm.SaveCurrentWorld(silent: true);
        var dlg = new SaveFileDialog
        {
            Title = "一键整库备份（.atlas 档案包）",
            Filter = AppVersionInfo.AtlasFileFilter,
            DefaultExt = AppVersionInfo.AtlasExtension,
            FileName = $"星图全库备份_{DateTime.Now:yyyyMMdd_HHmm}.atlas"
        };

        if (dlg.ShowDialog(this) != true) return;

        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            AtlasPackageService.ExportAllWorlds(_vm.Storage, _vm.Worlds, dlg.FileName);
            Mouse.OverrideCursor = null;

            _vm.StatusMessage = $"✦ 已整库备份 {_vm.Worlds.Count} 个世界至 {Path.GetFileName(dlg.FileName)}";
            FooterHintText.Text = $"✦ 整库导出成功：{Path.GetFileName(dlg.FileName)}";
            MessageBox.Show(
                $"已将全部 {_vm.Worlds.Count} 个世界及其立绘、配图与地图完整打包至：\n{dlg.FileName}",
                "星图 · 整库导出成功",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            Mouse.OverrideCursor = null;
            MessageBox.Show($"整库导出失败：{ex.Message}", "导出错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportAtlas_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFileDialog
        {
            Title = "选择要导入的 .atlas 世界档案包",
            Filter = AppVersionInfo.AtlasFileFilter
        };

        if (dlg.ShowDialog(this) != true) return;
        if (ImportAtlasFileFlow(this, _vm, dlg.FileName))
            RefreshState();
    }

    private void ToggleAssociation_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            if (AtlasFileAssociationService.IsAssociatedWithCurrentExe())
            {
                AtlasFileAssociationService.UnregisterForCurrentUser();
                FooterHintText.Text = "✦ 已解除 .atlas 文件双击关联";
            }
            else
            {
                AtlasFileAssociationService.RegisterForCurrentUser();
                FooterHintText.Text = "✦ 已关联 .atlas 文件：双击即可直接用星图打开导入";
            }
            RefreshAssociationStatus();
        }
        catch (Exception ex)
        {
            MessageBox.Show($"更新文件关联失败：{ex.Message}", "提示", MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenDataDir_Click(object sender, RoutedEventArgs e)
    {
        _vm.SaveCurrentWorld(silent: true);
        Directory.CreateDirectory(_vm.Storage.RootDataDirectory);
        Process.Start(new ProcessStartInfo("explorer.exe", _vm.Storage.RootDataDirectory) { UseShellExecute = true });
    }

    private void ChangeDataDir_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "选择新的星图独立数据目录（所有世界将安全迁移至此）",
            InitialDirectory = _vm.Storage.RootDataDirectory
        };

        if (dlg.ShowDialog(this) != true) return;
        SwitchDataDirectoryWithConfirm(dlg.FolderName);
    }

    private void ResetDefaultDir_Click(object sender, RoutedEventArgs e)
    {
        SwitchDataDirectoryWithConfirm(_vm.Storage.SettingsService.DefaultWorldsDirectory);
    }

    private void SwitchDataDirectoryWithConfirm(string targetDir)
    {
        if (AppSettingsService.PathsEqual(targetDir, _vm.Storage.RootDataDirectory))
        {
            MessageBox.Show("所选目录与当前数据目录相同，无需迁移。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"确定将数据目录切换为：\n{targetDir}\n\n" +
            $"切换时会自动把当前 {_vm.Worlds.Count} 个世界完整复制到新目录（原目录文件会安全保留作为备份）。",
            "确认更改数据目录",
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            _vm.SaveCurrentWorld(silent: true);
            Mouse.OverrideCursor = Cursors.Wait;
            int copied = _vm.Storage.ChangeDataDirectory(targetDir, migrateExistingWorlds: true);
            _vm.ReloadAllWorlds(statusNotice: $"✦ 已切换独立数据目录并迁移 {copied} 个世界");
            Mouse.OverrideCursor = null;

            RefreshState();
            MessageBox.Show(
                $"数据目录已切换完成！\n已无损迁移 {copied} 个世界至：\n{targetDir}",
                "迁移成功",
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            Mouse.OverrideCursor = null;
            MessageBox.Show($"切换数据目录失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void MigrateLegacyDir_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = "选择旧版星图所在文件夹（或其 Worlds 子文件夹）"
        };
        if (dlg.ShowDialog(this) != true) return;

        try
        {
            _vm.SaveCurrentWorld(silent: true);
            Mouse.OverrideCursor = Cursors.Wait;
            int migrated = _vm.Storage.MigrateWorldsFromLegacyDirectory(dlg.FolderName);
            Mouse.OverrideCursor = null;

            if (migrated > 0)
            {
                _vm.ReloadAllWorlds(statusNotice: $"✦ 已从旧版目录无损迁移 {migrated} 个世界");
                RefreshState();
                MessageBox.Show(
                    $"已从所选目录成功迁移 {migrated} 个历史世界至当前独立数据目录！",
                    "旧版数据迁移成功",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(
                    "未在该目录中发现比当前更新的旧版世界存档（若世界已存在且版本更新，已自动跳过以防覆盖）。",
                    "扫描完成",
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            Mouse.OverrideCursor = null;
            MessageBox.Show($"迁移旧版目录失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CreateSnapshot_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            var file = _vm.Storage.CreateManualSnapshot(_vm.CurrentWorld);
            RefreshBackupsList();
            FooterHintText.Text = $"✦ 已创建安全快照：{Path.GetFileName(file)}";
            _vm.StatusMessage = $"✦ 已为「{_vm.CurrentWorld.Name}」创建安全快照";
        }
        catch (Exception ex)
        {
            MessageBox.Show($"创建快照失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenBackupsDir_Click(object sender, RoutedEventArgs e)
    {
        var dir = _vm.Storage.GetBackupsDirectory(_vm.CurrentWorld.Id);
        Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
    }

    private void RestoreSnapshot_Click(object sender, RoutedEventArgs e)
    {
        if (BackupsList.SelectedItem is not WorldBackupInfo info)
        {
            MessageBox.Show("请先在列表中选中一份要恢复的历史快照。", "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            $"确定将世界「{_vm.CurrentWorld.Name}」恢复至以下快照吗？\n\n" +
            $"类型：{info.KindLabel}\n时间：{info.TimestampDisplay}\n文件：{info.FileName}\n\n" +
            "（恢复前系统会自动把当前最新状态另存为一份「回滚前安全备份」，您随时可以反悔。）",
            "确认恢复历史快照",
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            var restored = _vm.Storage.RestoreWorldFromBackup(_vm.CurrentWorld.Id, info.FilePath);
            _vm.ApplyRestoredWorld(restored);
            RefreshState();
            MessageBox.Show($"世界「{restored.Name}」已成功恢复至 {info.TimestampDisplay} 的状态！",
                "恢复成功", MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show($"恢复快照失败：{ex.Message}", "错误", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    // ==================== REUSABLE ONE-CLICK .atlas FLOWS ====================
    public static bool ExportSingleWorldFlow(Window? owner, MainViewModel vm)
    {
        if (vm.CurrentWorld is null) return false;
        vm.SaveCurrentWorld(silent: true);

        var safeName = AtlasPackageService.SanitizeFileName(vm.CurrentWorld.Name, "星图世界");
        var dlg = new SaveFileDialog
        {
            Title = "导出世界档案包（.atlas）",
            Filter = AppVersionInfo.AtlasFileFilter,
            DefaultExt = AppVersionInfo.AtlasExtension,
            FileName = $"{safeName}.atlas"
        };

        bool? ok = owner is not null ? dlg.ShowDialog(owner) : dlg.ShowDialog();
        if (ok != true) return false;

        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            AtlasPackageService.ExportSingleWorld(vm.Storage, vm.CurrentWorld, dlg.FileName);
            Mouse.OverrideCursor = null;

            vm.StatusMessage = Loc.F("✦ 已一键导出世界档案包：{0}", Path.GetFileName(dlg.FileName));
            ExportFeedbackHelper.ShowExportSuccess(
                owner,
                dlg.FileName,
                Loc.F("世界「{0}」及全部图片资源已打包为专属 .atlas 档案：\n{1}", vm.CurrentWorld.Name, dlg.FileName),
                "星图 · .atlas 导出成功");
            return true;
        }
        catch (Exception ex)
        {
            Mouse.OverrideCursor = null;
            MessageBox.Show($"导出 .atlas 档案包失败：{ex.Message}", "导出错误", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }

    public static bool ImportAtlasFileFlow(Window? owner, MainViewModel vm, string atlasFilePath)
    {
        try
        {
            var manifest = AtlasPackageService.InspectPackage(vm.Storage, atlasFilePath);
            var previewDlg = new AtlasImportDialog(atlasFilePath, manifest);
            if (owner is not null)
                previewDlg.Owner = owner;

            if (previewDlg.ShowDialog() != true)
                return false;

            vm.SaveCurrentWorld(silent: true);
            Mouse.OverrideCursor = Cursors.Wait;
            var result = AtlasPackageService.ImportPackage(vm.Storage, atlasFilePath, previewDlg.SelectedConflictMode);
            vm.ApplyImportedWorlds(result);
            Mouse.OverrideCursor = null;

            var detail = result.SummaryMessage;
            if (result.Warnings.Count > 0)
                detail += "\n\n注意事项：\n" + string.Join("\n", result.Warnings);

            MessageBox.Show(detail, "星图 · .atlas 导入完成", MessageBoxButton.OK, MessageBoxImage.Information);
            return true;
        }
        catch (Exception ex)
        {
            Mouse.OverrideCursor = null;
            MessageBox.Show($"无法导入该 .atlas 文件：\n{ex.Message}", "导入失败", MessageBoxButton.OK, MessageBoxImage.Error);
            return false;
        }
    }
}
