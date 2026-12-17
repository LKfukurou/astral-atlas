using System.Diagnostics;
using System.Text.Json;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using Microsoft.Win32;
using StarAtlas.Helpers;
using StarAtlas.Models;
using StarAtlas.Services;
using StarAtlas.ViewModels;
using StarAtlas.Views.Dialogs;

namespace StarAtlas.Views;

public partial class MapStudioView : UserControl
{
    private enum MapTool
    {
        Select,
        Erase,
        LandBrush,
        OceanBrush,
        StampBrush,
        Label,
        River,
        Road,
        SeaRoute,
        Anchor,
        Territory
    }

    private enum SelectionKind { None, Stamp, Label, Path, Anchor, Territory, Compass, Cartouche }

    private sealed class DrawingLayerHost : FrameworkElement
    {
        public Drawing? LayerDrawing { get; set; }

        public DrawingLayerHost()
        {
            Width = ParchmentMap.LogicalWidth;
            Height = ParchmentMap.LogicalHeight;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext dc)
        {
            if (LayerDrawing is not null)
                dc.DrawDrawing(LayerDrawing);
        }
    }

    private sealed class LiveOverlayHost : FrameworkElement
    {
        public Action<DrawingContext>? DrawOverlay { get; set; }

        public LiveOverlayHost()
        {
            Width = ParchmentMap.LogicalWidth;
            Height = ParchmentMap.LogicalHeight;
            IsHitTestVisible = false;
        }

        protected override void OnRender(DrawingContext dc)
        {
            DrawOverlay?.Invoke(dc);
        }
    }

    private sealed record UndoSnapshot(string MapJson, byte[] LandField);

    private MainViewModel? _vm;
    private ParchmentMap? _currentMap;
    private byte[] _landField = new byte[ParchmentMap.DefaultGridWidth * ParchmentMap.DefaultGridHeight];
    private CachedTerrainVectors _terrain = new();

    // 6-layer independent retained rendering stack for silky 60 FPS editing & O(1) incremental spraying!
    private readonly Image _paperImage = new()
    {
        Width = ParchmentMap.LogicalWidth,
        Height = ParchmentMap.LogicalHeight,
        Stretch = Stretch.Fill,
        IsHitTestVisible = false
    };
    private readonly DrawingLayerHost _terrainLayer = new();
    private readonly DrawingLayerHost _contentLayer = new();
    private readonly DrawingLayerHost _liveStrokeLayer = new();
    private readonly DrawingGroup _liveStrokeGroup = new();
    private readonly List<double> _liveStrokeYs = new();
    private readonly DrawingLayerHost _chromeLayer = new();
    private readonly LiveOverlayHost _overlayLayer = new();
    private bool _hasPendingLiveStroke;

    // Hold-to-spray airbrush timer so holding the mouse smoothly fills empty pockets without piling up
    private readonly DispatcherTimer _holdSprayTimer = new() { Interval = TimeSpan.FromMilliseconds(80) };
    private readonly Stopwatch _lastSprayMoveWatch = new();

    // Pre-subdivided river/road polylines cached during a spray stroke for instant obstacle avoidance
    private readonly List<List<Point>> _cachedPathPolylines = new();

    private bool _suppressUpdates;
    private bool _hasFittedOnce;
    private MapTool _activeTool = MapTool.Select;
    private string _activeStampKind = "castle_citadel";
    private int _activeStampVariant;
    private string _activeStampCategory = "全部";
    private bool _brushSprayMode;
    private bool _rightPanelShowStamps = true;
    private string _activeLabelPreset = "City";
    private readonly Random _rng = new();

    // Selection & drag state
    private SelectionKind _selKind = SelectionKind.None;
    private MapStampItem? _selStamp;
    private MapLabelItem? _selLabel;
    private MapPathItem? _selPath;
    private bool _isDraggingSelection;
    private Point _dragStartWorld;
    private double _dragOrigX;
    private double _dragOrigY;
    private bool _dragMoved;

    // Pan state
    private bool _isPanning;
    private Point _panStartMouse;
    private double _panOrigX;
    private double _panOrigY;

    // Brush / spray / erase state
    private bool _isStrokeActive;
    private Point _lastBrushWorld;
    private double _sprayDistCarry;
    private readonly Stopwatch _landRefreshWatch = new();
    private Point? _hoverWorld;

    // Active path drawing state
    private readonly List<MapPoint> _draftPathPoints = new();

    // Undo / Redo stacks
    private readonly Stack<UndoSnapshot> _undoStack = new();
    private readonly Stack<UndoSnapshot> _redoStack = new();
    private const int MaxUndoSteps = 35;

    private static readonly (string Key, string Label, double FontSize, double Spacing, bool Bold, bool Italic)[] LabelPresets =
    [
        ("Continent", "大陆大字", 26, 8.5, true,  false),
        ("Ocean",     "海域斜体", 20, 7.0, false, true),
        ("Region",    "疆域省区", 18, 4.5, true,  false),
        ("Mountain",  "山川林地", 15, 3.5, false, true),
        ("City",      "城邦小标", 13.5, 1.5, true, false),
    ];

    public MapStudioView()
    {
        InitializeComponent();

        _overlayLayer.DrawOverlay = DrawInteractiveOverlay;
        _liveStrokeLayer.LayerDrawing = _liveStrokeGroup;

        RenderOptions.SetBitmapScalingMode(_paperImage, BitmapScalingMode.Linear);
        RenderOptions.SetBitmapScalingMode(_contentLayer, BitmapScalingMode.HighQuality);
        RenderOptions.SetBitmapScalingMode(_liveStrokeLayer, BitmapScalingMode.HighQuality);
        RenderOptions.SetBitmapScalingMode(_chromeLayer, BitmapScalingMode.HighQuality);
        RenderOptions.SetBitmapScalingMode(_overlayLayer, BitmapScalingMode.HighQuality);

        MapSheetHost.Children.Add(_paperImage);
        MapSheetHost.Children.Add(_terrainLayer);
        MapSheetHost.Children.Add(_contentLayer);
        MapSheetHost.Children.Add(_liveStrokeLayer);
        MapSheetHost.Children.Add(_chromeLayer);
        MapSheetHost.Children.Add(_overlayLayer);

        InitStaticControls();
        _holdSprayTimer.Tick += HoldSprayTimer_Tick;
        Unloaded += (_, _) => _holdSprayTimer.Stop();
        DataContextChanged += (_, _) => BindViewModel();
        Loaded += (_, _) =>
        {
            if (!_hasFittedOnce && ViewportHost.ActualWidth > 60)
            {
                _hasFittedOnce = true;
                FitToView();
            }
        };
    }

    private void InitStaticControls()
    {
        RebuildLocalizedStaticControls();
        StylePackCombo.ItemsSource = MapStylePack.AllStyles;
        StylePackCombo.SelectedIndex = 0;

        RenderOptions.SetBitmapScalingMode(ActiveBrushPreviewImg, BitmapScalingMode.HighQuality);
        InitEcosystemFeatures();
        UpdateToolButtonStyles();
    }

    private void RebuildLocalizedStaticControls()
    {
        var prevTpl = TemplateCombo.SelectedValue as string ?? "Continent";
        TemplateCombo.ItemsSource = new List<SelectOption>
        {
            new("Continent",      Loc.Tr("中央主大陆")),
            new("TwinContinents", Loc.Tr("双洲海峡")),
            new("Archipelago",    Loc.Tr("群岛海域")),
            new("FjordPeninsula", Loc.Tr("峡湾古陆")),
        };
        TemplateCombo.SelectedValue = prevTpl;

        var defaultDensity = _vm?.GlobalSettings.DefaultMapBiomeDensity ?? "Classic";
        var prevDensity = BiomeDensityCombo.SelectedValue as string ?? defaultDensity;
        BiomeDensityCombo.ItemsSource = new List<SelectOption>
        {
            new("Sparse",  Loc.Tr("简约底图")),
            new("Classic", Loc.Tr("经典丰满")),
            new("Epic",    Loc.Tr("史诗密林")),
        };
        BiomeDensityCombo.SelectedValue = prevDensity;

        BuildStampPickerChips();
        UpdateActiveBrushSummary();
        UpdateBrushModeUi();
        BuildLabelPresetChips();
    }

    private static readonly string[] StampUiGroups = ["全部", "山脉", "森林", "地貌", "城邦", "奇幻", "海域"];

    private void BuildStampPickerChips()
    {
        StampCategoryTabs.Children.Clear();
        foreach (var grp in StampUiGroups)
        {
            var tab = new Button
            {
                Content = Loc.Tr(grp),
                Tag = grp,
                Padding = new Thickness(9, 4, 9, 4),
                Margin = new Thickness(0, 0, 5, 5),
                FontSize = 11.2,
                Style = (Style)FindResource(grp == _activeStampCategory ? "GoldPrimaryButtonStyle" : "GhostButtonStyle")
            };
            tab.Click += (_, _) =>
            {
                _activeStampCategory = grp;
                foreach (var b in StampCategoryTabs.Children.OfType<Button>())
                    b.Style = (Style)FindResource(Equals(b.Tag, _activeStampCategory) ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
                PopulateStampThumbGrid();
                StampThumbScroll.ScrollToTop();
            };
            StampCategoryTabs.Children.Add(tab);
        }
        PopulateStampThumbGrid();
    }

    private void PopulateStampThumbGrid()
    {
        StampThumbGrid.Children.Clear();
        var items = (_activeStampCategory == "全部"
            ? ParchmentStampSprites.AllPlaceableSprites
            : ParchmentStampSprites.AllPlaceableSprites.Where(s => s.UiGroup == _activeStampCategory)).ToList();

        StampCountBadgeText.Text = Loc.F("{0} · {1} 枚", Loc.Tr(_activeStampCategory), items.Count);

        var parchmentBg = new SolidColorBrush(Color.FromRgb(231, 213, 181));
        var normalBorder = new SolidColorBrush(Color.FromRgb(58, 76, 118));
        var hoverBorder = new SolidColorBrush(Color.FromRgb(186, 154, 92));
        var activeBorder = new SolidColorBrush(Color.FromRgb(234, 193, 108));
        var inkBrush = new SolidColorBrush(Color.FromRgb(43, 30, 20));
        var subInkBrush = new SolidColorBrush(Color.FromRgb(108, 82, 54));

        foreach (var sp in items)
        {
            bool isSelected = sp.Kind == _activeStampKind && sp.Variant == _activeStampVariant;
            bool isSprayable = ParchmentStampArt.GetInfo(sp.Kind).IsBrushable;

            var card = new Border
            {
                Background = parchmentBg,
                BorderBrush = isSelected ? activeBorder : normalBorder,
                BorderThickness = new Thickness(isSelected ? 2.4 : 1.0),
                CornerRadius = new CornerRadius(8),
                Margin = new Thickness(3.5, 0, 3.5, 8),
                Padding = new Thickness(6, 7, 6, 6),
                Cursor = Cursors.Hand,
                Tag = sp,
                ToolTip = Loc.F("{0}（{1}）· 点击选中此印章", Loc.Tr(sp.DisplayName), Loc.Tr(sp.UiGroup))
            };

            var stack = new StackPanel();
            var bmp = ParchmentStampSprites.GetBitmap(sp.SpriteKey);
            var img = new Image
            {
                Source = bmp,
                Height = 56,
                Stretch = Stretch.Uniform,
                HorizontalAlignment = HorizontalAlignment.Center
            };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            stack.Children.Add(img);

            stack.Children.Add(new TextBlock
            {
                Text = Loc.Tr(sp.DisplayName),
                FontSize = 11,
                FontWeight = isSelected ? FontWeights.Bold : FontWeights.SemiBold,
                Foreground = inkBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 4, 0, 0)
            });

            if (_activeStampCategory == "全部")
            {
                stack.Children.Add(new TextBlock
                {
                    Text = isSprayable ? Loc.F("{0} · 支持喷涂", Loc.Tr(sp.UiGroup)) : Loc.Tr(sp.UiGroup),
                    FontSize = 9.5,
                    Foreground = subInkBrush,
                    HorizontalAlignment = HorizontalAlignment.Center,
                    Margin = new Thickness(0, 1, 0, 0)
                });
            }

            card.Child = stack;
            card.MouseEnter += (_, _) =>
            {
                if (!isSelected) card.BorderBrush = hoverBorder;
            };
            card.MouseLeave += (_, _) =>
            {
                if (!isSelected) card.BorderBrush = normalBorder;
            };
            card.MouseLeftButtonUp += (_, _) =>
            {
                bool prevBrushable = ParchmentStampArt.GetInfo(_activeStampKind).IsBrushable;
                _activeStampKind = sp.Kind;
                _activeStampVariant = sp.Variant;
                bool nextBrushable = ParchmentStampArt.GetInfo(sp.Kind).IsBrushable;

                if (prevBrushable != nextBrushable)
                    _brushSprayMode = nextBrushable;

                SprayLandOnlyCheck.IsChecked = sp.UiGroup != "海域";

                UpdateActiveBrushSummary();
                UpdateBrushModeUi();
                RefreshStampPickerHighlight();
                UpdateToolButtonStyles();
                InvalidateOverlay();
            };

            StampThumbGrid.Children.Add(card);
        }
    }

    private void RefreshStampPickerHighlight() => PopulateStampThumbGrid();

    private void UpdateActiveBrushSummary()
    {
        var sp = ParchmentStampSprites.ResolveSprite(_activeStampKind, _activeStampVariant);
        ActiveBrushPreviewImg.Source = ParchmentStampSprites.GetBitmap(sp.SpriteKey);
        ActiveBrushNameText.Text = sp.DisplayName;
        ActiveBrushGroupText.Text = $"{sp.UiGroup} · {(_brushSprayMode ? "成片喷涂" : "单体点放")}";
    }

