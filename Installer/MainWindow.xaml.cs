using System.Collections.ObjectModel;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using Microsoft.Win32;

namespace StarAtlasInstaller;

public partial class MainWindow : Window
{
    private readonly bool _isUninstallMode;
    private readonly ObservableCollection<string> _logs = new();
    private bool _isBusy;
    private bool _isEnglish;
    private string _installedDirectory = string.Empty;
    private string _uninstallTargetDir = string.Empty;

    public MainWindow(bool isUninstallMode = false)
    {
        InitializeComponent();
        _isUninstallMode = isUninstallMode;
        InstallLogList.ItemsSource = _logs;

        // Default to English automatically on non-Chinese Windows systems, toggleable anytime
        _isEnglish = !CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase);

        StartAstrolabeAnimations();

        if (_isUninstallMode)
            InitializeUninstallMode();
        else
            InitializeInstallMode();

        ApplyLanguage();
    }

    private string T(string zh, string en) => _isEnglish ? en : zh;

    private void ToggleLanguage_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;
        _isEnglish = !_isEnglish;
        ApplyLanguage();
    }

    private void ApplyLanguage()
    {
        LangToggleBtn.Content = _isEnglish ? "🌐 中文" : "🌐 EN";
        LeftFooterTitle.Text = T("✦ 开源 · 纯离线创作工坊", "✦ Open-Source · Offline Studio");
        LeftFooterDesc.Text = T(
            "代码 MIT · 印章 CC BY-NC 4.0 · 创作归属权 100% 归您所有，零遥测不联网。",
            "Code: MIT · Stamps: CC BY-NC 4.0 · 100% yours. Zero telemetry, fully offline.");

        Step1Label.Text = T("启程与安装配置", "Setup & Options");
        Step2Label.Text = T("镌刻星图程序", "Installing Files");
        Step3Label.Text = T("启航就绪", "Ready to Launch");

        if (_isUninstallMode)
        {
            Title = T("星图 · AstralAtlas 卸载向导", "AstralAtlas Uninstaller");
            LeftModeBadgeText.Text = T("UNINSTALL · 安全卸载", "UNINSTALL · SAFE REMOVAL");
            TopStageHint.Text = T("✦ 星图 · 卸载程序", "✦ AstralAtlas · Uninstaller");
        }
        else
        {
            Title = T("星图 · AstralAtlas (Beta 0.1) 安装向导", "AstralAtlas (Beta 0.1) Setup");
            LeftModeBadgeText.Text = T("BETA 0.1 · 公开测试版", "BETA 0.1 · PUBLIC BETA");
            TopStageHint.Text = T("✦ 星图 · 桌面端安装向导", "✦ AstralAtlas · Desktop Setup");
        }

        // Stage 1: Setup
        SetupHeadingText.Text = T("欢迎安装「星图 · AstralAtlas」", "Welcome to AstralAtlas");
        SetupSubtitleText.Text = T(
            "开源离线世界观与 OC 创作工坊 · Beta 0.1 首个公开测试版（作者：LKfukurou）",
            "Open-source offline worldbuilding & OC studio · Beta 0.1 Public Beta by LKfukurou");
        InstallDirTitleText.Text = T("安装目录（可自定义路径）", "Install Directory (Customizable)");
        NoAdminBadgeText.Text = T("无需管理员权限", "No Admin Required");
        BrowseBtn.Content = T("📁 浏览…", "📁 Browse…");
        OptionsTitleText.Text = T("快捷方式与系统集成", "Shortcuts & System Integration");
        ChkDesktop.Content = T("创建桌面快捷方式", "Create Desktop shortcut");
        ChkStartMenu.Content = T("添加到「开始」菜单", "Add to Start Menu");
        ChkAtlasAssoc.Content = T("关联 .atlas 世界档案包", "Associate .atlas world packages");
        ChkUninstallReg.Content = T("注册 Windows 卸载项", "Register in Windows Apps");
        BetaNoticeText.Text = T(
            "✦ Beta 0.1 公开测试说明：本版为首个公开测试发行版（纯净无历史测试数据，含 5 国语言与完整示例世界「星海遗典」）。创作数据独立存放，未来升级不丢档；源码遵循 MIT 协议，76 枚内嵌手绘印章遵循 CC BY-NC 4.0（禁止单独提取转售），您的原创作品版权 100% 归您所有。",
            "✦ Beta 0.1 Notice: First public beta release (clean install, 5 languages, sample world included). Your worlds stay in an independent user folder across updates. Source code is MIT; 76 embedded map stamps are CC BY-NC 4.0 (no standalone commercial resale). All works you create belong 100% to you.");
        ChkAcceptNotice.Content = T(
            "我已阅读开源协议与 Beta 0.1 测试版说明",
            "I have read the Beta 0.1 notice and open-source licenses");
        StartInstallBtn.Content = T("✦ 立即安装星图 →", "✦ Install AstralAtlas →");

        // Stage 2: Progress
        ProgressFooterHint.Text = T("请稍候，正在为您准备全新的星图创作环境…", "Please wait while AstralAtlas is being installed…");
        DeployLogLabel.Text = T("部署记录：", "Deployment Log:");

        // Stage 3: Complete
        CompleteTitleText.Text = T("星图 · Beta 0.1 已安装完成！", "AstralAtlas Beta 0.1 Installed!");
        CompleteSubtitleText.Text = T(
            "全新的星辰世界已为您点亮，可在软件左下角「设置」中随时切换 5 国语言。",
            "Your studio is ready. You can switch between 5 languages anytime in Settings.");
        InstalledLocLabel.Text = T("安装位置：", "Install Location:");
        ChkLaunchNow.Content = T("安装完成后立即启动「星图 · AstralAtlas」", "Launch AstralAtlas now");
        ChkOpenFolder.Content = T("打开安装目录查看程序文件", "Open installation folder");
        FinishInstallBtn.Content = T("✦ 完成并启航", "✦ Finish & Launch");

        // Uninstall Stage
        UninstallTitleText.Text = T("卸载「星图 · AstralAtlas」", "Uninstall AstralAtlas");
        UninstallSubtitleText.Text = T(
            "将移除本机安装的星图程序文件、快捷方式及系统注册项。",
            "Removes installed program files, shortcuts, and system registrations.");
        UninstallDirLabel.Text = T("待卸载程序目录：", "Target Installation Directory:");
        UninstallSafeTitle.Text = T("🛡 您的创作数据默认安全保留", "🛡 Your Creative Data Stays Safe");
        UninstallSafeDesc.Text = T(
            "默认卸载不会删除独立用户目录中的世界观、角色档案、立绘与地图，重装新版后仍可无缝继续创作。",
            "By default, your worlds, OC sheets, portraits, and maps remain untouched so you can resume anytime after reinstalling.");
        ChkRemoveUserData.Content = T(
            "同时永久删除本地用户创作数据（谨慎勾选，删除后无法恢复）",
            "Also permanently delete local user world data (cannot be undone)");
        UninstallCancelBtn.Content = T("取消", "Cancel");
        ConfirmUninstallBtn.Content = T("确认卸载星图", "Confirm Uninstall");

        UpdateDiskSpaceHint();
    }

    private void StartAstrolabeAnimations()
    {
        var outerAnim = new DoubleAnimation(0, 360, TimeSpan.FromSeconds(46))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        OuterRingRotate.BeginAnimation(RotateTransform.AngleProperty, outerAnim);

        var innerAnim = new DoubleAnimation(360, 0, TimeSpan.FromSeconds(30))
        {
            RepeatBehavior = RepeatBehavior.Forever
        };
        InnerRingRotate.BeginAnimation(RotateTransform.AngleProperty, innerAnim);
    }

    private void InitializeInstallMode()
    {
        var existing = InstallerEngine.DetectExistingInstallDirectory();
        InstallPathBox.Text = !string.IsNullOrWhiteSpace(existing)
            ? existing
            : InstallerEngine.GetDefaultInstallDirectory();
        UpdateDiskSpaceHint();
        UpdateInstallButtonState();
        SetStepperStage(1);
    }

    private void InitializeUninstallMode()
    {
        InstallStepperPanel.Visibility = Visibility.Collapsed;

        _uninstallTargetDir = InstallerEngine.DetectExistingInstallDirectory()
                              ?? Path.GetDirectoryName(Environment.ProcessPath)
                              ?? InstallerEngine.GetDefaultInstallDirectory();

        UninstallDirText.Text = _uninstallTargetDir;

        StageSetup.Visibility = Visibility.Collapsed;
        StageProgress.Visibility = Visibility.Collapsed;
        StageComplete.Visibility = Visibility.Collapsed;
        StageUninstall.Visibility = Visibility.Visible;
    }

    private void ChkAcceptNotice_Changed(object sender, RoutedEventArgs e)
        => UpdateInstallButtonState();

    private void UpdateInstallButtonState()
    {
        bool accepted = ChkAcceptNotice.IsChecked == true;
        StartInstallBtn.IsEnabled = accepted;
        StartInstallBtn.Opacity = accepted ? 1.0 : 0.42;
    }

    private void SetStepperStage(int stage)
    {
        var goldFill = new SolidColorBrush(Color.FromRgb(217, 182, 107));
        var goldBright = new SolidColorBrush(Color.FromRgb(240, 210, 140));
        var emeraldFill = new SolidColorBrush(Color.FromRgb(52, 211, 153));
        var darkFill = new SolidColorBrush(Color.FromRgb(21, 32, 62));
        var mutedBorder = new SolidColorBrush(Color.FromRgb(52, 71, 117));
        var darkText = new SolidColorBrush(Color.FromRgb(10, 15, 30));
        var mutedText = new SolidColorBrush(Color.FromRgb(105, 120, 158));

        ApplyStepVisual(Step1Dot, Step1Num, Step1Label, stage == 1, stage > 1, "1", goldFill, goldBright, emeraldFill, darkFill, mutedBorder, darkText, mutedText);
        ApplyStepVisual(Step2Dot, Step2Num, Step2Label, stage == 2, stage > 2, "2", goldFill, goldBright, emeraldFill, darkFill, mutedBorder, darkText, mutedText);
        ApplyStepVisual(Step3Dot, Step3Num, Step3Label, stage == 3, false, "3", goldFill, goldBright, emeraldFill, darkFill, mutedBorder, darkText, mutedText);
    }

    private static void ApplyStepVisual(
        System.Windows.Controls.Border dot,
        System.Windows.Controls.TextBlock num,
        System.Windows.Controls.TextBlock label,
        bool isActive,
        bool isDone,
        string defaultNum,
        Brush goldFill, Brush goldBright, Brush emeraldFill, Brush darkFill, Brush mutedBorder, Brush darkText, Brush mutedText)
    {
        if (isDone)
        {
            dot.Background = emeraldFill;
            dot.BorderBrush = emeraldFill;
            num.Text = "✓";
            num.Foreground = darkText;
            label.Foreground = emeraldFill;
            label.FontWeight = FontWeights.SemiBold;
        }
        else if (isActive)
        {
            dot.Background = goldFill;
            dot.BorderBrush = goldBright;
            num.Text = defaultNum;
            num.Foreground = darkText;
            label.Foreground = goldBright;
            label.FontWeight = FontWeights.SemiBold;
        }
        else
        {
            dot.Background = darkFill;
            dot.BorderBrush = mutedBorder;
            num.Text = defaultNum;
            num.Foreground = mutedText;
            label.Foreground = mutedText;
            label.FontWeight = FontWeights.Normal;
        }
    }

    private void UpdateDiskSpaceHint()
    {
        long req = InstallerEngine.EstimateRequiredBytes();
        long? free = InstallerEngine.GetAvailableFreeSpace(InstallPathBox.Text);
        if (_isEnglish)
        {
            DiskSpaceText.Text = free.HasValue
                ? $"Required: ~{InstallerEngine.FormatBytes(req)} · Free: {InstallerEngine.FormatBytes(free.Value)}"
                : $"Required: ~{InstallerEngine.FormatBytes(req)}";
        }
        else
        {
            DiskSpaceText.Text = free.HasValue
                ? $"所需空间约 {InstallerEngine.FormatBytes(req)} · 目标盘可用 {InstallerEngine.FormatBytes(free.Value)}"
                : $"所需空间约 {InstallerEngine.FormatBytes(req)}";
        }
    }

    private void InstallPathBox_TextChanged(object sender, System.Windows.Controls.TextChangedEventArgs e)
        => UpdateDiskSpaceHint();

    private void BrowseFolder_Click(object sender, RoutedEventArgs e)
    {
        var dlg = new OpenFolderDialog
        {
            Title = T("选择「星图 · AstralAtlas」的安装目录", "Choose AstralAtlas Installation Directory")
        };
        if (Directory.Exists(InstallPathBox.Text))
            dlg.InitialDirectory = InstallPathBox.Text;

        if (dlg.ShowDialog(this) == true)
        {
            var chosen = dlg.FolderName.TrimEnd('\\');
            var folderName = Path.GetFileName(chosen);
            if (!string.Equals(folderName, "StarAtlas", StringComparison.OrdinalIgnoreCase) &&
                !string.Equals(folderName, "星图", StringComparison.OrdinalIgnoreCase))
            {
                chosen = Path.Combine(chosen, "StarAtlas");
            }
            InstallPathBox.Text = chosen;
        }
    }

    private async void StartInstall_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy || ChkAcceptNotice.IsChecked != true) return;
        var targetPath = InstallPathBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(targetPath))
        {
            MessageBox.Show(this,
                T("请先选择或填写有效的安装目录。", "Please choose a valid installation directory."),
                T("提示", "Notice"), MessageBoxButton.OK, MessageBoxImage.Warning);
            return;
        }

        _isBusy = true;
        CloseBtn.IsEnabled = false;
        LangToggleBtn.IsEnabled = false;
        _logs.Clear();

        StageSetup.Visibility = Visibility.Collapsed;
        StageProgress.Visibility = Visibility.Visible;
        ProgressTitleText.Text = T(
            $"正在镌刻「星图 · {InstallerEngine.VersionLabel}」",
            $"Installing AstralAtlas · {InstallerEngine.VersionLabel}");
        SetStepperStage(2);

        var options = new InstallOptions
        {
            InstallDirectory = targetPath,
            CreateDesktopShortcut = ChkDesktop.IsChecked == true,
            CreateStartMenuShortcut = ChkStartMenu.IsChecked == true,
            AssociateAtlasExtension = ChkAtlasAssoc.IsChecked == true,
            RegisterWindowsUninstall = ChkUninstallReg.IsChecked == true
        };

        var progress = new Progress<InstallProgress>(p =>
        {
            ProgressPercentText.Text = $"{p.Percent}%";
            ProgressStatusText.Text = p.StepMessage;
            double trackW = Math.Max(100, ProgressTrack.ActualWidth);
            ProgressFill.Width = trackW * (Math.Clamp(p.Percent, 0, 100) / 100.0);

            var line = string.IsNullOrWhiteSpace(p.DetailLog)
                ? $"✦ [{p.Percent,3}%] {p.StepMessage}"
                : $"✦ [{p.Percent,3}%] {p.StepMessage} — {p.DetailLog}";
            _logs.Add(line);
            LogScroller.ScrollToEnd();
        });

        try
        {
            var manifest = await InstallerEngine.InstallAsync(options, progress);
            _installedDirectory = manifest.InstallDirectory;
            await Task.Delay(320);

            InstalledLocationText.Text = manifest.InstallDirectory;
            var summaryParts = new List<string> { T("主程序（纯净无测试数据）", "Main App (Clean Install)") };
            if (!string.IsNullOrWhiteSpace(manifest.DesktopShortcutPath)) summaryParts.Add(T("桌面快捷方式", "Desktop Shortcut"));
            if (!string.IsNullOrWhiteSpace(manifest.StartMenuFolderPath)) summaryParts.Add(T("开始菜单入口", "Start Menu"));
            if (manifest.AssociatedAtlasExtension) summaryParts.Add(T(".atlas 文件关联", ".atlas Association"));
            InstalledSummaryText.Text = T("已配置：", "Configured: ") + string.Join(" · ", summaryParts);

            StageProgress.Visibility = Visibility.Collapsed;
            StageComplete.Visibility = Visibility.Visible;
            SetStepperStage(3);
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                T($"安装过程遇到问题：\n{ex.Message}", $"Installation encountered an error:\n{ex.Message}"),
                T("安装失败", "Installation Failed"), MessageBoxButton.OK, MessageBoxImage.Error);
            StageProgress.Visibility = Visibility.Collapsed;
            StageSetup.Visibility = Visibility.Visible;
            SetStepperStage(1);
        }
        finally
        {
            _isBusy = false;
            CloseBtn.IsEnabled = true;
            LangToggleBtn.IsEnabled = true;
        }
    }

    private void FinishInstall_Click(object sender, RoutedEventArgs e)
    {
        if (ChkOpenFolder.IsChecked == true && Directory.Exists(_installedDirectory))
        {
            try
            {
                Process.Start(new ProcessStartInfo("explorer.exe", _installedDirectory) { UseShellExecute = true });
            }
            catch { }
        }

        if (ChkLaunchNow.IsChecked == true)
        {
            var exePath = Path.Combine(_installedDirectory, InstallerEngine.MainExeName);
            if (File.Exists(exePath))
            {
                try
                {
                    Process.Start(new ProcessStartInfo(exePath)
                    {
                        WorkingDirectory = _installedDirectory,
                        UseShellExecute = true
                    });
                }
                catch (Exception ex)
                {
                    MessageBox.Show(this,
                        T($"无法自动启动星图：{ex.Message}", $"Could not launch AstralAtlas: {ex.Message}"),
                        T("提示", "Notice"), MessageBoxButton.OK, MessageBoxImage.Warning);
                }
            }
        }

        Close();
    }

    private async void StartUninstall_Click(object sender, RoutedEventArgs e)
    {
        if (_isBusy) return;

        bool removeData = ChkRemoveUserData.IsChecked == true;
        if (removeData)
        {
            var warn = MessageBox.Show(
                this,
                T("您勾选了「同时永久删除本地用户创作数据」，这将删除您所有原创世界观、角色档案、图片与地图且无法恢复！\n\n确定继续吗？",
                  "You checked 'Also permanently delete local user world data'. This will erase all your worlds, characters, images, and maps permanently!\n\nContinue?"),
                T("高危操作二次确认", "Confirm Permanent Deletion"),
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);
            if (warn != MessageBoxResult.Yes) return;
        }

        _isBusy = true;
        CloseBtn.IsEnabled = false;
        LangToggleBtn.IsEnabled = false;
        _logs.Clear();

        StageUninstall.Visibility = Visibility.Collapsed;
        StageProgress.Visibility = Visibility.Visible;
        ProgressTitleText.Text = T("正在安全卸载「星图 · AstralAtlas」", "Uninstalling AstralAtlas");

        var progress = new Progress<InstallProgress>(p =>
        {
            ProgressPercentText.Text = $"{p.Percent}%";
            ProgressStatusText.Text = p.StepMessage;
            double trackW = Math.Max(100, ProgressTrack.ActualWidth);
            ProgressFill.Width = trackW * (Math.Clamp(p.Percent, 0, 100) / 100.0);
            _logs.Add($"✦ [{p.Percent,3}%] {p.StepMessage}");
            LogScroller.ScrollToEnd();
        });

        try
        {
            await InstallerEngine.UninstallAsync(_uninstallTargetDir, removeData, progress);
            await Task.Delay(350);

            MessageBox.Show(
                this,
                removeData
                    ? T("星图及本地用户数据已全部卸载清除。", "AstralAtlas and local user data have been removed.")
                    : T("星图程序已成功卸载。\n您的历史世界观与 OC 创作数据已安全保留，随时重装即可继续使用！",
                        "AstralAtlas has been uninstalled.\nYour worlds and OC data remain safely preserved for future use!"),
                T("卸载完成", "Uninstall Complete"),
                MessageBoxButton.OK,
                MessageBoxImage.Information);

            InstallerEngine.ScheduleSelfCleanupIfInside(_uninstallTargetDir);
            Close();
        }
        catch (Exception ex)
        {
            MessageBox.Show(this,
                T($"卸载过程中遇到问题：\n{ex.Message}", $"Uninstall error:\n{ex.Message}"),
                T("卸载异常", "Uninstall Error"), MessageBoxButton.OK, MessageBoxImage.Error);
            StageProgress.Visibility = Visibility.Collapsed;
            StageUninstall.Visibility = Visibility.Visible;
            _isBusy = false;
            CloseBtn.IsEnabled = true;
            LangToggleBtn.IsEnabled = true;
        }
    }

    private void OpenGitHub_Click(object sender, RoutedEventArgs e)
    {
        try
        {
            Process.Start(new ProcessStartInfo(InstallerEngine.GitHubRepoUrl) { UseShellExecute = true });
        }
        catch { }
    }

    private void DragArea_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton != MouseButton.Left || e.ButtonState != MouseButtonState.Pressed)
            return;

        // Never hijack clicks or drags originating on any button or interactive control
        if (IsInsideInteractiveControl(e.OriginalSource as DependencyObject))
            return;

        try
        {
            DragMove();
        }
        catch
        {
            // Ignore InvalidOperationException if mouse button was released before move began
        }
    }

    private static bool IsInsideInteractiveControl(DependencyObject? source)
    {
        var cur = source;
        while (cur is not null)
        {
            if (cur is System.Windows.Controls.Primitives.ButtonBase ||
                cur is System.Windows.Controls.Primitives.TextBoxBase)
                return true;
            cur = VisualTreeHelper.GetParent(cur);
        }
        return false;
    }

    private void Minimize_Click(object sender, RoutedEventArgs e) => WindowState = WindowState.Minimized;

    private void Close_Click(object sender, RoutedEventArgs e)
    {
        if (!_isBusy) Close();
    }
}
