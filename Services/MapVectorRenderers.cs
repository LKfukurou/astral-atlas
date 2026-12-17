using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Xml;
using StarAtlas.Models;

namespace StarAtlas.Services;

/// <summary>
/// Renders IMapVectorRenderer commands directly into a WPF DrawingContext.
/// Used for live MapStudioView canvas AND for tiled 4x/6x/8x ultra-HD PNG rendering.
/// </summary>
public sealed class WpfMapVectorRenderer : IMapVectorRenderer
{
    private readonly DrawingContext _dc;
    private readonly double _pixelsPerDip;
    private readonly bool _usePreviewSprites;
    private readonly Dictionary<string, SolidColorBrush> _brushCache = new();
    private readonly Dictionary<string, Geometry> _geomCache = new();

    public WpfMapVectorRenderer(DrawingContext dc, double pixelsPerDip = 1.0, bool usePreviewSprites = false)
    {
        _dc = dc;
        _pixelsPerDip = Math.Max(1.0, pixelsPerDip);
        _usePreviewSprites = usePreviewSprites;
    }

    public void PushTransform(double tx, double ty, double scaleX = 1.0, double scaleY = 1.0, double rotationDeg = 0.0)
    {
        var tg = new TransformGroup();
        if (Math.Abs(scaleX - 1.0) > 1e-5 || Math.Abs(scaleY - 1.0) > 1e-5)
            tg.Children.Add(new ScaleTransform(scaleX, scaleY));
        if (Math.Abs(rotationDeg) > 1e-5)
            tg.Children.Add(new RotateTransform(rotationDeg));
        if (Math.Abs(tx) > 1e-5 || Math.Abs(ty) > 1e-5)
            tg.Children.Add(new TranslateTransform(tx, ty));
        tg.Freeze();
        _dc.PushTransform(tg);
    }

    public void PopTransform() => _dc.Pop();

    public void PushClipRect(double x, double y, double width, double height)
    {
        var clip = new RectangleGeometry(new Rect(x, y, width, height));
        clip.Freeze();
        _dc.PushClip(clip);
    }

    public void PushClipPolygons(IReadOnlyList<List<Point>> polygons)
    {
        var sg = new StreamGeometry { FillRule = FillRule.EvenOdd };
        using (var ctx = sg.Open())
        {
            foreach (var poly in polygons)
            {
                if (poly.Count < 3) continue;
                ctx.BeginFigure(poly[0], isFilled: true, isClosed: true);
                for (int i = 1; i < poly.Count; i++)
                    ctx.LineTo(poly[i], isStroked: false, isSmoothJoin: false);
            }
        }
        sg.Freeze();
        _dc.PushClip(sg);
    }

    public void PopClip() => _dc.Pop();

    public void DrawRect(double x, double y, double width, double height,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0)
    {
        var brush = GetBrush(fillHex, fillOpacity);
        var pen = GetPen(strokeHex, strokeWidth, strokeOpacity, null);
        if (brush is null && pen is null) return;
        _dc.DrawRectangle(brush, pen, new Rect(x, y, width, height));
    }

    public void DrawEllipse(double cx, double cy, double rx, double ry,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0)
    {
        var brush = GetBrush(fillHex, fillOpacity);
        var pen = GetPen(strokeHex, strokeWidth, strokeOpacity, null);
        if (brush is null && pen is null) return;
        _dc.DrawEllipse(brush, pen, new Point(cx, cy), rx, ry);
    }

    public void DrawLine(double x1, double y1, double x2, double y2,
        string strokeHex, double strokeWidth, double opacity = 1.0, double[]? dashArray = null)
    {
        var pen = GetPen(strokeHex, strokeWidth, opacity, dashArray);
        if (pen is null) return;
        _dc.DrawLine(pen, new Point(x1, y1), new Point(x2, y2));
    }

    public void DrawPolyline(IReadOnlyList<Point> points, bool closed,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0,
        double[]? dashArray = null)
    {
        if (points.Count < 2) return;
        var brush = GetBrush(fillHex, fillOpacity);
        var pen = GetPen(strokeHex, strokeWidth, strokeOpacity, dashArray);
        if (brush is null && pen is null) return;

        var geom = new StreamGeometry();
        using (var ctx = geom.Open())
        {
            ctx.BeginFigure(points[0], isFilled: brush is not null, isClosed: closed);
            for (int i = 1; i < points.Count; i++)
                ctx.LineTo(points[i], isStroked: true, isSmoothJoin: true);
        }
        geom.Freeze();
        _dc.DrawGeometry(brush, pen, geom);
    }