    private void UpdateBrushModeUi()
    {
        BrushModeSingleBtn.Style = (Style)FindResource(!_brushSprayMode ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        BrushModeSprayBtn.Style = (Style)FindResource(_brushSprayMode ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        SingleModeOptionsPanel.Visibility = _brushSprayMode ? Visibility.Collapsed : Visibility.Visible;
        SprayModeOptionsPanel.Visibility = _brushSprayMode ? Visibility.Visible : Visibility.Collapsed;
    }

    private void BrushModeSingle_Click(object sender, RoutedEventArgs e)
    {
        _brushSprayMode = false;
        UpdateBrushModeUi();
        UpdateActiveBrushSummary();
        UpdateToolButtonStyles();
        InvalidateOverlay();
    }

    private void BrushModeSpray_Click(object sender, RoutedEventArgs e)
    {
        _brushSprayMode = true;
        UpdateBrushModeUi();
        UpdateActiveBrushSummary();
        UpdateToolButtonStyles();
        InvalidateOverlay();
    }

    private void RightTabStamps_Click(object sender, RoutedEventArgs e)
    {
        _rightPanelShowStamps = true;
        UpdateRightPanelMode();
    }

    private void RightTabInspector_Click(object sender, RoutedEventArgs e)
    {
        _rightPanelShowStamps = false;
        UpdateRightPanelMode();
    }

    private void UpdateRightPanelMode()
    {
        bool isBrush = _activeTool == MapTool.StampBrush;
        RightPanelModeBar.Visibility = isBrush ? Visibility.Visible : Visibility.Collapsed;
        bool showStamps = isBrush && _rightPanelShowStamps;
        RightStampLibraryPanel.Visibility = showStamps ? Visibility.Visible : Visibility.Collapsed;
        RightInspectorScroll.Visibility = showStamps ? Visibility.Collapsed : Visibility.Visible;

        if (isBrush)
        {
            RightTabStampsBtn.Style = (Style)FindResource(_rightPanelShowStamps ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
            RightTabInspectorBtn.Style = (Style)FindResource(!_rightPanelShowStamps ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        }
    }

    private void BuildLabelPresetChips()
    {
        LabelPresetChips.Children.Clear();
        SelLabelPresetChips.Children.Clear();

        foreach (var p in LabelPresets)
        {
            var btn1 = new Button
            {
                Content = Loc.Tr(p.Label),
                Tag = p.Key,
                Padding = new Thickness(8, 3, 8, 3),
                Margin = new Thickness(0, 0, 5, 5),
                FontSize = 11,
                Style = (Style)FindResource(p.Key == _activeLabelPreset ? "GoldPrimaryButtonStyle" : "GhostButtonStyle")
            };
            btn1.Click += (_, _) =>
            {
                _activeLabelPreset = p.Key;
                foreach (var c in LabelPresetChips.Children.OfType<Button>())
                    c.Style = (Style)FindResource(Equals(c.Tag, _activeLabelPreset) ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
            };
            LabelPresetChips.Children.Add(btn1);

            var btn2 = new Button
            {
                Content = Loc.Tr(p.Label),
                Tag = p.Key,
                Padding = new Thickness(7, 2.5, 7, 2.5),
                Margin = new Thickness(0, 0, 4, 4),
                FontSize = 10.8,
                Style = (Style)FindResource("GhostButtonStyle")
            };
            btn2.Click += (_, _) =>
            {
                if (_selLabel is null) return;
                PushUndoState();
                _selLabel.Preset = p.Key;
                _selLabel.FontSize = p.FontSize;
                _selLabel.LetterSpacing = p.Spacing;
                _selLabel.IsBold = p.Bold;
                _selLabel.IsItalic = p.Italic;
                RefreshSelectionInspector();
                RebuildChromeLayer();
                InvalidateOverlay();
                _vm?.MarkDirty();
            };
            SelLabelPresetChips.Children.Add(btn2);
        }
    }

    private void BindViewModel()
    {
        if (_vm is not null)
        {
            _vm.WorldChanged -= RefreshAll;
            _vm.MapFocusRequested -= OnMapFocusRequested;
        }

        _vm = DataContext as MainViewModel;
        if (_vm is not null)
        {
            _vm.WorldChanged += RefreshAll;
            _vm.MapFocusRequested += OnMapFocusRequested;
            PathMeanderCheck.IsChecked = _vm.GlobalSettings.DefaultMapNaturalMeander;
            RefreshAll();
        }
    }

    public void RefreshAll()
    {
        if (_vm?.CurrentWorld is null) return;
        RebuildLocalizedStaticControls();

        var maps = _vm.CurrentWorld.Maps;
        if (maps.Count == 0)
        {
            var fresh = CreateInitialParchmentMap(_vm.CurrentWorld.Name);
            maps.Add(fresh);
            _vm.SaveCurrentWorld(silent: true);
        }

        _suppressUpdates = true;
        MapSelectorCombo.ItemsSource = null;
        MapSelectorCombo.ItemsSource = maps;

        var target = _vm.SelectedMap is not null && maps.Contains(_vm.SelectedMap)
            ? _vm.SelectedMap
            : maps[0];

        MapSelectorCombo.SelectedItem = target;
        _suppressUpdates = false;

        LoadMapIntoCanvas(target);
    }

    public static ParchmentMap CreateInitialParchmentMap(string worldName)
    {
        var map = new ParchmentMap
        {
            Name = $"{worldName} · 古卷全图",
            StyleId = MapStylePack.MedievalParchmentInk.Id,
            CartoucheTitle = $"{worldName}全图",
            CartoucheSubtitle = "MEDIEVAL CHRONICLE ATLAS",
            Seed = 20261215
        };
        ParchmentMapEngine.GenerateFantasyMap(map, "Continent", map.Seed, populateFeatures: true);
        return map;
    }

    private void LoadMapIntoCanvas(ParchmentMap map)
    {
        _currentMap = map;
        if (_vm is not null) _vm.SelectedMap = map;

        _undoStack.Clear();
        _redoStack.Clear();
        UpdateUndoRedoButtons();
        ClearSelection();
        _draftPathPoints.Clear();
        _draftTerritoryPoints.Clear();
        HideHoverPopover();

        _landField = map.DecodeLandField();
        _terrain = ParchmentMapEngine.ExtractTerrainVectors(map, _landField);

        SyncRightPanelFromMap();
        RefreshBreadcrumbs();
        RefreshEventEraFilterOptions();
        UpdateModeAndLayerButtons();
        RefreshExploreDirectory();
        RebuildPaperBitmap();
        RebuildVectorScene();

        if (ViewportHost.ActualWidth > 60)
        {
            _hasFittedOnce = true;
            FitToView();
        }
    }

    private void SyncRightPanelFromMap()
    {
        if (_currentMap is null) return;
        _suppressUpdates = true;
        TemplateCombo.SelectedValue = _currentMap.ContinentTemplate;
        BiomeDensityCombo.SelectedValue = string.IsNullOrWhiteSpace(_currentMap.BiomeDensity) ? "Classic" : _currentMap.BiomeDensity;
        StylePackCombo.SelectedValue = _currentMap.StyleId;
        CartoucheTitleBox.Text = _currentMap.CartoucheTitle;
        CartoucheSubtitleBox.Text = _currentMap.CartoucheSubtitle;

        ChkBorderFrame.IsChecked = _currentMap.ShowBorderFrame;
        ChkPaperCreases.IsChecked = _currentMap.ShowPaperCreases;
        ChkSeaRipples.IsChecked = _currentMap.ShowSeaRipples;
        ChkCompassRose.IsChecked = _currentMap.ShowCompassRose;
        ChkRhumbLines.IsChecked = _currentMap.ShowRhumbLines;
        ChkScrollCartouche.IsChecked = _currentMap.ShowScrollCartouche;
        ChkTerritories.IsChecked = _currentMap.ShowTerritories;
        _suppressUpdates = false;
    }

    private void InvalidateOverlay() => _overlayLayer.InvalidateVisual();

    private void RebuildPaperBitmap()
    {
        if (_currentMap is null) return;
        var style = MapStylePack.Resolve(_currentMap.StyleId);
        _paperImage.Source = ParchmentMapEngine.GenerateParchmentPaperBitmap(
            (int)ParchmentMap.LogicalWidth,
            (int)ParchmentMap.LogicalHeight,
            _currentMap.Seed,
            _currentMap.ShowPaperCreases,
            style);
    }

    private void RebuildTerrainLayer()
    {
        if (_currentMap is null) return;
        var style = MapStylePack.Resolve(_currentMap.StyleId);
        var dg = new DrawingGroup();
        using (var dc = dg.Open())
        {
            var r = new WpfMapVectorRenderer(dc, pixelsPerDip: 1.5, usePreviewSprites: true);
            ParchmentMapEngine.RenderTerrainBackdropLayer(r, _currentMap, _terrain, style, drawPaperBackdropForSvg: false);
        }
        dg.Freeze();
        _terrainLayer.LayerDrawing = dg;
        _terrainLayer.InvalidateVisual();
    }

    private void RebuildContentLayer()
    {
        if (_currentMap is null) return;
        _liveStrokeGroup.Children.Clear();
        _liveStrokeYs.Clear();
        _hasPendingLiveStroke = false;
        _liveStrokeLayer.InvalidateVisual();

        var style = MapStylePack.Resolve(_currentMap.StyleId);
        var dg = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(dg, BitmapScalingMode.HighQuality);
        using (var dc = dg.Open())
        {
            var r = new WpfMapVectorRenderer(dc, pixelsPerDip: 1.5, usePreviewSprites: false);
            ParchmentMapEngine.RenderContentLayer(r, _currentMap, style, _terrain);
        }
        dg.Freeze();
        _contentLayer.LayerDrawing = dg;
        _contentLayer.InvalidateVisual();
    }

    private void RebuildChromeLayer()
    {
        if (_currentMap is null) return;
        var style = MapStylePack.Resolve(_currentMap.StyleId);
        var dg = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(dg, BitmapScalingMode.HighQuality);
        using (var dc = dg.Open())
        {
            var r = new WpfMapVectorRenderer(dc, pixelsPerDip: 1.5, usePreviewSprites: false);
            ParchmentMapEngine.RenderChromeLayer(r, _currentMap, style);
        }
        dg.Freeze();
        _chromeLayer.LayerDrawing = dg;
        _chromeLayer.InvalidateVisual();
    }

    /// <summary>Rebuilds all 3 vector layers (used on map load, undo/redo, continent generation, style switch).</summary>
    private void RebuildVectorScene()
    {
        RebuildTerrainLayer();
        RebuildContentLayer();
        RebuildChromeLayer();
        _overlayLayer.InvalidateVisual();
    }

    /// <summary>
    /// O(log N) Y-sorted incremental append of a newly sprayed stamp during active drag/hold (~0.02ms!).
    /// Keeps real-time 2.5D foreground occlusion accurate even mid-stroke!
    /// </summary>
    private void AppendLiveStrokeStamp(MapStampItem stamp)
    {
        if (_currentMap is null) return;
        var style = MapStylePack.Resolve(_currentMap.StyleId);
        var mini = new DrawingGroup();
        RenderOptions.SetBitmapScalingMode(mini, BitmapScalingMode.HighQuality);
        using (var dc = mini.Open())
        {
            var r = new WpfMapVectorRenderer(dc, pixelsPerDip: 1.5, usePreviewSprites: false);
            if (_currentMap.ShowBorderFrame)
                r.PushClipRect(31.5, 31.5, ParchmentMap.LogicalWidth - 63.0, ParchmentMap.LogicalHeight - 63.0);
            ParchmentStampArt.DrawStamp(r, stamp, style);
            if (_currentMap.ShowBorderFrame)
                r.PopClip();
        }
        mini.Freeze();

        // Binary-insert by Y so front mountains/trees cleanly occlude back ones live during spraying!
        int idx = _liveStrokeYs.BinarySearch(stamp.Y);
        if (idx < 0) idx = ~idx;
        _liveStrokeYs.Insert(idx, stamp.Y);
        _liveStrokeGroup.Children.Insert(idx, mini);
        _hasPendingLiveStroke = true;
        _liveStrokeLayer.InvalidateVisual();
    }

    // ==================== INTERACTIVE OVERLAY (Selection ring, brush cursor, draft curve) ====================
    private void DrawInteractiveOverlay(DrawingContext dc)
    {
        if (_currentMap is null) return;

        var goldPen = new Pen(new SolidColorBrush(Color.FromRgb(217, 155, 58)), 2.2)
        {
            DashStyle = new DashStyle([5, 3], 0)
        };
        var darkPen = new Pen(new SolidColorBrush(Color.FromArgb(180, 43, 30, 20)), 1.5);

        // 1. Selected item highlight halo (ONLY visible in Select tool mode — never lingers while drawing!)
        if (_activeTool == MapTool.Select || _isExploreMode)
        switch (_selKind)
        {
            case SelectionKind.Stamp when _selStamp is not null:
                double r = ParchmentStampArt.GetInfo(_selStamp.Kind).HitRadius * _selStamp.Scale + 8;
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(30, 217, 165, 66)), goldPen, new Point(_selStamp.X, _selStamp.Y), r, r);
                break;
            case SelectionKind.Label when _selLabel is not null:
                double lw = Math.Max(48, _selLabel.Text.Length * (_selLabel.FontSize + _selLabel.LetterSpacing) * 0.62);
                double lh = _selLabel.FontSize * 1.55;
                dc.PushTransform(new RotateTransform(_selLabel.Rotation, _selLabel.X, _selLabel.Y));
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(30, 217, 165, 66)), goldPen,
                    new Rect(_selLabel.X - lw * 0.5 - 8, _selLabel.Y - lh * 0.5 - 4, lw + 16, lh + 8), 6, 6);
                dc.Pop();
                break;
            case SelectionKind.Path when _selPath is not null && _selPath.Points.Count >= 2:
                var pts = ParchmentMapEngine.BuildRenderPathPoints(_selPath, _currentMap.Seed + 97);
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(pts[0], false, false);
                    for (int i = 1; i < pts.Count; i++) ctx.LineTo(pts[i], true, true);
                }
                dc.DrawGeometry(null, goldPen, g);
                foreach (var pt in _selPath.Points)
                    dc.DrawEllipse(Brushes.Gold, darkPen, new Point(pt.X, pt.Y), 4.5, 4.5);
                break;
            case SelectionKind.Compass:
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(28, 217, 165, 66)), goldPen,
                    new Point(_currentMap.CompassX, _currentMap.CompassY), 64 * _currentMap.CompassScale, 64 * _currentMap.CompassScale);
                break;
            case SelectionKind.Cartouche:
                double cw = 175 * _currentMap.CartoucheScale;
                double ch = 55 * _currentMap.CartoucheScale;
                dc.DrawRoundedRectangle(new SolidColorBrush(Color.FromArgb(28, 217, 165, 66)), goldPen,
                    new Rect(_currentMap.CartoucheX - cw, _currentMap.CartoucheY - ch, cw * 2, ch * 2), 10, 10);
                break;
        }

        // 1b. Ecosystem Overlays (Anchors, Link Stars, Character Avatar Medallions, Event Wax Seals, Draft Territories, Focus Pulse)
        DrawEcosystemOverlay(dc);

        // 2. Active draft path preview (River / Road / SeaRoute) — shows live natural meandering curve!
        if (_draftPathPoints.Count > 0)
        {
            var draftPts = _draftPathPoints.Select(p => new MapPoint(p.X, p.Y)).ToList();
            if (_hoverWorld.HasValue) draftPts.Add(new MapPoint(_hoverWorld.Value.X, _hoverWorld.Value.Y));

            var previewPath = new MapPathItem
            {
                Kind = _activeTool == MapTool.Road ? "road" : (_activeTool == MapTool.SeaRoute ? "sea_route" : "river"),
                NaturalMeander = PathMeanderCheck.IsChecked == true,
                Points = draftPts
            };
            var preview = draftPts.Count >= 2
                ? ParchmentMapEngine.BuildRenderPathPoints(previewPath, _currentMap.Seed + (_currentMap.Paths.Count + 1) * 97)
                : draftPts.Select(p => new Point(p.X, p.Y)).ToList();

            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(preview[0], false, false);
                for (int i = 1; i < preview.Count; i++) ctx.LineTo(preview[i], true, true);
            }
            var draftPen = new Pen(new SolidColorBrush(Color.FromArgb(210, 58, 40, 26)), _activeTool == MapTool.River ? 1.8 : 1.1)
            {
                DashStyle = _activeTool == MapTool.River ? DashStyles.Solid : new DashStyle([2.5, 2.5], 0),
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round
            };
            dc.DrawGeometry(null, draftPen, g);
            foreach (var p in _draftPathPoints)
                dc.DrawEllipse(Brushes.Gold, darkPen, new Point(p.X, p.Y), 3.6, 3.6);
        }

        // 3. Live brush circle or translucent ghost stamp preview under cursor
        if (_hoverWorld.HasValue && !_isPanning)
        {
            var hp = _hoverWorld.Value;
            if (_activeTool is MapTool.LandBrush or MapTool.OceanBrush)
            {
                double rad = LandRadiusSlider.Value;
                var col = _activeTool == MapTool.LandBrush ? Color.FromArgb(190, 92, 62, 28) : Color.FromArgb(190, 56, 118, 152);
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(26, col.R, col.G, col.B)),
                    new Pen(new SolidColorBrush(col), 1.8) { DashStyle = new DashStyle([4, 3], 0) }, hp, rad, rad);
            }
            else if (_activeTool == MapTool.Erase)
            {
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(28, 220, 75, 85)),
                    new Pen(new SolidColorBrush(Color.FromArgb(200, 220, 75, 85)), 1.6), hp, 28, 28);
            }
            else if (_activeTool == MapTool.StampBrush)
            {
                if (_brushSprayMode)
                {
                    double rad = SprayRadiusSlider.Value;
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(20, 75, 55, 37)),
                        new Pen(new SolidColorBrush(Color.FromArgb(180, 75, 55, 37)), 1.5) { DashStyle = new DashStyle([4, 3], 0) },
                        hp, rad, rad);

                    dc.PushOpacity(0.42);
                    var ghost = new MapStampItem
                    {
                        Kind = _activeStampKind,
                        Variant = _activeStampVariant,
                        X = hp.X,
                        Y = hp.Y,
                        Scale = StampScaleSlider.Value,
                        FlipX = false
                    };
                    var r = new WpfMapVectorRenderer(dc, 1.5, usePreviewSprites: true);
                    ParchmentStampArt.DrawStamp(r, ghost, MapStylePack.Resolve(_currentMap.StyleId));
                    dc.Pop();
                }
                else
                {
                    dc.PushOpacity(0.66);
                    var ghost = new MapStampItem
                    {
                        Kind = _activeStampKind,
                        Variant = _activeStampVariant,
                        X = hp.X,
                        Y = hp.Y,
                        Scale = StampScaleSlider.Value,
                        FlipX = StampFlipCheck.IsChecked == true
                    };
                    var r = new WpfMapVectorRenderer(dc, 1.5, usePreviewSprites: true);
                    ParchmentStampArt.DrawStamp(r, ghost, MapStylePack.Resolve(_currentMap.StyleId));
                    dc.Pop();
                }
            }
        }
    }

    // ==================== UNDO / REDO ====================
    private void PushUndoState()
    {
        if (_currentMap is null) return;
        _currentMap.EncodeLandField(_landField);
        var snap = new UndoSnapshot(JsonSerializer.Serialize(_currentMap), (byte[])_landField.Clone());
        _undoStack.Push(snap);
        if (_undoStack.Count > MaxUndoSteps)
        {
            var keep = _undoStack.Take(MaxUndoSteps).Reverse().ToList();
            _undoStack.Clear();
            foreach (var s in keep) _undoStack.Push(s);
        }
        _redoStack.Clear();
        UpdateUndoRedoButtons();
    }

    private void ApplySnapshot(UndoSnapshot snap)
    {
        if (_currentMap is null) return;
        var restored = JsonSerializer.Deserialize<ParchmentMap>(snap.MapJson);
        if (restored is null) return;

        _currentMap.Seed = restored.Seed;
        _currentMap.StyleId = restored.StyleId;
        _currentMap.ContinentTemplate = restored.ContinentTemplate;
        _currentMap.BiomeDensity = restored.BiomeDensity;
        _currentMap.ShowBorderFrame = restored.ShowBorderFrame;
        _currentMap.ShowPaperCreases = restored.ShowPaperCreases;
        _currentMap.ShowCompassRose = restored.ShowCompassRose;
        _currentMap.ShowRhumbLines = restored.ShowRhumbLines;
        _currentMap.ShowScrollCartouche = restored.ShowScrollCartouche;
        _currentMap.ShowSeaRipples = restored.ShowSeaRipples;
        _currentMap.ShowTerritories = restored.ShowTerritories;
        _currentMap.ParentMapId = restored.ParentMapId;
        _currentMap.CartoucheTitle = restored.CartoucheTitle;
        _currentMap.CartoucheSubtitle = restored.CartoucheSubtitle;
        _currentMap.CartoucheX = restored.CartoucheX;
        _currentMap.CartoucheY = restored.CartoucheY;
        _currentMap.CartoucheScale = restored.CartoucheScale;
        _currentMap.CompassX = restored.CompassX;
        _currentMap.CompassY = restored.CompassY;
        _currentMap.CompassScale = restored.CompassScale;
        _currentMap.CompassVariant = restored.CompassVariant;

        _currentMap.Stamps.Clear();
        foreach (var s in restored.Stamps) _currentMap.Stamps.Add(s);
        _currentMap.Paths.Clear();
        foreach (var p in restored.Paths) _currentMap.Paths.Add(p);
        _currentMap.Labels.Clear();
        foreach (var l in restored.Labels) _currentMap.Labels.Add(l);
        _currentMap.Anchors.Clear();
        if (restored.Anchors is not null)
            foreach (var a in restored.Anchors) _currentMap.Anchors.Add(a);
        _currentMap.Territories.Clear();
        if (restored.Territories is not null)
            foreach (var t in restored.Territories) _currentMap.Territories.Add(t);
        _currentMap.Lakes.Clear();
        if (restored.Lakes is not null)
            foreach (var lk in restored.Lakes) _currentMap.Lakes.Add(lk);
        _currentMap.Bridges.Clear();
        if (restored.Bridges is not null)
            foreach (var br in restored.Bridges) _currentMap.Bridges.Add(br);

        _landField = (byte[])snap.LandField.Clone();
        _currentMap.EncodeLandField(_landField);
        _terrain = ParchmentMapEngine.ExtractTerrainVectors(_currentMap, _landField);

        ClearSelection();
        SyncRightPanelFromMap();
        RebuildPaperBitmap();
        RebuildVectorScene();
        _vm?.MarkDirty();
    }

    private void Undo_Click(object sender, RoutedEventArgs e)
    {
        if (_undoStack.Count == 0 || _currentMap is null) return;
        _currentMap.EncodeLandField(_landField);
        _redoStack.Push(new UndoSnapshot(JsonSerializer.Serialize(_currentMap), (byte[])_landField.Clone()));
        ApplySnapshot(_undoStack.Pop());
        UpdateUndoRedoButtons();
    }

    private void Redo_Click(object sender, RoutedEventArgs e)
    {
        if (_redoStack.Count == 0 || _currentMap is null) return;
        _currentMap.EncodeLandField(_landField);
        _undoStack.Push(new UndoSnapshot(JsonSerializer.Serialize(_currentMap), (byte[])_landField.Clone()));
        ApplySnapshot(_redoStack.Pop());
        UpdateUndoRedoButtons();
    }

    private void UpdateUndoRedoButtons()
    {
        UndoBtn.IsEnabled = _undoStack.Count > 0;
        RedoBtn.IsEnabled = _redoStack.Count > 0;
    }

    // ==================== TOOL SELECTION ====================
    private void ToolBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is not Button btn || btn.Tag is not string tag) return;
        if (!Enum.TryParse<MapTool>(tag, out var next)) return;

        // Finish any active draft path or territory before switching away
        if (_draftPathPoints.Count >= 2 && next != _activeTool)
            CommitDraftPath();
        else
            _draftPathPoints.Clear();

        if (_draftTerritoryPoints.Count >= 2 && next != _activeTool)
            CommitDraftTerritory();
        else
            _draftTerritoryPoints.Clear();

        _activeTool = next;
        if (_activeTool != MapTool.Select)
            ClearSelection();
        if (_activeTool == MapTool.StampBrush)
            _rightPanelShowStamps = true;

        if (_activeTool == MapTool.River) { PathWidthSlider.Value = 2.8; PathTaperCheck.Visibility = Visibility.Visible; PathMeanderCheck.Visibility = Visibility.Visible; PathToolHeader.Text = "手绘河流设置"; }
        else if (_activeTool == MapTool.Road) { PathWidthSlider.Value = 1.3; PathTaperCheck.Visibility = Visibility.Collapsed; PathMeanderCheck.Visibility = Visibility.Visible; PathToolHeader.Text = "虚线商道设置"; }
        else if (_activeTool == MapTool.SeaRoute) { PathWidthSlider.Value = 1.4; PathTaperCheck.Visibility = Visibility.Collapsed; PathMeanderCheck.Visibility = Visibility.Collapsed; PathToolHeader.Text = "航海航线设置"; }

        UpdateToolButtonStyles();
        InvalidateOverlay();
    }

    private IEnumerable<Button> GetAllToolButtons()
    {
        foreach (var b in ToolButtonsGridTop.Children.OfType<Button>()) yield return b;
        yield return ToolStampBrushBtn;
        foreach (var b in ToolButtonsGridBottom.Children.OfType<Button>()) yield return b;
    }

    private void UpdateToolButtonStyles()
    {
        foreach (var btn in GetAllToolButtons())
        {
            bool active = string.Equals(btn.Tag as string, _activeTool.ToString(), StringComparison.Ordinal);
            btn.Style = (Style)FindResource(active ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        }

        LandBrushPanel.Visibility = _activeTool is MapTool.LandBrush or MapTool.OceanBrush ? Visibility.Visible : Visibility.Collapsed;
        StampBrushPanel.Visibility = _activeTool == MapTool.StampBrush ? Visibility.Visible : Visibility.Collapsed;
        PathToolPanel.Visibility = _activeTool is MapTool.River or MapTool.Road or MapTool.SeaRoute ? Visibility.Visible : Visibility.Collapsed;
        LabelToolPanel.Visibility = _activeTool == MapTool.Label ? Visibility.Visible : Visibility.Collapsed;
        AnchorToolPanel.Visibility = _activeTool == MapTool.Anchor ? Visibility.Visible : Visibility.Collapsed;
        TerritoryToolPanel.Visibility = _activeTool == MapTool.Territory ? Visibility.Visible : Visibility.Collapsed;
        SelectHelpPanel.Visibility = _activeTool is MapTool.Select or MapTool.Erase ? Visibility.Visible : Visibility.Collapsed;

        UpdateRightPanelMode();

        var activeSpriteName = ParchmentStampSprites.ResolveSprite(_activeStampKind, _activeStampVariant).DisplayName;
        CanvasHudText.Text = _isExploreMode
            ? "🧭 探索模式 · 悬停查看古籍设定浮卡 · 点击角色头像或事件火漆直达档案 · 双击地点下钻子地图"
            : _activeTool switch
            {
                MapTool.Select => "✦ 选择模式 · 点击选中图章/地名/锚点/疆域并在右侧配置生态联动 · 双击可下钻子地图",
                MapTool.Erase => "⌫ 擦除模式 · 点击或涂抹删除图章、地名、锚点与曲线",
                MapTool.LandBrush => "🏝 锯齿陆地笔刷 · 按住左键在海面上涂抹自然峡湾与岛屿",
                MapTool.OceanBrush => "🌊 海洋擦除笔刷 · 按住左键雕琢海湾与内海",
                MapTool.StampBrush when _brushSprayMode => $"🖌 笔刷（成片喷涂）· 按住拖动铺设「{activeSpriteName}」· 右侧可按分类切换印章",
                MapTool.StampBrush => $"🖌 笔刷（单体点放）· 点击画布放置「{activeSpriteName}」· 右侧可按分类切换印章",
                MapTool.Label => "✒ 古籍地名 · 点击画布放置地名，右侧可调字号、宽字距、角度并绑定设定集",
                MapTool.River => "💧 手绘河流 · 左键连续点画节点，右键或双击完成整条河流",
                MapTool.Road => "┄ 虚线商道 · 左键连续点画路线节点，右键或双击完成",
                MapTool.SeaRoute => "⚓ 航海航线 · 左键连续点画海上航路，右键或双击完成",
                MapTool.Anchor => "✦ 地点锚点 · 点击任意区域放置轻量隐形锚点并绑定设定集/角色/事件/子地图",
                MapTool.Territory => "🏴 势力疆域 · 左键依次点击国境拐点，右键、双击或按 Enter 闭合完成",
                _ => "✦ 舆图工坊"
            };
    }

    private void BrushSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (!IsLoaded) return;
        LandRadiusText.Text = $"{(int)LandRadiusSlider.Value}";
        LandRoughText.Text = $"{(int)LandRoughSlider.Value}%";
        int sRad = (int)SprayRadiusSlider.Value;
        SprayRadiusText.Text = sRad <= 28 ? $"{sRad} · 精准补缝" : $"{sRad} · 成片铺开";
        double spMult = SprayDensitySlider.Value;
        string spTag = spMult < 0.85 ? "紧凑" : (spMult > 1.25 ? "疏朗" : "自然随机");
        SprayDensityText.Text = $"{spMult:F2}x · {spTag}";
        StampScaleText.Text = $"{StampScaleSlider.Value:F2}x";
        PathWidthText.Text = $"{PathWidthSlider.Value:F1}";
    }

    // ==================== VIEWPORT MOUSE & KEYBOARD INTERACTIONS ====================
    private Point ScreenToWorld(Point viewportPt)
        => new((viewportPt.X - MapTranslate.X) / MapScale.ScaleX,
               (viewportPt.Y - MapTranslate.Y) / MapScale.ScaleY);

    private void Viewport_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        // Shift + MouseWheel dynamically resizes active stamp/land brush right under cursor!
        if (Keyboard.Modifiers == ModifierKeys.Shift)
        {
            int dir = e.Delta > 0 ? 1 : -1;
            if (AdjustActiveBrushSize(dir, adjustSprayRadius: false))
            {
                e.Handled = true;
                return;
            }
        }
        var factor = e.Delta > 0 ? 1.15 : 1.0 / 1.15;
        ApplyZoom(MapScale.ScaleX * factor, e.GetPosition(ViewportHost));
    }

    private bool AdjustActiveBrushSize(int dir, bool adjustSprayRadius)
    {
        if (_activeTool == MapTool.StampBrush)
        {
            if (adjustSprayRadius && _brushSprayMode)
            {
                SprayRadiusSlider.Value = Math.Clamp(SprayRadiusSlider.Value + dir * 8.0, SprayRadiusSlider.Minimum, SprayRadiusSlider.Maximum);
            }
            else
            {
                StampScaleSlider.Value = Math.Clamp(StampScaleSlider.Value + dir * 0.10, StampScaleSlider.Minimum, StampScaleSlider.Maximum);
            }
            InvalidateOverlay();
            return true;
        }
        if (_activeTool is MapTool.LandBrush or MapTool.OceanBrush)
        {
            double step = LandRadiusSlider.Value <= 24 ? 3.0 : 7.0;
            LandRadiusSlider.Value = Math.Clamp(LandRadiusSlider.Value + dir * step, LandRadiusSlider.Minimum, LandRadiusSlider.Maximum);
            InvalidateOverlay();
            return true;
        }
        return false;
    }

    private void ApplyZoom(double newScale, Point anchorViewport)
    {
        newScale = Math.Clamp(newScale, 0.25, 5.0);
        double oldScale = MapScale.ScaleX;
        double worldX = (anchorViewport.X - MapTranslate.X) / oldScale;
        double worldY = (anchorViewport.Y - MapTranslate.Y) / oldScale;

        MapScale.ScaleX = newScale;
        MapScale.ScaleY = newScale;
        MapTranslate.X = anchorViewport.X - worldX * newScale;
        MapTranslate.Y = anchorViewport.Y - worldY * newScale;
        ZoomPercentText.Text = $"{(int)Math.Round(newScale * 100)}%";
    }

    private void Viewport_MouseDown(object sender, MouseButtonEventArgs e)
    {
        Focus();
        if (_currentMap is null) return;

        var vp = e.GetPosition(ViewportHost);
        var wp = ScreenToWorld(vp);
        _hoverWorld = wp;

        // Right click finishes draft path/territory if drawing one, otherwise starts pan!
        if (e.ChangedButton == MouseButton.Right)
        {
            if (_draftPathPoints.Count > 0)
            {
                if (_draftPathPoints.Count >= 2) CommitDraftPath();
                else _draftPathPoints.Clear();
                InvalidateOverlay();
                return;
            }
            if (_draftTerritoryPoints.Count > 0)
            {
                if (_draftTerritoryPoints.Count >= 2) CommitDraftTerritory();
                else _draftTerritoryPoints.Clear();
                InvalidateOverlay();
                return;
            }
            StartPan(vp);
            return;
        }

        // Middle click or Space+Left always pans
        if (e.ChangedButton == MouseButton.Middle || (e.ChangedButton == MouseButton.Left && Keyboard.IsKeyDown(Key.Space)))
        {
            StartPan(vp);
            return;
        }

        if (e.ChangedButton != MouseButton.Left) return;

        // Explore mode: pure interactive navigation (click avatars/events, select locations, double-click child maps, drag blank space to pan)
        if (_isExploreMode)
        {
            HandleSelectDown(wp, e.ClickCount, allowDrag: false, allowPanOnBlank: true, screenPt: vp);
            return;
        }

        // Territory drawing tool
        if (_activeTool == MapTool.Territory)
        {
            if (e.ClickCount >= 2 && _draftTerritoryPoints.Count >= 2)
            {
                CommitDraftTerritory();
                return;
            }
            _draftTerritoryPoints.Add(new MapPoint(wp.X, wp.Y));
            InvalidateOverlay();
            return;
        }

        // Path drawing tools
        if (_activeTool is MapTool.River or MapTool.Road or MapTool.SeaRoute)
        {
            if (e.ClickCount >= 2 && _draftPathPoints.Count >= 2)
            {
                CommitDraftPath();
                return;
            }
            _draftPathPoints.Add(new MapPoint(wp.X, wp.Y));
            InvalidateOverlay();
            return;
        }

        switch (_activeTool)
        {
            case MapTool.Select:
                HandleSelectDown(wp, e.ClickCount, allowDrag: true, allowPanOnBlank: false, screenPt: vp);
                break;

            case MapTool.Anchor:
                PlaceNewAnchor(wp);
                break;

            case MapTool.Erase:
                PushUndoState();
                _isStrokeActive = true;
                ViewportHost.CaptureMouse();
                EraseAtPoint(wp);
                break;

            case MapTool.LandBrush:
            case MapTool.OceanBrush:
                PushUndoState();
                _isStrokeActive = true;
                _lastBrushWorld = wp;
                _landRefreshWatch.Restart();
                ViewportHost.CaptureMouse();
                ApplyLandAt(wp, forceExtract: true);
                break;

            case MapTool.StampBrush:
                PushUndoState();
                if (_brushSprayMode)
                {
                    _isStrokeActive = true;
                    _lastBrushWorld = wp;
                    _sprayDistCarry = 0;
                    _lastSprayMoveWatch.Restart();
                    CacheObstaclePathsForStroke();
                    ViewportHost.CaptureMouse();
                    SprayClusterAt(wp, isInitialClick: true);
                    _holdSprayTimer.Start();
                }
                else
                {
                    PlaceSingleStamp(wp);
                }
                break;

            case MapTool.Label:
                PushUndoState();
                PlaceNewLabel(wp);
                break;
        }
    }

    private void CacheObstaclePathsForStroke()
    {
        _cachedPathPolylines.Clear();
        if (_currentMap is null) return;
        foreach (var path in _currentMap.Paths)
        {
            if (path.Kind is "river" or "road" && path.Points.Count >= 2)
                _cachedPathPolylines.Add(ParchmentMapEngine.SubdivideOpenSpline(path.Points));
        }
    }

    private void Viewport_MouseMove(object sender, MouseEventArgs e)
    {
        if (_currentMap is null) return;
        var vp = e.GetPosition(ViewportHost);
        var wp = ScreenToWorld(vp);
        _hoverWorld = wp;

        if (_isPanning)
        {
            MapTranslate.X = _panOrigX + (vp.X - _panStartMouse.X);
            MapTranslate.Y = _panOrigY + (vp.Y - _panStartMouse.Y);
            return;
        }

        if (_isDraggingSelection)
        {
            double dx = wp.X - _dragStartWorld.X;
            double dy = wp.Y - _dragStartWorld.Y;
            if (!_dragMoved && Math.Sqrt(dx * dx + dy * dy) > 2.5)
            {
                PushUndoState();
                _dragMoved = true;
            }
            if (_dragMoved)
            {
                double nx = Math.Clamp(_dragOrigX + dx, 36, ParchmentMap.LogicalWidth - 36);
                double ny = Math.Clamp(_dragOrigY + dy, 36, ParchmentMap.LogicalHeight - 36);
                switch (_selKind)
                {
                    case SelectionKind.Stamp when _selStamp is not null:
                        _selStamp.X = nx; _selStamp.Y = ny;
                        RebuildContentLayer();
                        break;
                    case SelectionKind.Label when _selLabel is not null:
                        _selLabel.X = nx; _selLabel.Y = ny;
                        RebuildChromeLayer();
                        break;
                    case SelectionKind.Anchor when _selAnchor is not null:
                        _selAnchor.X = nx; _selAnchor.Y = ny;
                        break;
                    case SelectionKind.Compass:
                        _currentMap.CompassX = nx; _currentMap.CompassY = ny;
                        if (_currentMap.ShowRhumbLines) RebuildTerrainLayer();
                        RebuildChromeLayer();
                        break;
                    case SelectionKind.Cartouche:
                        _currentMap.CartoucheX = nx; _currentMap.CartoucheY = ny;
                        RebuildChromeLayer();
                        break;
                }
                InvalidateOverlay();
            }
            return;
        }

        if (_isStrokeActive)
        {
            if (_activeTool is MapTool.LandBrush or MapTool.OceanBrush)
            {
                double dist = Dist(_lastBrushWorld.X, _lastBrushWorld.Y, wp.X, wp.Y);
                double landStep = Math.Clamp(LandRadiusSlider.Value * 0.28, 2.2, 6.5);
                if (dist >= landStep)
                {
                    int steps = Math.Clamp((int)Math.Ceiling(dist / landStep), 1, 16);
                    for (int s = 1; s <= steps; s++)
                    {
                        double t = (double)s / steps;
                        var pt = new Point(_lastBrushWorld.X + (wp.X - _lastBrushWorld.X) * t,
                                           _lastBrushWorld.Y + (wp.Y - _lastBrushWorld.Y) * t);
                        ApplyLandAt(pt, forceExtract: s == steps && _landRefreshWatch.ElapsedMilliseconds >= 45);
                    }
                    _lastBrushWorld = wp;
                }
                InvalidateOverlay();
                return;
            }
            if (_activeTool == MapTool.StampBrush && _brushSprayMode)
            {
                if (Dist(_lastBrushWorld.X, _lastBrushWorld.Y, wp.X, wp.Y) >= 2.0)
                    _lastSprayMoveWatch.Restart();
                SprayAlongSegment(_lastBrushWorld, wp);
                _lastBrushWorld = wp;
                InvalidateOverlay();
                return;
            }
            if (_activeTool == MapTool.Erase)
            {
                EraseAtPoint(wp);
                InvalidateOverlay();
                return;
            }
        }

        InvalidateOverlay();
        UpdateHoverPopover(vp, wp);
    }

    private void Viewport_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_isPanning)
        {
            _isPanning = false;
            ViewportHost.ReleaseMouseCapture();
            ViewportHost.Cursor = Cursors.Arrow;
            return;
        }

        if (_isDraggingSelection)
        {
            _isDraggingSelection = false;
            ViewportHost.ReleaseMouseCapture();
            if (_dragMoved)
            {
                _dragMoved = false;
                _vm?.MarkDirty();
            }
            return;
        }

        if (_isStrokeActive)
        {
            _isStrokeActive = false;
            _holdSprayTimer.Stop();
            ViewportHost.ReleaseMouseCapture();
            if (_currentMap is not null && _activeTool is MapTool.LandBrush or MapTool.OceanBrush)
            {
                _currentMap.EncodeLandField(_landField);
                _terrain = ParchmentMapEngine.ExtractTerrainVectors(_currentMap, _landField);
                RebuildTerrainLayer();
            }
            else if (_hasPendingLiveStroke)
            {
                // Commit incremental spray stroke with full Y-axis depth occlusion sorting in a single pass!
                RebuildContentLayer();
            }
            _cachedPathPolylines.Clear();
            _vm?.MarkDirty();
        }
    }

    private void Viewport_MouseLeave(object sender, MouseEventArgs e)
    {
        if (!_isStrokeActive && !_isDraggingSelection && !_isPanning)
        {
            _hoverWorld = null;
            HideHoverPopover();
            InvalidateOverlay();
        }
    }

    private void StartPan(Point vp)
    {
        _isPanning = true;
        _panStartMouse = vp;
        _panOrigX = MapTranslate.X;
        _panOrigY = MapTranslate.Y;
        ViewportHost.CaptureMouse();
        ViewportHost.Cursor = Cursors.SizeAll;
    }

    // ==================== TOOL EXECUTION LOGIC ====================
    private void ApplyLandAt(Point wp, bool forceExtract)
    {
        if (_currentMap is null) return;
        ParchmentMapEngine.ApplyLandBrush(
            _landField, _currentMap.GridWidth, _currentMap.GridHeight,
            wp.X, wp.Y, LandRadiusSlider.Value,
            raiseLand: _activeTool == MapTool.LandBrush,
            roughness: LandRoughSlider.Value / 100.0,
            seed: _currentMap.Seed);

        if (forceExtract)
        {
            _landRefreshWatch.Restart();
            _terrain = ParchmentMapEngine.ExtractTerrainVectors(_currentMap, _landField);
            RebuildTerrainLayer();
        }
    }

    private void HoldSprayTimer_Tick(object? sender, EventArgs e)
    {
        if (!_isStrokeActive || _activeTool != MapTool.StampBrush || !_brushSprayMode || !_hoverWorld.HasValue)
        {
            _holdSprayTimer.Stop();
            return;
        }
        // If mouse button was released outside window, gracefully end stroke
        if (Mouse.LeftButton != MouseButtonState.Pressed)
        {
            _isStrokeActive = false;
            _holdSprayTimer.Stop();
            if (_hasPendingLiveStroke) RebuildContentLayer();
            return;
        }
        // Gently fill remaining natural open pockets inside the brush circle while holding or moving slowly!
        if (_lastSprayMoveWatch.ElapsedMilliseconds >= 65)
        {
            SprayClusterAt(_hoverWorld.Value, isInitialClick: false);
            InvalidateOverlay();
        }
    }

    private static int GetSprayLayer(string kind) => kind switch
    {
        "meadow_grass" or "marsh_tuft" or "sea_waves" or "desert_dunes" => 0,
        "hill_cluster" or "mountain_foot" => 1,
        "mountain_solo" or "mountain_side" or "mountain_peak" or "mountain_range"
            or "deciduous_single" or "deciduous_mini" or "deciduous_bush"
            or "pine_single" or "pine_mini"
            or "pine_cluster" or "deciduous_cluster" or "dead_forest" or "palm_grove" => 2,
        _ => ParchmentStampArt.GetInfo(kind).IsBrushable ? 1 : 3
    };

    private static string GetSprayFamily(string kind) => kind switch
    {
        "mountain_solo" or "mountain_side" or "mountain_foot" or "mountain_peak" or "mountain_range" => "mountain",
        "deciduous_single" or "deciduous_mini" or "deciduous_bush" or "pine_single" or "pine_mini"
            or "pine_cluster" or "deciduous_cluster" or "dead_forest" or "palm_grove" => "forest",
        "hill_cluster" => "hill",
        "meadow_grass" or "marsh_tuft" or "sea_waves" or "desert_dunes" => "ground",
        _ => kind
    };

    private static bool IsFineTreeKind(string kind) => kind is
        "deciduous_single" or "deciduous_mini" or "deciduous_bush" or "pine_single" or "pine_mini";

    private (string Kind, int Variant) PickOrganicSprayVariant(
        string baseKind, int baseVariant, double radNorm, bool isGapFill, bool mixVariants)
    {
        if (!mixVariants)
            return (baseKind, baseVariant);

        // Deciduous organic brush family: mix single trees, 2-3 tree mini-clusters & edge shrubs!
        if (baseKind is "deciduous_single" or "deciduous_mini" or "deciduous_bush")
        {
            string k;
            if (isGapFill)
                k = _rng.NextDouble() < 0.72 ? "deciduous_single" : "deciduous_bush";
            else if (radNorm < 0.54)
                k = _rng.NextDouble() < 0.46 ? "deciduous_mini" : "deciduous_single";
            else
                k = _rng.NextDouble() < 0.76 ? "deciduous_single" : "deciduous_bush";
            int v = isGapFill && k == "deciduous_single" && _rng.NextDouble() < 0.55
                ? 2 // young sapling excels at filling tiny forest gaps
                : _rng.Next(ParchmentStampSprites.GetVariantCount(k));
            return (k, v);
        }

        // Pine organic brush family: mix single conifers & asymmetric 2-3 pine mini-clusters!
        if (baseKind is "pine_single" or "pine_mini")
        {
            string k;
            if (isGapFill)
                k = "pine_single";
            else if (radNorm < 0.54)
                k = _rng.NextDouble() < 0.48 ? "pine_mini" : "pine_single";
            else
                k = _rng.NextDouble() < 0.80 ? "pine_single" : "pine_mini";
            int v = (!isGapFill && radNorm >= 0.54 && k == "pine_mini")
                ? 2 // treeline young saplings on outer edge
                : _rng.Next(ParchmentStampSprites.GetVariantCount(k));
            return (k, v);
        }

        // Solo mountain brush family: tall central solo peaks in core, asymmetric flank shoulders & foothills on edges/gaps!
        if (baseKind is "mountain_solo" or "mountain_side" or "mountain_foot")
        {
            string k;
            if (isGapFill)
                k = _rng.NextDouble() < 0.55 ? "mountain_side" : "mountain_foot";
            else if (radNorm < 0.44)
                k = _rng.NextDouble() < 0.72 ? "mountain_solo" : "mountain_side";
            else if (radNorm < 0.76)
                k = _rng.NextDouble() < 0.35 ? "mountain_solo" : (_rng.NextDouble() < 0.72 ? "mountain_side" : "mountain_foot");
            else
                k = _rng.NextDouble() < 0.45 ? "mountain_side" : "mountain_foot";
            return (k, _rng.Next(ParchmentStampSprites.GetVariantCount(k)));
        }

        // Legacy mountain kinds: automatically use smaller peaks/flanks for tight gap-fills
        if (baseKind is "mountain_peak" or "mountain_range")
        {
            string k = isGapFill
                ? (_rng.NextDouble() < 0.55 ? "mountain_side" : "mountain_peak")
                : (radNorm < 0.40 && baseKind == "mountain_range" && _rng.NextDouble() < 0.45 ? "mountain_range" : "mountain_peak");
            return (k, _rng.Next(ParchmentStampSprites.GetVariantCount(k)));
        }

        return (baseKind, _rng.Next(ParchmentStampSprites.GetVariantCount(baseKind)));
    }

    /// <summary>
    /// Continuous path-flow stepping scaled to the active stamp's true physical footprint so both
    /// tiny single trees and grand alpine peaks stream smoothly along mouse trajectories!
    /// </summary>
    private void SprayAlongSegment(Point from, Point to)
    {
        double segLen = Dist(from.X, from.Y, to.X, to.Y);
        if (segLen < 0.5) return;

        double baseScale = StampScaleSlider.Value;
        var (baseW, _) = ParchmentStampSprites.GetLogicalFootprint(_activeStampKind, _activeStampVariant, baseScale);
        double densityMult = SprayDensitySlider.Value;
        double stepLen = Math.Clamp(baseW * 0.24 * densityMult, 6.0, 26.0);

        double d = stepLen - _sprayDistCarry;
        if (d > segLen)
        {
            _sprayDistCarry += segLen;
            return;
        }

        double ux = (to.X - from.X) / segLen;
        double uy = (to.Y - from.Y) / segLen;
        while (d <= segLen)
        {
            var pt = new Point(from.X + ux * d, from.Y + uy * d);
            SprayClusterAt(pt, isInitialClick: false);
            d += stepLen;
        }
        _sprayDistCarry = segLen - (d - stepLen);
    }

    private void SprayClusterAt(Point wp, bool isInitialClick)
    {
        if (_currentMap is null) return;

        double radius = SprayRadiusSlider.Value;
        double baseScale = StampScaleSlider.Value;
        double densityMult = SprayDensitySlider.Value;
        bool isPrecisionMode = radius <= 28.0;

        bool mixVariants = SprayMixVariantsCheck.IsChecked == true;
        bool avoidObstacles = SprayAvoidObstaclesCheck.IsChecked == true;
        bool landOnly = SprayLandOnlyCheck.IsChecked == true;

        bool hasAnyLand = _terrain.Coastlines.Count > 0;
        int gw = _currentMap.GridWidth;
        int gh = _currentMap.GridHeight;

        int myLayer = GetSprayLayer(_activeStampKind);
        string myFamily = GetSprayFamily(_activeStampKind);
        bool isFlora = myFamily == "forest" || _activeStampKind is "meadow_grass" or "marsh_tuft";
        bool isFineTree = IsFineTreeKind(_activeStampKind);

        // Fine miniature single/mini trees paint lush multi-tree woodland carpets in one sweep;
        // grand mountains interlock 1-2 peaks per step!
        int targetDrops = isPrecisionMode
            ? (isFineTree ? 2 : 1)
            : (isFineTree ? (radius > 72 ? 6 : (radius > 44 ? 4 : 3)) : (radius > 78 ? 2 : 1));

        bool removedUnderlayGrass = false;
        const double goldenAngle = 2.399963229728653;

        for (int drop = 0; drop < targetDrops; drop++)
        {
            bool placed = false;

            // 2-Pass Wonderdraft Strategy:
            // Pass 0: Normal full-size stamp with elliptical random spacing (±30% + clumping noise)
            // Pass 1: Smart auto-shrink gap-filler (0.72x / smaller flank or sapling) if normal size didn't fit!
            for (int pass = 0; pass < 2 && !placed; pass++)
            {
                bool isGapFill = pass == 1;
                int maxCandidates = isGapFill ? 10 : (isPrecisionMode ? 14 : 16);
                double phase = _rng.NextDouble() * Math.PI * 2.0;

                for (int c = 0; c < maxCandidates; c++)
                {
                    double radNorm;
                    double ang;
                    if ((isPrecisionMode || isInitialClick) && !isGapFill && c == 0 && drop == 0)
                    {
                        radNorm = _rng.NextDouble() * 0.14;
                        ang = phase;
                    }
                    else
                    {
                        double frac = (c + _rng.NextDouble() * 0.85) / maxCandidates;
                        radNorm = Math.Sqrt(Math.Clamp(frac, 0.0, 1.0)) * (isPrecisionMode ? 0.90 : 1.0);
                        ang = phase + c * goldenAngle + (_rng.NextDouble() - 0.5) * 0.42;
                    }

                    double dist = radNorm * radius;
                    double x = Math.Clamp(wp.X + Math.Cos(ang) * dist, 48, ParchmentMap.LogicalWidth - 48);
                    double y = Math.Clamp(wp.Y + Math.Sin(ang) * dist, 48, ParchmentMap.LogicalHeight - 48);

                    // Pick variant + organic scale BEFORE collision & land-footprint check so we test its EXACT physical footprint!
                    var (kind, variant) = PickOrganicSprayVariant(_activeStampKind, _activeStampVariant, radNorm, isGapFill, mixVariants);
                    double hierarchyFactor = isPrecisionMode ? 1.0 : (1.10 - radNorm * 0.28);
                    double gapScaleMult = isGapFill ? (0.68 + _rng.NextDouble() * 0.12) : 1.0;
                    double jitterFactor = isFlora
                        ? (0.80 + _rng.NextDouble() * 0.42) // Rich natural tree height variation!
                        : (0.86 + _rng.NextDouble() * 0.28);
                    double finalScale = Math.Clamp(baseScale * hierarchyFactor * gapScaleMult * jitterFactor, 0.42, 2.4);
                    var candMeta = ParchmentStampSprites.ResolveSprite(kind, variant);
                    var (candW, candH) = ParchmentStampSprites.GetLogicalFootprint(kind, variant, finalScale);

                    // Strict land-footprint containment: mountains & forests NEVER overhang coastlines or sea ripples!
                    if (landOnly && hasAnyLand)
                    {
                        double coastMargin = myFamily == "mountain" ? 4.0 : 1.5;
                        if (!ParchmentMapEngine.IsStampFootprintInsideLand(_landField, gw, gh, x, y, candW, candH, candMeta.AnchorYRatio, coastMargin))
                            continue;
                    }

                    // Organic random spacing (±30%) modulated by low-frequency clumping noise (zero rigid grids!)
                    // For miniature forests, core packs snugly into a woodland carpet while outer edge feathers naturally!
                    double clumpNoise = ParchmentMapEngine.ValueNoise(x * 0.024, y * 0.024, _currentMap.Seed + 337);
                    double clumpingMod = 0.84 + clumpNoise * 0.34;
                    double edgeFeatherMod = (isFineTree && !isPrecisionMode && radNorm >= 0.62) ? 1.38 : 1.0;
                    double randSpace = (0.72 + _rng.NextDouble() * 0.56) * clumpingMod * edgeFeatherMod * densityMult;
                    if (isGapFill) randSpace *= 0.86;

                    // Footprint-aware 2.5D elliptical spacing check
                    if (IsBlockedByEllipticalStamps(x, y, candW, candH, kind, myLayer, myFamily, randSpace, avoidObstacles))
                        continue;

                    // Gentle river/road centerline clearance when obstacle avoidance is checked
                    if (avoidObstacles && IsNearCachedPath(x, y, 10.5))
                        continue;

                    // Clear underlying meadow grass tufts when painting mountains or forests over plains
                    if (myLayer >= 2)
                    {
                        double clearGrassSq = Math.Pow(Math.Max(18.0, candW * 0.45), 2);
                        for (int i = _currentMap.Stamps.Count - 1; i >= 0; i--)
                        {
                            var s = _currentMap.Stamps[i];
                            if (s.Kind != "meadow_grass") continue;
                            double dx = s.X - x;
                            double dy = s.Y - y;
                            if (dx * dx + dy * dy <= clearGrassSq)
                            {
                                if (ReferenceEquals(_selStamp, s)) ClearSelection();
                                _currentMap.Stamps.RemoveAt(i);
                                removedUnderlayGrass = true;
                            }
                        }
                    }

                    var newStamp = new MapStampItem
                    {
                        Kind = kind,
                        Variant = variant,
                        X = x,
                        Y = y,
                        Scale = finalScale,
                        Rotation = isFlora ? (_rng.NextDouble() - 0.5) * 7.5 : 0.0,
                        // Strictly preserve unified NW light source on ALL mountains!
                        FlipX = myFamily == "mountain" ? false : (_rng.NextDouble() < 0.48)
                    };
                    _currentMap.Stamps.Add(newStamp);
                    AppendLiveStrokeStamp(newStamp);
                    placed = true;
                    break;
                }
            }

            if (!placed && isPrecisionMode)
                break;
        }

        if (removedUnderlayGrass)
            RebuildContentLayer();
    }

    /// <summary>
    /// 2.5D elliptical footprint collision test: wide horizontal protection prevents mountains/canopies
    /// from mashing together sideways, while compact vertical tolerance allows natural front-to-back occlusion!
    /// </summary>
    private bool IsBlockedByEllipticalStamps(
        double x, double y, double candW, double candH,
        string candKind, int myLayer, string myFamily, double randSpace, bool avoidObstacles)
    {
        if (_currentMap is null) return false;
        var stamps = _currentMap.Stamps;

        // Horizontal & vertical 2.5D ellipse packing factors tuned to the calibrated 4-tier scale pyramid:
        // - Mountains interlock into majestic multi-row alpine walls (solid zero-bleed occlusion)
        // - Miniature single/mini trees pack snugly into lush medieval forest carpets
        (double hx, double hy) = myFamily switch
        {
            "mountain" => (0.37, 0.23),
            "forest" when IsFineTreeKind(candKind) => (0.29, 0.20),
            "forest" => (0.44, 0.32),
            "hill" => (0.42, 0.30),
            _ => (0.42, 0.32)
        };

        for (int i = 0; i < stamps.Count; i++)
        {
            var s = stamps[i];
            int sLayer = GetSprayLayer(s.Kind);

            // Higher terrain layer (mountains/forests/hills) freely paints over ground cover (grass/marsh)
            if (sLayer == 0 && myLayer >= 1)
                continue;

            double dx = s.X - x;
            double dy = s.Y - y;

            if (sLayer == 3)
            {
                if (avoidObstacles)
                {
                    double clearR = ParchmentStampArt.GetInfo(s.Kind).HitRadius * s.Scale * 0.68 + candW * 0.16;
                    if (dx * dx + dy * dy < clearR * clearR) return true;
                }
                continue;
            }

            // Fast bounding reject before footprint lookup
            double roughBound = (candW + 140.0) * 0.65 * Math.Max(1.0, randSpace);
            if (Math.Abs(dx) > roughBound || Math.Abs(dy) > roughBound)
                continue;

            var (sW, sH) = ParchmentStampSprites.GetLogicalFootprint(s.Kind, s.Variant, s.Scale);
            string sFamily = GetSprayFamily(s.Kind);

            double rx, ry;
            if (sFamily == myFamily)
            {
                rx = Math.Max(6.0, (candW + sW) * 0.5 * hx * randSpace);
                ry = Math.Max(5.0, (candH + sH) * 0.5 * hy * randSpace);
            }
            else
            {
                // Cross-family (e.g. trees hugging mountain foothills): compact organic clearance
                rx = Math.Max(6.0, (candW + sW) * 0.24);
                ry = Math.Max(5.0, (candH + sH) * 0.17);
            }

            double nx = dx / rx;
            double ny = dy / ry;
            if (nx * nx + ny * ny < 1.0)
                return true;
        }
        return false;
    }

    private bool IsNearCachedPath(double x, double y, double tol)
    {
        var p = new Point(x, y);
        for (int k = 0; k < _cachedPathPolylines.Count; k++)
        {
            var pts = _cachedPathPolylines[k];
            for (int i = 0; i < pts.Count - 1; i++)
            {
                if (DistPointToSegment(p, pts[i], pts[i + 1]) <= tol)
                    return true;
            }
        }
        return false;
    }

    private void PlaceSingleStamp(Point wp)
    {
        if (_currentMap is null) return;
        var sp = ParchmentStampSprites.ResolveSprite(_activeStampKind, _activeStampVariant);
        var item = new MapStampItem
        {
            Kind = _activeStampKind,
            Variant = _activeStampVariant,
            X = Math.Clamp(wp.X, 44, ParchmentMap.LogicalWidth - 44),
            Y = Math.Clamp(wp.Y, 44, ParchmentMap.LogicalHeight - 44),
            Scale = StampScaleSlider.Value,
            FlipX = StampFlipCheck.IsChecked == true
        };
        _currentMap.Stamps.Add(item);
        ClearSelection();
        RebuildContentLayer();
        _vm?.MarkDirty($"✦ 已放置「{sp.DisplayName}」");
    }

    private void PlaceNewLabel(Point wp)
    {
        if (_currentMap is null) return;
        var preset = LabelPresets.FirstOrDefault(p => p.Key == _activeLabelPreset);
        if (string.IsNullOrEmpty(preset.Key)) preset = LabelPresets[^1];

        string text = string.IsNullOrWhiteSpace(NewLabelTextBox.Text) ? "新地名" : NewLabelTextBox.Text.Trim();
        var lbl = new MapLabelItem
        {
            Text = text,
            Preset = preset.Key,
            X = Math.Clamp(wp.X, 55, ParchmentMap.LogicalWidth - 55),
            Y = Math.Clamp(wp.Y, 45, ParchmentMap.LogicalHeight - 45),
            FontSize = preset.FontSize,
            LetterSpacing = preset.Spacing,
            IsBold = preset.Bold,
            IsItalic = preset.Italic
        };
        _currentMap.Labels.Add(lbl);
        SelectLabel(lbl);
        RebuildChromeLayer();
        _vm?.MarkDirty($"✦ 已标注地名「{lbl.Text}」");
    }

    private void CommitDraftPath()
    {
        if (_currentMap is null || _draftPathPoints.Count < 2)
        {
            _draftPathPoints.Clear();
            return;
        }
        PushUndoState();
        var item = new MapPathItem
        {
            Kind = _activeTool switch
            {
                MapTool.Road => "road",
                MapTool.SeaRoute => "sea_route",
                _ => "river"
            },
            Width = PathWidthSlider.Value,
            IsDashed = _activeTool != MapTool.River,
            Tapered = _activeTool == MapTool.River && PathTaperCheck.IsChecked == true,
            NaturalMeander = _activeTool != MapTool.SeaRoute && PathMeanderCheck.IsChecked == true,
            Points = _draftPathPoints.Select(p => new MapPoint(p.X, p.Y)).ToList()
        };
        _currentMap.Paths.Add(item);
        _draftPathPoints.Clear();
        ClearSelection();
        RebuildContentLayer();
        InvalidateOverlay();
        _vm?.MarkDirty("✦ 已绘制完成手绘曲线");
    }

    private void FinishActivePath_Click(object sender, RoutedEventArgs e) => CommitDraftPath();

    private void EraseAtPoint(Point wp)
    {
        if (_currentMap is null) return;
        bool contentChanged = false;
        bool chromeChanged = false;

        for (int i = _currentMap.Stamps.Count - 1; i >= 0; i--)
        {
            var s = _currentMap.Stamps[i];
            double r = Math.Max(26, ParchmentStampArt.GetInfo(s.Kind).HitRadius * s.Scale);
            if (Dist(wp.X, wp.Y, s.X, s.Y) <= r)
            {
                if (ReferenceEquals(_selStamp, s)) ClearSelection();
                _currentMap.Stamps.RemoveAt(i);
                contentChanged = true;
            }
        }

        for (int i = _currentMap.Labels.Count - 1; i >= 0; i--)
        {
            var l = _currentMap.Labels[i];
            if (Dist(wp.X, wp.Y, l.X, l.Y) <= 32)
            {
                if (ReferenceEquals(_selLabel, l)) ClearSelection();
                _currentMap.Labels.RemoveAt(i);
                chromeChanged = true;
            }
        }

        for (int i = _currentMap.Paths.Count - 1; i >= 0; i--)
        {
            if (HitTestPath(_currentMap.Paths[i], wp, 12))
            {
                if (ReferenceEquals(_selPath, _currentMap.Paths[i])) ClearSelection();
                _currentMap.Paths.RemoveAt(i);
                contentChanged = true;
            }
        }

        for (int i = _currentMap.Anchors.Count - 1; i >= 0; i--)
        {
            var a = _currentMap.Anchors[i];
            if (Dist(wp.X, wp.Y, a.X, a.Y) <= 22)
            {
                if (ReferenceEquals(_selAnchor, a)) ClearSelection();
                if (_vm?.CurrentWorld is not null)
                    MapLinkService.CleanupDeletedMapElement(_vm.CurrentWorld, _currentMap.Id, a.Id);
                _currentMap.Anchors.RemoveAt(i);
                InvalidateOverlay();
            }
        }

        if (contentChanged) RebuildContentLayer();
        if (chromeChanged) RebuildChromeLayer();
    }

    private void HandleSelectDown(Point wp, int clickCount = 1, bool allowDrag = true, bool allowPanOnBlank = false, Point screenPt = default)
    {
        if (_currentMap is null) return;

        // 0a. Direct click on Character Avatar Medallion -> jump to Character Profile!
        if (_showCharOverlay)
        {
            var hitChar = _charBadgeHits.FirstOrDefault(h => Dist(wp.X, wp.Y, h.WorldCenter.X, h.WorldCenter.Y) <= h.Radius);
            if (hitChar.Character is not null)
            {
                _vm?.NavigateToCharacter(hitChar.Character.Id);
                return;
            }
        }

        // 0b. Direct click on Historical Event Wax Seal -> jump directly if 1 event, or select location if multiple!
        if (_showEventOverlay)
        {
            var hitEv = _eventBadgeHits.FirstOrDefault(h => Dist(wp.X, wp.Y, h.WorldCenter.X, h.WorldCenter.Y) <= h.Radius);
            if (hitEv.Events is not null && hitEv.Events.Count > 0)
            {
                if (hitEv.Events.Count == 1)
                {
                    _vm?.NavigateToEvent(hitEv.Events[0].Id);
                    return;
                }
                SelectElementById(hitEv.Location.ElementId);
                return;
            }
        }

        // 0c. Lightweight Location Anchors (highest priority when Link layer is visible)
        if (_showLinkMarkers)
        {
            for (int i = _currentMap.Anchors.Count - 1; i >= 0; i--)
            {
                var a = _currentMap.Anchors[i];
                if (Dist(wp.X, wp.Y, a.X, a.Y) <= 16)
                {
                    if (clickCount >= 2 && TryDrillIntoChildMap(a.LinkedChildMapId)) return;
                    SelectAnchor(a);
                    if (allowDrag) StartDragSelection(wp, a.X, a.Y);
                    return;
                }
            }
        }

        // 1. Labels (topmost)
        for (int i = _currentMap.Labels.Count - 1; i >= 0; i--)
        {
            var l = _currentMap.Labels[i];
            double hw = Math.Max(34, l.Text.Length * (l.FontSize + l.LetterSpacing) * 0.36);
            double hh = l.FontSize * 0.9;
            if (Math.Abs(wp.X - l.X) <= hw && Math.Abs(wp.Y - l.Y) <= hh)
            {
                if (clickCount >= 2 && TryDrillIntoChildMap(l.LinkedChildMapId)) return;
                SelectLabel(l);
                if (allowDrag) StartDragSelection(wp, l.X, l.Y);
                return;
            }
        }

        // 2. Scroll Cartouche
        if (!_isExploreMode && _currentMap.ShowScrollCartouche &&
            Math.Abs(wp.X - _currentMap.CartoucheX) <= 165 * _currentMap.CartoucheScale &&
            Math.Abs(wp.Y - _currentMap.CartoucheY) <= 46 * _currentMap.CartoucheScale)
        {
            SelectOrnament(SelectionKind.Cartouche);
            if (allowDrag) StartDragSelection(wp, _currentMap.CartoucheX, _currentMap.CartoucheY);
            return;
        }

        // 3. Compass Rose
        if (!_isExploreMode && _currentMap.ShowCompassRose &&
            Dist(wp.X, wp.Y, _currentMap.CompassX, _currentMap.CompassY) <= 58 * _currentMap.CompassScale)
        {
            SelectOrnament(SelectionKind.Compass);
            if (allowDrag) StartDragSelection(wp, _currentMap.CompassX, _currentMap.CompassY);
            return;
        }

        // 4. Stamps (front-most first by descending Y)
        var hitStamp = _currentMap.Stamps
            .OrderByDescending(s => s.Y)
            .FirstOrDefault(s => Dist(wp.X, wp.Y, s.X, s.Y) <= ParchmentStampArt.GetInfo(s.Kind).HitRadius * s.Scale);
        if (hitStamp is not null)
        {
            if (clickCount >= 2 && TryDrillIntoChildMap(hitStamp.LinkedChildMapId)) return;
            SelectStamp(hitStamp);
            if (allowDrag) StartDragSelection(wp, hitStamp.X, hitStamp.Y);
            return;
        }

        // 5. Faction Territories (border click)
        if (_currentMap.ShowTerritories)
        {
            var hitTerr = _currentMap.Territories.FirstOrDefault(t => HitTestTerritoryBorder(t, wp, 11));
            if (hitTerr is not null)
            {
                SelectTerritory(hitTerr);
                return;
            }
        }

        // 6. Paths
        if (!_isExploreMode)
        {
            var hitPath = _currentMap.Paths.FirstOrDefault(p => HitTestPath(p, wp, 10));
            if (hitPath is not null)
            {
                SelectPath(hitPath);
                return;
            }
        }

        ClearSelection();
        if (allowPanOnBlank)
            StartPan(screenPt);
    }

    private void StartDragSelection(Point wp, double origX, double origY)
    {
        _isDraggingSelection = true;
        _dragStartWorld = wp;
        _dragOrigX = origX;
        _dragOrigY = origY;
        _dragMoved = false;
        ViewportHost.CaptureMouse();
    }

    private static bool HitTestPath(MapPathItem path, Point p, double tol)
    {
        var pts = ParchmentMapEngine.SubdivideOpenSpline(path.Points);
        for (int i = 0; i < pts.Count - 1; i++)
        {
            if (DistPointToSegment(p, pts[i], pts[i + 1]) <= tol)
                return true;
        }
        return false;
    }

    private static double DistPointToSegment(Point p, Point a, Point b)
    {
        double dx = b.X - a.X;
        double dy = b.Y - a.Y;
        double lenSq = dx * dx + dy * dy;
        if (lenSq < 1e-6) return Dist(p.X, p.Y, a.X, a.Y);
        double t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq, 0.0, 1.0);
        return Dist(p.X, p.Y, a.X + t * dx, a.Y + t * dy);
    }

    // ==================== SELECTION INSPECTOR ====================
    private void ClearSelection()
    {
        _selKind = SelectionKind.None;
        _selStamp = null;
        _selLabel = null;
        _selPath = null;
        _selAnchor = null;
        _selTerritory = null;
        RefreshSelectionInspector();
        InvalidateOverlay();
    }

    private void SelectStamp(MapStampItem s)
    {
        _selKind = SelectionKind.Stamp;
        _selStamp = s; _selLabel = null; _selPath = null; _selAnchor = null; _selTerritory = null;
        RefreshSelectionInspector();
        InvalidateOverlay();
    }

    private void SelectLabel(MapLabelItem l)
    {
        _selKind = SelectionKind.Label;
        _selLabel = l; _selStamp = null; _selPath = null; _selAnchor = null; _selTerritory = null;
        RefreshSelectionInspector();
        InvalidateOverlay();
    }

    private void SelectPath(MapPathItem p)
    {
        _selKind = SelectionKind.Path;
        _selPath = p; _selStamp = null; _selLabel = null; _selAnchor = null; _selTerritory = null;
        RefreshSelectionInspector();
        InvalidateOverlay();
    }

    private void SelectOrnament(SelectionKind kind)
    {
        _selKind = kind;
        _selStamp = null; _selLabel = null; _selPath = null; _selAnchor = null; _selTerritory = null;
        RefreshSelectionInspector();
        InvalidateOverlay();
    }

    private void RefreshSelectionInspector()
    {
        if (_selKind == SelectionKind.None || _currentMap is null)
        {
            SelectionCard.Visibility = Visibility.Collapsed;
            return;
        }

        SelectionCard.Visibility = Visibility.Visible;
        StampInspector.Visibility = Visibility.Collapsed;
        LabelInspector.Visibility = Visibility.Collapsed;
        PathInspector.Visibility = Visibility.Collapsed;
        AnchorInspector.Visibility = Visibility.Collapsed;
        TerritoryInspector.Visibility = Visibility.Collapsed;
        OrnamentInspector.Visibility = Visibility.Collapsed;
        EcosystemLinkSection.Visibility = Visibility.Collapsed;
        DeleteSelectedBtn.Visibility = (_isExploreMode || _selKind is SelectionKind.Compass or SelectionKind.Cartouche)
            ? Visibility.Collapsed
            : Visibility.Visible;

        _suppressUpdates = true;
        switch (_selKind)
        {
            case SelectionKind.Stamp when _selStamp is not null:
                SelectionTitleText.Text = $"图章 · {MapLinkService.GetStampLocationTitle(_selStamp, _vm?.CurrentWorld)}";
                StampInspector.Visibility = _isExploreMode ? Visibility.Collapsed : Visibility.Visible;
                SelStampScaleSlider.Value = _selStamp.Scale;
                SelStampScaleVal.Text = $"{_selStamp.Scale:F2}x";
                SelStampRotSlider.Value = _selStamp.Rotation;
                SelStampRotVal.Text = $"{(int)Math.Round(_selStamp.Rotation)}°";
                RefreshEcosystemLinkInspector();
                break;

            case SelectionKind.Label when _selLabel is not null:
                SelectionTitleText.Text = $"古籍地名 · {_selLabel.Text}";
                LabelInspector.Visibility = _isExploreMode ? Visibility.Collapsed : Visibility.Visible;
                SelLabelTextBox.Text = _selLabel.Text;
                SelLabelSizeSlider.Value = _selLabel.FontSize;
                SelLabelSizeVal.Text = $"{(int)Math.Round(_selLabel.FontSize)}";
                SelLabelSpaceSlider.Value = _selLabel.LetterSpacing;
                SelLabelSpaceVal.Text = $"{_selLabel.LetterSpacing:F1}";
                SelLabelRotSlider.Value = _selLabel.Rotation;
                SelLabelRotVal.Text = $"{(int)Math.Round(_selLabel.Rotation)}°";
                SelLabelBoldCheck.IsChecked = _selLabel.IsBold;
                SelLabelItalicCheck.IsChecked = _selLabel.IsItalic;
                RefreshEcosystemLinkInspector();
                break;

            case SelectionKind.Anchor when _selAnchor is not null:
                SelectionTitleText.Text = $"✦ 地点锚点 · {_selAnchor.Name}";
                AnchorInspector.Visibility = _isExploreMode ? Visibility.Collapsed : Visibility.Visible;
                SelAnchorNameBox.Text = _selAnchor.Name;
                AnchorIconStarBtn.Style = (Style)FindResource(_selAnchor.IconKind == "Star" ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
                AnchorIconRegionBtn.Style = (Style)FindResource(_selAnchor.IconKind == "Region" ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
                AnchorIconSecretBtn.Style = (Style)FindResource(_selAnchor.IconKind == "Secret" ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
                RefreshEcosystemLinkInspector();
                break;

            case SelectionKind.Territory when _selTerritory is not null:
                SelectionTitleText.Text = $"🏴 势力疆域 · {_selTerritory.Name}";
                TerritoryInspector.Visibility = Visibility.Visible;
                RefreshTerritoryInspector();
                break;

            case SelectionKind.Path when _selPath is not null:
                SelectionTitleText.Text = _selPath.Kind switch { "river" => "手绘河流", "sea_route" => "航海航线", _ => "虚线商道" };
                PathInspector.Visibility = Visibility.Visible;
                SelPathWidthSlider.Value = _selPath.Width;
                SelPathWidthVal.Text = $"{_selPath.Width:F1}";
                SelPathDashedCheck.IsChecked = _selPath.IsDashed;
                SelPathTaperCheck.IsChecked = _selPath.Tapered;
                break;

            case SelectionKind.Compass:
                SelectionTitleText.Text = "复古罗盘玫瑰";
                OrnamentInspector.Visibility = Visibility.Visible;
                SwitchCompassVariantBtn.Visibility = Visibility.Visible;
                SelOrnScaleSlider.Value = _currentMap.CompassScale;
                SelOrnScaleVal.Text = $"{_currentMap.CompassScale:F2}x";
                break;

            case SelectionKind.Cartouche:
                SelectionTitleText.Text = "巴洛克卷轴标题框";
                OrnamentInspector.Visibility = Visibility.Visible;
                SwitchCompassVariantBtn.Visibility = Visibility.Collapsed;
                SelOrnScaleSlider.Value = _currentMap.CartoucheScale;
                SelOrnScaleVal.Text = $"{_currentMap.CartoucheScale:F2}x";
                break;
        }
        _suppressUpdates = false;
    }

    private void SelStampProp_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUpdates || _selStamp is null) return;
        _selStamp.Scale = SelStampScaleSlider.Value;
        _selStamp.Rotation = SelStampRotSlider.Value;
        SelStampScaleVal.Text = $"{_selStamp.Scale:F2}x";
        SelStampRotVal.Text = $"{(int)Math.Round(_selStamp.Rotation)}°";
        RebuildContentLayer();
        InvalidateOverlay();
        _vm?.MarkDirty();
    }

    private void CycleStampVariant_Click(object sender, RoutedEventArgs e)
    {
        if (_selStamp is null) return;
        PushUndoState();
        int count = ParchmentStampSprites.GetVariantCount(_selStamp.Kind);
        _selStamp.Variant = (_selStamp.Variant + 1) % count;
        RefreshSelectionInspector();
        RebuildContentLayer();
        _vm?.MarkDirty();
    }

    private void SwitchCompassVariant_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMap is null) return;
        PushUndoState();
        _currentMap.CompassVariant = (_currentMap.CompassVariant + 1) % 2;
        RebuildChromeLayer();
        _vm?.MarkDirty("✦ 已切换罗盘玫瑰样式");
    }

    private void FlipSelectedStamp_Click(object sender, RoutedEventArgs e)
    {
        if (_selStamp is null) return;
        PushUndoState();
        _selStamp.FlipX = !_selStamp.FlipX;
        RebuildContentLayer();
        _vm?.MarkDirty();
    }

    private void SelLabelField_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _selLabel is null) return;
        _selLabel.Text = SelLabelTextBox.Text;
        RebuildChromeLayer();
        InvalidateOverlay();
        _vm?.MarkDirty();
    }

    private void SelLabelSlider_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUpdates || _selLabel is null) return;
        _selLabel.FontSize = SelLabelSizeSlider.Value;
        _selLabel.LetterSpacing = SelLabelSpaceSlider.Value;
        _selLabel.Rotation = SelLabelRotSlider.Value;
        SelLabelSizeVal.Text = $"{(int)Math.Round(_selLabel.FontSize)}";
        SelLabelSpaceVal.Text = $"{_selLabel.LetterSpacing:F1}";
        SelLabelRotVal.Text = $"{(int)Math.Round(_selLabel.Rotation)}°";
        RebuildChromeLayer();
        InvalidateOverlay();
        _vm?.MarkDirty();
    }

    private void SelLabelOpt_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressUpdates || _selLabel is null) return;
        _selLabel.IsBold = SelLabelBoldCheck.IsChecked == true;
        _selLabel.IsItalic = SelLabelItalicCheck.IsChecked == true;
        RebuildChromeLayer();
        _vm?.MarkDirty();
    }

    private void SelPathProp_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUpdates || _selPath is null) return;
        _selPath.Width = SelPathWidthSlider.Value;
        SelPathWidthVal.Text = $"{_selPath.Width:F1}";
        RebuildContentLayer();
        _vm?.MarkDirty();
    }

    private void SelPathOpt_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressUpdates || _selPath is null) return;
        _selPath.IsDashed = SelPathDashedCheck.IsChecked == true;
        _selPath.Tapered = SelPathTaperCheck.IsChecked == true;
        RebuildContentLayer();
        _vm?.MarkDirty();
    }

    private void SelOrnScale_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUpdates || _currentMap is null) return;
        if (_selKind == SelectionKind.Compass)
            _currentMap.CompassScale = SelOrnScaleSlider.Value;
        else if (_selKind == SelectionKind.Cartouche)
            _currentMap.CartoucheScale = SelOrnScaleSlider.Value;
        SelOrnScaleVal.Text = $"{SelOrnScaleSlider.Value:F2}x";
        RebuildChromeLayer();
        InvalidateOverlay();
        _vm?.MarkDirty();
    }

    private void DeleteSelected_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMap is null) return;
        if (_selKind == SelectionKind.Stamp && _selStamp is not null)
        {
            PushUndoState();
            if (_vm?.CurrentWorld is not null)
                MapLinkService.CleanupDeletedMapElement(_vm.CurrentWorld, _currentMap.Id, _selStamp.Id);
            _currentMap.Stamps.Remove(_selStamp);
            ClearSelection();
            RebuildContentLayer();
            RefreshExploreDirectory();
            _vm?.MarkDirty("✦ 已删除选中图章");
        }
        else if (_selKind == SelectionKind.Label && _selLabel is not null)
        {
            PushUndoState();
            if (_vm?.CurrentWorld is not null)
                MapLinkService.CleanupDeletedMapElement(_vm.CurrentWorld, _currentMap.Id, _selLabel.Id);
            _currentMap.Labels.Remove(_selLabel);
            ClearSelection();
            RebuildChromeLayer();
            RefreshExploreDirectory();
            _vm?.MarkDirty("✦ 已删除选中地名");
        }
        else if (_selKind == SelectionKind.Anchor && _selAnchor is not null)
        {
            PushUndoState();
            if (_vm?.CurrentWorld is not null)
                MapLinkService.CleanupDeletedMapElement(_vm.CurrentWorld, _currentMap.Id, _selAnchor.Id);
            _currentMap.Anchors.Remove(_selAnchor);
            ClearSelection();
            RefreshExploreDirectory();
            InvalidateOverlay();
            _vm?.MarkDirty("✦ 已删除选中地点锚点");
        }
        else if (_selKind == SelectionKind.Territory && _selTerritory is not null)
        {
            PushUndoState();
            _currentMap.Territories.Remove(_selTerritory);
            ClearSelection();
            RebuildContentLayer();
            RefreshExploreDirectory();
            _vm?.MarkDirty("🏴 已删除选中势力疆域");
        }
        else if (_selKind == SelectionKind.Path && _selPath is not null)
        {
            PushUndoState();
            _currentMap.Paths.Remove(_selPath);
            ClearSelection();
            RebuildContentLayer();
            _vm?.MarkDirty("✦ 已删除选中曲线");
        }
    }

    // ==================== MAP MANAGEMENT & GENERATOR ACTIONS ====================
    private void MapSelectorCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates) return;
        if (MapSelectorCombo.SelectedItem is ParchmentMap m && !ReferenceEquals(m, _currentMap))
            LoadMapIntoCanvas(m);
    }

    private void NewMap_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.CurrentWorld is null) return;
        var dlg = new InputDialog(
            "🗺 新建中世纪手绘舆图",
            "新地图将自动生成一张可自由修改的中世纪牛皮纸手绘大陆，也可以随时清空从零绘制。",
            "地图名称",
            $"新古卷地图 {_vm.CurrentWorld.Maps.Count + 1}",
            "卷轴标题框文字（选填）",
            "未名古陆全图")
        {
            Owner = Window.GetWindow(this)
        };
        if (dlg.ShowDialog() == true)
        {
            var defaultDensity = _vm.GlobalSettings.DefaultMapBiomeDensity;
            var m = new ParchmentMap
            {
                Name = string.IsNullOrWhiteSpace(dlg.PrimaryValue) ? Loc.Tr("新古卷地图") : dlg.PrimaryValue,
                CartoucheTitle = string.IsNullOrWhiteSpace(dlg.SecondaryValue) ? dlg.PrimaryValue : dlg.SecondaryValue,
                CartoucheSubtitle = "ASTRAL ATLAS",
                BiomeDensity = string.IsNullOrWhiteSpace(defaultDensity) ? (BiomeDensityCombo.SelectedValue as string ?? "Classic") : defaultDensity,
                Seed = Environment.TickCount ^ Guid.NewGuid().GetHashCode()
            };
            ParchmentMapEngine.GenerateFantasyMap(m, TemplateCombo.SelectedValue as string ?? "Continent", m.Seed, populateFeatures: true);
            _vm.CurrentWorld.Maps.Add(m);
            _vm.SelectedMap = m;
            RefreshAll();
            _vm.MarkDirty($"✦ 已创建手绘地图「{m.Name}」");
        }
    }

    private void RenameMap_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMap is null) return;
        var dlg = new InputDialog("重命名地图", "修改当前地图在列表中的名称。", "地图名称", _currentMap.Name)
        {
            Owner = Window.GetWindow(this)
        };
        if (dlg.ShowDialog() == true && !string.IsNullOrWhiteSpace(dlg.PrimaryValue))
        {
            _currentMap.Name = dlg.PrimaryValue;
            RefreshAll();
            _vm?.MarkDirty();
        }
    }

    private void DeleteMap_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.CurrentWorld is null || _currentMap is null) return;
        if (_vm.CurrentWorld.Maps.Count <= 1)
        {
            MessageBox.Show("每个世界至少保留一张地图；如果想重新开始，可以点击「🧹 纯海空白」或「🎲 生成手绘大陆」。",
                "提示", MessageBoxButton.OK, MessageBoxImage.Information);
            return;
        }
        if (_vm.ConfirmBeforeDelete)
        {
            var res = MessageBox.Show(
                Loc.F("确定要删除地图「{0}」吗？此操作无法撤销。", _currentMap.Name),
                Loc.Tr("确认删除地图"), MessageBoxButton.YesNo, MessageBoxImage.Warning);
            if (res != MessageBoxResult.Yes) return;
        }
        var removed = _currentMap;
        MapLinkService.CleanupDeletedMap(_vm.CurrentWorld, removed.Id);
        _vm.CurrentWorld.Maps.Remove(removed);
        _vm.SelectedMap = _vm.CurrentWorld.Maps[0];
        RefreshAll();
        _vm.MarkDirty(Loc.F("✦ 已删除地图「{0}」", removed.Name));
    }

    private void GenerateContinent_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMap is null) return;
        PushUndoState();
        string tpl = TemplateCombo.SelectedValue as string ?? "Continent";
        _currentMap.BiomeDensity = BiomeDensityCombo.SelectedValue as string ?? "Classic";
        int seed = Math.Abs(Environment.TickCount ^ Guid.NewGuid().GetHashCode());
        _landField = ParchmentMapEngine.GenerateFantasyMap(_currentMap, tpl, seed, populateFeatures: true);
        _terrain = ParchmentMapEngine.ExtractTerrainVectors(_currentMap, _landField);
        ClearSelection();
        RebuildPaperBitmap();
        RebuildVectorScene();
        _vm?.MarkDirty($"✦ 已生成全新中世纪手绘大陆（{_currentMap.Stamps.Count} 图元 · 可按 Ctrl+Z 撤销）");
    }

    private void ClearToOcean_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMap is null) return;
        PushUndoState();
        Array.Clear(_landField, 0, _landField.Length);
        _currentMap.EncodeLandField(_landField);
        _currentMap.Stamps.Clear();
        _currentMap.Paths.Clear();
        _currentMap.Labels.Clear();
        _currentMap.Anchors.Clear();
        _currentMap.Territories.Clear();
        _currentMap.Lakes.Clear();
        _currentMap.Bridges.Clear();
        _terrain = new CachedTerrainVectors();
        ClearSelection();
        RebuildVectorScene();
        _vm?.MarkDirty("✦ 已清空为纯海面牛皮纸，可使用「🏝 陆地画笔」自由绘制大陆");
    }

    // ==================== RIGHT PANEL LAYER & CARTOUCHE EVENTS ====================
    private void StylePackCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _currentMap is null) return;
        if (StylePackCombo.SelectedValue is string id)
        {
            _currentMap.StyleId = id;
            RebuildPaperBitmap();
            RebuildVectorScene();
            _vm?.MarkDirty();
        }
    }

    private void CartoucheText_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _currentMap is null) return;
        _currentMap.CartoucheTitle = CartoucheTitleBox.Text;
        _currentMap.CartoucheSubtitle = CartoucheSubtitleBox.Text;
        RebuildChromeLayer();
        _vm?.MarkDirty();
    }

    private void LayerToggle_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressUpdates || _currentMap is null) return;
        bool creaseChanged = _currentMap.ShowPaperCreases != (ChkPaperCreases.IsChecked == true);
        _currentMap.ShowBorderFrame = ChkBorderFrame.IsChecked == true;
        _currentMap.ShowPaperCreases = ChkPaperCreases.IsChecked == true;
        _currentMap.ShowSeaRipples = ChkSeaRipples.IsChecked == true;
        _currentMap.ShowCompassRose = ChkCompassRose.IsChecked == true;
        _currentMap.ShowRhumbLines = ChkRhumbLines.IsChecked == true;
        _currentMap.ShowScrollCartouche = ChkScrollCartouche.IsChecked == true;
        _currentMap.ShowTerritories = ChkTerritories.IsChecked == true;
        UpdateModeAndLayerButtons();

        if (creaseChanged) RebuildPaperBitmap();
        RebuildVectorScene();
        _vm?.MarkDirty();
    }

    // ==================== VIEWPORT ZOOM / FIT & KEYBOARD ====================
    public void FitToView()
    {
        double vw = ViewportHost.ActualWidth;
        double vh = ViewportHost.ActualHeight;
        if (vw < 80 || vh < 80) return;

        double scale = Math.Clamp(Math.Min((vw - 44) / ParchmentMap.LogicalWidth, (vh - 44) / ParchmentMap.LogicalHeight), 0.25, 2.0);
        MapScale.ScaleX = scale;
        MapScale.ScaleY = scale;
        MapTranslate.X = (vw - ParchmentMap.LogicalWidth * scale) * 0.5;
        MapTranslate.Y = (vh - ParchmentMap.LogicalHeight * scale) * 0.5;
        ZoomPercentText.Text = $"{(int)Math.Round(scale * 100)}%";
    }

    private void FitToView_Click(object sender, RoutedEventArgs e) => FitToView();
    private void ZoomIn_Click(object sender, RoutedEventArgs e) => ApplyZoom(MapScale.ScaleX * 1.2, new Point(ViewportHost.ActualWidth * 0.5, ViewportHost.ActualHeight * 0.5));
    private void ZoomOut_Click(object sender, RoutedEventArgs e) => ApplyZoom(MapScale.ScaleX / 1.2, new Point(ViewportHost.ActualWidth * 0.5, ViewportHost.ActualHeight * 0.5));

    private void MapStudio_KeyDown(object sender, KeyEventArgs e)
    {
        if (Keyboard.FocusedElement is TextBox) return;

        if (e.Key == Key.Z && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            Undo_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Y && Keyboard.Modifiers.HasFlag(ModifierKeys.Control))
        {
            Redo_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Delete && !_isExploreMode)
        {
            DeleteSelected_Click(sender, e);
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _draftPathPoints.Count >= 2)
        {
            CommitDraftPath();
            e.Handled = true;
        }
        else if (e.Key == Key.Enter && _draftTerritoryPoints.Count >= 2)
        {
            CommitDraftTerritory();
            e.Handled = true;
        }
        else if (e.Key == Key.OemOpenBrackets)
        {
            if (AdjustActiveBrushSize(-1, adjustSprayRadius: Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)))
                e.Handled = true;
        }
        else if (e.Key == Key.OemCloseBrackets)
        {
            if (AdjustActiveBrushSize(1, adjustSprayRadius: Keyboard.Modifiers.HasFlag(ModifierKeys.Alt)))
                e.Handled = true;
        }
        else if (e.Key == Key.Escape)
        {
            if (_draftPathPoints.Count > 0)
            {
                _draftPathPoints.Clear();
                InvalidateOverlay();
            }
            else if (_draftTerritoryPoints.Count > 0)
            {
                _draftTerritoryPoints.Clear();
                InvalidateOverlay();
            }
            else
            {
                ClearSelection();
            }
            e.Handled = true;
        }
    }

    // ==================== MAP STUDIO BETA PREVIEW GATE ====================
    private void ChkAcceptMapBeta_Changed(object sender, RoutedEventArgs e)
    {
        bool ok = ChkAcceptMapBeta.IsChecked == true;
        EnterMapBetaBtn.IsEnabled = ok;
        EnterMapBetaBtn.Opacity = ok ? 1.0 : 0.45;
    }

    private void EnterMapBeta_Click(object sender, RoutedEventArgs e)
    {
        if (ChkAcceptMapBeta.IsChecked != true) return;
        MapBetaOverlay.Visibility = Visibility.Collapsed;
    }

    private void CancelMapBeta_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is not null)
            _vm.ActiveSection = AppSection.Overview;
    }

    private void ShowMapBetaNotice_Click(object sender, RoutedEventArgs e)
    {
        MapBetaOverlay.Visibility = Visibility.Visible;
        ChkAcceptMapBeta.IsChecked = true;
    }

    // ==================== DUAL-TRACK ULTRA-HD EXPORT (TRUE SVG + 4x/6x/8x TILED PNG) ====================
    private void ExportMap_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMap is null || _vm is null) return;

        var optDlg = new ExportOptionsDialog(
            Loc.F("⤓ 极清导出地图 · {0}", _currentMap.Name),
            ParchmentMap.LogicalWidth,
            ParchmentMap.LogicalHeight)
        {
            Owner = Window.GetWindow(this)
        };

        if (optDlg.ShowDialog() != true) return;

        bool isSvg = optDlg.SelectedFormat == UltraHdExportFormat.Svg;
        var saveDlg = new SaveFileDialog
        {
            Title = isSvg ? Loc.Tr("导出真矢量手绘地图 (SVG)") : Loc.F("导出 {0}x 超清手绘地图 (PNG)", (int)optDlg.SelectedPngScale),
            Filter = isSvg ? Loc.Tr("真矢量 SVG 图像 (*.svg)|*.svg") : Loc.Tr("超清无损 PNG 图片 (*.png)|*.png"),
            FileName = isSvg
                ? $"{_currentMap.Name}_Vector.svg"
                : $"{_currentMap.Name}_{(int)optDlg.SelectedPngScale}x.png"
        };

        if (saveDlg.ShowDialog() != true) return;

        var oldCursor = Cursor;
        try
        {
            Cursor = Cursors.Wait;
            if (isSvg)
            {
                ParchmentMapExportService.ExportSvg(_currentMap, _terrain, saveDlg.FileName);
                _vm.StatusMessage = Loc.F("✦ 已导出真矢量地图：{0}", System.IO.Path.GetFileName(saveDlg.FileName));
                ExportFeedbackHelper.ShowExportSuccess(
                    Window.GetWindow(this),
                    saveDlg.FileName,
                    Loc.F("真矢量 SVG 地图已导出至：\n{0}\n\n（无论放大 10 倍还是 50 倍均保持刀刻级清晰！）", saveDlg.FileName),
                    "星图 · 极清导出成功");
            }
            else
            {
                double scale = optDlg.SelectedPngScale;
                ParchmentMapExportService.ExportUltraHdPng(_currentMap, _terrain, saveDlg.FileName, scale);
                int pw = (int)Math.Round(ParchmentMap.LogicalWidth * scale);
                int ph = (int)Math.Round(ParchmentMap.LogicalHeight * scale);
                _vm.StatusMessage = Loc.F("✦ 已导出 {0}x 超清地图（{1}×{2}）：{3}", (int)scale, pw, ph, System.IO.Path.GetFileName(saveDlg.FileName));
                ExportFeedbackHelper.ShowExportSuccess(
                    Window.GetWindow(this),
                    saveDlg.FileName,
                    Loc.F("{0}x 超清无损 PNG 地图（{1} × {2} px）已导出至：\n{3}", (int)scale, pw, ph, saveDlg.FileName),
                    "星图 · 极清导出成功");
            }
        }
        catch (Exception ex)
        {
            MessageBox.Show(Loc.F("导出失败：{0}", ex.Message), Loc.Tr("导出错误"), MessageBoxButton.OK, MessageBoxImage.Error);
        }
        finally
        {
            Cursor = oldCursor;
        }
    }

    private static double Dist(double x1, double y1, double x2, double y2)
        => Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
}
