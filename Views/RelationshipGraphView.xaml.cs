using System.Diagnostics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Effects;
using System.Windows.Shapes;
using Microsoft.Win32;
using StarAtlas.Helpers;
using StarAtlas.Models;
using StarAtlas.Services;
using StarAtlas.ViewModels;
using StarAtlas.Views.Dialogs;

namespace StarAtlas.Views;

public partial class RelationshipGraphView : UserControl
{
    private enum RelationViewMode { Network, HierarchyTree }

    // ==================== LIVE NETWORK VISUAL & PHYSICS MODELS ====================
    private sealed class NetworkNodeVisual
    {
        public CharacterProfile Character { get; init; } = null!;
        public double X { get; set; }
        public double Y { get; set; }
        public double Vx { get; set; }
        public double Vy { get; set; }
        public double PhaseX { get; init; }
        public double PhaseY { get; init; }
        public double FreqX { get; init; }
        public double FreqY { get; init; }
        public int Degree { get; set; }

        public StackPanel Container { get; init; } = null!;
        public TranslateTransform PosTransform { get; init; } = null!;
        public ScaleTransform ScaleTransform { get; init; } = null!;
        public Ellipse HaloEllipse { get; init; } = null!;
        public Ellipse SelectionRing { get; init; } = null!;
        public Ellipse CoreEllipse { get; init; } = null!;
        public Border NamePill { get; init; } = null!;
        public Color AccentColor { get; init; }
        public double HalfWidth { get; set; }
        public double AnchorY { get; init; }

        public double CurrentOpacity { get; set; } = 1.0;
        public double CurrentScale { get; set; } = 1.0;
        public double CurrentHaloOpacity { get; set; } = 0.45;
    }

    private sealed class NetworkEdgeVisual
    {
        public CharacterRelationship Relationship { get; init; } = null!;
        public NetworkNodeVisual Source { get; init; } = null!;
        public NetworkNodeVisual Target { get; init; } = null!;
        public double BendOffset { get; init; }
        public Color EdgeColor { get; set; }

        public PathFigure CurveFigure { get; init; } = null!;
        public QuadraticBezierSegment CurveSegment { get; init; } = null!;
        public Path HitPath { get; init; } = null!;
        public Path VisiblePath { get; init; } = null!;
        public SolidColorBrush StrokeBrush { get; init; } = null!;
        public Polygon EndArrow { get; init; } = null!;
        public Polygon StartArrow { get; init; } = null!;
        public Border LabelPill { get; init; } = null!;
        public TextBlock LabelText { get; init; } = null!;
        public TranslateTransform LabelTransform { get; init; } = null!;
        public double LabelHalfWidth { get; set; }
        public double LabelHalfHeight { get; set; }

        public double CurrentEdgeOpacity { get; set; } = 0.42;
        public double CurrentLabelOpacity { get; set; } = 0.0;
    }

    // ==================== DRAGGABLE HIERARCHY TREE MODELS ====================
    private sealed class HierNode
    {
        public string Key { get; init; } = string.Empty;
        public string Label { get; init; } = string.Empty;
        public string SubLabel { get; init; } = string.Empty;
        public string ColorHex { get; init; } = "#D9B66B";
        public CharacterProfile? Character { get; init; }
        public List<HierNode> Children { get; } = new();
        public double X { get; set; }
        public double Y { get; set; }

        public FrameworkElement? Visual { get; set; }
        public TranslateTransform? Transform { get; set; }
        public Ellipse? SelectionRing { get; set; }
        public double HalfWidth { get; set; }
        public double AnchorY { get; set; }
        public double TopAttachOffset { get; set; }
        public double BottomAttachOffset { get; set; }
    }

    private sealed class HierEdgeVisual
    {
        public HierNode Parent { get; init; } = null!;
        public HierNode Child { get; init; } = null!;
        public PathFigure Figure { get; init; } = null!;
        public BezierSegment Segment { get; init; } = null!;
    }

    private MainViewModel? _vm;
    private bool _suppressUpdates;
    private bool _hasFittedOnce;
    private string _groupFilter = "全部势力";
    private RelationViewMode _viewMode = RelationViewMode.Network;

    private CharacterProfile? _selectedNode;
    private CharacterRelationship? _selectedEdge;

    // Hover & Always-On Dynamic Physics state (Network mode)
    private NetworkNodeVisual? _hoveredNode;
    private NetworkEdgeVisual? _hoveredEdge;

    private readonly List<NetworkNodeVisual> _networkNodes = new();
    private readonly Dictionary<string, NetworkNodeVisual> _networkNodeMap = new();
    private readonly List<NetworkEdgeVisual> _networkEdges = new();
    private readonly List<(int IndexA, int IndexB, double RestLen, double StiffnessScale)> _springPairs = new();

    // Live Hierarchy Tree visual collections & drag state
    private readonly List<HierNode> _hierNodes = new();
    private readonly List<HierEdgeVisual> _hierEdges = new();
    private HierNode? _draggingHierNode;
    private Point _hierDragStartMouseWorld;
    private readonly List<(HierNode Node, double OrigX, double OrigY)> _hierDragSubtree = new();
    private bool _hierMovedDuringDrag;

    private bool _isLoopRunning;
    private readonly Stopwatch _frameWatch = new();
    private double _lastFrameSec;
    private double _simTime;
    private double _gravityCenterX = 520;
    private double _gravityCenterY = 340;

    // Bounding box of currently rendered elements (for FitToView)
    private Rect _renderedBounds = new(100, 100, 800, 520);

    // Right-click drag-to-connect state (A -> B one-way by default)
    private NetworkNodeVisual? _rightConnectSource;
    private NetworkNodeVisual? _rightConnectTarget;
    private Point _rightConnectCursorWorld;
    private Line? _previewConnectLine;
    private Polygon? _previewConnectArrow;

    private bool _isPanning;
    private Point _panStartMouse;
    private double _panStartX;
    private double _panStartY;

    private CharacterProfile? _draggingNode;
    private NetworkNodeVisual? _draggingNodeVisual;
    private Point _dragStartMouseWorld;
    private double _dragStartNodeX;
    private double _dragStartNodeY;
    private double _dragTargetX;
    private double _dragTargetY;
    private bool _nodeMovedDuringDrag;

    private const double NodeRadius = 31;
    private const string DefaultNetworkHint = "✧ 左键拖拽人物球牵引星群 · 右键从人物球拉线至另一角色建立单向关系 · 悬停显示关系并聚焦 · 滚轮缩放 · 双击打开档案";

    private static readonly (string Label, string Color)[] RelationPresets =
    [
        ("挚友", "#5EEAD4"),
        ("搭档", "#D9B66B"),
        ("爱恋", "#F472B6"),
        ("宿敌", "#F06A7B"),
        ("师徒", "#6E8EFB"),
        ("血缘", "#A78BFA"),
        ("契约", "#F59E0B"),
        ("单恋", "#38BDF8")
    ];

    public RelationshipGraphView()
    {
        InitializeComponent();
        BuildInspectorPresets();
        Loaded += (_, _) =>
        {
            DrawStarfieldBackdrop();
            RefreshGraph();
            UpdateRenderLoopState();
        };
        Unloaded += (_, _) => StopRenderLoop(syncPositions: true);
        IsVisibleChanged += (_, _) => UpdateRenderLoopState();
        SizeChanged += (_, _) =>
        {
            DrawStarfieldBackdrop();
            if (!_hasFittedOnce && GraphViewport.ActualWidth > 80 && GraphViewport.ActualHeight > 80)
            {
                _hasFittedOnce = true;
                FitToView();
            }
        };
        DataContextChanged += (_, _) => BindViewModel();
    }

    private void BindViewModel()
    {
        if (_vm is not null)
            _vm.WorldChanged -= OnWorldOrDataChanged;

        _vm = DataContext as MainViewModel;
        if (_vm is not null)
        {
            _vm.WorldChanged += OnWorldOrDataChanged;
            OnWorldOrDataChanged();
        }
    }

    private void OnWorldOrDataChanged()
    {
        _selectedNode = null;
        _selectedEdge = null;
        _hoveredNode = null;
        _hoveredEdge = null;
        _draggingNode = null;
        _draggingNodeVisual = null;
        _draggingHierNode = null;
        _hierDragSubtree.Clear();
        _networkNodes.Clear();
        _networkNodeMap.Clear();
        _networkEdges.Clear();
        _springPairs.Clear();
        _hierNodes.Clear();
        _hierEdges.Clear();

        _hasFittedOnce = false;
        CancelRightConnect();
        RefreshGroupFilterOptions();
        RefreshGraph();
        if (GraphViewport.ActualWidth > 80 && GraphViewport.ActualHeight > 80)
        {
            _hasFittedOnce = true;
            FitToView();
        }
    }

    public void RefreshGraph()
    {
        if (_vm?.CurrentWorld is null) return;
        BuildInspectorPresets();
        RefreshGroupFilterOptions();
        RenderCanvas();
        RefreshInspector();
        UpdateRenderLoopState();
    }