    public void DrawSvgPath(string pathData,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0,
        double[]? dashArray = null)
    {
        if (string.IsNullOrWhiteSpace(pathData)) return;
        var brush = GetBrush(fillHex, fillOpacity);
        var pen = GetPen(strokeHex, strokeWidth, strokeOpacity, dashArray);
        if (brush is null && pen is null) return;

        if (!_geomCache.TryGetValue(pathData, out var geom))
        {
            geom = Geometry.Parse(pathData);
            if (geom.CanFreeze) geom.Freeze();
            _geomCache[pathData] = geom;
        }
        _dc.DrawGeometry(brush, pen, geom);
    }

    public void DrawText(string text, double x, double y,
        string fontFamily, double fontSize, bool isBold, bool isItalic,
        double letterSpacing, string fillHex, double opacity,
        string? haloHex, double haloWidth, double rotationDeg)
    {
        if (string.IsNullOrWhiteSpace(text)) return;

        var tf = new Typeface(
            new FontFamily(fontFamily),
            isItalic ? FontStyles.Italic : FontStyles.Normal,
            isBold ? FontWeights.Bold : FontWeights.Normal,
            FontStretches.Normal);

        var fillBrush = GetBrush(fillHex, opacity);
        if (fillBrush is null) return;

        // Build exact glyph geometry (supporting letter-spacing & crisp vector halo!)
        var group = new GeometryGroup();
        double totalWidth = 0;
        double maxHeight = fontSize;

        if (letterSpacing <= 0.15)
        {
            var ft = new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                tf, fontSize, fillBrush, _pixelsPerDip);
            totalWidth = ft.Width;
            maxHeight = ft.Height;
            group.Children.Add(ft.BuildGeometry(new Point(0, 0)));
        }
        else
        {
            double curX = 0;
            for (int i = 0; i < text.Length; i++)
            {
                string ch = text[i].ToString();
                var ft = new FormattedText(ch, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
                    tf, fontSize, fillBrush, _pixelsPerDip);
                maxHeight = Math.Max(maxHeight, ft.Height);
                if (!char.IsWhiteSpace(text[i]))
                    group.Children.Add(ft.BuildGeometry(new Point(curX, 0)));
                curX += ft.WidthIncludingTrailingWhitespace + (i < text.Length - 1 ? letterSpacing : 0);
            }
            totalWidth = curX;
        }

        if (group.CanFreeze) group.Freeze();

        PushTransform(x, y, 1.0, 1.0, rotationDeg);
        PushTransform(-totalWidth * 0.5, -maxHeight * 0.52);

        if (!string.IsNullOrWhiteSpace(haloHex) && haloWidth > 0.1)
        {
            var haloPen = GetPen(haloHex, haloWidth, 0.86, null);
            if (haloPen is not null)
                _dc.DrawGeometry(null, haloPen, group);
        }

        _dc.DrawGeometry(fillBrush, null, group);

        PopTransform();
        PopTransform();
    }

    public void DrawSprite(string spriteKey, double x, double y, double width, double height, double opacity = 1.0)
    {
        var bmp = _usePreviewSprites
            ? ParchmentStampSprites.GetPreviewBitmap(spriteKey)
            : ParchmentStampSprites.GetBitmap(spriteKey);
        if (bmp is null || opacity <= 0.001) return;

        bool pushedOp = opacity < 0.999;
        if (pushedOp) _dc.PushOpacity(opacity);
        _dc.DrawImage(bmp, new Rect(x, y, width, height));
        if (pushedOp) _dc.Pop();
    }

    private SolidColorBrush? GetBrush(string? hex, double opacity)
    {
        if (string.IsNullOrWhiteSpace(hex) || opacity <= 0.001) return null;
        string key = $"{hex}_{Math.Round(opacity, 3):F3}";
        if (_brushCache.TryGetValue(key, out var cached)) return cached;

        var c = ParseColor(hex);
        var b = new SolidColorBrush(Color.FromArgb((byte)Math.Clamp(Math.Round(opacity * 255), 0, 255), c.R, c.G, c.B));
        b.Freeze();
        _brushCache[key] = b;
        return b;
    }

    private Pen? GetPen(string? hex, double width, double opacity, double[]? dashArray)
    {
        if (string.IsNullOrWhiteSpace(hex) || width <= 0.01 || opacity <= 0.001) return null;
        var brush = GetBrush(hex, opacity);
        if (brush is null) return null;
        var pen = new Pen(brush, width)
        {
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
            LineJoin = PenLineJoin.Round
        };
        if (dashArray is { Length: > 0 })
            pen.DashStyle = new DashStyle(dashArray, 0);
        pen.Freeze();
        return pen;
    }

    private static Color ParseColor(string hex)
    {
        try { return (Color)ColorConverter.ConvertFromString(hex); }
        catch { return Color.FromRgb(43, 30, 20); }
    }
}

