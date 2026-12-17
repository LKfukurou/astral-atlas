using System.Windows;
using StarAtlas.Models;

namespace StarAtlas.Services;

/// <summary>
/// Unified cross-module reference to a linkable location on any ParchmentMap
/// (covers Landmarks/Stamps, Calligraphic Labels, Lightweight Anchors, and Faction Territories).
/// </summary>
public sealed record MapLocationRef(
    string MapId,
    string MapName,
    string ElementId,
    string ElementKind,      // "stamp" | "label" | "anchor" | "territory"
    string DisplayName,
    double X,
    double Y,
    string LinkedLoreId,
    string LinkedChildMapId,
    string Note)
{
    public string PickerDisplay => $"{MapName} · {DisplayName}";
    public string KindTag => ElementKind switch
    {
        "stamp" => "地标印章",
        "label" => "古籍地名",
        "anchor" => "地点锚点",
        "territory" => "势力疆域",
        _ => "舆图地点"
    };
    public override string ToString() => PickerDisplay;
}

public sealed record MapCharacterPresence(CharacterProfile Character, string RoleTag);

/// <summary>
/// Centralized bidirectional lookup, breadcrumb hierarchy, and referential integrity service
/// connecting MapStudio with LoreEntries, Characters, TimelineEvents, and Child Maps.
/// </summary>
public static class MapLinkService
{
    /// <summary>Antique desaturated heraldic border ink swatches tailored for kraft parchment maps.</summary>
    public static readonly (string Name, string Hex)[] AntiqueTerritoryPalette =
    [
        ("绯红朱砂", "#7C3A2D"),
        ("深海群青", "#35566B"),
        ("古苔森绿", "#476242"),
        ("鎏金赭石", "#8A6228"),
        ("皇室绛紫", "#5E3F6B"),
        ("墨铁玄灰", "#4A433C"),
    ];

    /// <summary>Returns whether a stamp kind is a notable landmark/settlement worth listing as a selectable location.</summary>
    public static bool IsLandmarkStampKind(string kind)
        => kind is "castle_citadel" or "walled_city" or "village" or "port_harbor" or "windmill_farm"
            or "war_camp" or "port_lighthouse" or "watchtower" or "stone_bridge" or "ruins"
            or "wizard_tower" or "cathedral_abbey" or "stone_circle" or "world_tree"
            or "crystal_spire" or "mine_entrance" or "volcano" or "desert_oasis" or "waterfall_cliff";

    public static string GetStampLocationTitle(MapStampItem stamp, WorldProject? world = null)
    {
        if (!string.IsNullOrWhiteSpace(stamp.DisplayName))
            return stamp.DisplayName.Trim();
        if (world is not null && !string.IsNullOrWhiteSpace(stamp.LinkedLoreId))
        {
            var lore = world.LoreEntries.FirstOrDefault(l => l.Id == stamp.LinkedLoreId);
            if (lore is not null) return lore.Title;
        }
        return ParchmentStampSprites.ResolveSprite(stamp.Kind, stamp.Variant).DisplayName;
    }

    public static Point GetTerritoryCentroid(MapTerritoryItem t)
    {
        if (t.Points.Count == 0) return new Point(800, 500);
        double sx = 0, sy = 0;
        foreach (var p in t.Points) { sx += p.X; sy += p.Y; }
        return new Point(sx / t.Points.Count, sy / t.Points.Count);
    }

