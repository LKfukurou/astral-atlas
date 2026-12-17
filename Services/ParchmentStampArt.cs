using System.Globalization;
using System.Windows;
using StarAtlas.Models;

namespace StarAtlas.Services;

/// <summary>
/// Unified vector drawing abstraction implemented by both the WPF DrawingContext renderer
/// (for live canvas + 4x/6x/8x tiled PNG) and the pure SVG exporter (for infinite zoom).
/// </summary>
public interface IMapVectorRenderer
{
    void PushTransform(double tx, double ty, double scaleX = 1.0, double scaleY = 1.0, double rotationDeg = 0.0);
    void PopTransform();
    void PushClipRect(double x, double y, double width, double height);
    void PushClipPolygons(IReadOnlyList<List<Point>> polygons);
    void PopClip();

    void DrawRect(double x, double y, double width, double height,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0);

    void DrawEllipse(double cx, double cy, double rx, double ry,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0);

    void DrawLine(double x1, double y1, double x2, double y2,
        string strokeHex, double strokeWidth, double opacity = 1.0, double[]? dashArray = null);

    void DrawPolyline(IReadOnlyList<Point> points, bool closed,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0,
        double[]? dashArray = null);

    void DrawSvgPath(string pathData,
        string? fillHex, double fillOpacity,
        string? strokeHex, double strokeWidth, double strokeOpacity = 1.0,
        double[]? dashArray = null);

    void DrawText(string text, double x, double y,
        string fontFamily, double fontSize, bool isBold, bool isItalic,
        double letterSpacing, string fillHex, double opacity,
        string? haloHex, double haloWidth, double rotationDeg);

    void DrawSprite(string spriteKey, double x, double y, double width, double height, double opacity = 1.0);
}

public sealed record StampCatalogEntry(
    string Kind,
    string DisplayName,
    string Category,
    int VariantCount,
    double DefaultScale,
    double HitRadius,
    bool IsBrushable);

/// <summary>
/// Hand-inked medieval parchment cartography vector artwork (multi-stroke ridges,
/// cross-hatching shadows, parchment occlusion backplates, compass rose, scroll cartouche,
/// antique tick-marked border frame). All coordinates are true mathematical vectors.
/// </summary>
public static class ParchmentStampArt
{
    public static IReadOnlyList<StampCatalogEntry> Catalog { get; } =
    [
        // Terrain brushable stamps (calibrated 4-tier reference-map scale pyramid!)
        new("mountain_solo",     "独立主峰",   "山脉", 3, 1.00, 44, true),
        new("mountain_side",     "山脉侧峰",   "山脉", 2, 1.00, 36, true),
        new("mountain_foot",     "山麓低丘",   "山脉", 1, 1.00, 28, true),
        new("mountain_peak",     "峻峰山峦",   "山脉", 3, 1.00, 42, true),
        new("mountain_range",    "连绵主峰",   "山脉", 3, 1.00, 52, true),
        new("hill_cluster",      "丘陵缓坡",   "山脉", 2, 1.00, 28, true),
        new("deciduous_single",  "单棵阔叶树", "森林", 3, 1.00, 10, true),
        new("deciduous_mini",    "阔叶微簇",   "森林", 2, 1.00, 14, true),
        new("deciduous_bush",    "林缘树灌",   "森林", 1, 1.00, 11, true),
        new("pine_single",       "单棵针叶松", "森林", 3, 1.00, 10, true),
        new("pine_mini",         "松林微簇",   "森林", 3, 1.00, 14, true),
        new("pine_cluster",      "密针松林团", "森林", 3, 1.00, 22, true),
        new("deciduous_cluster", "茂密阔叶团", "森林", 3, 1.00, 22, true),
        new("dead_forest",       "枯萎鬼林",   "森林", 1, 1.00, 22, true),
        new("palm_grove",        "热带椰林",   "森林", 1, 1.00, 22, true),
        new("meadow_grass",      "草原草丛",   "森林", 1, 1.00, 20, true),
        new("marsh_tuft",        "湿地沼泽",   "森林", 1, 1.00, 22, true),

        // Exotic biomes & landforms
        new("volcano",           "活火山",     "地貌", 1, 1.00, 44, false),
        new("glacier_peaks",     "雪山冰川",   "地貌", 1, 1.00, 46, false),
        new("desert_dunes",      "大漠沙丘",   "地貌", 1, 1.00, 38, true),
        new("desert_oasis",      "沙漠绿洲",   "地貌", 1, 1.00, 28, false),
        new("canyon_mesa",       "红岩大峡谷", "地貌", 1, 1.00, 38, false),
        new("waterfall_cliff",   "悬崖瀑布",   "地貌", 1, 1.00, 36, false),

        // Medieval settlements & landmarks
        new("castle_citadel",    "王城巨堡",   "城邦", 2, 1.00, 36, false),
        new("walled_city",       "城邦要塞",   "城邦", 2, 1.00, 32, false),
        new("village",           "中世纪村落", "城邦", 2, 1.00, 24, false),
        new("port_harbor",       "海港码头",   "城邦", 1, 1.00, 30, false),
        new("windmill_farm",     "风车农庄",   "城邦", 1, 1.00, 24, false),
        new("war_camp",          "军营帐篷",   "城邦", 1, 1.00, 25, false),
        new("port_lighthouse",   "海岸哨塔",   "城邦", 1, 1.00, 22, false),
        new("watchtower",        "边疆哨塔",   "城邦", 1, 1.00, 22, false),
        new("stone_bridge",      "古石拱桥",   "城邦", 1, 1.00, 22, false),
        new("ruins",             "古代遗迹",   "城邦", 1, 1.00, 24, false),

        // Fantasy arcane & sacred landmarks
        new("wizard_tower",      "法师高塔",   "奇幻", 1, 1.00, 28, false),
        new("cathedral_abbey",   "圣堂大教堂", "奇幻", 1, 1.00, 36, false),
        new("stone_circle",      "巨石阵祭坛", "奇幻", 1, 1.00, 28, false),
        new("world_tree",        "古神巨树",   "奇幻", 1, 1.00, 36, false),
        new("crystal_spire",     "晶簇奇观",   "奇幻", 1, 1.00, 30, false),
        new("mine_entrance",     "矮人地门",   "奇幻", 1, 1.00, 30, false),

        // Maritime & ornaments
        new("sailing_ship",      "古典帆船",   "海域", 2, 1.00, 32, false),
        new("longship",          "维京长船",   "海域", 1, 1.00, 30, false),
        new("sea_serpent",       "古典海怪",   "海域", 1, 1.00, 36, false),
        new("kraken",            "深海巨妖",   "海域", 1, 1.00, 34, false),
        new("whale",             "古典鲸兽",   "海域", 1, 1.00, 34, false),
        new("sea_waves",         "手绘海浪纹", "海域", 1, 1.00, 28, true),
    ];

    public static StampCatalogEntry GetInfo(string kind)
        => Catalog.FirstOrDefault(c => c.Kind == kind) ?? Catalog[0];

    public static void DrawStamp(IMapVectorRenderer r, MapStampItem item, MapStylePack style)
    {
        double sx = item.FlipX ? -item.Scale : item.Scale;
        double sy = item.Scale;
        r.PushTransform(item.X, item.Y, sx, sy, item.Rotation);

        var meta = ParchmentStampSprites.ResolveSprite(item.Kind, item.Variant);
        var bmp = ParchmentStampSprites.GetBitmap(meta.SpriteKey);
        if (bmp is not null && bmp.PixelWidth > 0 && bmp.PixelHeight > 0)
        {
            double w = meta.LogicalWidth;
            double h = w * ((double)bmp.PixelHeight / bmp.PixelWidth);
            double drawX = -w * 0.5;
            double drawY = -h * meta.AnchorYRatio;
            r.DrawSprite(meta.SpriteKey, drawX, drawY, w, h, 1.0);
        }
        else
        {
            DrawMountainPeak(r, item.Variant, style);
        }

        r.PopTransform();
    }

