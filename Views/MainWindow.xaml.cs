using System.ComponentModel;
using System.IO;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using StarAtlas.Helpers;
using StarAtlas.Models;
using StarAtlas.Services;
using StarAtlas.ViewModels;
using StarAtlas.Views.Dialogs;

namespace StarAtlas.Views;

public partial class MainWindow : Window
{
    private readonly MainViewModel _vm;

    public MainWindow()
    {
        InitializeComponent();
        ApplyScreenAwareWindowSize();
        _vm = new MainViewModel();
        DataContext = _vm;

        ApplyUiScale(_vm.GlobalSettings.UiScale);
        SettingsPage.ReplayOnboardingRequested += () => StartOnboardingTour(isReplay: true);
        SettingsPage.UiScaleChanged += ApplyUiScale;
        Loc.LanguageChanged += OnLanguageChanged;

        _vm.PropertyChanged += Vm_PropertyChanged;
        StateChanged += (_, _) =>
        {
            UpdateWindowStateVisuals();
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => OnboardingTour.RefreshLayout());
        };
        Loaded += MainWindow_Loaded;
    }

    private void ApplyScreenAwareWindowSize()
    {
        var wa = SystemParameters.WorkArea;
        if (wa.Width > 400 && wa.Height > 300)
        {
            Width = Math.Clamp(Math.Round(wa.Width * 0.80), MinWidth, 1280);
            Height = Math.Clamp(Math.Round(wa.Height * 0.82), MinHeight, 780);
            Left = wa.Left + Math.Round((wa.Width - Width) / 2.0);
            Top = wa.Top + Math.Round((wa.Height - Height) / 2.0);
        }
    }

    private void ApplyUiScale(double scale)
    {
        scale = Math.Clamp(scale, 0.85, 1.3);
        RootUiScaleTransform.ScaleX = scale;
        RootUiScaleTransform.ScaleY = scale;
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => OnboardingTour.RefreshLayout());
    }

    private void OnLanguageChanged()
    {
        UiLocalizer.Apply(this);
        OverviewPage.RefreshView();
        CharactersPage.RefreshAll();
        GraphPage.RefreshGraph();
        LorePage.RefreshAll();
        TimelinePage.RefreshAll();
        MapsPage.RefreshAll();
        SettingsPage.RefreshAll();
        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => UiLocalizer.Apply(this));
    }

    private void MainWindow_Loaded(object sender, RoutedEventArgs e)
    {
        UpdateWindowStateVisuals();
        UiLocalizer.Apply(this);
        if (!string.IsNullOrWhiteSpace(App.PendingAtlasImportPath) && File.Exists(App.PendingAtlasImportPath))
        {
            var path = App.PendingAtlasImportPath;
            App.PendingAtlasImportPath = null;
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
            {
                DataVaultDialog.ImportAtlasFileFlow(this, _vm, path);
                TriggerOnboardingIfFirstUse();
            });
            return;
        }

        TriggerOnboardingIfFirstUse();
    }

    private void TriggerOnboardingIfFirstUse()
    {
        if (!_vm.Storage.SettingsService.Settings.HasCompletedOnboarding)
        {
            Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () => StartOnboardingTour(isReplay: false));
        }
    }

    private void StartOnboardingTour(bool isReplay)
    {
        var steps = BuildOnboardingSteps();
        OnboardingTour.Start(
            steps,
            section => _vm.ActiveSection = section,
            skipped =>
            {
                if (!_vm.Storage.SettingsService.Settings.HasCompletedOnboarding)
                {
                    _vm.Storage.SettingsService.Settings.HasCompletedOnboarding = true;
                    _vm.Storage.SettingsService.SaveSettings();
                }

                _vm.StatusMessage = Loc.Tr(skipped
                    ? "✦ 已跳过新手引导 — 随时可在左下角「⚙ 设置与关于」中重新观看"
                    : "✦ 新手引导已完成，祝你创作愉快！随时可在「⚙ 设置与关于」中重温导览");
            },
            isReplay: isReplay);
    }

    private IReadOnlyList<OnboardingStep> BuildOnboardingSteps() =>
    [
        new OnboardingStep(
            Icon: "✦",
            Title: "欢迎来到「星图 · AstralAtlas」",
            Subtitle: "专为世界观架构师与 OC 创作者打造的本地离线创作工坊",
            BulletPoints:
            [
                "在一个软件里联动管理你的「角色 OC 档案」「人物关系图谱」「世界观设定集」「编年史时间轴」与「手绘舆图工坊」。",
                "内置完整示例世界「星海遗典」，你可以先逛逛找灵感，或随时新建自己的原创世界。",
                "所有修改都会实时自动保存，无需手动担心写作中途丢失进度。"
            ],
            ProTip: "💡 如果你已经熟悉操作，可以随时点击右上角「跳过引导」或按 Esc 退出；以后可随时重新观看。",
            TargetSection: AppSection.Overview,
            TargetElementProvider: null,
            Placement: OnboardingCardPlacement.Center),

        new OnboardingStep(
            Icon: "🌌",
            Title: "多世界管理与「星图总览」",
            Subtitle: "独立管理多个原创世界观，一眼掌握创作全貌",
            BulletPoints:
            [
                "点击顶部高亮区域的「当前世界」下拉框，可随时在多个世界观之间自由切换，图片与设定互不干扰。",
                "在总览页可直接编辑世界名称、题材定位、世界观总述与创作铁律，并点击统计卡片直达对应模块。",
                "右侧提供一键「新建世界观」「导出 Markdown 设定集」与「.atlas 档案包」导入导出。"
            ],
            ProTip: "💡 按键盘 ← / → 方向键也可快速翻页，点击左下角圆点可直接跳转到任意引导步骤。",
            TargetSection: AppSection.Overview,
            TargetElementProvider: () => WorldSwitcherArea,
            Placement: OnboardingCardPlacement.BelowTarget,
            SpotlightPadding: 8),

        new OnboardingStep(
            Icon: "❖",
            Title: "角色档案与 OC 设定卡",
            Subtitle: "三标签页精细档案 + 智能裁剪 + 极清设定卡导出",
            BulletPoints:
            [
                "角色档案分为「❖ 基础档案」「📜 自由设定文档」「⚔ 技能与道具卡」三大页签，兼顾属性卡片与长篇设定写作。",
                "上传头像/立绘时会自动弹出交互式裁剪窗（3:4、1:1 等比例）；种族与国家/阵营支持下拉联动设定集词条。",
                "点击顶部导出按钮，可将角色卡导出为无限放大不模糊的真矢量 SVG，或 4x～8x 超清 PNG 图片。"
            ],
            ProTip: "💡 「基础档案」支持一键整组切换奇幻/现代属性模板；「自由设定文档」支持多章节与典籍阅读预览。",
            TargetSection: AppSection.Characters,
            TargetElementProvider: () => NavCharactersBtn,
            Placement: OnboardingCardPlacement.RightOfTarget),

        new OnboardingStep(
            Icon: "✧",
            Title: "动态人物关系图谱 & 层级树",
            Subtitle: "物理牵引星图关系网 + 势力/家族层级树双视图",
            BulletPoints:
            [
                "✧ 关系网：左键拖拽人物球会动态牵引相连星群；鼠标悬停角色或连线时自动聚焦关系，无关人物柔和半隐藏。",
                "右键拉线直连：右键按住人物球拖到目标角色球松开，即可快速建立单向箭头连线（可在右侧改为双向与自定义配色）。",
                "🏛 势力/家族层级树：顶部一键切换，适合排家族谱系与组织架构；所有节点均可自由拖拽（按住 Shift 拖整棵子树）。"
            ],
            ProTip: "💡 双击画布上的任意人物球即可直接打开 TA 的完整角色档案，画布也支持导出真矢量 SVG 与超清 PNG。",
            TargetSection: AppSection.Graph,
            TargetElementProvider: () => NavGraphBtn,
            Placement: OnboardingCardPlacement.RightOfTarget),

        new OnboardingStep(
            Icon: "◈",
            Title: "世界观设定集 / 词条库",
            Subtitle: "势力、种族、技能、道具、地理与能力体系一站归档",
            BulletPoints:
            [
                "按分类梳理整个世界的设定百科，支持为每个词条上传裁剪配图与添加自定义属性。",
                "「势力组织」「种族生灵」「技能秘术」「器物道具」内置专属结构化属性模板，可直接挂载到角色卡并双向跳转。",
                "打开任意种族或势力词条，还会自动反向展示归属于该词条的所有角色成员。"
            ],
            ProTip: "💡 在角色档案里手动输入尚未建卡的新种族或新势力时，点旁侧按钮可一键在设定集里自动建卡并关联！",
            TargetSection: AppSection.Lore,
            TargetElementProvider: () => NavLoreBtn,
            Placement: OnboardingCardPlacement.RightOfTarget),

        new OnboardingStep(
            Icon: "⟡",
            Title: "横向编年史时间轴 · IF 分支与多历法",
            Subtitle: "自由缩放编年长卷，推演平行世界线与各国纪年",
            BulletPoints:
            [
                "时间轴支持滚轮缩放、鼠标拖拽平移，以及直接横向拖拽事件卡片灵活排布时间脉络。",
                "可从任意历史事件节点分叉出平行的「IF 分支线」，用独立色轨记录假设剧情与多重结局。",
                "右上角内置「多国历法管理器」：配置各国偏移年份与纪年名称即可一键换算整条时间轴，也支持单事件手动覆写。"
            ],
            ProTip: "💡 每个编年事件都可关联参与角色与设定词条，点击事件卡中的人物标签即可快速跳转对应档案。",
            TargetSection: AppSection.Timeline,
            TargetElementProvider: () => NavTimelineBtn,
            Placement: OnboardingCardPlacement.RightOfTarget),

        new OnboardingStep(
            Icon: "🗺",
            Title: "手绘舆图工坊 · 创作与星图生态联动",
            Subtitle: "中世纪古卷手绘地图 + 设定/角色/时间线/子地图全链路打通",
            BulletPoints:
            [
                "「🎨 创作模式」支持一键生成手绘大陆、分形锯齿陆地画笔、智能随机间距山林喷涂、双岸融合河流与古卷风势力国境线绘制。",
                "「🧭 探索模式」自动开启联动星标、角色圆形星框头像与历史事件火漆印记，悬停查看典籍浮卡、点击直达档案、双击地点下钻子地图。",
                "支持双向飞跃定位：在设定集、角色档案或时间轴事件中点击「🗺 定位 →」，即可直接飞到对应舆图坐标；导出 SVG / 8K PNG 时自动隐藏所有 UI 标记。"
            ],
            ProTip: "💡 选中任意城邦、地名或轻量「✦ 地点锚点」，即可在右侧一键新建设定词条或生成下级区域详图！",
            TargetSection: AppSection.Maps,
            TargetElementProvider: () => NavMapsBtn,
            Placement: OnboardingCardPlacement.RightOfTarget),

        new OnboardingStep(
            Icon: "⚙",
            Title: Loc.Tr("设置中心、多语言与数据分离保护"),
            Subtitle: Loc.Tr("切换 5 国语言、管理全局偏好与 .atlas 归档，更新不丢数据"),
            BulletPoints:
            [
                Loc.Tr("点击左下角「⚙ 设置与关于」可实时切换 5 种语言、调整界面缩放、设置自动保存与默认导出倍率。"),
                Loc.Tr("所有世界数据已与程序彻底分离存放，后续更新新版「星图.exe」历史内容自动无损继承，并支持历史快照回滚。"),
                Loc.Tr("点击顶部「📦 归档」或进入设置的数据页可导出/导入 .atlas 档案包，随时可在设置页重新观看本导览。")
            ],
            ProTip: Loc.Tr("✦ 一切准备就绪！点击「✦ 开始创作」，开启你的星图世界吧～"),
            TargetSection: AppSection.Overview,
            TargetElementProvider: () => NavSettingsBtn,
            Placement: OnboardingCardPlacement.RightOfTarget,
            SpotlightPadding: 8)
    ];

    private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(MainViewModel.ActiveSection)) return;

        switch (_vm.ActiveSection)
        {
            case AppSection.Overview:
                OverviewPage.RefreshView();
                break;
            case AppSection.Characters:
                CharactersPage.RefreshAll();
                break;
            case AppSection.Graph:
                GraphPage.RefreshGraph();
                break;
            case AppSection.Lore:
                LorePage.RefreshAll();
                break;
            case AppSection.Timeline:
                TimelinePage.RefreshAll();
                break;
            case AppSection.Maps:
                MapsPage.RefreshAll();
                break;
            case AppSection.Settings:
                SettingsPage.RefreshAll();
                break;
        }
    }

    private void UpdateWindowStateVisuals()
    {
        if (WindowState == WindowState.Maximized)
        {
            RootWindowBorder.Margin = new Thickness(7);
            RootWindowBorder.BorderThickness = new Thickness(0);
            MaximizeIconPath.Visibility = Visibility.Collapsed;
            RestoreIconPath.Visibility = Visibility.Visible;
        }
        else
        {
            RootWindowBorder.Margin = new Thickness(0);
            RootWindowBorder.BorderThickness = new Thickness(1);
            MaximizeIconPath.Visibility = Visibility.Visible;
            RestoreIconPath.Visibility = Visibility.Collapsed;
        }
    }

    private void ReplayOnboarding_Click(object sender, RoutedEventArgs e)
        => StartOnboardingTour(isReplay: true);

    private void OpenDataVault_Click(object sender, RoutedEventArgs e)
    {
        _vm.ActiveSection = AppSection.Settings;
        SettingsPage.OpenTab("Data");
    }

    private void Window_Closing(object? sender, CancelEventArgs e)
    {
        Loc.LanguageChanged -= OnLanguageChanged;
        _vm.SaveCurrentWorld(silent: true);
    }

    private void Window_DragOver(object sender, DragEventArgs e)
    {
        if (TryGetDroppedAtlasFile(e, out _))
        {
            e.Effects = DragDropEffects.Copy;
            e.Handled = true;
        }
        else
        {
            e.Effects = DragDropEffects.None;
        }
    }

    private void Window_Drop(object sender, DragEventArgs e)
    {
        if (TryGetDroppedAtlasFile(e, out var atlasPath) && !string.IsNullOrWhiteSpace(atlasPath))
        {
            e.Handled = true;
            DataVaultDialog.ImportAtlasFileFlow(this, _vm, atlasPath);
        }
    }

    private static bool TryGetDroppedAtlasFile(DragEventArgs e, out string? atlasPath)
    {
        atlasPath = null;
        if (!e.Data.GetDataPresent(DataFormats.FileDrop)) return false;
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return false;
        atlasPath = files.FirstOrDefault(f =>
            f.EndsWith(AppVersionInfo.AtlasExtension, StringComparison.OrdinalIgnoreCase) &&
            File.Exists(f));
        return atlasPath is not null;
    }

    private void OpenQuickSearch_Click(object sender, RoutedEventArgs e)
    {
        if (QuickSearch.IsOpen) QuickSearch.Close();
        else QuickSearch.Open(_vm);
    }

    private void SaveNow_Click(object sender, RoutedEventArgs e)
        => _vm.SaveCurrentWorld(silent: false);

    private void Minimize_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState.Minimized;

    private void Maximize_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState == WindowState.Maximized ? WindowState.Normal : WindowState.Maximized;

    private void Close_Click(object sender, RoutedEventArgs e) => Close();

    private void Window_KeyDown(object sender, KeyEventArgs e)
    {
        if (OnboardingTour.HandleKeyDown(e.Key))
        {
            e.Handled = true;
            return;
        }

        if (QuickSearch.IsOpen)
        {
            if (e.Key == Key.Escape)
            {
                QuickSearch.Close();
                e.Handled = true;
            }
            return;
        }

        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            switch (e.Key)
            {
                case Key.S:
                    _vm.SaveCurrentWorld(silent: false);
                    e.Handled = true;
                    break;
                case Key.K:
                    QuickSearch.Open(_vm);
                    e.Handled = true;
                    break;
                case Key.OemComma:
                    _vm.ActiveSection = AppSection.Settings;
                    e.Handled = true;
                    break;
                case Key.D1:
                    _vm.ActiveSection = AppSection.Overview;
                    e.Handled = true;
                    break;
                case Key.D2:
                    _vm.ActiveSection = AppSection.Characters;
                    e.Handled = true;
                    break;
                case Key.D3:
                    _vm.ActiveSection = AppSection.Graph;
                    e.Handled = true;
                    break;
                case Key.D4:
                    _vm.ActiveSection = AppSection.Lore;
                    e.Handled = true;
                    break;
                case Key.D5:
                    _vm.ActiveSection = AppSection.Timeline;
                    e.Handled = true;
                    break;
                case Key.D6:
                    _vm.ActiveSection = AppSection.Maps;
                    e.Handled = true;
                    break;
            }
        }
    }
}
