using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using StarAtlas.Models;

namespace StarAtlas.Services;

public sealed record TerrainGrassPlacement(
    double X,
    double Y,
    int Variant,
    double Width,
    bool FlipX,
    double Opacity);

public sealed class CachedTerrainVectors
{
    public List<List<Point>> Coastlines { get; init; } = new();
    public List<List<Point>> InnerShoreContours { get; init; } = new();
    public List<List<Point>> HighlandContours { get; init; } = new();
    public List<List<Point>> HighlandContoursMid { get; init; } = new();
    public List<List<Point>> RidgeCoreContours { get; init; } = new();
    public List<List<Point>> RippleRing1 { get; init; } = new();
    public List<List<Point>> RippleRing2 { get; init; } = new();
    public List<List<Point>> RippleRing3 { get; init; } = new();
    public List<(Point A, Point B)> CoastalHachures { get; init; } = new();
    public List<(Point A, Point B)> FjordSlopeHachures { get; init; } = new();
    public List<List<Point>> LandMicroStrokes { get; init; } = new();
    public List<TerrainGrassPlacement> PlainGrassPlacements { get; init; } = new();
}

/// <summary>
/// Hand-drawn medieval parchment map engine:
/// - Aged kraft paper texture synthesis (fibers, stains, creases, vignette)
/// - Marching Squares + Chaikin + dip-pen wobble TRUE VECTOR coastline extraction
/// - Fast 2D Chamfer Distance Transform for 3-ring concentric coastal sea ripples
/// - Fractal landmass brush & full medieval fantasy continent generator
/// - Unified vector scene composition (works identically for live WPF, 8x tiled PNG, and SVG)
/// </summary>
public static class ParchmentMapEngine
{
    // ==================== AGED KRAFT PARCHMENT PAPER SYNTHESIS ====================
    public static WriteableBitmap GenerateParchmentPaperBitmap(
        int width, int height, int seed, bool showCreases, MapStylePack style)
    {
        var wb = new WriteableBitmap(width, height, 96, 96, PixelFormats.Bgra32, null);
        var pixels = new byte[width * height * 4];
        FillParchmentPaperPixels(pixels, width, height, 0, 0, width, height, seed, showCreases, style);
        wb.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
        wb.Freeze();
        return wb;
    }

    /// <summary>
    /// Fills a BGRA32 buffer representing sub-rect (offsetX, offsetY, tileW, tileH) inside
    /// a full paper image of size (totalW, totalH). Works seamlessly at 1x, 4x, 6x, or 8x!
    /// </summary>
    public static void FillParchmentPaperPixels(
        byte[] bgra, int tileW, int tileH,
        int offsetX, int offsetY, int totalW, int totalH,
        int seed, bool showCreases, MapStylePack style)
    {
        var baseCol = ParseColor(style.PaperBaseHex, Color.FromRgb(225, 204, 166));
        var hiCol = ParseColor(style.PaperHighlightHex, Color.FromRgb(236, 220, 192));
        var vigCol = ParseColor(style.PaperEdgeVignetteHex, Color.FromRgb(174, 139, 91));

        // Precompute a handful of subtle organic tea/water-aging stains
        var rng = new Random(seed ^ 0x5A3C91);
        const int stainCount = 7;
        double[] stX = new double[stainCount];
        double[] stY = new double[stainCount];
        double[] stR = new double[stainCount];
        double[] stStr = new double[stainCount];
        for (int i = 0; i < stainCount; i++)
        {
            // Favor margins & corners so the map center stays clean and legible
            bool edge = i < 5;
            stX[i] = edge ? (rng.NextDouble() < 0.5 ? rng.NextDouble() * 0.22 : 0.78 + rng.NextDouble() * 0.22) : (0.2 + rng.NextDouble() * 0.6);
            stY[i] = rng.NextDouble();
            stR[i] = 0.08 + rng.NextDouble() * 0.14;
            stStr[i] = 0.06 + rng.NextDouble() * 0.08;
        }

        double invW = 1.0 / Math.Max(1, totalW);
        double invH = 1.0 / Math.Max(1, totalH);
        int s1 = seed + 17;
        int s2 = seed + 131;
        int s3 = seed + 503;

        Parallel.For(0, tileH, ty =>
        {
            int py = offsetY + ty;
            double v = py * invH;
            double dv = (v - 0.5) * 2.0;
            double creaseH = showCreases ? Math.Exp(-Math.Pow((v - 0.502) * 210.0, 2.0)) : 0.0;
            int rowOff = ty * tileW * 4;

            for (int tx = 0; tx < tileW; tx++)
            {
                int px = offsetX + tx;
                double u = px * invW;
                double du = (u - 0.5) * 2.0;

                // Broad warm parchment clouding + subtle aged grain
                double nBroad = ValueNoise(u * 6.5, v * 4.5, s1);
                double nMid = ValueNoise(u * 26.0, v * 17.0, s2);
                double nFine = ValueNoise(u * 130.0, v * 85.0, s3);

                // Subtle cross-woven kraft paper pulp fibers
                double fiberH = ValueNoise(u * 48.0, v * 280.0, s1 + 77);
                double fiberV = ValueNoise(u * 320.0, v * 45.0, s2 + 91);
                double grain = (nBroad * 0.48 + nMid * 0.24 + nFine * 0.14 + fiberH * 0.08 + fiberV * 0.06);

                // Micro pixel-level paper tooth
                double tooth = (Hash01(px * 3 + seed, py * 5 - seed) - 0.5) * 0.035;

                // Blend highlight & base kraft paper
                double tPaper = Math.Clamp(grain + tooth, 0.0, 1.0);
                double r = baseCol.R + (hiCol.R - baseCol.R) * tPaper;
                double g = baseCol.G + (hiCol.G - baseCol.G) * tPaper;
                double b = baseCol.B + (hiCol.B - baseCol.B) * tPaper;

                // Organic cloud-warped antique parchment blotches (never geometric circles!)
                double stainWarp = Fbm(u * 5.5 + 1.7, v * 4.2 + 3.1, s1 + 211, 3);
                double stainAcc = 0.0;
                for (int k = 0; k < stainCount; k++)
                {
                    double dx = (u - stX[k]) * 1.35 + (stainWarp - 0.5) * 0.18;
                    double dy = (v - stY[k]) + (nBroad - 0.5) * 0.16;
                    double d = Math.Sqrt(dx * dx + dy * dy);
                    double rad = stR[k] * (0.65 + 0.85 * stainWarp);
                    if (d < rad)
                    {
                        double fall = 1.0 - d / rad;
                        fall = fall * fall;
                        stainAcc += stStr[k] * fall * 0.65;
                    }
                }

                // Antique darkened vignette along parchment borders
                double edgeDist = Math.Max(Math.Abs(du), Math.Abs(dv));
                double radial = Math.Sqrt(du * du * 0.72 + dv * dv * 0.72);
                double vig = Math.Clamp((radial - 0.52) * 0.52 + Math.Max(0, edgeDist - 0.86) * 1.45, 0.0, 0.62);

                double darken = Math.Clamp(vig + stainAcc, 0.0, 0.75);
                r = r * (1.0 - darken) + vigCol.R * darken;
                g = g * (1.0 - darken) + vigCol.G * darken;
                b = b * (1.0 - darken) + vigCol.B * darken;

                // Vintage center fold creases (vertical + horizontal)
                if (showCreases)
                {
                    double creaseV = Math.Exp(-Math.Pow((u - 0.499) * 310.0, 2.0));
                    double crease = Math.Max(creaseV, creaseH) * 0.14;
                    // Subtle highlight ridge right beside the fold shadow
                    double creaseHi = Math.Max(
                        Math.Exp(-Math.Pow((u - 0.5015) * 340.0, 2.0)),
                        Math.Exp(-Math.Pow((v - 0.5045) * 240.0, 2.0))) * 0.06;
                    r = r * (1.0 - crease) + 255.0 * creaseHi;
                    g = g * (1.0 - crease) + 245.0 * creaseHi;
                    b = b * (1.0 - crease) + 225.0 * creaseHi;
                }

                int idx = rowOff + tx * 4;
                bgra[idx] = (byte)Math.Clamp(b, 0, 255);
                bgra[idx + 1] = (byte)Math.Clamp(g, 0, 255);
                bgra[idx + 2] = (byte)Math.Clamp(r, 0, 255);
                bgra[idx + 3] = 255;
            }
        });
    }

