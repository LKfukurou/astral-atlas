using System.Collections.Concurrent;
using System.IO;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace StarAtlas.Services;

/// <summary>
/// Manages the 52 embedded hand-drawn medieval parchment ink stamp PNG sprites:
/// - Runtime parchment-harmony blending (eliminates muddy tan halos & harmonizes sunlit paper faces)
/// - Full-resolution cache for 4x/6x/8x PNG & deduplicated SVG export
/// - Lightweight 192px screen-preview mipmap cache for silky 60 FPS live canvas editing
/// </summary>
public static class ParchmentStampSprites
{
    public sealed record SpriteMeta(
        string SpriteKey,
        string DisplayName,
        string Kind,
        int Variant,
        string UiGroup,
        double LogicalWidth,
        double AnchorYRatio = 0.56);

    private static readonly Assembly ResourceAssembly = typeof(ParchmentStampSprites).Assembly;
    private static readonly ConcurrentDictionary<string, BitmapSource?> FullBitmapCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, BitmapSource?> PreviewBitmapCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, byte[]?> BlendedBytesCache = new(StringComparer.OrdinalIgnoreCase);
    private static readonly ConcurrentDictionary<string, double> AspectRatioCache = new(StringComparer.OrdinalIgnoreCase);

    /// <summary>Stamps whose paper wash should dissolve into pure multiply-like sepia ink (zero opaque backplate).</summary>
    private static readonly HashSet<string> PureInkMultiplyPrefixes = new(StringComparer.OrdinalIgnoreCase)
    {
        "meadow_grass",
        "marsh_tuft",
        "hill_cluster",
        "desert_dunes",
        "sea_waves",
        "dead_forest",
    };

