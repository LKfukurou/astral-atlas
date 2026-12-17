using System.Globalization;
using System.IO;
using System.Text;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using StarAtlas.Helpers;
using StarAtlas.Models;

namespace StarAtlas.Services;

public sealed record GraphExportNode(
    string Key,
    string Label,
    string SubLabel,
    string ColorHex,
    double X,
    double Y,
    bool IsCardBox,
    double BoxHalfWidth,
    double BoxHalfHeight,
    string? AvatarFile);

public sealed record GraphExportEdge(
    Point Start,
    Point Control1,
    Point Control2,
    Point End,
    bool IsQuadratic,
    string ColorHex,
    bool IsDashed,
    bool IsBidirectional,
    bool ShowArrow,
    string? Label,
    Point LabelPos);

public static class CardExportService
{
    public static void ExportCharacterCardPng(WorldProject world, CharacterProfile character, string outputPath, double scale = 4.0)
    {
        var root = BuildCharacterCardVisual(world, character);
        RenderElementToTiledPng(root, outputPath, scale);
    }

    public static Size MeasureCharacterCardLogicalSize(WorldProject world, CharacterProfile character)
    {
        var root = BuildCharacterCardVisual(world, character);
        root.Measure(new Size(960, double.PositiveInfinity));
        return root.DesiredSize;
    }