    // ==================== FRACTAL CHISEL LANDMASS BRUSH ====================
    public static void ApplyLandBrush(
        byte[] landField, int gw, int gh,
        double worldX, double worldY,
        double radiusWorld, bool raiseLand, double roughness, int seed)
    {
        double scaleX = (gw - 1) / ParchmentMap.LogicalWidth;
        double scaleY = (gh - 1) / ParchmentMap.LogicalHeight;
        double cx = worldX * scaleX;
        double cy = worldY * scaleY;
        double rx = Math.Max(1.1, radiusWorld * scaleX);
        double ry = Math.Max(1.1, radiusWorld * scaleY);

        int x0 = Math.Max(2, (int)Math.Floor(cx - rx * 1.55));
        int x1 = Math.Min(gw - 3, (int)Math.Ceiling(cx + rx * 1.55));
        int y0 = Math.Max(2, (int)Math.Floor(cy - ry * 1.55));
        int y1 = Math.Min(gh - 3, (int)Math.Ceiling(cy + ry * 1.55));

        // Resolution-independent world-space ridged fractal noise carves crisp Tolkien fjords & rocky capes
        // without inflating repeated strokes into smooth rounded blobs!
        double roughNorm = Math.Clamp(roughness, 0.0, 1.0);
        double roughAmp = roughNorm * 0.84;
        double invScaleX = 1.0 / scaleX;
        double invScaleY = 1.0 / scaleY;

        for (int y = y0; y <= y1; y++)
        {
            double wy = y * invScaleY;
            int rowOff = y * gw;
            for (int x = x0; x <= x1; x++)
            {
                double dx = (x - cx) / rx;
                double dy = (y - cy) / ry;
                double dist = Math.Sqrt(dx * dx + dy * dy);
                if (dist > 1.52) continue;

                double wx = x * invScaleX;
                // Multi-octave world-space domain warp + ridged rocky indentation
                double nMacro = Fbm(wx * 0.024, wy * 0.024, seed + 41, 4);
                double nMid   = ValueNoise(wx * 0.072, wy * 0.072, seed + 197);
                double nRidge = 1.0 - Math.Abs(ValueNoise(wx * 0.135, wy * 0.135, seed + 409) - 0.5) * 2.0;
                double nFine  = ValueNoise(wx * 0.24, wy * 0.24, seed + 733);

                double edgeMod = (nMacro * 0.44 + nMid * 0.24 + nRidge * 0.20 + nFine * 0.12 - 0.50) * 2.0 * roughAmp;
                double effDist = dist + edgeMod;
                if (effDist >= 1.0) continue;

                double falloff = Math.Clamp(1.0 - effDist, 0.0, 1.0);
                // Steeper chisel rim keeps jagged coastlines crisp instead of soft mushy slopes
                double shaped = Math.Pow(falloff, 0.65);

                int idx = rowOff + x;
                double cur = landField[idx];

                if (raiseLand)
                {
                    // Target height ceiling prevents repeated brushing from inflating the fractal perimeter into a circle
                    double target = 128.0 + shaped * 120.0;
                    if (target > cur)
                    {
                        double next = cur + (target - cur) * 0.62;
                        landField[idx] = (byte)Math.Clamp(Math.Round(next), 0, 255);
                    }
                }
                else
                {
                    double target = 128.0 - shaped * 120.0;
                    if (target < cur)
                    {
                        double next = cur + (target - cur) * 0.62;
                        landField[idx] = (byte)Math.Clamp(Math.Round(next), 0, 255);
                    }
                }
            }
        }
    }

    /// <summary>
    /// Removes accidental tiny enclosed water holes inside continents (eliminating ugly stray black rings)
    /// and removes 1-3 cell stray noise specks while preserving intentional inland seas and offshore islands.
    /// </summary>
    public static void CleanLandFieldTopology(byte[] landField, int gw, int gh, int minEnclosedLakeCells = 54, int minIsletCells = 4)
    {
        int n = gw * gh;
        var visited = new bool[n];
        var queue = new Queue<int>(4096);

        // 1. Flood-fill open ocean from map borders
        for (int x = 0; x < gw; x++)
        {
            if (landField[x] < 128 && !visited[x]) { visited[x] = true; queue.Enqueue(x); }
            int bot = (gh - 1) * gw + x;
            if (landField[bot] < 128 && !visited[bot]) { visited[bot] = true; queue.Enqueue(bot); }
        }
        for (int y = 0; y < gh; y++)
        {
            int left = y * gw;
            if (landField[left] < 128 && !visited[left]) { visited[left] = true; queue.Enqueue(left); }
            int right = y * gw + gw - 1;
            if (landField[right] < 128 && !visited[right]) { visited[right] = true; queue.Enqueue(right); }
        }

        while (queue.Count > 0)
        {
            int cur = queue.Dequeue();
            int cx = cur % gw;
            int cy = cur / gw;
            if (cx > 0)      { int nb = cur - 1;  if (!visited[nb] && landField[nb] < 128) { visited[nb] = true; queue.Enqueue(nb); } }
            if (cx < gw - 1) { int nb = cur + 1;  if (!visited[nb] && landField[nb] < 128) { visited[nb] = true; queue.Enqueue(nb); } }
            if (cy > 0)      { int nb = cur - gw; if (!visited[nb] && landField[nb] < 128) { visited[nb] = true; queue.Enqueue(nb); } }
            if (cy < gh - 1) { int nb = cur + gw; if (!visited[nb] && landField[nb] < 128) { visited[nb] = true; queue.Enqueue(nb); } }
        }

        // 2. Any unvisited water pocket is an enclosed inland hole; fill small accidental pockets back to land!
        var pocket = new List<int>(128);
        for (int i = 0; i < n; i++)
        {
            if (landField[i] < 128 && !visited[i])
            {
                pocket.Clear();
                visited[i] = true;
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    pocket.Add(cur);
                    int cx = cur % gw;
                    int cy = cur / gw;
                    if (cx > 0)      { int nb = cur - 1;  if (!visited[nb] && landField[nb] < 128) { visited[nb] = true; queue.Enqueue(nb); } }
                    if (cx < gw - 1) { int nb = cur + 1;  if (!visited[nb] && landField[nb] < 128) { visited[nb] = true; queue.Enqueue(nb); } }
                    if (cy > 0)      { int nb = cur - gw; if (!visited[nb] && landField[nb] < 128) { visited[nb] = true; queue.Enqueue(nb); } }
                    if (cy < gh - 1) { int nb = cur + gw; if (!visited[nb] && landField[nb] < 128) { visited[nb] = true; queue.Enqueue(nb); } }
                }

                if (pocket.Count < minEnclosedLakeCells)
                {
                    foreach (int idx in pocket)
                        landField[idx] = 148;
                }
            }
        }