    /// <summary>
    /// Draws a crisp 16th-century hand-inked double-parapet stone arch bridge oriented cleanly along the exact
    /// road crossing direction (0°–360°) and sized to match the exact river width, eliminating crooked bridge stickers.
    /// </summary>
    public static void DrawAdaptiveStoneBridge(IMapVectorRenderer r, MapBridgeItem bridge, MapStylePack style)
    {
        double halfSpan = Math.Clamp(bridge.SpanWidth * 0.5, 8.0, 22.0);
        double halfRoad = Math.Clamp(halfSpan * 0.34, 3.0, 5.2);
        double archLift = Math.Clamp(halfSpan * 0.20, 1.8, 3.6);

        r.PushTransform(bridge.X, bridge.Y, 1.0, 1.0, bridge.RoadAngleDeg);

        // 1. Subtle water shadow beneath the stone arch
        r.DrawEllipse(0, halfRoad * 0.55, halfSpan * 0.72, halfRoad * 0.75, style.CoastShadowHex, 0.32, null, 0);

        // 2. Arched warm-parchment stone bridge deck (spans cleanly from -halfSpan to +halfSpan along road X!)
        var upperParapet = new List<Point>(9);
        var lowerParapet = new List<Point>(9);
        var deckPoly = new List<Point>(18);
        const int segs = 8;
        for (int i = 0; i <= segs; i++)
        {
            double u = (double)i / segs; // 0..1
            double x = -halfSpan + u * (halfSpan * 2.0);
            double arch = Math.Sin(u * Math.PI) * archLift;
            // Subtle stone abutment flaring at both ends
            double flare = (u < 0.16 || u > 0.84) ? 1.1 : 0.0;
            upperParapet.Add(new Point(x, -halfRoad - arch - flare * 0.45));
            lowerParapet.Add(new Point(x, halfRoad - arch + flare * 0.45));
        }
        deckPoly.AddRange(upperParapet);
        for (int i = lowerParapet.Count - 1; i >= 0; i--)
            deckPoly.Add(lowerParapet[i]);

        r.DrawPolyline(deckPoly, true, "#E8D7B6", 0.98, null, 0);

        // 3. Delicate transverse stone-cobble masonry joints across the bridge deck
        for (int i = 1; i < segs; i++)
        {
            var a = upperParapet[i];
            var b = lowerParapet[i];
            r.DrawLine(a.X, a.Y + 0.8, b.X, b.Y - 0.8, style.InkSoftHex, 0.45, 0.42);
        }

        // 4. Lower arched masonry rim (gives authentic 2.5D hand-inked arch depth)
        var archUnder = new List<Point>(segs + 1);
        for (int i = 0; i <= segs; i++)
        {
            double u = (double)i / segs;
            double x = -halfSpan + u * (halfSpan * 2.0);
            double arch = Math.Sin(u * Math.PI) * (archLift + 1.4);
            archUnder.Add(new Point(x, halfRoad + 1.35 - arch * 0.72));
        }
        var lowerWall = new List<Point>(lowerParapet);
        for (int i = archUnder.Count - 1; i >= 0; i--) lowerWall.Add(archUnder[i]);
        r.DrawPolyline(lowerWall, true, "#CBB38A", 0.88, style.InkSecondaryHex, 0.58, 0.78);

        // 5. Crisp dark-sepia hand-inked double parapets + 4 tiny square stone corner pillars
        r.DrawPolyline(upperParapet, false, null, 0, style.InkPrimaryHex, 1.10, 0.94);
        r.DrawPolyline(lowerParapet, false, null, 0, style.InkPrimaryHex, 1.15, 0.94);

        double pSize = 1.6;
        r.DrawRect(upperParapet[0].X - pSize * 0.5, upperParapet[0].Y - pSize * 0.5, pSize, pSize, "#DFCCA8", 1.0, style.InkPrimaryHex, 0.75, 0.92);
        r.DrawRect(upperParapet[^1].X - pSize * 0.5, upperParapet[^1].Y - pSize * 0.5, pSize, pSize, "#DFCCA8", 1.0, style.InkPrimaryHex, 0.75, 0.92);
        r.DrawRect(lowerParapet[0].X - pSize * 0.5, lowerParapet[0].Y - pSize * 0.5, pSize, pSize, "#DFCCA8", 1.0, style.InkPrimaryHex, 0.75, 0.92);
        r.DrawRect(lowerParapet[^1].X - pSize * 0.5, lowerParapet[^1].Y - pSize * 0.5, pSize, pSize, "#DFCCA8", 1.0, style.InkPrimaryHex, 0.75, 0.92);

        r.PopTransform();
    }

    // ==================== MOUNTAINS (Concave sweeping hand-inked Tolkien ridges + cross-hatching) ====================
    private static void DrawSinglePeak(
        IMapVectorRenderer r, MapStylePack s,
        double cx, double baseY, double width, double height, double peakSkew, int hatchLines)
    {
        double halfW = width * 0.52;
        double lx = cx - halfW;
        double rx = cx + halfW;
        double px = cx + width * peakSkew;
        double py = baseY - height;

        // Sweeping concave mountain flanks (classic hand-drawn fantasy cartography silhouette!)
        double lcX = Lerp(lx, px, 0.56);
        double lcY = Lerp(baseY, py, 0.34);
        double rcX = Lerp(rx, px, 0.54);
        double rcY = Lerp(baseY, py, 0.32);

        // 1. Opaque parchment silhouette backplate
        string backPath = FormattableString.Invariant(
            $"M {lx:F1},{baseY:F1} Q {lcX:F1},{lcY:F1} {px:F1},{py:F1} Q {rcX:F1},{rcY:F1} {rx:F1},{baseY:F1} Q {cx:F1},{baseY + height * 0.14:F1} {lx:F1},{baseY:F1} Z");
        r.DrawSvgPath(backPath, s.LandPaperHex, 0.97, null, 0);

        // 2. Organic sinuous central ridge spine descending from summit to valley floor
        double r1x = px - width * 0.05;
        double r1y = py + height * 0.30;
        double r2x = px + width * 0.04;
        double r2y = py + height * 0.62;
        double r3x = cx - width * 0.03;
        double r3y = baseY + height * 0.06;

        // 3. Soft sepia shaded eastern slope wash
        string shadePath = FormattableString.Invariant(
            $"M {px:F1},{py:F1} L {r1x:F1},{r1y:F1} L {r2x:F1},{r2y:F1} L {r3x:F1},{r3y:F1} Q {cx + halfW * 0.55:F1},{baseY + height * 0.06:F1} {rx:F1},{baseY:F1} Q {rcX:F1},{rcY:F1} {px:F1},{py:F1} Z");
        r.DrawSvgPath(shadePath, s.CoastShadowHex, 0.38, null, 0);

        // 4. Dense hand-inked curved diagonal hatching on shadowed eastern slope
        for (int i = 1; i <= hatchLines; i++)
        {
            double t = i / (double)(hatchLines + 1);
            double sx, sy;
            if (t < 0.30)
            {
                double u = t / 0.30;
                sx = Lerp(px, r1x, u);
                sy = Lerp(py, r1y, u);
            }
            else if (t < 0.62)
            {
                double u = (t - 0.30) / 0.32;
                sx = Lerp(r1x, r2x, u);
                sy = Lerp(r1y, r2y, u);
            }
            else
            {
                double u = (t - 0.62) / 0.38;
                sx = Lerp(r2x, r3x, u);
                sy = Lerp(r2y, r3y, u);
            }

            double tRight = Math.Min(0.98, t + 0.12);
            double ex = QuadBezier(px, rcX, rx, tRight);
            double ey = QuadBezier(py, rcY, baseY, tRight);

            double pull = (i % 3 == 0) ? 0.94 : ((i % 2 == 0) ? 0.78 : 0.64);
            r.DrawLine(sx, sy, Lerp(sx, ex, pull), Lerp(sy, ey, pull),
                s.InkSecondaryHex, 0.76, 0.80);
        }

        // 5. Secondary western ridge buttress & sunlit contour strokes
        double spurX = Lerp(px, lx, 0.42);
        double spurY = Lerp(py, baseY, 0.46);
        r.DrawLine(r1x, r1y, spurX, spurY, s.InkSecondaryHex, 0.85, 0.64);
        r.DrawLine(spurX, spurY, Lerp(lx, cx, 0.28), baseY + 1.5, s.InkSoftHex, 0.72, 0.52);
        r.DrawLine(Lerp(px, lx, 0.24), Lerp(py, baseY, 0.30), Lerp(px, lx, 0.52), Lerp(py, baseY, 0.54), s.InkSoftHex, 0.65, 0.44);

        // 6. Crisp hand-inked concave outer contour & main ridge spine
        string outline = FormattableString.Invariant(
            $"M {lx:F1},{baseY:F1} Q {lcX:F1},{lcY:F1} {px:F1},{py:F1} Q {rcX:F1},{rcY:F1} {rx:F1},{baseY:F1}");
        r.DrawSvgPath(outline, null, 0, s.InkPrimaryHex, 1.52, 0.94);

        string ridge = FormattableString.Invariant(
            $"M {px:F1},{py:F1} L {r1x:F1},{r1y:F1} L {r2x:F1},{r2y:F1} L {r3x:F1},{r3y:F1}");
        r.DrawSvgPath(ridge, null, 0, s.InkPrimaryHex, 1.18, 0.90);

        // 7. Foothill ground contour strokes
        r.DrawLine(lx - 4, baseY + 1, lx + width * 0.22, baseY + 2.8, s.InkSoftHex, 0.75, 0.56);
        r.DrawLine(rx - width * 0.20, baseY + 2.2, rx + 4, baseY + 1, s.InkSoftHex, 0.75, 0.56);
    }