    /// <summary>All 49 placeable map stamp variants (plus 2 compasses + 1 cartouche = 52 total embedded sprites).</summary>
    public static IReadOnlyList<SpriteMeta> AllPlaceableSprites { get; } =
    [
        // 1. 城邦聚落 (12) — 四级比例尺标定：王城/要塞(Tier 2 醒目) > 村落/农庄/遗迹/石桥(Tier 3 精巧)
        new("castle_citadel_0",    "王城巨堡",   "castle_citadel",    0, "城邦", 76, 0.60),
        new("castle_citadel_1",    "高崖堡垒",   "castle_citadel",    1, "城邦", 74, 0.60),
        new("walled_city_0",       "城邦要塞",   "walled_city",       0, "城邦", 68, 0.60),
        new("walled_city_1",       "圆城要塞",   "walled_city",       1, "城邦", 70, 0.58),
        new("village_0",           "中世纪村落", "village",           0, "城邦", 48, 0.58),
        new("village_1",           "林间村落",   "village",           1, "城邦", 48, 0.58),
        new("port_harbor_0",       "海港码头",   "port_harbor",       0, "城邦", 62, 0.56),
        new("windmill_farm_0",     "风车农庄",   "windmill_farm",     0, "城邦", 48, 0.60),
        new("war_camp_0",          "军营帐篷",   "war_camp",          0, "城邦", 50, 0.58),
        new("port_lighthouse_0",   "海岸哨塔",   "port_lighthouse",   0, "城邦", 38, 0.66),
        new("stone_bridge_0",      "古石拱桥",   "stone_bridge",      0, "城邦", 44, 0.54),
        new("ruins_0",             "古代遗迹",   "ruins",             0, "城邦", 46, 0.58),

        // 2. 奇幻秘境 (6)
        new("wizard_tower_0",      "法师高塔",   "wizard_tower",      0, "奇幻", 44, 0.68),
        new("cathedral_abbey_0",   "圣堂大教堂", "cathedral_abbey",   0, "奇幻", 66, 0.60),
        new("stone_circle_0",      "巨石阵祭坛", "stone_circle",      0, "奇幻", 48, 0.56),
        new("world_tree_0",        "古神巨树",   "world_tree",        0, "奇幻", 68, 0.62),
        new("crystal_spire_0",     "晶簇奇观",   "crystal_spire",     0, "奇幻", 48, 0.64),
        new("mine_entrance_0",     "矮人地门",   "mine_entrance",     0, "奇幻", 48, 0.60),

        // 3. 奇观地貌 (6)
        new("volcano_0",           "活火山",     "volcano",           0, "地貌", 118, 0.64),
        new("glacier_peaks_0",     "雪山冰川",   "glacier_peaks",     0, "地貌", 122, 0.60),
        new("desert_dunes_0",      "大漠沙丘",   "desert_dunes",      0, "地貌", 96, 0.54),
        new("desert_oasis_0",      "沙漠绿洲",   "desert_oasis",      0, "地貌", 66, 0.56),
        new("canyon_mesa_0",       "红岩大峡谷", "canyon_mesa",       0, "地貌", 96, 0.56),
        new("waterfall_cliff_0",   "悬崖瀑布",   "waterfall_cliff",   0, "地貌", 88, 0.58),

        // 4. 山脉丘陵 (14) — Tier 1 雄伟主山脉标杆（主峰高 ~82-90px，侧峰 ~50-56px，低丘 ~30px）
        new("mountain_solo_0",     "峻峭主峰",   "mountain_solo",     0, "山脉", 118, 0.66),
        new("mountain_solo_1",     "断崖巨峰",   "mountain_solo",     1, "山脉", 132, 0.66),
        new("mountain_solo_2",     "尖顶险峰",   "mountain_solo",     2, "山脉", 108, 0.66),
        new("mountain_side_0",     "左倾侧峰",   "mountain_side",     0, "山脉", 102, 0.66),
        new("mountain_side_1",     "右倾侧峰",   "mountain_side",     1, "山脉", 104, 0.66),
        new("mountain_foot_0",     "山麓低丘",   "mountain_foot",     0, "山脉", 78,  0.64),
        new("mountain_peak_0",     "双峰峻岭",   "mountain_peak",     0, "山脉", 112, 0.60),
        new("mountain_peak_1",     "孤峰主山",   "mountain_peak",     1, "山脉", 106, 0.60),
        new("mountain_peak_2",     "尖峭断峰",   "mountain_peak",     2, "山脉", 108, 0.62),
        new("mountain_range_0",    "连绵主脊",   "mountain_range",    0, "山脉", 148, 0.58),
        new("mountain_range_1",    "峭壁群峰",   "mountain_range",    1, "山脉", 138, 0.60),
        new("mountain_range_2",    "长脊山链",   "mountain_range",    2, "山脉", 154, 0.58),
        new("hill_cluster_0",      "丘陵缓坡",   "hill_cluster",      0, "山脉", 76,  0.56),
        new("hill_cluster_1",      "草丘低岭",   "hill_cluster",      1, "山脉", 74,  0.56),

        // 5. 森林植被 (22) — Tier 4 真实微缩林海比例（单棵树高 ~17-23px，约为山峰的 1/4～1/5！）
        new("deciduous_single_0",  "单棵橡树",   "deciduous_single",  0, "森林", 15.5, 0.82),
        new("deciduous_single_1",  "古冠阔叶",   "deciduous_single",  1, "森林", 19.5, 0.82),
        new("deciduous_single_2",  "幼龄小树",   "deciduous_single",  2, "森林", 12.0, 0.82),
        new("deciduous_mini_0",    "双树微簇",   "deciduous_mini",    0, "森林", 24.0, 0.82),
        new("deciduous_mini_1",    "三树错落簇", "deciduous_mini",    1, "森林", 29.0, 0.82),
        new("deciduous_bush_0",    "林缘树灌",   "deciduous_bush",    0, "森林", 18.0, 0.82),
        new("pine_single_0",       "高耸北松",   "pine_single",       0, "森林", 13.5, 0.84),
        new("pine_single_1",       "孤影山杉",   "pine_single",       1, "森林", 12.5, 0.84),
        new("pine_single_2",       "矮壮幼松",   "pine_single",       2, "森林", 12.0, 0.84),
        new("pine_mini_0",         "双松微簇",   "pine_mini",         0, "森林", 20.5, 0.84),
        new("pine_mini_1",         "三松错落簇", "pine_mini",         1, "森林", 26.5, 0.84),
        new("pine_mini_2",         "林缘幼松丛", "pine_mini",         2, "森林", 17.5, 0.84),
        new("pine_cluster_0",      "密针松林团", "pine_cluster",      0, "森林", 46,   0.62),
        new("pine_cluster_1",      "松林小簇",   "pine_cluster",      1, "森林", 36,   0.64),
        new("pine_cluster_2",      "北境杉林团", "pine_cluster",      2, "森林", 44,   0.62),
        new("deciduous_cluster_0", "茂密阔叶团", "deciduous_cluster", 0, "森林", 46,   0.60),
        new("deciduous_cluster_1", "树林圆簇",   "deciduous_cluster", 1, "森林", 38,   0.60),
        new("deciduous_cluster_2", "古木森团",   "deciduous_cluster", 2, "森林", 46,   0.60),
        new("dead_forest_0",       "枯萎鬼林",   "dead_forest",       0, "森林", 44,   0.62),
        new("palm_grove_0",        "热带椰林",   "palm_grove",        0, "森林", 42,   0.62),
        new("meadow_grass_0",      "草原草丛",   "meadow_grass",      0, "森林", 38,   0.54),
        new("marsh_tuft_0",        "湿地沼泽",   "marsh_tuft",        0, "森林", 46,   0.54),

        // 6. 海域装饰 (7)
        new("sailing_ship_0",      "古典三桅帆船", "sailing_ship",    0, "海域", 72, 0.58),
        new("sailing_ship_1",      "轻帆商船",     "sailing_ship",    1, "海域", 68, 0.58),
        new("longship_0",          "维京长船",     "longship",        0, "海域", 68, 0.58),
        new("sea_serpent_0",       "古典海怪",     "sea_serpent",     0, "海域", 86, 0.56),
        new("kraken_0",            "深海巨妖",     "kraken",          0, "海域", 78, 0.56),
        new("whale_0",             "古典鲸兽",     "whale",           0, "海域", 76, 0.56),
        new("sea_waves_0",         "手绘海浪纹",   "sea_waves",       0, "海域", 66, 0.54),
    ];