    private void SwitchViewMode_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag && Enum.TryParse<RelationViewMode>(tag, out var mode))
            SetViewMode(mode);
    }

    private void SetViewMode(RelationViewMode mode)
    {
        if (_viewMode == RelationViewMode.Network && mode != RelationViewMode.Network)
            SyncPhysicsPositionsToModel();

        _viewMode = mode;
        _hoveredNode = null;
        _hoveredEdge = null;
        _draggingHierNode = null;
        _hierDragSubtree.Clear();

        if (mode != RelationViewMode.Network)
            CancelRightConnect();

        ModeNetworkBtn.Style = (Style)FindResource(mode == RelationViewMode.Network ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        ModeHierarchyTreeBtn.Style = (Style)FindResource(mode == RelationViewMode.HierarchyTree ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");

        NetworkToolsBar.Visibility = mode == RelationViewMode.Network ? Visibility.Visible : Visibility.Collapsed;
        HierarchyTreeToolsBar.Visibility = mode == RelationViewMode.HierarchyTree ? Visibility.Visible : Visibility.Collapsed;
        NetworkStatsPill.Visibility = mode == RelationViewMode.Network ? Visibility.Visible : Visibility.Collapsed;

        if (mode == RelationViewMode.Network)
        {
            UiLocalizer.SetLocalizedContent(AutoLayoutBtn, "✧ 星环排布");
            AutoLayoutBtn.ToolTip = Loc.Tr("将角色自动排列成优雅的星环阵型");
        }
        else
        {
            UiLocalizer.SetLocalizedContent(AutoLayoutBtn, "✧ 重置树形");
            AutoLayoutBtn.ToolTip = Loc.Tr("清除手动拖动位置，重新按势力与上下级自动排布");
        }

        RenderCanvas();
        UpdateRenderLoopState();
        FitToView();
    }

    private void BuildInspectorPresets()
    {
        RelationPresetChips.Children.Clear();
        foreach (var (lbl, col) in RelationPresets)
        {
            var translatedLbl = Loc.Tr(lbl);
            var btn = new Button
            {
                Content = translatedLbl, Style = (Style)FindResource("GhostButtonStyle"),
                Padding = new Thickness(8, 3, 8, 3), FontSize = 11.5, Margin = new Thickness(0, 0, 6, 6)
            };
            btn.Click += (_, _) =>
            {
                if (_selectedEdge is null) return;
                _selectedEdge.Label = translatedLbl;
                _selectedEdge.Color = col;
                _suppressUpdates = true;
                EdgeLabelBox.Text = translatedLbl;
                _suppressUpdates = false;
                UpdateSelectedEdgeVisualOrRebuild();
                _vm?.MarkDirty();
            };
            RelationPresetChips.Children.Add(btn);
        }

        EdgeColorSwatches.Children.Clear();
        foreach (var hex in MainViewModel.StarPalette)
        {
            var color = (Color)ColorConverter.ConvertFromString(hex);
            var btn = new Button { Width = 22, Height = 22, Margin = new Thickness(0, 0, 6, 6), Cursor = Cursors.Hand, ToolTip = hex };
            var tpl = new ControlTemplate(typeof(Button));
            var bd = new FrameworkElementFactory(typeof(Border));
            bd.SetValue(Border.CornerRadiusProperty, new CornerRadius(11));
            bd.SetValue(Border.BackgroundProperty, new SolidColorBrush(color));
            bd.SetValue(Border.BorderBrushProperty, new SolidColorBrush(Color.FromArgb(140, 255, 255, 255)));
            bd.SetValue(Border.BorderThicknessProperty, new Thickness(1));
            tpl.VisualTree = bd;
            btn.Template = tpl;
            btn.Click += (_, _) =>
            {
                if (_selectedEdge is null) return;
                _selectedEdge.Color = hex;
                UpdateSelectedEdgeVisualOrRebuild();
                _vm?.MarkDirty();
            };
            EdgeColorSwatches.Children.Add(btn);
        }
    }

    private void DrawStarfieldBackdrop()
    {
        StarfieldCanvas.Children.Clear();
        var w = GraphViewport.ActualWidth;
        var h = GraphViewport.ActualHeight;
        if (w < 40 || h < 40) return;

        var cx = w * 0.5;
        var cy = h * 0.5;
        double[] radii = [140, 255, 380];
        foreach (var r in radii)
        {
            var ring = new Ellipse
            {
                Width = r * 2, Height = r * 2,
                Stroke = new SolidColorBrush(Color.FromArgb(24, 217, 182, 107)),
                StrokeThickness = 1, StrokeDashArray = new DoubleCollection { 6, 8 }
            };
            Canvas.SetLeft(ring, cx - r);
            Canvas.SetTop(ring, cy - r);
            StarfieldCanvas.Children.Add(ring);
        }

        var rng = new Random(20261214);
        for (int i = 0; i < 85; i++)
        {
            var size = rng.NextDouble() * 2.2 + 0.8;
            var alpha = (byte)rng.Next(40, 165);
            var dot = new Ellipse
            {
                Width = size, Height = size,
                Fill = new SolidColorBrush(rng.Next(5) == 0
                    ? Color.FromArgb(alpha, 240, 210, 140)
                    : Color.FromArgb(alpha, 196, 215, 255))
            };
            Canvas.SetLeft(dot, rng.NextDouble() * w);
            Canvas.SetTop(dot, rng.NextDouble() * h);
            StarfieldCanvas.Children.Add(dot);
        }
    }

    private void RefreshGroupFilterOptions()
    {
        if (_vm?.CurrentWorld is null) return;
        _suppressUpdates = true;
        var groups = new List<string> { "全部势力" };
        groups.AddRange(_vm.CurrentWorld.Characters
            .Select(c => c.Faction?.Trim())
            .Where(f => !string.IsNullOrWhiteSpace(f))
            .Distinct()
            .OrderBy(f => f)!);
        GroupFilterBox.ItemsSource = groups;
        if (!groups.Contains(_groupFilter)) _groupFilter = "全部势力";
        GroupFilterBox.SelectedItem = _groupFilter;
        _suppressUpdates = false;
    }

    private List<CharacterProfile> GetVisibleCharacters()
    {
        if (_vm?.CurrentWorld is null) return [];
        IEnumerable<CharacterProfile> chars = _vm.CurrentWorld.Characters;
        if (_groupFilter != "全部势力")
            chars = chars.Where(c => string.Equals(c.Faction?.Trim(), _groupFilter, StringComparison.OrdinalIgnoreCase));
        return chars.ToList();
    }

    // ==================== 60FPS SIMULATION & RENDER LOOP (ALWAYS DYNAMIC) ====================
    private void UpdateRenderLoopState()
    {
        bool shouldRun = IsLoaded && IsVisible && _viewMode == RelationViewMode.Network && _networkNodes.Count > 0;
        if (shouldRun && !_isLoopRunning)
        {
            _isLoopRunning = true;
            _frameWatch.Restart();
            _lastFrameSec = 0;
            CompositionTarget.Rendering += OnCompositionTargetRendering;
        }
        else if (!shouldRun && _isLoopRunning)
        {
            StopRenderLoop(syncPositions: true);
        }
    }

    private void StopRenderLoop(bool syncPositions)
    {
        if (_isLoopRunning)
        {
            CompositionTarget.Rendering -= OnCompositionTargetRendering;
            _frameWatch.Stop();
            _isLoopRunning = false;
        }
        if (syncPositions)
            SyncPhysicsPositionsToModel();
    }

    private void SyncPhysicsPositionsToModel()
    {
        foreach (var n in _networkNodes)
        {
            n.Character.GraphX = Math.Round(n.X, 1);
            n.Character.GraphY = Math.Round(n.Y, 1);
        }
    }

    private void OnCompositionTargetRendering(object? sender, EventArgs e)
    {
        if (_viewMode != RelationViewMode.Network || _networkNodes.Count == 0) return;

        double nowSec = _frameWatch.Elapsed.TotalSeconds;
        double dt = nowSec - _lastFrameSec;
        _lastFrameSec = nowSec;

        if (dt <= 0.0005) return;
        if (dt > 0.033) dt = 0.033;

        _simTime += dt;

        StepNetworkPhysics(dt);
        UpdateNetworkVisualTransformsAndSpotlight(dt);
    }

    private void StepNetworkPhysics(double dt)
    {
        int count = _networkNodes.Count;
        if (count == 0) return;

        var fx = new double[count];
        var fy = new double[count];

        double canvasW = GraphCanvas.Width;
        double canvasH = GraphCanvas.Height;
        const double margin = 86.0;

        double sizeScale = Math.Clamp(count / 24.0, 0.45, 1.45);
        double repelK = 195000.0 / Math.Sqrt(sizeScale);
        double minDist = 114.0;
        double baseCenterK = count > 20 ? 0.26 : 0.34;
        double baseSpringK = 5.4;

        // 1. Pairwise repulsion + soft collision separation
        for (int i = 0; i < count; i++)
        {
            var ni = _networkNodes[i];
            for (int j = i + 1; j < count; j++)
            {
                var nj = _networkNodes[j];
                double dx = nj.X - ni.X;
                double dy = nj.Y - ni.Y;
                double distSq = dx * dx + dy * dy;

                if (distSq > 950.0 * 950.0) continue;

                double dist = Math.Sqrt(distSq + 0.04);
                double ux = dx / dist;
                double uy = dy / dist;

                double repel = repelK / (distSq + 2600.0);
                if (dist < minDist)
                    repel += (minDist - dist) * 20.0;

                double rx = ux * repel;
                double ry = uy * repel;

                fx[i] -= rx;
                fy[i] -= ry;
                fx[j] += rx;
                fy[j] += ry;
            }
        }

        // 2. Elastic spring attraction along relationships
        for (int k = 0; k < _springPairs.Count; k++)
        {
            var (ia, ib, restLen, stiffScale) = _springPairs[k];
            var a = _networkNodes[ia];
            var b = _networkNodes[ib];
            double dx = b.X - a.X;
            double dy = b.Y - a.Y;
            double dist = Math.Sqrt(dx * dx + dy * dy + 0.04);
            double ux = dx / dist;
            double uy = dy / dist;

            double displacement = dist - restLen;
            bool involvesDrag = ReferenceEquals(a, _draggingNodeVisual) || ReferenceEquals(b, _draggingNodeVisual);
            double springK = baseSpringK * stiffScale * (involvesDrag ? 1.45 : 1.0);
            double force = displacement * springK;

            double sx = ux * force;
            double sy = uy * force;

            double pullA = ReferenceEquals(b, _draggingNodeVisual) ? 1.28 : 1.0;
            double pullB = ReferenceEquals(a, _draggingNodeVisual) ? 1.28 : 1.0;
            fx[ia] += sx * pullA;
            fy[ia] += sy * pullA;
            fx[ib] -= sx * pullB;
            fy[ib] -= sy * pullB;
        }

        // 3. Center gravity + organic celestial flowing drift + integration
        double damping = Math.Exp(-3.7 * dt);
        double hoveredDamping = Math.Exp(-9.0 * dt);
        const double maxAccel = 2600.0;
        const double maxSpeed = 680.0;

        for (int i = 0; i < count; i++)
        {
            var n = _networkNodes[i];

            if (ReferenceEquals(n, _draggingNodeVisual))
            {
                double nextX = Math.Clamp(_dragTargetX, margin, canvasW - margin);
                double nextY = Math.Clamp(_dragTargetY, margin, canvasH - margin);
                n.Vx = Math.Clamp((nextX - n.X) / dt * 0.25, -260, 260);
                n.Vy = Math.Clamp((nextY - n.Y) / dt * 0.25, -260, 260);
                n.X = nextX;
                n.Y = nextY;
                continue;
            }

            double centerPull = n.Degree > 0
                ? baseCenterK + 0.075 * Math.Min(n.Degree, 6)
                : baseCenterK * 0.58;
            fx[i] += (_gravityCenterX - n.X) * centerPull;
            fy[i] += (_gravityCenterY - n.Y) * centerPull;

            bool isHoveredSteady = ReferenceEquals(n, _hoveredNode) && _draggingNodeVisual is null;
            if (!isHoveredSteady)
            {
                fx[i] += Math.Sin(_simTime * n.FreqX + n.PhaseX) * 26.0
                       + Math.Cos(_simTime * 0.31 + n.Y * 0.0045) * 16.0;
                fy[i] += Math.Cos(_simTime * n.FreqY + n.PhaseY) * 26.0
                       + Math.Sin(_simTime * 0.27 + n.X * 0.0045) * 16.0;
            }

            if (n.X < margin + 35) fx[i] += (margin + 35 - n.X) * 12.0;
            else if (n.X > canvasW - margin - 35) fx[i] -= (n.X - (canvasW - margin - 35)) * 12.0;
            if (n.Y < margin + 35) fy[i] += (margin + 35 - n.Y) * 12.0;
            else if (n.Y > canvasH - margin - 35) fy[i] -= (n.Y - (canvasH - margin - 35)) * 12.0;

            double accSq = fx[i] * fx[i] + fy[i] * fy[i];
            if (accSq > maxAccel * maxAccel)
            {
                double inv = maxAccel / Math.Sqrt(accSq);
                fx[i] *= inv;
                fy[i] *= inv;
            }

            double damp = isHoveredSteady ? hoveredDamping : damping;
            n.Vx = (n.Vx + fx[i] * dt) * damp;
            n.Vy = (n.Vy + fy[i] * dt) * damp;

            double spdSq = n.Vx * n.Vx + n.Vy * n.Vy;
            if (spdSq > maxSpeed * maxSpeed)
            {
                double inv = maxSpeed / Math.Sqrt(spdSq);
                n.Vx *= inv;
                n.Vy *= inv;
            }

            n.X = Math.Clamp(n.X + n.Vx * dt, margin, canvasW - margin);
            n.Y = Math.Clamp(n.Y + n.Vy * dt, margin, canvasH - margin);
        }
    }

    private void UpdateNetworkVisualTransformsAndSpotlight(double dt)
    {
        double lerpFactor = Math.Min(1.0, dt * 13.5);

        var focusNode = _draggingNodeVisual ?? _hoveredNode;
        var focusEdge = focusNode is null ? _hoveredEdge : null;
        bool isRightConnecting = _rightConnectSource is not null;
        bool hasSpotlight = !isRightConnecting && (focusNode is not null || focusEdge is not null);

        HashSet<string>? litNodeIds = null;
        if (hasSpotlight)
        {
            litNodeIds = new HashSet<string>();
            if (focusNode is not null)
            {
                litNodeIds.Add(focusNode.Character.Id);
                foreach (var edge in _networkEdges)
                {
                    if (ReferenceEquals(edge.Source, focusNode))
                        litNodeIds.Add(edge.Target.Character.Id);
                    else if (ReferenceEquals(edge.Target, focusNode))
                        litNodeIds.Add(edge.Source.Character.Id);
                }
            }
            else if (focusEdge is not null)
            {
                litNodeIds.Add(focusEdge.Source.Character.Id);
                litNodeIds.Add(focusEdge.Target.Character.Id);
            }
        }

        foreach (var n in _networkNodes)
        {
            n.PosTransform.X = n.X - n.HalfWidth;
            n.PosTransform.Y = n.Y - n.AnchorY;

            bool isConnectHighlight = ReferenceEquals(n, _rightConnectSource) || ReferenceEquals(n, _rightConnectTarget);
            bool isPrimaryFocus = isConnectHighlight
                               || ReferenceEquals(n, focusNode)
                               || (focusEdge is not null && (ReferenceEquals(n, focusEdge.Source) || ReferenceEquals(n, focusEdge.Target)));
            bool isLit = !hasSpotlight || (litNodeIds is not null && litNodeIds.Contains(n.Character.Id));
            bool isSelected = ReferenceEquals(_selectedNode, n.Character) || isConnectHighlight;

            double targetOpacity = isLit ? 1.0 : 0.16;
            double targetScale = isConnectHighlight || ReferenceEquals(n, focusNode) ? 1.09 : (isPrimaryFocus ? 1.04 : 1.0);
            double targetHalo = isPrimaryFocus ? 1.0 : (isSelected ? 0.85 : (isLit ? 0.48 : 0.08));

            n.CurrentOpacity += (targetOpacity - n.CurrentOpacity) * lerpFactor;
            n.CurrentScale += (targetScale - n.CurrentScale) * lerpFactor;
            n.CurrentHaloOpacity += (targetHalo - n.CurrentHaloOpacity) * lerpFactor;

            n.Container.Opacity = n.CurrentOpacity;
            n.ScaleTransform.ScaleX = n.CurrentScale;
            n.ScaleTransform.ScaleY = n.CurrentScale;
            n.HaloEllipse.Opacity = n.CurrentHaloOpacity;
            n.SelectionRing.Visibility = isSelected ? Visibility.Visible : Visibility.Collapsed;

            int desiredZ = isConnectHighlight || ReferenceEquals(n, focusNode) ? 44 : (isLit ? 32 : 12);
            if (Panel.GetZIndex(n.Container) != desiredZ)
                Panel.SetZIndex(n.Container, desiredZ);
        }

        foreach (var edge in _networkEdges)
        {
            var sx = edge.Source.X;
            var sy = edge.Source.Y;
            var tx = edge.Target.X;
            var ty = edge.Target.Y;

            double dx = tx - sx;
            double dy = ty - sy;
            double dist = Math.Max(1.0, Math.Sqrt(dx * dx + dy * dy));
            double ux = dx / dist;
            double uy = dy / dist;
            double nx = -uy;
            double ny = ux;
            if (string.CompareOrdinal(edge.Source.Character.Id, edge.Target.Character.Id) > 0)
            {
                nx = -nx;
                ny = -ny;
            }

            double pad = NodeRadius + 3.0;
            Point start = dist > pad * 2 + 4
                ? new Point(sx + ux * pad, sy + uy * pad)
                : new Point(sx, sy);
            Point end = dist > pad * 2 + 4
                ? new Point(tx - ux * pad, ty - uy * pad)
                : new Point(tx, ty);

            Point mid = new((start.X + end.X) * 0.5, (start.Y + end.Y) * 0.5);
            Point ctrl = new(mid.X + nx * edge.BendOffset, mid.Y + ny * edge.BendOffset);

            edge.CurveFigure.StartPoint = start;
            edge.CurveSegment.Point1 = ctrl;
            edge.CurveSegment.Point2 = end;

            bool isSelectedEdge = ReferenceEquals(_selectedEdge, edge.Relationship);
            bool isConnectedToFocus =
                (focusNode is not null && (ReferenceEquals(edge.Source, focusNode) || ReferenceEquals(edge.Target, focusNode)))
                || ReferenceEquals(edge, focusEdge);

            double targetEdgeOpacity;
            double targetStrokeThickness;
            double targetLabelOpacity;

            if (hasSpotlight)
            {
                if (isConnectedToFocus)
                {
                    targetEdgeOpacity = 0.96;
                    targetStrokeThickness = ReferenceEquals(edge, focusEdge) || isSelectedEdge ? 2.8 : 2.2;
                    targetLabelOpacity = 1.0;
                }
                else
                {
                    targetEdgeOpacity = 0.08;
                    targetStrokeThickness = 1.1;
                    targetLabelOpacity = 0.0;
                }
            }
            else
            {
                targetEdgeOpacity = isSelectedEdge ? 0.96 : 0.42;
                targetStrokeThickness = isSelectedEdge ? 2.8 : 1.4;
                targetLabelOpacity = isSelectedEdge ? 0.95 : 0.0;
            }

            edge.CurrentEdgeOpacity += (targetEdgeOpacity - edge.CurrentEdgeOpacity) * lerpFactor;
            edge.CurrentLabelOpacity += (targetLabelOpacity - edge.CurrentLabelOpacity) * lerpFactor;

            edge.VisiblePath.Opacity = edge.CurrentEdgeOpacity;
            edge.VisiblePath.StrokeThickness = targetStrokeThickness;

            int desiredEdgeZ = isConnectedToFocus || isSelectedEdge ? 22 : 4;
            if (Panel.GetZIndex(edge.VisiblePath) != desiredEdgeZ)
                Panel.SetZIndex(edge.VisiblePath, desiredEdgeZ);

            bool showArrows = dist > NodeRadius * 2 + 16;
            if (showArrows)
            {
                UpdateArrowPolygon(edge.EndArrow, ctrl, end);
                edge.EndArrow.Opacity = edge.CurrentEdgeOpacity;
                edge.EndArrow.Visibility = Visibility.Visible;
                if (Panel.GetZIndex(edge.EndArrow) != desiredEdgeZ)
                    Panel.SetZIndex(edge.EndArrow, desiredEdgeZ);

                if (edge.Relationship.IsBidirectional)
                {
                    UpdateArrowPolygon(edge.StartArrow, ctrl, start);
                    edge.StartArrow.Opacity = edge.CurrentEdgeOpacity;
                    edge.StartArrow.Visibility = Visibility.Visible;
                    if (Panel.GetZIndex(edge.StartArrow) != desiredEdgeZ)
                        Panel.SetZIndex(edge.StartArrow, desiredEdgeZ);
                }
                else
                {
                    edge.StartArrow.Visibility = Visibility.Collapsed;
                }
            }
            else
            {
                edge.EndArrow.Visibility = Visibility.Collapsed;
                edge.StartArrow.Visibility = Visibility.Collapsed;
            }

            if (edge.CurrentLabelOpacity > 0.02)
            {
                string desiredText = FormatEdgeLabel(edge);
                if (edge.LabelText.Text != desiredText)
                {
                    edge.LabelText.Text = desiredText;
                    edge.LabelPill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
                    edge.LabelHalfWidth = edge.LabelPill.DesiredSize.Width * 0.5;
                    edge.LabelHalfHeight = edge.LabelPill.DesiredSize.Height * 0.5;
                }

                double t = 0.5;
                if (focusNode is not null && isConnectedToFocus)
                    t = ReferenceEquals(edge.Source, focusNode) ? 0.56 : 0.44;

                double omt = 1.0 - t;
                double lx = omt * omt * start.X + 2 * omt * t * ctrl.X + t * t * end.X;
                double ly = omt * omt * start.Y + 2 * omt * t * ctrl.Y + t * t * end.Y;

                edge.LabelTransform.X = lx - edge.LabelHalfWidth;
                edge.LabelTransform.Y = ly - edge.LabelHalfHeight;
                edge.LabelPill.Opacity = edge.CurrentLabelOpacity;
                edge.LabelPill.Visibility = Visibility.Visible;
                edge.LabelPill.IsHitTestVisible = edge.CurrentLabelOpacity > 0.45;
                int desiredLabelZ = isConnectedToFocus ? 48 : 26;
                if (Panel.GetZIndex(edge.LabelPill) != desiredLabelZ)
                    Panel.SetZIndex(edge.LabelPill, desiredLabelZ);
            }
            else
            {
                edge.LabelPill.Visibility = Visibility.Collapsed;
                edge.LabelPill.IsHitTestVisible = false;
            }
        }

        if (_rightConnectSource is not null)
            UpdateRightConnectPreview();
    }

    private static string FormatEdgeLabel(NetworkEdgeVisual edge)
    {
        var baseLabel = string.IsNullOrWhiteSpace(edge.Relationship.Label) ? "关系" : edge.Relationship.Label;
        if (edge.Relationship.IsBidirectional)
            return $"↔ {baseLabel}";
        return edge.Target.X >= edge.Source.X ? $"{baseLabel} →" : $"← {baseLabel}";
    }

    private static void UpdateArrowPolygon(Polygon poly, Point from, Point tip)
    {
        double dx = tip.X - from.X;
        double dy = tip.Y - from.Y;
        double len = Math.Max(1.0, Math.Sqrt(dx * dx + dy * dy));
        double ux = dx / len;
        double uy = dy / len;
        double px = -uy;
        double py = ux;
        const double arrowLen = 9.5;
        const double arrowHalfWidth = 4.4;
        var left = new Point(tip.X - ux * arrowLen + px * arrowHalfWidth, tip.Y - uy * arrowLen + py * arrowHalfWidth);
        var right = new Point(tip.X - ux * arrowLen - px * arrowHalfWidth, tip.Y - uy * arrowLen - py * arrowHalfWidth);

        var pts = poly.Points;
        if (pts.Count != 3)
        {
            poly.Points = new PointCollection { tip, left, right };
        }
        else
        {
            pts[0] = tip;
            pts[1] = left;
            pts[2] = right;
        }
    }

    // ==================== MAIN RENDER DISPATCH ====================
    private void RenderCanvas()
    {
        GraphCanvas.Children.Clear();
        _previewConnectLine = null;
        _previewConnectArrow = null;
        _rightConnectSource = null;
        _rightConnectTarget = null;
        if (_vm?.CurrentWorld is null) return;

        switch (_viewMode)
        {
            case RelationViewMode.Network:
                BuildNetworkScene();
                break;
            case RelationViewMode.HierarchyTree:
                RenderHierarchyTreeMode();
                break;
        }
    }

    // ==================== MODE 1: DYNAMIC CONSTELLATION NETWORK ====================
    private void BuildNetworkScene()
    {
        if (_vm?.CurrentWorld is null) return;

        var prevPhysics = _networkNodes.ToDictionary(
            n => n.Character.Id,
            n => (n.X, n.Y, n.Vx, n.Vy));

        var prevHoveredNodeId = _hoveredNode?.Character.Id;
        var prevHoveredEdgeRel = _hoveredEdge?.Relationship;

        _networkNodes.Clear();
        _networkNodeMap.Clear();
        _networkEdges.Clear();
        _springPairs.Clear();
        _hoveredNode = null;
        _hoveredEdge = null;

        var visibleChars = GetVisibleCharacters();
        var visibleMap = visibleChars.ToDictionary(c => c.Id, c => c);

        var visibleRels = _vm.CurrentWorld.Relationships
            .Where(r => visibleMap.ContainsKey(r.SourceCharacterId) && visibleMap.ContainsKey(r.TargetCharacterId))
            .ToList();

        NetworkStatsText.Text = $"✦ 已加载：{visibleChars.Count} 人物 · {visibleRels.Count} 关系";

        for (int idx = 0; idx < visibleChars.Count; idx++)
        {
            var ch = visibleChars[idx];
            double x = ch.GraphX;
            double y = ch.GraphY;
            double vx = 0, vy = 0;

            if (prevPhysics.TryGetValue(ch.Id, out var prev))
            {
                x = prev.X;
                y = prev.Y;
                vx = prev.Vx;
                vy = prev.Vy;
            }
            else if (x < 60 || y < 60 || x > GraphCanvas.Width - 60 || y > GraphCanvas.Height - 60)
            {
                x = 520 + Math.Cos(idx * 2.39996) * (70 + 28 * Math.Sqrt(idx));
                y = 340 + Math.Sin(idx * 2.39996) * (70 + 28 * Math.Sqrt(idx));
            }

            var nodeVis = CreateNetworkNodeVisual(ch, x, y, vx, vy);
            _networkNodes.Add(nodeVis);
            _networkNodeMap[ch.Id] = nodeVis;

            if (prevHoveredNodeId == ch.Id)
                _hoveredNode = nodeVis;
            if (ReferenceEquals(_draggingNode, ch))
                _draggingNodeVisual = nodeVis;
        }

        for (int i = 0; i < _networkNodes.Count; i++)
        {
            for (int j = i + 1; j < _networkNodes.Count; j++)
            {
                double dx = _networkNodes[j].X - _networkNodes[i].X;
                double dy = _networkNodes[j].Y - _networkNodes[i].Y;
                if (dx * dx + dy * dy < 36.0)
                {
                    double angle = (i * 1.7 + j * 2.39996);
                    _networkNodes[j].X += Math.Cos(angle) * 48.0;
                    _networkNodes[j].Y += Math.Sin(angle) * 48.0;
                }
            }
        }

        if (_networkNodes.Count > 0 && prevPhysics.Count == 0)
        {
            _gravityCenterX = Math.Clamp(_networkNodes.Average(n => n.X), 360, GraphCanvas.Width - 360);
            _gravityCenterY = Math.Clamp(_networkNodes.Average(n => n.Y), 280, GraphCanvas.Height - 280);
        }

        var pairGroups = visibleRels
            .GroupBy(r => string.CompareOrdinal(r.SourceCharacterId, r.TargetCharacterId) < 0
                ? (r.SourceCharacterId, r.TargetCharacterId)
                : (r.TargetCharacterId, r.SourceCharacterId));

        foreach (var group in pairGroups)
        {
            var list = group.ToList();
            var nodeA = _networkNodeMap[group.Key.Item1];
            var nodeB = _networkNodeMap[group.Key.Item2];

            nodeA.Degree += list.Count;
            nodeB.Degree += list.Count;

            for (int i = 0; i < list.Count; i++)
            {
                var rel = list[i];
                var src = _networkNodeMap[rel.SourceCharacterId];
                var dst = _networkNodeMap[rel.TargetCharacterId];
                double bendOffset = list.Count == 1 ? 0.0 : (i - (list.Count - 1) / 2.0) * 52.0;
                var edgeVis = CreateNetworkEdgeVisual(rel, src, dst, bendOffset);
                _networkEdges.Add(edgeVis);
                if (ReferenceEquals(prevHoveredEdgeRel, rel))
                    _hoveredEdge = edgeVis;
            }
        }

        var nodeIndexMap = new Dictionary<string, int>(_networkNodes.Count);
        for (int i = 0; i < _networkNodes.Count; i++)
            nodeIndexMap[_networkNodes[i].Character.Id] = i;

        var addedPairs = new HashSet<(string, string)>();
        foreach (var edge in _networkEdges)
        {
            var k = string.CompareOrdinal(edge.Source.Character.Id, edge.Target.Character.Id) < 0
                ? (edge.Source.Character.Id, edge.Target.Character.Id)
                : (edge.Target.Character.Id, edge.Source.Character.Id);
            if (!addedPairs.Add(k)) continue;

            int combinedDeg = edge.Source.Degree + edge.Target.Degree;
            double restLen = 178.0 + Math.Min(combinedDeg, 12) * 4.5;
            _springPairs.Add((nodeIndexMap[edge.Source.Character.Id], nodeIndexMap[edge.Target.Character.Id], restLen, 1.0));
        }

        UpdateNetworkVisualTransformsAndSpotlight(1.0);
        UpdateNetworkBounds();
        UpdateRenderLoopState();
    }

    private NetworkNodeVisual CreateNetworkNodeVisual(CharacterProfile ch, double x, double y, double vx, double vy)
    {
        var accent = ParseColor(ch.ThemeColor, Color.FromRgb(217, 182, 107));
        var isSelected = ReferenceEquals(_selectedNode, ch);

        var container = new StackPanel
        {
            HorizontalAlignment = HorizontalAlignment.Center,
            Cursor = Cursors.Hand
        };

        const double outerHaloDiameter = NodeRadius * 2 + 24;
        var avatarGrid = new Grid
        {
            Width = outerHaloDiameter,
            Height = outerHaloDiameter,
            HorizontalAlignment = HorizontalAlignment.Center
        };

        var haloBrush = new RadialGradientBrush
        {
            GradientOrigin = new Point(0.5, 0.5),
            Center = new Point(0.5, 0.5),
            RadiusX = 0.5,
            RadiusY = 0.5
        };
        haloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(145, accent.R, accent.G, accent.B), 0.55));
        haloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(48, accent.R, accent.G, accent.B), 0.78));
        haloBrush.GradientStops.Add(new GradientStop(Color.FromArgb(0, accent.R, accent.G, accent.B), 1.0));
        haloBrush.Freeze();

        var haloEllipse = new Ellipse
        {
            Width = outerHaloDiameter,
            Height = outerHaloDiameter,
            Fill = haloBrush,
            Opacity = 0.48,
            IsHitTestVisible = false
        };
        avatarGrid.Children.Add(haloEllipse);

        var selectionRing = new Ellipse
        {
            Width = NodeRadius * 2 + 11,
            Height = NodeRadius * 2 + 11,
            Stroke = new SolidColorBrush(Color.FromRgb(240, 210, 140)),
            StrokeThickness = 1.8,
            StrokeDashArray = new DoubleCollection { 4, 3 },
            Visibility = isSelected ? Visibility.Visible : Visibility.Collapsed,
            IsHitTestVisible = false
        };
        avatarGrid.Children.Add(selectionRing);

        var coreEllipse = new Ellipse
        {
            Width = NodeRadius * 2,
            Height = NodeRadius * 2,
            Fill = new SolidColorBrush(Color.FromArgb(242, 18, 27, 52)),
            Stroke = new SolidColorBrush(Color.FromArgb(235, accent.R, accent.G, accent.B)),
            StrokeThickness = 2.3
        };
        avatarGrid.Children.Add(coreEllipse);

        var bmp = ImagePathResolver.LoadBitmap(ch.AvatarFile, 160);
        if (bmp is not null)
        {
            avatarGrid.Children.Add(new Ellipse
            {
                Width = NodeRadius * 2 - 4,
                Height = NodeRadius * 2 - 4,
                Fill = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill },
                IsHitTestVisible = false
            });
        }
        else
        {
            avatarGrid.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(ch.Name) ? "✦" : ch.Name[..1],
                FontFamily = (FontFamily)FindResource("FontDisplay"),
                FontSize = 24,
                Foreground = new SolidColorBrush(accent),
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
                IsHitTestVisible = false
            });
        }

        container.Children.Add(avatarGrid);

        var namePill = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(220, 12, 18, 36)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(110, accent.R, accent.G, accent.B)),
            BorderThickness = new Thickness(1),
            CornerRadius = new CornerRadius(9),
            Padding = new Thickness(9, 2.5, 9, 2.5),
            Margin = new Thickness(0, -3, 0, 0),
            HorizontalAlignment = HorizontalAlignment.Center
        };
        var nameStack = new StackPanel();
        nameStack.Children.Add(new TextBlock
        {
            Text = ch.Name,
            FontSize = 12,
            FontWeight = FontWeights.SemiBold,
            Foreground = (Brush)FindResource("TextPrimaryBrush"),
            HorizontalAlignment = HorizontalAlignment.Center
        });
        if (!string.IsNullOrWhiteSpace(ch.Title))
        {
            nameStack.Children.Add(new TextBlock
            {
                Text = ch.Title,
                FontSize = 10,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                HorizontalAlignment = HorizontalAlignment.Center
            });
        }
        namePill.Child = nameStack;
        container.Children.Add(namePill);

        container.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        double halfW = container.DesiredSize.Width * 0.5;
        double anchorY = outerHaloDiameter * 0.5;

        var scaleTf = new ScaleTransform(1.0, 1.0, halfW, anchorY);
        var posTf = new TranslateTransform(x - halfW, y - anchorY);
        var tg = new TransformGroup();
        tg.Children.Add(scaleTf);
        tg.Children.Add(posTf);
        container.RenderTransform = tg;

        int hash = StringComparer.Ordinal.GetHashCode(ch.Id);
        var rng = new Random(hash);

        var vis = new NetworkNodeVisual
        {
            Character = ch,
            X = x,
            Y = y,
            Vx = vx,
            Vy = vy,
            PhaseX = rng.NextDouble() * Math.PI * 2.0,
            PhaseY = rng.NextDouble() * Math.PI * 2.0,
            FreqX = 0.42 + rng.NextDouble() * 0.36,
            FreqY = 0.38 + rng.NextDouble() * 0.36,
            Container = container,
            PosTransform = posTf,
            ScaleTransform = scaleTf,
            HaloEllipse = haloEllipse,
            SelectionRing = selectionRing,
            CoreEllipse = coreEllipse,
            NamePill = namePill,
            AccentColor = accent,
            HalfWidth = halfW,
            AnchorY = anchorY
        };

        container.MouseEnter += (_, _) =>
        {
            if (_draggingNodeVisual is null && _rightConnectSource is null)
                _hoveredNode = vis;
        };
        container.MouseLeave += (_, _) =>
        {
            if (ReferenceEquals(_hoveredNode, vis))
                _hoveredNode = null;
        };
        container.MouseLeftButtonDown += (_, e) =>
        {
            e.Handled = true;
            if (e.ClickCount == 2)
            {
                _vm?.NavigateToCharacter(ch.Id);
                return;
            }

            SelectNode(ch);
            _draggingNode = ch;
            _draggingNodeVisual = vis;
            _hoveredNode = vis;
            _nodeMovedDuringDrag = false;
            _dragStartMouseWorld = e.GetPosition(GraphCanvas);
            _dragStartNodeX = vis.X;
            _dragStartNodeY = vis.Y;
            _dragTargetX = vis.X;
            _dragTargetY = vis.Y;
            GraphViewport.CaptureMouse();
        };
        container.MouseRightButtonDown += (_, e) => StartRightClickConnect(vis, e);

        Panel.SetZIndex(container, 32);
        GraphCanvas.Children.Add(container);
        return vis;
    }

    private NetworkEdgeVisual CreateNetworkEdgeVisual(
        CharacterRelationship rel,
        NetworkNodeVisual src,
        NetworkNodeVisual dst,
        double bendOffset)
    {
        var edgeColor = ParseColor(rel.Color, Color.FromRgb(217, 182, 107));
        var strokeBrush = new SolidColorBrush(edgeColor);

        var fig = new PathFigure { StartPoint = new Point(src.X, src.Y) };
        var seg = new QuadraticBezierSegment(new Point((src.X + dst.X) * 0.5, (src.Y + dst.Y) * 0.5), new Point(dst.X, dst.Y), true);
        fig.Segments.Add(seg);
        var geom = new PathGeometry();
        geom.Figures.Add(fig);

        var hitPath = new Path
        {
            Data = geom,
            Stroke = Brushes.Transparent,
            StrokeThickness = 14,
            Cursor = Cursors.Hand
        };
        Panel.SetZIndex(hitPath, 18);

        var visiblePath = new Path
        {
            Data = geom,
            Stroke = strokeBrush,
            StrokeThickness = 1.4,
            Opacity = 0.42,
            IsHitTestVisible = false
        };
        if (rel.IsDashed)
            visiblePath.StrokeDashArray = new DoubleCollection { 6, 4 };
        Panel.SetZIndex(visiblePath, 4);

        var endArrow = new Polygon
        {
            Points = new PointCollection { new(), new(), new() },
            Fill = strokeBrush,
            Opacity = 0.42,
            IsHitTestVisible = false
        };
        Panel.SetZIndex(endArrow, 4);

        var startArrow = new Polygon
        {
            Points = new PointCollection { new(), new(), new() },
            Fill = strokeBrush,
            Opacity = 0.42,
            Visibility = rel.IsBidirectional ? Visibility.Visible : Visibility.Collapsed,
            IsHitTestVisible = false
        };
        Panel.SetZIndex(startArrow, 4);

        var labelText = new TextBlock
        {
            Text = string.IsNullOrWhiteSpace(rel.Label) ? "关系" : rel.Label,
            FontSize = 11.5,
            FontWeight = FontWeights.SemiBold,
            Foreground = new SolidColorBrush(edgeColor)
        };

        var labelTransform = new TranslateTransform();
        var labelPill = new Border
        {
            Background = new SolidColorBrush(Color.FromArgb(236, 11, 17, 34)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(175, edgeColor.R, edgeColor.G, edgeColor.B)),
            BorderThickness = new Thickness(1.1),
            CornerRadius = new CornerRadius(10),
            Padding = new Thickness(9, 2.5, 9, 2.5),
            Cursor = Cursors.Hand,
            Child = labelText,
            RenderTransform = labelTransform,
            Opacity = 0.0,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false,
            ToolTip = BuildEdgeTooltip(rel, src.Character.Name, dst.Character.Name)
        };
        Panel.SetZIndex(labelPill, 48);

        var edgeVis = new NetworkEdgeVisual
        {
            Relationship = rel,
            Source = src,
            Target = dst,
            BendOffset = bendOffset,
            EdgeColor = edgeColor,
            CurveFigure = fig,
            CurveSegment = seg,
            HitPath = hitPath,
            VisiblePath = visiblePath,
            StrokeBrush = strokeBrush,
            EndArrow = endArrow,
            StartArrow = startArrow,
            LabelPill = labelPill,
            LabelText = labelText,
            LabelTransform = labelTransform
        };

        labelText.Text = FormatEdgeLabel(edgeVis);
        labelPill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        edgeVis.LabelHalfWidth = labelPill.DesiredSize.Width * 0.5;
        edgeVis.LabelHalfHeight = labelPill.DesiredSize.Height * 0.5;

        hitPath.MouseEnter += (_, _) =>
        {
            if (_draggingNodeVisual is null && _rightConnectSource is null)
                _hoveredEdge = edgeVis;
        };
        hitPath.MouseLeave += (_, _) =>
        {
            if (ReferenceEquals(_hoveredEdge, edgeVis))
                _hoveredEdge = null;
        };
        hitPath.MouseLeftButtonDown += (_, e) => { e.Handled = true; SelectEdge(rel); };

        labelPill.MouseEnter += (_, _) =>
        {
            if (_draggingNodeVisual is null && _rightConnectSource is null)
                _hoveredEdge = edgeVis;
        };
        labelPill.MouseLeave += (_, _) =>
        {
            if (ReferenceEquals(_hoveredEdge, edgeVis))
                _hoveredEdge = null;
        };
        labelPill.MouseLeftButtonDown += (_, e) => { e.Handled = true; SelectEdge(rel); };

        GraphCanvas.Children.Add(visiblePath);
        GraphCanvas.Children.Add(endArrow);
        GraphCanvas.Children.Add(startArrow);
        GraphCanvas.Children.Add(hitPath);
        GraphCanvas.Children.Add(labelPill);

        return edgeVis;
    }

    private static string BuildEdgeTooltip(CharacterRelationship rel, string srcName, string dstName)
    {
        var arrow = rel.IsBidirectional ? "↔" : "→";
        var lbl = string.IsNullOrWhiteSpace(rel.Label) ? "关系" : rel.Label;
        var header = $"{srcName} {arrow} {dstName}：{lbl}";
        return string.IsNullOrWhiteSpace(rel.Description) ? header : $"{header}\n{rel.Description}";
    }

    private void UpdateNetworkBounds()
    {
        if (_networkNodes.Count == 0) return;
        double minX = _networkNodes.Min(c => c.X) - 115;
        double maxX = _networkNodes.Max(c => c.X) + 115;
        double minY = _networkNodes.Min(c => c.Y) - 115;
        double maxY = _networkNodes.Max(c => c.Y) + 130;
        _renderedBounds = new Rect(minX, minY, Math.Max(280, maxX - minX), Math.Max(280, maxY - minY));
    }

    private void UpdateSelectedEdgeVisualOrRebuild()
    {
        if (_viewMode != RelationViewMode.Network || _selectedEdge is null)
        {
            RenderCanvas();
            return;
        }

        var edgeVis = _networkEdges.FirstOrDefault(e => ReferenceEquals(e.Relationship, _selectedEdge));
        if (edgeVis is null)
        {
            RenderCanvas();
            return;
        }

        var newColor = ParseColor(_selectedEdge.Color, Color.FromRgb(217, 182, 107));
        edgeVis.EdgeColor = newColor;
        edgeVis.StrokeBrush.Color = newColor;
        edgeVis.VisiblePath.StrokeDashArray = _selectedEdge.IsDashed ? new DoubleCollection { 6, 4 } : null;
        edgeVis.LabelText.Foreground = new SolidColorBrush(newColor);
        edgeVis.LabelPill.BorderBrush = new SolidColorBrush(Color.FromArgb(175, newColor.R, newColor.G, newColor.B));
        edgeVis.LabelPill.ToolTip = BuildEdgeTooltip(_selectedEdge, edgeVis.Source.Character.Name, edgeVis.Target.Character.Name);

        edgeVis.LabelText.Text = FormatEdgeLabel(edgeVis);
        edgeVis.LabelPill.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        edgeVis.LabelHalfWidth = edgeVis.LabelPill.DesiredSize.Width * 0.5;
        edgeVis.LabelHalfHeight = edgeVis.LabelPill.DesiredSize.Height * 0.5;
    }

    // ==================== MODE 2: DRAGGABLE FACTION / FAMILY HIERARCHY TREE ====================
    private void RenderHierarchyTreeMode()
    {
        _hierNodes.Clear();
        _hierEdges.Clear();
        _draggingHierNode = null;
        _hierDragSubtree.Clear();

        if (_vm?.CurrentWorld is null) return;
        var visibleChars = GetVisibleCharacters();
        if (visibleChars.Count == 0) return;

        var charMap = visibleChars.ToDictionary(c => c.Id, c => c);

        var worldRoot = new HierNode
        {
            Key = "__world__",
            Label = _vm.CurrentWorld.Name,
            SubLabel = "世界势力与谱系总览",
            ColorHex = "#D9B66B"
        };

        var groups = visibleChars
            .GroupBy(c => string.IsNullOrWhiteSpace(c.Faction) ? "未归属势力 / 自由人" : c.Faction.Trim())
            .OrderBy(g => g.Key == "未归属势力 / 自由人" ? "zzz" : g.Key);

        foreach (var grp in groups)
        {
            var facLore = _vm.CurrentWorld.LoreEntries.FirstOrDefault(l => l.Category == "势力组织" && l.Title == grp.Key);
            var facNode = new HierNode
            {
                Key = $"faction:{grp.Key}",
                Label = grp.Key,
                SubLabel = $"{grp.Count()} 名成员",
                ColorHex = facLore?.AccentColor ?? "#6E8EFB"
            };

            var grpChars = grp.ToList();
            var grpIds = grpChars.Select(c => c.Id).ToHashSet();
            var nodeMap = grpChars.ToDictionary(c => c.Id, c => new HierNode
            {
                Key = $"char:{c.Id}",
                Label = c.Name,
                SubLabel = string.IsNullOrWhiteSpace(c.HierarchyRole) ? c.Title : c.HierarchyRole,
                ColorHex = c.ThemeColor,
                Character = c
            });

            foreach (var ch in grpChars)
            {
                if (!string.IsNullOrWhiteSpace(ch.ParentCharacterId) &&
                    ch.ParentCharacterId != ch.Id &&
                    grpIds.Contains(ch.ParentCharacterId) &&
                    !WouldCreateCycle(ch.Id, ch.ParentCharacterId, charMap))
                {
                    nodeMap[ch.ParentCharacterId].Children.Add(nodeMap[ch.Id]);
                }
                else
                {
                    facNode.Children.Add(nodeMap[ch.Id]);
                }
            }

            worldRoot.Children.Add(facNode);
        }

        // Compute clean default top-down tree layout
        const double xLeafGap = 188;
        const double yLevelGap = 156;
        double nextLeafX = 160;

        void LayoutTopDown(HierNode n, int depth)
        {
            n.Y = 110 + depth * yLevelGap;
            if (n.Children.Count == 0)
            {
                n.X = nextLeafX;
                nextLeafX += xLeafGap;
            }
            else
            {
                foreach (var c in n.Children) LayoutTopDown(c, depth + 1);
                n.X = (n.Children.First().X + n.Children.Last().X) / 2.0;
            }
        }
        LayoutTopDown(worldRoot, 0);

        // Apply saved user-dragged custom coordinates (if present)
        var savedPositions = _vm.CurrentWorld.HierarchyNodePositions;
        void ApplySavedPositions(HierNode n)
        {
            if (savedPositions is not null && savedPositions.TryGetValue(n.Key, out var pos))
            {
                n.X = Math.Clamp(pos.X, 80, GraphCanvas.Width - 80);
                n.Y = Math.Clamp(pos.Y, 60, GraphCanvas.Height - 60);
            }
            _hierNodes.Add(n);
            foreach (var c in n.Children) ApplySavedPositions(c);
        }
        ApplySavedPositions(worldRoot);

        // 1. Create draggable node visuals first (so exact Top/Bottom attachment offsets are measured!)
        foreach (var n in _hierNodes)
            CreateDraggableHierNodeVisual(n);

        // 2. Create live-updating smooth cubic Bezier curves underneath nodes
        void BuildEdges(HierNode parent)
        {
            foreach (var child in parent.Children)
            {
                var color = ParseColor(child.ColorHex, Color.FromRgb(217, 182, 107));
                var fig = new PathFigure { StartPoint = new Point(parent.X, parent.Y) };
                var seg = new BezierSegment(new Point(), new Point(), new Point(child.X, child.Y), true);
                fig.Segments.Add(seg);
                var geom = new PathGeometry();
                geom.Figures.Add(fig);

                var curvePath = new Path
                {
                    Data = geom,
                    Stroke = new SolidColorBrush(Color.FromArgb(185, color.R, color.G, color.B)),
                    StrokeThickness = 2.0,
                    StrokeStartLineCap = PenLineCap.Round,
                    StrokeEndLineCap = PenLineCap.Round,
                    IsHitTestVisible = false
                };
                Panel.SetZIndex(curvePath, 5);
                GraphCanvas.Children.Add(curvePath);

                var edgeVis = new HierEdgeVisual { Parent = parent, Child = child, Figure = fig, Segment = seg };
                UpdateHierEdgePoints(edgeVis);
                _hierEdges.Add(edgeVis);

                BuildEdges(child);
            }
        }
        BuildEdges(worldRoot);

        UpdateHierBounds();
    }

    private void CreateDraggableHierNodeVisual(HierNode n)
    {
        if (n.Character is not null)
        {
            var ch = n.Character;
            var accent = ParseColor(ch.ThemeColor, Color.FromRgb(217, 182, 107));
            var isSelected = ReferenceEquals(_selectedNode, ch);

            var container = new StackPanel
            {
                HorizontalAlignment = HorizontalAlignment.Center,
                Cursor = Cursors.Hand
            };

            var avatarGrid = new Grid
            {
                Width = NodeRadius * 2 + 12,
                Height = NodeRadius * 2 + 12,
                HorizontalAlignment = HorizontalAlignment.Center
            };

            var selectionRing = new Ellipse
            {
                Width = NodeRadius * 2 + 10,
                Height = NodeRadius * 2 + 10,
                Stroke = new SolidColorBrush(Color.FromRgb(240, 210, 140)),
                StrokeThickness = 1.8,
                StrokeDashArray = new DoubleCollection { 4, 3 },
                Visibility = isSelected ? Visibility.Visible : Visibility.Collapsed,
                IsHitTestVisible = false
            };
            avatarGrid.Children.Add(selectionRing);

            avatarGrid.Children.Add(new Ellipse
            {
                Width = NodeRadius * 2,
                Height = NodeRadius * 2,
                Fill = new SolidColorBrush(Color.FromArgb(240, 18, 27, 52)),
                Stroke = new SolidColorBrush(accent),
                StrokeThickness = 2.3,
                Effect = new DropShadowEffect { Color = accent, BlurRadius = 14, ShadowDepth = 0, Opacity = 0.42 }
            });

            var bmp = ImagePathResolver.LoadBitmap(ch.AvatarFile, 160);
            if (bmp is not null)
            {
                avatarGrid.Children.Add(new Ellipse
                {
                    Width = NodeRadius * 2 - 4,
                    Height = NodeRadius * 2 - 4,
                    Fill = new ImageBrush(bmp) { Stretch = Stretch.UniformToFill },
                    IsHitTestVisible = false
                });
            }
            else
            {
                avatarGrid.Children.Add(new TextBlock
                {
                    Text = string.IsNullOrWhiteSpace(ch.Name) ? "✦" : ch.Name[..1],
                    FontFamily = (FontFamily)FindResource("FontDisplay"),
                    FontSize = 24,
                    Foreground = new SolidColorBrush(accent),
                    HorizontalAlignment = HorizontalAlignment.Center,
                    VerticalAlignment = VerticalAlignment.Center,
                    IsHitTestVisible = false
                });
            }

            container.Children.Add(avatarGrid);

            var namePill = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(232, 12, 18, 36)),
                BorderBrush = new SolidColorBrush(Color.FromArgb(120, accent.R, accent.G, accent.B)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(9),
                Padding = new Thickness(10, 3, 10, 3),
                Margin = new Thickness(0, 4, 0, 0),
                HorizontalAlignment = HorizontalAlignment.Center
            };
            var nameStack = new StackPanel();
            nameStack.Children.Add(new TextBlock
            {
                Text = ch.Name,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = (Brush)FindResource("TextPrimaryBrush"),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            if (!string.IsNullOrWhiteSpace(n.SubLabel))
            {
                nameStack.Children.Add(new TextBlock
                {
                    Text = n.SubLabel,
                    FontSize = 10.5,
                    Foreground = (Brush)FindResource("TextSecondaryBrush"),
                    HorizontalAlignment = HorizontalAlignment.Center
                });
            }
            namePill.Child = nameStack;
            container.Children.Add(namePill);

            container.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            n.HalfWidth = container.DesiredSize.Width * 0.5;
            n.AnchorY = NodeRadius + 6;
            n.TopAttachOffset = NodeRadius + 4;
            n.BottomAttachOffset = container.DesiredSize.Height - n.AnchorY + 2;

            var tf = new TranslateTransform(n.X - n.HalfWidth, n.Y - n.AnchorY);
            container.RenderTransform = tf;
            Panel.SetZIndex(container, 25);

            n.Visual = container;
            n.Transform = tf;
            n.SelectionRing = selectionRing;

            container.MouseLeftButtonDown += (_, e) => BeginHierNodeDrag(n, e);
            GraphCanvas.Children.Add(container);
        }
        else
        {
            var c = ParseColor(n.ColorHex, Color.FromRgb(217, 182, 107));
            var box = new Border
            {
                MinWidth = 148,
                Background = new SolidColorBrush(Color.FromRgb(18, 28, 54)),
                BorderBrush = new SolidColorBrush(c),
                BorderThickness = new Thickness(1.6),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(14, 8, 14, 8),
                Cursor = Cursors.SizeAll,
                ToolTip = "自由拖拽调整位置 · 按住 Shift 拖动可连带下方所有节点一起移动",
                Effect = new DropShadowEffect { Color = c, BlurRadius = 12, ShadowDepth = 0, Opacity = 0.32 }
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = n.Label,
                FontFamily = (FontFamily)FindResource("FontDisplay"),
                FontSize = 14,
                FontWeight = FontWeights.SemiBold,
                Foreground = new SolidColorBrush(c),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            sp.Children.Add(new TextBlock
            {
                Text = n.SubLabel,
                FontSize = 10.5,
                Foreground = (Brush)FindResource("TextSecondaryBrush"),
                HorizontalAlignment = HorizontalAlignment.Center
            });
            box.Child = sp;

            box.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
            n.HalfWidth = box.DesiredSize.Width * 0.5;
            n.AnchorY = box.DesiredSize.Height * 0.5;
            n.TopAttachOffset = n.AnchorY;
            n.BottomAttachOffset = n.AnchorY;

            var tf = new TranslateTransform(n.X - n.HalfWidth, n.Y - n.AnchorY);
            box.RenderTransform = tf;
            Panel.SetZIndex(box, 20);

            n.Visual = box;
            n.Transform = tf;

            box.MouseLeftButtonDown += (_, e) => BeginHierNodeDrag(n, e);
            GraphCanvas.Children.Add(box);
        }
    }

    private void BeginHierNodeDrag(HierNode n, MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (e.ClickCount == 2 && n.Character is not null)
        {
            _vm?.NavigateToCharacter(n.Character.Id);
            return;
        }

        if (n.Character is not null)
            SelectNode(n.Character);

        _draggingHierNode = n;
        _hierMovedDuringDrag = false;
        _hierDragStartMouseWorld = e.GetPosition(GraphCanvas);
        _hierDragSubtree.Clear();

        if (Keyboard.Modifiers.HasFlag(ModifierKeys.Shift))
        {
            void CollectSubtree(HierNode cur)
            {
                _hierDragSubtree.Add((cur, cur.X, cur.Y));
                foreach (var child in cur.Children) CollectSubtree(child);
            }
            CollectSubtree(n);
        }
        else
        {
            _hierDragSubtree.Add((n, n.X, n.Y));
        }

        GraphViewport.CaptureMouse();
    }

    private static void UpdateHierEdgePoints(HierEdgeVisual edge)
    {
        double dx = edge.Child.X - edge.Parent.X;
        double dy = edge.Child.Y - edge.Parent.Y;

        Point p0, p1, p2, p3;
        if (dy >= -10)
        {
            p0 = new Point(edge.Parent.X, edge.Parent.Y + edge.Parent.BottomAttachOffset);
            p3 = new Point(edge.Child.X, edge.Child.Y - edge.Child.TopAttachOffset);
            double vDist = Math.Abs(p3.Y - p0.Y);
            double cOffset = Math.Clamp(Math.Max(vDist * 0.52, Math.Abs(dx) * 0.24), 38.0, 220.0);
            p1 = new Point(p0.X, p0.Y + cOffset);
            p2 = new Point(p3.X, p3.Y - cOffset);
        }
        else
        {
            p0 = new Point(edge.Parent.X, edge.Parent.Y - edge.Parent.TopAttachOffset);
            p3 = new Point(edge.Child.X, edge.Child.Y + edge.Child.BottomAttachOffset);
            double vDist = Math.Abs(p0.Y - p3.Y);
            double cOffset = Math.Clamp(Math.Max(vDist * 0.52, Math.Abs(dx) * 0.24), 38.0, 220.0);
            p1 = new Point(p0.X, p0.Y - cOffset);
            p2 = new Point(p3.X, p3.Y + cOffset);
        }

        edge.Figure.StartPoint = p0;
        edge.Segment.Point1 = p1;
        edge.Segment.Point2 = p2;
        edge.Segment.Point3 = p3;
    }

    private void UpdateHierBounds()
    {
        if (_hierNodes.Count == 0) return;
        double minX = _hierNodes.Min(n => n.X - n.HalfWidth) - 80;
        double maxX = _hierNodes.Max(n => n.X + n.HalfWidth) + 80;
        double minY = _hierNodes.Min(n => n.Y - n.TopAttachOffset) - 65;
        double maxY = _hierNodes.Max(n => n.Y + n.BottomAttachOffset) + 75;
        _renderedBounds = new Rect(minX, minY, Math.Max(300, maxX - minX), Math.Max(260, maxY - minY));
    }

    private void UpdateHierSelectionVisuals()
    {
        foreach (var n in _hierNodes)
        {
            if (n.SelectionRing is not null)
                n.SelectionRing.Visibility = ReferenceEquals(_selectedNode, n.Character) ? Visibility.Visible : Visibility.Collapsed;
        }
    }

    private static bool WouldCreateCycle(string childId, string proposedParentId, Dictionary<string, CharacterProfile> map)
    {
        var cur = proposedParentId;
        var guard = 0;
        while (!string.IsNullOrWhiteSpace(cur) && guard++ < 50)
        {
            if (cur == childId) return true;
            if (!map.TryGetValue(cur, out var p)) break;
            cur = p.ParentCharacterId;
        }
        return false;
    }

    // ==================== RIGHT-CLICK DRAG TO CONNECT (A -> B) ====================
    private void StartRightClickConnect(NetworkNodeVisual source, MouseButtonEventArgs e)
    {
        e.Handled = true;
        CancelRightConnect();

        _rightConnectSource = source;
        _rightConnectTarget = null;
        _hoveredNode = null;
        _hoveredEdge = null;
        _rightConnectCursorWorld = e.GetPosition(GraphCanvas);

        var goldBrush = new SolidColorBrush(Color.FromRgb(240, 210, 140));
        _previewConnectLine = new Line
        {
            X1 = source.X, Y1 = source.Y,
            X2 = _rightConnectCursorWorld.X, Y2 = _rightConnectCursorWorld.Y,
            Stroke = goldBrush,
            StrokeThickness = 2.4,
            StrokeDashArray = new DoubleCollection { 6, 4 },
            StrokeStartLineCap = PenLineCap.Round,
            StrokeEndLineCap = PenLineCap.Round,
            IsHitTestVisible = false
        };
        Panel.SetZIndex(_previewConnectLine, 55);
        GraphCanvas.Children.Add(_previewConnectLine);

        _previewConnectArrow = new Polygon
        {
            Points = new PointCollection { new(), new(), new() },
            Fill = goldBrush,
            Visibility = Visibility.Collapsed,
            IsHitTestVisible = false
        };
        Panel.SetZIndex(_previewConnectArrow, 56);
        GraphCanvas.Children.Add(_previewConnectArrow);

        ModeHintText.Text = $"正在从「{source.Character.Name}」拉出连线，拖至目标角色球松开右键完成单向连接";
        UpdateRightConnectPreview();
        GraphViewport.CaptureMouse();
    }

    private void UpdateRightConnectPreview()
    {
        if (_rightConnectSource is null || _previewConnectLine is null || _previewConnectArrow is null)
            return;

        double sx = _rightConnectSource.X;
        double sy = _rightConnectSource.Y;
        double tx = _rightConnectTarget is not null ? _rightConnectTarget.X : _rightConnectCursorWorld.X;
        double ty = _rightConnectTarget is not null ? _rightConnectTarget.Y : _rightConnectCursorWorld.Y;

        double dx = tx - sx;
        double dy = ty - sy;
        double dist = Math.Sqrt(dx * dx + dy * dy);
        if (dist < 1.0) dist = 1.0;
        double ux = dx / dist;
        double uy = dy / dist;

        double startPad = NodeRadius + 4.0;
        double endPad = _rightConnectTarget is not null ? NodeRadius + 5.0 : 2.0;

        Point pStart = dist > startPad + endPad + 6
            ? new Point(sx + ux * startPad, sy + uy * startPad)
            : new Point(sx, sy);
        Point pEnd = dist > startPad + endPad + 6
            ? new Point(tx - ux * endPad, ty - uy * endPad)
            : new Point(tx, ty);

        _previewConnectLine.X1 = pStart.X;
        _previewConnectLine.Y1 = pStart.Y;
        _previewConnectLine.X2 = pEnd.X;
        _previewConnectLine.Y2 = pEnd.Y;
        _previewConnectLine.StrokeThickness = _rightConnectTarget is not null ? 3.0 : 2.3;
        _previewConnectLine.StrokeDashArray = _rightConnectTarget is not null ? null : new DoubleCollection { 6, 4 };

        if (dist > NodeRadius + 14.0)
        {
            UpdateArrowPolygon(_previewConnectArrow, pStart, pEnd);
            _previewConnectArrow.Visibility = Visibility.Visible;
        }
        else
        {
            _previewConnectArrow.Visibility = Visibility.Collapsed;
        }
    }

    private void CancelRightConnect()
    {
        if (_previewConnectLine is not null)
        {
            GraphCanvas.Children.Remove(_previewConnectLine);
            _previewConnectLine = null;
        }
        if (_previewConnectArrow is not null)
        {
            GraphCanvas.Children.Remove(_previewConnectArrow);
            _previewConnectArrow = null;
        }
        _rightConnectSource = null;
        _rightConnectTarget = null;
        if (ModeHintText is not null)
            ModeHintText.Text = DefaultNetworkHint;
    }

    private void SelectNode(CharacterProfile node)
    {
        _selectedNode = node;
        _selectedEdge = null;
        if (_viewMode == RelationViewMode.HierarchyTree)
            UpdateHierSelectionVisuals();
        RefreshInspector();
    }

    private void SelectEdge(CharacterRelationship edge)
    {
        _selectedEdge = edge;
        _selectedNode = null;
        if (_viewMode == RelationViewMode.HierarchyTree)
            UpdateHierSelectionVisuals();
        RefreshInspector();
    }

    private void RefreshInspector()
    {
        if (_vm?.CurrentWorld is null) return;

        if (_selectedNode is not null)
        {
            InspectorEmptyPanel.Visibility = Visibility.Collapsed;
            InspectorEdgePanel.Visibility = Visibility.Collapsed;
            InspectorNodePanel.Visibility = Visibility.Visible;

            NodeNameText.Text = _selectedNode.Name;
            NodeSubtitleText.Text = _selectedNode.SubtitleDisplay;
            NodeQuoteText.Text = string.IsNullOrWhiteSpace(_selectedNode.Quote) ? "（暂无角色台词）" : $"「{_selectedNode.Quote}」";

            _suppressUpdates = true;
            var parentItems = new List<SelectOption> { new("", "（无 / 顶级节点）") };
            foreach (var c in _vm.CurrentWorld.Characters.Where(x => x.Id != _selectedNode.Id))
                parentItems.Add(new SelectOption(c.Id, $"{c.Name}（{(string.IsNullOrWhiteSpace(c.Faction) ? "无势力" : c.Faction)}）"));
            NodeParentCombo.ItemsSource = parentItems;
            NodeParentCombo.DisplayMemberPath = "Label";
            NodeParentCombo.SelectedValuePath = "Key";
            NodeParentCombo.SelectedValue = _selectedNode.ParentCharacterId ?? "";
            NodeHierarchyRoleBox.Text = _selectedNode.HierarchyRole;
            _suppressUpdates = false;

            NodeRelationsList.Children.Clear();
            var charMap = _vm.CurrentWorld.Characters.ToDictionary(c => c.Id, c => c.Name);
            var rels = _vm.CurrentWorld.Relationships
                .Where(r => r.SourceCharacterId == _selectedNode.Id || r.TargetCharacterId == _selectedNode.Id).ToList();

            if (rels.Count == 0)
            {
                NodeRelationsList.Children.Add(new TextBlock { Text = "该角色尚无关系连线。", FontSize = 12, Foreground = (Brush)FindResource("TextMutedBrush") });
            }
            else
            {
                foreach (var r in rels)
                {
                    var otherId = r.SourceCharacterId == _selectedNode.Id ? r.TargetCharacterId : r.SourceCharacterId;
                    var otherName = charMap.GetValueOrDefault(otherId, "未知");
                    var arrow = r.IsBidirectional ? "↔" : (r.SourceCharacterId == _selectedNode.Id ? "→" : "←");
                    NodeRelationsList.Children.Add(CreateRelationRowCard(r, $"{arrow} {otherName}  [{r.Label}]"));
                }
            }
            return;
        }

        if (_selectedEdge is not null)
        {
            InspectorEmptyPanel.Visibility = Visibility.Collapsed;
            InspectorNodePanel.Visibility = Visibility.Collapsed;
            InspectorEdgePanel.Visibility = Visibility.Visible;

            var charMap = _vm.CurrentWorld.Characters.ToDictionary(c => c.Id, c => c.Name);
            var fromName = charMap.GetValueOrDefault(_selectedEdge.SourceCharacterId, "未知");
            var toName = charMap.GetValueOrDefault(_selectedEdge.TargetCharacterId, "未知");
            var arrow = _selectedEdge.IsBidirectional ? "↔" : "→";

            _suppressUpdates = true;
            EdgeEndpointsText.Text = $"{fromName}  {arrow}  {toName}";
            EdgeLabelBox.Text = _selectedEdge.Label;
            EdgeBidirectionalCheck.IsChecked = _selectedEdge.IsBidirectional;
            EdgeDashedCheck.IsChecked = _selectedEdge.IsDashed;
            EdgeDescBox.Text = _selectedEdge.Description;
            _suppressUpdates = false;
            return;
        }

        InspectorNodePanel.Visibility = Visibility.Collapsed;
        InspectorEdgePanel.Visibility = Visibility.Collapsed;
        InspectorEmptyPanel.Visibility = Visibility.Visible;

        AllRelationsListPanel.Children.Clear();
        var map = _vm.CurrentWorld.Characters.ToDictionary(c => c.Id, c => c.Name);
        if (_vm.CurrentWorld.Relationships.Count == 0)
        {
            AllRelationsListPanel.Children.Add(new TextBlock
            {
                Text = "暂无关系连线，在关系网中右键按住任意角色球拖拽至另一角色球松开即可建立连接。",
                FontSize = 12, Foreground = (Brush)FindResource("TextMutedBrush"), TextWrapping = TextWrapping.Wrap
            });
        }
        else
        {
            foreach (var r in _vm.CurrentWorld.Relationships)
            {
                var from = map.GetValueOrDefault(r.SourceCharacterId, "未知");
                var to = map.GetValueOrDefault(r.TargetCharacterId, "未知");
                var arrow = r.IsBidirectional ? "↔" : "→";
                AllRelationsListPanel.Children.Add(CreateRelationRowCard(r, $"{from} {arrow} {to} · {r.Label}"));
            }
        }
    }

    private Border CreateRelationRowCard(CharacterRelationship rel, string text)
    {
        var color = ParseColor(rel.Color, Color.FromRgb(217, 182, 107));
        var card = new Border
        {
            Background = new SolidColorBrush(Color.FromRgb(18, 26, 50)),
            BorderBrush = new SolidColorBrush(Color.FromArgb(110, color.R, color.G, color.B)),
            BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(8),
            Padding = new Thickness(10, 7, 10, 7), Margin = new Thickness(0, 0, 0, 6), Cursor = Cursors.Hand
        };
        card.Child = new TextBlock { Text = text, FontSize = 12, Foreground = (Brush)FindResource("TextPrimaryBrush"), TextTrimming = TextTrimming.CharacterEllipsis };
        card.MouseLeftButtonUp += (_, _) => SelectEdge(rel);
        return card;
    }

    // ==================== PAN / ZOOM / DRAG ====================
    private void GraphViewport_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        var zoomFactor = e.Delta > 0 ? 1.12 : 1.0 / 1.12;
        ApplyZoom(CanvasScale.ScaleX * zoomFactor, e.GetPosition(GraphViewport));
    }

    private void ApplyZoom(double newScale, Point pivotViewport)
    {
        newScale = Math.Clamp(newScale, 0.25, 2.4);
        var ratio = newScale / CanvasScale.ScaleX;
        CanvasTranslate.X = pivotViewport.X - (pivotViewport.X - CanvasTranslate.X) * ratio;
        CanvasTranslate.Y = pivotViewport.Y - (pivotViewport.Y - CanvasTranslate.Y) * ratio;
        CanvasScale.ScaleX = newScale;
        CanvasScale.ScaleY = newScale;
        ZoomLabel.Text = $"{(int)Math.Round(newScale * 100)}%";
    }

    private void GraphViewport_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _selectedNode = null;
        _selectedEdge = null;
        if (_viewMode == RelationViewMode.HierarchyTree)
            UpdateHierSelectionVisuals();
        RefreshInspector();

        _isPanning = true;
        _panStartMouse = e.GetPosition(GraphViewport);
        _panStartX = CanvasTranslate.X;
        _panStartY = CanvasTranslate.Y;
        GraphViewport.CaptureMouse();
    }

    private void GraphViewport_MouseMove(object sender, MouseEventArgs e)
    {
        // Right-click drag to connect A -> B
        if (_rightConnectSource is not null)
        {
            _rightConnectCursorWorld = e.GetPosition(GraphCanvas);

            NetworkNodeVisual? bestTarget = null;
            double bestDistSq = (NodeRadius + 16.0) * (NodeRadius + 16.0);
            foreach (var n in _networkNodes)
            {
                if (ReferenceEquals(n, _rightConnectSource)) continue;
                double dx = n.X - _rightConnectCursorWorld.X;
                double dy = n.Y - _rightConnectCursorWorld.Y;
                double dSq = dx * dx + dy * dy;
                if (dSq <= bestDistSq)
                {
                    bestDistSq = dSq;
                    bestTarget = n;
                }
            }

            if (!ReferenceEquals(_rightConnectTarget, bestTarget))
            {
                _rightConnectTarget = bestTarget;
                ModeHintText.Text = _rightConnectTarget is not null
                    ? $"松开右键即可建立单向关系：{_rightConnectSource.Character.Name} → {_rightConnectTarget.Character.Name}"
                    : $"正在从「{_rightConnectSource.Character.Name}」拉出连线，拖至目标角色球松开右键完成单向连接";
            }

            UpdateRightConnectPreview();
            return;
        }

        // Network node drag
        if (_draggingNode is not null && _draggingNodeVisual is not null)
        {
            var curWorld = e.GetPosition(GraphCanvas);
            var dx = curWorld.X - _dragStartMouseWorld.X;
            var dy = curWorld.Y - _dragStartMouseWorld.Y;
            if (Math.Abs(dx) > 1.5 || Math.Abs(dy) > 1.5) _nodeMovedDuringDrag = true;

            _dragTargetX = Math.Clamp(_dragStartNodeX + dx, 86, GraphCanvas.Width - 86);
            _dragTargetY = Math.Clamp(_dragStartNodeY + dy, 86, GraphCanvas.Height - 86);
            return;
        }

        // Hierarchy tree node (or Shift-subtree) drag
        if (_draggingHierNode is not null && _hierDragSubtree.Count > 0)
        {
            var curWorld = e.GetPosition(GraphCanvas);
            var dx = curWorld.X - _hierDragStartMouseWorld.X;
            var dy = curWorld.Y - _hierDragStartMouseWorld.Y;
            if (Math.Abs(dx) > 1.5 || Math.Abs(dy) > 1.5) _hierMovedDuringDrag = true;

            foreach (var (node, origX, origY) in _hierDragSubtree)
            {
                node.X = Math.Clamp(origX + dx, 80, GraphCanvas.Width - 80);
                node.Y = Math.Clamp(origY + dy, 60, GraphCanvas.Height - 60);
                if (node.Transform is not null)
                {
                    node.Transform.X = node.X - node.HalfWidth;
                    node.Transform.Y = node.Y - node.AnchorY;
                }
            }

            foreach (var edge in _hierEdges)
                UpdateHierEdgePoints(edge);
            return;
        }

        // Canvas pan
        if (_isPanning)
        {
            var pos = e.GetPosition(GraphViewport);
            CanvasTranslate.X = _panStartX + (pos.X - _panStartMouse.X);
            CanvasTranslate.Y = _panStartY + (pos.Y - _panStartMouse.Y);
        }
    }

    private void GraphViewport_MouseRightButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_rightConnectSource is null) return;
        e.Handled = true;

        var src = _rightConnectSource;
        var dst = _rightConnectTarget;
        CancelRightConnect();
        if (GraphViewport.IsMouseCaptured)
            GraphViewport.ReleaseMouseCapture();

        if (dst is not null && !ReferenceEquals(src, dst) && _vm?.CurrentWorld is not null)
        {
            var rel = new CharacterRelationship
            {
                SourceCharacterId = src.Character.Id,
                TargetCharacterId = dst.Character.Id,
                Label = "羁绊",
                Color = "#D9B66B",
                IsBidirectional = false
            };
            _vm.CurrentWorld.Relationships.Add(rel);
            _selectedEdge = rel;
            _selectedNode = null;
            RenderCanvas();
            RefreshInspector();
            _vm.MarkDirty($"✦ 已建立单向关系：{src.Character.Name} → {dst.Character.Name}");
        }
    }

    private void GraphViewport_LostMouseCapture(object sender, MouseEventArgs e)
    {
        if (_rightConnectSource is not null)
            CancelRightConnect();
        _draggingNode = null;
        _draggingNodeVisual = null;
        _draggingHierNode = null;
        _hierDragSubtree.Clear();
        _isPanning = false;
    }

    private void GraphViewport_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_draggingNode is not null)
        {
            SyncPhysicsPositionsToModel();
            if (_nodeMovedDuringDrag) _vm?.MarkDirty();
            var releasedVisual = _draggingNodeVisual;
            _draggingNode = null;
            _draggingNodeVisual = null;
            GraphViewport.ReleaseMouseCapture();
            _hoveredNode = releasedVisual is not null && releasedVisual.Container.IsMouseOver ? releasedVisual : null;
        }

        if (_draggingHierNode is not null)
        {
            if (_hierMovedDuringDrag && _vm?.CurrentWorld is not null)
            {
                foreach (var (node, _, _) in _hierDragSubtree)
                {
                    _vm.CurrentWorld.HierarchyNodePositions[node.Key] = new HierarchyNodePosition
                    {
                        X = Math.Round(node.X, 1),
                        Y = Math.Round(node.Y, 1)
                    };
                }
                UpdateHierBounds();
                _vm.MarkDirty();
            }
            _draggingHierNode = null;
            _hierDragSubtree.Clear();
            GraphViewport.ReleaseMouseCapture();
        }

        if (_isPanning)
        {
            _isPanning = false;
            GraphViewport.ReleaseMouseCapture();
        }
    }

    // ==================== TOOLBAR & INSPECTOR EVENTS ====================
    private void AutoLayout_Click(object sender, RoutedEventArgs e)
    {
        if (_viewMode == RelationViewMode.HierarchyTree)
        {
            if (_vm?.CurrentWorld is null) return;
            _vm.CurrentWorld.HierarchyNodePositions.Clear();
            RenderCanvas();
            FitToView();
            _vm.MarkDirty("✦ 已重置层级树自动排布");
            return;
        }

        if (_networkNodes.Count == 0) return;
        double cx = _gravityCenterX;
        double cy = _gravityCenterY;
        var radius = Math.Max(165.0, Math.Min(420.0, _networkNodes.Count * 28.0));
        for (int i = 0; i < _networkNodes.Count; i++)
        {
            var angle = (2.0 * Math.PI * i / _networkNodes.Count) - Math.PI / 2.0;
            var nx = Math.Round(cx + radius * Math.Cos(angle), 1);
            var ny = Math.Round(cy + radius * Math.Sin(angle), 1);
            _networkNodes[i].X = nx;
            _networkNodes[i].Y = ny;
            _networkNodes[i].Vx = 0;
            _networkNodes[i].Vy = 0;
            _networkNodes[i].Character.GraphX = nx;
            _networkNodes[i].Character.GraphY = ny;
        }
        UpdateNetworkVisualTransformsAndSpotlight(1.0);
        UpdateNetworkBounds();
        FitToView();
        _vm?.MarkDirty("✦ 已按星环阵型排布角色");
    }

    private void FitToView_Click(object sender, RoutedEventArgs e) => FitToView();

    public void FitToView()
    {
        var vw = GraphViewport.ActualWidth;
        var vh = GraphViewport.ActualHeight;
        if (vw < 50 || vh < 50) return;

        if (_viewMode == RelationViewMode.Network && _networkNodes.Count > 0)
            UpdateNetworkBounds();
        else if (_viewMode == RelationViewMode.HierarchyTree && _hierNodes.Count > 0)
            UpdateHierBounds();

        var b = _renderedBounds;
        var scale = Math.Clamp(Math.Min(vw / Math.Max(220, b.Width), vh / Math.Max(220, b.Height)) * 0.88, 0.3, 1.3);
        var centerX = b.X + b.Width / 2.0;
        var centerY = b.Y + b.Height / 2.0;

        CanvasScale.ScaleX = scale;
        CanvasScale.ScaleY = scale;
        CanvasTranslate.X = vw / 2.0 - centerX * scale;
        CanvasTranslate.Y = vh / 2.0 - centerY * scale;
        ZoomLabel.Text = $"{(int)Math.Round(scale * 100)}%";
    }

    private void ZoomIn_Click(object sender, RoutedEventArgs e)
        => ApplyZoom(CanvasScale.ScaleX * 1.18, new Point(GraphViewport.ActualWidth / 2, GraphViewport.ActualHeight / 2));

    private void ZoomOut_Click(object sender, RoutedEventArgs e)
        => ApplyZoom(CanvasScale.ScaleX / 1.18, new Point(GraphViewport.ActualWidth / 2, GraphViewport.ActualHeight / 2));

    private void GroupFilterBox_SelectionChanged(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates) return;
        _groupFilter = GroupFilterBox.SelectedItem as string ?? "全部势力";
        RenderCanvas();
        FitToView();
    }

    private void ExportGraphPng_Click(object sender, RoutedEventArgs e)
    {
        if (_vm?.CurrentWorld is null) return;
        string suffix = _viewMode == RelationViewMode.HierarchyTree ? "势力家族层级树" : "人物关系星图";

        if (_viewMode == RelationViewMode.Network && _networkNodes.Count > 0)
            UpdateNetworkBounds();
        else if (_viewMode == RelationViewMode.HierarchyTree && _hierNodes.Count > 0)
            UpdateHierBounds();

        var exportBounds = new Rect(
            _renderedBounds.X - 40,
            _renderedBounds.Y - 40,
            Math.Max(520, _renderedBounds.Width + 80),
            Math.Max(360, _renderedBounds.Height + 80));

        var optDlg = new ExportOptionsDialog($"⤓ 极清导出 · {suffix}", exportBounds.Width, exportBounds.Height)
        {
            Owner = Window.GetWindow(this)
        };
        if (optDlg.ShowDialog() != true) return;

        bool isSvg = optDlg.SelectedFormat == UltraHdExportFormat.Svg;
        var dlg = new SaveFileDialog
        {
            Title = isSvg ? $"导出真矢量{suffix} (SVG)" : $"导出 {(int)optDlg.SelectedPngScale}x 超清{suffix} (PNG)",
            Filter = isSvg ? "真矢量 SVG 图像 (*.svg)|*.svg" : "超清无损 PNG 图片 (*.png)|*.png",
            FileName = isSvg
                ? $"{_vm.CurrentWorld.Name}_{suffix}_真矢量.svg"
                : $"{_vm.CurrentWorld.Name}_{suffix}_{(int)optDlg.SelectedPngScale}x超清.png"
        };

        if (dlg.ShowDialog() != true) return;

        var oldCursor = Cursor;
        try
        {
            Cursor = Cursors.Wait;
            if (isSvg)
            {
                BuildGraphExportData(out var exportNodes, out var exportEdges);
                CardExportService.ExportGraphSvg(_vm.CurrentWorld.Name, suffix, exportBounds, exportNodes, exportEdges, dlg.FileName);
            }
            else
            {
                // Render full vector GraphCanvas across entire bounds at 4x/6x/8x tiled resolution
                CardExportService.ExportVisualToTiledPng(
                    GraphCanvas, exportBounds, Color.FromRgb(10, 15, 30), dlg.FileName, optDlg.SelectedPngScale);
            }

            _vm.StatusMessage = Loc.F("✦ 已极清导出{0}：{1}", Loc.Tr(suffix), System.IO.Path.GetFileName(dlg.FileName));
            ExportFeedbackHelper.ShowExportSuccess(
                Window.GetWindow(this),
                dlg.FileName,
                Loc.F("{0}已极清导出至：\n{1}", Loc.Tr(suffix), dlg.FileName),
                "星图 · 极清导出成功");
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

    private void BuildGraphExportData(out List<GraphExportNode> nodes, out List<GraphExportEdge> edges)
    {
        nodes = new List<GraphExportNode>();
        edges = new List<GraphExportEdge>();

        if (_viewMode == RelationViewMode.Network)
        {
            foreach (var nv in _networkNodes)
            {
                var ch = nv.Character;
                nodes.Add(new GraphExportNode(
                    ch.Id, ch.Name, ch.Title,
                    string.IsNullOrWhiteSpace(ch.ThemeColor) ? "#D9B66B" : ch.ThemeColor,
                    nv.X, nv.Y, false, 0, 0, ch.AvatarFile));
            }
            foreach (var ev in _networkEdges)
            {
                var p0 = ev.CurveFigure.StartPoint;
                var ctrl = ev.CurveSegment.Point1;
                var p1 = ev.CurveSegment.Point2;
                double lx = 0.25 * p0.X + 0.5 * ctrl.X + 0.25 * p1.X;
                double ly = 0.25 * p0.Y + 0.5 * ctrl.Y + 0.25 * p1.Y;
                edges.Add(new GraphExportEdge(
                    p0, ctrl, ctrl, p1, true,
                    string.IsNullOrWhiteSpace(ev.Relationship.Color) ? "#D9B66B" : ev.Relationship.Color,
                    ev.Relationship.IsDashed, ev.Relationship.IsBidirectional, true,
                    FormatEdgeLabel(ev), new Point(lx, ly)));
            }
        }
        else
        {
            foreach (var hn in _hierNodes)
            {
                bool isCard = hn.Character is null;
                nodes.Add(new GraphExportNode(
                    hn.Key, hn.Label, hn.SubLabel, hn.ColorHex,
                    hn.X, hn.Y, isCard,
                    isCard ? Math.Max(78, hn.HalfWidth) : 0,
                    isCard ? Math.Max(26, hn.AnchorY) : 0,
                    hn.Character?.AvatarFile));
            }
            foreach (var he in _hierEdges)
            {
                edges.Add(new GraphExportEdge(
                    he.Figure.StartPoint, he.Segment.Point1, he.Segment.Point2, he.Segment.Point3,
                    false, he.Child.ColorHex, false, false, false, null, new Point()));
            }
        }
    }

    private void OpenSelectedNodeDossier_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedNode is not null) _vm?.NavigateToCharacter(_selectedNode.Id);
    }

    private void NodeParentCombo_Changed(object sender, SelectionChangedEventArgs e)
    {
        if (_suppressUpdates || _selectedNode is null) return;
        _selectedNode.ParentCharacterId = NodeParentCombo.SelectedValue as string ?? string.Empty;
        if (_viewMode == RelationViewMode.HierarchyTree) { RenderCanvas(); FitToView(); }
        _vm?.MarkDirty();
    }

    private void NodeHierarchyRole_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _selectedNode is null) return;
        _selectedNode.HierarchyRole = NodeHierarchyRoleBox.Text;
        if (_viewMode == RelationViewMode.HierarchyTree) RenderCanvas();
        _vm?.MarkDirty();
    }

    private void EdgeField_Changed(object sender, TextChangedEventArgs e)
    {
        if (_suppressUpdates || _selectedEdge is null) return;
        _selectedEdge.Label = EdgeLabelBox.Text;
        _selectedEdge.Description = EdgeDescBox.Text;
        UpdateSelectedEdgeVisualOrRebuild();
        _vm?.MarkDirty();
    }

    private void EdgeOption_Changed(object sender, RoutedEventArgs e)
    {
        if (_suppressUpdates || _selectedEdge is null) return;
        _selectedEdge.IsBidirectional = EdgeBidirectionalCheck.IsChecked == true;
        _selectedEdge.IsDashed = EdgeDashedCheck.IsChecked == true;
        UpdateSelectedEdgeVisualOrRebuild();
        RefreshInspector();
        _vm?.MarkDirty();
    }

    private void SwapEdgeDirection_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedEdge is null) return;
        (_selectedEdge.SourceCharacterId, _selectedEdge.TargetCharacterId) =
            (_selectedEdge.TargetCharacterId, _selectedEdge.SourceCharacterId);
        RenderCanvas();
        RefreshInspector();
        _vm?.MarkDirty();
    }

    private void DeleteSelectedEdge_Click(object sender, RoutedEventArgs e)
    {
        if (_selectedEdge is null || _vm?.CurrentWorld is null) return;
        _vm.CurrentWorld.Relationships.Remove(_selectedEdge);
        _selectedEdge = null;
        RenderCanvas();
        RefreshInspector();
        _vm.MarkDirty("✦ 已删除关系连线");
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