    private static void DrawMountainPeak(IMapVectorRenderer r, int variant, MapStylePack s)
    {
        switch (variant % 4)
        {
            case 0:
                DrawSinglePeak(r, s, -11, 5, 28, 22, -0.05, 6);
                DrawSinglePeak(r, s, 12, 7, 26, 20, 0.06, 5);
                DrawSinglePeak(r, s, 0, 9, 44, 38, -0.04, 10);
                break;
            case 1:
                DrawSinglePeak(r, s, 10, 4, 30, 26, 0.08, 7);
                DrawSinglePeak(r, s, -4, 9, 46, 36, 0.05, 10);
                break;
            case 2:
                DrawSinglePeak(r, s, -13, 6, 24, 19, -0.08, 5);
                DrawSinglePeak(r, s, 2, 8, 38, 42, -0.02, 11);
                break;
            default:
                DrawSinglePeak(r, s, -9, 6, 32, 28, -0.06, 7);
                DrawSinglePeak(r, s, 11, 9, 34, 27, 0.07, 7);
                break;
        }
    }

    private static void DrawMountainRange(IMapVectorRenderer r, int variant, MapStylePack s)
    {
        switch (variant % 3)
        {
            case 0:
                DrawSinglePeak(r, s, -28, 2, 32, 24, -0.06, 6);
                DrawSinglePeak(r, s, 26, 3, 30, 23, 0.07, 6);
                DrawSinglePeak(r, s, -9, 7, 42, 37, -0.03, 9);
                DrawSinglePeak(r, s, 13, 9, 38, 32, 0.05, 8);
                DrawSinglePeak(r, s, -22, 11, 24, 16, -0.04, 4);
                break;
            case 1:
                DrawSinglePeak(r, s, -22, 1, 36, 30, -0.05, 7);
                DrawSinglePeak(r, s, 18, 2, 38, 33, 0.04, 8);
                DrawSinglePeak(r, s, -2, 8, 48, 43, -0.02, 11);
                DrawSinglePeak(r, s, 27, 10, 24, 18, 0.06, 5);
                break;
            default:
                DrawSinglePeak(r, s, -30, 5, 28, 22, -0.07, 5);
                DrawSinglePeak(r, s, -8, 4, 40, 35, 0.03, 9);
                DrawSinglePeak(r, s, 16, 6, 44, 39, -0.04, 10);
                DrawSinglePeak(r, s, -18, 11, 26, 17, 0.02, 4);
                DrawSinglePeak(r, s, 6, 12, 28, 19, -0.03, 5);
                break;
        }
    }

    // ==================== HILLS ====================
    private static void DrawSingleHill(IMapVectorRenderer r, MapStylePack s, double cx, double by, double w, double h)
    {
        double hw = w * 0.5;
        string back = FormattableString.Invariant(
            $"M {cx - hw:F1},{by:F1} C {cx - hw * 0.65:F1},{by - h * 1.15:F1} {cx + hw * 0.65:F1},{by - h * 1.15:F1} {cx + hw:F1},{by:F1} Z");
        r.DrawSvgPath(back, s.LandPaperHex, 0.90, null, 0);

        string arc = FormattableString.Invariant(
            $"M {cx - hw:F1},{by:F1} C {cx - hw * 0.65:F1},{by - h * 1.15:F1} {cx + hw * 0.65:F1},{by - h * 1.15:F1} {cx + hw:F1},{by:F1}");
        r.DrawSvgPath(arc, null, 0, s.InkPrimaryHex, 1.25, 0.88);

        // Right-side hill hatching ticks
        for (int i = 0; i < 4; i++)
        {
            double x0 = cx + hw * (0.10 + i * 0.18);
            double y0 = by - h * (0.68 - i * 0.14);
            r.DrawLine(x0, y0, x0 + hw * 0.16, y0 + h * 0.30, s.InkSoftHex, 0.75, 0.65);
        }
    }

    private static void DrawHillCluster(IMapVectorRenderer r, int variant, MapStylePack s)
    {
        switch (variant % 3)
        {
            case 0:
                DrawSingleHill(r, s, -12, 1, 26, 11);
                DrawSingleHill(r, s, 11, 2, 24, 10);
                DrawSingleHill(r, s, 0, 8, 30, 12);
                break;
            case 1:
                DrawSingleHill(r, s, -8, 2, 30, 12);
                DrawSingleHill(r, s, 13, 6, 22, 9);
                break;
            default:
                DrawSingleHill(r, s, 6, 0, 26, 11);
                DrawSingleHill(r, s, -11, 6, 26, 10);
                DrawSingleHill(r, s, 12, 9, 20, 8);
                break;
        }
        // Small grass tufts
        r.DrawLine(-18, 9, -16, 6, s.InkSoftHex, 0.7, 0.6);
        r.DrawLine(-16, 9, -15, 6.5, s.InkSoftHex, 0.7, 0.6);
        r.DrawLine(17, 10, 19, 7, s.InkSoftHex, 0.7, 0.6);
    }

