using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using StarAtlas.Helpers;

namespace StarAtlas.Views.Dialogs;

public partial class ImageCropDialog : Window
{
    private readonly BitmapSource _sourceBitmap;
    private double _aspectRatio; // width / height
    private string _activeRatioTag;
    private Rect _cropRect;

    private double _minCoverScale = 1.0;
    private double _currentScale = 1.0;
    private bool _suppressSlider;

    private bool _isDragging;
    private Point _dragStartMouse;
    private double _dragStartTx;
    private double _dragStartTy;

    public BitmapSource? CroppedResult { get; private set; }

    public ImageCropDialog(string imageFilePath, string defaultRatioTag = "3:4")
    {
        InitializeComponent();
        UiLocalizer.AttachWindow(this);

        var bytes = File.ReadAllBytes(imageFilePath);

        // First probe original pixel dimensions so huge images (e.g. 8000x3618) decode smoothly within GPU texture limits
        int origW, origH;
        using (var probeMs = new MemoryStream(bytes))
        {
            var dec = BitmapDecoder.Create(probeMs, BitmapCreateOptions.DelayCreation, BitmapCacheOption.None);
            origW = dec.Frames[0].PixelWidth;
            origH = dec.Frames[0].PixelHeight;
        }

        using var ms = new MemoryStream(bytes);
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        const int maxWorkDim = 2400;
        if (origW > maxWorkDim || origH > maxWorkDim)
        {
            if (origW >= origH) bmp.DecodePixelWidth = maxWorkDim;
            else bmp.DecodePixelHeight = maxWorkDim;
        }
        bmp.StreamSource = ms;
        bmp.EndInit();
        bmp.Freeze();

        _sourceBitmap = bmp;
        SourceImageControl.Source = _sourceBitmap;
        // Explicit DIP dimensions == PixelWidth x PixelHeight to eliminate DPI scaling discrepancies
        SourceImageControl.Width = _sourceBitmap.PixelWidth;
        SourceImageControl.Height = _sourceBitmap.PixelHeight;
        SizeHintText.Text = $"原图尺寸：{origW} × {origH} px";

        _activeRatioTag = defaultRatioTag;
        Loaded += (_, _) =>
        {
            ApplyAspectRatio(_activeRatioTag);
            ResetView();
        };
    }

    private void ApplyAspectRatio(string tag)
    {
        _activeRatioTag = tag;
        _aspectRatio = tag switch
        {
            "1:1" => 1.0,
            "3:4" => 3.0 / 4.0,
            "4:3" => 4.0 / 3.0,
            "16:9" => 16.0 / 9.0,
            _ => (double)_sourceBitmap.PixelWidth / Math.Max(1, _sourceBitmap.PixelHeight)
        };

        Button[] buttons = [RatioPortraitBtn, RatioSquareBtn, RatioCardBtn, RatioWideBtn, RatioOrigBtn];
        foreach (var b in buttons)
        {
            bool active = string.Equals(b.Tag as string, tag, StringComparison.Ordinal);
            b.Style = (Style)FindResource(active ? "GoldPrimaryButtonStyle" : "GhostButtonStyle");
        }

        ComputeCropRect();
        EnsureMinScaleAndClamp();
        DrawOverlay();
    }

    private void ComputeCropRect()
    {
        double stageW = Math.Max(100, StageGrid.ActualWidth);
        double stageH = Math.Max(100, StageGrid.ActualHeight);
        double maxW = stageW - 56;
        double maxH = stageH - 36;

        double cropW = maxW;
        double cropH = cropW / _aspectRatio;
        if (cropH > maxH)
        {
            cropH = maxH;
            cropW = cropH * _aspectRatio;
        }

        _cropRect = new Rect((stageW - cropW) / 2.0, (stageH - cropH) / 2.0, cropW, cropH);
    }

