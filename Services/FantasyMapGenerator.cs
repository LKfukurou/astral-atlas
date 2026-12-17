using System.Windows;
using StarAtlas.Models;

namespace StarAtlas.Services;

/// <summary>
/// Aesthetic Skeleton + Geographic & Hydrological Fantasy Map Generator:
/// 1) 4 curated high-craft continent skeletons (fjord fingers, sweeping bays, southern gulf, coastal skerries)
/// 2) Tectonic mountain spine chains + foothills dividing the land into natural basins
/// 3) Watershed valley rivers flowing away from mountain ridges with tributaries & forked coastal deltas
/// 4) Climate-driven forest belts (northern/foothill pines, valley broadleaf woods, delta marshes)
/// 5) Civilizational settlement siting (central valley citadel, bay ports, headland lighthouses, valley farms)
/// 6) Terrain-aware A* trade roads curving around mountains/forests + automatic stone arch bridges over rivers
/// 7) Open-ocean maritime composition & collision-free, margin-safe calligraphic typography
/// </summary>
public static class FantasyMapGenerator
{
    private sealed record SettlementInfo(
        string Kind,
        string Role,
        double X,
        double Y,
        double Scale,
        double HitRadius);

    public static byte[] Generate(ParchmentMap map, string template, int seed, bool populateFeatures = true)
    {
        map.Seed = seed;
        map.ContinentTemplate = template;
        map.GridWidth = ParchmentMap.DefaultGridWidth;
        map.GridHeight = ParchmentMap.DefaultGridHeight;

        int gw = map.GridWidth;
        int gh = map.GridHeight;
        var field = new byte[gw * gh];
        var rng = new Random(seed);

        // Subtle organic variation per seed while preserving curated composition
        bool flipH = rng.NextDouble() < 0.30;
        double shiftX = (rng.NextDouble() - 0.5) * 0.045;
        double shiftY = (rng.NextDouble() - 0.5) * 0.035;

        double warpSeedA = seed + 311;
        double warpSeedB = seed + 733;

        for (int y = 0; y < gh; y++)
        {
            double ny = (double)y / (gh - 1);
            for (int x = 0; x < gw; x++)
            {
                double nx = (double)x / (gw - 1);

                // Safe sea margin inside the antique border frame
                double marginX = Math.Min(nx, 1.0 - nx);
                double marginY = Math.Min(ny, 1.0 - ny);
                double edgeMask = Smoothstep(0.055, 0.135, marginX) * Smoothstep(0.072, 0.155, marginY);

                // Strong multi-scale domain warping + jagged coastal fractal crags (eliminates rounded "mitten" lobes!)
                double wx = (ParchmentMapEngine.Fbm(nx * 4.6, ny * 3.4, (int)warpSeedA, 4) - 0.5) * 0.26;
                double wy = (ParchmentMapEngine.Fbm(nx * 4.6 + 11.3, ny * 3.4 + 5.7, (int)warpSeedB, 4) - 0.5) * 0.26;

                double sx = (flipH ? 1.0 - nx : nx) + shiftX + wx * 0.68;
                double sy = ny + shiftY + wy * 0.68;

                double shape = template switch
                {
                    "Archipelago" => ComputeArchipelagoSkeleton(sx, sy, seed),
                    "TwinContinents" => ComputeTwinContinentsSkeleton(sx, sy, seed),
                    "FjordPeninsula" => ComputeFjordRealmSkeleton(sx, sy, seed),
                    _ => ComputeClassicFantasySkeleton(sx, sy, seed)
                };

                // Sharp multi-frequency Tolkien coastal indentation, coves, and jagged rocky crags
                double macro = ParchmentMapEngine.Fbm((nx + wx * 0.6) * 4.8, (ny + wy * 0.6) * 3.6, seed + 17, 4);
                double bayCarve = ParchmentMapEngine.Fbm(nx * 12.5, ny * 9.0, seed + 97, 4);
                double cragFine = ParchmentMapEngine.Fbm(nx * 26.0, ny * 18.0, seed + 251, 3);
                double ridgeJag = Math.Abs(ParchmentMapEngine.Fbm(nx * 9.5, ny * 7.2, seed + 523, 3) - 0.5) * 2.0;

                double elev = (shape * 0.50 + macro * 0.22 + bayCarve * 0.20 + cragFine * 0.11 - (1.0 - ridgeJag) * 0.08 - 0.03) * edgeMask;

                // Carve authentic offshore coastal skerries & rocky islets right outside jagged capes
                if (shape is > 0.12 and < 0.42 && edgeMask > 0.55)
                {
                    double skerry = ParchmentMapEngine.Fbm(nx * 29.0, ny * 21.0, seed + 1601, 3);
                    if (skerry > 0.685)
                        elev = Math.Max(elev, (0.375 + (skerry - 0.685) * 0.95) * edgeMask);
                }

                // Keep lower-left scroll cartouche corner cleanly open ocean
                double dCart = Math.Sqrt(Math.Pow((nx - 0.145) * 1.45, 2) + Math.Pow((ny - 0.875) * 2.0, 2));
                if (dCart < 0.23) elev *= Smoothstep(0.085, 0.23, dCart);

                // Keep lower-center/right compass pocket open sea (reference map composition!)
                double compAnchorX = flipH ? 0.42 : 0.61;
                double dComp = Math.Sqrt(Math.Pow((nx - compAnchorX) * 1.65, 2) + Math.Pow((ny - 0.84) * 1.95, 2));
                if (dComp < 0.195) elev *= Smoothstep(0.075, 0.195, dComp);

                int val = (int)Math.Clamp(elev * 375.0, 0, 255);
                field[y * gw + x] = (byte)val;
            }
        }

        // Strict border ocean ring
        for (int x = 0; x < gw; x++)
        {
            field[x] = 0;
            field[gw + x] = 0;
            field[(gh - 1) * gw + x] = 0;
            field[(gh - 2) * gw + x] = 0;
        }
        for (int y = 0; y < gh; y++)
        {
            field[y * gw] = 0;
            field[y * gw + 1] = 0;
            field[y * gw + gw - 1] = 0;
            field[y * gw + gw - 2] = 0;
        }

        // Clean accidental inland black holes & tiny 1-4 cell specks
        int minLake = Math.Max(85, (int)Math.Round(96.0 * (gw * gh) / (240.0 * 150.0)));
        int minIslet = Math.Max(5, (int)Math.Round(5.0 * (gw * gh) / (240.0 * 150.0)));
        ParchmentMapEngine.CleanLandFieldTopology(field, gw, gh, minLake, minIslet);
        map.EncodeLandField(field);

        if (populateFeatures)
            PopulateGeographically(map, field, rng, flipH);

        return field;
    }

    // ==================== 4 CURATED AESTHETIC CONTINENT SKELETONS ====================

    /// <summary>
    /// Signature medieval fantasy continent inspired by the reference atlas:
    /// dramatic northwest fjord fingers, broad central heartland, deep southern bay,
    /// sweeping northeastern & southeastern capes, and sheltered inner coves.
    /// </summary>
    private static double ComputeClassicFantasySkeleton(double x, double y, int seed)
    {
        // Core central heartland (broad cohesive landmass without balloon-like detached lobes)
        double main = Lobe(x, y, 0.49, 0.45, 0.34, 0.28);

        // Dramatic incised NW fjord peninsula (radiating rocky fjord fingers like the reference map!)
        double nwBase = Lobe(x, y, 0.24, 0.31, 0.16, 0.17);
        if (nwBase > 0.05)
        {
            double ang = Math.Atan2(y - 0.37, x - 0.32);
            double fingerWave = Math.Sin(ang * 13.0 + (seed % 19) * 0.4) * 0.5 + 0.5;
            double radDist = Math.Sqrt(Math.Pow((x - 0.32) * 1.45, 2) + Math.Pow((y - 0.37) * 1.45, 2));
            double fjordIncision = Smoothstep(0.06, 0.20, radDist) * (1.0 - fingerWave) * 0.42;
            nwBase = Math.Max(0, nwBase - fjordIncision);
        }

        // Southwest rocky headland + connected south-central cape (never detached into a smooth oval!)
        double swCape = Lobe(x, y, 0.27, 0.59, 0.15, 0.14);
        double sCape = Lobe(x, y, 0.42, 0.68, 0.13, 0.14);

        // Northern rugged promontories + sweeping northeastern & southeastern capes
        double northWestPeak = Lobe(x, y, 0.44, 0.26, 0.13, 0.14);
        double northEastPeak = Lobe(x, y, 0.65, 0.24, 0.13, 0.14);
        double eastCore = Lobe(x, y, 0.74, 0.47, 0.19, 0.21);
        double neHorn = Lobe(x, y, 0.82, 0.28, 0.11, 0.14);
        double seCape = Lobe(x, y, 0.80, 0.68, 0.11, 0.17);

        double land = SmoothMax(main, nwBase, 0.08);
        land = SmoothMax(land, swCape, 0.08);
        land = SmoothMax(land, sCape, 0.09);
        land = SmoothMax(land, northWestPeak, 0.08);
        land = SmoothMax(land, northEastPeak, 0.08);
        land = SmoothMax(land, eastCore, 0.09);
        land = SmoothMax(land, neHorn, 0.07);
        land = SmoothMax(land, seCape, 0.08);

        // Carve signature deep bays & sounds for dramatic Tolkien silhouette!
        double southGulf = Lobe(x, y, 0.62, 0.77, 0.16, 0.21);
        double northSound = Lobe(x, y, 0.55, 0.21, 0.065, 0.15);
        double westBay = Lobe(x, y, 0.23, 0.47, 0.09, 0.068);
        double eastInlet = Lobe(x, y, 0.74, 0.29, 0.06, 0.11);

        land -= southGulf * 0.68;
        land -= northSound * 0.46;
        land -= westBay * 0.42;
        land -= eastInlet * 0.34;

        return Math.Clamp(land, 0.0, 1.0);
    }

    private static double ComputeTwinContinentsSkeleton(double x, double y, int seed)
    {
        // Two rich, cohesive continents separated by a dramatic winding strait!
        double westMain = Lobe(x, y, 0.28, 0.46, 0.23, 0.32);
        double westNorth = Lobe(x, y, 0.24, 0.25, 0.15, 0.15);
        double westSouth = Lobe(x, y, 0.33, 0.68, 0.14, 0.14);

        double eastMain = Lobe(x, y, 0.75, 0.47, 0.22, 0.31);
        double eastNorth = Lobe(x, y, 0.78, 0.25, 0.14, 0.16);
        double eastSouth = Lobe(x, y, 0.76, 0.71, 0.14, 0.15);

        // Stepping-stone island in the central strait
        double straitIsle = Lobe(x, y, 0.52, 0.42 + ((seed % 7) - 3) * 0.022, 0.075, 0.07);

        double land = SmoothMax(westMain, SmoothMax(westNorth, westSouth, 0.08), 0.09);
        land = SmoothMax(land, SmoothMax(eastMain, SmoothMax(eastNorth, eastSouth, 0.08), 0.09), 0.06);
        land = Math.Max(land, straitIsle * 0.85);

        // Winding central strait channel (1.0 inside strait, 0.0 outside!)
        double straitCenterX = 0.51 + Math.Sin(y * 5.2 + (seed % 11)) * 0.042;
        double straitDist = Math.Abs(x - straitCenterX);
        double straitCarve = (1.0 - Smoothstep(0.025, 0.095, straitDist)) * 0.65;
        if (straitIsle < 0.35)
            land -= straitCarve;

        return Math.Clamp(land, 0.0, 1.0);
    }

    private static double ComputeArchipelagoSkeleton(double x, double y, int seed)
    {
        // Balanced crescent chain of 1 major royal island + 4 distinct regional islands
        double royalIsle = Lobe(x, y, 0.48, 0.44, 0.21, 0.19);
        double nwIsle = Lobe(x, y, 0.24, 0.31, 0.15, 0.15);
        double swIsle = Lobe(x, y, 0.31, 0.64, 0.13, 0.12);
        double neIsle = Lobe(x, y, 0.74, 0.31, 0.16, 0.15);
        double seIsle = Lobe(x, y, 0.77, 0.63, 0.15, 0.15);
        double midNorth = Lobe(x, y, 0.58, 0.22, 0.095, 0.09);

        double land = Math.Max(royalIsle, nwIsle * 0.96);
        land = Math.Max(land, swIsle * 0.92);
        land = Math.Max(land, neIsle * 0.95);
        land = Math.Max(land, seIsle * 0.94);
        land = Math.Max(land, midNorth * 0.88);

        // Extra crisp islet clusters around archipelago edges
        double scatter = ParchmentMapEngine.Fbm(x * 8.5, y * 6.5, seed + 601, 4);
        double ringMask = Lobe(x, y, 0.52, 0.46, 0.42, 0.36);
        if (scatter > 0.62)
            land = Math.Max(land, (scatter - 0.25) * ringMask * 1.15);

        return Math.Clamp(land, 0.0, 1.0);
    }