    // ==================== PINE FOREST CLUSTERS ====================
    private static void DrawSinglePine(IMapVectorRenderer r, MapStylePack s, double cx, double by, double h)
    {
        double w = h * 0.56;
        // Parchment backplate
        string back = FormattableString.Invariant(
            $"M {cx:F1},{by - h:F1} L {cx + w * 0.45:F1},{by - h * 0.52:F1} L {cx + w * 0.25:F1},{by - h * 0.52:F1} L {cx + w * 0.62:F1},{by - h * 0.18:F1} L {cx - w * 0.62:F1},{by - h * 0.18:F1} L {cx - w * 0.25:F1},{by - h * 0.52:F1} L {cx - w * 0.45:F1},{by - h * 0.52:F1} Z");
        r.DrawSvgPath(back, s.LandPaperHex, 0.94, s.InkPrimaryHex, 1.05, 0.90);

        // Shadowed right half of pine
        string shade = FormattableString.Invariant(
            $"M {cx:F1},{by - h:F1} L {cx + w * 0.45:F1},{by - h * 0.52:F1} L {cx + w * 0.25:F1},{by - h * 0.52:F1} L {cx + w * 0.62:F1},{by - h * 0.18:F1} L {cx:F1},{by - h * 0.18:F1} Z");
        r.DrawSvgPath(shade, s.CoastShadowHex, 0.42, null, 0);

        // Inner bough ink strokes
        r.DrawLine(cx, by - h * 0.85, cx + w * 0.24, by - h * 0.58, s.InkSecondaryHex, 0.75, 0.75);
        r.DrawLine(cx, by - h * 0.55, cx + w * 0.36, by - h * 0.24, s.InkSecondaryHex, 0.75, 0.75);

        // Trunk & tiny ground shadow
        r.DrawLine(cx, by - h * 0.18, cx, by + 1, s.InkPrimaryHex, 1.25, 0.92);
        r.DrawLine(cx - 2.5, by + 1, cx + 4.5, by + 1, s.InkSoftHex, 0.7, 0.55);
    }

    private static void DrawPineCluster(IMapVectorRenderer r, int variant, MapStylePack s)
    {
        switch (variant % 4)
        {
            case 0:
                DrawSinglePine(r, s, -9, 1, 17);
                DrawSinglePine(r, s, 8, 0, 18);
                DrawSinglePine(r, s, 0, 5, 21);
                DrawSinglePine(r, s, -12, 8, 15);
                DrawSinglePine(r, s, 11, 8, 16);
                break;
            case 1:
                DrawSinglePine(r, s, -6, 2, 19);
                DrawSinglePine(r, s, 7, 4, 17);
                DrawSinglePine(r, s, -1, 9, 16);
                break;
            case 2:
                DrawSinglePine(r, s, -11, 0, 16);
                DrawSinglePine(r, s, 1, -2, 20);
                DrawSinglePine(r, s, 12, 2, 16);
                DrawSinglePine(r, s, -6, 7, 18);
                DrawSinglePine(r, s, 7, 8, 17);
                DrawSinglePine(r, s, 0, 11, 15);
                break;
            default:
                DrawSinglePine(r, s, 0, 4, 20);
                DrawSinglePine(r, s, -9, 7, 15);
                DrawSinglePine(r, s, 9, 7, 14);
                break;
        }
    }

    // ==================== DECIDUOUS FOREST CLUSTERS (Tolkien scalloped canopies) ====================
    private static void DrawSingleDeciduous(IMapVectorRenderer r, MapStylePack s, double cx, double by, double rad)
    {
        double cy = by - rad * 1.18;
        // Scalloped hand-drawn leafy cloud path
        string crown = FormattableString.Invariant(
            $"M {cx - rad * 0.85:F1},{cy + rad * 0.35:F1} C {cx - rad * 1.15:F1},{cy - rad * 0.15:F1} {cx - rad * 0.72:F1},{cy - rad * 0.88:F1} {cx - rad * 0.22:F1},{cy - rad * 0.86:F1} C {cx + rad * 0.05:F1},{cy - rad * 1.15:F1} {cx + rad * 0.75:F1},{cy - rad * 0.92:F1} {cx + rad * 0.86:F1},{cy - rad * 0.34:F1} C {cx + rad * 1.12:F1},{cy + rad * 0.05:F1} {cx + rad * 0.82:F1},{cy + rad * 0.62:F1} {cx + rad * 0.32:F1},{cy + rad * 0.56:F1} C {cx - rad * 0.05:F1},{cy + rad * 0.70:F1} {cx - rad * 0.65:F1},{cy + rad * 0.65:F1} {cx - rad * 0.85:F1},{cy + rad * 0.35:F1} Z");

        r.DrawSvgPath(crown, s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.12, 0.90);

        // Soft shaded right crescent + inner ink leaf ticks
        r.DrawEllipse(cx + rad * 0.26, cy + rad * 0.08, rad * 0.46, rad * 0.42, s.CoastShadowHex, 0.36, null, 0);
        r.DrawLine(cx + rad * 0.18, cy - rad * 0.36, cx + rad * 0.56, cy - rad * 0.05, s.InkSecondaryHex, 0.72, 0.65);
        r.DrawLine(cx + rad * 0.14, cy + rad * 0.05, cx + rad * 0.60, cy + rad * 0.32, s.InkSecondaryHex, 0.72, 0.65);
        r.DrawLine(cx - rad * 0.25, cy - rad * 0.25, cx - rad * 0.05, cy - rad * 0.42, s.InkSoftHex, 0.65, 0.52);

        // Trunk + ground tick
        r.DrawLine(cx, cy + rad * 0.56, cx, by + 1, s.InkPrimaryHex, 1.35, 0.92);
        r.DrawLine(cx - 2.5, by + 1, cx + 4.5, by + 1, s.InkSoftHex, 0.7, 0.55);
    }

    private static void DrawDeciduousCluster(IMapVectorRenderer r, int variant, MapStylePack s)
    {
        switch (variant % 4)
        {
            case 0:
                DrawSingleDeciduous(r, s, -10, 1, 8.2);
                DrawSingleDeciduous(r, s, 9, 1, 8.5);
                DrawSingleDeciduous(r, s, 0, 6, 9.6);
                DrawSingleDeciduous(r, s, -11, 9, 7.2);
                DrawSingleDeciduous(r, s, 11, 9, 7.4);
                break;
            case 1:
                DrawSingleDeciduous(r, s, -7, 2, 9.0);
                DrawSingleDeciduous(r, s, 8, 3, 8.4);
                DrawSingleDeciduous(r, s, 0, 9, 8.8);
                break;
            case 2:
                DrawSingleDeciduous(r, s, -12, 0, 7.6);
                DrawSingleDeciduous(r, s, 0, -1, 9.2);
                DrawSingleDeciduous(r, s, 12, 1, 7.8);
                DrawSingleDeciduous(r, s, -6, 7, 8.4);
                DrawSingleDeciduous(r, s, 7, 8, 8.0);
                break;
            default:
                DrawSingleDeciduous(r, s, 0, 5, 10.5);
                DrawSingleDeciduous(r, s, -10, 8, 6.8);
                DrawSingleDeciduous(r, s, 10, 8, 6.6);
                break;
        }
    }

    // ==================== MARSH / GRASS ====================
    private static void DrawMarshTuft(IMapVectorRenderer r, int variant, MapStylePack s)
    {
        // Wavy water lines
        r.DrawLine(-16, 4, 16, 4, s.InkSoftHex, 0.9, 0.75);
        r.DrawLine(-11, 8, 13, 8, s.InkSoftHex, 0.8, 0.65);
        r.DrawLine(-6, 12, 8, 12, s.InkSoftHex, 0.7, 0.55);

        // Sedge reeds
        double[] xs = variant % 2 == 0 ? [-10, -2, 6, 11] : [-8, 1, 9];
        foreach (var x in xs)
        {
            r.DrawLine(x, 4, x - 2.5, -4, s.InkPrimaryHex, 0.85, 0.82);
            r.DrawLine(x, 4, x + 0.5, -6, s.InkPrimaryHex, 0.9, 0.85);
            r.DrawLine(x, 4, x + 3.0, -3.5, s.InkPrimaryHex, 0.85, 0.80);
        }
    }