    private void ResetView()
    {
        ComputeCropRect();
        double scaleX = _cropRect.Width / Math.Max(1, _sourceBitmap.PixelWidth);
        double scaleY = _cropRect.Height / Math.Max(1, _sourceBitmap.PixelHeight);
        _minCoverScale = Math.Max(scaleX, scaleY);
        _currentScale = _minCoverScale;

        _suppressSlider = true;
        ZoomSlider.Minimum = _minCoverScale;
        ZoomSlider.Maximum = Math.Max(_minCoverScale * 4.5, 1.5);
        ZoomSlider.Value = _currentScale;
        _suppressSlider = false;

        ImgScale.ScaleX = _currentScale;
        ImgScale.ScaleY = _currentScale;

        double scaledW = _sourceBitmap.PixelWidth * _currentScale;
        double scaledH = _sourceBitmap.PixelHeight * _currentScale;
        ImgTranslate.X = _cropRect.X + (_cropRect.Width - scaledW) / 2.0;
        ImgTranslate.Y = _cropRect.Y + (_cropRect.Height - scaledH) / 2.0;

        ClampTranslation();
        UpdateZoomLabel();
        DrawOverlay();
    }

    private void EnsureMinScaleAndClamp()
    {
        double scaleX = _cropRect.Width / Math.Max(1, _sourceBitmap.PixelWidth);
        double scaleY = _cropRect.Height / Math.Max(1, _sourceBitmap.PixelHeight);
        _minCoverScale = Math.Max(scaleX, scaleY);

        _suppressSlider = true;
        ZoomSlider.Minimum = _minCoverScale;
        ZoomSlider.Maximum = Math.Max(_minCoverScale * 4.5, 1.5);
        if (_currentScale < _minCoverScale)
            _currentScale = _minCoverScale;
        ZoomSlider.Value = _currentScale;
        _suppressSlider = false;

        ImgScale.ScaleX = _currentScale;
        ImgScale.ScaleY = _currentScale;
        ClampTranslation();
        UpdateZoomLabel();
    }

    private void ClampTranslation()
    {
        double scaledW = _sourceBitmap.PixelWidth * _currentScale;
        double scaledH = _sourceBitmap.PixelHeight * _currentScale;

        double minX = _cropRect.Right - scaledW;
        double maxX = _cropRect.Left;
        double minY = _cropRect.Bottom - scaledH;
        double maxY = _cropRect.Top;

        ImgTranslate.X = Math.Clamp(ImgTranslate.X, minX, maxX);
        ImgTranslate.Y = Math.Clamp(ImgTranslate.Y, minY, maxY);
    }

    private void UpdateZoomLabel()
    {
        double pct = _minCoverScale > 0 ? (_currentScale / _minCoverScale) * 100.0 : 100.0;
        ZoomLabelText.Text = $"{(int)Math.Round(pct)}%";
    }

    private void DrawOverlay()
    {
        OverlayCanvas.Children.Clear();
        double stageW = StageGrid.ActualWidth;
        double stageH = StageGrid.ActualHeight;
        if (stageW < 10 || stageH < 10) return;

        // Dark outer mask with cutout
        var maskGeom = new CombinedGeometry(
            GeometryCombineMode.Exclude,
            new RectangleGeometry(new Rect(0, 0, stageW, stageH)),
            new RectangleGeometry(_cropRect));

        OverlayCanvas.Children.Add(new System.Windows.Shapes.Path
        {
            Data = maskGeom,
            Fill = new SolidColorBrush(Color.FromArgb(165, 6, 10, 22))
        });

        // Gold border around crop box
        var border = new Rectangle
        {
            Width = _cropRect.Width,
            Height = _cropRect.Height,
            Stroke = (Brush)FindResource("GoldBrightBrush"),
            StrokeThickness = 1.8
        };
        Canvas.SetLeft(border, _cropRect.X);
        Canvas.SetTop(border, _cropRect.Y);
        OverlayCanvas.Children.Add(border);

        // Subtle rule-of-thirds grid lines
        var guideBrush = new SolidColorBrush(Color.FromArgb(75, 240, 210, 140));
        for (int i = 1; i <= 2; i++)
        {
            double gx = _cropRect.X + _cropRect.Width * i / 3.0;
            double gy = _cropRect.Y + _cropRect.Height * i / 3.0;
            OverlayCanvas.Children.Add(new Line { X1 = gx, Y1 = _cropRect.Top, X2 = gx, Y2 = _cropRect.Bottom, Stroke = guideBrush, StrokeThickness = 0.8 });
            OverlayCanvas.Children.Add(new Line { X1 = _cropRect.Left, Y1 = gy, X2 = _cropRect.Right, Y2 = gy, Stroke = guideBrush, StrokeThickness = 0.8 });
        }
    }