    private static double ComputeFjordRealmSkeleton(double x, double y, int seed)
    {
        // Dramatic Scandinavian / glacial fjord coastline carving sharp fjords into a cohesive mainland
        double core = ComputeClassicFantasySkeleton(x, y, seed);
        double fjordRidges = Math.Abs(ParchmentMapEngine.Fbm(x * 13.5, y * 8.2, seed + 881, 4) - 0.5) * 2.0;
        double coastalBand = Smoothstep(0.18, 0.52, core) * (1.0 - Smoothstep(0.56, 0.85, core));
        double carved = core - (1.0 - fjordRidges) * coastalBand * 0.24;
        return Math.Clamp(carved, 0.0, 1.0);
    }

    private static double Lobe(double x, double y, double cx, double cy, double rx, double ry)
    {
        double dx = (x - cx) / rx;
        double dy = (y - cy) / ry;
        double d = Math.Sqrt(dx * dx + dy * dy);
        return Math.Max(0.0, 1.0 - d);
    }

    private static double SmoothMax(double a, double b, double k)
    {
        double h = Math.Clamp(0.5 + 0.5 * (b - a) / k, 0.0, 1.0);
        return a * (1.0 - h) + b * h + k * h * (1.0 - h);
    }

    // ==================== 7-STAGE GEOGRAPHIC & HYDROLOGICAL POPULATION ====================

    private static void PopulateGeographically(ParchmentMap map, byte[] field, Random rng, bool flipH)
    {
        map.Stamps.Clear();
        map.Paths.Clear();
        map.Labels.Clear();
        map.Lakes.Clear();
        map.Bridges.Clear();

        int gw = map.GridWidth;
        int gh = map.GridHeight;
        double cellW = ParchmentMap.LogicalWidth / (gw - 1);
        double cellH = ParchmentMap.LogicalHeight / (gh - 1);

        ParchmentMapEngine.ComputeSignedDistanceField(field, gw, gh, out var seaDist, out var landDist);
        double pxPerCell = (cellW + cellH) * 0.5;

        // Elevation / barrier fields used across stages for real geographic coherence
        var mountainMask = new float[gw * gh];
        var forestMask = new float[gw * gh];
        var riverMask = new float[gw * gh];

        // ---- 0. Dynamic Compass Rose & Cartouche Ocean Placement ----
        map.CartoucheX = 248;
        map.CartoucheY = 868;
        map.CartoucheScale = 1.0;

        var bestCompass = FindBestOpenOceanPocket(field, seaDist, gw, gh, cellW, cellH,
            preferX: flipH ? 670 : 980, preferY: 830, avoidX: map.CartoucheX, avoidY: map.CartoucheY, minAvoidDist: 320);
        map.CompassX = bestCompass.X;
        map.CompassY = bestCompass.Y;
        map.CompassScale = 0.96;

        // ---- 1. TECTONIC MOUNTAIN SPINE CHAINS + FOOTHILLS ----
        var mountainChainPoints = BuildTectonicMountainChains(map, field, landDist, mountainMask, gw, gh, cellW, cellH, pxPerCell, rng, out var primaryChainPoints);

        // ---- 2. WATERSHED VALLEY RIVERS + TRIBUTARIES + COASTAL DELTAS ----
        var allRiverPolylines = BuildWatershedRiversAndDeltas(map, field, landDist, mountainMask, riverMask, mountainChainPoints, gw, gh, cellW, cellH, pxPerCell, rng);

        // ---- 3. CIVILIZATIONAL SETTLEMENT SITING (Before forests so forests wrap around towns cleanly!) ----
        var settlements = PlaceCivilizationSettlements(map, field, landDist, mountainMask, riverMask, allRiverPolylines, gw, gh, cellW, cellH, pxPerCell, rng);

        // ---- 4. TERRAIN-AWARE A* TRADE ROADS + AUTOMATIC STONE ARCH BRIDGES ----
        var allRoadPolylines = BuildTerrainAwareRoadsAndBridges(map, field, landDist, mountainMask, riverMask, settlements, allRiverPolylines, gw, gh, cellW, cellH, pxPerCell, rng);

        // ---- 5. CLIMATE & ECOLOGICAL FOREST BELTS, FOOTHILL HILLS, DELTA MARSHES & PLAINS ----
        BuildEcologicalBiomes(map, field, landDist, mountainMask, forestMask, riverMask, settlements, allRiverPolylines, allRoadPolylines, gw, gh, cellW, cellH, pxPerCell, rng);

        // ---- 6. MARITIME COMPOSITION (Ships flanking compass, sea serpent in outer deep sea, sea waves) ----
        PlaceMaritimeOrnaments(map, field, seaDist, gw, gh, cellW, cellH, pxPerCell, rng);

        // ---- 7. ZERO-OVERLAP, MARGIN-SAFE CALLIGRAPHIC LABELS ----
        PlaceSmartCalligraphicLabels(map, field, seaDist, settlements, primaryChainPoints.Count > 0 ? primaryChainPoints : mountainChainPoints, allRiverPolylines, gw, gh, cellW, cellH, pxPerCell);
    }

    // ==================== STAGE 1: TECTONIC MOUNTAIN CHAINS ====================

    private static List<Point> BuildTectonicMountainChains(
        ParchmentMap map, byte[] field, float[] landDist, float[] mountainMask,
        int gw, int gh, double cellW, double cellH, double pxPerCell, Random rng,
        out List<Point> primaryChainPoints)
    {
        var mountainCenters = new List<Point>();
        primaryChainPoints = new List<Point>();
        var spineControlChains = new List<List<Point>>();

        // Find high-elevation interior regions and construct 3 tectonic arcs (Primary Backbone + Secondary Range + Outer Peninsula Ridge!)
        var interiorPeaks = new List<(double X, double Y, double Score)>();
        double minInlandCells = 22.0 / pxPerCell;
        for (int gy = 14; gy < gh - 16; gy += 3)
        {
            for (int gx = 16; gx < gw - 16; gx += 3)
            {
                int idx = gy * gw + gx;
                if (field[idx] < 146 || landDist[idx] < minInlandCells) continue;
                double wx = gx * cellW;
                double wy = gy * cellH;
                double ridgeBias = ParchmentMapEngine.Fbm(gx * 0.045, gy * 0.045, map.Seed + 419, 3);
                interiorPeaks.Add((wx, wy, field[idx] + landDist[idx] * 2.5 + ridgeBias * 55.0));
            }
        }

        if (interiorPeaks.Count == 0)
            return mountainCenters;

        interiorPeaks.Sort((a, b) => b.Score.CompareTo(a.Score));

        string densityMode = string.IsNullOrWhiteSpace(map.BiomeDensity) ? "Classic" : map.BiomeDensity;
        int targetChains = densityMode switch
        {
            "Sparse" => 2,
            "Epic" => 4,
            _ => 3
        };
        var usedSeeds = new List<Point>();

        foreach (var seedCand in interiorPeaks)
        {
            if (spineControlChains.Count >= targetChains) break;
            var p0 = new Point(seedCand.X, seedCand.Y);
            if (usedSeeds.Any(u => Dist(u.X, u.Y, p0.X, p0.Y) < (densityMode == "Epic" ? 205 : 230))) continue;

            int cIdx = spineControlChains.Count;
            double baseAng = (rng.NextDouble() * 1.1 - 0.55) + (cIdx == 0 ? -0.28 : (cIdx == 1 ? 0.48 : (cIdx == 2 ? -0.72 : 0.20)));
            int fSteps = cIdx == 0 ? 8 : (cIdx == 1 ? 6 : 4);
            int bSteps = cIdx == 0 ? 7 : (cIdx == 1 ? 5 : 4);
            var forward = TraceRidgeSpine(p0, baseAng, field, landDist, gw, gh, cellW, cellH, pxPerCell, rng, maxSteps: fSteps);
            var backward = TraceRidgeSpine(p0, baseAng + Math.PI, field, landDist, gw, gh, cellW, cellH, pxPerCell, rng, maxSteps: bSteps);

            backward.Reverse();
            var fullChain = new List<Point>(backward);
            if (fullChain.Count > 0) fullChain.RemoveAt(fullChain.Count - 1);
            fullChain.AddRange(forward);

            if (fullChain.Count >= 3)
            {
                spineControlChains.Add(fullChain);
                usedSeeds.Add(p0);
            }
        }

        // Populate MULTI-ROW interlocking 2.5D solid-occluding alpine mountain massifs (strictly footprint-contained inside land!)
        var placedMtn = new List<(double X, double Y, double W, double H)>();
        bool CanPlaceMtn(double x, double y, double w, double h, double anchorY, double packX, double packY)
        {
            if (x < 90 || x > 1510 || y < 80 || y > 920) return false;
            if (!ParchmentMapEngine.IsStampFootprintInsideLand(field, gw, gh, x, y, w, h, anchorY, marginPx: 5.5))
                return false;
            foreach (var m in placedMtn)
            {
                double rx = (w + m.W) * packX;
                double ry = (h + m.H) * packY;
                double nx = (x - m.X) / Math.Max(8.0, rx);
                double ny = (y - m.Y) / Math.Max(6.0, ry);
                if (nx * nx + ny * ny < 1.0) return false;
            }
            return true;
        }

        // Helper: fits mountain organically to local terrain width (auto-shrinks or steps down near coasts/narrow ridges!)
        bool TryFitTerrainMountain(
            double x, double y, string prefKind, double prefScale, double packX, double packY,
            out string outKind, out int outVar, out double outScale, out double outW, out double outH)
        {
            var tries = new (string K, double S)[]
            {
                (prefKind, prefScale),
                (prefKind, prefScale * 0.78),
                ("mountain_side", Math.Min(prefScale, 0.84)),
                ("mountain_foot", Math.Min(prefScale, 0.80))
            };
            foreach (var (k, s) in tries)
            {
                int v = rng.Next(ParchmentStampSprites.GetVariantCount(k));
                var meta = ParchmentStampSprites.ResolveSprite(k, v);
                var (fw, fh) = ParchmentStampSprites.GetLogicalFootprint(k, v, s);
                if (CanPlaceMtn(x, y, fw, fh, meta.AnchorYRatio, packX, packY))
                {
                    outKind = k; outVar = v; outScale = s; outW = fw; outH = fh;
                    return true;
                }
            }
            outKind = ""; outVar = 0; outScale = 0; outW = 0; outH = 0;
            return false;
        }

        double spineStepBase = densityMode == "Sparse" ? 40.0 : (densityMode == "Epic" ? 27.0 : 32.0);
        int flankRows = densityMode == "Sparse" ? 1 : 2; // 2 = BOTH north & south staggered shoulder rows!

        for (int chainIdx = 0; chainIdx < spineControlChains.Count; chainIdx++)
        {
            var chain = spineControlChains[chainIdx];
            var smoothSpine = ParchmentMapEngine.SubdivideOpenSpline(chain.Select(p => new MapPoint(p.X, p.Y)).ToList());
            if (smoothSpine.Count < 2) continue;

            // 1a. Core Spine Grand Peaks (rise proportionally with inland depth & elevation, unified NW light source!)
            double walkAcc = 999;
            double nextWalk = spineStepBase * (0.82 + rng.NextDouble() * 0.42);
            for (int i = 0; i < smoothSpine.Count; i++)
            {
                if (i > 0) walkAcc += Dist(smoothSpine[i - 1].X, smoothSpine[i - 1].Y, smoothSpine[i].X, smoothSpine[i].Y);
                if (walkAcc < nextWalk) continue;
                walkAcc = 0;
                nextWalk = spineStepBase * (0.80 + rng.NextDouble() * 0.44);

                double t = (double)i / Math.Max(1, smoothSpine.Count - 1);
                double centerWeight = Math.Sin(t * Math.PI);
                double wx = smoothSpine[i].X + (rng.NextDouble() - 0.5) * 16.0;
                double wy = smoothSpine[i].Y + (rng.NextDouble() - 0.5) * 12.0;

                // Terrain-responsive elevation scaling: taller in broad inland heartlands, lower near narrower ridges!
                int cgx = Math.Clamp((int)Math.Round(wx / cellW), 1, gw - 2);
                int cgy = Math.Clamp((int)Math.Round(wy / cellH), 1, gh - 2);
                double inlandPx = landDist[cgy * gw + cgx] * pxPerCell;
                double terrainScaleMod = Math.Clamp((inlandPx - 24.0) / 58.0, 0.55, 1.06);

                string prefKind = (centerWeight > 0.22 && inlandPx > 46.0) ? "mountain_solo" : "mountain_side";
                double chainScaleMult = chainIdx >= 2 ? 0.86 : 1.0;
                double prefScale = Math.Clamp((0.76 + centerWeight * 0.32 + (rng.NextDouble() - 0.5) * 0.14) * chainScaleMult * terrainScaleMod, 0.56, 1.14);
                double randSp = 0.85 + rng.NextDouble() * 0.30;

                if (!TryFitTerrainMountain(wx, wy, prefKind, prefScale, 0.34 * randSp, 0.23 * randSp,
                    out string kind, out int variant, out double scale, out double fw, out double fh))
                    continue;

                map.Stamps.Add(new MapStampItem
                {
                    Kind = kind,
                    Variant = variant,
                    X = wx,
                    Y = wy,
                    Scale = scale,
                    FlipX = false // Strictly unified NW sunlit / SE shaded light direction (matches reference map!)
                });
                placedMtn.Add((wx, wy, fw, fh));
                var mPt = new Point(wx, wy);
                mountainCenters.Add(mPt);
                if (chainIdx == 0) primaryChainPoints.Add(mPt);
                StampFieldCircle(mountainMask, gw, gh, wx / cellW, wy / cellH, fw * 0.48 / pxPerCell, 1.0f);

                // 1b. Staggered Front & Back Flanking Mountain Rows (orderly rhythm, unified lighting, strictly contained!)
                double tx = i < smoothSpine.Count - 1 ? smoothSpine[i + 1].X - smoothSpine[i].X : 1;
                double ty = i < smoothSpine.Count - 1 ? smoothSpine[i + 1].Y - smoothSpine[i].Y : 0;
                double tlen = Math.Max(0.01, Math.Sqrt(tx * tx + ty * ty));
                double perpX = -ty / tlen;
                double perpY = tx / tlen;

                for (int sideIdx = 0; sideIdx < flankRows; sideIdx++)
                {
                    double sideSign = flankRows == 1
                        ? (rng.NextDouble() < 0.5 ? 1.0 : -1.0)
                        : (sideIdx == 0 ? 1.0 : -1.0);

                    if (centerWeight < 0.20 || rng.NextDouble() > (densityMode == "Epic" ? 0.84 : 0.70))
                        continue;

                    double spurDist = 30.0 + rng.NextDouble() * 24.0;
                    double alongJitter = (rng.NextDouble() - 0.5) * 22.0;
                    double sx = wx + perpX * sideSign * spurDist + (tx / tlen) * alongJitter;
                    double sy = wy + perpY * sideSign * spurDist + (ty / tlen) * alongJitter;

                    bool innerHeavy = centerWeight > 0.45 && rng.NextDouble() < 0.44;
                    string spurPref = innerHeavy ? "mountain_solo" : (rng.NextDouble() < 0.72 ? "mountain_side" : "mountain_foot");
                    double spurPrefScale = Math.Clamp(scale * (innerHeavy ? (0.68 + rng.NextDouble() * 0.14) : (0.72 + rng.NextDouble() * 0.18)), 0.54, 0.90);
                    double spRand = 0.84 + rng.NextDouble() * 0.30;

                    if (TryFitTerrainMountain(sx, sy, spurPref, spurPrefScale, 0.32 * spRand, 0.22 * spRand,
                        out string spurKind, out int spurVar, out double spurScale, out double sw, out double sh))
                    {
                        map.Stamps.Add(new MapStampItem
                        {
                            Kind = spurKind,
                            Variant = spurVar,
                            X = sx,
                            Y = sy,
                            Scale = spurScale,
                            FlipX = false // Strictly unified NW sunlit / SE shaded light direction!
                        });
                        placedMtn.Add((sx, sy, sw, sh));
                        var sPt = new Point(sx, sy);
                        mountainCenters.Add(sPt);
                        if (chainIdx == 0) primaryChainPoints.Add(sPt);
                        StampFieldCircle(mountainMask, gw, gh, sx / cellW, sy / cellH, sw * 0.44 / pxPerCell, 0.78f);
                    }
                }
            }
        }

        // 1c. Rolling foothills smoothly stepping down around mountain chain perimeters + outer peninsulas
        int maxHills = densityMode == "Sparse" ? 14 : (densityMode == "Epic" ? 32 : 24);
        int hillCount = 0;
        for (int tries = 0; tries < 340 && hillCount < maxHills; tries++)
        {
            double hx, hy;
            if (tries < 220 && mountainCenters.Count > 0)
            {
                var mc = mountainCenters[rng.Next(mountainCenters.Count)];
                double ang = rng.NextDouble() * Math.PI * 2.0;
                double dist = 52.0 + rng.NextDouble() * 54.0;
                hx = mc.X + Math.Cos(ang) * dist;
                hy = mc.Y + Math.Sin(ang) * dist;
            }
            else
            {
                hx = 115 + rng.NextDouble() * 1370;
                hy = 95 + rng.NextDouble() * 800;
            }

            int gx = Math.Clamp((int)Math.Round(hx / cellW), 2, gw - 3);
            int gy = Math.Clamp((int)Math.Round(hy / cellH), 2, gh - 3);
            if (field[gy * gw + gx] < 136 || mountainMask[gy * gw + gx] > 0.45f) continue;
            if (placedMtn.Any(m => Dist(m.X, m.Y, hx, hy) < 46.0)) continue;

            bool useFoot = rng.NextDouble() < 0.50;
            string fKind = useFoot ? "mountain_foot" : "hill_cluster";
            int fVar = rng.Next(ParchmentStampSprites.GetVariantCount(fKind));
            double fScale = 0.70 + rng.NextDouble() * 0.24;
            var fMeta = ParchmentStampSprites.ResolveSprite(fKind, fVar);
            var (fw, fh) = ParchmentStampSprites.GetLogicalFootprint(fKind, fVar, fScale);
            if (!ParchmentMapEngine.IsStampFootprintInsideLand(field, gw, gh, hx, hy, fw, fh, fMeta.AnchorYRatio, marginPx: 4.5))
                continue;

            map.Stamps.Add(new MapStampItem
            {
                Kind = fKind,
                Variant = fVar,
                X = hx,
                Y = hy,
                Scale = fScale,
                FlipX = false
            });
            placedMtn.Add((hx, hy, fw, fh));
            hillCount++;
        }

        return mountainCenters;
    }