/// <summary>
/// Pure SVG vector emitter: produces infinite-zoom crisp SVG files with authentic aged
/// parchment filter/vignette backdrop and pure mathematical vector curves & typography.
/// </summary>
public sealed class SvgMapVectorRenderer : IMapVectorRenderer
{
    private readonly StringBuilder _sb = new(65536);
    private readonly StringBuilder _defs = new(4096);
    private int _clipSeq;

    public SvgMapVectorRenderer(double width, double height, MapStylePack style, bool showCreases)
    {
        _sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        _sb.AppendLine(FormattableString.Invariant(
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {width:F0} {height:F0}\" width=\"{width:F0}\" height=\"{height:F0}\">"));

        // Aged kraft paper gradient + procedural SVG paper fiber filter (infinite zoom crisp!)
        _defs.AppendLine("  <defs>");
        _defs.AppendLine($"    <radialGradient id=\"parchmentVignette\" cx=\"50%\" cy=\"50%\" r=\"70%\">");
        _defs.AppendLine($"      <stop offset=\"0%\" stop-color=\"{style.PaperHighlightHex}\"/>");
        _defs.AppendLine($"      <stop offset=\"62%\" stop-color=\"{style.PaperBaseHex}\"/>");
        _defs.AppendLine($"      <stop offset=\"100%\" stop-color=\"{style.PaperEdgeVignetteHex}\"/>");
        _defs.AppendLine("    </radialGradient>");
        _defs.AppendLine("    <filter id=\"paperGrain\" x=\"0%\" y=\"0%\" width=\"100%\" height=\"100%\">");
        _defs.AppendLine("      <feTurbulence type=\"fractalNoise\" baseFrequency=\"0.032\" numOctaves=\"4\" seed=\"17\" result=\"noise\"/>");
        _defs.AppendLine("      <feColorMatrix type=\"matrix\" values=\"0 0 0 0 0.55  0 0 0 0 0.42  0 0 0 0 0.26  0 0 0 0.08 0\" in=\"noise\" result=\"tint\"/>");
        _defs.AppendLine("      <feComposite in=\"tint\" in2=\"SourceGraphic\" operator=\"atop\"/>");
        _defs.AppendLine("    </filter>");
        _defs.AppendLine("  <!--CLIP_DEFS_PLACEHOLDER-->");
        _defs.AppendLine("  </defs>");

        _sb.AppendLine("  <!--DEFS_BLOCK-->");
        _sb.AppendLine(FormattableString.Invariant(
            $"  <rect x=\"0\" y=\"0\" width=\"{width:F0}\" height=\"{height:F0}\" fill=\"url(#parchmentVignette)\" filter=\"url(#paperGrain)\"/>"));

        if (showCreases)
        {
            _sb.AppendLine(FormattableString.Invariant(
                $"  <line x1=\"{width * 0.499:F1}\" y1=\"0\" x2=\"{width * 0.499:F1}\" y2=\"{height:F1}\" stroke=\"{style.PaperEdgeVignetteHex}\" stroke-width=\"1.6\" stroke-opacity=\"0.28\"/>"));
            _sb.AppendLine(FormattableString.Invariant(
                $"  <line x1=\"0\" y1=\"{height * 0.502:F1}\" x2=\"{width:F1}\" y2=\"{height * 0.502:F1}\" stroke=\"{style.PaperEdgeVignetteHex}\" stroke-width=\"1.6\" stroke-opacity=\"0.28\"/>"));
        }
    }

    private readonly StringBuilder _clipDefs = new();
    private readonly StringBuilder _spriteDefs = new();
    private readonly HashSet<string> _emittedSprites = new(StringComparer.OrdinalIgnoreCase);