    public static SpriteMeta ResolveSprite(string kind, int variant)
    {
        string normalized = kind == "watchtower" ? "port_lighthouse" : kind;
        var matches = AllPlaceableSprites.Where(s => s.Kind == normalized).ToList();
        if (matches.Count == 0)
            return AllPlaceableSprites.First(s => s.Kind == "mountain_peak");
        int idx = ((variant % matches.Count) + matches.Count) % matches.Count;
        return matches[idx];
    }

    public static int GetVariantCount(string kind)
    {
        string normalized = kind == "watchtower" ? "port_lighthouse" : kind;
        int c = AllPlaceableSprites.Count(s => s.Kind == normalized);
        return Math.Max(1, c);
    }

    private static bool IsPureInkMultiply(string spriteKey)
    {
        foreach (var prefix in PureInkMultiplyPrefixes)
        {
            if (spriteKey.StartsWith(prefix, StringComparison.OrdinalIgnoreCase))
                return true;
        }
        return false;
    }

    /// <summary>Returns the exact logical (Width, Height) footprint of a stamp at a given scale.</summary>
    public static (double Width, double Height) GetLogicalFootprint(string kind, int variant, double scale)
    {
        var meta = ResolveSprite(kind, variant);
        double w = meta.LogicalWidth * scale;
        double ratio = AspectRatioCache.GetOrAdd(meta.SpriteKey, static key =>
        {
            var bmp = GetBitmap(key);
            if (bmp is not null && bmp.PixelWidth > 0 && bmp.PixelHeight > 0)
                return (double)bmp.PixelHeight / bmp.PixelWidth;
            return 0.80;
        });
        return (w, w * ratio);
    }

    private static bool IsOrnamentPreserve(string spriteKey)
        => spriteKey.StartsWith("cartouche_", StringComparison.OrdinalIgnoreCase)
           || spriteKey.StartsWith("compass_", StringComparison.OrdinalIgnoreCase);