    /// <summary>Returns all named / linked locations across a single map (for directory &amp; dropdowns).</summary>
    public static List<MapLocationRef> GetLocationsOnMap(WorldProject world, ParchmentMap map, bool onlyLinked = false)
    {
        var result = new List<MapLocationRef>();

        // 1. Anchors (always meaningful locations)
        foreach (var a in map.Anchors)
        {
            bool hasLink = HasAnyLink(world, map.Id, a.Id, a.LinkedLoreId, a.LinkedChildMapId);
            if (onlyLinked && !hasLink && string.IsNullOrWhiteSpace(a.LocationNote)) continue;
            result.Add(new MapLocationRef(
                map.Id, map.Name, a.Id, "anchor",
                string.IsNullOrWhiteSpace(a.Name) ? "未命名锚点" : a.Name,
                a.X, a.Y, a.LinkedLoreId, a.LinkedChildMapId, a.LocationNote));
        }

        // 2. Calligraphic Labels
        foreach (var lbl in map.Labels)
        {
            if (string.IsNullOrWhiteSpace(lbl.Text)) continue;
            bool hasLink = HasAnyLink(world, map.Id, lbl.Id, lbl.LinkedLoreId, lbl.LinkedChildMapId);
            if (onlyLinked && !hasLink && string.IsNullOrWhiteSpace(lbl.LocationNote)) continue;
            result.Add(new MapLocationRef(
                map.Id, map.Name, lbl.Id, "label",
                lbl.Text.Trim(),
                lbl.X, lbl.Y, lbl.LinkedLoreId, lbl.LinkedChildMapId, lbl.LocationNote));
        }

        // 3. Landmark / Named / Linked Stamps
        foreach (var s in map.Stamps)
        {
            bool hasLink = HasAnyLink(world, map.Id, s.Id, s.LinkedLoreId, s.LinkedChildMapId);
            bool hasName = !string.IsNullOrWhiteSpace(s.DisplayName);
            if (onlyLinked)
            {
                if (!hasLink && !hasName && string.IsNullOrWhiteSpace(s.LocationNote)) continue;
            }
            else
            {
                if (!hasLink && !hasName && !IsLandmarkStampKind(s.Kind)) continue;
            }

            result.Add(new MapLocationRef(
                map.Id, map.Name, s.Id, "stamp",
                GetStampLocationTitle(s, world),
                s.X, s.Y, s.LinkedLoreId, s.LinkedChildMapId, s.LocationNote));
        }

        // 4. Faction Territories
        foreach (var t in map.Territories)
        {
            if (t.Points.Count < 2) continue;
            if (onlyLinked && string.IsNullOrWhiteSpace(t.LinkedFactionLoreId) && string.IsNullOrWhiteSpace(t.Note)) continue;
            var c = GetTerritoryCentroid(t);
            string title = !string.IsNullOrWhiteSpace(t.Name)
                ? t.Name
                : (world.LoreEntries.FirstOrDefault(l => l.Id == t.LinkedFactionLoreId)?.Title ?? "未命名疆域");
            result.Add(new MapLocationRef(
                map.Id, map.Name, t.Id, "territory",
                title, c.X, c.Y, t.LinkedFactionLoreId, string.Empty, t.Note));
        }

        return result;
    }

    /// <summary>Returns all selectable point locations across ALL maps in the world (for Characters &amp; Timeline pickers).</summary>
    public static List<MapLocationRef> GetAllSelectablePointLocations(WorldProject world)
    {
        var list = new List<MapLocationRef>();
        foreach (var map in world.Maps)
        {
            foreach (var loc in GetLocationsOnMap(world, map, onlyLinked: false))
            {
                if (loc.ElementKind == "territory") continue;
                list.Add(loc);
            }
        }
        return list;
    }

    public static MapLocationRef? FindLocation(WorldProject world, string? mapId, string? elementId)
    {
        if (string.IsNullOrWhiteSpace(mapId) || string.IsNullOrWhiteSpace(elementId))
            return null;

        var map = world.Maps.FirstOrDefault(m => m.Id == mapId);
        if (map is null) return null;

        var anchor = map.Anchors.FirstOrDefault(a => a.Id == elementId);
        if (anchor is not null)
            return new MapLocationRef(map.Id, map.Name, anchor.Id, "anchor", anchor.Name, anchor.X, anchor.Y, anchor.LinkedLoreId, anchor.LinkedChildMapId, anchor.LocationNote);

        var label = map.Labels.FirstOrDefault(l => l.Id == elementId);
        if (label is not null)
            return new MapLocationRef(map.Id, map.Name, label.Id, "label", label.Text, label.X, label.Y, label.LinkedLoreId, label.LinkedChildMapId, label.LocationNote);

        var stamp = map.Stamps.FirstOrDefault(s => s.Id == elementId);
        if (stamp is not null)
            return new MapLocationRef(map.Id, map.Name, stamp.Id, "stamp", GetStampLocationTitle(stamp, world), stamp.X, stamp.Y, stamp.LinkedLoreId, stamp.LinkedChildMapId, stamp.LocationNote);

        var terr = map.Territories.FirstOrDefault(t => t.Id == elementId);
        if (terr is not null)
        {
            var c = GetTerritoryCentroid(terr);
            return new MapLocationRef(map.Id, map.Name, terr.Id, "territory", terr.Name, c.X, c.Y, terr.LinkedFactionLoreId, string.Empty, terr.Note);
        }

        return null;
    }