    // ==================== MEDIEVAL CASTLES & SETTLEMENTS ====================
    private static void DrawCastleCitadel(IMapVectorRenderer r, int variant, MapStylePack s)
    {
        // Parchment backplate
        r.DrawSvgPath("M -24,10 L -24,-8 L -18,-18 L -12,-8 L -9,-8 L -9,-22 L 0,-34 L 9,-22 L 9,-8 L 12,-8 L 18,-18 L 24,-8 L 24,10 Z",
            s.LandPaperHex, 0.96, null, 0);

        // Central Keep
        r.DrawRect(-9, -22, 18, 32, s.LandPaperHex, 0.96, s.InkPrimaryHex, 1.35);
        r.DrawRect(0, -22, 9, 32, s.CoastShadowHex, 0.36, null, 0); // right shadow
        // Central conical spire roof
        r.DrawSvgPath("M -11,-22 L 0,-36 L 11,-22 Z", s.LandPaperHex, 0.96, s.InkPrimaryHex, 1.35);
        r.DrawSvgPath("M 0,-36 L 11,-22 L 0,-22 Z", s.CoastShadowHex, 0.45, null, 0);
        // Pennant flag on keep
        r.DrawLine(0, -36, 0, -45, s.InkPrimaryHex, 1.15);
        r.DrawSvgPath("M 0,-45 L 9,-42.5 L 0,-40 Z", s.InkPrimaryHex, 0.88, s.InkPrimaryHex, 0.7);

        // Left & Right Flanking Towers
        foreach (double tx in new[] { -18.0, 18.0 })
        {
            r.DrawRect(tx - 5, -10, 10, 20, s.LandPaperHex, 0.96, s.InkPrimaryHex, 1.25);
            r.DrawRect(tx, -10, 5, 20, s.CoastShadowHex, 0.36, null, 0);
            r.DrawSvgPath(FormattableString.Invariant($"M {tx - 6.5:F1},-10 L {tx:F1},-21 L {tx + 6.5:F1},-10 Z"),
                s.LandPaperHex, 0.96, s.InkPrimaryHex, 1.25);
            r.DrawSvgPath(FormattableString.Invariant($"M {tx:F1},-21 L {tx + 6.5:F1},-10 L {tx:F1},-10 Z"),
                s.CoastShadowHex, 0.45, null, 0);
            // Arrow slits
            r.DrawLine(tx - 1, -5, tx - 1, -1, s.InkPrimaryHex, 1.0);
        }

        // Front Curtain Wall + Crenellations
        r.DrawRect(-16, -2, 32, 12, s.LandPaperHex, 0.98, s.InkPrimaryHex, 1.3);
        r.DrawRect(2, -2, 14, 12, s.CoastShadowHex, 0.32, null, 0);
        for (double bx = -15; bx <= 12; bx += 5.5)
            r.DrawRect(bx, -5, 3.2, 3, s.LandPaperHex, 0.95, s.InkPrimaryHex, 0.95);

        // Arched Main Gate
        r.DrawSvgPath("M -4,10 L -4,3 C -4,-1 4,-1 4,3 L 4,10 Z", s.InkPrimaryHex, 0.85, s.InkPrimaryHex, 1.0);

        // Extra side turret for variant 1
        if (variant % 2 == 1)
        {
            r.DrawRect(-26, 0, 7, 10, s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.1);
            r.DrawRect(19, 0, 7, 10, s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.1);
        }

        // Ground shadow hatching
        r.DrawLine(-27, 10.5, 27, 10.5, s.InkPrimaryHex, 1.1, 0.82);
        r.DrawLine(-20, 13, 22, 13, s.InkSoftHex, 0.75, 0.6);
    }

    private static void DrawWalledCity(IMapVectorRenderer r, int variant, MapStylePack s)
    {
        // Background cluster of roofs & bell tower
        r.DrawRect(-4, -22, 7, 26, s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.2);
        r.DrawSvgPath("M -5.5,-22 L -0.5,-30 L 4.5,-22 Z", s.CoastShadowHex, 0.5, s.InkPrimaryHex, 1.15);
        r.DrawLine(-0.5, -30, -0.5, -35, s.InkPrimaryHex, 1.0);

        // Gabled roofs inside walls
        DrawTinyHouse(r, s, -11, 2, 10, 9);
        DrawTinyHouse(r, s, 9, 2, 11, 10);
        if (variant % 2 == 1) DrawTinyHouse(r, s, 0, -2, 9, 8);

        // Rampart wall in front
        r.DrawRect(-19, 0, 38, 10, s.LandPaperHex, 0.97, s.InkPrimaryHex, 1.3);
        r.DrawRect(4, 0, 15, 10, s.CoastShadowHex, 0.34, null, 0);
        for (double bx = -18; bx <= 15; bx += 5.5)
            r.DrawRect(bx, -2.8, 3, 2.8, s.LandPaperHex, 0.95, s.InkPrimaryHex, 0.9);
        r.DrawSvgPath("M -3.5,10 L -3.5,4.5 C -3.5,1.5 3.5,1.5 3.5,4.5 L 3.5,10 Z", s.InkPrimaryHex, 0.82, s.InkPrimaryHex, 0.9);

        r.DrawLine(-22, 10.5, 22, 10.5, s.InkPrimaryHex, 1.0, 0.8);
    }

    private static void DrawTinyHouse(IMapVectorRenderer r, MapStylePack s, double cx, double by, double w, double h)
    {
        double hw = w * 0.5;
        double roofY = by - h * 0.52;
        r.DrawRect(cx - hw, roofY, w, by - roofY, s.LandPaperHex, 0.96, s.InkPrimaryHex, 1.1);
        r.DrawRect(cx, roofY, hw, by - roofY, s.CoastShadowHex, 0.35, null, 0);
        string roof = FormattableString.Invariant($"M {cx - hw - 1.5:F1},{roofY:F1} L {cx:F1},{by - h:F1} L {cx + hw + 1.5:F1},{roofY:F1} Z");
        r.DrawSvgPath(roof, s.LandPaperHex, 0.96, s.InkPrimaryHex, 1.15);
        string roofShade = FormattableString.Invariant($"M {cx:F1},{by - h:F1} L {cx + hw + 1.5:F1},{roofY:F1} L {cx:F1},{roofY:F1} Z");
        r.DrawSvgPath(roofShade, s.CoastShadowHex, 0.45, null, 0);
    }

    private static void DrawVillage(IMapVectorRenderer r, int variant, MapStylePack s)
    {
        DrawTinyHouse(r, s, -10, 4, 11, 10);
        DrawTinyHouse(r, s, 9, 3, 12, 11);
        DrawTinyHouse(r, s, -1, 9, 13, 11);
        if (variant % 2 == 1)
        {
            // Small chapel steeple
            r.DrawRect(1, -12, 5, 13, s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.05);
            r.DrawSvgPath("M 0,-12 L 3.5,-19 L 7,-12 Z", s.CoastShadowHex, 0.45, s.InkPrimaryHex, 1.05);
        }
        // Subtle chimney smoke wisp
        r.DrawSvgPath("M 12,-7 C 13,-11 16,-11 16,-15", null, 0, s.InkSoftHex, 0.75, 0.62);
        r.DrawLine(-18, 9.5, 18, 9.5, s.InkSoftHex, 0.85, 0.68);
    }

    private static void DrawWatchtower(IMapVectorRenderer r, MapStylePack s)
    {
        r.DrawRect(-5.5, -18, 11, 28, s.LandPaperHex, 0.97, s.InkPrimaryHex, 1.3);
        r.DrawRect(0, -18, 5.5, 28, s.CoastShadowHex, 0.38, null, 0);
        // Crenellated crown
        r.DrawRect(-7.5, -23, 15, 5, s.LandPaperHex, 0.97, s.InkPrimaryHex, 1.25);
        r.DrawRect(-7, -26, 3.5, 3, s.LandPaperHex, 0.95, s.InkPrimaryHex, 0.95);
        r.DrawRect(-1.7, -26, 3.4, 3, s.LandPaperHex, 0.95, s.InkPrimaryHex, 0.95);
        r.DrawRect(3.5, -26, 3.5, 3, s.LandPaperHex, 0.95, s.InkPrimaryHex, 0.95);
        // Flag + arrow slits
        r.DrawLine(0, -26, 0, -34, s.InkPrimaryHex, 1.05);
        r.DrawSvgPath("M 0,-34 L 8,-31.5 L 0,-29 Z", s.InkPrimaryHex, 0.85, s.InkPrimaryHex, 0.7);
        r.DrawLine(0, -12, 0, -7, s.InkPrimaryHex, 1.2);
        r.DrawLine(0, -2, 0, 3, s.InkPrimaryHex, 1.2);
        r.DrawLine(-11, 10.5, 12, 10.5, s.InkPrimaryHex, 1.0, 0.8);
    }

