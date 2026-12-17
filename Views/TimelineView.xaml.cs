using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using StarAtlas.Models;
using StarAtlas.Services;
using StarAtlas.ViewModels;
using StarAtlas.Views.Dialogs;

namespace StarAtlas.Views;

public partial class TimelineView : UserControl
{
    private MainViewModel? _vm;
    private bool _suppressUpdates;
    private bool _hasFittedOnce;
    private string _activeEraFilterId = "ALL";
    private string _activeCharacterFilterId = "ALL";

    // Free pan / zoom / event drag state
    private Rect _contentBounds = new(0, 0, 1000, 480);
    private bool _isPanning;
    private Point _panStartMouse;
    private double _panStartX;
    private double _panStartY;

    private TimelineEvent? _draggingEvent;
    private Point _dragStartCanvasPos;
    private double _dragOrigX;
    private bool _eventMovedDuringDrag;

    private const double CardWidth = 248;
    private const double CardSpacing = 290;
    private const double TrackHeight = 236;
    private const double LeftMargin = 86;
    private const double MainTrackY = 96;

    public TimelineView()
    {
        InitializeComponent();
        EventImportanceCombo.ItemsSource = MainViewModel.EventImportances;
        BuildColorSwatches();
        SizeChanged += (_, _) =>
        {
            if (!_hasFittedOnce && TimelineViewport.ActualWidth > 80 && TimelineViewport.ActualHeight > 80)
            {
                _hasFittedOnce = true;
                FitToView();
            }
        };
        DataContextChanged += (_, _) => BindViewModel();
    }