    /// <summary>Reverse lookup: find every map pin / label / stamp / territory linked to a LoreEntry.</summary>
    public static List<MapLocationRef> FindLocationsByLoreId(WorldProject world, string loreId)
    {
        var results = new List<MapLocationRef>();
        if (string.IsNullOrWhiteSpace(loreId)) return results;

        foreach (var map in world.Maps)
        {
            foreach (var loc in GetLocationsOnMap(world, map, onlyLinked: false))
            {
                if (string.Equals(loc.LinkedLoreId, loreId, StringComparison.Ordinal))
                    results.Add(loc);
            }
        }
        return results;
    }

    /// <summary>Returns all characters whose Home or Residence points to this map element.</summary>
    public static List<MapCharacterPresence> GetCharactersAtLocation(
        WorldProject world, string mapId, string elementId)
    {
        var list = new List<MapCharacterPresence>();
        foreach (var ch in world.Characters)
        {
            bool isHome = ch.HomeMapId == mapId && ch.HomeLocationId == elementId;
            bool isRes = ch.ResidenceMapId == mapId && ch.ResidenceLocationId == elementId;
            if (isHome && isRes)
                list.Add(new MapCharacterPresence(ch, "故乡 / 驻地"));
            else if (isRes)
                list.Add(new MapCharacterPresence(ch, "常驻地"));
            else if (isHome)
                list.Add(new MapCharacterPresence(ch, "故乡"));
        }
        return list;
    }

    /// <summary>Returns timeline events explicitly pinned here OR linked to the same LoreEntry.</summary>
    public static List<TimelineEvent> GetEventsAtLocation(
        WorldProject world, string mapId, string elementId, string? linkedLoreId,
        string? eraFilterId = null, string? branchFilterId = null)
    {
        var list = new List<TimelineEvent>();
        foreach (var ev in world.TimelineEvents)
        {
            if (!string.IsNullOrWhiteSpace(eraFilterId) && eraFilterId != "ALL" && ev.EraId != eraFilterId)
                continue;
            if (!string.IsNullOrWhiteSpace(branchFilterId) && branchFilterId != "ALL" && ev.BranchId != branchFilterId)
                continue;

            bool directPin = ev.MapId == mapId && ev.MapLocationId == elementId;
            bool viaLore = !string.IsNullOrWhiteSpace(linkedLoreId) && ev.LinkedLoreIds.Contains(linkedLoreId);
            if (directPin || viaLore)
                list.Add(ev);
        }
        return list.OrderBy(e => e.BaseYear).ThenBy(e => e.Order).ToList();
    }

    public static bool HasAnyLink(
        WorldProject world, string mapId, string elementId, string? linkedLoreId, string? linkedChildMapId)
    {
        if (!string.IsNullOrWhiteSpace(linkedLoreId)) return true;
        if (!string.IsNullOrWhiteSpace(linkedChildMapId)) return true;
        if (world.Characters.Any(c => (c.HomeMapId == mapId && c.HomeLocationId == elementId)
                                   || (c.ResidenceMapId == mapId && c.ResidenceLocationId == elementId)))
            return true;
        if (world.TimelineEvents.Any(ev => ev.MapId == mapId && ev.MapLocationId == elementId))
            return true;
        return false;
    }