    private static void DrawPortLighthouse(IMapVectorRenderer r, MapStylePack s)
    {
        // Rocky mound
        r.DrawSvgPath("M -15,10 Q -8,2 0,3 Q 9,2 16,10 Z", s.LandPaperHex, 0.96, s.InkPrimaryHex, 1.15);
        // Tapered stone lighthouse shaft
        r.DrawSvgPath("M -6,4 L -4,-18 L 4,-18 L 6,4 Z", s.LandPaperHex, 0.98, s.InkPrimaryHex, 1.3);
        r.DrawSvgPath("M 0,-18 L 4,-18 L 6,4 L 0,4 Z", s.CoastShadowHex, 0.40, null, 0);
        // Lantern gallery & dome
        r.DrawRect(-5.5, -20, 11, 2.5, s.InkPrimaryHex, 0.85, s.InkPrimaryHex, 0.8);
        r.DrawRect(-3.8, -26, 7.6, 6, s.CartoucheFillHex, 0.95, s.InkPrimaryHex, 1.1);
        r.DrawSvgPath("M -5,-26 L 0,-32 L 5,-26 Z", s.CoastShadowHex, 0.55, s.InkPrimaryHex, 1.15);
        // Radiant beacon rays
        r.DrawLine(-9, -24, -15, -26, s.InkSoftHex, 0.8, 0.65);
        r.DrawLine(9, -24, 15, -26, s.InkSoftHex, 0.8, 0.65);
        r.DrawLine(9, -22, 14, -21, s.InkSoftHex, 0.75, 0.55);
        // Sea ripple at base
        r.DrawLine(-18, 12.5, 18, 12.5, s.RippleInkHex, 0.85, 0.7);
    }

    private static void DrawRuins(IMapVectorRenderer r, MapStylePack s)
    {
        // Broken arch
        r.DrawSvgPath("M -15,8 L -15,-8 C -15,-17 -3,-17 -2,-8 L -5,-6 C -6,-12 -11,-12 -11,-7 L -11,8 Z",
            s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.25);
        // Snapped pillars
        r.DrawRect(2, -13, 5, 21, s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.2);
        r.DrawRect(11, -5, 4.5, 13, s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.2);
        // Fallen stone block & rubble
        r.DrawRect(-6, 4, 7, 4, s.CoastShadowHex, 0.45, s.InkPrimaryHex, 1.0);
        r.DrawEllipse(-17, 7, 2.2, 1.4, s.CoastShadowHex, 0.5, s.InkPrimaryHex, 0.8);
        r.DrawEllipse(17, 7, 2.0, 1.2, s.CoastShadowHex, 0.5, s.InkPrimaryHex, 0.8);
        r.DrawLine(-20, 8.5, 20, 8.5, s.InkSoftHex, 0.85, 0.72);
    }

    private static void DrawStoneBridge(IMapVectorRenderer r, MapStylePack s)
    {
        // Masonry arch bridge
        r.DrawSvgPath("M -20,6 L -20,-4 Q 0,-11 20,-4 L 20,6 L 13,6 C 11,-3 -11,-3 -13,6 Z",
            s.LandPaperHex, 0.98, s.InkPrimaryHex, 1.35);
        r.DrawSvgPath("M -20,-4 Q 0,-11 20,-4", null, 0, s.InkPrimaryHex, 1.6);
        // Stone parapet ticks
        for (double x = -14; x <= 14; x += 7)
            r.DrawLine(x, -6.5, x, -2.5, s.InkSecondaryHex, 0.85, 0.75);
        r.DrawLine(-13, 6, 13, 6, s.CoastShadowHex, 0.8, 0.5);
    }

    // ==================== MARITIME ORNAMENTS (Ships, Sea Serpent, Waves) ====================
    private static void DrawSailingShip(IMapVectorRenderer r, int variant, MapStylePack s)
    {
        // Hull
        r.DrawSvgPath("M -18,4 C -15,12 13,12 19,2 L 16,-1 L 8,2 L -11,2 L -16,-2 Z",
            s.LandPaperHex, 0.96, s.InkPrimaryHex, 1.35);
        r.DrawSvgPath("M -14,5 C -8,10 8,10 15,4 L 13,2 L -11,2 Z",
            s.CoastShadowHex, 0.45, null, 0);
        // Masts
        r.DrawLine(-4, 2, -4, -24, s.InkPrimaryHex, 1.35);
        r.DrawLine(7, 2, 7, -18, s.InkPrimaryHex, 1.2);
        // Billowing main sail
        r.DrawSvgPath("M -13,-19 C -6,-21 2,-21 7,-19 C 11,-12 10,-6 6,-2 C -2,-4 -9,-4 -14,-2 C -11,-9 -11,-14 -13,-19 Z",
            s.CartoucheFillHex, 0.96, s.InkPrimaryHex, 1.25);
        r.DrawLine(-10, -11, 6, -11, s.InkSoftHex, 0.75, 0.65); // reefing line
        // Fore sail
        r.DrawSvgPath("M 4,-15 C 10,-16 14,-15 16,-13 C 19,-8 18,-4 15,-1 C 10,-2 7,-2 4,-1 C 6,-6 6,-11 4,-15 Z",
            s.CartoucheFillHex, 0.94, s.InkPrimaryHex, 1.15);
        // Top pennant
        r.DrawSvgPath("M -4,-24 L -13,-22 L -4,-20.5 Z", s.InkPrimaryHex, 0.85, s.InkPrimaryHex, 0.7);
        if (variant % 2 == 1)
            r.DrawLine(16, 0, 24, -6, s.InkPrimaryHex, 1.0); // bowsprit
        // Waterline ripples
        r.DrawSvgPath("M -22,11 Q -11,13.5 0,11 Q 11,13.5 23,11", null, 0, s.RippleInkHex, 0.95, 0.78);
        r.DrawSvgPath("M -15,14.5 Q 0,16.5 16,14.5", null, 0, s.RippleInkHex, 0.75, 0.58);
    }

    private static void DrawSeaSerpent(IMapVectorRenderer r, MapStylePack s)
    {
        // Head & Neck
        r.DrawSvgPath("M -24,5 C -24,-8 -20,-15 -14,-15 C -11,-15 -9,-12 -11,-10 C -14,-10 -15,-12 -17,-9 C -18,-6 -17,0 -15,5 Z",
            s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.3);
        // Crest horns
        r.DrawLine(-17, -14, -21, -19, s.InkPrimaryHex, 1.0);
        r.DrawLine(-15, -14.5, -17, -18.5, s.InkPrimaryHex, 0.9);
        // Coiled body arches emerging from waves
        r.DrawSvgPath("M -11,6 C -9,-5 1,-5 3,6 Z", s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.25);
        r.DrawSvgPath("M 5,6 C 7,-3 15,-3 17,6 Z", s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.25);
        // Dorsal spines
        r.DrawLine(-5, -2, -5, -5.5, s.InkPrimaryHex, 0.95);
        r.DrawLine(-2, -2, -1, -5, s.InkPrimaryHex, 0.95);
        r.DrawLine(11, -0.5, 11.5, -4, s.InkPrimaryHex, 0.95);
        // Forked tail fluke
        r.DrawSvgPath("M 19,6 C 21,0 24,-3 27,-5 C 25,0 26,3 29,4 C 24,5 22,6 19,6 Z",
            s.LandPaperHex, 0.95, s.InkPrimaryHex, 1.15);
        // Sea wave ripples
        r.DrawSvgPath("M -28,6.5 Q -18,9 -8,6.5 Q 2,9 12,6.5 Q 21,9 30,6.5", null, 0, s.RippleInkHex, 1.05, 0.85);
        r.DrawSvgPath("M -20,10 Q -5,12 10,10 Q 18,12 24,10", null, 0, s.RippleInkHex, 0.8, 0.62);
    }