    private static List<Point> TraceRidgeSpine(
        Point start, double angle, byte[] field, float[] landDist,
        int gw, int gh, double cellW, double cellH, double pxPerCell, Random rng, int maxSteps)
    {
        var pts = new List<Point> { start };
        double x = start.X, y = start.Y;
        double ang = angle;
        double minInland = 24.0 / pxPerCell;

        for (int s = 0; s < maxSteps; s++)
        {
            // Gently curve spine while steering away from coastline
            double bestAng = ang;
            double bestScore = -9999;
            for (int k = -3; k <= 3; k++)
            {
                double tryAng = ang + k * 0.24 + (rng.NextDouble() - 0.5) * 0.14;
                double nx = x + Math.Cos(tryAng) * 44.0;
                double ny = y + Math.Sin(tryAng) * 44.0;
                if (nx < 110 || nx > 1490 || ny < 95 || ny > 905) continue;
                int gx = Math.Clamp((int)Math.Round(nx / cellW), 1, gw - 2);
                int gy = Math.Clamp((int)Math.Round(ny / cellH), 1, gh - 2);
                if (field[gy * gw + gx] < 142 || landDist[gy * gw + gx] < minInland) continue;
                double sc = field[gy * gw + gx] * 0.6 + landDist[gy * gw + gx] * 3.0 - Math.Abs(k) * 14.0;
                if (sc > bestScore)
                {
                    bestScore = sc;
                    bestAng = tryAng;
                }
            }
            if (bestScore < -9000) break;

            ang = bestAng;
            x += Math.Cos(ang) * 44.0;
            y += Math.Sin(ang) * 44.0;
            pts.Add(new Point(x, y));
        }

        return pts;
    }

    // ==================== STAGE 2: WATERSHED RIVERS + TRIBUTARIES + DELTAS ====================

    private static List<List<Point>> BuildWatershedRiversAndDeltas(
        ParchmentMap map, byte[] field, float[] landDist, float[] mountainMask, float[] riverMask,
        List<Point> mountainCenters, int gw, int gh, double cellW, double cellH, double pxPerCell, Random rng)
    {
        var allPolylines = new List<List<Point>>();
        if (mountainCenters.Count == 0) return allPolylines;

        // Choose 2-3 well-separated river springs on mountain foothills (not buried in peaks!)
        var usedSprings = new List<Point>();
        var mainRivers = new List<List<Point>>();

        int targetRivers = map.ContinentTemplate == "Archipelago" ? 2 : 3;
        var shuffledMtns = mountainCenters.OrderBy(_ => rng.Next()).ToList();

        foreach (var mc in shuffledMtns)
        {
            if (mainRivers.Count >= targetRivers) break;
            if (usedSprings.Any(u => Dist(u.X, u.Y, mc.X, mc.Y) < 190)) continue;

            // Step slightly downhill to the foothill exit, then tuck the true headwater behind the mountain peak
            // so rivers emerge organically out of mountain gorges instead of floating abruptly on empty plains!
            Point? spring = FindFoothillSpring(mc, field, landDist, mountainMask, gw, gh, cellW, cellH, pxPerCell, rng);
            if (!spring.HasValue) continue;

            var riverPts = TraceValleyRiverToSea(
                spring.Value, field, landDist, mountainMask, riverMask,
                gw, gh, cellW, cellH, pxPerCell, rng, avoidExistingRivers: true);

            if (riverPts.Count < 8) continue;
            double totalLen = PolylineLength(riverPts);
            if (totalLen < 120.0) continue;

            // Tuck the headwater smoothly behind the originating mountain's solid-occluding body!
            var hiddenHead = new Point(
                mc.X * 0.78 + spring.Value.X * 0.22,
                mc.Y * 0.78 + spring.Value.Y * 0.22 - 4.0);
            riverPts.Insert(0, hiddenHead);

            // Add 1 signature mountain foothill lake at the headwater of the 2nd river (like reference Fig. 3!)
            if (mainRivers.Count == 1 && riverPts.Count >= 6)
            {
                var lakeCenter = riverPts[1];
                int lgx = Math.Clamp((int)Math.Round(lakeCenter.X / cellW), 4, gw - 5);
                int lgy = Math.Clamp((int)Math.Round(lakeCenter.Y / cellH), 4, gh - 5);
                if (landDist[lgy * gw + lgx] * pxPerCell >= 34.0)
                {
                    var lakePoly = BuildOrganicLakePolygon(lakeCenter.X, lakeCenter.Y,
                        rx: 20.0 + rng.NextDouble() * 12.0,
                        ry: 13.0 + rng.NextDouble() * 8.0,
                        seed: map.Seed + 991, rng);
                    map.Lakes.Add(lakePoly);
                    StampFieldCircle(riverMask, gw, gh, lakeCenter.X / cellW, lakeCenter.Y / cellH, 24.0 / pxPerCell, 1.0f);
                }
            }

            mainRivers.Add(riverPts);
            usedSprings.Add(spring.Value);

            var riverItem = new MapPathItem
            {
                Kind = "river",
                Width = mainRivers.Count == 1 ? 3.2 : 2.5,
                IsDashed = false,
                Tapered = true,
                NaturalMeander = true,
                Points = riverPts.Select(p => new MapPoint(p.X, p.Y)).ToList()
            };
            map.Paths.Add(riverItem);

            var smooth = ParchmentMapEngine.BuildRenderPathPoints(riverItem, map.Seed + map.Paths.Count * 97);
            allPolylines.Add(smooth);
            MarkPolylineOnField(riverMask, smooth, gw, gh, cellW, cellH, radiusCells: 2.2f);
        }

        // Add a signature forked River Delta / Estuary on the longest major river (like the reference map!)
        var longest = mainRivers.OrderByDescending(PolylineLength).FirstOrDefault();
        if (longest is not null && longest.Count >= 10)
        {
            int splitIdx = Math.Max(3, longest.Count - 4);
            var splitPt = longest[splitIdx];
            var mouthPt = longest[^1];
            double dx = mouthPt.X - splitPt.X;
            double dy = mouthPt.Y - splitPt.Y;
            double baseAng = Math.Atan2(dy, dx);

            foreach (double sideSign in new[] { -1.0, 1.0 })
            {
                var branch = TraceDeltaDistributary(splitPt, baseAng + sideSign * (0.42 + rng.NextDouble() * 0.18),
                    field, gw, gh, cellW, cellH, rng);
                if (branch.Count >= 3)
                {
                    map.Paths.Add(new MapPathItem
                    {
                        Kind = "river",
                        Width = 1.9,
                        IsDashed = false,
                        Tapered = true,
                        Points = branch.Select(p => new MapPoint(p.X, p.Y)).ToList()
                    });
                    var sBranch = ParchmentMapEngine.SubdivideOpenSpline(branch.Select(p => new MapPoint(p.X, p.Y)).ToList());
                    allPolylines.Add(sBranch);
                    MarkPolylineOnField(riverMask, sBranch, gw, gh, cellW, cellH, radiusCells: 1.8f);
                }
            }

            // Add 1 graceful upper tributary joining the longest river mid-valley!
            int joinIdx = longest.Count / 2;
            var joinPt = longest[joinIdx];
            var prevPt = longest[Math.Max(0, joinIdx - 1)];
            double flowAng = Math.Atan2(joinPt.Y - prevPt.Y, joinPt.X - prevPt.X);
            double tribDir = flowAng + Math.PI + (rng.NextDouble() < 0.5 ? 0.65 : -0.65);

            var tribPts = new List<Point> { joinPt };
            double tx = joinPt.X, ty = joinPt.Y;
            for (int step = 0; step < 5; step++)
            {
                tribDir += (rng.NextDouble() - 0.5) * 0.45;
                tx += Math.Cos(tribDir) * 22.0;
                ty += Math.Sin(tribDir) * 22.0;
                int gx = Math.Clamp((int)Math.Round(tx / cellW), 2, gw - 3);
                int gy = Math.Clamp((int)Math.Round(ty / cellH), 2, gh - 3);
                if (field[gy * gw + gx] < 138 || landDist[gy * gw + gx] < 20.0 / pxPerCell) break;
                tribPts.Add(new Point(tx, ty));
                if (mountainMask[gy * gw + gx] > 0.55f) break;
            }
            if (tribPts.Count >= 4)
            {
                tribPts.Reverse(); // Flow from spring -> confluence!
                map.Paths.Add(new MapPathItem
                {
                    Kind = "river",
                    Width = 1.8,
                    IsDashed = false,
                    Tapered = true,
                    Points = tribPts.Select(p => new MapPoint(p.X, p.Y)).ToList()
                });
                var sTrib = ParchmentMapEngine.SubdivideOpenSpline(tribPts.Select(p => new MapPoint(p.X, p.Y)).ToList());
                allPolylines.Add(sTrib);
                MarkPolylineOnField(riverMask, sTrib, gw, gh, cellW, cellH, radiusCells: 1.6f);
            }
        }

        return allPolylines;
    }