    private void SetScaleAroundPivot(double newScale, Point pivotStage)
    {
        newScale = Math.Clamp(newScale, ZoomSlider.Minimum, ZoomSlider.Maximum);
        double ratio = newScale / _currentScale;
        ImgTranslate.X = pivotStage.X - (pivotStage.X - ImgTranslate.X) * ratio;
        ImgTranslate.Y = pivotStage.Y - (pivotStage.Y - ImgTranslate.Y) * ratio;
        _currentScale = newScale;
        ImgScale.ScaleX = newScale;
        ImgScale.ScaleY = newScale;
        ClampTranslation();

        _suppressSlider = true;
        ZoomSlider.Value = newScale;
        _suppressSlider = false;
        UpdateZoomLabel();
    }

    private void AspectBtn_Click(object sender, RoutedEventArgs e)
    {
        if (sender is Button b && b.Tag is string tag)
            ApplyAspectRatio(tag);
    }

    private void ResetView_Click(object sender, RoutedEventArgs e) => ResetView();

    private void ZoomSlider_ValueChanged(object sender, RoutedPropertyChangedEventArgs<double> e)
    {
        if (_suppressSlider || !IsLoaded) return;
        var center = new Point(_cropRect.X + _cropRect.Width / 2.0, _cropRect.Y + _cropRect.Height / 2.0);
        SetScaleAroundPivot(ZoomSlider.Value, center);
    }

    private void Stage_MouseWheel(object sender, MouseWheelEventArgs e)
    {
        double factor = e.Delta > 0 ? 1.12 : 1.0 / 1.12;
        SetScaleAroundPivot(_currentScale * factor, e.GetPosition(StageGrid));
    }

    private void Stage_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        _isDragging = true;
        _dragStartMouse = e.GetPosition(StageGrid);
        _dragStartTx = ImgTranslate.X;
        _dragStartTy = ImgTranslate.Y;
        StageBorder.CaptureMouse();
    }

    private void Stage_MouseMove(object sender, MouseEventArgs e)
    {
        if (!_isDragging) return;
        var cur = e.GetPosition(StageGrid);
        ImgTranslate.X = _dragStartTx + (cur.X - _dragStartMouse.X);
        ImgTranslate.Y = _dragStartTy + (cur.Y - _dragStartMouse.Y);
        ClampTranslation();
    }

    private void Stage_MouseLeftButtonUp(object sender, MouseButtonEventArgs e)
    {
        if (_isDragging)
        {
            _isDragging = false;
            StageBorder.ReleaseMouseCapture();
        }
    }

    private void Confirm_Click(object sender, RoutedEventArgs e)
    {
        double srcX = (_cropRect.X - ImgTranslate.X) / _currentScale;
        double srcY = (_cropRect.Y - ImgTranslate.Y) / _currentScale;
        double srcW = _cropRect.Width / _currentScale;
        double srcH = _cropRect.Height / _currentScale;

        int ix = Math.Clamp((int)Math.Round(srcX), 0, _sourceBitmap.PixelWidth - 1);
        int iy = Math.Clamp((int)Math.Round(srcY), 0, _sourceBitmap.PixelHeight - 1);
        int iw = Math.Clamp((int)Math.Round(srcW), 1, _sourceBitmap.PixelWidth - ix);
        int ih = Math.Clamp((int)Math.Round(srcH), 1, _sourceBitmap.PixelHeight - iy);

        BitmapSource cropped = new CroppedBitmap(_sourceBitmap, new Int32Rect(ix, iy, iw, ih));

        // Normalize max dimension to 1200px so huge images render smoothly and save compactly
        const double maxDim = 1200.0;
        if (cropped.PixelWidth > maxDim || cropped.PixelHeight > maxDim)
        {
            double down = Math.Min(maxDim / cropped.PixelWidth, maxDim / cropped.PixelHeight);
            cropped = new TransformedBitmap(cropped, new ScaleTransform(down, down));
        }

        if (cropped.CanFreeze) cropped.Freeze();
        CroppedResult = cropped;
        DialogResult = true;
    }

    private void Cancel_Click(object sender, RoutedEventArgs e)
    {
        DialogResult = false;
    }
}
