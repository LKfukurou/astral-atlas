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
using StarAtlas.Views.Dialogs;

namespace StarAtlas.Views;

public partial class SettingsView : UserControl
{
    private MainViewModel? _vm;
    private bool _isLoading;
    private string _activeTab = "General";

    public event Action? ReplayOnboardingRequested;
    public event Action<double>? UiScaleChanged;

    public SettingsView()
    {
        InitializeComponent();
        DataContextChanged += (_, _) =>
        {
            if (DataContext is MainViewModel vm)
            {
                _vm = vm;
                RefreshAll();
            }
        };
        FullLicenseTextBox.Text = BuildFullLicenseNotice();
    }

    public void OpenTab(string tabKey)
    {
        SwitchTab(tabKey);
        RefreshAll();
    }

    public void RefreshAll()
    {
        if (_vm is null) return;
        _isLoading = true;
        try
        {
            var s = _vm.Storage.SettingsService.Settings;

            // Language buttons visual highlight
            UpdateLanguageButtonStyles(Loc.NormalizeLanguage(s.Language));

            // UI scale buttons visual highlight
            UpdateScaleButtonStyles(s.UiScale);

            // Startup section combo
            StartupSectionCombo.ItemsSource = new List<SelectOption>
            {
                new("LastVisited", Loc.Tr("上次离开时的模块")),
                new("Overview", Loc.Tr("星图总览")),
                new("Characters", Loc.Tr("角色档案与 OC 卡")),
                new("Graph", Loc.Tr("人物关系图谱")),
                new("Lore", Loc.Tr("世界观设定集")),
                new("Timeline", Loc.Tr("时间线与编年史")),
                new("Maps", Loc.Tr("手绘舆图工坊"))
            };
            StartupSectionCombo.SelectedValue = string.IsNullOrWhiteSpace(s.DefaultStartupSection)
                ? "Overview"
                : s.DefaultStartupSection;

            // Auto-save & workflow preferences
            AutoSaveEnabledCheck.IsChecked = s.AutoSaveEnabled;
            UiLocalizer.SetLocalizedContent(AutoSaveEnabledCheck, s.AutoSaveEnabled ? "已开启" : "已关闭");
            AutoSaveDelayCombo.IsEnabled = s.AutoSaveEnabled;

            AutoSaveDelayCombo.ItemsSource = new List<SelectOption>
            {
                new("750", Loc.Tr("0.75 秒（即时保存）")),
                new("2000", Loc.Tr("2 秒（均衡模式）")),
                new("5000", Loc.Tr("5 秒（低频写入）"))
            };
            AutoSaveDelayCombo.SelectedValue = s.AutoSaveDelayMs is 750 or 2000 or 5000
                ? s.AutoSaveDelayMs.ToString()
                : "750";

            BackupRetentionCombo.ItemsSource = new List<SelectOption>
            {
                new("5", Loc.F("保留最新 {0} 份", 5)),
                new("10", Loc.F("保留最新 {0} 份", 10)),
                new("15", Loc.F("保留最新 {0} 份（默认）", 15)),
                new("30", Loc.F("保留最新 {0} 份", 30)),
                new("50", Loc.F("保留最新 {0} 份", 50))
            };
            var retentionKey = s.AutoBackupRetentionCount is 5 or 10 or 15 or 30 or 50
                ? s.AutoBackupRetentionCount.ToString()
                : "15";
            BackupRetentionCombo.SelectedValue = retentionKey;

            ConfirmDeleteCheck.IsChecked = s.ConfirmBeforeDelete;
            UiLocalizer.SetLocalizedContent(ConfirmDeleteCheck, s.ConfirmBeforeDelete ? "启用确认" : "直接删除");

            DefaultExportCombo.ItemsSource = new List<SelectOption>
            {
                new("Svg", Loc.Tr("真矢量 SVG（无限放大推荐）")),
                new("Png4x", Loc.Tr("4x 超清无损 PNG")),
                new("Png6x", Loc.Tr("6x 极清无损 PNG")),
                new("Png8x", Loc.Tr("8x 印刷级巨幅 PNG"))
            };
            DefaultExportCombo.SelectedValue = s.DefaultExportFormat is "Svg" or "Png4x" or "Png6x" or "Png8x"
                ? s.DefaultExportFormat
                : "Svg";

            DefaultMapDensityCombo.ItemsSource = new List<SelectOption>
            {
                new("Sparse", Loc.Tr("简约底图")),
                new("Classic", Loc.Tr("经典丰满")),
                new("Epic", Loc.Tr("史诗密林"))
            };
            DefaultMapDensityCombo.SelectedValue = s.DefaultMapBiomeDensity is "Sparse" or "Classic" or "Epic"
                ? s.DefaultMapBiomeDensity
                : "Classic";

            DefaultMapMeanderCheck.IsChecked = s.DefaultMapNaturalMeander;
            UiLocalizer.SetLocalizedContent(DefaultMapMeanderCheck, s.DefaultMapNaturalMeander ? "默认开启" : "默认关闭");

            // Data vault & snapshots section
            RefreshDataVaultState();

            // About section
            var badge = $"{AppVersionInfo.DisplayBadge} · Schema v{WorldProject.CurrentSchemaVersion}";
            DataVersionBadgeText.Text = badge;
            AboutVersionBadge.Text = badge;
            RepoUrlHintText.Text = Loc.F("• 开源仓库地址：{0}（作者：LKfukurou）", AppVersionInfo.GitHubRepoUrl);
        }
        finally
        {
            _isLoading = false;
        }
    }