    private static Point? FindFoothillSpring(
        Point mtn, byte[] field, float[] landDist, float[] mountainMask,
        int gw, int gh, double cellW, double cellH, double pxPerCell, Random rng)
    {
        double startAng = rng.NextDouble() * Math.PI * 2.0;
        for (int k = 0; k < 12; k++)
        {
            double ang = startAng + k * (Math.PI * 2.0 / 12.0);
            double x = mtn.X + Math.Cos(ang) * 32.0;
            double y = mtn.Y + Math.Sin(ang) * 32.0;
            int gx = Math.Clamp((int)Math.Round(x / cellW), 3, gw - 4);
            int gy = Math.Clamp((int)Math.Round(y / cellH), 3, gh - 4);
            if (field[gy * gw + gx] >= 140 && landDist[gy * gw + gx] >= 36.0 / pxPerCell && mountainMask[gy * gw + gx] < 0.72f)
                return new Point(x, y);
        }
        return null;
    }

    private static List<Point> TraceValleyRiverToSea(
        Point start, byte[] field, float[] landDist, float[] mountainMask, float[] riverMask,
        int gw, int gh, double cellW, double cellH, double pxPerCell, Random rng, bool avoidExistingRivers)
    {
        var pts = new List<Point> { start };
        double gx = start.X / cellW;
        double gy = start.Y / cellH;

        double dirX = 0, dirY = 0;
        double meanderPhase = rng.NextDouble() * Math.PI * 2.0;
        double stepCells = Math.Max(2.2, 14.0 / pxPerCell);

        for (int step = 0; step < 75; step++)
        {
            int ix = Math.Clamp((int)Math.Round(gx), 3, gw - 4);
            int iy = Math.Clamp((int)Math.Round(gy), 3, gh - 4);

            // Compute downhill potential: flow toward sea (lower landDist) while steering cleanly around mountain ridges!
            double bestDx = 0, bestDy = 0;
            double bestPot = double.MaxValue;
            int searchR = 3;
            for (int oy = -searchR; oy <= searchR; oy++)
            {
                for (int ox = -searchR; ox <= searchR; ox++)
                {
                    if (ox == 0 && oy == 0) continue;
                    int nx = ix + ox, ny = iy + oy;
                    if (nx < 1 || nx >= gw - 1 || ny < 1 || ny >= gh - 1) continue;
                    int nIdx = ny * gw + nx;
                    double pot = landDist[nIdx] + mountainMask[nIdx] * 14.0;
                    if (avoidExistingRivers && step > 3)
                        pot += riverMask[nIdx] * 18.0;
                    if (pot < bestPot)
                    {
                        bestPot = pot;
                        bestDx = ox;
                        bestDy = oy;
                    }
                }
            }

            double len = Math.Sqrt(bestDx * bestDx + bestDy * bestDy);
            if (len < 0.01) break;

            double ux = bestDx / len;
            double uy = bestDy / len;
            double px = -uy;
            double py = ux;

            // Organic river S-meandering (gentler near coast so it enters sea cleanly!)
            double coastFactor = Math.Clamp(landDist[iy * gw + ix] / (36.0 / pxPerCell), 0.18, 1.0);
            double meander = Math.Sin(step * 0.52 + meanderPhase) * 0.54 * coastFactor;

            if (step == 0)
            {
                dirX = ux + px * meander;
                dirY = uy + py * meander;
            }
            else
            {
                dirX = dirX * 0.44 + (ux + px * meander) * 0.56;
                dirY = dirY * 0.44 + (uy + py * meander) * 0.56;
            }

            double dlen = Math.Max(0.01, Math.Sqrt(dirX * dirX + dirY * dirY));
            double nextGx = gx + (dirX / dlen) * stepCells;
            double nextGy = gy + (dirY / dlen) * stepCells;

            int nix = Math.Clamp((int)Math.Round(nextGx), 1, gw - 2);
            int niy = Math.Clamp((int)Math.Round(nextGy), 1, gh - 2);

            if (field[niy * gw + nix] < 128)
            {
                // Binary search exact shoreline crossing point so river ends razor-clean at the coast!
                double lo = 0.0, hi = 1.0;
                for (int b = 0; b < 5; b++)
                {
                    double mid = (lo + hi) * 0.5;
                    int mx = Math.Clamp((int)Math.Round(gx + (nextGx - gx) * mid), 1, gw - 2);
                    int my = Math.Clamp((int)Math.Round(gy + (nextGy - gy) * mid), 1, gh - 2);
                    if (field[my * gw + mx] >= 128) lo = mid;
                    else hi = mid;
                }
                double endX = (gx + (nextGx - gx) * lo) * cellW;
                double endY = (gy + (nextGy - gy) * lo) * cellH;
                pts.Add(new Point(endX, endY));
                return pts;
            }

            // Abort if looping tightly onto self
            var candidate = new Point(nextGx * cellW, nextGy * cellH);
            if (pts.Count > 4 && pts.Take(pts.Count - 3).Any(p => Dist(p.X, p.Y, candidate.X, candidate.Y) < 12.0))
                break;

            gx = nextGx;
            gy = nextGy;
            pts.Add(candidate);
        }

        // Only keep rivers that actually reached the sea!
        return new List<Point>();
    }

    private static List<Point> TraceDeltaDistributary(
        Point splitPt, double ang, byte[] field, int gw, int gh, double cellW, double cellH, Random rng)
    {
        var pts = new List<Point> { splitPt };
        double x = splitPt.X, y = splitPt.Y;
        for (int s = 0; s < 16; s++)
        {
            ang += (rng.NextDouble() - 0.5) * 0.34;
            double nx = x + Math.Cos(ang) * 9.5;
            double ny = y + Math.Sin(ang) * 9.5;
            int gx = Math.Clamp((int)Math.Round(nx / cellW), 1, gw - 2);
            int gy = Math.Clamp((int)Math.Round(ny / cellH), 1, gh - 2);
            if (field[gy * gw + gx] < 128)
            {
                // Binary search exact land-side coastline so delta mouth blends flush into bay — NEVER pokes into ocean!
                double lo = 0.0, hi = 1.0;
                for (int b = 0; b < 5; b++)
                {
                    double mid = (lo + hi) * 0.5;
                    int mx = Math.Clamp((int)Math.Round((x + (nx - x) * mid) / cellW), 1, gw - 2);
                    int my = Math.Clamp((int)Math.Round((y + (ny - y) * mid) / cellH), 1, gh - 2);
                    if (field[my * gw + mx] >= 128) lo = mid;
                    else hi = mid;
                }
                pts.Add(new Point(x + (nx - x) * lo, y + (ny - y) * lo));
                return pts;
            }
            pts.Add(new Point(nx, ny));
            x = nx; y = ny;
        }
        return new List<Point>();
    }

    private static List<MapPoint> BuildOrganicLakePolygon(double cx, double cy, double rx, double ry, int seed, Random rng)
    {
        var pts = new List<MapPoint>(14);
        double rot = rng.NextDouble() * Math.PI;
        double cosR = Math.Cos(rot), sinR = Math.Sin(rot);
        const int count = 14;
        for (int i = 0; i < count; i++)
        {
            double a = (double)i / count * Math.PI * 2.0;
            double radMod = 0.72 + ParchmentMapEngine.Fbm(Math.Cos(a) * 1.4 + 3.1, Math.Sin(a) * 1.4 + 2.7, seed, 3) * 0.56;
            double lx = Math.Cos(a) * rx * radMod;
            double ly = Math.Sin(a) * ry * radMod;
            pts.Add(new MapPoint(cx + lx * cosR - ly * sinR, cy + lx * sinR + ly * cosR));
        }
        return pts;
    }

    // ==================== STAGE 3: CIVILIZATIONAL SETTLEMENT SITING ====================