    public void PushTransform(double tx, double ty, double scaleX = 1.0, double scaleY = 1.0, double rotationDeg = 0.0)
    {
        var parts = new List<string>(3);
        if (Math.Abs(tx) > 1e-4 || Math.Abs(ty) > 1e-4)
            parts.Add(FormattableString.Invariant($"translate({tx:F2},{ty:F2})"));
        if (Math.Abs(rotationDeg) > 1e-4)
            parts.Add(FormattableString.Invariant($"rotate({rotationDeg:F2})"));
        if (Math.Abs(scaleX - 1.0) > 1e-4 || Math.Abs(scaleY - 1.0) > 1e-4)
            parts.Add(FormattableString.Invariant($"scale({scaleX:F4},{scaleY:F4})"));
        _sb.AppendLine(parts.Count > 0 ? $"  <g transform=\"{string.Join(" ", parts)}\">" : "  <g>");
    }

    public void PopTransform() => _sb.AppendLine("  </g>");

    public void PushClipRect(double x, double y, double width, double height)
    {
        string id = $"clip_{++_clipSeq}";
        _clipDefs.AppendLine(FormattableString.Invariant(
            $"    <clipPath id=\"{id}\"><rect x=\"{x:F2}\" y=\"{y:F2}\" width=\"{width:F2}\" height=\"{height:F2}\"/></clipPath>"));
        _sb.AppendLine($"  <g clip-path=\"url(#{id})\">");
    }

    public void PushClipPolygons(IReadOnlyList<List<Point>> polygons)
    {
        string id = $"clip_{++_clipSeq}";
        var d = new StringBuilder(4096);
        foreach (var poly in polygons)
        {
            if (poly.Count < 3) continue;
            d.Append(FormattableString.Invariant($"M{poly[0].X:F1},{poly[0].Y:F1}"));
            for (int i = 1; i < poly.Count; i++)
                d.Append(FormattableString.Invariant($" L{poly[i].X:F1},{poly[i].Y:F1}"));
            d.Append(" Z ");
        }
        _clipDefs.AppendLine($"    <clipPath id=\"{id}\"><path clip-rule=\"evenodd\" d=\"{d}\"/></clipPath>");
        _sb.AppendLine($"  <g clip-path=\"url(#{id})\">");
    }

    public void PopClip() => _sb.AppendLine("  </g>");

    public void DrawRect(double x, double y, double width, double height,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0)
    {
        _sb.AppendLine(FormattableString.Invariant(
            $"    <rect x=\"{x:F2}\" y=\"{y:F2}\" width=\"{width:F2}\" height=\"{height:F2}\"{StyleAttrs(fillHex, fillOpacity, strokeHex, strokeWidth, strokeOpacity, null)}/>"));
    }

    public void DrawEllipse(double cx, double cy, double rx, double ry,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0)
    {
        _sb.AppendLine(FormattableString.Invariant(
            $"    <ellipse cx=\"{cx:F2}\" cy=\"{cy:F2}\" rx=\"{rx:F2}\" ry=\"{ry:F2}\"{StyleAttrs(fillHex, fillOpacity, strokeHex, strokeWidth, strokeOpacity, null)}/>"));
    }

    public void DrawLine(double x1, double y1, double x2, double y2,
        string strokeHex, double strokeWidth, double opacity = 1.0, double[]? dashArray = null)
    {
        _sb.AppendLine(FormattableString.Invariant(
            $"    <line x1=\"{x1:F2}\" y1=\"{y1:F2}\" x2=\"{x2:F2}\" y2=\"{y2:F2}\"{StyleAttrs(null, 0, strokeHex, strokeWidth, opacity, dashArray)}/>"));
    }

    public void DrawPolyline(IReadOnlyList<Point> points, bool closed,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0,
        double[]? dashArray = null)
    {
        if (points.Count < 2) return;
        var d = new StringBuilder(points.Count * 14);
        d.Append(FormattableString.Invariant($"M {points[0].X:F2},{points[0].Y:F2}"));
        for (int i = 1; i < points.Count; i++)
            d.Append(FormattableString.Invariant($" L {points[i].X:F2},{points[i].Y:F2}"));
        if (closed) d.Append(" Z");

        _sb.AppendLine($"    <path d=\"{d}\"{StyleAttrs(fillHex, fillOpacity, strokeHex, strokeWidth, strokeOpacity, dashArray)}/>");
    }

    public void DrawSvgPath(string pathData,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0,
        double[]? dashArray = null)
    {
        if (string.IsNullOrWhiteSpace(pathData)) return;
        _sb.AppendLine($"    <path d=\"{EscapeXml(pathData)}\"{StyleAttrs(fillHex, fillOpacity, strokeHex, strokeWidth, strokeOpacity, dashArray)}/>");
    }