    private void RefreshDataVaultState()
    {
        if (_vm is null) return;
        var w = _vm.CurrentWorld;

        CurrentWorldExportDesc.Text = Loc.F(
            "将当前世界「{0}」的完整设定（{1} 位角色、{2} 条词条、{3} 条事件、{4} 张舆图及全部本地立绘配图）打包为单个 .atlas 文件。",
            w.Name, w.Characters.Count, w.LoreEntries.Count, w.TimelineEvents.Count, w.Maps.Count);

        AllWorldsExportDesc.Text = Loc.F(
            "将本机星图库中的全部 {0} 个世界及其全部图片资源一次性打包为单个 .atlas 整库档案，换电脑或重装系统时一键还原。",
            _vm.Worlds.Count);

        DataDirBox.Text = _vm.Storage.RootDataDirectory;
        bool isDefault = _vm.Storage.SettingsService.IsUsingDefaultDirectory;
        UiLocalizer.SetLocalizedText(DirModeText, isDefault ? "默认独立用户目录（更新安全）" : "自定义独立数据目录");
        ResetDefaultDirBtn.Visibility = isDefault ? Visibility.Collapsed : Visibility.Visible;

        var report = _vm.Storage.LastUpgradeReport;
        if (report.Notices.Count > 0)
        {
            UpgradeLogPanel.Visibility = Visibility.Visible;
            UpgradeLogText.Text = string.Join("\n", report.Notices.Select(n => "• " + Loc.Tr(n)));
        }
        else
        {
            UpgradeLogPanel.Visibility = Visibility.Collapsed;
        }

        RefreshAssociationStatus();
        RefreshBackupsList();
        DataFooterHint.Text = Loc.F("✦ 数据受独立目录保护 · 当前库共 {0} 个世界", _vm.Worlds.Count);
    }

    private void RefreshAssociationStatus()
    {
        bool associated = AtlasFileAssociationService.IsAssociatedWithCurrentExe();
        if (associated)
        {
            UiLocalizer.SetLocalizedText(AssocStatusText, "已关联");
            AssocStatusText.Foreground = new SolidColorBrush(Color.FromRgb(110, 231, 183));
            AssocStatusBadge.Background = new SolidColorBrush(Color.FromArgb(45, 52, 211, 153));
            UiLocalizer.SetLocalizedContent(ToggleAssocBtn, "解除 .atlas 关联");
        }
        else
        {
            UiLocalizer.SetLocalizedText(AssocStatusText, "未关联");
            AssocStatusText.Foreground = new SolidColorBrush(Color.FromRgb(163, 177, 214));
            AssocStatusBadge.Background = new SolidColorBrush(Color.FromArgb(40, 105, 120, 158));
            UiLocalizer.SetLocalizedContent(ToggleAssocBtn, "一键关联 .atlas");
        }
    }

    private void RefreshBackupsList()
    {
        if (_vm is null) return;
        var w = _vm.CurrentWorld;
        BackupWorldTitle.Text = Loc.F("「{0}」历史快照", w.Name);
        var backups = _vm.Storage.ListWorldBackups(w.Id);
        BackupsList.ItemsSource = backups;
        EmptyBackupsHint.Visibility = backups.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
    }