        // 3. Clean tiny 1-3 cell stray land noise specks in open ocean
        Array.Clear(visited, 0, n);
        for (int i = 0; i < n; i++)
        {
            if (landField[i] >= 128 && !visited[i])
            {
                pocket.Clear();
                visited[i] = true;
                queue.Enqueue(i);
                while (queue.Count > 0)
                {
                    int cur = queue.Dequeue();
                    pocket.Add(cur);
                    int cx = cur % gw;
                    int cy = cur / gw;
                    if (cx > 0)      { int nb = cur - 1;  if (!visited[nb] && landField[nb] >= 128) { visited[nb] = true; queue.Enqueue(nb); } }
                    if (cx < gw - 1) { int nb = cur + 1;  if (!visited[nb] && landField[nb] >= 128) { visited[nb] = true; queue.Enqueue(nb); } }
                    if (cy > 0)      { int nb = cur - gw; if (!visited[nb] && landField[nb] >= 128) { visited[nb] = true; queue.Enqueue(nb); } }
                    if (cy < gh - 1) { int nb = cur + gw; if (!visited[nb] && landField[nb] >= 128) { visited[nb] = true; queue.Enqueue(nb); } }
                }

                if (pocket.Count < minIsletCells)
                {
                    foreach (int idx in pocket)
                        landField[idx] = 104;
                }
            }
        }
    }

    // ==================== MARCHING SQUARES + DISTANCE FIELD RIPPLES + LAND MICRO-TEXTURE ====================
    public static CachedTerrainVectors ExtractTerrainVectors(ParchmentMap map, byte[] landField)
    {
        int gw = map.GridWidth;
        int gh = map.GridHeight;
        double cellW = ParchmentMap.LogicalWidth / (gw - 1);
        double cellH = ParchmentMap.LogicalHeight / (gh - 1);
        float scaleNorm = (float)(6.7 / Math.Max(1.0, cellW));

        // Eliminate accidental tiny inland black holes & stray noise specks before contour extraction
        var cleaned = (byte[])landField.Clone();
        int minLake = Math.Max(85, (int)Math.Round(96.0 * (gw * gh) / (240.0 * 150.0)));
        int minIslet = Math.Max(3, (int)Math.Round(3.0 * (gw * gh) / (240.0 * 150.0)));
        CleanLandFieldTopology(cleaned, gw, gh, minLake, minIslet);

        var height = new float[gw * gh];
        for (int i = 0; i < height.Length; i++)
            height[i] = cleaned[i];

        // 1. Razor-sharp Tolkien-grade fractal jagged coastlines (multi-octave rocky capes & fjord crags!)
        var rawCoast = ExtractIsoContours(height, gw, gh, 128.0f, cellW, cellH);
        var smoothCoast = rawCoast
            .Where(c => c.Count >= 4)
            .Select(c => RefineFractalCoastline(c, map.Seed, cragAmp: 3.15, microAmp: 1.05))
            .ToList();

        // 2. Signed Chamfer Distance Field for concentric sea ripples & inner relief shading
        ComputeSignedDistanceField(cleaned, gw, gh, out var seaDist, out var landDist);

        // 3. Inner shore highlight & 3-tier sculpted highland relief wash contours (gives terrain natural 3D volume!)
        var innerRaw = ExtractIsoContours(landDist, gw, gh, 1.35f * scaleNorm, cellW, cellH);
        var innerSmooth = innerRaw
            .Where(c => c.Count >= 4)
            .Select(c => SmoothAndWobble(c, map.Seed + 3, wobbleAmp: 0.90, fineJagAmp: 0.30, iterations: 1))
            .ToList();

        var highlandRaw = ExtractIsoContours(height, gw, gh, 156.0f, cellW, cellH);
        var highlandSmooth = highlandRaw
            .Where(c => c.Count >= 6)
            .Select(c => SmoothAndWobble(c, map.Seed + 7, wobbleAmp: 1.2, fineJagAmp: 0.0, iterations: 1))
            .ToList();

        var highlandMidRaw = ExtractIsoContours(height, gw, gh, 178.0f, cellW, cellH);
        var highlandMidSmooth = highlandMidRaw
            .Where(c => c.Count >= 6)
            .Select(c => SmoothAndWobble(c, map.Seed + 13, wobbleAmp: 1.0, fineJagAmp: 0.0, iterations: 1))
            .ToList();

        var ridgeCoreRaw = ExtractIsoContours(height, gw, gh, 198.0f, cellW, cellH);
        var ridgeCoreSmooth = ridgeCoreRaw
            .Where(c => c.Count >= 6)
            .Select(c => SmoothAndWobble(c, map.Seed + 19, wobbleAmp: 0.9, fineJagAmp: 0.0, iterations: 1))
            .ToList();

        // 4. Three tight, delicate concentric hand-drawn sea ripple rings echoing the jagged coast
        var r1 = ExtractIsoContours(seaDist, gw, gh, 0.56f * scaleNorm, cellW, cellH)
            .Where(c => c.Count >= 4)
            .Select(c => SmoothAndWobble(c, map.Seed + 11, wobbleAmp: 1.05, fineJagAmp: 0.38, iterations: 1))
            .ToList();

        var r2 = ExtractIsoContours(seaDist, gw, gh, 1.20f * scaleNorm, cellW, cellH)
            .Where(c => c.Count >= 4)
            .Select(c => SmoothAndWobble(c, map.Seed + 23, wobbleAmp: 0.78, fineJagAmp: 0.24, iterations: 1))
            .ToList();

        var r3 = ExtractIsoContours(seaDist, gw, gh, 1.96f * scaleNorm, cellW, cellH)
            .Where(c => c.Count >= 4)
            .Select(c => SmoothAndWobble(c, map.Seed + 37, wobbleAmp: 0.52, fineJagAmp: 0.14, iterations: 1))
            .ToList();

        // 5. Clean organic parchment landmass (no stray coastal/slope ticks or crude straight-line dashes)
        //    textured exclusively with our 6 bespoke hand-drawn miniature meadow grass sprites.
        var grassPlacements = BuildPlainGrassPlacements(cleaned, landDist, gw, gh, cellW, cellH, map.Seed);

        return new CachedTerrainVectors
        {
            Coastlines = smoothCoast,
            InnerShoreContours = innerSmooth,
            HighlandContours = highlandSmooth,
            HighlandContoursMid = highlandMidSmooth,
            RidgeCoreContours = ridgeCoreSmooth,
            RippleRing1 = r1,
            RippleRing2 = r2,
            RippleRing3 = r3,
            PlainGrassPlacements = grassPlacements
        };
    }

    /// <summary>
    /// Checks whether a stamp's full silhouette footprint (center, left/right base, mid slopes, upper shoulders & summit)
    /// lies strictly inside land — guaranteeing mountains & forests NEVER overhang coastlines or sea ripples!
    /// </summary>
    public static bool IsStampFootprintInsideLand(
        byte[] landField, int gw, int gh,
        double x, double y, double width, double height, double anchorYRatio, double marginPx = 3.5)
    {
        if (landField.Length < gw * gh) return true;
        double scaleX = (gw - 1) / ParchmentMap.LogicalWidth;
        double scaleY = (gh - 1) / ParchmentMap.LogicalHeight;

        bool IsLand(double wx, double wy)
        {
            int gx = Math.Clamp((int)Math.Round(wx * scaleX), 0, gw - 1);
            int gy = Math.Clamp((int)Math.Round(wy * scaleY), 0, gh - 1);
            return landField[gy * gw + gx] >= 128;
        }

        double hw = width * 0.43 + marginPx;
        double baseDrop = height * (1.0 - anchorYRatio) * 0.35 + marginPx * 0.6;
        double midUp = height * anchorYRatio * 0.38;
        double topUp = height * anchorYRatio * 0.78 + marginPx * 0.5;

        return IsLand(x, y)
            && IsLand(x - hw, y + baseDrop)
            && IsLand(x + hw, y + baseDrop)
            && IsLand(x - hw * 0.82, y - midUp)
            && IsLand(x + hw * 0.82, y - midUp)
            && IsLand(x - hw * 0.36, y - topUp * 0.88)
            && IsLand(x + hw * 0.36, y - topUp * 0.88)
            && IsLand(x, y - topUp);
    }

    /// <summary>
    /// Scatters our 6 bespoke hand-drawn medieval meadow grass &amp; gentle hill-wisp sprites organically
    /// across open landmass plains (pure internal landmass backdrop — never clutters the brush palette!).
    /// </summary>
    private static List<TerrainGrassPlacement> BuildPlainGrassPlacements(
        byte[] field, float[] landDist, int gw, int gh, double cellW, double cellH, int seed)
    {
        var list = new List<TerrainGrassPlacement>(560);
        var rng = new Random(seed ^ 0x4E81B5);
        double pxPerCell = (cellW + cellH) * 0.5;
        int gridStep = Math.Max(3, (int)Math.Round(21.0 / Math.Max(1.0, pxPerCell)));

        // Logical widths calibrated to sit delicately below miniature 17-23px trees (~9-20px wide)
        double[] baseWidths = [11.0, 14.0, 12.0, 12.0, 19.0, 16.5];

        for (int gy = gridStep; gy < gh - gridStep; gy += gridStep)
        {
            for (int gx = gridStep; gx < gw - gridStep; gx += gridStep)
            {
                int idx = gy * gw + gx;
                if (field[idx] < 134 || landDist[idx] * pxPerCell < 12.0) continue;

                double patch = Fbm(gx * cellW * 0.016, gy * cellH * 0.016, seed + 2213, 2);
                if (rng.NextDouble() > 0.34 + patch * 0.48) continue;

                double wx = (gx + (rng.NextDouble() - 0.5) * gridStep * 0.94) * cellW;
                double wy = (gy + (rng.NextDouble() - 0.5) * gridStep * 0.94) * cellH;
                if (wx < 56 || wx > ParchmentMap.LogicalWidth - 56 || wy < 56 || wy > ParchmentMap.LogicalHeight - 56)
                    continue;

                // Favor delicate meadow tufts (0-3) across plains and rolling/wetland wisps (4-5) occasionally
                int variant = rng.NextDouble() < 0.76 ? rng.Next(0, 4) : rng.Next(4, 6);
                double width = baseWidths[variant] * (0.78 + rng.NextDouble() * 0.42);
                double opacity = 0.60 + rng.NextDouble() * 0.25;
                list.Add(new TerrainGrassPlacement(wx, wy, variant, width, rng.NextDouble() < 0.5, opacity));
            }
        }
        return list;
    }

    internal static void ComputeSignedDistanceField(byte[] land, int gw, int gh, out float[] seaDist, out float[] landDist)
    {
        const float inf = 999f;
        seaDist = new float[gw * gh];
        landDist = new float[gw * gh];

        for (int i = 0; i < land.Length; i++)
        {
            bool isLand = land[i] >= 128;
            seaDist[i] = isLand ? 0f : inf;
            landDist[i] = isLand ? inf : 0f;
        }

        ChamferPass(seaDist, gw, gh);
        ChamferPass(landDist, gw, gh);

        // Light 3x3 box blur on seaDist makes outer ripple curves gracefully bridge narrow fjords
        SmoothField(seaDist, gw, gh);
        SmoothField(landDist, gw, gh);
    }

    private static void ChamferPass(float[] d, int gw, int gh)
    {
        const float ortho = 1.0f;
        const float diag = 1.414f;

        for (int y = 0; y < gh; y++)
        {
            int row = y * gw;
            for (int x = 0; x < gw; x++)
            {
                float v = d[row + x];
                if (v == 0f) continue;
                if (x > 0) v = Math.Min(v, d[row + x - 1] + ortho);
                if (y > 0)
                {
                    int pr = (y - 1) * gw;
                    v = Math.Min(v, d[pr + x] + ortho);
                    if (x > 0) v = Math.Min(v, d[pr + x - 1] + diag);
                    if (x < gw - 1) v = Math.Min(v, d[pr + x + 1] + diag);
                }
                d[row + x] = v;
            }
        }

        for (int y = gh - 1; y >= 0; y--)
        {
            int row = y * gw;
            for (int x = gw - 1; x >= 0; x--)
            {
                float v = d[row + x];
                if (v == 0f) continue;
                if (x < gw - 1) v = Math.Min(v, d[row + x + 1] + ortho);
                if (y < gh - 1)
                {
                    int nr = (y + 1) * gw;
                    v = Math.Min(v, d[nr + x] + ortho);
                    if (x > 0) v = Math.Min(v, d[nr + x - 1] + diag);
                    if (x < gw - 1) v = Math.Min(v, d[nr + x + 1] + diag);
                }
                d[row + x] = v;
            }
        }
    }

    private static void SmoothField(float[] f, int gw, int gh)
    {
        var copy = (float[])f.Clone();
        for (int y = 1; y < gh - 1; y++)
        {
            int r = y * gw;
            for (int x = 1; x < gw - 1; x++)
            {
                f[r + x] = (
                    copy[r - gw + x - 1] + copy[r - gw + x] * 2 + copy[r - gw + x + 1] +
                    copy[r + x - 1] * 2 + copy[r + x] * 4 + copy[r + x + 1] * 2 +
                    copy[r + gw + x - 1] + copy[r + gw + x] * 2 + copy[r + gw + x + 1]
                ) / 16f;
            }
        }
    }

    private static List<List<Point>> ExtractIsoContours(
        float[] field, int gw, int gh, float iso, double cellW, double cellH)
    {
        var segments = new List<(Point A, Point B)>(2048);

        for (int y = 0; y < gh - 1; y++)
        {
            int r0 = y * gw;
            int r1 = (y + 1) * gw;
            for (int x = 0; x < gw - 1; x++)
            {
                float tl = field[r0 + x];
                float tr = field[r0 + x + 1];
                float br = field[r1 + x + 1];
                float bl = field[r1 + x];

                int mask = 0;
                if (tl >= iso) mask |= 8;
                if (tr >= iso) mask |= 4;
                if (br >= iso) mask |= 2;
                if (bl >= iso) mask |= 1;

                if (mask == 0 || mask == 15) continue;

                Point Top() => new((x + Interp(tl, tr, iso)) * cellW, y * cellH);
                Point Right() => new((x + 1) * cellW, (y + Interp(tr, br, iso)) * cellH);
                Point Bottom() => new((x + Interp(bl, br, iso)) * cellW, (y + 1) * cellH);
                Point Left() => new(x * cellW, (y + Interp(tl, bl, iso)) * cellH);

                switch (mask)
                {
                    case 1:  segments.Add((Left(), Bottom())); break;
                    case 2:  segments.Add((Bottom(), Right())); break;
                    case 3:  segments.Add((Left(), Right())); break;
                    case 4:  segments.Add((Top(), Right())); break;
                    case 5:
                        segments.Add((Left(), Top()));
                        segments.Add((Bottom(), Right()));
                        break;
                    case 6:  segments.Add((Top(), Bottom())); break;
                    case 7:  segments.Add((Left(), Top())); break;
                    case 8:  segments.Add((Top(), Left())); break;
                    case 9:  segments.Add((Top(), Bottom())); break;
                    case 10:
                        segments.Add((Top(), Right()));
                        segments.Add((Left(), Bottom()));
                        break;
                    case 11: segments.Add((Top(), Right())); break;
                    case 12: segments.Add((Left(), Right())); break;
                    case 13: segments.Add((Bottom(), Right())); break;
                    case 14: segments.Add((Left(), Bottom())); break;
                }
            }
        }

        return StitchSegments(segments);
    }

    private static double Interp(float a, float b, float iso)
    {
        float denom = b - a;
        if (Math.Abs(denom) < 1e-5f) return 0.5;
        return Math.Clamp((iso - a) / denom, 0.02, 0.98);
    }

    private static List<List<Point>> StitchSegments(List<(Point A, Point B)> segments)
    {
        static long Key(Point p)
        {
            long kx = (long)Math.Round(p.X * 10.0);
            long ky = (long)Math.Round(p.Y * 10.0);
            return (kx << 32) ^ (ky & 0xFFFFFFFFL);
        }

        var adj = new Dictionary<long, List<int>>(segments.Count * 2);
        for (int i = 0; i < segments.Count; i++)
        {
            long ka = Key(segments[i].A);
            long kb = Key(segments[i].B);
            if (!adj.TryGetValue(ka, out var la)) { la = new List<int>(2); adj[ka] = la; }
            la.Add(i);
            if (!adj.TryGetValue(kb, out var lb)) { lb = new List<int>(2); adj[kb] = lb; }
            lb.Add(i);
        }

        var used = new bool[segments.Count];
        var loops = new List<List<Point>>();

        for (int i = 0; i < segments.Count; i++)
        {
            if (used[i]) continue;
            used[i] = true;

            var chain = new List<Point> { segments[i].A, segments[i].B };
            long headKey = Key(chain[0]);
            long tailKey = Key(chain[^1]);

            while (tailKey != headKey)
            {
                if (!adj.TryGetValue(tailKey, out var list)) break;
                int nextSeg = -1;
                foreach (var sIdx in list)
                {
                    if (!used[sIdx]) { nextSeg = sIdx; break; }
                }
                if (nextSeg < 0) break;

                used[nextSeg] = true;
                var seg = segments[nextSeg];
                var nextPt = Key(seg.A) == tailKey ? seg.B : seg.A;
                chain.Add(nextPt);
                tailKey = Key(nextPt);
            }

            if (chain.Count >= 4)
            {
                // Remove duplicate closing point if identical
                if (Key(chain[^1]) == headKey)
                    chain.RemoveAt(chain.Count - 1);
                loops.Add(chain);
            }
        }

        return loops;
    }

    /// <summary>
    /// Refines a closed coastline polygon into a razor-sharp Tolkien / 16th-century hand-inked jagged shore:
    /// subdivides segments to ~2.2px (preserving sharp capes instead of Chaikin rounding), applies gentle
    /// anti-staircase relaxation, then displaces along normals with 3-octave ridged &amp; Fbm coastal crag noise.
    /// </summary>
    private static List<Point> RefineFractalCoastline(List<Point> pts, int seed, double cragAmp, double microAmp)
    {
        int n0 = pts.Count;
        if (n0 < 4) return pts;

        // 1. Adaptive linear subdivision so every edge is ~2.2px long (allows crisp high-frequency coastal notches!)
        var sub = new List<Point>(n0 * 2);
        const double maxSegLen = 2.3;
        for (int i = 0; i < n0; i++)
        {
            var a = pts[i];
            var b = pts[(i + 1) % n0];
            sub.Add(a);
            double d = Dist(a.X, a.Y, b.X, b.Y);
            if (d > maxSegLen)
            {
                int steps = Math.Clamp((int)Math.Ceiling(d / maxSegLen), 2, 6);
                for (int s = 1; s < steps; s++)
                {
                    double t = (double)s / steps;
                    sub.Add(new Point(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
                }
            }
        }

        // 2. Very light 1-pass Laplacian relaxation (0.20) only removes 45° grid staircase without rounding capes
        int n = sub.Count;
        var relaxed = new List<Point>(n);
        for (int i = 0; i < n; i++)
        {
            var prev = sub[(i - 1 + n) % n];
            var p = sub[i];
            var next = sub[(i + 1) % n];
            relaxed.Add(new Point(
                p.X * 0.68 + (prev.X + next.X) * 0.16,
                p.Y * 0.68 + (prev.Y + next.Y) * 0.16));
        }

        // 3. Three-octave deterministic world-space crag displacement (fjord coves + ridged rocky notches + fine nib jags)
        // Amplitude attenuates cleanly on tiny islets so small rocks don't self-intersect.
        double isletScale = Math.Clamp((n - 10) / 36.0, 0.30, 1.0);
        var jagged = new List<Point>(n);
        for (int i = 0; i < n; i++)
        {
            var prev = relaxed[(i - 1 + n) % n];
            var p = relaxed[i];
            var next = relaxed[(i + 1) % n];
            double dx = next.X - prev.X;
            double dy = next.Y - prev.Y;
            double len = Math.Sqrt(dx * dx + dy * dy);
            if (len < 1e-4)
            {
                jagged.Add(p);
                continue;
            }
            double nx = -dy / len;
            double ny = dx / len;

            // Oct 1: Natural coastal bay & headland undulation
            double wBay = (Fbm(p.X * 0.046, p.Y * 0.046, seed + 511, 2) - 0.5) * 2.0 * cragAmp;
            // Oct 2: Ridged angular crags (sharp pointy capes & cleft inlets like the reference map!)
            double rawRidge = ValueNoise(p.X * 0.145, p.Y * 0.145, seed + 863);
            double wCrag = ((1.0 - Math.Abs(rawRidge - 0.5) * 2.0) - 0.5) * 2.0 * (cragAmp * 0.58);
            // Oct 3: Fine dip-pen nib micro-serrations visible at 300%-500% zoom
            double wMicro = (ValueNoise(p.X * 0.36, p.Y * 0.36, seed + 1429) - 0.5) * 2.0 * microAmp;

            double disp = (wBay + wCrag + wMicro) * isletScale;
            jagged.Add(new Point(p.X + nx * disp, p.Y + ny * disp));
        }

        return jagged;
    }

    private static List<Point> SmoothAndWobble(List<Point> pts, int seed, double wobbleAmp, double fineJagAmp, int iterations)
    {
        var cur = pts;
        for (int it = 0; it < iterations; it++)
        {
            int n = cur.Count;
            if (n < 3) break;
            var next = new List<Point>(n * 2);
            for (int i = 0; i < n; i++)
            {
                var p0 = cur[i];
                var p1 = cur[(i + 1) % n];
                next.Add(new Point(p0.X * 0.75 + p1.X * 0.25, p0.Y * 0.75 + p1.Y * 0.25));
                next.Add(new Point(p0.X * 0.25 + p1.X * 0.75, p0.Y * 0.25 + p1.Y * 0.75));
            }
            cur = next;
        }

        // Multi-frequency deterministic dip-pen fjord & coastal crag wobble along normals
        if ((wobbleAmp > 0.01 || fineJagAmp > 0.01) && cur.Count >= 4)
        {
            int n = cur.Count;
            var wobbled = new List<Point>(n);
            for (int i = 0; i < n; i++)
            {
                var prev = cur[(i - 1 + n) % n];
                var p = cur[i];
                var next = cur[(i + 1) % n];
                double dx = next.X - prev.X;
                double dy = next.Y - prev.Y;
                double len = Math.Sqrt(dx * dx + dy * dy);
                if (len < 1e-4)
                {
                    wobbled.Add(p);
                    continue;
                }
                double nx = -dy / len;
                double ny = dx / len;
                double wCoarse = (ValueNoise(p.X * 0.075, p.Y * 0.075, seed + 511) - 0.5) * 2.0 * wobbleAmp;
                double wFine = fineJagAmp > 0.01
                    ? (ValueNoise(p.X * 0.24, p.Y * 0.24, seed + 977) - 0.5) * 2.0 * fineJagAmp
                    : 0.0;
                double w = wCoarse + wFine;
                wobbled.Add(new Point(p.X + nx * w, p.Y + ny * w));
            }
            return wobbled;
        }

        return cur;
    }

    // ==================== ONE-CLICK MEDIEVAL FANTASY CONTINENT GENERATOR ====================
    public static byte[] GenerateFantasyMap(ParchmentMap map, string template, int seed, bool populateFeatures = true)
        => FantasyMapGenerator.Generate(map, template, seed, populateFeatures);

    // ==================== MULTI-LAYER SCENE COMPOSITION (WPF 60FPS + 8X PNG + TRUE SVG) ====================
    private const double InnerFrameClip = 31.5;

    /// <summary>Full scene render used by 4x/6x/8x PNG and SVG export (composes all 3 layers in order).</summary>
    public static void RenderVectorScene(
        IMapVectorRenderer r,
        ParchmentMap map,
        CachedTerrainVectors terrain,
        MapStylePack style,
        bool drawPaperBackdropForSvg = false)
    {
        RenderTerrainBackdropLayer(r, map, terrain, style, drawPaperBackdropForSvg);
        RenderContentLayer(r, map, style, terrain);
        RenderChromeLayer(r, map, style);
    }

    /// <summary>Layer 1 (Static Terrain Cache): Rhumb lines, sea ripples, landmass wash, coastal hachures, land micro-texture & fine dip-pen coastlines.</summary>
    public static void RenderTerrainBackdropLayer(
        IMapVectorRenderer r,
        ParchmentMap map,
        CachedTerrainVectors terrain,
        MapStylePack style,
        bool drawPaperBackdropForSvg = false)
    {
        double w = ParchmentMap.LogicalWidth;
        double h = ParchmentMap.LogicalHeight;

        if (drawPaperBackdropForSvg)
        {
            r.DrawRect(0, 0, w, h, style.PaperBaseHex, 1.0, null, 0);
            if (map.ShowPaperCreases)
            {
                r.DrawLine(w * 0.499, 0, w * 0.499, h, style.PaperEdgeVignetteHex, 1.4, 0.22);
                r.DrawLine(0, h * 0.502, w, h * 0.502, style.PaperEdgeVignetteHex, 1.4, 0.22);
            }
        }

        if (map.ShowBorderFrame)
            r.PushClipRect(InnerFrameClip, InnerFrameClip, w - InnerFrameClip * 2, h - InnerFrameClip * 2);

        // 1. Subtle radiating rhumb lines in the sea
        if (map.ShowCompassRose && map.ShowRhumbLines)
            ParchmentStampArt.DrawRhumbLines(r, map.CompassX, map.CompassY, InnerFrameClip, InnerFrameClip, w - InnerFrameClip * 2, h - InnerFrameClip * 2, style);

        // 2. Delicate concentric hand-inked sea ripples (outer to inner)
        if (map.ShowSeaRipples)
        {
            foreach (var ring in terrain.RippleRing3)
                r.DrawPolyline(ring, true, null, 0, style.RippleInkHex, 0.46, 0.19);
            foreach (var ring in terrain.RippleRing2)
                r.DrawPolyline(ring, true, null, 0, style.RippleInkHex, 0.62, 0.33);
            foreach (var ring in terrain.RippleRing1)
                r.DrawPolyline(ring, true, style.CoastShadowHex, 0.11, style.RippleInkHex, 0.80, 0.50);
        }

        // 3. Landmass warm parchment base + inner coastal shadow + 3-tier sculpted highland relief wash
        foreach (var coast in terrain.Coastlines)
            r.DrawPolyline(coast, true, style.LandPaperHex, 0.88, style.CoastShadowHex, 3.8, 0.20);

        foreach (var inner in terrain.InnerShoreContours)
            r.DrawPolyline(inner, true, style.PaperHighlightHex, 0.22, null, 0);

        foreach (var high in terrain.HighlandContours)
            r.DrawPolyline(high, true, style.CoastShadowHex, 0.065, null, 0);
        foreach (var highMid in terrain.HighlandContoursMid)
            r.DrawPolyline(highMid, true, style.CoastShadowHex, 0.085, null, 0);
        foreach (var ridge in terrain.RidgeCoreContours)
            r.DrawPolyline(ridge, true, style.CoastShadowHex, 0.10, null, 0);

        // 4. Bespoke hand-drawn miniature meadow grass backdrop sprites (zero stray ticks or crude straight lines)
        foreach (var g in terrain.PlainGrassPlacements)
        {
            string key = $"terrain_grass_{g.Variant}";
            var bmp = ParchmentStampSprites.GetBitmap(key);
            if (bmp is null || bmp.PixelWidth <= 0) continue;
            double gh = g.Width * ((double)bmp.PixelHeight / bmp.PixelWidth);
            r.PushTransform(g.X, g.Y, g.FlipX ? -1.0 : 1.0, 1.0, 0.0);
            r.DrawSprite(key, -g.Width * 0.5, -gh * 0.80, g.Width, gh, g.Opacity);
            r.PopTransform();
        }

        // 5. Crisp, refined dip-pen coastline (delicate Tolkien-style jagged nib!)
        foreach (var coast in terrain.Coastlines)
            r.DrawPolyline(coast, true, null, 0, style.InkPrimaryHex, 1.28, 0.93);

        if (map.ShowBorderFrame)
            r.PopClip();
    }

    /// <summary>Layer 2 (Content Cache): 2-Pass Coast-Clipped Rivers &amp; Lakes, Dotted Trade Roads, Adaptive Stone Bridges &amp; Y-sorted Stamps.</summary>
    public static void RenderContentLayer(
        IMapVectorRenderer r,
        ParchmentMap map,
        MapStylePack style,
        CachedTerrainVectors? terrain = null)
    {
        double w = ParchmentMap.LogicalWidth;
        double h = ParchmentMap.LogicalHeight;

        if (map.ShowBorderFrame)
            r.PushClipRect(InnerFrameClip, InnerFrameClip, w - InnerFrameClip * 2, h - InnerFrameClip * 2);

        // 0a. Hand-inked antique Faction Territory / Kingdom Frontier layer (toggleable, harmonious watercolor wash + dash-dot border)
        if (map.ShowTerritories && map.Territories is not null && map.Territories.Count > 0)
        {
            RenderFactionTerritories(r, map, terrain, style);
        }

        // 0b. Subtle warm sepia terrain relief apron under mountain ranges so peaks rise naturally from sculpted highlands!
        foreach (var stamp in map.Stamps)
        {
            if (stamp.Kind is "mountain_solo" or "mountain_side" or "mountain_peak" or "mountain_range")
            {
                var (fw, fh) = ParchmentStampSprites.GetLogicalFootprint(stamp.Kind, stamp.Variant, stamp.Scale);
                r.DrawEllipse(stamp.X + fw * 0.04, stamp.Y + fh * 0.02, fw * 0.60, fh * 0.42,
                    style.CoastShadowHex, 0.085, null, 0);
            }
        }

        // 1. Pre-build all river polygons & lake polygons for 2-PASS SEAMLESS WATER FUSION!
        var riverChannels = new List<(List<Point> WaterPoly, List<Point> OuterBankPoly, List<Point> LeftBank, List<Point> RightBank, double EndHalfW)>();
        var roadPolylines = new List<(List<Point> Pts, MapPathItem Path)>();
        var seaRoutes = new List<(List<Point> Pts, MapPathItem Path)>();

        int pathSeedIdx = 0;
        foreach (var path in map.Paths)
        {
            pathSeedIdx++;
            if (path.Points.Count < 2) continue;
            var smooth = BuildRenderPathPoints(path, map.Seed + pathSeedIdx * 97);

            if (path.Kind == "river")
            {
                double startHalfW = path.Tapered ? Math.Max(0.32, path.Width * 0.12) : Math.Max(0.75, path.Width * 0.45);
                double endHalfW = path.Tapered ? Math.Max(1.85, path.Width * 0.90) : Math.Max(1.15, path.Width * 0.56);
                BuildTaperedBanks(smooth, startHalfW, endHalfW, out var lb, out var rb, out var waterPoly);
                BuildTaperedBanks(smooth, startHalfW + 0.90, endHalfW + 0.95, out _, out _, out var bankPoly);
                if (waterPoly.Count >= 4 && bankPoly.Count >= 4)
                    riverChannels.Add((waterPoly, bankPoly, lb, rb, endHalfW));
            }
            else if (path.Kind == "sea_route")
                seaRoutes.Add((smooth, path));
            else
                roadPolylines.Add((smooth, path));
        }

        var smoothLakes = new List<List<Point>>();
        if (map.Lakes is not null)
        {
            foreach (var lakePts in map.Lakes)
            {
                if (lakePts.Count < 4) continue;
                smoothLakes.Add(SmoothAndWobble(lakePts.Select(p => new Point(p.X, p.Y)).ToList(), map.Seed + 71, 1.2, 0.4, 1));
            }
        }

        // 2. Render ALL Rivers & Lakes using 2-PASS UNIFIED FUSION clipped strictly inside continent coastlines!
        //    Pass A draws ALL dark outer bank silhouettes underneath; Pass B draws ALL warm water fills on top —
        //    so ANY overlapping/merging rivers or lake outlets fuse seamlessly with ZERO internal black cross-lines
        //    and ZERO pixels ever sticking out past the coastline!
        if (riverChannels.Count > 0 || smoothLakes.Count > 0)
        {
            bool clipToLand = terrain is not null && terrain.Coastlines.Count > 0;
            if (clipToLand)
                r.PushClipPolygons(terrain!.Coastlines);

            // Pass A: Soft damp outer aura + unified dark-sepia outer riverbank & lake shoreline silhouette
            foreach (var rc in riverChannels)
                r.DrawPolyline(rc.OuterBankPoly, true, style.InkPrimaryHex, 0.88, null, 0);
            foreach (var lk in smoothLakes)
                r.DrawPolyline(lk, true, style.InkPrimaryHex, 0.88, style.InkPrimaryHex, 1.8, 0.88);

            // Pass B: Unified warm antique sepia water fill on top (cleanly erases all interior crossing bank lines!)
            foreach (var rc in riverChannels)
            {
                r.DrawPolyline(rc.WaterPoly, true, "#C6AE87", 1.0, null, 0);
                if (rc.LeftBank.Count >= 3 && rc.EndHalfW >= 1.5)
                {
                    var shadowLine = new List<Point>(rc.LeftBank.Count);
                    for (int i = 0; i < rc.LeftBank.Count; i++)
                    {
                        shadowLine.Add(new Point(
                            rc.LeftBank[i].X * 0.72 + rc.RightBank[i].X * 0.28,
                            rc.LeftBank[i].Y * 0.72 + rc.RightBank[i].Y * 0.28));
                    }
                    r.DrawPolyline(shadowLine, false, null, 0, style.CoastShadowHex, Math.Max(0.60, rc.EndHalfW * 0.30), 0.30);
                }
            }
            foreach (var lk in smoothLakes)
            {
                r.DrawPolyline(lk, true, "#C6AE87", 1.0, null, 0);
                DrawLakeWaterHatching(r, lk, style);
            }

            if (clipToLand)
                r.PopClip();
        }

        // 3. Sea Routes & Antique Fine Dotted Medieval Trade Roads
        foreach (var (pts, path) in seaRoutes)
            r.DrawPolyline(pts, false, null, 0, style.InkSecondaryHex, Math.Max(0.95, path.Width * 0.82), 0.64, [6.0, 4.5]);

        foreach (var (pts, path) in roadPolylines)
        {
            double roadW = Math.Clamp(path.Width * 0.68, 0.78, 1.8);
            r.DrawPolyline(pts, false, null, 0, "#3D2B1C", roadW, 0.84,
                path.IsDashed ? [2.1, 2.4] : null);
        }

        // 4. Legacy Bridges list (if loaded from an older save) rendered using the original upright stone_bridge sprite
        if (map.Bridges is not null)
        {
            foreach (var bridge in map.Bridges)
            {
                ParchmentStampArt.DrawStamp(r, new MapStampItem
                {
                    Kind = "stone_bridge",
                    Variant = 0,
                    X = bridge.X,
                    Y = bridge.Y,
                    Scale = 0.76,
                    Rotation = 0.0,
                    FlipX = false
                }, style);
            }
        }

        // 5. All hand-inked terrain & landmark stamps, Y-sorted for natural foreground occlusion
        foreach (var stamp in map.Stamps.OrderBy(s => s.Y))
        {
            ParchmentStampArt.DrawStamp(r, stamp, style);
        }

        if (map.ShowBorderFrame)
            r.PopClip();
    }

    /// <summary>Layer 3 (Chrome & Labels Cache): Compass Rose, Ancient Calligraphic Labels, Scroll Cartouche & Antique Border.</summary>
    public static void RenderChromeLayer(
        IMapVectorRenderer r,
        ParchmentMap map,
        MapStylePack style)
    {
        double w = ParchmentMap.LogicalWidth;
        double h = ParchmentMap.LogicalHeight;

        if (map.ShowBorderFrame)
            r.PushClipRect(InnerFrameClip, InnerFrameClip, w - InnerFrameClip * 2, h - InnerFrameClip * 2);

        if (map.ShowCompassRose)
            ParchmentStampArt.DrawCompassRose(r, map.CompassX, map.CompassY, map.CompassScale, style, map.CompassVariant);

        foreach (var lbl in map.Labels)
        {
            if (string.IsNullOrWhiteSpace(lbl.Text)) continue;
            string font = lbl.Preset is "Continent" or "Ocean" or "Region" ? style.DisplayFont : style.BodyFont;
            string ink = lbl.Preset == "Ocean" ? style.InkSecondaryHex : style.InkPrimaryHex;
            double op = lbl.Preset == "Ocean" ? 0.80 : 0.94;
            r.DrawText(lbl.Text, lbl.X, lbl.Y, font, lbl.FontSize, lbl.IsBold, lbl.IsItalic,
                lbl.LetterSpacing, ink, op, style.LandPaperHex, 4.4, lbl.Rotation);
        }

        if (map.ShowScrollCartouche)
        {
            ParchmentStampArt.DrawScrollCartouche(
                r, map.CartoucheX, map.CartoucheY, map.CartoucheScale,
                map.CartoucheTitle, map.CartoucheSubtitle, style);
        }

        if (map.ShowBorderFrame)
            r.PopClip();

        if (map.ShowBorderFrame)
            ParchmentStampArt.DrawAntiqueBorderFrame(r, w, h, style);
    }

    /// <summary>
    /// Renders antique 17th-century hand-tinted Faction Territories &amp; Kingdom Frontiers:
    /// - Whisper-soft watercolor wash clipped strictly inside coastlines (never muddies open ocean!)
    /// - Soft translucent border tint halo + crisp hand-wobbled dash-dot cartographic frontier line
    /// </summary>
    private static void RenderFactionTerritories(
        IMapVectorRenderer r, ParchmentMap map, CachedTerrainVectors? terrain, MapStylePack style)
    {
        bool clipLand = terrain is not null && terrain.Coastlines.Count > 0;
        int tIdx = 0;

        foreach (var t in map.Territories)
        {
            tIdx++;
            if (t.Points is null || t.Points.Count < 2) continue;

            string borderHex = string.IsNullOrWhiteSpace(t.BorderColorHex) ? "#7C3A2D" : t.BorderColorHex;
            double washOp = Math.Clamp(t.FillOpacity, 0.0, 0.28);
            var rawPts = t.Points.Select(p => new Point(p.X, p.Y)).ToList();

            if (t.IsClosed && rawPts.Count >= 3)
            {
                var smooth = SmoothAndWobble(rawPts, map.Seed + tIdx * 313, wobbleAmp: 1.45, fineJagAmp: 0.35, iterations: 1);
                if (clipLand)
                {
                    r.PushClipPolygons(terrain!.Coastlines);
                    if (washOp > 0.005)
                        r.DrawPolyline(smooth, true, borderHex, washOp, null, 0);
                    r.DrawPolyline(smooth, true, null, 0, borderHex, 6.2, Math.Min(0.22, washOp + 0.08));
                    r.PopClip();
                }
                else
                {
                    if (washOp > 0.005)
                        r.DrawPolyline(smooth, true, borderHex, washOp, null, 0);
                    r.DrawPolyline(smooth, true, null, 0, borderHex, 6.2, Math.Min(0.22, washOp + 0.08));
                }

                // Antique cartographic dash-dot kingdom frontier
                r.DrawPolyline(smooth, true, null, 0, borderHex, 1.65, 0.74, [7.0, 3.2, 1.8, 3.2]);
            }
            else
            {
                var smooth = SmoothOpenPolyline(rawPts, passes: 1);
                r.DrawPolyline(smooth, false, null, 0, borderHex, 5.4, Math.Min(0.20, washOp + 0.07));
                r.DrawPolyline(smooth, false, null, 0, borderHex, 1.75, 0.78, [7.0, 3.2, 1.8, 3.2]);
            }
        }
    }

    /// <summary>
    /// Renders an authentic 16th-century hand-inked double-bank river (matching reference Fig. 3):
    /// - Hair-thin upstream headwater widening naturally into a warm sepia-water channel (#C6AE87)
    /// - Crisp open dip-pen left &amp; right bank outlines (never closing across the estuary mouth!)
    /// - Subtle inner bank shadow &amp; delicate water ripple highlights on wider lower reaches.
    /// </summary>
    private static void RenderHandInkedDoubleBankRiver(
        IMapVectorRenderer r, IReadOnlyList<Point> pts, double baseWidth, bool tapered, MapStylePack style)
    {
        if (pts.Count < 2) return;

        double startHalfW = tapered ? Math.Max(0.32, baseWidth * 0.12) : Math.Max(0.75, baseWidth * 0.45);
        double endHalfW = tapered ? Math.Max(1.85, baseWidth * 0.92) : Math.Max(1.15, baseWidth * 0.58);

        BuildTaperedBanks(pts, startHalfW, endHalfW, out var leftBank, out var rightBank, out var waterPoly);
        if (waterPoly.Count < 4) return;

        // 1. Subtle outer damp riverbank wash
        r.DrawPolyline(waterPoly, true, style.CoastShadowHex, 0.22, null, 0);

        // 2. Warm antique water channel fill (never solid black tape!)
        r.DrawPolyline(waterPoly, true, "#C6AE87", 0.90, null, 0);

        // 3. Soft inner bank relief shadow along the left/upper bank (light from NW!)
        if (leftBank.Count >= 3 && endHalfW >= 1.5)
        {
            var shadowLine = new List<Point>(leftBank.Count);
            for (int i = 0; i < leftBank.Count; i++)
            {
                // Slightly inset from left bank toward channel center
                shadowLine.Add(new Point(
                    leftBank[i].X * 0.72 + rightBank[i].X * 0.28,
                    leftBank[i].Y * 0.72 + rightBank[i].Y * 0.28));
            }
            r.DrawPolyline(shadowLine, false, null, 0, style.CoastShadowHex, Math.Max(0.65, endHalfW * 0.34), 0.32);
        }

        // 4. Crisp hand-inked dip-pen left & right riverbanks (OPEN at estuary so they blend into coastlines!)
        r.DrawPolyline(leftBank, false, null, 0, style.InkPrimaryHex, 0.92, 0.90);
        r.DrawPolyline(rightBank, false, null, 0, style.InkPrimaryHex, 0.92, 0.90);
    }

    private static void DrawLakeWaterHatching(IMapVectorRenderer r, List<Point> poly, MapStylePack style)
    {
        if (poly.Count < 4) return;
        double minX = poly.Min(p => p.X), maxX = poly.Max(p => p.X);
        double minY = poly.Min(p => p.Y), maxY = poly.Max(p => p.Y);
        double stepY = 3.2;

        for (double y = minY + 3.0; y <= maxY - 3.0; y += stepY)
        {
            var xs = new List<double>(4);
            for (int i = 0; i < poly.Count; i++)
            {
                var a = poly[i];
                var b = poly[(i + 1) % poly.Count];
                if ((a.Y <= y && b.Y > y) || (b.Y <= y && a.Y > y))
                {
                    double t = (y - a.Y) / (b.Y - a.Y);
                    xs.Add(a.X + t * (b.X - a.X));
                }
            }
            xs.Sort();
            for (int k = 0; k + 1 < xs.Count; k += 2)
            {
                double x0 = xs[k] + 3.0;
                double x1 = xs[k + 1] - 3.0;
                if (x1 - x0 < 5.0) continue;
                r.DrawLine(x0, y, x1, y, style.InkSoftHex, 0.45, 0.24);
            }
        }
    }

    /// <summary>
    /// Produces an organically meandering spline from raw control points (even 2-point hand-drawn lines!)
    /// while pinning exact start/end endpoints so rivers &amp; roads never look ruler-straight.
    /// </summary>
    public static List<Point> BuildRenderPathPoints(MapPathItem path, int seed)
    {
        var basePts = path.Points.Select(p => new Point(p.X, p.Y)).ToList();
        if (basePts.Count < 2) return basePts;

        // First resample long straight segments so meandering & splines have rich intermediate vertices
        var resampled = new List<Point> { basePts[0] };
        double maxSeg = path.Kind == "river" ? 11.0 : 14.0;
        for (int i = 0; i < basePts.Count - 1; i++)
        {
            var a = basePts[i];
            var b = basePts[i + 1];
            double d = Dist(a.X, a.Y, b.X, b.Y);
            int sub = Math.Clamp((int)Math.Ceiling(d / maxSeg), 1, 24);
            for (int s = 1; s <= sub; s++)
            {
                double t = (double)s / sub;
                resampled.Add(new Point(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t));
            }
        }

        // Smooth with Chaikin (1 pass) preserving exact endpoints
        var smooth = SmoothOpenPolyline(resampled, passes: 1);

        if (!path.NaturalMeander || path.Kind == "sea_route" || smooth.Count < 4)
            return smooth;

        // Apply multi-frequency deterministic terrain meandering, smoothly tapered to 0 at both endpoints!
        bool isRiver = path.Kind == "river";
        double macroAmp = isRiver ? 6.8 : 3.2;
        double fineAmp = isRiver ? 2.1 : 1.1;
        int n = smooth.Count;
        var outPts = new List<Point>(n) { smooth[0] };

        for (int i = 1; i < n - 1; i++)
        {
            var prev = smooth[i - 1];
            var p = smooth[i];
            var next = smooth[i + 1];
            double tx = next.X - prev.X;
            double ty = next.Y - prev.Y;
            double len = Math.Sqrt(tx * tx + ty * ty);
            if (len < 1e-4) { outPts.Add(p); continue; }

            double nx = -ty / len;
            double ny = tx / len;

            double u = (double)i / (n - 1);
            // Taper smoothly to 0 at start & end so bridges, city gates & river mouths stay anchored!
            double endPin = Math.Sin(Math.Clamp(u, 0, 1) * Math.PI);
            endPin = Math.Pow(endPin, 0.65);

            double w1 = (Fbm(p.X * 0.022, p.Y * 0.022, seed + 131, 2) - 0.5) * 2.0 * macroAmp;
            double w2 = (ValueNoise(p.X * 0.078, p.Y * 0.078, seed + 577) - 0.5) * 2.0 * fineAmp;
            double disp = (w1 + w2) * endPin;
            outPts.Add(new Point(p.X + nx * disp, p.Y + ny * disp));
        }
        outPts.Add(smooth[^1]);
        return outPts;
    }

    private static List<Point> SmoothOpenPolyline(List<Point> pts, int passes)
    {
        if (pts.Count <= 2) return pts;
        for (int pass = 0; pass < passes; pass++)
        {
            var next = new List<Point>(pts.Count * 2) { pts[0] };
            for (int i = 0; i < pts.Count - 1; i++)
            {
                var p0 = pts[i];
                var p1 = pts[i + 1];
                next.Add(new Point(p0.X * 0.75 + p1.X * 0.25, p0.Y * 0.75 + p1.Y * 0.25));
                next.Add(new Point(p0.X * 0.25 + p1.X * 0.75, p0.Y * 0.25 + p1.Y * 0.75));
            }
            next.Add(pts[^1]);
            pts = next;
        }
        return pts;
    }

    private static void BuildTaperedBanks(
        IReadOnlyList<Point> pts, double startHalfW, double endHalfW,
        out List<Point> left, out List<Point> right, out List<Point> closedPoly)
    {
        int n = pts.Count;
        left = new List<Point>(n);
        right = new List<Point>(n);
        double lastNx = 0, lastNy = 1;

        for (int i = 0; i < n; i++)
        {
            double tx, ty;
            if (i == 0) { tx = pts[1].X - pts[0].X; ty = pts[1].Y - pts[0].Y; }
            else if (i == n - 1) { tx = pts[n - 1].X - pts[n - 2].X; ty = pts[n - 1].Y - pts[n - 2].Y; }
            else { tx = pts[i + 1].X - pts[i - 1].X; ty = pts[i + 1].Y - pts[i - 1].Y; }

            double len = Math.Sqrt(tx * tx + ty * ty);
            double nx, ny;
            if (len > 1e-4)
            {
                nx = -ty / len;
                ny = tx / len;
                lastNx = nx;
                lastNy = ny;
            }
            else
            {
                nx = lastNx;
                ny = lastNy;
            }

            double t = (double)i / Math.Max(1, n - 1);
            // Smooth natural widening + gentle estuary flare right before meeting the sea!
            double estuaryFlare = t > 0.82 ? Math.Pow((t - 0.82) / 0.18, 1.8) * endHalfW * 0.42 : 0.0;
            double halfW = startHalfW + (endHalfW - startHalfW) * Math.Pow(t, 0.92) + estuaryFlare;
            left.Add(new Point(pts[i].X + nx * halfW, pts[i].Y + ny * halfW));
            right.Add(new Point(pts[i].X - nx * halfW, pts[i].Y - ny * halfW));
        }

        closedPoly = new List<Point>(n * 2);
        closedPoly.AddRange(left);
        for (int i = n - 1; i >= 0; i--)
            closedPoly.Add(right[i]);
    }

    public static List<Point> SubdivideOpenSpline(IReadOnlyList<MapPoint> src)
    {
        var pts = src.Select(p => new Point(p.X, p.Y)).ToList();
        if (pts.Count <= 2) return pts;

        for (int pass = 0; pass < 2; pass++)
        {
            var next = new List<Point>(pts.Count * 2) { pts[0] };
            for (int i = 0; i < pts.Count - 1; i++)
            {
                var p0 = pts[i];
                var p1 = pts[i + 1];
                next.Add(new Point(p0.X * 0.75 + p1.X * 0.25, p0.Y * 0.75 + p1.Y * 0.25));
                next.Add(new Point(p0.X * 0.25 + p1.X * 0.75, p0.Y * 0.25 + p1.Y * 0.75));
            }
            next.Add(pts[^1]);
            pts = next;
        }
        return pts;
    }

    // ==================== DETERMINISTIC NOISE UTILITIES ====================
    public static double Fbm(double x, double y, int seed, int octaves)
    {
        double sum = 0, amp = 0.5, norm = 0;
        double freq = 1.0;
        for (int i = 0; i < octaves; i++)
        {
            sum += ValueNoise(x * freq, y * freq, seed + i * 101) * amp;
            norm += amp;
            amp *= 0.5;
            freq *= 2.02;
        }
        return sum / Math.Max(1e-6, norm);
    }

    public static double ValueNoise(double x, double y, int seed)
    {
        int x0 = (int)Math.Floor(x);
        int y0 = (int)Math.Floor(y);
        double fx = x - x0;
        double fy = y - y0;
        double u = fx * fx * (3.0 - 2.0 * fx);
        double v = fy * fy * (3.0 - 2.0 * fy);

        double n00 = Hash01(x0, y0, seed);
        double n10 = Hash01(x0 + 1, y0, seed);
        double n01 = Hash01(x0, y0 + 1, seed);
        double n11 = Hash01(x0 + 1, y0 + 1, seed);

        double nx0 = n00 + (n10 - n00) * u;
        double nx1 = n01 + (n11 - n01) * u;
        return nx0 + (nx1 - nx0) * v;
    }

    private static double Hash01(int x, int y, int seed = 0)
    {
        unchecked
        {
            uint h = (uint)(x * 374761393 + y * 668265263 + seed * 1442695041);
            h = (h ^ (h >> 13)) * 1274126177u;
            h ^= h >> 16;
            return (h & 0x00FFFFFFu) / 16777215.0;
        }
    }

    private static double Smoothstep(double edge0, double edge1, double x)
    {
        double t = Math.Clamp((x - edge0) / Math.Max(1e-6, edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private static double Dist(double x1, double y1, double x2, double y2)
        => Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));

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