    private static void DrawSeaWaves(IMapVectorRenderer r, MapStylePack s)
    {
        r.DrawSvgPath("M -18,-3 Q -12,-7 -6,-3 Q 0,-7 6,-3 Q 12,-7 18,-3", null, 0, s.RippleInkHex, 1.0, 0.72);
        r.DrawSvgPath("M -13,3 Q -6,-0.5 0,3 Q 6,-0.5 13,3", null, 0, s.RippleInkHex, 0.85, 0.58);
        r.DrawSvgPath("M -7,8 Q 0,5 7,8", null, 0, s.RippleInkHex, 0.75, 0.45);
    }

    // ==================== ORNATE 16-POINT COMPASS ROSE & RHUMB LINES ====================
    public static void DrawRhumbLines(
        IMapVectorRenderer r, double cx, double cy, double clipX, double clipY, double clipW, double clipH, MapStylePack s)
    {
        r.PushClipRect(clipX, clipY, clipW, clipH);
        const double maxLen = 2200.0;
        for (int i = 0; i < 16; i++)
        {
            double ang = i * Math.PI / 8.0;
            bool cardinal = (i % 4 == 0);
            r.DrawLine(cx, cy, cx + Math.Cos(ang) * maxLen, cy + Math.Sin(ang) * maxLen,
                s.RhumbLineHex, cardinal ? 0.68 : 0.48, cardinal ? 0.34 : 0.22);
        }
        r.PopClip();
    }

    public static void DrawCompassRose(IMapVectorRenderer r, double cx, double cy, double scale, MapStylePack s, int variant = 0)
    {
        r.PushTransform(cx, cy, scale, scale, 0);

        string key = variant % 2 == 1 ? "compass_rose_1" : "compass_rose_0";
        var bmp = ParchmentStampSprites.GetBitmap(key);
        if (bmp is not null && bmp.PixelWidth > 0 && bmp.PixelHeight > 0)
        {
            double targetH = 152.0;
            double targetW = targetH * ((double)bmp.PixelWidth / bmp.PixelHeight);
            // Align compass center slightly below vertical midpoint (fleur-de-lis extends upward)
            r.DrawSprite(key, -targetW * 0.5, -targetH * 0.56, targetW, targetH, 1.0);
            r.PopTransform();
            return;
        }

        const double outerR = 46;
        const double innerR = 36;
        const double starR = 54;
        const double midR = 13;

        // Concentric azimuth rings
        r.DrawEllipse(0, 0, outerR, outerR, s.PaperBaseHex, 0.65, s.InkPrimaryHex, 1.35, 0.90);
        r.DrawEllipse(0, 0, outerR - 3.5, outerR - 3.5, null, 0, s.InkSecondaryHex, 0.75, 0.78);
        r.DrawEllipse(0, 0, innerR, innerR, null, 0, s.InkPrimaryHex, 1.15, 0.88);

        // Degree ticks between inner and outer rings
        for (int i = 0; i < 32; i++)
        {
            double a = i * Math.PI / 16.0;
            r.DrawLine(Math.Cos(a) * innerR, Math.Sin(a) * innerR,
                       Math.Cos(a) * (outerR - 3.5), Math.Sin(a) * (outerR - 3.5),
                       s.InkSecondaryHex, i % 4 == 0 ? 1.1 : 0.6, 0.72);
        }

        // Secondary 8 sub-points
        for (int i = 0; i < 8; i++)
        {
            double a = (i * 45.0 + 22.5) * Math.PI / 180.0;
            DrawCompassFacet(r, s, a, 32, 7.5);
        }

        // Ordinal 4 points (NE, SE, SW, NW)
        for (int i = 0; i < 4; i++)
        {
            double a = (i * 90.0 + 45.0) * Math.PI / 180.0;
            DrawCompassFacet(r, s, a, 42, 10.5);
        }

        // Cardinal 4 points (N, E, S, W) — North slightly elongated
        for (int i = 0; i < 4; i++)
        {
            double a = (i * 90.0 - 90.0) * Math.PI / 180.0;
            DrawCompassFacet(r, s, a, i == 0 ? starR + 10 : starR, midR);
        }

        // Fleur-de-lis finial at North tip
        r.DrawSvgPath("M 0,-75 C -3,-69 -7,-66 -4,-62 C -2,-60 0,-62 0,-64 C 0,-62 2,-60 4,-62 C 7,-66 3,-69 0,-75 Z",
            s.InkPrimaryHex, 0.90, s.InkPrimaryHex, 0.8);

        // Center rosette
        r.DrawEllipse(0, 0, 5.5, 5.5, s.CartoucheFillHex, 1.0, s.InkPrimaryHex, 1.25);
        r.DrawEllipse(0, 0, 2.2, 2.2, s.InkPrimaryHex, 0.95, null, 0);

        r.PopTransform();
    }


    private static void DrawCompassFacet(IMapVectorRenderer r, MapStylePack s, double angleRad, double tipLen, double halfBase)
    {
        double cos = Math.Cos(angleRad);
        double sin = Math.Sin(angleRad);
        double px = -sin;
        double py = cos;

        var tip = new Point(cos * tipLen, sin * tipLen);
        var center = new Point(0, 0);
        var left = new Point(cos * halfBase * 0.65 + px * halfBase * 0.55, sin * halfBase * 0.65 + py * halfBase * 0.55);
        var right = new Point(cos * halfBase * 0.65 - px * halfBase * 0.55, sin * halfBase * 0.65 - py * halfBase * 0.55);

        // Classic cartographic alternating dark/light star facet
        r.DrawPolyline([center, left, tip], true, s.CartoucheFillHex, 0.98, s.InkPrimaryHex, 0.95);
        r.DrawPolyline([center, tip, right], true, s.InkPrimaryHex, 0.86, s.InkPrimaryHex, 0.95);
    }