    private static List<SettlementInfo> PlaceCivilizationSettlements(
        ParchmentMap map, byte[] field, float[] landDist, float[] mountainMask, float[] riverMask,
        List<List<Point>> riverPolylines, int gw, int gh, double cellW, double cellH, double pxPerCell, Random rng)
    {
        var list = new List<SettlementInfo>();

        bool IsClearOfSettlements(double x, double y, double minGap)
            => !list.Any(s => Dist(s.X, s.Y, x, y) < minGap);

        bool IsClearOfRivers(double x, double y, double minDist)
            => !IsNearAnyPolyline(riverPolylines, x, y, minDist);

        // 1. ROYAL CITADEL: Fertile central lowland plain, near a river valley (within 35-110px of water) & off mountains!
        {
            Point? best = null;
            double bestScore = -9999;
            for (int gy = 20; gy < gh - 24; gy += 3)
            {
                for (int gx = 24; gx < gw - 24; gx += 3)
                {
                    int idx = gy * gw + gx;
                    double inlandPx = landDist[idx] * pxPerCell;
                    if (field[idx] < 138 || inlandPx < 42.0 || mountainMask[idx] > 0.25f) continue;

                    double wx = gx * cellW;
                    double wy = gy * cellH;
                    if (!IsClearOfRivers(wx, wy, 26.0)) continue;

                    double dCenter = Dist(wx, wy, 780, 480);
                    double dRiver = MinDistToPolylines(riverPolylines, wx, wy);
                    double riverBonus = dRiver is >= 28 and <= 125 ? 85.0 : (dRiver < 220 ? 35.0 : 0.0);
                    double sc = 360.0 - dCenter * 0.45 + riverBonus - mountainMask[idx] * 120.0 + (rng.NextDouble() - 0.5) * 30.0;
                    if (sc > bestScore)
                    {
                        bestScore = sc;
                        best = new Point(wx, wy);
                    }
                }
            }
            if (best.HasValue)
                AddSettlement(map, list, "castle_citadel", "Capital", best.Value.X, best.Value.Y, 1.00, rng.Next(2));
        }

        // 2. MAJOR BAY / ESTUARY PORT HARBOR: detects ocean direction so wooden piers & boats ALWAYS extend
        //    out into open water while harbor warehouses rest firmly on dry land!
        {
            Point? best = null;
            bool bestFlip = false;
            double bestScore = -9999;
            var mouths = riverPolylines.Where(r => r.Count > 0).Select(r => r[^1]).ToList();
            for (int gy = 20; gy < gh - 22; gy += 3)
            {
                for (int gx = 22; gx < gw - 22; gx += 3)
                {
                    int idx = gy * gw + gx;
                    double inlandPx = landDist[idx] * pxPerCell;
                    if (field[idx] < 135 || inlandPx < 10.0 || inlandPx > 22.0 || mountainMask[idx] > 0.35f) continue;

                    double seaDx = 0, seaDy = 0;
                    int seaHits = 0;
                    int sampleR = Math.Max(4, (int)Math.Round(24.0 / pxPerCell));
                    for (int k = 0; k < 12; k++)
                    {
                        double a = k * (Math.PI * 2.0 / 12.0);
                        int sx = Math.Clamp(gx + (int)Math.Round(Math.Cos(a) * sampleR), 0, gw - 1);
                        int sy = Math.Clamp(gy + (int)Math.Round(Math.Sin(a) * sampleR), 0, gh - 1);
                        if (field[sy * gw + sx] < 128)
                        {
                            seaDx += Math.Cos(a);
                            seaDy += Math.Sin(a);
                            seaHits++;
                        }
                    }
                    if (seaHits < 3 || seaHits > 7) continue;
                    double slen = Math.Sqrt(seaDx * seaDx + seaDy * seaDy);
                    if (slen < 1.2) continue;
                    double nSeaX = seaDx / slen;
                    double nSeaY = seaDy / slen;
                    if (nSeaY < 0.12) continue; // Reject north-facing cliffs where downward piers would stab into dry land!

                    double wx = gx * cellW;
                    double wy = gy * cellH;
                    if (!IsClearOfSettlements(wx, wy, 175.0)) continue;
                    if (!IsClearOfRivers(wx, wy, 18.0)) continue;

                    // port_harbor_0 has warehouses upper-left & piers lower-right -> FlipX when sea is on the left!
                    bool flipX = nSeaX < 0;
                    double whX = wx + (flipX ? 14.0 : -14.0);
                    double whY = wy - 10.0;
                    int whGx = Math.Clamp((int)Math.Round(whX / cellW), 0, gw - 1);
                    int whGy = Math.Clamp((int)Math.Round(whY / cellH), 0, gh - 1);
                    if (field[whGy * gw + whGx] < 134) continue;

                    double mouthBonus = mouths.Count > 0
                        ? Math.Max(0, 120.0 - mouths.Min(m => Dist(m.X, m.Y, wx, wy)) * 0.65)
                        : 0.0;
                    double alignBonus = nSeaY * 45.0;
                    double sc = mouthBonus + alignBonus + (rng.NextDouble() * 35.0) - Math.Abs(inlandPx - 14.0) * 2.5;
                    if (sc > bestScore)
                    {
                        bestScore = sc;
                        best = new Point(wx, wy);
                        bestFlip = flipX;
                    }
                }
            }
            if (best.HasValue)
                AddSettlement(map, list, "port_harbor", "Port", best.Value.X, best.Value.Y, 0.90, 0, bestFlip);
        }

        // 3. WALLED FORTRESS CITY (strategic regional hub well separated from capital & port!)
        {
            Point? best = null;
            double bestScore = -9999;
            for (int gy = 18; gy < gh - 22; gy += 3)
            {
                for (int gx = 22; gx < gw - 22; gx += 3)
                {
                    int idx = gy * gw + gx;
                    double inlandPx = landDist[idx] * pxPerCell;
                    if (field[idx] < 136 || inlandPx < 24.0 || mountainMask[idx] > 0.30f) continue;

                    double wx = gx * cellW;
                    double wy = gy * cellH;
                    if (!IsClearOfSettlements(wx, wy, 220.0)) continue;
                    if (!IsClearOfRivers(wx, wy, 24.0)) continue;

                    double dRiver = MinDistToPolylines(riverPolylines, wx, wy);
                    double sc = (dRiver < 120 ? 60.0 : 20.0) + Math.Min(inlandPx, 65.0) * 0.5 + rng.NextDouble() * 40.0;
                    if (sc > bestScore)
                    {
                        bestScore = sc;
                        best = new Point(wx, wy);
                    }
                }
            }
            if (best.HasValue)
                AddSettlement(map, list, "walled_city", "City", best.Value.X, best.Value.Y, 0.92, rng.Next(2));
        }

        // 4. TWO VALLEY VILLAGES + ONE WINDMILL FARM (fertile lowland valleys)
        var ruralPlan = new (string Kind, string Role, double Scale)[]
        {
            ("village",       "Village", 0.86),
            ("village",       "Village", 0.82),
            ("windmill_farm", "Farm",    0.84),
        };
        foreach (var rp in ruralPlan)
        {
            for (int tries = 0; tries < 260; tries++)
            {
                int gx = rng.Next(22, gw - 22);
                int gy = rng.Next(18, gh - 22);
                int idx = gy * gw + gx;
                double inlandPx = landDist[idx] * pxPerCell;
                if (field[idx] < 136 || inlandPx < 24.0 || mountainMask[idx] > 0.25f) continue;

                double wx = gx * cellW, wy = gy * cellH;
                if (!IsClearOfSettlements(wx, wy, 150.0)) continue;
                if (!IsClearOfRivers(wx, wy, 22.0)) continue;

                AddSettlement(map, list, rp.Kind, rp.Role, wx, wy, rp.Scale, rng.Next(ParchmentStampSprites.GetVariantCount(rp.Kind)));
                break;
            }
        }

        // 5. OUTER HEADLAND LIGHTHOUSE / WATCHTOWER (specifically on dramatic outer cape tips!)
        {
            Point? bestCape = null;
            double bestCapeScore = -9999;
            for (int gy = 18; gy < gh - 18; gy += 3)
            {
                for (int gx = 18; gx < gw - 18; gx += 3)
                {
                    int idx = gy * gw + gx;
                    double inlandPx = landDist[idx] * pxPerCell;
                    if (field[idx] < 134 || inlandPx < 13.0 || inlandPx > 24.0 || mountainMask[idx] > 0.45f) continue;

                    // Count surrounding ocean cells at radius ~6 cells: high ocean ratio = dramatic jutting cape!
                    int seaCount = 0;
                    for (int k = 0; k < 8; k++)
                    {
                        double a = k * Math.PI * 0.25;
                        int sx = Math.Clamp(gx + (int)Math.Round(Math.Cos(a) * 7), 0, gw - 1);
                        int sy = Math.Clamp(gy + (int)Math.Round(Math.Sin(a) * 7), 0, gh - 1);
                        if (field[sy * gw + sx] < 128) seaCount++;
                    }
                    if (seaCount < 4) continue;

                    double wx = gx * cellW, wy = gy * cellH;
                    if (!IsClearOfSettlements(wx, wy, 150.0)) continue;
                    double sc = seaCount * 22.0 + rng.NextDouble() * 30.0;
                    if (sc > bestCapeScore)
                    {
                        bestCapeScore = sc;
                        bestCape = new Point(wx, wy);
                    }
                }
            }
            if (bestCape.HasValue)
                AddSettlement(map, list, "port_lighthouse", "Beacon", bestCape.Value.X, bestCape.Value.Y, 0.86, 0);
        }

        // 6. REMOTE ANCIENT RUINS + 1 ARCANE / SACRED LANDMARK (secluded atmospheric sites!)
        var mysteryKinds = new[] { ("ruins", "Ruins", 0.84), (rng.NextDouble() < 0.5 ? "wizard_tower" : "cathedral_abbey", "Arcane", 0.84) };
        foreach (var mk in mysteryKinds)
        {
            for (int tries = 0; tries < 220; tries++)
            {
                int gx = rng.Next(20, gw - 20);
                int gy = rng.Next(18, gh - 20);
                int idx = gy * gw + gx;
                double inlandPx = landDist[idx] * pxPerCell;
                if (field[idx] < 136 || inlandPx < 22.0 || mountainMask[idx] > 0.40f) continue;

                double wx = gx * cellW, wy = gy * cellH;
                if (!IsClearOfSettlements(wx, wy, 165.0)) continue;
                if (!IsClearOfRivers(wx, wy, 24.0)) continue;

                AddSettlement(map, list, mk.Item1, mk.Item2, wx, wy, mk.Item3, 0);
                break;
            }
        }

        return list;
    }

    private static void AddSettlement(
        ParchmentMap map, List<SettlementInfo> list,
        string kind, string role, double x, double y, double scale, int variant, bool flipX = false)
    {
        map.Stamps.Add(new MapStampItem
        {
            Kind = kind,
            Variant = variant,
            X = x,
            Y = y,
            Scale = scale,
            FlipX = flipX
        });
        list.Add(new SettlementInfo(kind, role, x, y, scale, ParchmentStampArt.GetInfo(kind).HitRadius * scale));
    }

    // ==================== STAGE 4: TERRAIN-AWARE A* ROADS + AUTO STONE ARCH BRIDGES ====================

    private static List<List<Point>> BuildTerrainAwareRoadsAndBridges(
        ParchmentMap map, byte[] field, float[] landDist, float[] mountainMask, float[] riverMask,
        List<SettlementInfo> settlements, List<List<Point>> riverPolylines,
        int gw, int gh, double cellW, double cellH, double pxPerCell, Random rng)
    {
        var allRoads = new List<List<Point>>();
        // Connect core civilization & mystery hubs (skip tiny isolated coastal cape Beacons that cause dead-end hairpins)
        var roadHubs = settlements
            .Where(s => s.Role is "Capital" or "Port" or "City" or "Village" or "Farm" or "Ruins" or "Arcane")
            .ToList();
        if (roadHubs.Count < 2) return allRoads;

        // 1. Minimum Spanning Tree backbone
        var connected = new HashSet<int> { 0 };
        var edgeSet = new HashSet<(int, int)>();
        var edges = new List<(int A, int B, bool IsLoop)>();
        while (connected.Count < roadHubs.Count)
        {
            int bestA = -1, bestB = -1;
            double bestDist = double.MaxValue;
            foreach (int a in connected)
            {
                for (int b = 0; b < roadHubs.Count; b++)
                {
                    if (connected.Contains(b)) continue;
                    double d = Dist(roadHubs[a].X, roadHubs[a].Y, roadHubs[b].X, roadHubs[b].Y);
                    if (d < bestDist)
                    {
                        bestDist = d;
                        bestA = a;
                        bestB = b;
                    }
                }
            }
            if (bestB < 0) break;
            connected.Add(bestB);
            if (bestDist < 680.0)
            {
                edges.Add((bestA, bestB, false));
                edgeSet.Add((Math.Min(bestA, bestB), Math.Max(bestA, bestB)));
            }
        }

        // 2. Candidate scenic regional loop roads (validated so they NEVER run parallel or form hairpin U-turns!)
        int extraLoops = 0;
        for (int i = 0; i < roadHubs.Count && extraLoops < 2; i++)
        {
            for (int j = i + 1; j < roadHubs.Count && extraLoops < 2; j++)
            {
                if (edgeSet.Contains((i, j))) continue;
                double d = Dist(roadHubs[i].X, roadHubs[i].Y, roadHubs[j].X, roadHubs[j].Y);
                if (d is >= 170.0 and <= 400.0)
                {
                    edges.Add((i, j, true));
                    edgeSet.Add((i, j));
                    extraLoops++;
                }
            }
        }

        const int agw = 160;
        const int agh = 100;
        double aCellW = ParchmentMap.LogicalWidth / (agw - 1);
        double aCellH = ParchmentMap.LogicalHeight / (agh - 1);

        var placedBridges = new List<Point>();

        foreach (var (ia, ib, isLoop) in edges)
        {
            var a = roadHubs[ia];
            var b = roadHubs[ib];

            var rawPath = FindAStarTradeRoad(
                new Point(a.X, a.Y), new Point(b.X, b.Y),
                field, landDist, mountainMask, riverMask,
                gw, gh, agw, agh, aCellW, aCellH, pxPerCell);

            if (rawPath.Count < 3) continue;

            // Gentle endpoint trim so dotted trails terminate cleanly at city outskirts (never floating in open grass!)
            var simplified = SimplifyAndTrimRoad(rawPath, Math.Min(a.HitRadius * 0.54, 18.0), Math.Min(b.HitRadius * 0.54, 18.0));
            if (simplified.Count < 2) continue;

            // STRICT anti-sea-crossing guard
            if (!IsRoadStrictlyOnLand(simplified, field, gw, gh, cellW, cellH))
                continue;

            var roadItem = new MapPathItem
            {
                Kind = "road",
                Width = 1.25,
                IsDashed = true,
                Tapered = false,
                NaturalMeander = true,
                Points = simplified.Select(p => new MapPoint(p.X, p.Y)).ToList()
            };
            var smoothRoad = ParchmentMapEngine.BuildRenderPathPoints(roadItem, map.Seed + (allRoads.Count + 1) * 97);

            // Reject loop roads that shadow an existing road closely (eliminates parallel double-tracks & hairpin V loops!)
            if (isLoop && !IsRoadDistinctFromExisting(smoothRoad, allRoads, minClearPx: 36.0))
                continue;

            map.Paths.Add(roadItem);
            allRoads.Add(smoothRoad);

            // Detect exact road-river intersections -> place the original upright stone_bridge sprite (no artificial rotation!)
            foreach (var river in riverPolylines)
            {
                if (TryFindPolylineIntersection(smoothRoad, river, out var crossPt, out _, out _))
                {
                    if (placedBridges.Any(bp => Dist(bp.X, bp.Y, crossPt.X, crossPt.Y) < 44.0)) continue;
                    if (settlements.Any(s => Dist(s.X, s.Y, crossPt.X, crossPt.Y) < 34.0)) continue;

                    int bgx = Math.Clamp((int)Math.Round(crossPt.X / cellW), 0, gw - 1);
                    int bgy = Math.Clamp((int)Math.Round(crossPt.Y / cellH), 0, gh - 1);
                    if (landDist[bgy * gw + bgx] * pxPerCell < 14.0) continue;

                    map.Stamps.Add(new MapStampItem
                    {
                        Kind = "stone_bridge",
                        Variant = 0,
                        X = crossPt.X,
                        Y = crossPt.Y,
                        Scale = 0.76,
                        Rotation = 0.0,
                        FlipX = false
                    });
                    placedBridges.Add(crossPt);
                }
            }
        }

        return allRoads;
    }