    public void DrawText(string text, double x, double y,
        string fontFamily, double fontSize, bool isBold, bool isItalic,
        double letterSpacing, string fillHex, double opacity,
        string? haloHex, double haloWidth, double rotationDeg)
    {
        if (string.IsNullOrWhiteSpace(text)) return;
        string rot = Math.Abs(rotationDeg) > 0.05
            ? FormattableString.Invariant($" transform=\"rotate({rotationDeg:F2},{x:F2},{y:F2})\"")
            : "";
        string weight = isBold ? "bold" : "normal";
        string fStyle = isItalic ? "italic" : "normal";
        string halo = (!string.IsNullOrWhiteSpace(haloHex) && haloWidth > 0.1)
            ? FormattableString.Invariant($" stroke=\"{haloHex}\" stroke-width=\"{haloWidth:F2}\" stroke-linejoin=\"round\" paint-order=\"stroke fill\"")
            : "";

        _sb.AppendLine(FormattableString.Invariant(
            $"    <text x=\"{x:F2}\" y=\"{y + fontSize * 0.34:F2}\"{rot} text-anchor=\"middle\" font-family=\"{EscapeXml(fontFamily)}\" font-size=\"{fontSize:F2}\" font-weight=\"{weight}\" font-style=\"{fStyle}\" letter-spacing=\"{letterSpacing:F2}\" fill=\"{fillHex}\" fill-opacity=\"{opacity:F3}\"{halo}>{EscapeXml(text)}</text>"));
    }

    public void DrawSprite(string spriteKey, double x, double y, double width, double height, double opacity = 1.0)
    {
        if (opacity <= 0.001) return;
        string symId = $"spr_{spriteKey}";
        if (_emittedSprites.Add(spriteKey))
        {
            var raw = ParchmentStampSprites.GetRawPngBytes(spriteKey);
            var bmp = ParchmentStampSprites.GetBitmap(spriteKey);
            if (raw is null || bmp is null) return;
            string b64 = Convert.ToBase64String(raw);
            _spriteDefs.AppendLine(FormattableString.Invariant(
                $"    <symbol id=\"{symId}\" viewBox=\"0 0 {bmp.PixelWidth} {bmp.PixelHeight}\"><image href=\"data:image/png;base64,{b64}\" width=\"{bmp.PixelWidth}\" height=\"{bmp.PixelHeight}\"/></symbol>"));
        }

        string opAttr = opacity < 0.999 ? FormattableString.Invariant($" opacity=\"{opacity:F3}\"") : "";
        _sb.AppendLine(FormattableString.Invariant(
            $"    <use href=\"#{symId}\" x=\"{x:F2}\" y=\"{y:F2}\" width=\"{width:F2}\" height=\"{height:F2}\"{opAttr}/>"));
    }

    public string BuildSvgString()
    {
        string defsFinal = _defs.ToString().Replace("  <!--CLIP_DEFS_PLACEHOLDER-->", _clipDefs.ToString() + _spriteDefs.ToString());
        return _sb.ToString().Replace("  <!--DEFS_BLOCK-->", defsFinal) + "\n</svg>\n";
    }

    private static string StyleAttrs(
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity,
        double[]? dashArray)
    {
        var sb = new StringBuilder();
        if (!string.IsNullOrWhiteSpace(fillHex) && fillOpacity > 0.001)
            sb.Append(FormattableString.Invariant($" fill=\"{fillHex}\" fill-opacity=\"{fillOpacity:F3}\""));
        else
            sb.Append(" fill=\"none\"");

        if (!string.IsNullOrWhiteSpace(strokeHex) && strokeWidth > 0.01 && strokeOpacity > 0.001)
        {
            sb.Append(FormattableString.Invariant(
                $" stroke=\"{strokeHex}\" stroke-width=\"{strokeWidth:F2}\" stroke-opacity=\"{strokeOpacity:F3}\" stroke-linecap=\"round\" stroke-linejoin=\"round\""));
            if (dashArray is { Length: > 0 })
            {
                string dashes = string.Join(",", dashArray.Select(v => v.ToString("F1", CultureInfo.InvariantCulture)));
                sb.Append($" stroke-dasharray=\"{dashes}\"");
            }
        }
        return sb.ToString();
    }

    private static string EscapeXml(string s)
        => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");
}