    // ==================== ORNAMENTAL SCROLL CARTOUCHE ====================
    public static void DrawScrollCartouche(
        IMapVectorRenderer r, double cx, double cy, double scale,
        string title, string subtitle, MapStylePack s)
    {
        r.PushTransform(cx, cy, scale, scale, 0);

        var bmp = ParchmentStampSprites.GetBitmap("scroll_cartouche_0");
        if (bmp is not null && bmp.PixelWidth > 0 && bmp.PixelHeight > 0)
        {
            double targetW = 344.0;
            double targetH = targetW * ((double)bmp.PixelHeight / bmp.PixelWidth);
            r.DrawSprite("scroll_cartouche_0", -targetW * 0.5, -targetH * 0.5, targetW, targetH, 1.0);

            if (!string.IsNullOrWhiteSpace(title))
            {
                r.DrawText(title, 0, string.IsNullOrWhiteSpace(subtitle) ? -1 : -7,
                    s.DisplayFont, 21, isBold: true, isItalic: false, letterSpacing: 3.2,
                    s.InkPrimaryHex, 0.94, null, 0, 0);
            }
            if (!string.IsNullOrWhiteSpace(subtitle))
            {
                r.DrawText(subtitle, 0, 12,
                    s.DisplayFont, 9.2, isBold: false, isItalic: true, letterSpacing: 2.5,
                    s.InkSecondaryHex, 0.84, null, 0, 0);
            }

            r.PopTransform();
            return;
        }

        // Curled ribbon tails behind left & right
        r.DrawSvgPath("M -135,-12 C -156,-14 -165,-4 -158,12 C -152,24 -138,24 -128,18 L -116,12 L -116,-12 Z",
            s.PaperBaseHex, 0.96, s.InkPrimaryHex, 1.35);
        r.DrawSvgPath("M -158,12 L -172,22 L -144,24 L -134,19 Z",
            s.CoastShadowHex, 0.55, s.InkPrimaryHex, 1.15);

        r.DrawSvgPath("M 135,-12 C 156,-14 165,-4 158,12 C 152,24 138,24 128,18 L 116,12 L 116,-12 Z",
            s.PaperBaseHex, 0.96, s.InkPrimaryHex, 1.35);
        r.DrawSvgPath("M 158,12 L 172,22 L 144,24 L 134,19 Z",
            s.CoastShadowHex, 0.55, s.InkPrimaryHex, 1.15);

        // Main arched parchment banner body
        r.DrawSvgPath("M -126,-26 C -50,-36 50,-36 126,-26 L 122,22 C 50,14 -50,14 -122,22 Z",
            s.CartoucheFillHex, 0.98, s.InkPrimaryHex, 1.65);

        // Inner hairline trim
        r.DrawSvgPath("M -118,-20 C -46,-29 46,-29 118,-20 L 115,15 C 46,8 -46,8 -115,15 Z",
            null, 0, s.InkSecondaryHex, 0.85, 0.78);

        // Baroque scrollwork crest above & below
        r.DrawSvgPath("M -44,-33 C -26,-45 -10,-46 0,-54 C 10,-46 26,-45 44,-33 C 24,-38 12,-35 0,-42 C -12,-35 -24,-38 -44,-33 Z",
            s.PaperBaseHex, 0.95, s.InkPrimaryHex, 1.25);
        r.DrawSvgPath("M -36,19 C -20,30 -8,31 0,39 C 8,31 20,30 36,19 C 18,24 9,22 0,28 C -9,22 -18,24 -36,19 Z",
            s.PaperBaseHex, 0.95, s.InkPrimaryHex, 1.2);
        r.DrawEllipse(0, -45, 3, 3, s.InkPrimaryHex, 0.85, null, 0);
        r.DrawEllipse(0, 31, 2.5, 2.5, s.InkPrimaryHex, 0.85, null, 0);

        // Live Title & Subtitle
        if (!string.IsNullOrWhiteSpace(title))
        {
            r.DrawText(title, 0, string.IsNullOrWhiteSpace(subtitle) ? -5 : -10,
                s.DisplayFont, 22, isBold: true, isItalic: false, letterSpacing: 3.5,
                s.InkPrimaryHex, 0.95, null, 0, 0);
        }
        if (!string.IsNullOrWhiteSpace(subtitle))
        {
            r.DrawText(subtitle, 0, 8,
                s.DisplayFont, 9.5, isBold: false, isItalic: true, letterSpacing: 2.8,
                s.InkSecondaryHex, 0.85, null, 0, 0);
        }

        r.PopTransform();
    }


    // ==================== ANTIQUE DOUBLE-RULED TICK BORDER FRAME ====================
    public static void DrawAntiqueBorderFrame(IMapVectorRenderer r, double w, double h, MapStylePack s)
    {
        const double outerM = 22.0;
        const double band = 9.0;
        const double innerM = outerM + band;

        // Outer & inner crisp border rectangles
        r.DrawRect(outerM - 2.5, outerM - 2.5, w - (outerM - 2.5) * 2, h - (outerM - 2.5) * 2, null, 0, s.BorderFrameHex, 0.9, 0.72);
        r.DrawRect(outerM, outerM, w - outerM * 2, h - outerM * 2, null, 0, s.BorderFrameHex, 1.85, 0.94);
        r.DrawRect(innerM, innerM, w - innerM * 2, h - innerM * 2, null, 0, s.BorderFrameHex, 1.55, 0.92);

        // Alternating hatched longitude/latitude degree segments along all 4 edges
        const double segLen = 58.0;
        double startX = innerM + 34;
        double endX = w - innerM - 34;
        int idx = 0;
        for (double x = startX; x < endX; x += segLen, idx++)
        {
            double x2 = Math.Min(x + segLen, endX);
            if (idx % 2 == 0)
            {
                r.DrawRect(x, outerM, x2 - x, band, s.BorderFrameHex, 0.62, null, 0);
                r.DrawRect(x, h - innerM, x2 - x, band, s.BorderFrameHex, 0.62, null, 0);
            }
            r.DrawLine(x, outerM, x, innerM, s.BorderFrameHex, 1.0, 0.88);
            r.DrawLine(x, h - innerM, x, h - outerM, s.BorderFrameHex, 1.0, 0.88);
        }

        double startY = innerM + 34;
        double endY = h - innerM - 34;
        idx = 0;
        for (double y = startY; y < endY; y += segLen, idx++)
        {
            double y2 = Math.Min(y + segLen, endY);
            if (idx % 2 == 0)
            {
                r.DrawRect(outerM, y, band, y2 - y, s.BorderFrameHex, 0.62, null, 0);
                r.DrawRect(w - innerM, y, band, y2 - y, s.BorderFrameHex, 0.62, null, 0);
            }
            r.DrawLine(outerM, y, innerM, y, s.BorderFrameHex, 1.0, 0.88);
            r.DrawLine(w - innerM, y, w - outerM, y, s.BorderFrameHex, 1.0, 0.88);
        }

        // 4 Ornate Corner Medallions + Scrollwork Flourishes
        DrawCornerFlourish(r, outerM, outerM, 1, 1, s);
        DrawCornerFlourish(r, w - outerM, outerM, -1, 1, s);
        DrawCornerFlourish(r, outerM, h - outerM, 1, -1, s);
        DrawCornerFlourish(r, w - outerM, h - outerM, -1, -1, s);
    }

    private static void DrawCornerFlourish(IMapVectorRenderer r, double cx, double cy, double sx, double sy, MapStylePack s)
    {
        r.PushTransform(cx, cy, sx, sy, 0);

        // Corner Celtic knot square
        r.DrawRect(-3, -3, 18, 18, s.PaperBaseHex, 0.98, s.BorderFrameHex, 1.55);
        r.DrawRect(0.5, 0.5, 11, 11, null, 0, s.BorderFrameHex, 0.95);
        r.DrawLine(0.5, 0.5, 11.5, 11.5, s.BorderFrameHex, 0.85, 0.82);
        r.DrawLine(11.5, 0.5, 0.5, 11.5, s.BorderFrameHex, 0.85, 0.82);
        r.DrawEllipse(6, 6, 2.4, 2.4, s.BorderFrameHex, 0.9, null, 0);

        // Inner corner baroque scroll filigree extending gracefully into margin
        r.DrawSvgPath("M 15,15 C 24,15 32,20 44,16 C 36,24 28,24 22,20", null, 0, s.BorderFrameHex, 1.25, 0.88);
        r.DrawSvgPath("M 15,15 C 15,24 20,32 16,44 C 24,36 24,28 20,22", null, 0, s.BorderFrameHex, 1.25, 0.88);
        r.DrawSvgPath("M 15,15 C 24,24 30,28 36,36", null, 0, s.BorderFrameHex, 1.0, 0.78);
        r.DrawEllipse(38, 38, 2.0, 2.0, s.BorderFrameHex, 0.82, null, 0);

        r.PopTransform();
    }


    private static double Lerp(double a, double b, double t) => a + (b - a) * t;
    private static double QuadBezier(double p0, double p1, double p2, double t)
    {
        double u = 1.0 - t;
        return u * u * p0 + 2 * u * t * p1 + t * t * p2;
    }
}