    private static bool IsRoadDistinctFromExisting(List<Point> cand, List<List<Point>> existing, double minClearPx)
    {
        if (existing.Count == 0 || cand.Count < 4) return true;
        int interiorCount = 0;
        int clearCount = 0;
        int i0 = Math.Max(1, cand.Count / 6);
        int i1 = Math.Min(cand.Count - 2, cand.Count - cand.Count / 6);
        for (int i = i0; i <= i1; i++)
        {
            interiorCount++;
            if (!IsNearAnyPolyline(existing, cand[i].X, cand[i].Y, minClearPx))
                clearCount++;
        }
        return interiorCount > 0 && (double)clearCount / interiorCount >= 0.58;
    }

    private static bool IsRoadStrictlyOnLand(List<Point> pts, byte[] field, int gw, int gh, double cellW, double cellH)
    {
        for (int i = 0; i < pts.Count - 1; i++)
        {
            var a = pts[i];
            var b = pts[i + 1];
            double d = Dist(a.X, a.Y, b.X, b.Y);
            int samples = Math.Max(2, (int)Math.Ceiling(d / 6.0));
            for (int s = 0; s <= samples; s++)
            {
                double t = (double)s / samples;
                int gx = Math.Clamp((int)Math.Round((a.X + (b.X - a.X) * t) / cellW), 0, gw - 1);
                int gy = Math.Clamp((int)Math.Round((a.Y + (b.Y - a.Y) * t) / cellH), 0, gh - 1);
                if (field[gy * gw + gx] < 128)
                    return false;
            }
        }
        return true;
    }

    private static List<Point> FindAStarTradeRoad(
        Point startWorld, Point endWorld,
        byte[] field, float[] landDist, float[] mountainMask, float[] riverMask,
        int gw, int gh, int agw, int agh, double aCellW, double aCellH, double pxPerCell)
    {
        int sx = Math.Clamp((int)Math.Round(startWorld.X / aCellW), 1, agw - 2);
        int sy = Math.Clamp((int)Math.Round(startWorld.Y / aCellH), 1, agh - 2);
        int gx = Math.Clamp((int)Math.Round(endWorld.X / aCellW), 1, agw - 2);
        int gy = Math.Clamp((int)Math.Round(endWorld.Y / aCellH), 1, agh - 2);

        int n = agw * agh;
        var gScore = new float[n];
        var cameFrom = new int[n];
        var closed = new bool[n];
        Array.Fill(gScore, float.PositiveInfinity);
        Array.Fill(cameFrom, -1);

        int startIdx = sy * agw + sx;
        int goalIdx = gy * agw + gx;
        gScore[startIdx] = 0f;

        var pq = new PriorityQueue<int, float>();
        pq.Enqueue(startIdx, (float)Dist(sx, sy, gx, gy));

        ReadOnlySpan<int> dxs = [-1, 1, 0, 0, -1, 1, -1, 1];
        ReadOnlySpan<int> dys = [0, 0, -1, 1, -1, -1, 1, 1];
        ReadOnlySpan<float> stepCosts = [1f, 1f, 1f, 1f, 1.414f, 1.414f, 1.414f, 1.414f];

        int expanded = 0;
        const int maxExpand = 9000;

        while (pq.Count > 0 && expanded++ < maxExpand)
        {
            int cur = pq.Dequeue();
            if (closed[cur]) continue;
            closed[cur] = true;
            if (cur == goalIdx) break;

            int cx = cur % agw;
            int cy = cur / agw;

            for (int k = 0; k < 8; k++)
            {
                int nx = cx + dxs[k];
                int ny = cy + dys[k];
                if (nx <= 1 || nx >= agw - 2 || ny <= 1 || ny >= agh - 2) continue;

                int nIdx = ny * agw + nx;
                if (closed[nIdx]) continue;

                int fx = Math.Clamp((int)Math.Round((double)nx * (gw - 1) / (agw - 1)), 0, gw - 1);
                int fy = Math.Clamp((int)Math.Round((double)ny * (gh - 1) / (agh - 1)), 0, gh - 1);
                int fIdx = fy * gw + fx;

                // Impassable ocean!
                if (field[fIdx] < 126) continue;

                // Terrain traversal cost: strongly avoids mountains, prefers lowland valleys, crosses rivers crisply!
                double inlandPx = landDist[fIdx] * pxPerCell;
                float terrainMult = 1.0f;
                if (inlandPx < 14.0) terrainMult += 3.5f;
                terrainMult += mountainMask[fIdx] * 16.0f;  // Roads wind gracefully AROUND mountain ranges!
                terrainMult += riverMask[fIdx] * 2.8f;      // Cross rivers perpendicularly at 1 ford instead of riding along riverbed

                float tentativeG = gScore[cur] + stepCosts[k] * terrainMult;
                if (tentativeG < gScore[nIdx])
                {
                    cameFrom[nIdx] = cur;
                    gScore[nIdx] = tentativeG;
                    float h = (float)Dist(nx, ny, gx, gy);
                    pq.Enqueue(nIdx, tentativeG + h * 1.08f);
                }
            }
        }

        if (cameFrom[goalIdx] < 0)
            return new List<Point>();

        var path = new List<Point>();
        int trace = goalIdx;
        while (trace >= 0)
        {
            int tx = trace % agw;
            int ty = trace / agw;
            path.Add(new Point(tx * aCellW, ty * aCellH));
            trace = cameFrom[trace];
        }
        path.Reverse();
        return path;
    }

    private static List<Point> SimplifyAndTrimRoad(List<Point> raw, double trimStartPx, double trimEndPx)
    {
        if (raw.Count < 3) return raw;

        // Trim start & end so dashed road exits cleanly from settlement edge
        int iStart = 0;
        double acc = 0;
        while (iStart < raw.Count - 2 && acc < trimStartPx)
        {
            acc += Dist(raw[iStart].X, raw[iStart].Y, raw[iStart + 1].X, raw[iStart + 1].Y);
            iStart++;
        }

        int iEnd = raw.Count - 1;
        acc = 0;
        while (iEnd > iStart + 1 && acc < trimEndPx)
        {
            acc += Dist(raw[iEnd].X, raw[iEnd].Y, raw[iEnd - 1].X, raw[iEnd - 1].Y);
            iEnd--;
        }

        // Sample control points ~26px apart for graceful smooth spline curves
        var result = new List<Point> { raw[iStart] };
        double segAcc = 0;
        for (int i = iStart + 1; i < iEnd; i++)
        {
            segAcc += Dist(raw[i - 1].X, raw[i - 1].Y, raw[i].X, raw[i].Y);
            if (segAcc >= 26.0)
            {
                result.Add(raw[i]);
                segAcc = 0;
            }
        }
        result.Add(raw[iEnd]);
        return result;
    }

    // ==================== STAGE 5: ECOLOGICAL BIOMES (FOREST BELTS, MARSHES, PLAINS) ====================

