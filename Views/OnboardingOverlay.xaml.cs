using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Shapes;
using StarAtlas.Services;
using StarAtlas.ViewModels;

namespace StarAtlas.Views;

public enum OnboardingCardPlacement
{
    Center,
    RightOfTarget,
    BelowTarget,
    AboveTarget
}

public sealed record OnboardingStep(
    string Icon,
    string Title,
    string Subtitle,
    IReadOnlyList<string> BulletPoints,
    string? ProTip,
    AppSection? TargetSection,
    Func<FrameworkElement?>? TargetElementProvider,
    OnboardingCardPlacement Placement = OnboardingCardPlacement.Center,
    double SpotlightPadding = 6.0);

public partial class OnboardingOverlay : UserControl
{
    private IReadOnlyList<OnboardingStep> _steps = Array.Empty<OnboardingStep>();
    private Action<AppSection>? _navigateAction;
    private Action<bool>? _onClosed;
    private int _currentIndex;

    public bool IsActive => Visibility == Visibility.Visible;

    public OnboardingOverlay()
    {
        InitializeComponent();
    }

    public void Start(
        IReadOnlyList<OnboardingStep> steps,
        Action<AppSection> navigateAction,
        Action<bool> onClosed,
        bool isReplay = false)
    {
        if (steps.Count == 0) return;

        _steps = steps;
        _navigateAction = navigateAction;
        _onClosed = onClosed;
        _currentIndex = 0;

        ReplayTagText.Visibility = isReplay ? Visibility.Visible : Visibility.Collapsed;
        Visibility = Visibility.Visible;

        ShowStep(0);
    }

    public bool HandleKeyDown(Key key)
    {
        if (!IsActive) return false;

        switch (key)
        {
            case Key.Escape:
                CloseTour(skipped: true);
                return true;
            case Key.Right:
            case Key.Enter:
            case Key.Space:
                GoNext();
                return true;
            case Key.Left:
                GoPrev();
                return true;
            default:
                return false;
        }
    }

    public void RefreshLayout()
    {
        if (!IsActive || _steps.Count == 0) return;
        UpdateSpotlightAndCardPosition(_steps[_currentIndex]);
    }

    private void ShowStep(int index)
    {
        if (index < 0 || index >= _steps.Count) return;
        _currentIndex = index;
        var step = _steps[index];

        if (step.TargetSection.HasValue)
            _navigateAction?.Invoke(step.TargetSection.Value);

        StepBadgeText.Text = Loc.F("新手导览 · {0} / {1}", index + 1, _steps.Count);
        StepIconText.Text = step.Icon;
        StepTitleText.Text = Loc.Tr(step.Title);
        StepSubtitleText.Text = Loc.Tr(step.Subtitle);
        BulletsList.ItemsSource = step.BulletPoints.Select(Loc.Tr).ToList();

        if (!string.IsNullOrWhiteSpace(step.ProTip))
        {
            ProTipBox.Visibility = Visibility.Visible;
            ProTipText.Text = Loc.Tr(step.ProTip);
        }
        else
        {
            ProTipBox.Visibility = Visibility.Collapsed;
        }

        PrevBtn.Visibility = index == 0 ? Visibility.Collapsed : Visibility.Visible;
        if (index == 0)
            NextBtn.Content = Loc.Tr("开始导览 →");
        else if (index == _steps.Count - 1)
            NextBtn.Content = Loc.Tr("✦ 开始创作");
        else
            NextBtn.Content = Loc.Tr("下一步 →");

        RebuildDots();

        // Wait for layout pass after section switch before computing visual coordinates
        Dispatcher.BeginInvoke(System.Windows.Threading.DispatcherPriority.Loaded, () =>
        {
            if (!IsActive) return;
            UpdateSpotlightAndCardPosition(step);
            AnimateCardEntrance();
        });
    }

    private void RebuildDots()
    {
        DotsPanel.Children.Clear();
        for (int i = 0; i < _steps.Count; i++)
        {
            int targetIdx = i;
            bool isCurrent = i == _currentIndex;
            var dot = new Border
            {
                Width = isCurrent ? 20 : 8,
                Height = 8,
                CornerRadius = new CornerRadius(4),
                Margin = new Thickness(0, 0, 6, 0),
                Cursor = Cursors.Hand,
                Background = new SolidColorBrush(isCurrent
                    ? Color.FromRgb(240, 210, 140)
                    : Color.FromRgb(56, 74, 118)),
                ToolTip = Loc.F("跳转到第 {0} 步：{1}", i + 1, Loc.Tr(_steps[i].Title))
            };
            dot.MouseLeftButtonUp += (_, _) => ShowStep(targetIdx);
            DotsPanel.Children.Add(dot);
        }
    }

