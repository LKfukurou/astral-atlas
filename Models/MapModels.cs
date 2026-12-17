using System.Collections.ObjectModel;
using System.IO;
using System.IO.Compression;
using System.Text.Json.Serialization;
using StarAtlas.Helpers;

namespace StarAtlas.Models;

/// <summary>
/// Pluggable map visual style pack so future styles (watercolor parchment,
/// eastern ink scroll, astral star chart, etc.) can swap seamlessly over the same map data.
/// </summary>
public sealed class MapStylePack
{
    public string Id { get; init; } = "medieval_parchment_ink";
    public string Name { get; init; } = "中世纪牛皮纸手绘 · 古墨单色";
    public string Description { get; init; } = "做旧牛皮纸纹 + 纯棕褐蘸水笔墨线 + 多重海岸波纹 + 古典刻度边框";

    public string PaperBaseHex { get; init; } = "#E1CCA6";
    public string PaperHighlightHex { get; init; } = "#ECDCC0";
    public string PaperEdgeVignetteHex { get; init; } = "#AE8B5B";
    public string OceanPaperHex { get; init; } = "#D6BE96";
    public string LandPaperHex { get; init; } = "#E9D8B8";

    public string InkPrimaryHex { get; init; } = "#2B1E14";
    public string InkSecondaryHex { get; init; } = "#4B3725";
    public string InkSoftHex { get; init; } = "#725940";
    public string CoastShadowHex { get; init; } = "#A5855C";
    public string RippleInkHex { get; init; } = "#5A4430";
    public string RhumbLineHex { get; init; } = "#6A533C";
    public string CartoucheFillHex { get; init; } = "#EFE1C4";
    public string BorderFrameHex { get; init; } = "#392819";

    public string DisplayFont { get; init; } = "STZhongsong, SimSun, Georgia, Palatino Linotype";
    public string BodyFont { get; init; } = "KaiTi, STZhongsong, SimSun, Georgia";

    public static MapStylePack MedievalParchmentInk { get; } = new();

    public static IReadOnlyList<MapStylePack> AllStyles { get; } =
    [
        MedievalParchmentInk
    ];

    public static MapStylePack Resolve(string? styleId)
        => AllStyles.FirstOrDefault(s => string.Equals(s.Id, styleId, StringComparison.OrdinalIgnoreCase))
           ?? MedievalParchmentInk;
}

public class MapPoint
{
    public double X { get; set; }
    public double Y { get; set; }

    public MapPoint() { }
    public MapPoint(double x, double y) { X = x; Y = y; }
}

public class MapStampItem : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _kind = "mountain_peak";
    private int _variant;
    private double _x;
    private double _y;
    private double _scale = 1.0;
    private double _rotation;
    private bool _flipX;
    private string _displayName = string.Empty;
    private string _linkedLoreId = string.Empty;
    private string _linkedChildMapId = string.Empty;
    private string _locationNote = string.Empty;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Kind { get => _kind; set => SetProperty(ref _kind, value); }
    public int Variant { get => _variant; set => SetProperty(ref _variant, value); }
    public double X { get => _x; set => SetProperty(ref _x, value); }
    public double Y { get => _y; set => SetProperty(ref _y, value); }
    public double Scale { get => _scale; set => SetProperty(ref _scale, value); }
    public double Rotation { get => _rotation; set => SetProperty(ref _rotation, value); }
    public bool FlipX { get => _flipX; set => SetProperty(ref _flipX, value); }
    public string DisplayName { get => _displayName; set => SetProperty(ref _displayName, value); }
    public string LinkedLoreId { get => _linkedLoreId; set => SetProperty(ref _linkedLoreId, value); }
    public string LinkedChildMapId { get => _linkedChildMapId; set => SetProperty(ref _linkedChildMapId, value); }
    public string LocationNote { get => _locationNote; set => SetProperty(ref _locationNote, value); }
}

public class MapPathItem : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _kind = "river"; // river | road | sea_route
    private double _width = 2.4;
    private bool _isDashed;
    private bool _tapered = true;
    private bool _naturalMeander = true;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Kind { get => _kind; set => SetProperty(ref _kind, value); }
    public double Width { get => _width; set => SetProperty(ref _width, value); }
    public bool IsDashed { get => _isDashed; set => SetProperty(ref _isDashed, value); }
    public bool Tapered { get => _tapered; set => SetProperty(ref _tapered, value); }
    public bool NaturalMeander { get => _naturalMeander; set => SetProperty(ref _naturalMeander, value); }
    public List<MapPoint> Points { get; set; } = new();
}