    /// <summary>Builds cycle-safe ancestor-to-current breadcrumb chain for multi-level sub-map drill-down.</summary>
    public static List<ParchmentMap> BuildBreadcrumbChain(WorldProject world, ParchmentMap current)
    {
        var chain = new List<ParchmentMap> { current };
        var visited = new HashSet<string> { current.Id };
        var cursor = current;

        for (int depth = 0; depth < 8; depth++)
        {
            ParchmentMap? parent = null;
            if (!string.IsNullOrWhiteSpace(cursor.ParentMapId))
                parent = world.Maps.FirstOrDefault(m => m.Id == cursor.ParentMapId);

            // Fallback: discover parent if another map has a location pointing to cursor as LinkedChildMapId
            parent ??= world.Maps.FirstOrDefault(m =>
                m.Id != cursor.Id && (
                    m.Stamps.Any(s => s.LinkedChildMapId == cursor.Id) ||
                    m.Labels.Any(l => l.LinkedChildMapId == cursor.Id) ||
                    m.Anchors.Any(a => a.LinkedChildMapId == cursor.Id)));

            if (parent is null || !visited.Add(parent.Id))
                break;

            chain.Add(parent);
            cursor = parent;
        }

        chain.Reverse();
        return chain;
    }

    public static bool HasChildMaps(WorldProject world, ParchmentMap map)
        => map.Stamps.Any(s => !string.IsNullOrWhiteSpace(s.LinkedChildMapId))
           || map.Labels.Any(l => !string.IsNullOrWhiteSpace(l.LinkedChildMapId))
           || map.Anchors.Any(a => !string.IsNullOrWhiteSpace(a.LinkedChildMapId))
           || world.Maps.Any(m => m.ParentMapId == map.Id);

    public static void CleanupDeletedLore(WorldProject world, string loreId)
    {
        foreach (var map in world.Maps)
        {
            foreach (var s in map.Stamps)
                if (s.LinkedLoreId == loreId) s.LinkedLoreId = string.Empty;
            foreach (var l in map.Labels)
                if (l.LinkedLoreId == loreId) l.LinkedLoreId = string.Empty;
            foreach (var a in map.Anchors)
                if (a.LinkedLoreId == loreId) a.LinkedLoreId = string.Empty;
            foreach (var t in map.Territories)
                if (t.LinkedFactionLoreId == loreId) t.LinkedFactionLoreId = string.Empty;
        }
    }

    public static void CleanupDeletedMap(WorldProject world, string mapId)
    {
        foreach (var m in world.Maps)
        {
            if (m.ParentMapId == mapId) m.ParentMapId = string.Empty;
            foreach (var s in m.Stamps)
                if (s.LinkedChildMapId == mapId) s.LinkedChildMapId = string.Empty;
            foreach (var l in m.Labels)
                if (l.LinkedChildMapId == mapId) l.LinkedChildMapId = string.Empty;
            foreach (var a in m.Anchors)
                if (a.LinkedChildMapId == mapId) a.LinkedChildMapId = string.Empty;
        }

        foreach (var ch in world.Characters)
        {
            if (ch.HomeMapId == mapId)
            {
                ch.HomeMapId = string.Empty;
                ch.HomeLocationId = string.Empty;
                ch.HomeLocationName = string.Empty;
            }
            if (ch.ResidenceMapId == mapId)
            {
                ch.ResidenceMapId = string.Empty;
                ch.ResidenceLocationId = string.Empty;
                ch.ResidenceLocationName = string.Empty;
            }
        }

        foreach (var ev in world.TimelineEvents)
        {
            if (ev.MapId == mapId)
            {
                ev.MapId = string.Empty;
                ev.MapLocationId = string.Empty;
                ev.MapLocationName = string.Empty;
            }
        }
    }

    public static void CleanupDeletedMapElement(WorldProject world, string mapId, string elementId)
    {
        foreach (var ch in world.Characters)
        {
            if (ch.HomeMapId == mapId && ch.HomeLocationId == elementId)
            {
                ch.HomeMapId = string.Empty;
                ch.HomeLocationId = string.Empty;
                ch.HomeLocationName = string.Empty;
            }
            if (ch.ResidenceMapId == mapId && ch.ResidenceLocationId == elementId)
            {
                ch.ResidenceMapId = string.Empty;
                ch.ResidenceLocationId = string.Empty;
                ch.ResidenceLocationName = string.Empty;
            }
        }

        foreach (var ev in world.TimelineEvents)
        {
            if (ev.MapId == mapId && ev.MapLocationId == elementId)
            {
                ev.MapId = string.Empty;
                ev.MapLocationId = string.Empty;
                ev.MapLocationName = string.Empty;
            }
        }
    }
}
