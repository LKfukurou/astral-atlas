using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using StarAtlas.Helpers;
using StarAtlas.Models;
using StarAtlas.Services;
using StarAtlas.ViewModels;
using StarAtlas.Views.Dialogs;

namespace StarAtlas.Views;

public partial class MapStudioView
{
    private bool _isExploreMode;
    private bool _showLinkMarkers;
    private bool _showCharOverlay;
    private bool _showEventOverlay;

    // Remember Edit-mode toggle choices separately when toggling back from Explore mode
    private bool _editSavedLinkMarkers;
    private bool _editSavedCharOverlay;
    private bool _editSavedEventOverlay;

    private string _activeExploreFilter = "全部";
    private string _activeEventEraFilter = "ALL";
    private string _activeNewTerritoryColor = "#7C3A2D";

    private MapAnchorItem? _selAnchor;
    private MapTerritoryItem? _selTerritory;
    private readonly List<MapPoint> _draftTerritoryPoints = new();

    // Animated golden compass pulse for "Locate on Map" focus jumps
    private readonly DispatcherTimer _pulseTimer = new() { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch _pulseWatch = new();
    private Point? _pulseWorldTarget;

    // Cached screen hitboxes for clickable character medallions & event wax seals on overlay
    private readonly List<(Point WorldCenter, double Radius, CharacterProfile Character, MapLocationRef Location)> _charBadgeHits = new();
    private readonly List<(Point WorldCenter, double Radius, List<TimelineEvent> Events, MapLocationRef Location)> _eventBadgeHits = new();
    private readonly Dictionary<string, BitmapSource?> _avatarCache = new(StringComparer.OrdinalIgnoreCase);

    private void InitEcosystemFeatures()
    {
        _pulseTimer.Tick += (_, _) =>
        {
            if (!_pulseWatch.IsRunning || _pulseWatch.Elapsed.TotalSeconds > 2.3)
            {
                _pulseTimer.Stop();
                _pulseWatch.Stop();
                _pulseWorldTarget = null;
            }
            InvalidateOverlay();
        };
        Unloaded += (_, _) => _pulseTimer.Stop();

        BuildTerritoryColorSwatches();
        BuildExploreFilterChips();
        UpdateModeAndLayerButtons();
    }

    private void BuildTerritoryColorSwatches()
    {
        NewTerritoryColorSwatches.Children.Clear();
        SelTerrColorSwatches.Children.Clear();

        foreach (var (name, hex) in MapLinkService.AntiqueTerritoryPalette)
        {
            var col = (Color)ColorConverter.ConvertFromString(hex);

            Button MakeSwatch(Action onClick)
            {
                var btn = new Button
                {
                    Width = 22,
                    Height = 22,
                    Margin = new Thickness(0, 0, 6, 5),
                    Cursor = Cursors.Hand,
                    ToolTip = $"{name} ({hex})"
                };
                var tpl = new ControlTemplate(typeof(Button));
                var bd = new FrameworkElementFactory(typeof(Border));
                bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
                bd.SetValue(Border.BackgroundProperty, new SolidColorBrush(col));
                bd.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(180, 236, 220, 192)));
                bd.SetValue(Border.BorderThicknessProperty, new Thickness(1.4));
                tpl.VisualTree = bd;
                btn.Template = tpl;
                btn.Click += (_, _) => onClick();
                return btn;
            }

            NewTerritoryColorSwatches.Children.Add(MakeSwatch(() =>
            {
                _activeNewTerritoryColor = hex;
                InvalidateOverlay();
            }));

            SelTerrColorSwatches.Children.Add(MakeSwatch(() =>
            {
                if (_selTerritory is null) return;
                PushUndoState();
                _selTerritory.BorderColorHex = hex;
                RebuildContentLayer();
                InvalidateOverlay();
                _vm?.MarkDirty();
            }));
        }
    }

    private static readonly string[] ExploreFilterKeys = ["全部", "词条", "子图", "角色", "事件", "疆域"];

    private void BuildExploreFilterChips()
    {
        ExploreFilterChips.Children.Clear();
        foreach (var key in ExploreFilterKeys)
        {
            var btn = new Button
            {
                Content = key,
                Tag = key,
                Padding = new Thickness(8, 2.5, 8, 2.5),
                Margin = new Thickness(0, 0, 4, 4),
                FontSize = 10.8,
                Style = (Style)FindResource(key == _activeExploreFilter ? "GoldPrimaryButtonStyle" : "GhostButtonStyle")
            };
            btn.Click += (_, _) =>
            {
                _activeExploreFilter = key;
                foreach (var b in ExploreFilterChips.Children.OfType<Button>())
                    b.Style = (Style)FindResource(Equals(b.Tag, _activeExploreFilter) ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
                RefreshExploreDirectory();
            };
            ExploreFilterChips.Children.Add(btn);
        }
    }

    // ==================== DUAL MODE (EDIT / EXPLORE) & OVERLAY LAYER TOGGLES ====================
    private void ModeEdit_Click(object sender, RoutedEventArgs e) => SetExploreMode(false);
    private void ModeExplore_Click(object sender, RoutedEventArgs e) => SetExploreMode(true);

    private void SetExploreMode(bool explore)
    {
        if (_isExploreMode == explore)
        {
            UpdateModeAndLayerButtons();
            return;
        }

        if (_draftPathPoints.Count >= 2) CommitDraftPath();
        else _draftPathPoints.Clear();
        if (_draftTerritoryPoints.Count >= 2) CommitDraftTerritory();
        else _draftTerritoryPoints.Clear();

        if (explore)
        {
            _editSavedLinkMarkers = _showLinkMarkers;
            _editSavedCharOverlay = _showCharOverlay;
            _editSavedEventOverlay = _showEventOverlay;

            _isExploreMode = true;
            _activeTool = MapTool.Select;
            _showLinkMarkers = true;
            _showCharOverlay = true;
            _showEventOverlay = true;
            _rightPanelShowStamps = false;
        }
        else
        {
            _isExploreMode = false;
            _showLinkMarkers = _editSavedLinkMarkers;
            _showCharOverlay = _editSavedCharOverlay;
            _showEventOverlay = _editSavedEventOverlay;
        }

        HideHoverPopover();
        UpdateModeAndLayerButtons();
        UpdateToolButtonStyles();
        RefreshExploreDirectory();
        InvalidateOverlay();
    }

    private void UpdateModeAndLayerButtons()
    {
        if (!IsLoaded && ModeEditBtn is null) return;

        ModeEditBtn.Style = (Style)FindResource(!_isExploreMode ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        ModeExploreBtn.Style = (Style)FindResource(_isExploreMode ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");

        EditToolboxScroll.Visibility = _isExploreMode ? Visibility.Collapsed : Visibility.Visible;
        ExploreDirectoryPanel.Visibility = _isExploreMode ? Visibility.Visible : Visibility.Collapsed;
        GeneratorToolbarGroup.Visibility = _isExploreMode ? Visibility.Collapsed : Visibility.Visible;

        LayerLinksBtn.Style = (Style)FindResource(_showLinkMarkers ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        LayerCharsBtn.Style = (Style)FindResource(_showCharOverlay ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        LayerEventsBtn.Style = (Style)FindResource(_showEventOverlay ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        bool showTerr = _currentMap?.ShowTerritories ?? true;
        LayerTerritoriesBtn.Style = (Style)FindResource(showTerr ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");

        EventEraFilterCombo.Visibility = _showEventOverlay ? Visibility.Visible : Visibility.Collapsed;

        if (_isExploreMode)
        {
            RightPanelModeBar.Visibility = Visibility.Collapsed;
            RightStampLibraryPanel.Visibility = Visibility.Collapsed;
            RightInspectorScroll.Visibility = Visibility.Visible;
        }
    }

    private void LayerLinksToggle_Click(object sender, RoutedEventArgs e)
    {
        _showLinkMarkers = !_showLinkMarkers;
        if (!_isExploreMode) _editSavedLinkMarkers = _showLinkMarkers;
        if (!_showLinkMarkers) HideHoverPopover();
        UpdateModeAndLayerButtons();
        InvalidateOverlay();
    }

    private void LayerCharsToggle_Click(object sender, RoutedEventArgs e)
    {
        _showCharOverlay = !_showCharOverlay;
        if (!_isExploreMode) _editSavedCharOverlay = _showCharOverlay;
        UpdateModeAndLayerButtons();
        InvalidateOverlay();
    }

    private void LayerEventsToggle_Click(object sender, RoutedEventArgs e)
    {
        _showEventOverlay = !_showEventOverlay;
        if (!_isExploreMode) _editSavedEventOverlay = _showEventOverlay;
        RefreshEventEraFilterOptions();
        UpdateModeAndLayerButtons();
        InvalidateOverlay();
    }

    private void LayerTerritoriesToggle_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMap is null) return;
        _currentMap.ShowTerritories = !_currentMap.ShowTerritories;
        _suppressUpdates = true;
        ChkTerritories.IsChecked = _currentMap.ShowTerritories;
        _suppressUpdates = false;
        UpdateModeAndLayerButtons();
        RebuildContentLayer();
        InvalidateOverlay();
        _vm?.MarkDirty();
    }

    private void RefreshEventEraFilterOptions()
    {
        if (_vm?.CurrentWorld is null) return;
        _suppressUpdates = true;
        var opts = new List<SelectOption> { new("ALL", "全部纪元事件") };
        foreach (var era in _vm.CurrentWorld.Eras.OrderBy(e => e.Order))
            opts.Add(new SelectOption(era.Id, $"纪元：{era.Name}"));
        EventEraFilterCombo.ItemsSource = opts;
        if (!opts.Any(o => o.Key == _activeEventEraFilter))
            _activeEventEraFilter = "ALL";
        EventEraFilterCombo.SelectedValue = _activeEventEraFilter;
        _suppressUpdates = false;
    }

    private void EventEraFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates) return;
        _activeEventEraFilter = EventEraFilterCombo.SelectedValue as string ?? "ALL";
        InvalidateOverlay();
        RefreshExploreDirectory();
    }

    // ==================== MULTI-LEVEL SUB-MAP BREADCRUMB BAR ====================
    private void RefreshBreadcrumbs()
    {
        BreadcrumbPanel.Children.Clear();
        if (_vm?.CurrentWorld is null || _currentMap is null) return;

        var chain = MapLinkService.BuildBreadcrumbChain(_vm.CurrentWorld, _currentMap);
        for (int i = 0; i < chain.Count; i++)
        {
            var m = chain[i];
            bool isCurrent = i == chain.Count - 1;
            if (i > 0)
            {
                BreadcrumbPanel.Children.Add(new TextBlock
                {
                    Text = " › ",
                    FontSize = 11.5,
                    Foreground = (Brush)FindResource("TextMutedBrush"),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }

            if (isCurrent)
            {
                BreadcrumbPanel.Children.Add(new TextBlock
                {
                    Text = m.Name,
                    FontSize = 11.5,
                    FontWeight = FontWeights.SemiBold,
                    Foreground = (Brush)FindResource("GoldBrightBrush"),
                    VerticalAlignment = VerticalAlignment.Center
                });
            }
            else
            {
                var btn = new Button
                {
                    Content = m.Name,
                    Style = (Style)FindResource("GhostButtonStyle"),
                    Padding = new Thickness(7, 1.5, 7, 1.5),
                    FontSize = 11.2,
                    Cursor = Cursors.Hand,
                    ToolTip = $"返回上级舆图「{m.Name}」"
                };
                var targetMap = m;
                btn.Click += (_, _) => NavigateToSubOrParentMap(targetMap);
                BreadcrumbPanel.Children.Add(btn);
            }
        }

        if (chain.Count == 1 && !MapLinkService.HasChildMaps(_vm.CurrentWorld, _currentMap))
        {
            BreadcrumbPanel.Children.Add(new TextBlock
            {
                Text = "（选中地点可在右侧绑定下钻子地图）",
                FontSize = 10.5,
                Foreground = (Brush)FindResource("TextMutedBrush"),
                Margin = new Thickness(8, 0, 0, 0),
                VerticalAlignment = VerticalAlignment.Center
            });
        }
    }

    private void NavigateToSubOrParentMap(ParchmentMap target)
    {
        if (_vm?.CurrentWorld is null || ReferenceEquals(target, _currentMap)) return;
        _suppressUpdates = true;
        MapSelectorCombo.SelectedItem = target;
        _suppressUpdates = false;
        LoadMapIntoCanvas(target);
        _vm.StatusMessage = $"✦ 已切换至舆图「{target.Name}」";
    }

    // ==================== EXTERNAL FOCUS & ANIMATED COMPASS PULSE ====================
    private void OnMapFocusRequested(string mapId, double worldX, double worldY, string? elementId)
    {
        if (_vm?.CurrentWorld is null) return;
        var target = _vm.CurrentWorld.Maps.FirstOrDefault(m => m.Id == mapId);
        if (target is null) return;

        if (!ReferenceEquals(_currentMap, target))
        {
            _suppressUpdates = true;
            MapSelectorCombo.ItemsSource = null;
            MapSelectorCombo.ItemsSource = _vm.CurrentWorld.Maps;
            MapSelectorCombo.SelectedItem = target;
            _suppressUpdates = false;
            LoadMapIntoCanvas(target);
        }

        // Turn on link overlays so user clearly sees what they jumped to!
        _showLinkMarkers = true;
        _showCharOverlay = true;
        _showEventOverlay = true;
        UpdateModeAndLayerButtons();

        if (!string.IsNullOrWhiteSpace(elementId))
            SelectElementById(elementId);

        Dispatcher.BeginInvoke(DispatcherPriority.Loaded, () =>
        {
            FocusOnWorldPoint(worldX, worldY, targetScale: 1.75);
            TriggerCompassPulse(worldX, worldY);
        });
    }

    private void FocusOnWorldPoint(double worldX, double worldY, double targetScale = 1.65)
    {
        double vw = ViewportHost.ActualWidth;
        double vh = ViewportHost.ActualHeight;
        if (vw < 80 || vh < 80) return;

        double scale = Math.Clamp(targetScale, 0.45, 3.2);
        MapScale.ScaleX = scale;
        MapScale.ScaleY = scale;
        MapTranslate.X = vw * 0.5 - worldX * scale;
        MapTranslate.Y = vh * 0.5 - worldY * scale;
        ZoomPercentText.Text = $"{(int)Math.Round(scale * 100)}%";
    }

    private void TriggerCompassPulse(double worldX, double worldY)
    {
        _pulseWorldTarget = new Point(worldX, worldY);
        _pulseWatch.Restart();
        _pulseTimer.Start();
        InvalidateOverlay();
    }

    private void SelectElementById(string elementId)
    {
        if (_currentMap is null) return;
        var anchor = _currentMap.Anchors.FirstOrDefault(a => a.Id == elementId);
        if (anchor is not null) { SelectAnchor(anchor); return; }

        var label = _currentMap.Labels.FirstOrDefault(l => l.Id == elementId);
        if (label is not null) { SelectLabel(label); return; }

        var stamp = _currentMap.Stamps.FirstOrDefault(s => s.Id == elementId);
        if (stamp is not null) { SelectStamp(stamp); return; }

        var terr = _currentMap.Territories.FirstOrDefault(t => t.Id == elementId);
        if (terr is not null) { SelectTerritory(terr); return; }
    }

    // ==================== EXPLORE DIRECTORY PANEL ====================
    private void ExploreSearch_Changed(object sender, TextChangedEventArgs e) => RefreshExploreDirectory();

    private void RefreshExploreDirectory()
    {
        if (!_isExploreMode || _vm?.CurrentWorld is null || _currentMap is null) return;

        ExploreLocationList.Children.Clear();
        var world = _vm.CurrentWorld;
        string q = ExploreSearchBox.Text?.Trim() ?? string.Empty;

        var allLocs = MapLinkService.GetLocationsOnMap(world, _currentMap, onlyLinked: false);
        var filtered = new List<(MapLocationRef Loc, LoreEntry? Lore, List<MapCharacterPresence> Chars, List<TimelineEvent> Events)>();

        foreach (var loc in allLocs)
        {
            var lore = string.IsNullOrWhiteSpace(loc.LinkedLoreId)
                ? null
                : world.LoreEntries.FirstOrDefault(l => l.Id == loc.LinkedLoreId);
            var chars = loc.ElementKind == "territory"
                ? new List<MapCharacterPresence>()
                : MapLinkService.GetCharactersAtLocation(world, _currentMap.Id, loc.ElementId);
            var events = loc.ElementKind == "territory"
                ? new List<TimelineEvent>()
                : MapLinkService.GetEventsAtLocation(world, _currentMap.Id, loc.ElementId, loc.LinkedLoreId, _activeEventEraFilter);

            bool passFilter = _activeExploreFilter switch
            {
                "词条" => lore is not null,
                "子图" => !string.IsNullOrWhiteSpace(loc.LinkedChildMapId),
                "角色" => chars.Count > 0,
                "事件" => events.Count > 0,
                "疆域" => loc.ElementKind == "territory",
                _ => lore is not null || !string.IsNullOrWhiteSpace(loc.LinkedChildMapId)
                     || chars.Count > 0 || events.Count > 0 || loc.ElementKind is "anchor" or "territory" or "label"
            };
            if (!passFilter) continue;

            if (!string.IsNullOrWhiteSpace(q))
            {
                bool hit = loc.DisplayName.Contains(q, StringComparison.OrdinalIgnoreCase)
                    || (lore?.Title.Contains(q, StringComparison.OrdinalIgnoreCase) ?? false)
                    || chars.Any(c => c.Character.Name.Contains(q, StringComparison.OrdinalIgnoreCase))
                    || events.Any(ev => ev.Title.Contains(q, StringComparison.OrdinalIgnoreCase));
                if (!hit) continue;
            }

            filtered.Add((loc, lore, chars, events));
        }

        // Prioritize richly linked locations first
        filtered = filtered
            .OrderByDescending(x => (x.Lore is not null ? 2 : 0) + (!string.IsNullOrWhiteSpace(x.Loc.LinkedChildMapId) ? 2 : 0) + x.Chars.Count + x.Events.Count)
            .ThenBy(x => x.Loc.DisplayName)
            .ToList();

        ExploreCountBadge.Text = $"{filtered.Count} 处";

        if (filtered.Count == 0)
        {
            ExploreLocationList.Children.Add(new TextBlock
            {
                Text = "当前筛选下暂无地点。\n可在「🎨 创作」模式下选中任意城堡、地名、锚点或势力疆域并在右侧绑定词条、角色、事件或子地图。",
                FontSize = 11.2,
                Foreground = (Brush)FindResource("TextMutedBrush"),
                TextWrapping = TextWrapping.Wrap,
                LineHeight = 18,
                Margin = new Thickness(4, 12, 4, 0)
            });
            return;
        }

        foreach (var item in filtered)
        {
            var card = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(18, 26, 48)),
                BorderBrush = (Brush)FindResource("BorderSubtleBrush"),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(8),
                Padding = new Thickness(9, 7, 9, 7),
                Margin = new Thickness(0, 0, 0, 7),
                Cursor = Cursors.Hand
            };

            var stack = new StackPanel();
            var top = new DockPanel();
            top.Children.Add(new TextBlock
            {
                Text = item.Loc.KindTag,
                FontSize = 9.8,
                Foreground = (Brush)FindResource("TextMutedBrush"),
                VerticalAlignment = VerticalAlignment.Center
            });
            DockPanel.SetDock(top.Children[0], Dock.Right);
            top.Children.Add(new TextBlock
            {
                Text = item.Loc.DisplayName,
                FontSize = 12,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("GoldBrightBrush"),
                TextTrimming = TextTrimming.CharacterEllipsis
            });
            stack.Children.Add(top);

            var badges = new List<string>();
            if (item.Lore is not null) badges.Add($"◈ {item.Lore.Category}");
            if (!string.IsNullOrWhiteSpace(item.Loc.LinkedChildMapId)) badges.Add("↳ 子图");
            if (item.Chars.Count > 0) badges.Add($"👤 {item.Chars.Count}");
            if (item.Events.Count > 0) badges.Add($"⚔ {item.Events.Count}");
            if (badges.Count > 0)
            {
                stack.Children.Add(new TextBlock
                {
                    Text = string.Join(" · ", badges),
                    FontSize = 10.4,
                    Foreground = (Brush)FindResource("StarCyanBrush"),
                    Margin = new Thickness(0, 3, 0, 0),
                    TextTrimming = TextTrimming.CharacterEllipsis
                });
            }

            card.Child = stack;
            var captured = item.Loc;
            card.MouseLeftButtonUp += (_, ev) =>
            {
                SelectElementById(captured.ElementId);
                FocusOnWorldPoint(captured.X, captured.Y, targetScale: Math.Max(MapScale.ScaleX, 1.45));
                TriggerCompassPulse(captured.X, captured.Y);
                if (ev.ClickCount >= 2 && !string.IsNullOrWhiteSpace(captured.LinkedChildMapId))
                    TryDrillIntoChildMap(captured.LinkedChildMapId);
            };
            ExploreLocationList.Children.Add(card);
        }
    }

    // ==================== PLACE ANCHOR & DRAW TERRITORY TOOLS ====================
    private void PlaceNewAnchor(Point wp)
    {
        if (_currentMap is null) return;
        PushUndoState();
        string name = string.IsNullOrWhiteSpace(NewAnchorNameBox.Text) ? "新地点锚点" : NewAnchorNameBox.Text.Trim();
        var anchor = new MapAnchorItem
        {
            Name = name,
            X = Math.Clamp(wp.X, 42, ParchmentMap.LogicalWidth - 42),
            Y = Math.Clamp(wp.Y, 42, ParchmentMap.LogicalHeight - 42),
            IconKind = "Star"
        };
        _currentMap.Anchors.Add(anchor);
        _showLinkMarkers = true;
        if (!_isExploreMode) _editSavedLinkMarkers = true;
        UpdateModeAndLayerButtons();

        // Switch to Select tool immediately so user can bind Lore/Characters/Events/ChildMap in right inspector
        _activeTool = MapTool.Select;
        UpdateToolButtonStyles();
        SelectAnchor(anchor);
        _vm?.MarkDirty($"✦ 已放置地点锚点「{anchor.Name}」— 可在右侧绑定词条、角色、事件或子地图");
    }

    private void CommitDraftTerritory()
    {
        if (_currentMap is null || _draftTerritoryPoints.Count < 2)
        {
            _draftTerritoryPoints.Clear();
            return;
        }

        PushUndoState();
        bool closed = NewTerritoryClosedCheck.IsChecked == true && _draftTerritoryPoints.Count >= 3;
        string name = string.IsNullOrWhiteSpace(NewTerritoryNameBox.Text)
            ? $"势力疆域 {_currentMap.Territories.Count + 1}"
            : NewTerritoryNameBox.Text.Trim();

        var terr = new MapTerritoryItem
        {
            Name = name,
            BorderColorHex = _activeNewTerritoryColor,
            FillOpacity = closed ? 0.09 : 0.0,
            IsClosed = closed,
            Points = _draftTerritoryPoints.Select(p => new MapPoint(p.X, p.Y)).ToList()
        };
        _currentMap.Territories.Add(terr);
        _currentMap.ShowTerritories = true;
        _suppressUpdates = true;
        ChkTerritories.IsChecked = true;
        _suppressUpdates = false;

        _draftTerritoryPoints.Clear();
        _activeTool = MapTool.Select;
        UpdateModeAndLayerButtons();
        UpdateToolButtonStyles();
        SelectTerritory(terr);
        RebuildContentLayer();
        InvalidateOverlay();
        _vm?.MarkDirty($"🏴 已绘制势力疆域「{terr.Name}」— 可在右侧绑定「势力组织」词条");
    }

    private void FinishActiveTerritory_Click(object sender, RoutedEventArgs e) => CommitDraftTerritory();

    private void SelectAnchor(MapAnchorItem a)
    {
        _selKind = SelectionKind.Anchor;
        _selAnchor = a;
        _selStamp = null; _selLabel = null; _selPath = null; _selTerritory = null;
        RefreshSelectionInspector();
        InvalidateOverlay();
    }

    private void SelectTerritory(MapTerritoryItem t)
    {
        _selKind = SelectionKind.Territory;
        _selTerritory = t;
        _selStamp = null; _selLabel = null; _selPath = null; _selAnchor = null;
        RefreshSelectionInspector();
        InvalidateOverlay();
    }

    private bool TryDrillIntoChildMap(string? childMapId)
    {
        if (_vm?.CurrentWorld is null || string.IsNullOrWhiteSpace(childMapId)) return false;
        var child = _vm.CurrentWorld.Maps.FirstOrDefault(m => m.Id == childMapId);
        if (child is null) return false;
        if (string.IsNullOrWhiteSpace(child.ParentMapId) && _currentMap is not null && child.Id != _currentMap.Id)
            child.ParentMapId = _currentMap.Id;
        NavigateToSubOrParentMap(child);
        return true;
    }

    // ==================== ECOSYSTEM OVERLAY RENDERING (NEVER IN EXPORTS!) ====================
    private void DrawEcosystemOverlay(DrawingContext dc)
    {
        _charBadgeHits.Clear();
        _eventBadgeHits.Clear();
        if (_currentMap is null || _vm?.CurrentWorld is null) return;
        var world = _vm.CurrentWorld;

        // A. Draft Territory Preview
        if (_draftTerritoryPoints.Count > 0)
        {
            var pts = _draftTerritoryPoints.Select(p => new Point(p.X, p.Y)).ToList();
            if (_hoverWorld.HasValue) pts.Add(_hoverWorld.Value);
            var col = ParseHexColor(_activeNewTerritoryColor, Color.FromRgb(124, 58, 45));
            var g = new StreamGeometry();
            using (var ctx = g.Open())
            {
                ctx.BeginFigure(pts[0], NewTerritoryClosedCheck.IsChecked == true && pts.Count >= 3, NewTerritoryClosedCheck.IsChecked == true && pts.Count >= 3);
                for (int i = 1; i < pts.Count; i++) ctx.LineTo(pts[i], true, true);
            }
            var fill = NewTerritoryClosedCheck.IsChecked == true && pts.Count >= 3
                ? new SolidColorBrush(Color.FromArgb(28, col.R, col.G, col.B))
                : null;
            var pen = new Pen(new SolidColorBrush(Color.FromArgb(220, col.R, col.G, col.B)), 1.9)
            {
                DashStyle = new DashStyle([6, 3, 1.8, 3], 0)
            };
            dc.DrawGeometry(fill, pen, g);
            foreach (var p in _draftTerritoryPoints)
                dc.DrawEllipse(Brushes.Gold, new Pen(Brushes.Black, 1.2), new Point(p.X, p.Y), 3.8, 3.8);
        }

        // B. Selected Anchor / Territory halo
        if (_activeTool == MapTool.Select || _isExploreMode)
        {
            var goldPen = new Pen(new SolidColorBrush(Color.FromRgb(217, 165, 66)), 2.2)
            {
                DashStyle = new DashStyle([5, 3], 0)
            };
            if (_selKind == SelectionKind.Anchor && _selAnchor is not null)
            {
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(38, 217, 165, 66)), goldPen,
                    new Point(_selAnchor.X, _selAnchor.Y), 16, 16);
            }
            else if (_selKind == SelectionKind.Territory && _selTerritory is not null && _selTerritory.Points.Count >= 2)
            {
                var g = new StreamGeometry();
                using (var ctx = g.Open())
                {
                    ctx.BeginFigure(new Point(_selTerritory.Points[0].X, _selTerritory.Points[0].Y), false, _selTerritory.IsClosed);
                    for (int i = 1; i < _selTerritory.Points.Count; i++)
                        ctx.LineTo(new Point(_selTerritory.Points[i].X, _selTerritory.Points[i].Y), true, true);
                }
                dc.DrawGeometry(null, goldPen, g);
                foreach (var pt in _selTerritory.Points)
                    dc.DrawEllipse(Brushes.Gold, new Pen(new SolidColorBrush(Color.FromRgb(43, 30, 20)), 1.2), new Point(pt.X, pt.Y), 4.0, 4.0);
            }
        }

        if (!_showLinkMarkers && !_showCharOverlay && !_showEventOverlay && !_pulseWorldTarget.HasValue)
            return;

        var tf = new Typeface(new FontFamily("Segoe UI Symbol, Microsoft YaHei UI"), FontStyles.Normal, FontWeights.Bold, FontStretches.Normal);
        var darkInk = new SolidColorBrush(Color.FromRgb(38, 24, 14));
        var goldFill = new SolidColorBrush(Color.FromRgb(234, 198, 128));
        var goldBorder = new Pen(new SolidColorBrush(Color.FromRgb(217, 165, 66)), 1.5);
        var parchmentFill = new SolidColorBrush(Color.FromArgb(238, 242, 228, 198));
        var waxRedFill = new SolidColorBrush(Color.FromRgb(152, 42, 38));

        var allLocs = MapLinkService.GetLocationsOnMap(world, _currentMap, onlyLinked: false);

        foreach (var loc in allLocs)
        {
            if (loc.ElementKind == "territory") continue;

            bool hasLore = !string.IsNullOrWhiteSpace(loc.LinkedLoreId);
            bool hasChild = !string.IsNullOrWhiteSpace(loc.LinkedChildMapId);
            bool hasNote = !string.IsNullOrWhiteSpace(loc.Note);
            bool isAnchor = loc.ElementKind == "anchor";

            // 1. Subtle Antique Gold Star Badge on Anchors & Linked Stamps/Labels
            if (_showLinkMarkers && (isAnchor || hasLore || hasChild || hasNote))
            {
                Point badgePt = isAnchor
                    ? new Point(loc.X, loc.Y)
                    : new Point(loc.X + (loc.ElementKind == "stamp" ? 18 : 16), loc.Y - (loc.ElementKind == "stamp" ? 18 : 14));

                double r = isAnchor ? 9.5 : 7.5;
                dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(215, 22, 30, 52)), goldBorder, badgePt, r, r);

                string glyph = isAnchor
                    ? (_currentMap.Anchors.FirstOrDefault(a => a.Id == loc.ElementId)?.IconKind switch
                    {
                        "Region" => "◈",
                        "Secret" => "⚑",
                        _ => "✦"
                    })
                    : (hasChild ? "↳" : "✦");

                var ft = new FormattedText(glyph, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    tf, isAnchor ? 11.5 : 9.5, hasChild ? new SolidColorBrush(Color.FromRgb(94, 234, 212)) : goldFill, 1.25);
                dc.DrawText(ft, new Point(badgePt.X - ft.Width * 0.5, badgePt.Y - ft.Height * 0.52));

                // In Edit mode, show tiny soft name tag under anchors so author can recognize them effortlessly
                if (isAnchor && !string.IsNullOrWhiteSpace(loc.DisplayName))
                {
                    var nameFt = new FormattedText(loc.DisplayName, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                        tf, 9.5, darkInk, 1.25);
                    var pillRect = new Rect(badgePt.X - nameFt.Width * 0.5 - 5, badgePt.Y + r + 2, nameFt.Width + 10, nameFt.Height + 2);
                    dc.DrawRoundedRectangle(parchmentFill, new Pen(new SolidColorBrush(Color.FromArgb(140, 124, 92, 54)), 0.8), pillRect, 4, 4);
                    dc.DrawText(nameFt, new Point(pillRect.X + 5, pillRect.Y + 1));
                }
            }

            // 2. Character Avatar Medallions (Circular Star-Framed Badges!)
            if (_showCharOverlay)
            {
                var chars = MapLinkService.GetCharactersAtLocation(world, _currentMap.Id, loc.ElementId);
                if (chars.Count > 0)
                {
                    int showCount = Math.Min(chars.Count, 2);
                    for (int ci = 0; ci < showCount; ci++)
                    {
                        var ch = chars[ci].Character;
                        double ox = -20.0 + ci * 18.0;
                        double oy = -20.0;
                        var center = new Point(loc.X + ox, loc.Y + oy);
                        const double cr = 12.5;

                        DrawCharacterMedallion(dc, ch, center, cr, tf);
                        _charBadgeHits.Add((center, cr + 3, ch, loc));
                    }

                    if (chars.Count > showCount)
                    {
                        var extraCenter = new Point(loc.X - 20.0 + showCount * 18.0, loc.Y - 20.0);
                        dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(20, 29, 52)), goldBorder, extraCenter, 9.5, 9.5);
                        var plusFt = new FormattedText($"+{chars.Count - showCount}", CultureInfo.CurrentUICulture,
                            FlowDirection.LeftToRight, tf, 8.8, goldFill, 1.25);
                        dc.DrawText(plusFt, new Point(extraCenter.X - plusFt.Width * 0.5, extraCenter.Y - plusFt.Height * 0.5));
                    }
                }
            }

            // 3. Historical Event Wax-Seal Badges
            if (_showEventOverlay)
            {
                var events = MapLinkService.GetEventsAtLocation(world, _currentMap.Id, loc.ElementId, loc.LinkedLoreId, _activeEventEraFilter);
                if (events.Count > 0)
                {
                    var sealCenter = new Point(loc.X + 18, loc.Y + 14);
                    const double sr = 10.5;
                    dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(90, 20, 10, 8)), null, new Point(sealCenter.X + 1, sealCenter.Y + 1.5), sr, sr);
                    dc.DrawEllipse(waxRedFill, new Pen(goldFill, 1.4), sealCenter, sr, sr);
                    string label = events.Count > 1 ? $"{events.Count}" : "⚔";
                    var eft = new FormattedText(label, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                        tf, events.Count > 1 ? 9.5 : 10.5, parchmentFill, 1.25);
                    dc.DrawText(eft, new Point(sealCenter.X - eft.Width * 0.5, sealCenter.Y - eft.Height * 0.5));
                    _eventBadgeHits.Add((sealCenter, sr + 3, events, loc));
                }
            }
        }

        // C. Animated Golden Compass Focus Ripple (from reverse Locate jumps)
        if (_pulseWorldTarget.HasValue && _pulseWatch.IsRunning)
        {
            double elapsed = _pulseWatch.Elapsed.TotalSeconds;
            var pt = _pulseWorldTarget.Value;
            for (int ring = 0; ring < 2; ring++)
            {
                double phase = (elapsed * 1.15 + ring * 0.48) % 1.0;
                double rad = 12.0 + phase * 48.0;
                byte alpha = (byte)Math.Clamp((1.0 - phase) * 235.0, 0, 235);
                var pPen = new Pen(new SolidColorBrush(Color.FromArgb(alpha, 234, 193, 108)), 2.8 - phase * 1.4);
                dc.DrawEllipse(null, pPen, pt, rad, rad);
            }
            dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(60, 234, 193, 108)),
                new Pen(new SolidColorBrush(Color.FromRgb(234, 193, 108)), 1.6), pt, 10, 10);
        }
    }

    private void DrawCharacterMedallion(DrawingContext dc, CharacterProfile ch, Point center, double radius, Typeface tf)
    {
        var accent = ParseHexColor(ch.ThemeColor, Color.FromRgb(217, 182, 107));
        dc.DrawEllipse(new SolidColorBrush(Color.FromArgb(110, 0, 0, 0)), null,
            new Point(center.X + 1.2, center.Y + 1.8), radius + 1.0, radius + 1.0);

        var bmp = LoadCachedAvatar(ch.AvatarFile);
        if (bmp is not null)
        {
            var clip = new EllipseGeometry(center, radius - 1.2, radius - 1.2);
            dc.PushClip(clip);
            dc.DrawImage(bmp, new Rect(center.X - radius, center.Y - radius, radius * 2, radius * 2));
            dc.Pop();
            dc.DrawEllipse(null, new Pen(new SolidColorBrush(accent), 2.0), center, radius, radius);
        }
        else
        {
            dc.DrawEllipse(new SolidColorBrush(Color.FromRgb(22, 32, 58)),
                new Pen(new SolidColorBrush(accent), 2.0), center, radius, radius);
            string initial = string.IsNullOrWhiteSpace(ch.Name) ? "?" : ch.Name.Trim()[..1];
            var ft = new FormattedText(initial, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                tf, 11.0, new SolidColorBrush(accent), 1.25);
            dc.DrawText(ft, new Point(center.X - ft.Width * 0.5, center.Y - ft.Height * 0.52));
        }
    }

    private BitmapSource? LoadCachedAvatar(string? relPath)
    {
        if (string.IsNullOrWhiteSpace(relPath)) return null;
        string? full = ImagePathResolver.ResolveAbsolutePath?.Invoke(relPath);
        if (string.IsNullOrWhiteSpace(full) || !File.Exists(full)) return null;

        if (_avatarCache.TryGetValue(full, out var cached))
            return cached;

        try
        {
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.DecodePixelWidth = 64;
            bi.UriSource = new Uri(full, UriKind.Absolute);
            bi.EndInit();
            bi.Freeze();
            _avatarCache[full] = bi;
            return bi;
        }
        catch
        {
            _avatarCache[full] = null;
            return null;
        }
    }

    // ==================== FLOATING GRIMOIRE HOVER POPOVER ====================
    private void HideHoverPopover()
    {
        if (HoverPopoverCard is not null)
            HoverPopoverCard.Visibility = Visibility.Collapsed;
    }

    private void UpdateHoverPopover(Point viewportPt, Point worldPt)
    {
        if (_currentMap is null || _vm?.CurrentWorld is null || _isPanning || _isDraggingSelection || _isStrokeActive)
        {
            HideHoverPopover();
            return;
        }

        if (!_isExploreMode && (_activeTool != MapTool.Select || (!_showLinkMarkers && !_showCharOverlay && !_showEventOverlay)))
        {
            HideHoverPopover();
            return;
        }

        var world = _vm.CurrentWorld;

        // 1. Character Medallion hover
        if (_showCharOverlay)
        {
            var hitChar = _charBadgeHits.FirstOrDefault(h => Dist(worldPt.X, worldPt.Y, h.WorldCenter.X, h.WorldCenter.Y) <= h.Radius);
            if (hitChar.Character is not null)
            {
                ShowCharacterPopover(viewportPt, hitChar.Character, hitChar.Location);
                return;
            }
        }

        // 2. Event Wax Seal hover
        if (_showEventOverlay)
        {
            var hitEv = _eventBadgeHits.FirstOrDefault(h => Dist(worldPt.X, worldPt.Y, h.WorldCenter.X, h.WorldCenter.Y) <= h.Radius);
            if (hitEv.Events is not null && hitEv.Events.Count > 0)
            {
                ShowEventsPopover(viewportPt, hitEv.Events, hitEv.Location);
                return;
            }
        }

        // 3. Linked Anchor / Label / Stamp / Territory hover
        var hitLoc = HitTestLinkableLocation(worldPt);
        if (hitLoc is not null)
        {
            ShowLocationPopover(viewportPt, hitLoc);
            return;
        }

        HideHoverPopover();
    }

    private MapLocationRef? HitTestLinkableLocation(Point wp)
    {
        if (_currentMap is null || _vm?.CurrentWorld is null) return null;
        var world = _vm.CurrentWorld;

        // Anchors
        if (_showLinkMarkers)
        {
            var a = _currentMap.Anchors.FirstOrDefault(x => Dist(wp.X, wp.Y, x.X, x.Y) <= 16);
            if (a is not null)
                return new MapLocationRef(_currentMap.Id, _currentMap.Name, a.Id, "anchor", a.Name, a.X, a.Y, a.LinkedLoreId, a.LinkedChildMapId, a.LocationNote);
        }

        // Labels with any link or note
        for (int i = _currentMap.Labels.Count - 1; i >= 0; i--)
        {
            var l = _currentMap.Labels[i];
            if (!MapLinkService.HasAnyLink(world, _currentMap.Id, l.Id, l.LinkedLoreId, l.LinkedChildMapId)
                && string.IsNullOrWhiteSpace(l.LocationNote)) continue;
            double hw = Math.Max(34, l.Text.Length * (l.FontSize + l.LetterSpacing) * 0.36);
            double hh = l.FontSize * 0.95;
            if ((Math.Abs(wp.X - l.X) <= hw && Math.Abs(wp.Y - l.Y) <= hh) || Dist(wp.X, wp.Y, l.X + 16, l.Y - 14) <= 12)
                return new MapLocationRef(_currentMap.Id, _currentMap.Name, l.Id, "label", l.Text, l.X, l.Y, l.LinkedLoreId, l.LinkedChildMapId, l.LocationNote);
        }

        // Stamps with any link or custom name/note
        foreach (var s in _currentMap.Stamps.OrderByDescending(x => x.Y))
        {
            if (!MapLinkService.HasAnyLink(world, _currentMap.Id, s.Id, s.LinkedLoreId, s.LinkedChildMapId)
                && string.IsNullOrWhiteSpace(s.DisplayName) && string.IsNullOrWhiteSpace(s.LocationNote)) continue;
            double r = Math.Max(22, ParchmentStampArt.GetInfo(s.Kind).HitRadius * s.Scale);
            if (Dist(wp.X, wp.Y, s.X, s.Y) <= r || Dist(wp.X, wp.Y, s.X + 18, s.Y - 18) <= 12)
                return new MapLocationRef(_currentMap.Id, _currentMap.Name, s.Id, "stamp", MapLinkService.GetStampLocationTitle(s, world), s.X, s.Y, s.LinkedLoreId, s.LinkedChildMapId, s.LocationNote);
        }

        // Territories (border hover)
        if (_currentMap.ShowTerritories)
        {
            var t = _currentMap.Territories.FirstOrDefault(x => HitTestTerritoryBorder(x, wp, 11));
            if (t is not null)
            {
                var c = MapLinkService.GetTerritoryCentroid(t);
                return new MapLocationRef(_currentMap.Id, _currentMap.Name, t.Id, "territory", t.Name, c.X, c.Y, t.LinkedFactionLoreId, string.Empty, t.Note);
            }
        }

        return null;
    }

    private void ShowCharacterPopover(Point vp, CharacterProfile ch, MapLocationRef loc)
    {
        HoverTitleText.Text = ch.Name;
        HoverKindText.Text = "角色档案";
        HoverLoreSubtitle.Text = $"{ch.SubtitleDisplay} · 位于「{loc.DisplayName}」";
        HoverLoreSubtitle.Visibility = Visibility.Visible;

        var bmp = LoadCachedAvatar(ch.AvatarFile);
        if (bmp is not null)
        {
            HoverLoreThumb.Source = bmp;
            HoverLoreThumb.Visibility = Visibility.Visible;
        }
        else HoverLoreThumb.Visibility = Visibility.Collapsed;

        HoverSummaryText.Text = !string.IsNullOrWhiteSpace(ch.Quote) ? $"“{ch.Quote}”" : ch.Background;
        HoverSummaryText.Visibility = string.IsNullOrWhiteSpace(HoverSummaryText.Text) ? Visibility.Collapsed : Visibility.Visible;
        HoverMetaBadges.Children.Clear();
        HoverHintText.Text = "点击头像直达角色档案 →";
        PositionHoverPopover(vp);
    }

    private void ShowEventsPopover(Point vp, List<TimelineEvent> events, MapLocationRef loc)
    {
        var cal = _vm?.CurrentWorld.Calendars.FirstOrDefault(c => c.Id == _vm.CurrentWorld.ActiveCalendarId)
                  ?? _vm?.CurrentWorld.Calendars.FirstOrDefault();

        HoverTitleText.Text = events.Count == 1 ? events[0].Title : $"{loc.DisplayName} · {events.Count} 件历史事件";
        HoverKindText.Text = "编年史事件";
        HoverLoreSubtitle.Text = events.Count == 1
            ? $"{events[0].FormatDateForCalendar(cal)} · {events[0].Importance}"
            : $"发生地：{loc.DisplayName}";
        HoverLoreSubtitle.Visibility = Visibility.Visible;
        HoverLoreThumb.Visibility = Visibility.Collapsed;

        HoverSummaryText.Text = events.Count == 1 ? events[0].Summary : string.Empty;
        HoverSummaryText.Visibility = string.IsNullOrWhiteSpace(HoverSummaryText.Text) ? Visibility.Collapsed : Visibility.Visible;

        HoverMetaBadges.Children.Clear();
        foreach (var ev in events.Take(3))
        {
            HoverMetaBadges.Children.Add(new TextBlock
            {
                Text = $"⚔ {ev.FormatDateForCalendar(cal)} · {ev.Title}",
                FontSize = 10.8,
                Foreground = (Brush)FindResource("GoldPrimaryBrush"),
                TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 0, 2)
            });
        }

        HoverHintText.Text = events.Count == 1 ? "点击火漆印记直达时间轴事件 →" : "点击火漆印记在右侧查看全部事件";
        PositionHoverPopover(vp);
    }

    private void ShowLocationPopover(Point vp, MapLocationRef loc)
    {
        if (_vm?.CurrentWorld is null) return;
        var world = _vm.CurrentWorld;
        var lore = string.IsNullOrWhiteSpace(loc.LinkedLoreId)
            ? null
            : world.LoreEntries.FirstOrDefault(l => l.Id == loc.LinkedLoreId);

        HoverTitleText.Text = loc.DisplayName;
        HoverKindText.Text = loc.KindTag;

        if (lore is not null)
        {
            HoverLoreSubtitle.Text = $"◈ {lore.Category} · {lore.Title}";
            HoverLoreSubtitle.Visibility = Visibility.Visible;
            var img = LoadCachedAvatar(lore.ImageFile);
            if (img is not null)
            {
                HoverLoreThumb.Source = img;
                HoverLoreThumb.Visibility = Visibility.Visible;
            }
            else HoverLoreThumb.Visibility = Visibility.Collapsed;
        }
        else
        {
            HoverLoreSubtitle.Visibility = Visibility.Collapsed;
            HoverLoreThumb.Visibility = Visibility.Collapsed;
        }

        string summary = !string.IsNullOrWhiteSpace(loc.Note)
            ? loc.Note
            : (lore?.Summary ?? string.Empty);
        HoverSummaryText.Text = summary;
        HoverSummaryText.Visibility = string.IsNullOrWhiteSpace(summary) ? Visibility.Collapsed : Visibility.Visible;

        HoverMetaBadges.Children.Clear();
        if (!string.IsNullOrWhiteSpace(loc.LinkedChildMapId))
        {
            var child = world.Maps.FirstOrDefault(m => m.Id == loc.LinkedChildMapId);
            if (child is not null)
            {
                HoverMetaBadges.Children.Add(new TextBlock
                {
                    Text = $"↳ 子地图：{child.Name}",
                    FontSize = 10.8,
                    Foreground = (Brush)FindResource("StarCyanBrush"),
                    Margin = new Thickness(0, 0, 0, 2)
                });
            }
        }

        if (loc.ElementKind != "territory")
        {
            var chars = MapLinkService.GetCharactersAtLocation(world, loc.MapId, loc.ElementId);
            if (chars.Count > 0)
            {
                HoverMetaBadges.Children.Add(new TextBlock
                {
                    Text = $"👤 角色：{string.Join("、", chars.Take(3).Select(c => c.Character.Name))}{(chars.Count > 3 ? $" 等{chars.Count}人" : "")}",
                    FontSize = 10.6,
                    Foreground = (Brush)FindResource("GoldPrimaryBrush"),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 0, 0, 2)
                });
            }
            var events = MapLinkService.GetEventsAtLocation(world, loc.MapId, loc.ElementId, loc.LinkedLoreId, _activeEventEraFilter);
            if (events.Count > 0)
            {
                HoverMetaBadges.Children.Add(new TextBlock
                {
                    Text = $"⚔ 历史事件：{events.Count} 件（{events[0].Title}）",
                    FontSize = 10.6,
                    Foreground = new SolidColorBrush(Color.FromRgb(244, 162, 152)),
                    TextTrimming = TextTrimming.CharacterEllipsis,
                    Margin = new Thickness(0, 0, 0, 2)
                });
            }
        }

        HoverHintText.Text = !string.IsNullOrWhiteSpace(loc.LinkedChildMapId)
            ? "单击查看详情 · 双击直接下钻进入子地图 ↳"
            : "单击选中并在右侧查看/跳转全部关联设定";
        PositionHoverPopover(vp);
    }

    private void PositionHoverPopover(Point vp)
    {
        HoverPopoverCard.Visibility = Visibility.Visible;
        HoverPopoverCard.Measure(new Size(300, 400));
        double w = Math.Max(220, HoverPopoverCard.DesiredSize.Width);
        double h = Math.Max(90, HoverPopoverCard.DesiredSize.Height);

        double x = vp.X + 18;
        double y = vp.Y + 18;
        if (x + w + 16 > ViewportHost.ActualWidth) x = Math.Max(12, vp.X - w - 18);
        if (y + h + 16 > ViewportHost.ActualHeight) y = Math.Max(12, vp.Y - h - 18);

        Canvas.SetLeft(HoverPopoverCard, x);
        Canvas.SetTop(HoverPopoverCard, y);
    }

    // ==================== RIGHT ECOSYSTEM LINKING INSPECTOR ====================
    private (string ElementId, string DisplayName, string LinkedLoreId, string LinkedChildMapId, string Note)? GetSelectedLinkableInfo()
    {
        if (_vm?.CurrentWorld is null) return null;
        return _selKind switch
        {
            SelectionKind.Stamp when _selStamp is not null =>
                (_selStamp.Id, MapLinkService.GetStampLocationTitle(_selStamp, _vm.CurrentWorld), _selStamp.LinkedLoreId, _selStamp.LinkedChildMapId, _selStamp.LocationNote),
            SelectionKind.Label when _selLabel is not null =>
                (_selLabel.Id, _selLabel.Text, _selLabel.LinkedLoreId, _selLabel.LinkedChildMapId, _selLabel.LocationNote),
            SelectionKind.Anchor when _selAnchor is not null =>
                (_selAnchor.Id, _selAnchor.Name, _selAnchor.LinkedLoreId, _selAnchor.LinkedChildMapId, _selAnchor.LocationNote),
            _ => null
        };
    }

    private void RefreshEcosystemLinkInspector()
    {
        if (_vm?.CurrentWorld is null || _currentMap is null)
        {
            EcosystemLinkSection.Visibility = Visibility.Collapsed;
            return;
        }

        var info = GetSelectedLinkableInfo();
        if (!info.HasValue)
        {
            EcosystemLinkSection.Visibility = Visibility.Collapsed;
            return;
        }

        EcosystemLinkSection.Visibility = Visibility.Visible;
        var world = _vm.CurrentWorld;
        var (elemId, dispName, linkedLoreId, linkedChildId, note) = info.Value;

        SelStampNameRow.Visibility = _selKind == SelectionKind.Stamp ? Visibility.Visible : Visibility.Collapsed;
        if (_selKind == SelectionKind.Stamp && _selStamp is not null)
            SelStampNameBox.Text = _selStamp.DisplayName;

        // 1. Lore dropdown
        var loreOpts = new List<SelectOption> { new("", "（未关联设定词条）") };
        foreach (var l in world.LoreEntries.OrderBy(x => x.Category == "地理疆域" ? 0 : (x.Category == "势力组织" ? 1 : 2)).ThenBy(x => x.Title))
            loreOpts.Add(new SelectOption(l.Id, $"[{l.Category}] {l.Title}"));
        SelLinkLoreCombo.ItemsSource = loreOpts;
        SelLinkLoreCombo.SelectedValue = loreOpts.Any(o => o.Key == linkedLoreId) ? linkedLoreId : "";
        OpenLinkedLoreBtn.IsEnabled = !string.IsNullOrWhiteSpace(linkedLoreId);

        // 2. Child map dropdown (exclude current map to avoid self-loop)
        var mapOpts = new List<SelectOption> { new("", "（无下钻子地图）") };
        foreach (var m in world.Maps.Where(m => m.Id != _currentMap.Id))
            mapOpts.Add(new SelectOption(m.Id, m.Name));
        SelLinkChildMapCombo.ItemsSource = mapOpts;
        SelLinkChildMapCombo.SelectedValue = mapOpts.Any(o => o.Key == linkedChildId) ? linkedChildId : "";
        EnterChildMapBtn.IsEnabled = !string.IsNullOrWhiteSpace(linkedChildId);

        // 3. Characters located here
        SelLocCharsPanel.Children.Clear();
        var charsHere = MapLinkService.GetCharactersAtLocation(world, _currentMap.Id, elemId);
        if (charsHere.Count == 0)
        {
            SelLocCharsPanel.Children.Add(new TextBlock
            {
                Text = "暂无关联角色",
                FontSize = 10.8,
                Foreground = (Brush)FindResource("TextMutedBrush")
            });
        }
        else
        {
            foreach (var cp in charsHere)
            {
                var chip = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(40, 217, 182, 107)),
                    BorderBrush = (Brush)FindResource("BorderGoldSoftBrush"),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(7, 2.5, 5, 2.5),
                    Margin = new Thickness(0, 0, 5, 5)
                };
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                var jumpBtn = new Button
                {
                    Content = $"{cp.Character.Name}（{cp.RoleTag}）",
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = (Brush)FindResource("GoldBrightBrush"),
                    FontSize = 10.8,
                    Padding = new Thickness(0),
                    Cursor = Cursors.Hand
                };
                var targetCh = cp.Character;
                jumpBtn.Click += (_, _) => _vm.NavigateToCharacter(targetCh.Id);
                var removeBtn = new Button
                {
                    Content = "×",
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = (Brush)FindResource("TextMutedBrush"),
                    FontSize = 11,
                    Padding = new Thickness(4, 0, 1, 0),
                    Cursor = Cursors.Hand,
                    ToolTip = "取消此地点关联"
                };
                removeBtn.Click += (_, _) =>
                {
                    if (targetCh.HomeMapId == _currentMap.Id && targetCh.HomeLocationId == elemId)
                    {
                        targetCh.HomeMapId = ""; targetCh.HomeLocationId = ""; targetCh.HomeLocationName = "";
                    }
                    if (targetCh.ResidenceMapId == _currentMap.Id && targetCh.ResidenceLocationId == elemId)
                    {
                        targetCh.ResidenceMapId = ""; targetCh.ResidenceLocationId = ""; targetCh.ResidenceLocationName = "";
                    }
                    RefreshSelectionInspector();
                    RefreshExploreDirectory();
                    InvalidateOverlay();
                    _vm.MarkDirty($"✦ 已解除角色「{targetCh.Name}」的地点关联");
                };
                sp.Children.Add(jumpBtn);
                sp.Children.Add(removeBtn);
                chip.Child = sp;
                SelLocCharsPanel.Children.Add(chip);
            }
        }
        SelAttachCharCombo.ItemsSource = world.Characters.ToList();
        if (world.Characters.Count > 0 && SelAttachCharCombo.SelectedItem is null)
            SelAttachCharCombo.SelectedIndex = 0;

        // 4. Timeline Events occurring here
        SelLocEventsPanel.Children.Clear();
        var eventsHere = MapLinkService.GetEventsAtLocation(world, _currentMap.Id, elemId, linkedLoreId);
        if (eventsHere.Count == 0)
        {
            SelLocEventsPanel.Children.Add(new TextBlock
            {
                Text = "暂无关联历史事件",
                FontSize = 10.8,
                Foreground = (Brush)FindResource("TextMutedBrush")
            });
        }
        else
        {
            foreach (var evItem in eventsHere)
            {
                bool isDirect = evItem.MapId == _currentMap.Id && evItem.MapLocationId == elemId;
                var chip = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(42, 180, 70, 62)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(140, 224, 120, 108)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(10),
                    Padding = new Thickness(7, 2.5, 5, 2.5),
                    Margin = new Thickness(0, 0, 5, 5)
                };
                var sp = new StackPanel { Orientation = Orientation.Horizontal };
                var jumpBtn = new Button
                {
                    Content = isDirect ? $"⚔ {evItem.Title}" : $"◈ {evItem.Title}",
                    Background = Brushes.Transparent,
                    BorderThickness = new Thickness(0),
                    Foreground = new SolidColorBrush(Color.FromRgb(252, 210, 200)),
                    FontSize = 10.8,
                    Padding = new Thickness(0),
                    Cursor = Cursors.Hand,
                    ToolTip = isDirect ? "点击跳转时间轴事件" : "通过关联词条自动匹配，点击跳转时间轴事件"
                };
                var targetEv = evItem;
                jumpBtn.Click += (_, _) => _vm.NavigateToEvent(targetEv.Id);
                sp.Children.Add(jumpBtn);

                if (isDirect)
                {
                    var removeBtn = new Button
                    {
                        Content = "×",
                        Background = Brushes.Transparent,
                        BorderThickness = new Thickness(0),
                        Foreground = (Brush)FindResource("TextMutedBrush"),
                        FontSize = 11,
                        Padding = new Thickness(4, 0, 1, 0),
                        Cursor = Cursors.Hand,
                        ToolTip = "解除事件地点绑定"
                    };
                    removeBtn.Click += (_, _) =>
                    {
                        targetEv.MapId = ""; targetEv.MapLocationId = ""; targetEv.MapLocationName = "";
                        RefreshSelectionInspector();
                        RefreshExploreDirectory();
                        InvalidateOverlay();
                        _vm.MarkDirty($"✦ 已解除事件「{targetEv.Title}」的地点绑定");
                    };
                    sp.Children.Add(removeBtn);
                }

                chip.Child = sp;
                SelLocEventsPanel.Children.Add(chip);
            }
        }
        SelAttachEventCombo.ItemsSource = world.TimelineEvents.OrderBy(e => e.BaseYear).ThenBy(e => e.Order).ToList();
        if (world.TimelineEvents.Count > 0 && SelAttachEventCombo.SelectedItem is null)
            SelAttachEventCombo.SelectedIndex = 0;

        // 5. Location note
        SelLocNoteBox.Text = note;
    }

    private void RefreshTerritoryInspector()
    {
        if (_selTerritory is null || _vm?.CurrentWorld is null) return;
        SelTerrNameBox.Text = _selTerritory.Name;
        SelTerrOpacitySlider.Value = Math.Round(_selTerritory.FillOpacity * 100.0);
        SelTerrOpacityVal.Text = $"{(int)Math.Round(_selTerritory.FillOpacity * 100.0)}%";
        SelTerrClosedCheck.IsChecked = _selTerritory.IsClosed;
        SelTerrNoteBox.Text = _selTerritory.Note;

        var factionOpts = new List<SelectOption> { new("", "（未绑定势力词条）") };
        foreach (var l in _vm.CurrentWorld.LoreEntries.OrderBy(x => x.Category == "势力组织" ? 0 : 1).ThenBy(x => x.Title))
            factionOpts.Add(new SelectOption(l.Id, $"[{l.Category}] {l.Title}"));
        SelTerrFactionCombo.ItemsSource = factionOpts;
        SelTerrFactionCombo.SelectedValue = factionOpts.Any(o => o.Key == _selTerritory.LinkedFactionLoreId)
            ? _selTerritory.LinkedFactionLoreId
            : "";
    }

    // ==================== INSPECTOR EVENT HANDLERS ====================
    private void SelAnchorName_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _selAnchor is null) return;
        _selAnchor.Name = SelAnchorNameBox.Text;
        InvalidateOverlay();
        RefreshExploreDirectory();
        _vm?.MarkDirty();
    }

    private void SelAnchorIcon_Click(object sender, RoutedEventArgs e)
    {
        if (_selAnchor is null || sender is not Button btn || btn.Tag is not string icon) return;
        _selAnchor.IconKind = icon;
        AnchorIconStarBtn.Style = (Style)FindResource(icon == "Star" ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        AnchorIconRegionBtn.Style = (Style)FindResource(icon == "Region" ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        AnchorIconSecretBtn.Style = (Style)FindResource(icon == "Secret" ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        InvalidateOverlay();
        _vm?.MarkDirty();
    }

    private void SelLocMeta_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates) return;
        if (_selKind == SelectionKind.Stamp && _selStamp is not null)
        {
            _selStamp.DisplayName = SelStampNameBox.Text;
            _selStamp.LocationNote = SelLocNoteBox.Text;
        }
        else if (_selKind == SelectionKind.Label && _selLabel is not null)
        {
            _selLabel.LocationNote = SelLocNoteBox.Text;
        }
        else if (_selKind == SelectionKind.Anchor && _selAnchor is not null)
        {
            _selAnchor.LocationNote = SelLocNoteBox.Text;
        }
        InvalidateOverlay();
        RefreshExploreDirectory();
        _vm?.MarkDirty();
    }

    private void SelLinkLore_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates) return;
        string id = SelLinkLoreCombo.SelectedValue as string ?? string.Empty;
        if (_selKind == SelectionKind.Stamp && _selStamp is not null) _selStamp.LinkedLoreId = id;
        else if (_selKind == SelectionKind.Label && _selLabel is not null) _selLabel.LinkedLoreId = id;
        else if (_selKind == SelectionKind.Anchor && _selAnchor is not null) _selAnchor.LinkedLoreId = id;

        OpenLinkedLoreBtn.IsEnabled = !string.IsNullOrWhiteSpace(id);
        if (!string.IsNullOrWhiteSpace(id) && !_showLinkMarkers)
        {
            _showLinkMarkers = true;
            if (!_isExploreMode) _editSavedLinkMarkers = true;
            UpdateModeAndLayerButtons();
        }
        RefreshSelectionInspector();
        RefreshExploreDirectory();
        InvalidateOverlay();
        _vm?.MarkDirty("✦ 已更新地点设定词条关联");
    }

    private void QuickCreateLinkedLore_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.CurrentWorld is null) return;
        var info = GetSelectedLinkableInfo();
        if (!info.HasValue) return;

        string title = string.IsNullOrWhiteSpace(info.Value.DisplayName) ? "新地理词条" : info.Value.DisplayName;
        var existing = _vm.CurrentWorld.LoreEntries.FirstOrDefault(l => string.Equals(l.Title.Trim(), title, StringComparison.OrdinalIgnoreCase));
        var lore = existing ?? _vm.CreateLore("地理疆域", title, navigate: false);

        if (_selKind == SelectionKind.Stamp && _selStamp is not null) _selStamp.LinkedLoreId = lore.Id;
        else if (_selKind == SelectionKind.Label && _selLabel is not null) _selLabel.LinkedLoreId = lore.Id;
        else if (_selKind == SelectionKind.Anchor && _selAnchor is not null) _selAnchor.LinkedLoreId = lore.Id;

        _showLinkMarkers = true;
        if (!_isExploreMode) _editSavedLinkMarkers = true;
        UpdateModeAndLayerButtons();
        RefreshSelectionInspector();
        RefreshExploreDirectory();
        InvalidateOverlay();
        _vm.MarkDirty(existing is null ? $"✦ 已在设定集新建「{lore.Title}」并绑定到此地点" : $"✦ 已自动关联已有词条「{lore.Title}」");
    }

    private void OpenLinkedLore_Click(object sender, RoutedEventArgs e)
    {
        var info = GetSelectedLinkableInfo();
        if (info.HasValue && !string.IsNullOrWhiteSpace(info.Value.LinkedLoreId))
            _vm?.NavigateToLore(info.Value.LinkedLoreId);
    }

    private void SelLinkChildMap_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.CurrentWorld is null || _currentMap is null) return;
        string childId = SelLinkChildMapCombo.SelectedValue as string ?? string.Empty;
        if (_selKind == SelectionKind.Stamp && _selStamp is not null) _selStamp.LinkedChildMapId = childId;
        else if (_selKind == SelectionKind.Label && _selLabel is not null) _selLabel.LinkedChildMapId = childId;
        else if (_selKind == SelectionKind.Anchor && _selAnchor is not null) _selAnchor.LinkedChildMapId = childId;

        if (!string.IsNullOrWhiteSpace(childId))
        {
            var child = _vm.CurrentWorld.Maps.FirstOrDefault(m => m.Id == childId);
            if (child is not null && string.IsNullOrWhiteSpace(child.ParentMapId))
                child.ParentMapId = _currentMap.Id;
            _showLinkMarkers = true;
            if (!_isExploreMode) _editSavedLinkMarkers = true;
            UpdateModeAndLayerButtons();
        }

        EnterChildMapBtn.IsEnabled = !string.IsNullOrWhiteSpace(childId);
        RefreshBreadcrumbs();
        RefreshExploreDirectory();
        InvalidateOverlay();
        _vm.MarkDirty("✦ 已更新下钻子地图绑定");
    }

    private void QuickCreateChildMap_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.CurrentWorld is null || _currentMap is null) return;
        var info = GetSelectedLinkableInfo();
        if (!info.HasValue) return;

        string locName = string.IsNullOrWhiteSpace(info.Value.DisplayName) ? "区域" : info.Value.DisplayName;
        var child = new ParchmentMap
        {
            Name = $"{locName} · 区域详图",
            CartoucheTitle = $"{locName}详图",
            CartoucheSubtitle = "REGIONAL ATLAS",
            ParentMapId = _currentMap.Id,
            BiomeDensity = _currentMap.BiomeDensity,
            Seed = Math.Abs(Environment.TickCount ^ Guid.NewGuid().GetHashCode())
        };
        ParchmentMapEngine.GenerateFantasyMap(child, "FjordPeninsula", child.Seed, populateFeatures: true);
        _vm.CurrentWorld.Maps.Add(child);

        if (_selKind == SelectionKind.Stamp && _selStamp is not null) _selStamp.LinkedChildMapId = child.Id;
        else if (_selKind == SelectionKind.Label && _selLabel is not null) _selLabel.LinkedChildMapId = child.Id;
        else if (_selKind == SelectionKind.Anchor && _selAnchor is not null) _selAnchor.LinkedChildMapId = child.Id;

        _showLinkMarkers = true;
        if (!_isExploreMode) _editSavedLinkMarkers = true;
        UpdateModeAndLayerButtons();
        RefreshSelectionInspector();
        RefreshBreadcrumbs();
        RefreshExploreDirectory();
        InvalidateOverlay();
        _vm.MarkDirty($"🗺 已创建并绑定下钻子地图「{child.Name}」— 双击地点或点「进入 ↳」即可下钻");
    }

    private void EnterChildMap_Click(object sender, RoutedEventArgs e)
    {
        var info = GetSelectedLinkableInfo();
        if (info.HasValue)
            TryDrillIntoChildMap(info.Value.LinkedChildMapId);
    }

    private void AttachCharHome_Click(object sender, RoutedEventArgs e) => AttachSelectedChar(isResidence: false);
    private void AttachCharResidence_Click(object sender, RoutedEventArgs e) => AttachSelectedChar(isResidence: true);

    private void AttachSelectedChar(bool isResidence)
    {
        if (_currentMap is null || _vm is null || SelAttachCharCombo.SelectedItem is not CharacterProfile ch) return;
        var info = GetSelectedLinkableInfo();
        if (!info.HasValue) return;

        if (isResidence)
        {
            ch.ResidenceMapId = _currentMap.Id;
            ch.ResidenceLocationId = info.Value.ElementId;
            ch.ResidenceLocationName = $"{_currentMap.Name} · {info.Value.DisplayName}";
        }
        else
        {
            ch.HomeMapId = _currentMap.Id;
            ch.HomeLocationId = info.Value.ElementId;
            ch.HomeLocationName = $"{_currentMap.Name} · {info.Value.DisplayName}";
        }

        _showCharOverlay = true;
        if (!_isExploreMode) _editSavedCharOverlay = true;
        UpdateModeAndLayerButtons();
        RefreshSelectionInspector();
        RefreshExploreDirectory();
        InvalidateOverlay();
        _vm.MarkDirty($"👤 已将「{info.Value.DisplayName}」设为 {ch.Name} 的{(isResidence ? "常驻地" : "故乡")}");
    }

    private void AttachEventHere_Click(object sender, RoutedEventArgs e)
    {
        if (_currentMap is null || _vm is null || SelAttachEventCombo.SelectedItem is not TimelineEvent ev) return;
        var info = GetSelectedLinkableInfo();
        if (!info.HasValue) return;

        ev.MapId = _currentMap.Id;
        ev.MapLocationId = info.Value.ElementId;
        ev.MapLocationName = $"{_currentMap.Name} · {info.Value.DisplayName}";

        _showEventOverlay = true;
        if (!_isExploreMode) _editSavedEventOverlay = true;
        RefreshEventEraFilterOptions();
        UpdateModeAndLayerButtons();
        RefreshSelectionInspector();
        RefreshExploreDirectory();
        InvalidateOverlay();
        _vm.MarkDirty($"⚔ 已将历史事件「{ev.Title}」发生地绑定到「{info.Value.DisplayName}」");
    }

    // Territory inspector handlers
    private void SelTerrField_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _selTerritory is null) return;
        _selTerritory.Name = SelTerrNameBox.Text;
        _selTerritory.Note = SelTerrNoteBox.Text;
        RefreshExploreDirectory();
        _vm?.MarkDirty();
    }

    private void SelTerrFaction_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _selTerritory is null) return;
        _selTerritory.LinkedFactionLoreId = SelTerrFactionCombo.SelectedValue as string ?? string.Empty;
        RefreshExploreDirectory();
        _vm?.MarkDirty();
    }

    private void QuickCreateTerrFaction_Click(object sender, RoutedEventArgs e)
    {
        if (_selTerritory is null || _vm?.CurrentWorld is null) return;
        string title = string.IsNullOrWhiteSpace(_selTerritory.Name) ? "新势力组织" : _selTerritory.Name.Trim();
        var existing = _vm.CurrentWorld.LoreEntries.FirstOrDefault(l => string.Equals(l.Title.Trim(), title, StringComparison.OrdinalIgnoreCase));
        var lore = existing ?? _vm.CreateLore("势力组织", title, navigate: false);
        _selTerritory.LinkedFactionLoreId = lore.Id;
        RefreshSelectionInspector();
        RefreshExploreDirectory();
        _vm.MarkDirty($"🏴 已将疆域绑定到势力词条「{lore.Title}」");
    }

    private void OpenTerrFactionLore_Click(object sender, RoutedEventArgs e)
    {
        if (_selTerritory is not null && !string.IsNullOrWhiteSpace(_selTerritory.LinkedFactionLoreId))
            _vm?.NavigateToLore(_selTerritory.LinkedFactionLoreId);
    }

    private void SelTerrOpacity_Changed(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressUpdates || _selTerritory is null) return;
        _selTerritory.FillOpacity = SelTerrOpacitySlider.Value / 100.0;
        SelTerrOpacityVal.Text = $"{(int)Math.Round(SelTerrOpacitySlider.Value)}%";
        RebuildContentLayer();
        _vm?.MarkDirty();
    }

    private void SelTerrClosed_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressUpdates || _selTerritory is null) return;
        _selTerritory.IsClosed = SelTerrClosedCheck.IsChecked == true;
        RebuildContentLayer();
        InvalidateOverlay();
        _vm?.MarkDirty();
    }

    private static bool HitTestTerritoryBorder(MapTerritoryItem t, Point p, double tol)
    {
        if (t.Points.Count < 2) return false;
        int n = t.Points.Count;
        int segs = t.IsClosed ? n : n - 1;
        for (int i = 0; i < segs; i++)
        {
            var a = t.Points[i];
            var b = t.Points[(i + 1) % n];
            if (DistPointToSegment(p, new Point(a.X, a.Y), new Point(b.X, b.Y)) <= tol)
                return true;
        }
        return false;
    }

    private static Color ParseHexColor(string? hex, Color fallback)
    {
        try
        {
            if (!string.IsNullOrWhiteSpace(hex))
                return (Color)ColorConverter.ConvertFromString(hex);
        }
        catch { }
        return fallback;
    }
}