    /// <summary>New pre-baked solid-occlusion parchment sprites &amp; internal terrain grass sprites already carry exact ink/alpha.</summary>
    private static bool IsPreHarmonizedSprite(string spriteKey)
        => spriteKey.StartsWith("deciduous_single_", StringComparison.OrdinalIgnoreCase)
           || spriteKey.StartsWith("deciduous_mini_", StringComparison.OrdinalIgnoreCase)
           || spriteKey.StartsWith("deciduous_bush_", StringComparison.OrdinalIgnoreCase)
           || spriteKey.StartsWith("pine_single_", StringComparison.OrdinalIgnoreCase)
           || spriteKey.StartsWith("pine_mini_", StringComparison.OrdinalIgnoreCase)
           || spriteKey.StartsWith("mountain_solo_", StringComparison.OrdinalIgnoreCase)
           || spriteKey.StartsWith("mountain_side_", StringComparison.OrdinalIgnoreCase)
           || spriteKey.StartsWith("mountain_foot_", StringComparison.OrdinalIgnoreCase)
           || spriteKey.StartsWith("terrain_grass_", StringComparison.OrdinalIgnoreCase);

    private static byte[]? LoadRawResourceBytes(string spriteKey)
    {
        string resName = $"StarAtlas.Assets.MapStamps.{spriteKey}.png";
        using var stream = ResourceAssembly.GetManifestResourceStream(resName);
        if (stream is null) return null;
        using var ms = new MemoryStream();
        stream.CopyTo(ms);
        return ms.ToArray();
    }

    /// <summary>Full-resolution parchment-harmonized sprite bitmap (for 4x/6x/8x PNG export & thumbnails).</summary>
    public static BitmapSource? GetBitmap(string spriteKey)
    {
        return FullBitmapCache.GetOrAdd(spriteKey, static key =>
        {
            var raw = LoadRawResourceBytes(key);
            if (raw is null || raw.Length == 0) return null;

            using var ms = new MemoryStream(raw);
            var bi = new BitmapImage();
            bi.BeginInit();
            bi.CacheOption = BitmapCacheOption.OnLoad;
            bi.StreamSource = ms;
            bi.EndInit();
            bi.Freeze();

            return HarmonizeStampForParchment(bi, key);
        });
    }

    /// <summary>Lightweight 192px mipmap preview bitmap for ultra-fast 60 FPS interactive canvas editing.</summary>
    public static BitmapSource? GetPreviewBitmap(string spriteKey)
    {
        return PreviewBitmapCache.GetOrAdd(spriteKey, static key =>
        {
            var full = GetBitmap(key);
            if (full is null) return null;
            if (full.PixelWidth <= 192 && full.PixelHeight <= 192)
                return full;

            double scale = 192.0 / Math.Max(full.PixelWidth, full.PixelHeight);
            var scaled = new TransformedBitmap(full, new ScaleTransform(scale, scale));
            var wb = new WriteableBitmap(scaled);
            wb.Freeze();
            return wb;
        });
    }

    /// <summary>Harmonized PNG bytes cached for deduplicated SVG &lt;symbol&gt; embedding.</summary>
    public static byte[]? GetRawPngBytes(string spriteKey)
    {
        return BlendedBytesCache.GetOrAdd(spriteKey, static key =>
        {
            var bmp = GetBitmap(key);
            if (bmp is null) return LoadRawResourceBytes(key);

            var enc = new PngBitmapEncoder();
            enc.Frames.Add(BitmapFrame.Create(bmp));
            using var ms = new MemoryStream();
            enc.Save(ms);
            return ms.ToArray();
        });
    }

    /// <summary>
    /// Harmonizes each stamp's pixel luminance & alpha so it melts seamlessly into aged kraft parchment:
    /// 1) Airy terrain stamps (hills, grass, marsh, dunes, waves, dead forest) dissolve paper wash into pure sepia ink.
    /// 2) Occluding hero/mountain/forest stamps lift muddy-tan interior faces toward LandPaperHex (#E9D8B8)
    ///    and convert outer semi-transparent halo fringe into clean sepia shadow so there is zero "sticker blotch".
    /// </summary>
    private static bool IsDeciduousFineSprite(string spriteKey)
        => spriteKey.StartsWith("deciduous_single_", StringComparison.OrdinalIgnoreCase)
           || spriteKey.StartsWith("deciduous_mini_", StringComparison.OrdinalIgnoreCase)
           || spriteKey.StartsWith("deciduous_bush_", StringComparison.OrdinalIgnoreCase);