public class MapLabelItem : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _text = "未命名地名";
    private string _preset = "City"; // Continent | Ocean | Region | Mountain | City
    private double _x = 800;
    private double _y = 500;
    private double _fontSize = 18;
    private double _letterSpacing = 1.5;
    private double _rotation;
    private bool _isItalic;
    private bool _isBold = true;
    private string _linkedLoreId = string.Empty;
    private string _linkedChildMapId = string.Empty;
    private string _locationNote = string.Empty;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Text { get => _text; set => SetProperty(ref _text, value); }
    public string Preset { get => _preset; set => SetProperty(ref _preset, value); }
    public double X { get => _x; set => SetProperty(ref _x, value); }
    public double Y { get => _y; set => SetProperty(ref _y, value); }
    public double FontSize { get => _fontSize; set => SetProperty(ref _fontSize, value); }
    public double LetterSpacing { get => _letterSpacing; set => SetProperty(ref _letterSpacing, value); }
    public double Rotation { get => _rotation; set => SetProperty(ref _rotation, value); }
    public bool IsItalic { get => _isItalic; set => SetProperty(ref _isItalic, value); }
    public bool IsBold { get => _isBold; set => SetProperty(ref _isBold, value); }
    public string LinkedLoreId { get => _linkedLoreId; set => SetProperty(ref _linkedLoreId, value); }
    public string LinkedChildMapId { get => _linkedChildMapId; set => SetProperty(ref _linkedChildMapId, value); }
    public string LocationNote { get => _locationNote; set => SetProperty(ref _locationNote, value); }
}

/// <summary>
/// Lightweight invisible-on-export map anchor point for attaching Lore, Characters, Events, or Child Maps
/// to open regions (forests, seas, mountain passes, unnamed plains) without adding visual clutter.
/// </summary>
public class MapAnchorItem : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _name = "新地点锚点";
    private double _x = 800;
    private double _y = 500;
    private string _linkedLoreId = string.Empty;
    private string _linkedChildMapId = string.Empty;
    private string _locationNote = string.Empty;
    private string _iconKind = "Star"; // Star | Region | Secret

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public double X { get => _x; set => SetProperty(ref _x, value); }
    public double Y { get => _y; set => SetProperty(ref _y, value); }
    public string LinkedLoreId { get => _linkedLoreId; set => SetProperty(ref _linkedLoreId, value); }
    public string LinkedChildMapId { get => _linkedChildMapId; set => SetProperty(ref _linkedChildMapId, value); }
    public string LocationNote { get => _locationNote; set => SetProperty(ref _locationNote, value); }
    public string IconKind { get => _iconKind; set => SetProperty(ref _iconKind, value); }
}

/// <summary>
/// Hand-inked antique cartographic Faction Territory / Kingdom Frontier border &amp; whisper-soft edge wash.
/// </summary>
public class MapTerritoryItem : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _name = "新势力疆域";
    private string _linkedFactionLoreId = string.Empty;
    private string _borderColorHex = "#7C3A2D"; // Muted antique heraldic vermilion-sepia
    private double _fillOpacity = 0.09;
    private bool _isClosed = true;
    private string _note = string.Empty;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public string LinkedFactionLoreId { get => _linkedFactionLoreId; set => SetProperty(ref _linkedFactionLoreId, value); }
    public string BorderColorHex { get => _borderColorHex; set => SetProperty(ref _borderColorHex, value); }
    public double FillOpacity { get => _fillOpacity; set => SetProperty(ref _fillOpacity, value); }
    public bool IsClosed { get => _isClosed; set => SetProperty(ref _isClosed, value); }
    public string Note { get => _note; set => SetProperty(ref _note, value); }
    public List<MapPoint> Points { get; set; } = new();
}

public class MapBridgeItem
{
    public double X { get; set; }
    public double Y { get; set; }
    public double RoadAngleDeg { get; set; }
    public double SpanWidth { get; set; } = 22.0;
}

public class ParchmentMap : ObservableObject
{
    public const double LogicalWidth = 1600.0;
    public const double LogicalHeight = 1000.0;
    public const int DefaultGridWidth = 480;
    public const int DefaultGridHeight = 300;

    private string _id = Guid.NewGuid().ToString("N");
    private string _name = "新古卷地图";
    private string _styleId = "medieval_parchment_ink";
    private int _seed = 104729;
    private string _continentTemplate = "Continent"; // Continent | Archipelago | TwinContinents | FjordPeninsula
    private string _biomeDensity = "Classic";        // Sparse | Classic | Epic

    private int _gridWidth = DefaultGridWidth;
    private int _gridHeight = DefaultGridHeight;
    private string _landFieldCompressed = string.Empty;

    private bool _showBorderFrame = true;
    private bool _showPaperCreases = true;
    private bool _showCompassRose = true;
    private bool _showRhumbLines = true;
    private bool _showScrollCartouche = true;
    private bool _showSeaRipples = true;
    private bool _showTerritories = true;
    private string _parentMapId = string.Empty;