    private static FrameworkElement BuildCharacterCardVisual(WorldProject world, CharacterProfile character)
    {
        var accent = ParseColor(character.ThemeColor, Color.FromRgb(217, 182, 107));
        var accentBrush = new SolidColorBrush(accent);
        var accentSoft = new SolidColorBrush(Color.FromArgb(42, accent.R, accent.G, accent.B));
        var goldBrush = new SolidColorBrush(Color.FromRgb(217, 182, 107));
        var textPrimary = new SolidColorBrush(Color.FromRgb(239, 243, 255));
        var textMuted = new SolidColorBrush(Color.FromRgb(115, 130, 168));
        var displayFont = new FontFamily("STZhongsong, SimSun, Microsoft YaHei UI");
        var bodyFont = new FontFamily("Microsoft YaHei UI, Segoe UI");

        var root = new Border
        {
            Width = 960,
            Padding = new Thickness(34),
            Background = new LinearGradientBrush(
                Color.FromRgb(18, 27, 54),
                Color.FromRgb(9, 14, 28),
                45)
        };

        var outerFrame = new Border
        {
            CornerRadius = new CornerRadius(18),
            BorderBrush = new SolidColorBrush(Color.FromArgb(145, accent.R, accent.G, accent.B)),
            BorderThickness = new Thickness(1.6),
            Background = new SolidColorBrush(Color.FromArgb(225, 14, 21, 41)),
            Padding = new Thickness(30)
        };

        var mainStack = new StackPanel();

        // Top world & brand strip
        var topBar = new DockPanel { Margin = new Thickness(0, 0, 0, 20) };
        var worldBadge = new TextBlock
        {
            Text = $"✦  {world.Name}  ·  {Loc.Tr("OC 角色设定卡")}",
            FontFamily = bodyFont,
            FontSize = 13,
            Foreground = goldBrush
        };
        var watermark = new TextBlock
        {
            Text = "星图 · AstralAtlas",
            FontFamily = displayFont,
            FontSize = 13,
            Foreground = textMuted
        };
        DockPanel.SetDock(watermark, Dock.Right);
        topBar.Children.Add(watermark);
        topBar.Children.Add(worldBadge);
        mainStack.Children.Add(topBar);

        // Header Grid: Portrait + Core Identity
        var headerGrid = new Grid { Margin = new Thickness(0, 0, 0, 22) };
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(210) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(24) });
        headerGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });

        // Portrait Frame (full original resolution for razor-sharp 5x-10x zoom!)
        var portraitFrame = new Border
        {
            Width = 210,
            Height = 250,
            CornerRadius = new CornerRadius(14),
            BorderBrush = accentBrush,
            BorderThickness = new Thickness(2),
            Background = accentSoft,
            ClipToBounds = true
        };
        var bmp = ImagePathResolver.LoadBitmap(character.AvatarFile, decodePixelWidth: 0);
        if (bmp is not null)
        {
            var img = new Image { Source = bmp, Stretch = Stretch.UniformToFill };
            RenderOptions.SetBitmapScalingMode(img, BitmapScalingMode.HighQuality);
            portraitFrame.Child = img;
        }
        else
        {
            var initialGrid = new Grid();
            initialGrid.Children.Add(new Ellipse
            {
                Width = 110,
                Height = 110,
                Stroke = accentBrush,
                StrokeThickness = 1.5,
                StrokeDashArray = new DoubleCollection { 4, 3 },
                Opacity = 0.7
            });
            initialGrid.Children.Add(new TextBlock
            {
                Text = string.IsNullOrWhiteSpace(character.Name) ? "✦" : character.Name[..1],
                FontFamily = displayFont,
                FontSize = 62,
                Foreground = accentBrush,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center
            });
            portraitFrame.Child = initialGrid;
        }
        Grid.SetColumn(portraitFrame, 0);
        headerGrid.Children.Add(portraitFrame);

        // Identity Info
        var idStack = new StackPanel { VerticalAlignment = VerticalAlignment.Center };
        idStack.Children.Add(new TextBlock
        {
            Text = character.Name,
            FontFamily = displayFont,
            FontSize = 34,
            FontWeight = FontWeights.Bold,
            Foreground = textPrimary
        });

        if (!string.IsNullOrWhiteSpace(character.Title) || !string.IsNullOrWhiteSpace(character.Alias))
        {
            var subParts = new List<string>();
            if (!string.IsNullOrWhiteSpace(character.Title)) subParts.Add(character.Title);
            if (!string.IsNullOrWhiteSpace(character.Alias)) subParts.Add($"{Loc.Tr("别名：")}{character.Alias}");
            idStack.Children.Add(new TextBlock
            {
                Text = string.Join("  ·  ", subParts),
                FontFamily = bodyFont,
                FontSize = 15,
                Foreground = accentBrush,
                Margin = new Thickness(0, 4, 0, 12)
            });
        }

        if (!string.IsNullOrWhiteSpace(character.Quote))
        {
            var quoteBorder = new Border
            {
                Background = new SolidColorBrush(Color.FromArgb(24, accent.R, accent.G, accent.B)),
                BorderBrush = accentBrush,
                BorderThickness = new Thickness(3, 0, 0, 0),
                Padding = new Thickness(12, 8, 12, 8),
                Margin = new Thickness(0, 0, 0, 14)
            };
            quoteBorder.Child = new TextBlock
            {
                Text = $"「{character.Quote}」",
                FontFamily = displayFont,
                FontSize = 14.5,
                Foreground = textPrimary,
                TextWrapping = TextWrapping.Wrap
            };
            idStack.Children.Add(quoteBorder);
        }

        var metaItems = CollectMetaItems(character);
        var metaWrap = new WrapPanel { Margin = new Thickness(0, 0, 0, 10) };
        foreach (var (lbl, val) in metaItems)
        {
            var chip = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(22, 33, 62)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(42, 58, 98)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(7),
                Padding = new Thickness(10, 5, 10, 5),
                Margin = new Thickness(0, 0, 8, 8)
            };
            var sp = new StackPanel { Orientation = Orientation.Horizontal };
            sp.Children.Add(new TextBlock { Text = $"{lbl}：", FontSize = 12, Foreground = textMuted, FontFamily = bodyFont });
            sp.Children.Add(new TextBlock { Text = val, FontSize = 12, Foreground = textPrimary, FontWeight = FontWeights.SemiBold, FontFamily = bodyFont });
            chip.Child = sp;
            metaWrap.Children.Add(chip);
        }
        idStack.Children.Add(metaWrap);

        if (character.Tags.Count > 0)
        {
            var tagWrap = new WrapPanel();
            foreach (var tag in character.Tags)
            {
                var pill = new Border
                {
                    Background = accentSoft,
                    BorderBrush = new SolidColorBrush(Color.FromArgb(120, accent.R, accent.G, accent.B)),
                    BorderThickness = new Thickness(1),
                    CornerRadius = new CornerRadius(11),
                    Padding = new Thickness(10, 3, 10, 3),
                    Margin = new Thickness(0, 0, 7, 6)
                };
                pill.Child = new TextBlock { Text = $"#{tag}", FontSize = 11.5, Foreground = accentBrush, FontFamily = bodyFont };
                tagWrap.Children.Add(pill);
            }
            idStack.Children.Add(tagWrap);
        }

        Grid.SetColumn(idStack, 2);
        headerGrid.Children.Add(idStack);
        mainStack.Children.Add(headerGrid);

        foreach (var (title, content) in CollectSections(world, character))
        {
            var box = new Border
            {
                Background = new SolidColorBrush(Color.FromRgb(18, 27, 50)),
                BorderBrush = new SolidColorBrush(Color.FromRgb(36, 49, 84)),
                BorderThickness = new Thickness(1),
                CornerRadius = new CornerRadius(10),
                Padding = new Thickness(16, 12, 16, 12),
                Margin = new Thickness(0, 0, 0, 12)
            };
            var sp = new StackPanel();
            sp.Children.Add(new TextBlock
            {
                Text = $"✦ {title}",
                FontFamily = bodyFont,
                FontSize = 12.5,
                FontWeight = FontWeights.SemiBold,
                Foreground = accentBrush,
                Margin = new Thickness(0, 0, 0, 6)
            });
            sp.Children.Add(new TextBlock
            {
                Text = content,
                FontFamily = bodyFont,
                FontSize = 13,
                LineHeight = 22,
                Foreground = textPrimary,
                TextWrapping = TextWrapping.Wrap
            });
            box.Child = sp;
            mainStack.Children.Add(box);
        }

        outerFrame.Child = mainStack;
        root.Child = outerFrame;
        return root;
    }

    // ==================== TRUE VECTOR SVG CHARACTER CARD EXPORT ====================
    public static void ExportCharacterCardSvg(WorldProject world, CharacterProfile character, string outputPath)
    {
        string accentHex = string.IsNullOrWhiteSpace(character.ThemeColor) ? "#D9B66B" : character.ThemeColor;
        const double W = 960.0;
        const double pad = 34.0;
        const double innerPad = 30.0;
        double contentLeft = pad + innerPad;
        double contentW = W - (pad + innerPad) * 2;

        var metaItems = CollectMetaItems(character);
        var sections = CollectSections(world, character);

        // Pre-wrap section paragraphs so we compute exact vertical height cleanly
        var wrappedSections = new List<(string Title, List<string> Lines, double BoxH)>();
        foreach (var (title, content) in sections)
        {
            var lines = WrapTextForSvg(content, maxUnitsPerLine: 56);
            double h = 14 + 20 + lines.Count * 22 + 14;
            wrappedSections.Add((title, lines, h));
        }

        double y = contentLeft + 26; // after top bar
        double headerY = y + 18;
        double headerH = 264;
        double curY = headerY + headerH + 22;
        foreach (var ws in wrappedSections)
            curY += ws.BoxH + 12;

        double totalH = Math.Max(460, curY + innerPad + pad - 6);

        var sb = new StringBuilder(32768);
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine(FormattableString.Invariant(
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"0 0 {W:F0} {totalH:F0}\" width=\"{W:F0}\" height=\"{totalH:F0}\">"));
        sb.AppendLine("  <defs>");
        sb.AppendLine("    <linearGradient id=\"bgGrad\" x1=\"0%\" y1=\"0%\" x2=\"100%\" y2=\"100%\">");
        sb.AppendLine("      <stop offset=\"0%\" stop-color=\"#121B36\"/>");
        sb.AppendLine("      <stop offset=\"100%\" stop-color=\"#090E1C\"/>");
        sb.AppendLine("    </linearGradient>");
        sb.AppendLine(FormattableString.Invariant(
            $"    <clipPath id=\"portraitClip\"><rect x=\"{contentLeft:F1}\" y=\"{headerY:F1}\" width=\"210\" height=\"250\" rx=\"14\" ry=\"14\"/></clipPath>"));
        sb.AppendLine("  </defs>");

        // Background & outer frame
        sb.AppendLine(FormattableString.Invariant($"  <rect x=\"0\" y=\"0\" width=\"{W:F0}\" height=\"{totalH:F0}\" fill=\"url(#bgGrad)\"/>"));
        sb.AppendLine(FormattableString.Invariant(
            $"  <rect x=\"{pad:F1}\" y=\"{pad:F1}\" width=\"{W - pad * 2:F1}\" height=\"{totalH - pad * 2:F1}\" rx=\"18\" ry=\"18\" fill=\"#0E1529\" fill-opacity=\"0.92\" stroke=\"{accentHex}\" stroke-opacity=\"0.6\" stroke-width=\"1.6\"/>"));

        // Top badge & watermark
        sb.AppendLine(FormattableString.Invariant(
            $"  <text x=\"{contentLeft:F1}\" y=\"{contentLeft + 14:F1}\" font-family=\"Microsoft YaHei UI, Segoe UI\" font-size=\"13\" fill=\"#D9B66B\">✦  {Esc(world.Name)}  ·  {Esc(Loc.Tr("OC 角色设定卡"))}</text>"));
        sb.AppendLine(FormattableString.Invariant(
            $"  <text x=\"{W - contentLeft:F1}\" y=\"{contentLeft + 14:F1}\" text-anchor=\"end\" font-family=\"STZhongsong, SimSun, Georgia\" font-size=\"13\" fill=\"#7382A8\">星图 · AstralAtlas</text>"));

        // Portrait frame
        sb.AppendLine(FormattableString.Invariant(
            $"  <rect x=\"{contentLeft:F1}\" y=\"{headerY:F1}\" width=\"210\" height=\"250\" rx=\"14\" ry=\"14\" fill=\"{accentHex}\" fill-opacity=\"0.16\" stroke=\"{accentHex}\" stroke-width=\"2\"/>"));

        var avatarUri = TryBuildEmbeddedImageDataUri(character.AvatarFile);
        if (avatarUri is not null)
        {
            sb.AppendLine(FormattableString.Invariant(
                $"  <image href=\"{avatarUri}\" x=\"{contentLeft:F1}\" y=\"{headerY:F1}\" width=\"210\" height=\"250\" preserveAspectRatio=\"xMidYMid slice\" clip-path=\"url(#portraitClip)\"/>"));
            sb.AppendLine(FormattableString.Invariant(
                $"  <rect x=\"{contentLeft:F1}\" y=\"{headerY:F1}\" width=\"210\" height=\"250\" rx=\"14\" ry=\"14\" fill=\"none\" stroke=\"{accentHex}\" stroke-width=\"2\"/>"));
        }
        else
        {
            string initial = string.IsNullOrWhiteSpace(character.Name) ? "✦" : character.Name[..1];
            sb.AppendLine(FormattableString.Invariant(
                $"  <circle cx=\"{contentLeft + 105:F1}\" cy=\"{headerY + 125:F1}\" r=\"55\" fill=\"none\" stroke=\"{accentHex}\" stroke-opacity=\"0.7\" stroke-width=\"1.5\" stroke-dasharray=\"4,3\"/>"));
            sb.AppendLine(FormattableString.Invariant(
                $"  <text x=\"{contentLeft + 105:F1}\" y=\"{headerY + 146:F1}\" text-anchor=\"middle\" font-family=\"STZhongsong, SimSun\" font-size=\"60\" fill=\"{accentHex}\">{Esc(initial)}</text>"));
        }

        // Right identity block
        double idX = contentLeft + 234;
        double idW = contentW - 234;
        double iy = headerY + 34;

        sb.AppendLine(FormattableString.Invariant(
            $"  <text x=\"{idX:F1}\" y=\"{iy:F1}\" font-family=\"STZhongsong, SimSun, Microsoft YaHei UI\" font-size=\"34\" font-weight=\"bold\" fill=\"#EFF3FF\">{Esc(character.Name)}</text>"));
        iy += 24;

        if (!string.IsNullOrWhiteSpace(character.Title) || !string.IsNullOrWhiteSpace(character.Alias))
        {
            var sub = new List<string>();
            if (!string.IsNullOrWhiteSpace(character.Title)) sub.Add(character.Title);
            if (!string.IsNullOrWhiteSpace(character.Alias)) sub.Add($"{Loc.Tr("别名：")}{character.Alias}");
            sb.AppendLine(FormattableString.Invariant(
                $"  <text x=\"{idX:F1}\" y=\"{iy:F1}\" font-family=\"Microsoft YaHei UI, Segoe UI\" font-size=\"15\" fill=\"{accentHex}\">{Esc(string.Join("  ·  ", sub))}</text>"));
            iy += 24;
        }

        if (!string.IsNullOrWhiteSpace(character.Quote))
        {
            var qLines = WrapTextForSvg($"「{character.Quote}」", 34);
            double qh = qLines.Count * 21 + 14;
            sb.AppendLine(FormattableString.Invariant(
                $"  <rect x=\"{idX:F1}\" y=\"{iy - 10:F1}\" width=\"{idW:F1}\" height=\"{qh:F1}\" fill=\"{accentHex}\" fill-opacity=\"0.10\"/>"));
            sb.AppendLine(FormattableString.Invariant(
                $"  <rect x=\"{idX:F1}\" y=\"{iy - 10:F1}\" width=\"3\" height=\"{qh:F1}\" fill=\"{accentHex}\"/>"));
            double qy = iy + 9;
            foreach (var ql in qLines)
            {
                sb.AppendLine(FormattableString.Invariant(
                    $"  <text x=\"{idX + 12:F1}\" y=\"{qy:F1}\" font-family=\"STZhongsong, SimSun\" font-size=\"14.5\" fill=\"#EFF3FF\">{Esc(ql)}</text>"));
                qy += 21;
            }
            iy += qh + 8;
        }

        // Meta chips flow
        double cx = idX;
        double cy = iy;
        foreach (var (lbl, val) in metaItems)
        {
            string full = $"{lbl}：{val}";
            double cw = EstimateTextWidth(full, 12) + 22;
            if (cx + cw > idX + idW && cx > idX) { cx = idX; cy += 32; }
            sb.AppendLine(FormattableString.Invariant(
                $"  <rect x=\"{cx:F1}\" y=\"{cy - 14:F1}\" width=\"{cw:F1}\" height=\"25\" rx=\"7\" ry=\"7\" fill=\"#16213E\" stroke=\"#2A3A62\" stroke-width=\"1\"/>"));
            sb.AppendLine(FormattableString.Invariant(
                $"  <text x=\"{cx + 10:F1}\" y=\"{cy + 3:F1}\" font-family=\"Microsoft YaHei UI\" font-size=\"12\" fill=\"#7382A8\">{Esc(lbl)}：<tspan fill=\"#EFF3FF\" font-weight=\"bold\">{Esc(val)}</tspan></text>"));
            cx += cw + 8;
        }

        if (character.Tags.Count > 0)
        {
            cx = idX;
            cy += 34;
            foreach (var tag in character.Tags)
            {
                string t = $"#{tag}";
                double tw = EstimateTextWidth(t, 11.5) + 20;
                if (cx + tw > idX + idW && cx > idX) { cx = idX; cy += 28; }
                sb.AppendLine(FormattableString.Invariant(
                    $"  <rect x=\"{cx:F1}\" y=\"{cy - 13:F1}\" width=\"{tw:F1}\" height=\"22\" rx=\"11\" ry=\"11\" fill=\"{accentHex}\" fill-opacity=\"0.16\" stroke=\"{accentHex}\" stroke-opacity=\"0.5\" stroke-width=\"1\"/>"));
                sb.AppendLine(FormattableString.Invariant(
                    $"  <text x=\"{cx + 10:F1}\" y=\"{cy + 2:F1}\" font-family=\"Microsoft YaHei UI\" font-size=\"11.5\" fill=\"{accentHex}\">{Esc(t)}</text>"));
                cx += tw + 7;
            }
        }

        // Sections
        double sy = headerY + headerH + 22;
        foreach (var (title, lines, boxH) in wrappedSections)
        {
            sb.AppendLine(FormattableString.Invariant(
                $"  <rect x=\"{contentLeft:F1}\" y=\"{sy:F1}\" width=\"{contentW:F1}\" height=\"{boxH:F1}\" rx=\"10\" ry=\"10\" fill=\"#121B32\" stroke=\"#243154\" stroke-width=\"1\"/>"));
            sb.AppendLine(FormattableString.Invariant(
                $"  <text x=\"{contentLeft + 16:F1}\" y=\"{sy + 24:F1}\" font-family=\"Microsoft YaHei UI\" font-size=\"12.5\" font-weight=\"bold\" fill=\"{accentHex}\">✦ {Esc(title)}</text>"));
            double ly = sy + 48;
            foreach (var line in lines)
            {
                sb.AppendLine(FormattableString.Invariant(
                    $"  <text x=\"{contentLeft + 16:F1}\" y=\"{ly:F1}\" font-family=\"Microsoft YaHei UI\" font-size=\"13\" fill=\"#EFF3FF\">{Esc(line)}</text>"));
                ly += 22;
            }
            sy += boxH + 12;
        }

        sb.AppendLine("</svg>");
        File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(false));
    }

    // ==================== TRUE VECTOR SVG RELATIONSHIP GRAPH / HIERARCHY TREE EXPORT ====================
    public static void ExportGraphSvg(
        string worldName,
        string chartTitle,
        Rect bounds,
        IReadOnlyList<GraphExportNode> nodes,
        IReadOnlyList<GraphExportEdge> edges,
        string outputPath)
    {
        double pad = 70;
        double minX = bounds.X - pad;
        double minY = bounds.Y - pad - 36;
        double w = Math.Max(640, bounds.Width + pad * 2);
        double h = Math.Max(420, bounds.Height + pad * 2 + 36);

        var sb = new StringBuilder(65536);
        sb.AppendLine("<?xml version=\"1.0\" encoding=\"UTF-8\"?>");
        sb.AppendLine(FormattableString.Invariant(
            $"<svg xmlns=\"http://www.w3.org/2000/svg\" viewBox=\"{minX:F1} {minY:F1} {w:F1} {h:F1}\" width=\"{w:F0}\" height=\"{h:F0}\">"));

        sb.AppendLine("  <defs>");
        sb.AppendLine("    <radialGradient id=\"cosmosBg\" cx=\"50%\" cy=\"45%\" r=\"70%\">");
        sb.AppendLine("      <stop offset=\"0%\" stop-color=\"#131C38\"/>");
        sb.AppendLine("      <stop offset=\"100%\" stop-color=\"#080D1B\"/>");
        sb.AppendLine("    </radialGradient>");

        int clipIdx = 0;
        var avatarClipIds = new Dictionary<string, (string ClipId, string DataUri)>();
        foreach (var n in nodes)
        {
            if (n.IsCardBox || string.IsNullOrWhiteSpace(n.AvatarFile)) continue;
            var uri = TryBuildEmbeddedImageDataUri(n.AvatarFile);
            if (uri is null) continue;
            string cid = $"avClip_{++clipIdx}";
            sb.AppendLine(FormattableString.Invariant(
                $"    <clipPath id=\"{cid}\"><circle cx=\"{n.X:F1}\" cy=\"{n.Y:F1}\" r=\"30\"/></clipPath>"));
            avatarClipIds[n.Key] = (cid, uri);
        }
        sb.AppendLine("  </defs>");

        // Cosmic background
        sb.AppendLine(FormattableString.Invariant($"  <rect x=\"{minX:F1}\" y=\"{minY:F1}\" width=\"{w:F1}\" height=\"{h:F1}\" fill=\"url(#cosmosBg)\"/>"));
        sb.AppendLine(FormattableString.Invariant(
            $"  <text x=\"{minX + 26:F1}\" y=\"{minY + 32:F1}\" font-family=\"STZhongsong, SimSun, Microsoft YaHei UI\" font-size=\"17\" font-weight=\"bold\" fill=\"#F0D28C\">✦ {Esc(worldName)} · {Esc(chartTitle)}</text>"));
        sb.AppendLine(FormattableString.Invariant(
            $"  <text x=\"{minX + w - 26:F1}\" y=\"{minY + 30:F1}\" text-anchor=\"end\" font-family=\"Microsoft YaHei UI\" font-size=\"12\" fill=\"#69789E\">星图 · AstralAtlas（真矢量导出）</text>"));

        // Edges
        foreach (var e in edges)
        {
            string d = e.IsQuadratic
                ? FormattableString.Invariant($"M {e.Start.X:F1},{e.Start.Y:F1} Q {e.Control1.X:F1},{e.Control1.Y:F1} {e.End.X:F1},{e.End.Y:F1}")
                : FormattableString.Invariant($"M {e.Start.X:F1},{e.Start.Y:F1} C {e.Control1.X:F1},{e.Control1.Y:F1} {e.Control2.X:F1},{e.Control2.Y:F1} {e.End.X:F1},{e.End.Y:F1}");
            string dash = e.IsDashed ? " stroke-dasharray=\"6,4\"" : "";
            sb.AppendLine($"  <path d=\"{d}\" fill=\"none\" stroke=\"{e.ColorHex}\" stroke-opacity=\"0.78\" stroke-width=\"2.0\" stroke-linecap=\"round\"{dash}/>");

            if (e.ShowArrow)
            {
                AppendSvgArrow(sb, e.IsQuadratic ? e.Control1 : e.Control2, e.End, e.ColorHex);
                if (e.IsBidirectional)
                    AppendSvgArrow(sb, e.Control1, e.Start, e.ColorHex);
            }

            if (!string.IsNullOrWhiteSpace(e.Label))
            {
                double lw = EstimateTextWidth(e.Label, 11.5) + 18;
                sb.AppendLine(FormattableString.Invariant(
                    $"  <rect x=\"{e.LabelPos.X - lw * 0.5:F1}\" y=\"{e.LabelPos.Y - 11:F1}\" width=\"{lw:F1}\" height=\"22\" rx=\"10\" ry=\"10\" fill=\"#0B1122\" fill-opacity=\"0.92\" stroke=\"{e.ColorHex}\" stroke-opacity=\"0.75\" stroke-width=\"1.1\"/>"));
                sb.AppendLine(FormattableString.Invariant(
                    $"  <text x=\"{e.LabelPos.X:F1}\" y=\"{e.LabelPos.Y + 4:F1}\" text-anchor=\"middle\" font-family=\"Microsoft YaHei UI\" font-size=\"11.5\" font-weight=\"bold\" fill=\"{e.ColorHex}\">{Esc(e.Label)}</text>"));
            }
        }

        // Nodes
        foreach (var n in nodes)
        {
            if (n.IsCardBox)
            {
                double bx = n.X - n.BoxHalfWidth;
                double by = n.Y - n.BoxHalfHeight;
                sb.AppendLine(FormattableString.Invariant(
                    $"  <rect x=\"{bx:F1}\" y=\"{by:F1}\" width=\"{n.BoxHalfWidth * 2:F1}\" height=\"{n.BoxHalfHeight * 2:F1}\" rx=\"12\" ry=\"12\" fill=\"#141E3A\" stroke=\"{n.ColorHex}\" stroke-width=\"1.8\"/>"));
                sb.AppendLine(FormattableString.Invariant(
                    $"  <text x=\"{n.X:F1}\" y=\"{n.Y + (string.IsNullOrWhiteSpace(n.SubLabel) ? 5 : -2):F1}\" text-anchor=\"middle\" font-family=\"STZhongsong, Microsoft YaHei UI\" font-size=\"14\" font-weight=\"bold\" fill=\"#EFF3FF\">{Esc(n.Label)}</text>"));
                if (!string.IsNullOrWhiteSpace(n.SubLabel))
                {
                    sb.AppendLine(FormattableString.Invariant(
                        $"  <text x=\"{n.X:F1}\" y=\"{n.Y + 14:F1}\" text-anchor=\"middle\" font-family=\"Microsoft YaHei UI\" font-size=\"10.5\" fill=\"{n.ColorHex}\">{Esc(n.SubLabel)}</text>"));
                }
            }
            else
            {
                // Soft outer aura
                sb.AppendLine(FormattableString.Invariant(
                    $"  <circle cx=\"{n.X:F1}\" cy=\"{n.Y:F1}\" r=\"42\" fill=\"{n.ColorHex}\" fill-opacity=\"0.14\"/>"));
                sb.AppendLine(FormattableString.Invariant(
                    $"  <circle cx=\"{n.X:F1}\" cy=\"{n.Y:F1}\" r=\"31\" fill=\"#101932\" stroke=\"{n.ColorHex}\" stroke-width=\"2.4\"/>"));

                if (avatarClipIds.TryGetValue(n.Key, out var av))
                {
                    sb.AppendLine(FormattableString.Invariant(
                        $"  <image href=\"{av.DataUri}\" x=\"{n.X - 30:F1}\" y=\"{n.Y - 30:F1}\" width=\"60\" height=\"60\" preserveAspectRatio=\"xMidYMid slice\" clip-path=\"url(#{av.ClipId})\"/>"));
                    sb.AppendLine(FormattableString.Invariant(
                        $"  <circle cx=\"{n.X:F1}\" cy=\"{n.Y:F1}\" r=\"31\" fill=\"none\" stroke=\"{n.ColorHex}\" stroke-width=\"2.4\"/>"));
                }
                else
                {
                    string init = string.IsNullOrWhiteSpace(n.Label) ? "✦" : n.Label[..1];
                    sb.AppendLine(FormattableString.Invariant(
                        $"  <text x=\"{n.X:F1}\" y=\"{n.Y + 9:F1}\" text-anchor=\"middle\" font-family=\"STZhongsong, SimSun\" font-size=\"24\" font-weight=\"bold\" fill=\"{n.ColorHex}\">{Esc(init)}</text>"));
                }

                // Name pill below node
                double nw = Math.Max(56, EstimateTextWidth(n.Label, 12.5) + 18);
                double ny = n.Y + 46;
                sb.AppendLine(FormattableString.Invariant(
                    $"  <rect x=\"{n.X - nw * 0.5:F1}\" y=\"{ny - 12:F1}\" width=\"{nw:F1}\" height=\"22\" rx=\"8\" ry=\"8\" fill=\"#0D152B\" fill-opacity=\"0.92\" stroke=\"{n.ColorHex}\" stroke-opacity=\"0.45\" stroke-width=\"1\"/>"));
                sb.AppendLine(FormattableString.Invariant(
                    $"  <text x=\"{n.X:F1}\" y=\"{ny + 3.5:F1}\" text-anchor=\"middle\" font-family=\"Microsoft YaHei UI\" font-size=\"12.5\" font-weight=\"bold\" fill=\"#EFF3FF\">{Esc(n.Label)}</text>"));

                if (!string.IsNullOrWhiteSpace(n.SubLabel))
                {
                    sb.AppendLine(FormattableString.Invariant(
                        $"  <text x=\"{n.X:F1}\" y=\"{ny + 22:F1}\" text-anchor=\"middle\" font-family=\"Microsoft YaHei UI\" font-size=\"10.5\" fill=\"#A3B1D6\">{Esc(n.SubLabel)}</text>"));
                }
            }
        }

        sb.AppendLine("</svg>");
        File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(false));
    }

    private static void AppendSvgArrow(StringBuilder sb, Point from, Point tip, string colorHex)
    {
        double dx = tip.X - from.X;
        double dy = tip.Y - from.Y;
        double len = Math.Max(1.0, Math.Sqrt(dx * dx + dy * dy));
        double ux = dx / len, uy = dy / len;
        double px = -uy, py = ux;
        const double aLen = 10.0, aHalf = 4.6;
        var l = new Point(tip.X - ux * aLen + px * aHalf, tip.Y - uy * aLen + py * aHalf);
        var r = new Point(tip.X - ux * aLen - px * aHalf, tip.Y - uy * aLen - py * aHalf);
        sb.AppendLine(FormattableString.Invariant(
            $"  <polygon points=\"{tip.X:F1},{tip.Y:F1} {l.X:F1},{l.Y:F1} {r.X:F1},{r.Y:F1}\" fill=\"{colorHex}\"/>"));
    }

    // ==================== TILED ULTRA-HD PNG RENDERING (4x / 6x / 8x, NO GPU LIMIT) ====================
    public static void RenderElementToTiledPng(FrameworkElement element, string outputPath, double scale = 4.0)
    {
        scale = Math.Clamp(scale, 2.0, 8.0);
        element.Measure(new Size(element.Width > 0 ? element.Width : 960, double.PositiveInfinity));
        var desired = element.DesiredSize;
        element.Arrange(new Rect(new Point(0, 0), desired));
        element.UpdateLayout();

        RenderVisualBoundsToTiledPng(element, new Rect(0, 0, desired.Width, desired.Height), Colors.Transparent, outputPath, scale);
    }

    public static void ExportVisualToTiledPng(
        Visual targetVisual, Rect logicalBounds, Color backdropColor, string outputPath, double scale = 4.0)
    {
        scale = Math.Clamp(scale, 2.0, 8.0);
        RenderVisualBoundsToTiledPng(targetVisual, logicalBounds, backdropColor, outputPath, scale);
    }

    private static void RenderVisualBoundsToTiledPng(
        Visual targetVisual, Rect bounds, Color backdropColor, string outputPath, double scale)
    {
        double logicalW = Math.Max(1.0, bounds.Width);
        double logicalH = Math.Max(1.0, bounds.Height);
        int totalW = Math.Max(1, (int)Math.Ceiling(logicalW * scale));
        int totalH = Math.Max(1, (int)Math.Ceiling(logicalH * scale));
        int dpi = (int)Math.Round(96.0 * scale);

        // Guard extreme heights so we never allocate > 500MB raw bitmap
        const long maxPixels = 120_000_000;
        if ((long)totalW * totalH > maxPixels)
        {
            double shrink = Math.Sqrt((double)maxPixels / ((long)totalW * totalH));
            scale *= shrink;
            totalW = Math.Max(1, (int)Math.Ceiling(logicalW * scale));
            totalH = Math.Max(1, (int)Math.Ceiling(logicalH * scale));
            dpi = (int)Math.Round(96.0 * scale);
        }

        var fullBmp = new WriteableBitmap(totalW, totalH, dpi, dpi, PixelFormats.Pbgra32, null);
        var bgBrush = backdropColor.A > 0 ? new SolidColorBrush(backdropColor) : null;
        bgBrush?.Freeze();

        var visualBrush = new VisualBrush(targetVisual)
        {
            Stretch = Stretch.None,
            AlignmentX = AlignmentX.Left,
            AlignmentY = AlignmentY.Top,
            ViewboxUnits = BrushMappingMode.Absolute,
            Viewbox = bounds
        };

        const int maxTile = 2048;
        for (int ty = 0; ty < totalH; ty += maxTile)
        {
            int tileH = Math.Min(maxTile, totalH - ty);
            for (int tx = 0; tx < totalW; tx += maxTile)
            {
                int tileW = Math.Min(maxTile, totalW - tx);

                var dv = new DrawingVisual();
                using (var dc = dv.RenderOpen())
                {
                    if (bgBrush is not null)
                        dc.DrawRectangle(bgBrush, null, new Rect(0, 0, tileW, tileH));

                    dc.PushTransform(new TranslateTransform(-tx, -ty));
                    dc.PushTransform(new ScaleTransform(scale, scale));
                    dc.DrawRectangle(visualBrush, null, new Rect(0, 0, logicalW, logicalH));
                    dc.Pop();
                    dc.Pop();
                }

                var rtb = new RenderTargetBitmap(tileW, tileH, 96, 96, PixelFormats.Pbgra32);
                rtb.Render(dv);

                var buf = new byte[tileW * tileH * 4];
                rtb.CopyPixels(buf, tileW * 4, 0);
                fullBmp.WritePixels(new Int32Rect(tx, ty, tileW, tileH), buf, tileW * 4, 0);
            }
        }

        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(fullBmp));
        using var fs = File.Create(outputPath);
        encoder.Save(fs);
    }

    // ==================== HELPERS ====================
    private static List<(string Label, string Value)> CollectMetaItems(CharacterProfile character)
    {
        var list = new List<(string Label, string Value)>();
        void AddIf(string lbl, string? val)
        {
            if (!string.IsNullOrWhiteSpace(val)) list.Add((lbl, val));
        }
        AddIf(Loc.Tr("性别"), character.Gender);
        AddIf(Loc.Tr("年龄"), character.Age);
        AddIf(Loc.Tr("种族 / 身份"), character.Race);
        AddIf(Loc.Tr("所属势力"), character.Faction);
        AddIf(Loc.Tr("生日 / 星象"), character.Birthday);
        foreach (var cf in character.CustomFields.Take(5))
        {
            if (!string.IsNullOrWhiteSpace(cf.Label) && !string.IsNullOrWhiteSpace(cf.Value))
                list.Add((cf.Label, cf.Value));
        }
        return list;
    }

    private static List<(string Title, string Content)> CollectSections(WorldProject world, CharacterProfile character)
    {
        var list = new List<(string, string)>();
        void AddIf(string t, string? c) { if (!string.IsNullOrWhiteSpace(c)) list.Add((t, c)); }

        AddIf(Loc.Tr("外貌特征"), character.Appearance);
        AddIf(Loc.Tr("性格解析"), character.Personality);
        AddIf(Loc.Tr("能力与特长"), character.Abilities);

        var loreMap = world.LoreEntries.ToDictionary(l => l.Id, l => l.Title);
        var skillNames = character.LinkedSkills
            .Select(s => loreMap.TryGetValue(s.LoreId, out var t) ? (string.IsNullOrWhiteSpace(s.CustomNote) ? t : $"{t}（{s.CustomNote}）") : null)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
        if (skillNames.Count > 0) AddIf(Loc.Tr("掌握技能卡"), string.Join("  ·  ", skillNames!));

        var itemNames = character.LinkedItems
            .Select(i => loreMap.TryGetValue(i.LoreId, out var t) ? (string.IsNullOrWhiteSpace(i.CustomNote) ? t : $"{t}（{i.CustomNote}）") : null)
            .Where(x => !string.IsNullOrWhiteSpace(x))
            .ToList();
        if (itemNames.Count > 0) AddIf(Loc.Tr("持有道具卡"), string.Join("  ·  ", itemNames!));

        AddIf(Loc.Tr("背景故事"), character.Background);
        return list;
    }

    private static string? TryBuildEmbeddedImageDataUri(string? relativeOrAbs)
    {
        if (string.IsNullOrWhiteSpace(relativeOrAbs)) return null;
        string? full = System.IO.Path.IsPathRooted(relativeOrAbs)
            ? relativeOrAbs
            : ImagePathResolver.ResolveAbsolutePath?.Invoke(relativeOrAbs);
        if (string.IsNullOrWhiteSpace(full) || !File.Exists(full)) return null;

        try
        {
            var bytes = File.ReadAllBytes(full);
            string ext = System.IO.Path.GetExtension(full).ToLowerInvariant();
            string mime = ext is ".jpg" or ".jpeg" ? "image/jpeg" : (ext == ".webp" ? "image/webp" : "image/png");
            return $"data:{mime};base64,{Convert.ToBase64String(bytes)}";
        }
        catch
        {
            return null;
        }
    }

    private static List<string> WrapTextForSvg(string text, double maxUnitsPerLine)
    {
        var result = new List<string>();
        foreach (var rawLine in text.Replace("\r\n", "\n").Split('\n'))
        {
            if (string.IsNullOrEmpty(rawLine)) { result.Add(""); continue; }
            var cur = new StringBuilder();
            double units = 0;
            foreach (char ch in rawLine)
            {
                double w = ch > 127 ? 1.0 : 0.54;
                if (units + w > maxUnitsPerLine && cur.Length > 0)
                {
                    result.Add(cur.ToString());
                    cur.Clear();
                    units = 0;
                }
                cur.Append(ch);
                units += w;
            }
            if (cur.Length > 0) result.Add(cur.ToString());
        }
        return result;
    }

    private static double EstimateTextWidth(string text, double fontSize)
    {
        double sum = 0;
        foreach (char c in text) sum += c > 127 ? fontSize : fontSize * 0.56;
        return sum;
    }

    private static string Esc(string s)
        => s.Replace("&", "&amp;").Replace("<", "&lt;").Replace(">", "&gt;").Replace("\"", "&quot;");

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