    /// <summary>
    /// Enriches dip-pen sepia ink contrast on miniature deciduous tree sprites so dense micro-forests
    /// read crisp and engraved even at 100% full-map overview without looking pale or washed out.
    /// </summary>
    private static BitmapSource EnhanceMiniatureDeciduousContrast(BitmapSource src)
    {
        var conv = src.Format == PixelFormats.Bgra32
            ? src
            : new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth;
        int h = conv.PixelHeight;
        int stride = w * 4;
        var px = new byte[h * stride];
        conv.CopyPixels(px, stride, 0);

        for (int i = 0; i < px.Length; i += 4)
        {
            byte a = px[i + 3];
            if (a == 0) continue;
            double b = px[i], g = px[i + 1], r = px[i + 2];
            double lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;
            // Deepen dip-pen outlines & shadow cross-hatching while preserving sunlit parchment crown highlights (#E9D8B8)
            if (lum < 0.78)
            {
                double t = Math.Clamp((0.78 - lum) / 0.55, 0.0, 1.0);
                double pull = Math.Pow(t, 0.82) * 0.34;
                r = r * (1.0 - pull) + 38.0 * pull;
                g = g * (1.0 - pull) + 25.0 * pull;
                b = b * (1.0 - pull) + 15.0 * pull;
                px[i]     = (byte)Math.Clamp(Math.Round(b), 0, 255);
                px[i + 1] = (byte)Math.Clamp(Math.Round(g), 0, 255);
                px[i + 2] = (byte)Math.Clamp(Math.Round(r), 0, 255);
            }
        }

        var wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
        wb.WritePixels(new Int32Rect(0, 0, w, h), px, stride, 0);
        wb.Freeze();
        return wb;
    }