    private static void BuildEcologicalBiomes(
        ParchmentMap map, byte[] field, float[] landDist, float[] mountainMask, float[] forestMask, float[] riverMask,
        List<SettlementInfo> settlements, List<List<Point>> riverPolylines, List<List<Point>> roadPolylines,
        int gw, int gh, double cellW, double cellH, double pxPerCell, Random rng)
    {
        var forestPoints = new List<(double X, double Y, double R)>();

        bool CanPlaceBiome(double x, double y, double minSameDist, double settlementPad, double pathPad)
        {
            if (x < 70 || x > 1530 || y < 65 || y > 935) return false;
            int gx = Math.Clamp((int)Math.Round(x / cellW), 2, gw - 3);
            int gy = Math.Clamp((int)Math.Round(y / cellH), 2, gh - 3);
            if (field[gy * gw + gx] < 136 || landDist[gy * gw + gx] < 15.0 / pxPerCell) return false;
            if (mountainMask[gy * gw + gx] > 0.42f) return false;
            if (settlements.Any(s => Dist(s.X, s.Y, x, y) < s.HitRadius + settlementPad)) return false;
            if (IsNearAnyPolyline(riverPolylines, x, y, pathPad)) return false;
            if (IsNearAnyPolyline(roadPolylines, x, y, pathPad * 0.78)) return false;
            if (forestPoints.Any(f => Dist(f.X, f.Y, x, y) < minSameDist)) return false;
            return true;
        }

        // 5a. Epic Hand-Inked Forest Carpets composed of miniature single trees & micro-clusters!
        // Core packs canopies snugly into lush woodland seas; outer 20% feathers out into stray single trees & shrubs.
        string densityMode = string.IsNullOrWhiteSpace(map.BiomeDensity) ? "Classic" : map.BiomeDensity;
        int targetGroves = densityMode switch { "Sparse" => 7, "Epic" => 16, _ => 12 };
        int minTreesPerGrove = densityMode switch { "Sparse" => 24, "Epic" => 65, _ => 46 };
        int maxTreesPerGrove = densityMode switch { "Sparse" => 40, "Epic" => 105, _ => 76 };
        int totalStampCap = densityMode switch { "Sparse" => 380, "Epic" => 1420, _ => 960 };

        var forestFootprints = new List<(double X, double Y, double W, double H)>();
        var groveCenters = new List<(double X, double Y, bool IsPine, double RadiusX, double RadiusY, int TreeBudget)>();

        for (int tries = 0; tries < 720 && groveCenters.Count < targetGroves; tries++)
        {
            int gx = rng.Next(18, gw - 18);
            int gy = rng.Next(16, gh - 20);
            int idx = gy * gw + gx;
            double inlandPx = landDist[idx] * pxPerCell;
            if (field[idx] < 136 || inlandPx < 16.0 || mountainMask[idx] > 0.36f) continue;

            double wx = gx * cellW, wy = gy * cellH;
            if (settlements.Any(s => Dist(s.X, s.Y, wx, wy) < s.HitRadius + 32.0)) continue;
            if (groveCenters.Any(g => Dist(g.X, g.Y, wx, wy) < (densityMode == "Epic" ? 92.0 : 108.0))) continue;

            bool nearFoothill = mountainMask[idx] > 0.06f;
            bool isNorth = gy < gh * 0.48;
            bool isPine = (nearFoothill || isNorth)
                ? rng.NextDouble() < 0.76
                : rng.NextDouble() < 0.25;

            double rx = 86.0 + rng.NextDouble() * 54.0;
            double ry = 54.0 + rng.NextDouble() * 34.0;
            int budget = rng.Next(minTreesPerGrove, maxTreesPerGrove + 1);
            groveCenters.Add((wx, wy, isPine, rx, ry, budget));
        }

        // 5a-extra: Scan barren outer peninsulas & secondary islands so no sizable landmass looks strangely empty!
        int peninsulaGroves = 0;
        int maxPeninsulaGroves = densityMode == "Sparse" ? 2 : 5;
        for (int gy = 22; gy < gh - 22 && peninsulaGroves < maxPeninsulaGroves; gy += 14)
        {
            for (int gx = 22; gx < gw - 22 && peninsulaGroves < maxPeninsulaGroves; gx += 14)
            {
                int idx = gy * gw + gx;
                double inlandPx = landDist[idx] * pxPerCell;
                if (field[idx] < 136 || inlandPx < 15.0 || mountainMask[idx] > 0.25f) continue;

                double wx = gx * cellW, wy = gy * cellH;
                if (groveCenters.Any(g => Dist(g.X, g.Y, wx, wy) < 115.0)) continue;
                if (settlements.Any(s => Dist(s.X, s.Y, wx, wy) < 95.0)) continue;

                bool isPine = gy < gh * 0.50 || rng.NextDouble() < 0.45;
                groveCenters.Add((wx, wy, isPine, 62.0 + rng.NextDouble() * 28.0, 42.0 + rng.NextDouble() * 20.0,
                    densityMode == "Sparse" ? 18 : rng.Next(28, 48)));
                peninsulaGroves++;

                // Occasionally tuck a cozy seaside village onto a spacious remote peninsula!
                if (peninsulaGroves <= 2 && inlandPx >= 20.0 && settlements.All(s => Dist(s.X, s.Y, wx, wy) > 165.0)
                    && !IsNearAnyPolyline(riverPolylines, wx, wy, 22.0))
                {
                    AddSettlement(map, settlements, "village", "Hamlet", wx + 22.0, wy + 12.0, 0.86, rng.Next(2));
                }
            }
        }

        foreach (var grove in groveCenters)
        {
            int remaining = grove.TreeBudget;
            double stretchAng = rng.NextDouble() * Math.PI;
            double cosA = Math.Cos(stretchAng), sinA = Math.Sin(stretchAng);

            int maxTries = remaining * 9;
            for (int t = 0; t < maxTries && remaining > 0 && map.Stamps.Count < totalStampCap; t++)
            {
                // Skewed bell spread: lush cohesive forest core + organic feathered single-tree border!
                double uNorm = (rng.NextDouble() + rng.NextDouble() - 1.0);
                double vNorm = (rng.NextDouble() + rng.NextDouble() - 1.0);
                double u = uNorm * grove.RadiusX;
                double v = vNorm * grove.RadiusY;
                double wx = grove.X + u * cosA - v * sinA;
                double wy = grove.Y + u * sinA + v * cosA;

                double radFrac = Math.Clamp(Math.Sqrt(uNorm * uNorm + vNorm * vNorm), 0.0, 1.0);

                // Low-frequency woodland shape noise carves organic bays & natural meadows inside/around each forest!
                double shapeNoise = ParchmentMapEngine.Fbm(wx * 0.018, wy * 0.018, map.Seed + 413, 3);
                if (radFrac > 0.52 && shapeNoise < 0.34 + (radFrac - 0.52) * 0.45) continue;

                bool isCore = radFrac < 0.64;
                string kind;
                if (grove.IsPine)
                {
                    kind = isCore
                        ? (rng.NextDouble() < 0.54 ? "pine_mini" : "pine_single")
                        : (rng.NextDouble() < 0.78 ? "pine_single" : "pine_mini");
                }
                else
                {
                    kind = isCore
                        ? (rng.NextDouble() < 0.52 ? "deciduous_mini" : "deciduous_single")
                        : (rng.NextDouble() < 0.24 ? "deciduous_bush" : "deciduous_single");
                }

                int variant = (!isCore && kind == "pine_mini")
                    ? 2
                    : rng.Next(ParchmentStampSprites.GetVariantCount(kind));
                double scale = Math.Clamp((1.08 - radFrac * 0.26) * (0.82 + rng.NextDouble() * 0.36), 0.68, 1.26);
                var tMeta = ParchmentStampSprites.ResolveSprite(kind, variant);
                var (fw, fh) = ParchmentStampSprites.GetLogicalFootprint(kind, variant, scale);

                // Terrain & obstacle checks (including full-footprint land containment!)
                if (wx < 64 || wx > 1536 || wy < 60 || wy > 940) continue;
                int gx = Math.Clamp((int)Math.Round(wx / cellW), 2, gw - 3);
                int gy = Math.Clamp((int)Math.Round(wy / cellH), 2, gh - 3);
                if (field[gy * gw + gx] < 136 || landDist[gy * gw + gx] < 10.0 / pxPerCell) continue;
                if (!ParchmentMapEngine.IsStampFootprintInsideLand(field, gw, gh, wx, wy, fw, fh, tMeta.AnchorYRatio, marginPx: 2.0)) continue;
                if (mountainMask[gy * gw + gx] > 0.46f) continue;
                if (settlements.Any(s => Dist(s.X, s.Y, wx, wy) < s.HitRadius + 14.0)) continue;
                if (IsNearAnyPolyline(riverPolylines, wx, wy, 10.0)) continue;
                if (IsNearAnyPolyline(roadPolylines, wx, wy, 8.5)) continue;

                // Lush canopy carpet packing in core, organically loosening toward forest edges (±30% random spacing!)
                double fringeLoosen = isCore ? 1.0 : 1.42;
                double randSpace = (0.72 + rng.NextDouble() * 0.56) * fringeLoosen;
                bool overlap = false;
                for (int fi = 0; fi < forestFootprints.Count; fi++)
                {
                    var fp = forestFootprints[fi];
                    double dx = wx - fp.X;
                    if (Math.Abs(dx) > 48.0) continue;
                    double dy = wy - fp.Y;
                    if (Math.Abs(dy) > 40.0) continue;
                    double rx = (fw + fp.W) * 0.27 * randSpace;
                    double ry = (fh + fp.H) * 0.19 * randSpace;
                    double nx = dx / Math.Max(4.0, rx);
                    double ny = dy / Math.Max(3.5, ry);
                    if (nx * nx + ny * ny < 1.0) { overlap = true; break; }
                }
                if (overlap) continue;

                map.Stamps.Add(new MapStampItem
                {
                    Kind = kind,
                    Variant = variant,
                    X = wx,
                    Y = wy,
                    Scale = scale,
                    Rotation = (rng.NextDouble() - 0.5) * 6.5,
                    FlipX = rng.NextDouble() < 0.5
                });
                forestFootprints.Add((wx, wy, fw, fh));
                forestPoints.Add((wx, wy, fw * 0.45));
                StampFieldCircle(forestMask, gw, gh, wx / cellW, wy / cellH, 9.0 / pxPerCell, 1.0f);
                remaining--;
            }
        }

        // 5b. Coastal & Delta Marshes specifically near river estuaries & low sheltered coves
        int marshes = 0;
        var mouths = riverPolylines.Where(r => r.Count > 0).Select(r => r[^1]).ToList();
        foreach (var mouth in mouths)
        {
            for (int tries = 0; tries < 28 && marshes < 5; tries++)
            {
                double ang = rng.NextDouble() * Math.PI * 2.0;
                double d = 24.0 + rng.NextDouble() * 44.0;
                double wx = mouth.X + Math.Cos(ang) * d;
                double wy = mouth.Y + Math.Sin(ang) * d;
                if (!CanPlaceBiome(wx, wy, minSameDist: 34.0, settlementPad: 28.0, pathPad: 14.0)) continue;

                map.Stamps.Add(new MapStampItem
                {
                    Kind = "marsh_tuft",
                    Variant = 0,
                    X = wx,
                    Y = wy,
                    Scale = 0.72 + rng.NextDouble() * 0.22,
                    FlipX = rng.NextDouble() < 0.5
                });
                forestPoints.Add((wx, wy, 24));
                marshes++;
                break;
            }
        }

        // 5c. Sparse tasteful lowland meadow grass tufts in open plains (zero clutter!)
        int grassPlaced = 0;
        for (int tries = 0; tries < 140 && grassPlaced < 8; tries++)
        {
            int gx = rng.Next(20, gw - 20);
            int gy = rng.Next(18, gh - 20);
            int idx = gy * gw + gx;
            if (field[idx] < 136 || landDist[idx] < 24.0 / pxPerCell || mountainMask[idx] > 0.20f || forestMask[idx] > 0.20f) continue;

            double wx = gx * cellW, wy = gy * cellH;
            if (!CanPlaceBiome(wx, wy, minSameDist: 52.0, settlementPad: 34.0, pathPad: 18.0)) continue;

            map.Stamps.Add(new MapStampItem
            {
                Kind = "meadow_grass",
                Variant = 0,
                X = wx,
                Y = wy,
                Scale = 0.72 + rng.NextDouble() * 0.22,
                FlipX = rng.NextDouble() < 0.5
            });
            forestPoints.Add((wx, wy, 30));
            grassPlaced++;
        }
    }

    // ==================== STAGE 6: MARITIME COMPOSITION ====================

    private static void PlaceMaritimeOrnaments(
        ParchmentMap map, byte[] field, float[] seaDist,
        int gw, int gh, double cellW, double cellH, double pxPerCell, Random rng)
    {
        var seaPlaced = new List<Point>();

        bool CanPlaceSea(double x, double y, double minSeaPx, double minGap)
        {
            if (x < 92 || x > 1508 || y < 88 || y > 912) return false;
            int gx = Math.Clamp((int)Math.Round(x / cellW), 1, gw - 2);
            int gy = Math.Clamp((int)Math.Round(y / cellH), 1, gh - 2);
            if (field[gy * gw + gx] >= 120 || seaDist[gy * gw + gx] * pxPerCell < minSeaPx) return false;
            if (Dist(x, y, map.CartoucheX, map.CartoucheY) < 195) return false;
            if (Dist(x, y, map.CompassX, map.CompassY) < 118) return false;
            if (seaPlaced.Any(p => Dist(p.X, p.Y, x, y) < minGap)) return false;
            return true;
        }

        // 2 classic tall sailing ships gracefully flanking the compass rose in open water (like the reference map!)
        var shipTargets = new (double PrefX, double PrefY, int Variant, double Scale)[]
        {
            (map.CompassX - 185, map.CompassY - 45, 0, 0.94),
            (map.CompassX + 195, map.CompassY - 55, 1, 0.86),
        };
        foreach (var st in shipTargets)
        {
            Point? chosen = null;
            double bestScore = -9999;
            for (int tries = 0; tries < 220; tries++)
            {
                double x = tries < 90
                    ? st.PrefX + (rng.NextDouble() - 0.5) * 240
                    : 110 + rng.NextDouble() * 1380;
                double y = tries < 90
                    ? st.PrefY + (rng.NextDouble() - 0.5) * 180
                    : 100 + rng.NextDouble() * 800;
                if (!CanPlaceSea(x, y, minSeaPx: 44.0, minGap: 140.0)) continue;
                double sc = 300.0 - Dist(x, y, st.PrefX, st.PrefY) * 0.5;
                if (sc > bestScore) { bestScore = sc; chosen = new Point(x, y); }
            }
            if (chosen.HasValue)
            {
                map.Stamps.Add(new MapStampItem
                {
                    Kind = "sailing_ship",
                    Variant = st.Variant,
                    X = chosen.Value.X,
                    Y = chosen.Value.Y,
                    Scale = st.Scale,
                    FlipX = st.Variant == 1
                });
                seaPlaced.Add(chosen.Value);
            }
        }

        // 1 classic sea serpent / whale in an outer deep-ocean corner (far lower-right or upper-left)
        var monsterTargets = new[] { new Point(1410, 845), new Point(175, 165), new Point(1400, 170) };
        Point? monsterPt = null;
        foreach (var mt in monsterTargets)
        {
            for (int tries = 0; tries < 80; tries++)
            {
                double x = mt.X + (rng.NextDouble() - 0.5) * 160;
                double y = mt.Y + (rng.NextDouble() - 0.5) * 130;
                if (CanPlaceSea(x, y, minSeaPx: 48.0, minGap: 140.0))
                {
                    monsterPt = new Point(x, y);
                    break;
                }
            }
            if (monsterPt.HasValue) break;
        }
        if (monsterPt.HasValue)
        {
            map.Stamps.Add(new MapStampItem
            {
                Kind = "sea_serpent",
                Variant = 0,
                X = monsterPt.Value.X,
                Y = monsterPt.Value.Y,
                Scale = 0.96,
                FlipX = monsterPt.Value.X < 800
            });
            seaPlaced.Add(monsterPt.Value);
        }

        // 2 subtle hand-inked sea wave accents in open water
        for (int wIdx = 0; wIdx < 2; wIdx++)
        {
            for (int tries = 0; tries < 140; tries++)
            {
                double x = 120 + rng.NextDouble() * 1360;
                double y = 110 + rng.NextDouble() * 780;
                if (!CanPlaceSea(x, y, minSeaPx: 38.0, minGap: 120.0)) continue;
                map.Stamps.Add(new MapStampItem
                {
                    Kind = "sea_waves",
                    Variant = 0,
                    X = x,
                    Y = y,
                    Scale = 0.78 + rng.NextDouble() * 0.18
                });
                seaPlaced.Add(new Point(x, y));
                break;
            }
        }
    }

    // ==================== STAGE 7: ZERO-OVERLAP, MARGIN-SAFE CALLIGRAPHIC LABELS ====================