    private void UpdateSpotlightAndCardPosition(OnboardingStep step)
    {
        double w = ActualWidth;
        double h = ActualHeight;
        if (w < 100 || h < 100) return;

        var fullRect = new RectangleGeometry(new Rect(0, 0, w, h));
        Rect? spotlightRect = null;

        var targetEl = step.TargetElementProvider?.Invoke();
        if (targetEl is not null && targetEl.IsVisible && targetEl.ActualWidth > 2 && targetEl.ActualHeight > 2)
        {
            try
            {
                var topLeft = targetEl.TransformToVisual(this).Transform(new Point(0, 0));
                double pad = step.SpotlightPadding;
                double rx = Math.Max(4, topLeft.X - pad);
                double ry = Math.Max(4, topLeft.Y - pad);
                double rw = Math.Min(w - rx - 4, targetEl.ActualWidth + pad * 2);
                double rh = Math.Min(h - ry - 4, targetEl.ActualHeight + pad * 2);

                if (rw > 10 && rh > 10)
                    spotlightRect = new Rect(rx, ry, rw, rh);
            }
            catch
            {
                spotlightRect = null;
            }
        }

        if (spotlightRect.HasValue)
        {
            var r = spotlightRect.Value;
            var hole = new RectangleGeometry(r, 10, 10);
            DimVeilPath.Data = new CombinedGeometry(GeometryCombineMode.Exclude, fullRect, hole);

            SpotlightRing.Visibility = Visibility.Visible;
            SpotlightRing.Width = r.Width;
            SpotlightRing.Height = r.Height;
            Canvas.SetLeft(SpotlightRing, r.Left);
            Canvas.SetTop(SpotlightRing, r.Top);
        }
        else
        {
            DimVeilPath.Data = fullRect;
            SpotlightRing.Visibility = Visibility.Collapsed;
        }

        // Measure GuideCard accurately to clamp inside window bounds
        GuideCard.Measure(new Size(GuideCard.Width, h));
        double cardW = GuideCard.Width;
        double cardH = Math.Max(260, GuideCard.DesiredSize.Height);
        double margin = 22;
        double gap = 18;

        double cardX = (w - cardW) * 0.5;
        double cardY = (h - cardH) * 0.5;

        if (spotlightRect.HasValue && step.Placement != OnboardingCardPlacement.Center)
        {
            var r = spotlightRect.Value;
            switch (step.Placement)
            {
                case OnboardingCardPlacement.RightOfTarget:
                    cardX = r.Right + gap;
                    cardY = r.Top - 16;
                    if (cardX + cardW > w - margin)
                        cardX = Math.Max(margin, r.Left - cardW - gap);
                    break;

                case OnboardingCardPlacement.BelowTarget:
                    cardX = r.Left + (r.Width - cardW) * 0.5;
                    cardY = r.Bottom + gap;
                    if (cardY + cardH > h - margin)
                        cardY = Math.Max(margin, r.Top - cardH - gap);
                    break;

                case OnboardingCardPlacement.AboveTarget:
                    cardX = r.Left + (r.Width - cardW) * 0.5;
                    cardY = r.Top - cardH - gap;
                    if (cardY < margin)
                        cardY = r.Right + gap + cardW <= w - margin ? Math.Max(margin, r.Bottom - cardH) : margin;
                    break;
            }
        }

        cardX = Math.Clamp(cardX, margin, Math.Max(margin, w - cardW - margin));
        cardY = Math.Clamp(cardY, margin, Math.Max(margin, h - cardH - margin));

        Canvas.SetLeft(GuideCard, cardX);
        Canvas.SetTop(GuideCard, cardY);
    }

    private void AnimateCardEntrance()
    {
        var anim = new DoubleAnimation(0.55, 1.0, TimeSpan.FromMilliseconds(180))
        {
            EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut }
        };
        GuideCard.BeginAnimation(OpacityProperty, anim);
    }

    private void Overlay_SizeChanged(object sender, SizeChangedEventArgs e) => RefreshLayout();

    private void Prev_Click(object sender, RoutedEventArgs e) => GoPrev();
    private void Next_Click(object sender, RoutedEventArgs e) => GoNext();
    private void Skip_Click(object sender, RoutedEventArgs e) => CloseTour(skipped: true);

    private void GoPrev()
    {
        if (_currentIndex > 0)
            ShowStep(_currentIndex - 1);
    }

    private void GoNext()
    {
        if (_currentIndex < _steps.Count - 1)
            ShowStep(_currentIndex + 1);
        else
            CloseTour(skipped: false);
    }

    private void CloseTour(bool skipped)
    {
        Visibility = Visibility.Collapsed;
        var cb = _onClosed;
        _onClosed = null;
        cb?.Invoke(skipped);
    }
}