    private string _cartoucheTitle = "银穹古陆全图";
    private string _cartoucheSubtitle = "ASTRAL CHRONICLE";
    private double _cartoucheX = 250;
    private double _cartoucheY = 865;
    private double _cartoucheScale = 1.0;

    private double _compassX = 1040;
    private double _compassY = 825;
    private double _compassScale = 1.0;
    private int _compassVariant;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public string StyleId { get => _styleId; set => SetProperty(ref _styleId, value); }
    public int Seed { get => _seed; set => SetProperty(ref _seed, value); }
    public string ContinentTemplate { get => _continentTemplate; set => SetProperty(ref _continentTemplate, value); }
    public string BiomeDensity { get => _biomeDensity; set => SetProperty(ref _biomeDensity, value); }

    public int GridWidth { get => _gridWidth; set => SetProperty(ref _gridWidth, value); }
    public int GridHeight { get => _gridHeight; set => SetProperty(ref _gridHeight, value); }
    public string LandFieldCompressed { get => _landFieldCompressed; set => SetProperty(ref _landFieldCompressed, value); }

    public bool ShowBorderFrame { get => _showBorderFrame; set => SetProperty(ref _showBorderFrame, value); }
    public bool ShowPaperCreases { get => _showPaperCreases; set => SetProperty(ref _showPaperCreases, value); }
    public bool ShowCompassRose { get => _showCompassRose; set => SetProperty(ref _showCompassRose, value); }
    public bool ShowRhumbLines { get => _showRhumbLines; set => SetProperty(ref _showRhumbLines, value); }
    public bool ShowScrollCartouche { get => _showScrollCartouche; set => SetProperty(ref _showScrollCartouche, value); }
    public bool ShowSeaRipples { get => _showSeaRipples; set => SetProperty(ref _showSeaRipples, value); }
    public bool ShowTerritories { get => _showTerritories; set => SetProperty(ref _showTerritories, value); }
    public string ParentMapId { get => _parentMapId; set => SetProperty(ref _parentMapId, value); }

    public string CartoucheTitle { get => _cartoucheTitle; set => SetProperty(ref _cartoucheTitle, value); }
    public string CartoucheSubtitle { get => _cartoucheSubtitle; set => SetProperty(ref _cartoucheSubtitle, value); }
    public double CartoucheX { get => _cartoucheX; set => SetProperty(ref _cartoucheX, value); }
    public double CartoucheY { get => _cartoucheY; set => SetProperty(ref _cartoucheY, value); }
    public double CartoucheScale { get => _cartoucheScale; set => SetProperty(ref _cartoucheScale, value); }

    public double CompassX { get => _compassX; set => SetProperty(ref _compassX, value); }
    public double CompassY { get => _compassY; set => SetProperty(ref _compassY, value); }
    public double CompassScale { get => _compassScale; set => SetProperty(ref _compassScale, value); }
    public int CompassVariant { get => _compassVariant; set => SetProperty(ref _compassVariant, value); }

    public ObservableCollection<MapStampItem> Stamps { get; set; } = new();
    public ObservableCollection<MapPathItem> Paths { get; set; } = new();
    public ObservableCollection<MapLabelItem> Labels { get; set; } = new();
    public ObservableCollection<MapAnchorItem> Anchors { get; set; } = new();
    public ObservableCollection<MapTerritoryItem> Territories { get; set; } = new();
    public List<List<MapPoint>> Lakes { get; set; } = new();
    public List<MapBridgeItem> Bridges { get; set; } = new();

    public byte[] DecodeLandField()
    {
        int expected = Math.Max(1, GridWidth * GridHeight);
        if (string.IsNullOrWhiteSpace(LandFieldCompressed))
            return new byte[expected];

        try
        {
            var compressed = Convert.FromBase64String(LandFieldCompressed);
            using var ms = new MemoryStream(compressed);
            using var gz = new GZipStream(ms, CompressionMode.Decompress);
            using var outMs = new MemoryStream();
            gz.CopyTo(outMs);
            var raw = outMs.ToArray();
            if (raw.Length == expected)
                return raw;

            var resized = new byte[expected];
            Buffer.BlockCopy(raw, 0, resized, 0, Math.Min(raw.Length, expected));
            return resized;
        }
        catch
        {
            return new byte[expected];
        }
    }

    public void EncodeLandField(byte[] field)
    {
        using var outMs = new MemoryStream();
        using (var gz = new GZipStream(outMs, CompressionLevel.Fastest, leaveOpen: true))
        {
            gz.Write(field, 0, field.Length);
        }
        LandFieldCompressed = Convert.ToBase64String(outMs.ToArray());
    }

    [JsonIgnore]
    public string DisplaySummary => $"{Name}（{Stamps.Count} 图元 · {Labels.Count} 地名）";

    public override string ToString() => Name;
}