    private static void PlaceSmartCalligraphicLabels(
        ParchmentMap map, byte[] field, float[] seaDist,
        List<SettlementInfo> settlements, List<Point> mountainCenters, List<List<Point>> riverPolylines,
        int gw, int gh, double cellW, double cellH, double pxPerCell)
    {
        var labelBoxes = new List<Rect>();

        Rect MakeLabelBox(double cx, double cy, string text, double fontSize, double spacing)
        {
            double w = Math.Max(54, text.Length * (fontSize + spacing) * 0.68) + 18;
            double h = fontSize * 1.55 + 10;
            return new Rect(cx - w * 0.5, cy - h * 0.5, w, h);
        }

        bool IsInsideSafeFrame(Rect box)
            => box.Left >= 68 && box.Right <= ParchmentMap.LogicalWidth - 68
            && box.Top >= 62 && box.Bottom <= ParchmentMap.LogicalHeight - 62;

        double ScoreLabelPlacement(Rect box, bool allowOverLand, bool preferOcean)
        {
            if (!IsInsideSafeFrame(box)) return -1e6;
            if (labelBoxes.Any(b => b.IntersectsWith(box))) return -1e5;

            var center = new Point(box.X + box.Width * 0.5, box.Y + box.Height * 0.5);

            // Never collide with Compass Rose or Scroll Cartouche!
            if (Dist(center.X, center.Y, map.CompassX, map.CompassY) < 92 + box.Width * 0.35) return -1e5;
            var cartBox = new Rect(map.CartoucheX - 185, map.CartoucheY - 58, 370, 116);
            if (cartBox.IntersectsWith(box)) return -1e5;

            double penalty = 0;

            // Penalize overlapping ANY settlement, mountain, or stamp!
            foreach (var s in map.Stamps)
            {
                double hr = ParchmentStampArt.GetInfo(s.Kind).HitRadius * s.Scale;
                var sBox = new Rect(s.X - hr * 0.85, s.Y - hr * 0.85, hr * 1.7, hr * 1.7);
                if (sBox.IntersectsWith(box))
                {
                    bool isImportant = !ParchmentStampArt.GetInfo(s.Kind).IsBrushable || s.Kind.StartsWith("mountain_");
                    penalty += isImportant ? 500.0 : 120.0;
                }
            }

            // Penalize crossing rivers
            if (IsNearAnyPolyline(riverPolylines, center.X, center.Y, 22.0))
                penalty += 180.0;

            if (preferOcean)
            {
                int gx = Math.Clamp((int)Math.Round(center.X / cellW), 1, gw - 2);
                int gy = Math.Clamp((int)Math.Round(center.Y / cellH), 1, gh - 2);
                if (field[gy * gw + gx] >= 120) return -1e5;
                double seaClear = seaDist[gy * gw + gx] * pxPerCell;
                if (seaClear < 36.0) penalty += 400.0;
                return seaClear * 3.0 - penalty;
            }

            return (allowOverLand ? 100.0 : 0.0) - penalty;
        }

        void TryPlaceAroundFeature(double fx, double fy, double radiusY, string text, string preset,
            double fontSize, double spacing, bool bold, bool italic)
        {
            var offsets = new (double Dx, double Dy)[]
            {
                (0, radiusY + 14),
                (0, -(radiusY + 14)),
                (radiusY + 34, 4),
                (-(radiusY + 34), 4),
                (radiusY + 26, radiusY + 10),
                (-(radiusY + 26), radiusY + 10),
                (radiusY + 26, -(radiusY + 10)),
                (-(radiusY + 26), -(radiusY + 10)),
            };

            Point? bestPt = null;
            Rect bestBox = default;
            double bestSc = -500.0; // Refuse to place if every candidate collides severely!

            foreach (var (dx, dy) in offsets)
            {
                double cx = fx + dx, cy = fy + dy;
                var box = MakeLabelBox(cx, cy, text, fontSize, spacing);
                double sc = ScoreLabelPlacement(box, allowOverLand: true, preferOcean: false);
                if (sc > bestSc)
                {
                    bestSc = sc;
                    bestPt = new Point(cx, cy);
                    bestBox = box;
                }
            }

            if (bestPt.HasValue)
            {
                map.Labels.Add(new MapLabelItem
                {
                    Text = text,
                    Preset = preset,
                    X = bestPt.Value.X,
                    Y = bestPt.Value.Y,
                    FontSize = fontSize,
                    LetterSpacing = spacing,
                    IsBold = bold,
                    IsItalic = italic
                });
                labelBoxes.Add(bestBox);
            }
        }

        // 1. Capital Label
        var cap = settlements.FirstOrDefault(s => s.Role == "Capital");
        if (cap is not null)
            TryPlaceAroundFeature(cap.X, cap.Y, cap.HitRadius, "王 都 圣 城", "City", 14.5, 2.0, bold: true, italic: false);

        // 2. Port Label
        var port = settlements.FirstOrDefault(s => s.Role == "Port");
        if (port is not null)
            TryPlaceAroundFeature(port.X, port.Y, port.HitRadius, "暮 潮 港", "City", 13.0, 1.6, bold: true, italic: false);

        // 3. Secondary Fortress City Label
        var city = settlements.FirstOrDefault(s => s.Role == "City");
        if (city is not null)
            TryPlaceAroundFeature(city.X, city.Y, city.HitRadius, "白 岩 要 塞", "City", 13.0, 1.6, bold: true, italic: false);

        // 4. Main Mountain Chain Label (placed cleanly above or beside ridge, never stamping over towers/peaks!)
        if (mountainCenters.Count >= 3)
        {
            double avgX = mountainCenters.Average(p => p.X);
            double minY = mountainCenters.Min(p => p.Y);
            TryPlaceAroundFeature(avgX, minY, 26, "苍 脊 山 脉", "Mountain", 15.0, 3.8, bold: true, italic: true);
        }

        // 5. Open-Ocean Label (searches widest safe ocean pocket well away from scroll cartouche!)
        {
            string oceanText = "无 尽 星 汐 海";
            Point? bestOcean = null;
            double bestSc = -1e4;
            for (int gy = 18; gy < gh - 18; gy += 6)
            {
                for (int gx = 24; gx < gw - 24; gx += 8)
                {
                    int idx = gy * gw + gx;
                    if (field[idx] >= 115 || seaDist[idx] * pxPerCell < 54.0) continue;
                    double wx = gx * cellW, wy = gy * cellH;
                    // Keep well clear of the bottom-left scroll cartouche so composition stays balanced!
                    if (Dist(wx, wy, map.CartoucheX, map.CartoucheY) < 330.0) continue;
                    var box = MakeLabelBox(wx, wy, oceanText, 19.0, 6.5);
                    double sc = ScoreLabelPlacement(box, allowOverLand: false, preferOcean: true);
                    if (sc > bestSc)
                    {
                        bestSc = sc;
                        bestOcean = new Point(wx, wy);
                    }
                }
            }
            if (bestOcean.HasValue)
            {
                map.Labels.Add(new MapLabelItem
                {
                    Text = oceanText,
                    Preset = "Ocean",
                    X = bestOcean.Value.X,
                    Y = bestOcean.Value.Y,
                    FontSize = 19.0,
                    LetterSpacing = 6.5,
                    IsItalic = true,
                    IsBold = false,
                    Rotation = bestOcean.Value.X > 800 ? -5 : 5
                });
            }
        }
    }

    // ==================== GEOMETRY & FIELD HELPERS ====================

    private static Point FindBestOpenOceanPocket(
        byte[] field, float[] seaDist, int gw, int gh, double cellW, double cellH,
        double preferX, double preferY, double avoidX, double avoidY, double minAvoidDist)
    {
        Point best = new(preferX, preferY);
        double bestScore = -1e9;
        for (int gy = 22; gy < gh - 14; gy += 3)
        {
            for (int gx = 18; gx < gw - 18; gx += 3)
            {
                int idx = gy * gw + gx;
                if (field[idx] >= 115) continue;
                double wx = gx * cellW, wy = gy * cellH;
                if (wx < 140 || wx > 1460 || wy < 140 || wy > 880) continue;
                if (Dist(wx, wy, avoidX, avoidY) < minAvoidDist) continue;
                double sc = seaDist[idx] * 26.0 - Dist(wx, wy, preferX, preferY) * 0.45;
                if (sc > bestScore)
                {
                    bestScore = sc;
                    best = new Point(wx, wy);
                }
            }
        }
        return best;
    }

    private static void StampFieldCircle(float[] field, int gw, int gh, double cx, double cy, double radCells, float peakVal)
    {
        int x0 = Math.Max(0, (int)Math.Floor(cx - radCells));
        int x1 = Math.Min(gw - 1, (int)Math.Ceiling(cx + radCells));
        int y0 = Math.Max(0, (int)Math.Floor(cy - radCells));
        int y1 = Math.Min(gh - 1, (int)Math.Ceiling(cy + radCells));
        double invR = 1.0 / Math.Max(0.5, radCells);

        for (int y = y0; y <= y1; y++)
        {
            for (int x = x0; x <= x1; x++)
            {
                double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) * invR;
                if (d >= 1.0) continue;
                float val = (float)((1.0 - d * d) * peakVal);
                int idx = y * gw + x;
                if (val > field[idx]) field[idx] = val;
            }
        }
    }

    private static void MarkPolylineOnField(float[] field, List<Point> pts, int gw, int gh, double cellW, double cellH, float radiusCells)
    {
        foreach (var p in pts)
            StampFieldCircle(field, gw, gh, p.X / cellW, p.Y / cellH, radiusCells, 1.0f);
    }

    private static double PolylineLength(List<Point> pts)
    {
        double sum = 0;
        for (int i = 1; i < pts.Count; i++)
            sum += Dist(pts[i - 1].X, pts[i - 1].Y, pts[i].X, pts[i].Y);
        return sum;
    }

    private static bool IsNearAnyPolyline(List<List<Point>> lines, double x, double y, double tol)
    {
        var p = new Point(x, y);
        foreach (var pts in lines)
        {
            for (int i = 0; i < pts.Count - 1; i++)
            {
                if (DistPointToSegment(p, pts[i], pts[i + 1]) <= tol)
                    return true;
            }
        }
        return false;
    }

    private static double MinDistToPolylines(List<List<Point>> lines, double x, double y)
    {
        double minD = double.MaxValue;
        var p = new Point(x, y);
        foreach (var pts in lines)
        {
            for (int i = 0; i < pts.Count - 1; i++)
            {
                double d = DistPointToSegment(p, pts[i], pts[i + 1]);
                if (d < minD) minD = d;
            }
        }
        return minD;
    }

    private static bool TryFindPolylineIntersection(
        List<Point> road, List<Point> river, out Point hit, out double roadAngleDeg, out double riverFrac)
    {
        hit = default;
        roadAngleDeg = 0;
        riverFrac = 0.5;
        for (int i = 0; i < road.Count - 1; i++)
        {
            for (int j = 0; j < river.Count - 1; j++)
            {
                if (SegmentsIntersect(road[i], road[i + 1], river[j], river[j + 1], out hit))
                {
                    var rA = road[Math.Max(0, i - 1)];
                    var rB = road[Math.Min(road.Count - 1, i + 2)];
                    roadAngleDeg = Math.Atan2(rB.Y - rA.Y, rB.X - rA.X) * 180.0 / Math.PI;
                    riverFrac = (double)j / Math.Max(1, river.Count - 1);
                    return true;
                }
            }
        }
        return false;
    }

    private static bool SegmentsIntersect(Point a, Point b, Point c, Point d, out Point pt)
    {
        pt = default;
        double rX = b.X - a.X, rY = b.Y - a.Y;
        double sX = d.X - c.X, sY = d.Y - c.Y;
        double denom = rX * sY - rY * sX;
        if (Math.Abs(denom) < 1e-6) return false;

        double t = ((c.X - a.X) * sY - (c.Y - a.Y) * sX) / denom;
        double u = ((c.X - a.X) * rY - (c.Y - a.Y) * rX) / denom;
        if (t >= 0.0 && t <= 1.0 && u >= 0.0 && u <= 1.0)
        {
            pt = new Point(a.X + t * rX, a.Y + t * rY);
            return true;
        }
        return false;
    }

    private static double NormalizeBridgeAngle(double riverAngleDeg)
    {
        // Bridge spans perpendicular to river flow; keep angle upright in [-90, 90]
        double a = riverAngleDeg + 90.0;
        while (a > 90.0) a -= 180.0;
        while (a < -90.0) a += 180.0;
        return a;
    }

    private static double DistPointToSegment(Point p, Point a, Point b)
    {
        double dx = b.X - a.X, dy = b.Y - a.Y;
        double lenSq = dx * dx + dy * dy;
        if (lenSq < 1e-6) return Dist(p.X, p.Y, a.X, a.Y);
        double t = Math.Clamp(((p.X - a.X) * dx + (p.Y - a.Y) * dy) / lenSq, 0.0, 1.0);
        return Dist(p.X, p.Y, a.X + t * dx, a.Y + t * dy);
    }

    private static double Smoothstep(double edge0, double edge1, double x)
    {
        double t = Math.Clamp((x - edge0) / Math.Max(1e-6, edge1 - edge0), 0.0, 1.0);
        return t * t * (3.0 - 2.0 * t);
    }

    private static double Dist(double x1, double y1, double x2, double y2)
        => Math.Sqrt((x1 - x2) * (x1 - x2) + (y1 - y2) * (y1 - y2));
}