    private void SwitchTab_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button btn && btn.Tag is string tab)
            SwitchTab(tab);
    }

    private void SwitchTab(string tab)
    {
        _activeTab = tab;
        var gold = (Style)FindResource("GoldPrimaryButtonStyle");
        var ghost = (Style)FindResource("GhostButtonStyle");

        TabGeneralBtn.Style = tab == "General" ? gold : ghost;
        TabWorkflowBtn.Style = tab == "Workflow" ? gold : ghost;
        TabDataBtn.Style = tab == "Data" ? gold : ghost;
        TabAboutBtn.Style = tab == "About" ? gold : ghost;

        PanelGeneral.Visibility = tab == "General" ? Visibility.Visible : Visibility.Collapsed;
        PanelWorkflow.Visibility = tab == "Workflow" ? Visibility.Visible : Visibility.Collapsed;
        PanelData.Visibility = tab == "Data" ? Visibility.Visible : Visibility.Collapsed;
        PanelAbout.Visibility = tab == "About" ? Visibility.Visible : Visibility.Collapsed;

        if (tab == "Data")
            RefreshDataVaultState();
    }

    private void UpdateLanguageButtonStyles(string lang)
    {
        var activeBorder = (Brush)FindResource("GoldPrimaryBrush");
        var idleBorder = (Brush)FindResource("BorderSubtleBrush");
        var activeBg = new SolidColorBrush(Color.FromRgb(32, 46, 84));
        var idleBg = new SolidColorBrush(Color.FromRgb(18, 27, 51));

        foreach (var (btn, code) in new[]
        {
            (LangZhCnBtn, "zh-CN"),
            (LangZhTwBtn, "zh-TW"),
            (LangEnUsBtn, "en-US"),
            (LangJaJpBtn, "ja-JP"),
            (LangKoKrBtn, "ko-KR")
        })
        {
            bool active = string.Equals(lang, code, StringComparison.Ordinal);
            btn.BorderBrush = active ? activeBorder : idleBorder;
            btn.BorderThickness = new Thickness(active ? 1.6 : 1.0);
            btn.Background = active ? activeBg : idleBg;
        }
    }

    private void UpdateScaleButtonStyles(double scale)
    {
        var gold = (Style)FindResource("GoldPrimaryButtonStyle");
        var ghost = (Style)FindResource("GhostButtonStyle");

        Scale90Btn.Style = Math.Abs(scale - 0.9) < 0.02 ? gold : ghost;
        Scale100Btn.Style = Math.Abs(scale - 1.0) < 0.02 ? gold : ghost;
        Scale110Btn.Style = Math.Abs(scale - 1.1) < 0.02 ? gold : ghost;
        Scale120Btn.Style = Math.Abs(scale - 1.2) < 0.02 ? gold : ghost;
    }

    // ==================== GENERAL PREFERENCE HANDLERS ====================
    private void SelectLanguage_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null || sender is not Button btn || btn.Tag is not string code) return;
        var normalized = Loc.NormalizeLanguage(code);
        var s = _vm.Storage.SettingsService.Settings;
        s.Language = normalized;
        _vm.Storage.SettingsService.SaveSettings();

        Loc.SetLanguage(normalized, notify: true);
        UpdateLanguageButtonStyles(normalized);
        RefreshAll();
        _vm.StatusMessage = Loc.Tr("✦ 界面语言已切换并即时生效");
    }

    private void SelectUiScale_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null || sender is not Button btn || btn.Tag is not string raw) return;
        if (!double.TryParse(raw, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out var scale))
            return;

        scale = Math.Clamp(scale, 0.85, 1.3);
        _vm.Storage.SettingsService.Settings.UiScale = scale;
        _vm.Storage.SettingsService.SaveSettings();
        UpdateScaleButtonStyles(scale);
        UiScaleChanged?.Invoke(scale);
        _vm.StatusMessage = Loc.F("✦ 全局界面缩放已调整为 {0}%", (int)Math.Round(scale * 100));
    }

    private void StartupSection_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || _vm is null || StartupSectionCombo.SelectedValue is not string key) return;
        _vm.Storage.SettingsService.Settings.DefaultStartupSection = key;
        _vm.Storage.SettingsService.SaveSettings();
        _vm.StatusMessage = Loc.Tr("✦ 已更新启动默认页面设置");
    }

    private void ReplayOnboarding_Click(object sender, RoutedEventArgs e)
        => ReplayOnboardingRequested?.Invoke();

    // ==================== WORKFLOW PREFERENCE HANDLERS ====================
    private void AutoSaveSetting_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _vm is null) return;
        bool enabled = AutoSaveEnabledCheck.IsChecked == true;
        _vm.Storage.SettingsService.Settings.AutoSaveEnabled = enabled;
        _vm.Storage.SettingsService.SaveSettings();
        UiLocalizer.SetLocalizedContent(AutoSaveEnabledCheck, enabled ? "已开启" : "已关闭");
        AutoSaveDelayCombo.IsEnabled = enabled;
        _vm.ApplyAutoSaveSettings();
        _vm.StatusMessage = Loc.Tr(enabled ? "✦ 已开启实时自动保存" : "✦ 已关闭自动保存（请记得按 Ctrl+S 手动保存）");
    }

    private void AutoSaveDelay_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || _vm is null || AutoSaveDelayCombo.SelectedValue is not string raw) return;
        if (!int.TryParse(raw, out var ms)) return;
        _vm.Storage.SettingsService.Settings.AutoSaveDelayMs = ms;
        _vm.Storage.SettingsService.SaveSettings();
        _vm.ApplyAutoSaveSettings();
        _vm.StatusMessage = Loc.Tr("✦ 已更新自动保存延迟");
    }

    private void BackupRetention_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || _vm is null || BackupRetentionCombo.SelectedValue is not string raw) return;
        if (!int.TryParse(raw, out var count)) return;
        _vm.Storage.SettingsService.Settings.AutoBackupRetentionCount = Math.Clamp(count, 3, 100);
        _vm.Storage.SettingsService.SaveSettings();
        _vm.StatusMessage = Loc.F("✦ 自动快照保留上限已设为 {0} 份", count);
    }

    private void ConfirmDelete_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _vm is null) return;
        bool confirm = ConfirmDeleteCheck.IsChecked == true;
        _vm.Storage.SettingsService.Settings.ConfirmBeforeDelete = confirm;
        _vm.Storage.SettingsService.SaveSettings();
        UiLocalizer.SetLocalizedContent(ConfirmDeleteCheck, confirm ? "启用确认" : "直接删除");
        _vm.StatusMessage = Loc.Tr(confirm ? "✦ 已开启删除二次确认保护" : "✦ 已切换为快捷删除模式");
    }

    private void DefaultExport_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || _vm is null || DefaultExportCombo.SelectedValue is not string fmt) return;
        _vm.Storage.SettingsService.Settings.DefaultExportFormat = fmt;
        _vm.Storage.SettingsService.SaveSettings();
        ExportOptionsDialog.PreferredDefaultFormat = fmt;
        _vm.StatusMessage = Loc.Tr("✦ 已更新默认极清导出格式");
    }

    private void DefaultMapDensity_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_isLoading || _vm is null || DefaultMapDensityCombo.SelectedValue is not string density) return;
        _vm.Storage.SettingsService.Settings.DefaultMapBiomeDensity = density;
        _vm.Storage.SettingsService.SaveSettings();
        _vm.StatusMessage = Loc.Tr("✦ 已更新新建舆图默认生态丰度");
    }

    private void DefaultMapMeander_Changed(object sender, RoutedEventArgs e)
    {
        if (_isLoading || _vm is null) return;
        bool meander = DefaultMapMeanderCheck.IsChecked == true;
        _vm.Storage.SettingsService.Settings.DefaultMapNaturalMeander = meander;
        _vm.Storage.SettingsService.SaveSettings();
        UiLocalizer.SetLocalizedContent(DefaultMapMeanderCheck, meander ? "默认开启" : "默认关闭");
        _vm.StatusMessage = Loc.Tr("✦ 已更新手绘路径默认蜿蜒偏好");
    }

    private void ResetPreferences_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var res = MessageBox.Show(
            Loc.Tr("确定要将外观缩放、自动保存、默认导出与舆图偏好恢复为出厂默认值吗？（不会影响您的世界观数据与存储路径）"),
            Loc.Tr("恢复默认偏好设置"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);
        if (res != MessageBoxResult.Yes) return;

        var s = _vm.Storage.SettingsService.Settings;
        s.UiScale = 1.0;
        s.DefaultStartupSection = "Overview";
        s.AutoSaveEnabled = true;
        s.AutoSaveDelayMs = 750;
        s.AutoBackupRetentionCount = 15;
        s.ConfirmBeforeDelete = true;
        s.DefaultExportFormat = "Svg";
        s.DefaultMapBiomeDensity = "Classic";
        s.DefaultMapNaturalMeander = true;
        _vm.Storage.SettingsService.SaveSettings();

        _vm.ApplyAutoSaveSettings();
        ExportOptionsDialog.PreferredDefaultFormat = "Svg";
        UiScaleChanged?.Invoke(1.0);
        RefreshAll();
        _vm.StatusMessage = Loc.Tr("✦ 已恢复全部默认偏好设置");
    }

    // ==================== DATA VAULT & SNAPSHOT HANDLERS ====================
    private void ExportCurrentWorld_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        if (DataVaultDialog.ExportSingleWorldFlow(Window.GetWindow(this), _vm))
            RefreshDataVaultState();
    }

    private void ExportAllWorlds_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        _vm.SaveCurrentWorld(silent: true);
        var dlg = new SaveFileDialog
        {
            Title = Loc.Tr("一键整库备份（.atlas 档案包）"),
            Filter = Loc.Tr(AppVersionInfo.AtlasFileFilter),
            DefaultExt = AppVersionInfo.AtlasExtension,
            FileName = $"StarAtlas_FullBackup_{DateTime.Now:yyyyMMdd_HHmm}.atlas"
        };

        var owner = Window.GetWindow(this);
        if (dlg.ShowDialog(owner) != true) return;

        try
        {
            Mouse.OverrideCursor = Cursors.Wait;
            AtlasPackageService.ExportAllWorlds(_vm.Storage, _vm.Worlds, dlg.FileName);
            Mouse.OverrideCursor = null;

            _vm.StatusMessage = Loc.F("✦ 已整库备份 {0} 个世界至 {1}", _vm.Worlds.Count, Path.GetFileName(dlg.FileName));
            MessageBox.Show(
                Loc.F("已将全部 {0} 个世界及其立绘、配图与地图完整打包至：\n{1}", _vm.Worlds.Count, dlg.FileName),
                Loc.Tr("星图 · 整库导出成功"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            Mouse.OverrideCursor = null;
            MessageBox.Show(Loc.F("整库导出失败：{0}", ex.Message), Loc.Tr("导出错误"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void ImportAtlas_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var dlg = new OpenFileDialog
        {
            Title = Loc.Tr("选择要导入的 .atlas 世界档案包"),
            Filter = Loc.Tr(AppVersionInfo.AtlasFileFilter)
        };
        var owner = Window.GetWindow(this);
        if (dlg.ShowDialog(owner) != true) return;
        if (DataVaultDialog.ImportAtlasFileFlow(owner, _vm, dlg.FileName))
            RefreshDataVaultState();
    }

    private void ToggleAssociation_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        try
        {
            if (AtlasFileAssociationService.IsAssociatedWithCurrentExe())
            {
                AtlasFileAssociationService.UnregisterForCurrentUser();
                _vm.StatusMessage = Loc.Tr("✦ 已解除 .atlas 文件双击关联");
            }
            else
            {
                AtlasFileAssociationService.RegisterForCurrentUser();
                _vm.StatusMessage = Loc.Tr("✦ 已关联 .atlas 文件：双击即可直接用星图打开导入");
            }
            RefreshAssociationStatus();
        }
        catch (Exception ex)
        {
            MessageBox.Show(Loc.F("更新文件关联失败：{0}", ex.Message), Loc.Tr("提示"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private void OpenDataDir_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        _vm.SaveCurrentWorld(silent: true);
        Directory.CreateDirectory(_vm.Storage.RootDataDirectory);
        Process.Start(new ProcessStartInfo("explorer.exe", _vm.Storage.RootDataDirectory) { UseShellExecute = true });
    }

    private void ChangeDataDir_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var dlg = new OpenFolderDialog
        {
            Title = Loc.Tr("选择新的星图独立数据目录（所有世界将安全迁移至此）"),
            InitialDirectory = _vm.Storage.RootDataDirectory
        };
        if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;
        SwitchDataDirectoryWithConfirm(dlg.FolderName);
    }

    private void ResetDefaultDir_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        SwitchDataDirectoryWithConfirm(_vm.Storage.SettingsService.DefaultWorldsDirectory);
    }

    private void SwitchDataDirectoryWithConfirm(string targetDir)
    {
        if (_vm is null) return;
        if (AppSettingsService.PathsEqual(targetDir, _vm.Storage.RootDataDirectory))
        {
            MessageBox.Show(Loc.Tr("所选目录与当前数据目录相同，无需迁移。"), Loc.Tr("提示"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            Loc.F("确定将数据目录切换为：\n{0}\n\n切换时会自动把当前 {1} 个世界完整复制到新目录（原目录文件会安全保留作为备份）。", targetDir, _vm.Worlds.Count),
            Loc.Tr("确认更改数据目录"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Question);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            _vm.SaveCurrentWorld(silent: true);
            Mouse.OverrideCursor = Cursors.Wait;
            int copied = _vm.Storage.ChangeDataDirectory(targetDir, migrateExistingWorlds: true);
            _vm.ReloadAllWorlds(statusNotice: Loc.F("✦ 已切换独立数据目录并迁移 {0} 个世界", copied));
            Mouse.OverrideCursor = null;

            RefreshDataVaultState();
            MessageBox.Show(
                Loc.F("数据目录已切换完成！\n已无损迁移 {0} 个世界至：\n{1}", copied, targetDir),
                Loc.Tr("迁移成功"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            Mouse.OverrideCursor = null;
            MessageBox.Show(Loc.F("切换数据目录失败：{0}", ex.Message), Loc.Tr("错误"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void MigrateLegacyDir_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var dlg = new OpenFolderDialog
        {
            Title = Loc.Tr("选择旧版星图所在文件夹（或其 Worlds 子文件夹）")
        };
        if (dlg.ShowDialog(Window.GetWindow(this)) != true) return;

        try
        {
            _vm.SaveCurrentWorld(silent: true);
            Mouse.OverrideCursor = Cursors.Wait;
            int migrated = _vm.Storage.MigrateWorldsFromLegacyDirectory(dlg.FolderName);
            Mouse.OverrideCursor = null;

            if (migrated > 0)
            {
                _vm.ReloadAllWorlds(statusNotice: Loc.F("✦ 已从旧版目录无损迁移 {0} 个世界", migrated));
                RefreshDataVaultState();
                MessageBox.Show(
                    Loc.F("已从所选目录成功迁移 {0} 个历史世界至当前独立数据目录！", migrated),
                    Loc.Tr("旧版数据迁移成功"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
            else
            {
                MessageBox.Show(
                    Loc.Tr("未在该目录中发现比当前更新的旧版世界存档（若世界已存在且版本更新，已自动跳过以防覆盖）。"),
                    Loc.Tr("扫描完成"),
                    MessageBoxButton.OK,
                    MessageBoxImage.Information);
            }
        }
        catch (Exception ex)
        {
            Mouse.OverrideCursor = null;
            MessageBox.Show(Loc.F("迁移旧版目录失败：{0}", ex.Message), Loc.Tr("错误"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void CreateSnapshot_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        try
        {
            var file = _vm.Storage.CreateManualSnapshot(_vm.CurrentWorld);
            RefreshBackupsList();
            _vm.StatusMessage = Loc.F("✦ 已为「{0}」创建安全快照", _vm.CurrentWorld.Name);
            DataFooterHint.Text = Loc.F("✦ 已创建安全快照：{0}", Path.GetFileName(file));
        }
        catch (Exception ex)
        {
            MessageBox.Show(Loc.F("创建快照失败：{0}", ex.Message), Loc.Tr("错误"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    private void OpenBackupsDir_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var dir = _vm.Storage.GetBackupsDirectory(_vm.CurrentWorld.Id);
        Process.Start(new ProcessStartInfo("explorer.exe", dir) { UseShellExecute = true });
    }

    private void RestoreSnapshot_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        if (BackupsList.SelectedItem is not WorldBackupInfo info)
        {
            MessageBox.Show(Loc.Tr("请先在列表中选中一份要恢复的历史快照。"), Loc.Tr("提示"), MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }

        var confirm = MessageBox.Show(
            Loc.F("确定将世界「{0}」恢复至以下快照吗？\n\n类型：{1}\n时间：{2}\n文件：{3}\n\n（恢复前系统会自动把当前最新状态另存为一份「回滚前安全备份」，您随时可以反悔。）",
                _vm.CurrentWorld.Name, Loc.Tr(info.KindLabel), info.TimestampDisplay, info.FileName),
            Loc.Tr("确认恢复历史快照"),
            MessageBoxButton.YesNo,
            MessageBoxImage.Warning);

        if (confirm != MessageBoxResult.Yes) return;

        try
        {
            var restored = _vm.Storage.RestoreWorldFromBackup(_vm.CurrentWorld.Id, info.FilePath);
            _vm.ApplyRestoredWorld(restored);
            RefreshDataVaultState();
            MessageBox.Show(
                Loc.F("世界「{0}」已成功恢复至 {1} 的状态！", restored.Name, info.TimestampDisplay),
                Loc.Tr("恢复成功"), MessageBoxButton.OK, MessageBoxImage.Information);
        }
        catch (Exception ex)
        {
            MessageBox.Show(Loc.F("恢复快照失败：{0}", ex.Message), Loc.Tr("错误"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }

    // ==================== ABOUT & OPEN SOURCE HANDLERS ====================
    private void OpenGitHubRepo_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl(AppVersionInfo.GitHubRepoUrl);

    private void OpenGitHubIssues_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl(AppVersionInfo.GitHubIssuesUrl);

    private void OpenAuthorProfile_Click(object sender, RoutedEventArgs e)
        => OpenExternalUrl(AppVersionInfo.GitHubProfileUrl);

    private static void OpenExternalUrl(string url)
    {
        try
        {
            Process.Start(new ProcessStartInfo(url) { UseShellExecute = true });
        }
        catch (Exception ex)
        {
            MessageBox.Show(Loc.F("无法打开链接：{0}", ex.Message), Loc.Tr("提示"), MessageBoxButton.OK, MessageBoxImage.Warning);
        }
    }

    private static string BuildFullLicenseNotice() =>
"""
MIT License

Copyright (c) 2026 LKfukurou

Permission is hereby granted, free of charge, to any person obtaining a copy
of this software and associated documentation files (the "Software"), to deal
in the Software without restriction, including without limitation the rights
to use, copy, modify, merge, publish, distribute, sublicense, and/or sell
copies of the Software, and to permit persons to whom the Software is
furnished to do so, subject to the following conditions:

The above copyright notice and this permission notice shall be included in all
copies or substantial portions of the Software.

THE SOFTWARE IS PROVIDED "AS IS", WITHOUT WARRANTY OF ANY KIND, EXPRESS OR
IMPLIED, INCLUDING BUT NOT LIMITED TO THE WARRANTIES OF MERCHANTABILITY,
FITNESS FOR A PARTICULAR PURPOSE AND NONINFRINGEMENT. IN NO EVENT SHALL THE
AUTHORS OR COPYRIGHT HOLDERS BE LIABLE FOR ANY CLAIM, DAMAGES OR OTHER
LIABILITY, WHETHER IN AN ACTION OF CONTRACT, TORT OR OTHERWISE, ARISING FROM,
OUT OF OR IN CONNECTION WITH THE SOFTWARE OR THE USE OR OTHER DEALINGS IN THE
SOFTWARE.

------------------------------------------------------------------------
EMBEDDED ART ASSETS LICENSE (Assets/MapStamps/*.png — 76 Hand-Drawn Stamps)
------------------------------------------------------------------------
License: Creative Commons Attribution-NonCommercial 4.0 International (CC BY-NC 4.0)
https://creativecommons.org/licenses/by-nc/4.0/

• You are free to create, share, and publish your original worlds, maps,
  and exported artworks made using AstralAtlas (including commercial books,
  novels, games, or tabletop campaigns that include your exported maps).
• You may NOT extract, repackage, redistribute, or resell the raw stamp
  PNG assets from Assets/MapStamps/ as a standalone commercial asset pack.

------------------------------------------------------------------------
THIRD-PARTY NOTICES
------------------------------------------------------------------------
• .NET 10 Runtime & Windows Presentation Foundation (WPF)
  Copyright (c) .NET Foundation and Contributors — MIT License
• This project has zero third-party NuGet dependencies.
""";
}