    private void BuildColorSwatches()
    {
        EventColorSwatches.Children.Clear();
        foreach (var hex in MainViewModel.StarPalette)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var btn = new Button { Width = 20, Height = 20, Margin = new Thickness(0, 0, 5, 4), Cursor = Cursors.Hand, ToolTip = hex };
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(10));
            bd.SetValue(Border.BackgroundProperty, new SolidColorBrush(color));
            bd.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            tpl.VisualTree = bd;
            btn.Template = tpl;
            btn.Click += (_, _) =>
            {
                if (_vm?.SelectedTimelineEvent is null) return;
                _vm.SelectedTimelineEvent.Color = hex;
                RenderHorizontalTimeline();
                _vm.MarkDirty();
            };
            EventColorSwatches.Children.Add(btn);
        }
    }

    private void BindViewModel()
    {
        if (_vm is not null)
        {
            _vm.WorldChanged -= OnWorldChanged;
            _vm.PropertyChanged -= Vm_PropertyChanged;
        }
        _vm = DataContext as MainViewModel;
        if (_vm is not null)
        {
            _vm.WorldChanged += OnWorldChanged;
            _vm.PropertyChanged += Vm_PropertyChanged;
            OnWorldChanged();
        }
    }

    private void OnWorldChanged()
    {
        _hasFittedOnce = false;
        RefreshAll();
        if (TimelineViewport.ActualWidth > 80 && TimelineViewport.ActualHeight > 80)
        {
            _hasFittedOnce = true;
            FitToView();
        }
    }

    private void Vm_PropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.SelectedTimelineEvent))
        {
            RenderHorizontalTimeline();
            LoadSelectedEvent();
        }
    }

    private WorldCalendar? GetActiveCalendar()
    {
        if (_vm?.CurrentWorld is null) return null;
        return _vm.CurrentWorld.Calendars.FirstOrDefault(c => c.Id == _vm.CurrentWorld.ActiveCalendarId)
               ?? _vm.CurrentWorld.Calendars.FirstOrDefault();
    }

    public void RefreshAll()
    {
        RefreshCalendarSwitcher();
        RebuildEraChips();
        RefreshCharacterFilter();
        RenderHorizontalTimeline();
        LoadSelectedEvent();
    }

    private void RefreshCalendarSwitcher()
    {
        if (_vm?.CurrentWorld is null) return;
        _suppressUpdates = true;
        CalendarSwitcherCombo.ItemsSource = _vm.CurrentWorld.Calendars.ToList();
        CalendarSwitcherCombo.SelectedItem = GetActiveCalendar();
        _suppressUpdates = false;
    }

    private void RebuildEraChips()
    {
        EraFilterPanel.Children.Clear();
        if (_vm?.CurrentWorld is null) return;

        void AddChip(string id, string label)
        {
            bool selected = _activeEraFilterId == id;
            var btn = new Button
            {
                Content = label,
                Style = (Style)FindResource(selected ? "GoldPrimaryButtonStyle" : "GhostButtonStyle"),
                Padding = new Thickness(10, 3.5, 10, 3.5),
                FontSize = 11.5,
                Margin = new Thickness(0, 0, 6, 0)
            };
            btn.Click += (_, _) =>
            {
                _activeEraFilterId = id;
                RebuildEraChips();
                RenderHorizontalTimeline();
                FitToView();
            };
            EraFilterPanel.Children.Add(btn);
        }

        AddChip("ALL", Loc.Tr("全部纪元"));
        foreach (var era in _vm.CurrentWorld.Eras.OrderBy(e => e.Order))
            AddChip(era.Id, era.Name);
    }

    private void RefreshCharacterFilter()
    {
        if (_vm?.CurrentWorld is null) return;
        _suppressUpdates = true;
        var items = new List<SelectOption> { new("ALL", Loc.Tr("全部角色经历")) };
        foreach (var ch in _vm.CurrentWorld.Characters)
            items.Add(new SelectOption(ch.Id, Loc.F("仅看：{0}", ch.Name)));
        CharacterFilterCombo.ItemsSource = items;
        CharacterFilterCombo.DisplayMemberPath = "Label";
        CharacterFilterCombo.SelectedValuePath = "Key";
        if (!items.Any(i => i.Key == _activeCharacterFilterId))
            _activeCharacterFilterId = "ALL";
        CharacterFilterCombo.SelectedValue = _activeCharacterFilterId;
        _suppressUpdates = false;
    }

    // ==================== HORIZONTAL BRANCHING TIMELINE RENDERER ====================
    private void RenderHorizontalTimeline()
    {
        TimelineCanvas.Children.Clear();
        if (_vm?.CurrentWorld is null) return;

        var activeCal = GetActiveCalendar();
        var charMap = _vm.CurrentWorld.Characters.ToDictionary(c => c.Id, c => c);
        var eraMap = _vm.CurrentWorld.Eras.ToDictionary(e => e.Id, e => e);

        IEnumerable<TimelineEvent> filtered = _vm.CurrentWorld.TimelineEvents;
        if (_activeEraFilterId != "ALL")
            filtered = filtered.Where(e => e.EraId == _activeEraFilterId);
        if (_activeCharacterFilterId != "ALL")
            filtered = filtered.Where(e => e.LinkedCharacterIds.Contains(_activeCharacterFilterId));

        var filteredList = filtered.ToList();
        var mainEvents = filteredList
            .Where(e => string.IsNullOrWhiteSpace(e.BranchId) || e.BranchId == "main")
            .OrderBy(e => e.BaseYear).ThenBy(e => e.Order)
            .ToList();

        var eventNodeCoords = new Dictionary<string, Point>();
        double minX = 24;
        double maxX = 960;

        // Main Track Header
        var mainLabel = CreateTrackHeaderPill("✦ 主时间线", "#D9B66B", null, null);
        Canvas.SetLeft(mainLabel, 24);
        Canvas.SetTop(mainLabel, 24);
        TimelineCanvas.Children.Add(mainLabel);

        // Compute main event X coordinates (respecting user's free drag CustomX!)
        var mainXs = new double[mainEvents.Count];
        for (int i = 0; i < mainEvents.Count; i++)
        {
            double defaultX = LeftMargin + i * CardSpacing + CardWidth / 2.0;
            mainXs[i] = mainEvents[i].CustomX ?? defaultX;
            minX = Math.Min(minX, mainXs[i] - CardWidth / 2.0 - 20);
            maxX = Math.Max(maxX, mainXs[i] + CardWidth / 2.0 + 180);
        }

        double mainRailY = MainTrackY;
        double mainEndX = Math.Max(780, (mainXs.Length > 0 ? mainXs.Max() : LeftMargin) + CardWidth / 2.0 + 150);
        maxX = Math.Max(maxX, mainEndX + 80);

        // Main Glowing Horizontal Star Rail
        TimelineCanvas.Children.Add(new Line
        {
            X1 = Math.Min(24, minX), Y1 = mainRailY, X2 = mainEndX, Y2 = mainRailY,
            Stroke = new SolidColorBrush(Color.FromArgb(145, 217, 182, 107)),
            StrokeThickness = 2.6,
            IsHitTestVisible = false
        });

        for (int i = 0; i < mainEvents.Count; i++)
        {
            var ev = mainEvents[i];
            double nodeX = mainXs[i];
            eventNodeCoords[ev.Id] = new Point(nodeX, mainRailY);

            if (eraMap.TryGetValue(ev.EraId, out var era) && (i == 0 || mainEvents[i - 1].EraId != ev.EraId))
            {
                var eraColor = ParseColor(era.Color, Color.FromRgb(217, 182, 107));
                var eraPill = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(30, eraColor.R, eraColor.G, eraColor.B)),
                    BorderBrush = new SolidColorBrush(Color.FromArgb(115, eraColor.R, eraColor.G, eraColor.B)),
                    BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
                    Padding = new Thickness(8, 2, 8, 2), IsHitTestVisible = false
                };
                eraPill.Child = new TextBlock { Text = $"✦ {era.Name}", FontSize = 11, Foreground = new SolidColorBrush(eraColor) };
                Canvas.SetLeft(eraPill, nodeX - CardWidth / 2.0);
                Canvas.SetTop(eraPill, mainRailY - 34);
                TimelineCanvas.Children.Add(eraPill);
            }

            DrawEventNodeAndCard(ev, nodeX, mainRailY, activeCal, charMap);
        }

        // Quick "+" add main event button at end of main rail
        var addMainBtn = new Button
        {
            Content = "＋ 追加主线事件",
            Style = (Style)FindResource("GhostButtonStyle"),
            Padding = new Thickness(12, 6, 12, 6), FontSize = 12
        };
        addMainBtn.Click += AddMainEvent_Click;
        double addBtnX = (mainXs.Length > 0 ? mainXs.Max() + CardWidth / 2.0 + 36 : LeftMargin + 20);
        Canvas.SetLeft(addMainBtn, addBtnX);
        Canvas.SetTop(addMainBtn, mainRailY + 26);
        TimelineCanvas.Children.Add(addMainBtn);

        // ==================== IF BRANCH TRACKS ====================
        int trackRow = 1;
        if (ShowIfBranchesCheck.IsChecked == true)
        {
            foreach (var branch in _vm.CurrentWorld.TimelineBranches.ToList())
            {
                double branchRailY = MainTrackY + trackRow * TrackHeight + 28;
                var branchColor = ParseColor(branch.Color, Color.FromRgb(244, 114, 182));

                var branchEvents = filteredList
                    .Where(e => e.BranchId == branch.Id)
                    .OrderBy(e => e.BaseYear).ThenBy(e => e.Order)
                    .ToList();

                double startX = LeftMargin + 180;
                if (eventNodeCoords.TryGetValue(branch.ForkFromEventId, out var forkPt))
                {
                    startX = forkPt.X + 74;

                    var curveFig = new PathFigure { StartPoint = new Point(forkPt.X, forkPt.Y + 8) };
                    curveFig.Segments.Add(new BezierSegment(
                        new Point(forkPt.X, forkPt.Y + 75),
                        new Point(forkPt.X + 14, branchRailY),
                        new Point(startX, branchRailY),
                        isStroked: true));
                    var geom = new PathGeometry();
                    geom.Figures.Add(curveFig);
                    TimelineCanvas.Children.Add(new Path
                    {
                        Data = geom,
                        Stroke = new SolidColorBrush(Color.FromArgb(200, branchColor.R, branchColor.G, branchColor.B)),
                        StrokeThickness = 2.2,
                        StrokeDashArray = new DoubleCollection { 6, 4 },
                        IsHitTestVisible = false
                    });
                }

                var branchXs = new double[branchEvents.Count];
                for (int i = 0; i < branchEvents.Count; i++)
                {
                    double defX = startX + i * CardSpacing + CardWidth / 2.0;
                    branchXs[i] = branchEvents[i].CustomX ?? defX;
                    maxX = Math.Max(maxX, branchXs[i] + CardWidth / 2.0 + 140);
                }

                double branchEndX = Math.Max(startX + 340, (branchXs.Length > 0 ? branchXs.Max() : startX) + CardWidth / 2.0 + 120);
                maxX = Math.Max(maxX, branchEndX + 80);

                var bHeader = CreateTrackHeaderPill(
                    $"⑂ {branch.Name}",
                    branch.Color,
                    onAddEvent: () =>
                    {
                        var lastYr = branchEvents.LastOrDefault()?.BaseYear
                                     ?? _vm.CurrentWorld.TimelineEvents.FirstOrDefault(x => x.Id == branch.ForkFromEventId)?.BaseYear
                                     ?? 1;
                        _vm.CreateTimelineEvent(branchId: branch.Id, baseYear: lastYr + 1);
                        RenderHorizontalTimeline();
                        LoadSelectedEvent();
                    },
                    onDeleteBranch: () =>
                    {
                        bool proceed = !_vm.ConfirmBeforeDelete ||
                            MessageBox.Show(
                                Loc.F("确定要删除 IF 分支「{0}」及其包含的 {1} 个分支事件吗？", branch.Name, branchEvents.Count),
                                Loc.Tr("删除 IF 分支"), MessageBoxButton.YesNo, MessageBoxImage.Warning) == MessageBoxResult.Yes;
                        if (proceed)
                        {
                            var toDel = _vm.CurrentWorld.TimelineEvents.Where(x => x.BranchId == branch.Id).ToList();
                            foreach (var d in toDel) _vm.CurrentWorld.TimelineEvents.Remove(d);
                            _vm.CurrentWorld.TimelineBranches.Remove(branch);
                            if (_vm.SelectedTimelineEvent is not null && _vm.SelectedTimelineEvent.BranchId == branch.Id)
                                _vm.SelectedTimelineEvent = _vm.CurrentWorld.TimelineEvents.FirstOrDefault();
                            RenderHorizontalTimeline();
                            LoadSelectedEvent();
                            _vm.MarkDirty(Loc.F("✦ 已删除 IF 分支「{0}」", branch.Name));
                        }
                    });
                Canvas.SetLeft(bHeader, startX);
                Canvas.SetTop(bHeader, branchRailY - 38);
                TimelineCanvas.Children.Add(bHeader);

                TimelineCanvas.Children.Add(new Line
                {
                    X1 = startX, Y1 = branchRailY, X2 = branchEndX, Y2 = branchRailY,
                    Stroke = new SolidColorBrush(Color.FromArgb(160, branchColor.R, branchColor.G, branchColor.B)),
                    StrokeThickness = 2.2, StrokeDashArray = new DoubleCollection { 6, 4 },
                    IsHitTestVisible = false
                });

                for (int i = 0; i < branchEvents.Count; i++)
                {
                    var ev = branchEvents[i];
                    double nodeX = branchXs[i];
                    eventNodeCoords[ev.Id] = new Point(nodeX, branchRailY);
                    DrawEventNodeAndCard(ev, nodeX, branchRailY, activeCal, charMap);
                }

                trackRow++;
            }
        }

        double totalHeight = MainTrackY + trackRow * TrackHeight + 80;
        _contentBounds = new Rect(Math.Min(0, minX), 0, Math.Max(600, maxX - Math.Min(0, minX)), Math.Max(360, totalHeight));
        TimelineCanvas.Width = Math.Max(3600, maxX + 600);
        TimelineCanvas.Height = Math.Max(1600, totalHeight + 400);
    }

    private Border CreateTrackHeaderPill(string title, string hex, Action? onAddEvent, Action? onDeleteBranch)
    {
        var c = ParseColor(hex, Color.FromRgb(217, 182, 107));
        var pill = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(34, c.R, c.G, c.B)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(135, c.R, c.G, c.B)),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(9),
            Padding = new Thickness(10, 4, 8, 4)
        };
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        sp.Children.Add(new TextBlock
        {
            Text = title, FontSize = 12, FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(c), VerticalAlignment = VerticalAlignment.Center
        });
        if (onAddEvent is not null)
        {
            var addBtn = new Button
            {
                Content = "＋ 加事件", Style = (Style)FindResource("GhostButtonStyle"),
                Padding = new Thickness(7, 2, 7, 2), FontSize = 10.5, Margin = new Thickness(10, 0, 0, 0)
            };
            addBtn.Click += (_, _) => onAddEvent();
            sp.Children.Add(addBtn);
        }
        if (onDeleteBranch is not null)
        {
            var delBtn = new Button
            {
                Content = "×", Background = Brushes.Transparent, BorderThickness = new Thickness(0),
                Foreground = (Brush)FindResource("CrimsonDangerBrush"),
                Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(4, 0, 4, 0),
                Cursor = Cursors.Hand, ToolTip = "删除此 IF 分支"
            };
            delBtn.Click += (_, _) => onDeleteBranch();
            sp.Children.Add(delBtn);
        }
        pill.Child = sp;
        return pill;
    }

    private void DrawEventNodeAndCard(
        TimelineEvent ev,
        double nodeX,
        double railY,
        WorldCalendar? activeCal,
        Dictionary<string, CharacterProfile> charMap)
    {
        var color = ParseColor(ev.Color, Color.FromRgb(217, 182, 107));
        bool selected = ReferenceEquals(_vm?.SelectedTimelineEvent, ev);

        void BeginDragEvent(MouseButtonEventArgs e)
        {
            e.Handled = true;
            if (_vm is not null) _vm.SelectedTimelineEvent = ev;
            _draggingEvent = ev;
            _eventMovedDuringDrag = false;
            _dragStartCanvasPos = e.GetPosition(TimelineCanvas);
            _dragOrigX = nodeX;
            TimelineViewport.CaptureMouse();
        }

        double nodeSize = selected ? 18 : 14;
        var diamond = new Border
        {
            Width = nodeSize, Height = nodeSize,
            Background = new SolidColorBrush(selected ? color : Color.FromRgb(18, 27, 52)),
            BorderBrush = new SolidColorBrush(color), BorderThickness = new Thickness(2.2),
            CornerRadius = new CornerRadius(3),
            RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new RotateTransform(45),
            Cursor = Cursors.SizeWE,
            ToolTip = "点击选中 · 按住可左右拖拽调整位置",
            Effect = selected ? new DropShadowEffect { Color = color, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.85 } : null
        };
        diamond.MouseLeftButtonDown += (_, e) => BeginDragEvent(e);
        Canvas.SetLeft(diamond, nodeX - nodeSize / 2.0);
        Canvas.SetTop(diamond, railY - nodeSize / 2.0);
        TimelineCanvas.Children.Add(diamond);

        TimelineCanvas.Children.Add(new Line
        {
            X1 = nodeX, Y1 = railY + nodeSize / 2.0, X2 = nodeX, Y2 = railY + 22,
            Stroke = new SolidColorBrush(Color.FromArgb(145, color.R, color.G, color.B)),
            StrokeThickness = 1.5, IsHitTestVisible = false
        });

        var card = new Border
        {
            Width = CardWidth,
            Background = new SolidColorBrush(selected ? Color.FromRgb(27, 39, 74) : Color.FromRgb(18, 26, 50)),
            BorderBrush = new SolidColorBrush(selected ? color : Color.FromArgb(120, color.R, color.G, color.B)),
            BorderThickness = new Thickness(selected ? 1.8 : 1.0),
            CornerRadius = new CornerRadius(11), Padding = new Thickness(12, 10, 12, 10),
            Cursor = Cursors.Hand,
            ToolTip = "点击编辑 · 按住可左右拖动调整事件间距",
            Effect = selected ? new DropShadowEffect { Color = color, BlurRadius = 16, ShadowDepth = 0, Opacity = 0.35 } : null
        };
        card.MouseLeftButtonDown += (_, e) => BeginDragEvent(e);

        var stack = new StackPanel();
        var top = new DockPanel { Margin = new Thickness(0, 0, 0, 5) };
        var imp = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(35, color.R, color.G, color.B)),
            CornerRadius = new CornerRadius(7), Padding = new Thickness(6, 1.5, 6, 1.5)
        };
        imp.Child = new TextBlock { Text = ev.Importance, FontSize = 10, Foreground = new SolidColorBrush(color) };
        DockPanel.SetDock(imp, Dock.Right);
        top.Children.Add(imp);
        top.Children.Add(new TextBlock
        {
            Text = ev.FormatDateForCalendar(activeCal),
            FontSize = 11, FontWeight = FontWeights.SemiBold, Foreground = new SolidColorBrush(color),
            TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 6, 0)
        });
        stack.Children.Add(top);

        stack.Children.Add(new TextBlock
        {
            Text = ev.Title, FontSize = 13.5, FontWeight = FontWeights.SemiBold,
            TextWrapping = TextWrapping.Wrap, MaxHeight = 40, TextTrimming = TextTrimming.CharacterEllipsis,
            Margin = new Thickness(0, 0, 0, 4)
        });

        if (!string.IsNullOrWhiteSpace(ev.Summary))
        {
            stack.Children.Add(new TextBlock
            {
                Text = ev.Summary, FontSize = 11.5, Foreground = (Brush)FindResource("TextSecondaryBrush"),
                TextWrapping = TextWrapping.Wrap, MaxHeight = 36, TextTrimming = TextTrimming.CharacterEllipsis,
                Margin = new Thickness(0, 0, 0, 6)
            });
        }

        if (ev.LinkedCharacterIds.Count > 0 || !string.IsNullOrWhiteSpace(ev.MapLocationName))
        {
            var chips = new WrapPanel();
            if (!string.IsNullOrWhiteSpace(ev.MapLocationName))
            {
                var locPill = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(34, 94, 234, 212)),
                    CornerRadius = new CornerRadius(6), Padding = new Thickness(5, 1.5, 5, 1.5),
                    Margin = new Thickness(0, 0, 4, 3)
                };
                string shortLoc = ev.MapLocationName.Contains('·')
                    ? ev.MapLocationName[(ev.MapLocationName.LastIndexOf('·') + 1)..].Trim()
                    : ev.MapLocationName;
                locPill.Child = new TextBlock { Text = $"📍 {shortLoc}", FontSize = 10, Foreground = (Brush)FindResource("StarCyanBrush") };
                chips.Children.Add(locPill);
            }
            foreach (var cid in ev.LinkedCharacterIds.Take(3))
            {
                if (!charMap.TryGetValue(cid, out var ch)) continue;
                var pill = new Border
                {
                    Background = new SolidColorBrush(Color.FromArgb(32, 217, 182, 107)),
                    CornerRadius = new CornerRadius(6), Padding = new Thickness(5, 1.5, 5, 1.5),
                    Margin = new Thickness(0, 0, 4, 3)
                };
                pill.Child = new TextBlock { Text = ch.Name, FontSize = 10, Foreground = (Brush)FindResource("GoldBrightBrush") };
                chips.Children.Add(pill);
            }
            stack.Children.Add(chips);
        }

        card.Child = stack;
        Canvas.SetLeft(card, nodeX - CardWidth / 2.0);
        Canvas.SetTop(card, railY + 22);
        TimelineCanvas.Children.Add(card);
    }

    // ==================== FREE PAN / ZOOM / DRAG HANDLERS ====================
    private void TimelineViewport_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        if (Keyboard.Modifiers == ModifierKeys.Shift)
        {
            TimelineTranslate.X += e.Delta * 0.9;
            e.Handled = true;
            return;
        }
        double factor = e.Delta > 0 ? 1.12 : 1.0 / 1.12;
        ApplyZoom(TimelineScale.ScaleX * factor, e.GetPosition(TimelineViewport));
        e.Handled = true;
    }

    private void ApplyZoom(double newScale, Point pivotViewport)
    {
        newScale = Math.Clamp(newScale, 0.35, 2.2);
        double ratio = newScale / TimelineScale.ScaleX;
        TimelineTranslate.X = pivotViewport.X - (pivotViewport.X - TimelineTranslate.X) * ratio;
        TimelineTranslate.Y = pivotViewport.Y - (pivotViewport.Y - TimelineTranslate.Y) * ratio;
        TimelineScale.ScaleX = newScale;
        TimelineScale.ScaleY = newScale;
        ZoomLabel.Text = $"{(int)Math.Round(newScale * 100)}%";
    }

    private void TimelineViewport_MouseDown(object sender, MouseButtonEventArgs e)
    {
        if (e.ChangedButton == MouseButton.Left || e.ChangedButton == MouseButton.Middle)
        {
            _isPanning = true;
            _panStartMouse = e.GetPosition(TimelineViewport);
            _panStartX = TimelineTranslate.X;
            _panStartY = TimelineTranslate.Y;
            TimelineViewport.CaptureMouse();
        }
    }

    private void TimelineViewport_MouseMove(object sender, MouseEventArgs e)
    {
        if (_draggingEvent is not null)
        {
            var cur = e.GetPosition(TimelineCanvas);
            double dx = cur.X - _dragStartCanvasPos.X;
            if (Math.Abs(dx) > 3.0) _eventMovedDuringDrag = true;
            if (_eventMovedDuringDrag)
            {
                _draggingEvent.CustomX = Math.Max(LeftMargin + CardWidth / 2.0, Math.Round(_dragOrigX + dx, 1));
                RenderHorizontalTimeline();
            }
            return;
        }

        if (_isPanning)
        {
            var pos = e.GetPosition(TimelineViewport);
            TimelineTranslate.X = _panStartX + (pos.X - _panStartMouse.X);
            TimelineTranslate.Y = _panStartY + (pos.Y - _panStartMouse.Y);
        }
    }

    private void TimelineViewport_MouseUp(object sender, MouseButtonEventArgs e)
    {
        if (_draggingEvent is not null)
        {
            if (_eventMovedDuringDrag)
                _vm?.MarkDirty("✦ 已调整事件在时间轴上的位置");
            _draggingEvent = null;
            TimelineViewport.ReleaseMouseCapture();
        }
        if (_isPanning)
        {
            _isPanning = false;
            TimelineViewport.ReleaseMouseCapture();
        }
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e)
        => ApplyZoom(TimelineScale.ScaleX * 1.18, new Point(TimelineViewport.ActualWidth / 2, TimelineViewport.ActualHeight / 2));

    private void ZoomOut_Click(object sender, RoutedEventArgs e)
        => ApplyZoom(TimelineScale.ScaleX / 1.18, new Point(TimelineViewport.ActualWidth / 2, TimelineViewport.ActualHeight / 2));

    private void FitToView_Click(object sender, RoutedEventArgs e) => FitToView();

    public void FitToView()
    {
        double vw = TimelineViewport.ActualWidth;
        double vh = TimelineViewport.ActualHeight;
        if (vw < 60 || vh < 60) return;

        var b = _contentBounds;
        double scale = Math.Clamp(Math.Min(vw / Math.Max(300, b.Width), vh / Math.Max(260, b.Height)) * 0.92, 0.45, 1.15);
        TimelineScale.ScaleX = scale;
        TimelineScale.ScaleY = scale;
        TimelineTranslate.X = Math.Max(20, (vw - b.Width * scale) / 2.0) - b.X * scale;
        TimelineTranslate.Y = Math.Max(20, (vh - b.Height * scale) / 2.0) - b.Y * scale;
        ZoomLabel.Text = $"{(int)Math.Round(scale * 100)}%";
    }

    private void ResetLayoutSpacing_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.CurrentWorld is null) return;
        foreach (var ev in _vm.CurrentWorld.TimelineEvents)
            ev.CustomX = null;
        RenderHorizontalTimeline();
        FitToView();
        _vm.MarkDirty("✦ 已恢复均匀时间轴间距");
    }

    // ==================== INSPECTOR & ACTIONS ====================
    private void LoadSelectedEvent()
    {
        var ev = _vm?.SelectedTimelineEvent;
        if (ev is null || _vm?.CurrentWorld is null)
        {
            EmptyEditorPanel.Visibility = Visibility.Visible;
            EventEditorScroll.Visibility = Visibility.Collapsed;
            return;
        }

        EmptyEditorPanel.Visibility = Visibility.Collapsed;
        EventEditorScroll.Visibility = Visibility.Visible;

        var activeCal = GetActiveCalendar();
        var branch = _vm.CurrentWorld.TimelineBranches.FirstOrDefault(b => b.Id == ev.BranchId);

        _suppressUpdates = true;
        EventBranchNameText.Text = branch is null ? "✦ 主时间线" : $"⑂ {branch.Name}";
        EventTitleBox.Text = ev.Title;
        EventBaseYearBox.Text = ev.BaseYear.ToString();
        EventSubDateBox.Text = ev.SubDateLabel;
        CalendarOverrideLabel.Text = activeCal is null
            ? "自定义纪年覆写"
            : $"在「{activeCal.Name}」下的手动覆写（留空则自动换算）";
        EventCalendarOverrideBox.Text = activeCal is not null && ev.CalendarOverrides.TryGetValue(activeCal.Id, out var ov)
            ? ov
            : string.Empty;
        LiveCalendarReadout.Text = ev.FormatDateForCalendar(activeCal);

        EventSummaryBox.Text = ev.Summary;
        EventDetailsBox.Text = ev.Details;
        EventEraCombo.ItemsSource = _vm.CurrentWorld.Eras.OrderBy(e => e.Order).ToList();
        EventEraCombo.SelectedItem = _vm.CurrentWorld.Eras.FirstOrDefault(e => e.Id == ev.EraId);
        EventImportanceCombo.SelectedItem = ev.Importance;

        var mapLocs = MapLinkService.GetAllSelectablePointLocations(_vm.CurrentWorld);
        var locOpts = new List<SelectOption> { new("", "（未绑定舆图发生地）") };
        foreach (var ml in mapLocs)
            locOpts.Add(new SelectOption($"{ml.MapId}|{ml.ElementId}", ml.PickerDisplay));
        string curKey = !string.IsNullOrWhiteSpace(ev.MapId) && !string.IsNullOrWhiteSpace(ev.MapLocationId)
            ? $"{ev.MapId}|{ev.MapLocationId}" : "";
        EventLocationCombo.ItemsSource = locOpts;
        EventLocationCombo.SelectedValue = locOpts.Any(o => o.Key == curKey) ? curKey : "";
        EventLocateBtn.IsEnabled = MapLinkService.FindLocation(_vm.CurrentWorld, ev.MapId, ev.MapLocationId) is not null;
        _suppressUpdates = false;

        RebuildEventLinks(ev);
    }

    private void EventLocation_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedTimelineEvent is null || _vm.CurrentWorld is null) return;
        var ev = _vm.SelectedTimelineEvent;
        string key = EventLocationCombo.SelectedValue as string ?? string.Empty;
        if (string.IsNullOrWhiteSpace(key))
        {
            ev.MapId = ""; ev.MapLocationId = ""; ev.MapLocationName = "";
        }
        else
        {
            var parts = key.Split('|', 2);
            var loc = parts.Length == 2 ? MapLinkService.FindLocation(_vm.CurrentWorld, parts[0], parts[1]) : null;
            ev.MapId = loc?.MapId ?? "";
            ev.MapLocationId = loc?.ElementId ?? "";
            ev.MapLocationName = loc?.PickerDisplay ?? "";
        }
        EventLocateBtn.IsEnabled = MapLinkService.FindLocation(_vm.CurrentWorld, ev.MapId, ev.MapLocationId) is not null;
        RenderHorizontalTimeline();
        _vm.MarkDirty($"🗺 已更新事件「{ev.Title}」的发生地坐标");
    }

    private void EventLocateBtn_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedTimelineEvent is null || _vm.CurrentWorld is null) return;
        var ev = _vm.SelectedTimelineEvent;
        var loc = MapLinkService.FindLocation(_vm.CurrentWorld, ev.MapId, ev.MapLocationId);
        if (loc is not null) _vm.NavigateToMapLocation(loc.MapId, loc.X, loc.Y, loc.ElementId);
    }

    private void RebuildEventLinks(TimelineEvent ev)
    {
        if (_vm?.CurrentWorld is null) return;
        LinkCharCombo.ItemsSource = _vm.CurrentWorld.Characters.ToList();
        LinkLoreCombo.ItemsSource = _vm.CurrentWorld.LoreEntries.ToList();

        LinkedCharsPanel.Children.Clear();
        foreach (var cid in ev.LinkedCharacterIds.ToList())
        {
            var ch = _vm.CurrentWorld.Characters.FirstOrDefault(c => c.Id == cid);
            if (ch is null) continue;
            LinkedCharsPanel.Children.Add(CreateLinkChip($"✦ {ch.Name}", ch.ThemeColor,
                () => _vm.NavigateToCharacter(ch.Id),
                () => { ev.LinkedCharacterIds.Remove(cid); RebuildEventLinks(ev); RenderHorizontalTimeline(); _vm.MarkDirty(); }));
        }

        LinkedLorePanel.Children.Clear();
        foreach (var lid in ev.LinkedLoreIds.ToList())
        {
            var lore = _vm.CurrentWorld.LoreEntries.FirstOrDefault(l => l.Id == lid);
            if (lore is null) continue;
            LinkedLorePanel.Children.Add(CreateLinkChip($"◈ {lore.Title}", lore.AccentColor,
                () => _vm.NavigateToLore(lore.Id),
                () => { ev.LinkedLoreIds.Remove(lid); RebuildEventLinks(ev); RenderHorizontalTimeline(); _vm.MarkDirty(); }));
        }
    }

    private Border CreateLinkChip(string label, string hex, Action onJump, Action onRemove)
    {
        var c = ParseColor(hex, Color.FromRgb(217, 182, 107));
        var pill = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(35, c.R, c.G, c.B)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(120, c.R, c.G, c.B)),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(11),
            Padding = new Thickness(9, 3, 5, 3), Margin = new Thickness(0, 0, 6, 6)
        };
        var sp = new StackPanel { Orientation = Orientation.Horizontal };
        var tb = new TextBlock { Text = label, FontSize = 11.5, Foreground = new SolidColorBrush(c), Cursor = Cursors.Hand, VerticalAlignment = VerticalAlignment.Center };
        tb.MouseLeftButtonUp += (_, _) => onJump();
        var rm = new Button { Content = "×", Background = Brushes.Transparent, BorderThickness = new Thickness(0), Foreground = (Brush)FindResource("TextSecondaryBrush"), Margin = new Thickness(5, 0, 0, 0), Padding = new Thickness(2, 0, 2, 0), Cursor = Cursors.Hand };
        rm.Click += (_, _) => onRemove();
        sp.Children.Add(tb); sp.Children.Add(rm);
        pill.Child = sp;
        return pill;
    }

    private void CalendarSwitcher_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.CurrentWorld is null) return;
        if (CalendarSwitcherCombo.SelectedItem is WorldCalendar cal)
        {
            _vm.CurrentWorld.ActiveCalendarId = cal.Id;
            RenderHorizontalTimeline();
            LoadSelectedEvent();
            _vm.MarkDirty($"📅 已切换至「{cal.DisplayTitle}」");
        }
    }

    private void ManageCalendars_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var dlg = new CalendarManagerDialog(_vm) { Owner = Window.GetWindow(this) };
        dlg.ShowDialog();
        RefreshAll();
    }

    private void ForkIfBranch_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedTimelineEvent is null || _vm.CurrentWorld is null) return;
        var parentEv = _vm.SelectedTimelineEvent;
        var dlg = new InputDialog(
            "⑂ 创建平行 IF 分支线",
            $"将从「{parentEv.Title}」这一历史节点分叉出一条新的平行世界线。",
            "IF 分支名称", $"IF · 若「{parentEv.Title}」走向另一种结局",
            "首个分叉事件标题（选填）", "命运分歧点")
        {
            Owner = Window.GetWindow(this)
        };
        if (dlg.ShowDialog() == true)
        {
            var color = MainViewModel.StarPalette[(_vm.CurrentWorld.TimelineBranches.Count + 3) % MainViewModel.StarPalette.Length];
            var branch = new TimelineBranch
            {
                Name = dlg.PrimaryValue,
                ParentBranchId = string.IsNullOrWhiteSpace(parentEv.BranchId) ? "main" : parentEv.BranchId,
                ForkFromEventId = parentEv.Id,
                Color = color
            };
            _vm.CurrentWorld.TimelineBranches.Add(branch);

            var firstEv = _vm.CreateTimelineEvent(parentEv.EraId, branch.Id, parentEv.BaseYear + 1);
            firstEv.Title = string.IsNullOrWhiteSpace(dlg.SecondaryValue) ? "分支起始事件" : dlg.SecondaryValue;
            firstEv.Color = color;
            ShowIfBranchesCheck.IsChecked = true;
            RenderHorizontalTimeline();
            LoadSelectedEvent();
            FitToView();
            _vm.MarkDirty($"⑂ 已创建 IF 分支线「{branch.Name}」");
        }
    }

    private void EventField_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedTimelineEvent is null) return;
        var ev = _vm.SelectedTimelineEvent;
        ev.Title = EventTitleBox.Text;
        if (int.TryParse(EventBaseYearBox.Text.Trim(), out var yr)) ev.BaseYear = yr;
        ev.SubDateLabel = EventSubDateBox.Text;
        var cal = GetActiveCalendar();
        ev.DateLabel = ev.FormatDateForCalendar(cal);
        LiveCalendarReadout.Text = ev.DateLabel;
        ev.Summary = EventSummaryBox.Text;
        ev.Details = EventDetailsBox.Text;
        RenderHorizontalTimeline();
        _vm.MarkDirty();
    }

    private void EventCalendarOverride_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedTimelineEvent is null) return;
        var cal = GetActiveCalendar();
        if (cal is null) return;
        var text = EventCalendarOverrideBox.Text.Trim();
        if (string.IsNullOrWhiteSpace(text))
            _vm.SelectedTimelineEvent.CalendarOverrides.Remove(cal.Id);
        else
            _vm.SelectedTimelineEvent.CalendarOverrides[cal.Id] = text;

        var formatted = _vm.SelectedTimelineEvent.FormatDateForCalendar(cal);
        _vm.SelectedTimelineEvent.DateLabel = formatted;
        LiveCalendarReadout.Text = formatted;
        RenderHorizontalTimeline();
        _vm.MarkDirty();
    }

    private void EventCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _vm?.SelectedTimelineEvent is null) return;
        var ev = _vm.SelectedTimelineEvent;
        if (EventEraCombo.SelectedItem is TimelineEra era) ev.EraId = era.Id;
        if (EventImportanceCombo.SelectedItem is string imp) ev.Importance = imp;
        RenderHorizontalTimeline();
        _vm.MarkDirty();
    }

    private void CharacterFilter_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates) return;
        _activeCharacterFilterId = CharacterFilterCombo.SelectedValue as string ?? "ALL";
        RenderHorizontalTimeline();
        FitToView();
    }

    private void FilterOption_Changed(object sender, RoutedEventArgs e)
    {
        RenderHorizontalTimeline();
        FitToView();
    }

    private void AddEra_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.CurrentWorld is null) return;
        var dlg = new InputDialog(
            "⟡ 创建新纪元",
            "按历史阶段划分编年史，如「星陨纪」「白银时代」。",
            "纪元名称", "新纪元",
            "时间跨度说明（选填）", "星历 400 年 — 至今")
        {
            Owner = Window.GetWindow(this)
        };
        if (dlg.ShowDialog() == true)
        {
            var nextOrder = _vm.CurrentWorld.Eras.Count == 0 ? 1 : _vm.CurrentWorld.Eras.Max(x => x.Order) + 1;
            var era = new TimelineEra
            {
                Name = dlg.PrimaryValue, SpanLabel = dlg.SecondaryValue,
                Color = MainViewModel.StarPalette[(nextOrder - 1) % MainViewModel.StarPalette.Length],
                Order = nextOrder
            };
            _vm.CurrentWorld.Eras.Add(era);
            RefreshAll();
            _vm.MarkDirty($"✦ 已新增纪元「{era.Name}」");
        }
    }

    private void AddMainEvent_Click(object sender, RoutedEventArgs e)
    {
        if (_vm is null) return;
        var eraId = _activeEraFilterId == "ALL" ? null : _activeEraFilterId;
        _vm.CreateTimelineEvent(eraId, branchId: "main");
        RefreshAll();
        EventTitleBox.Focus();
        EventTitleBox.SelectAll();
    }

    private void DeleteEvent_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedTimelineEvent is null) return;
        var ev = _vm.SelectedTimelineEvent;
        if (_vm.ConfirmBeforeDelete)
        {
            if (MessageBox.Show(Loc.F("确定要删除事件「{0}」吗？", ev.Title),
                    Loc.Tr("确认删除"), MessageBoxButton.YesNo, MessageBoxImage.Warning) != MessageBoxResult.Yes)
                return;
        }
        _vm.DeleteTimelineEvent(ev);
        RefreshAll();
    }

    private void LinkChar_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedTimelineEvent is null) return;
        if (LinkCharCombo.SelectedItem is CharacterProfile ch && !_vm.SelectedTimelineEvent.LinkedCharacterIds.Contains(ch.Id))
        {
            _vm.SelectedTimelineEvent.LinkedCharacterIds.Add(ch.Id);
            RebuildEventLinks(_vm.SelectedTimelineEvent);
            RenderHorizontalTimeline();
            _vm.MarkDirty();
        }
    }

    private void LinkLore_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.SelectedTimelineEvent is null) return;
        if (LinkLoreCombo.SelectedItem is LoreEntry lore && !_vm.SelectedTimelineEvent.LinkedLoreIds.Contains(lore.Id))
        {
            _vm.SelectedTimelineEvent.LinkedLoreIds.Add(lore.Id);
            RebuildEventLinks(_vm.SelectedTimelineEvent);
            RenderHorizontalTimeline();
            _vm.MarkDirty();
        }
    }

    private static Color ParseColor(string? hex, Color fallback)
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