/// <summary>
/// Dual-track ultra-HD exporter for ParchmentMap:
/// 1) Pure infinite-zoom SVG
/// 2) Tiled 4x / 6x / 8x lossless PNG (up to 12800x8000 px) with full native-resolution
///    kraft paper grain + crisp vector rasterization, avoiding GPU texture limits.
/// </summary>
public static class ParchmentMapExportService
{
    public static void ExportSvg(ParchmentMap map, CachedTerrainVectors terrain, string outputPath)
    {
        var style = MapStylePack.Resolve(map.StyleId);
        var svg = new SvgMapVectorRenderer(ParchmentMap.LogicalWidth, ParchmentMap.LogicalHeight, style, map.ShowPaperCreases);
        ParchmentMapEngine.RenderVectorScene(svg, map, terrain, style, drawPaperBackdropForSvg: false);
        File.WriteAllText(outputPath, svg.BuildSvgString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static void ExportUltraHdPng(ParchmentMap map, CachedTerrainVectors terrain, string outputPath, double scale)
    {
        scale = Math.Clamp(scale, 2.0, 8.0);
        var style = MapStylePack.Resolve(map.StyleId);

        int totalW = (int)Math.Round(ParchmentMap.LogicalWidth * scale);
        int totalH = (int)Math.Round(ParchmentMap.LogicalHeight * scale);
        int dpi = (int)Math.Round(96.0 * scale);

        // Pre-record entire vector scene once into a DrawingGroup (zero re-tessellation across tiles!)
        var vectorDrawing = new DrawingGroup();
        using (var dc = vectorDrawing.Open())
        {
            var r = new WpfMapVectorRenderer(dc, pixelsPerDip: scale);
            ParchmentMapEngine.RenderVectorScene(r, map, terrain, style, drawPaperBackdropForSvg: false);
        }
        vectorDrawing.Freeze();

        var fullBitmap = new WriteableBitmap(totalW, totalH, dpi, dpi, PixelFormats.Bgra32, null);
        const int maxTile = 2048;

        for (int ty = 0; ty < totalH; ty += maxTile)
        {
            int tileH = Math.Min(maxTile, totalH - ty);
            for (int tx = 0; tx < totalW; tx += maxTile)
            {
                int tileW = Math.Min(maxTile, totalW - tx);

                // 1. Synthesize native-resolution kraft parchment paper pixels for this tile
                var paperBuf = new byte[tileW * tileH * 4];
                ParchmentMapEngine.FillParchmentPaperPixels(
                    paperBuf, tileW, tileH, tx, ty, totalW, totalH,
                    map.Seed, map.ShowPaperCreases, style);

                // 2. Rasterize true vector ink scene at exact target scale onto transparent tile
                var vis = new DrawingVisual();
                RenderOptions.SetEdgeMode(vis, EdgeMode.Unspecified);
                RenderOptions.SetBitmapScalingMode(vis, BitmapScalingMode.HighQuality);
                using (var dc = vis.RenderOpen())
                {
                    dc.PushTransform(new TranslateTransform(-tx, -ty));
                    dc.PushTransform(new ScaleTransform(scale, scale));
                    dc.DrawDrawing(vectorDrawing);
                    dc.Pop();
                    dc.Pop();
                }

                var rtb = new RenderTargetBitmap(tileW, tileH, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(vis);

                var vecBuf = new byte[tileW * tileH * 4];
                rtb.CopyPixels(vecBuf, tileW * 4, 0);

                // 3. Alpha-composite premultiplied vector tile over opaque parchment paper
                int pixelCount = tileW * tileH;
                for (int p = 0; p < pixelCount; p++)
                {
                    int idx = p * 4;
                    int va = vecBuf[idx + 3];
                    if (va == 0) continue;
                    if (va == 255)
                    {
                        paperBuf[idx] = vecBuf[idx];
                        paperBuf[idx + 1] = vecBuf[idx + 1];
                        paperBuf[idx + 2] = vecBuf[idx + 2];
                    }
                    else
                    {
                        int invA = 255 - va;
                        paperBuf[idx] = (byte)Math.Min(255, vecBuf[idx] + (paperBuf[idx] * invA + 127) / 255);
                        paperBuf[idx + 1] = (byte)Math.Min(255, vecBuf[idx + 1] + (paperBuf[idx + 1] * invA + 127) / 255);
                        paperBuf[idx + 2] = (byte)Math.Min(255, vecBuf[idx + 2] + (paperBuf[idx + 2] * invA + 127) / 255);
                    }
                }

                fullBitmap.WritePixels(new Int32Rect(tx, ty, tileW, tileH), paperBuf, tileW * 4, 0);
            }
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(fullBitmap));
        using var fs = File.Create(outputPath);
        encoder.Save(fs);
    }
}