    private static BitmapSource HarmonizeStampForParchment(BitmapSource src, string spriteKey)
    {
        if (IsDeciduousFineSprite(spriteKey))
            return EnhanceMiniatureDeciduousContrast(src);

        if (IsOrnamentPreserve(spriteKey) || IsPreHarmonizedSprite(spriteKey))
            return src;

        var conv = src.Format == PixelFormats.Bgra32
            ? src
            : new FormatConvertedBitmap(src, PixelFormats.Bgra32, null, 0);

        int w = conv.PixelWidth;
        int h = conv.PixelHeight;
        int stride = w * 4;
        var px = new byte[h * stride];
        conv.CopyPixels(px, stride, 0);

        bool pureInk = IsPureInkMultiply(spriteKey);
        bool isLegacyMountain = spriteKey.StartsWith("mountain_peak", StringComparison.OrdinalIgnoreCase)
                             || spriteKey.StartsWith("mountain_range", StringComparison.OrdinalIgnoreCase);
        bool isForest = spriteKey.StartsWith("pine_", StringComparison.OrdinalIgnoreCase)
                     || spriteKey.StartsWith("deciduous_", StringComparison.OrdinalIgnoreCase)
                     || spriteKey.StartsWith("palm_", StringComparison.OrdinalIgnoreCase);

        // Target warm parchment land paper tone (#E9D8B8)
        const double targetR = 233.0;
        const double targetG = 216.0;
        const double targetB = 184.0;

        for (int i = 0; i < px.Length; i += 4)
        {
            byte aByte = px[i + 3];
            if (aByte == 0) continue;

            int y = (i / 4) / w;
            double b = px[i];
            double g = px[i + 1];
            double r = px[i + 2];
            double a = aByte / 255.0;
            double lum = (0.299 * r + 0.587 * g + 0.114 * b) / 255.0;

            if (pureInk)
            {
                // Pure multiply-like sepia ink: dissolve tan/paper wash completely into alpha!
                double ink = Math.Clamp((0.83 - lum) / 0.60, 0.0, 1.0);
                double newA = a * Math.Pow(ink, 0.92);
                if (newA < 0.02)
                {
                    px[i] = px[i + 1] = px[i + 2] = px[i + 3] = 0;
                    continue;
                }
                double darkPull = Math.Clamp(1.0 - ink * 0.45, 0.35, 0.88);
                r = Math.Min(r, 98.0 + (r - 98.0) * (1.0 - darkPull * 0.55));
                g = Math.Min(g, 74.0 + (g - 74.0) * (1.0 - darkPull * 0.55));
                b = Math.Min(b, 50.0 + (b - 50.0) * (1.0 - darkPull * 0.55));

                px[i]     = (byte)Math.Clamp(b, 0, 255);
                px[i + 1] = (byte)Math.Clamp(g, 0, 255);
                px[i + 2] = (byte)Math.Clamp(r, 0, 255);
                px[i + 3] = (byte)Math.Clamp(Math.Round(newA * 255.0), 0, 255);
            }
            else if (isLegacyMountain && aByte >= 135 && y < h * 0.78)
            {
                // Solid-occlusion enforcement for legacy mountains: eliminates X-ray bleed-through!
                // Composite partial pixels onto LandPaperHex (#E9D8B8) and seal upper silhouette opaque.
                double cr = r * a + targetR * (1.0 - a);
                double cg = g * a + targetG * (1.0 - a);
                double cb = b * a + targetB * (1.0 - a);
                double cLum = (0.299 * cr + 0.587 * cg + 0.114 * cb) / 255.0;
                if (cLum > 0.50)
                {
                    double liftT = Math.Clamp((cLum - 0.50) / 0.36, 0.0, 1.0);
                    liftT = liftT * liftT * (3.0 - 2.0 * liftT);
                    double blend = liftT * 0.58;
                    cr = cr * (1.0 - blend) + targetR * blend;
                    cg = cg * (1.0 - blend) + targetG * blend;
                    cb = cb * (1.0 - blend) + targetB * blend;
                }
                px[i]     = (byte)Math.Clamp(cb, 0, 255);
                px[i + 1] = (byte)Math.Clamp(cg, 0, 255);
                px[i + 2] = (byte)Math.Clamp(cr, 0, 255);
                px[i + 3] = 255;
            }
            else
            {
                // Occluding hero/mountain/forest stamp:
                if (aByte < 238)
                {
                    double ink = Math.Clamp((0.85 - lum) / 0.62, 0.0, 1.0);
                    double newA = a * Math.Pow(ink, 0.85);
                    if (newA < 0.025)
                    {
                        px[i] = px[i + 1] = px[i + 2] = px[i + 3] = 0;
                        continue;
                    }
                    r = r * 0.62 + 64.0 * 0.38;
                    g = g * 0.62 + 46.0 * 0.38;
                    b = b * 0.62 + 30.0 * 0.38;
                    px[i]     = (byte)Math.Clamp(b, 0, 255);
                    px[i + 1] = (byte)Math.Clamp(g, 0, 255);
                    px[i + 2] = (byte)Math.Clamp(r, 0, 255);
                    px[i + 3] = (byte)Math.Clamp(Math.Round(newA * 255.0), 0, 255);
                }
                else
                {
                    if (lum > 0.52)
                    {
                        double liftT = Math.Clamp((lum - 0.52) / 0.34, 0.0, 1.0);
                        liftT = liftT * liftT * (3.0 - 2.0 * liftT);
                        double blend = isForest ? liftT * 0.56 : liftT * 0.48;
                        r = r * (1.0 - blend) + targetR * blend;
                        g = g * (1.0 - blend) + targetG * blend;
                        b = b * (1.0 - blend) + targetB * blend;

                        if (isForest && lum > 0.81)
                        {
                            double fade = Math.Clamp((lum - 0.81) / 0.09, 0.0, 1.0);
                            px[i + 3] = (byte)Math.Clamp(Math.Round((1.0 - fade * 0.55) * 255.0), 0, 255);
                        }

                        px[i]     = (byte)Math.Clamp(b, 0, 255);
                        px[i + 1] = (byte)Math.Clamp(g, 0, 255);
                        px[i + 2] = (byte)Math.Clamp(r, 0, 255);
                    }
                }
            }
        }

        var wb = new WriteableBitmap(w, h, 96, 96, PixelFormats.Bgra32, null);
        wb.WritePixels(new Int32Rect(0, 0, w, h), px, stride, 0);
        wb.Freeze();
        return wb;
    }
}
