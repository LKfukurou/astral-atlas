using System.Collections.ObjectModel;
using System.Windows.Threading;
using StarAtlas.Helpers;
using StarAtlas.Models;
using StarAtlas.Services;

namespace StarAtlas.ViewModels;

public enum AppSection
{
    Overview,
    Characters,
    Graph,
    Lore,
    Timeline,
    Maps,
    Settings
}

public class MainViewModel : ObservableObject
{
    private readonly DispatcherTimer _autoSaveTimer;
    private WorldProject _currentWorld = null!;
    private AppSection _activeSection = AppSection.Overview;
    private CharacterProfile? _selectedCharacter;
    private LoreEntry? _selectedLore;
    private TimelineEvent? _selectedTimelineEvent;
    private ParchmentMap? _selectedMap;
    private string _statusMessage = "✦ 星图已就绪";
    private bool _hasUnsavedChanges;

    public WorldStorageService Storage { get; } = new();

    public ObservableCollection<WorldProject> Worlds { get; } = new();

    public string AppVersionDisplay => AppVersionInfo.DisplayBadge;
    public string DataDirectoryPath => Storage.RootDataDirectory;

    public static readonly string[] StarPalette =
    [
        "#D9B66B", // 鎏金
        "#6E8EFB", // 星云蓝
        "#5EEAD4", // 苍青星芒
        "#F06A7B", // 绯夜赤
        "#A78BFA", // 星尘紫
        "#F59E0B", // 琥珀橙
        "#38BDF8", // 冰蓝天穹
        "#34D399", // 翡翠森绿
        "#F472B6", // 樱霞粉
        "#CBD5E1"  // 银月白
    ];

    public static readonly string[] DefaultLoreCategories =
    [
        "全部",
        "势力组织",
        "种族生灵",
        "技能秘术",
        "器物道具",
        "地理疆域",
        "能力体系",
        "文化民俗"
    ];

    public static readonly string[] EventImportances =
    [
        "关键转折",
        "重大事件",
        "日常轶事",
        "隐秘传闻"
    ];

    public event Action? WorldChanged;
    public event Action? DataMutated;
    public event Action<string, double, double, string?>? MapFocusRequested;

    public MainViewModel()
    {
        var settings = Storage.SettingsService.Settings;
        Loc.SetLanguage(settings.Language, notify: false);
        Views.Dialogs.ExportOptionsDialog.PreferredDefaultFormat = settings.DefaultExportFormat;
        _statusMessage = Loc.Tr("✦ 星图已就绪");

        _autoSaveTimer = new DispatcherTimer();
        ApplyAutoSaveSettings();
        _autoSaveTimer.Tick += (_, _) =>
        {
            _autoSaveTimer.Stop();
            SaveCurrentWorld(silent: false);
        };

        ImagePathResolver.ResolveAbsolutePath = rel =>
            CurrentWorld is null ? null : Storage.ResolveImageFullPath(CurrentWorld.Id, rel);

        var loaded = Storage.LoadAllWorlds();
        foreach (var w in loaded)
            Worlds.Add(w);

        var lastId = settings.LastActiveWorldId;
        var initial = Worlds.FirstOrDefault(w => w.Id == lastId) ?? Worlds[0];
        SetCurrentWorld(initial);

        // Apply configured default startup section
        var targetSectionKey = settings.DefaultStartupSection == "LastVisited"
            ? settings.LastActiveSection
            : settings.DefaultStartupSection;
        if (Enum.TryParse<AppSection>(targetSectionKey, ignoreCase: true, out var startupSec) && startupSec != AppSection.Settings)
            _activeSection = startupSec;

        if (Storage.LastUpgradeReport.LegacyWorldsMigrated > 0)
        {
            StatusMessage = Loc.F("✦ 已自动迁移旧版目录 {0} 个世界至独立数据目录（后续更新不丢数据）", Storage.LastUpgradeReport.LegacyWorldsMigrated);
        }
        else if (Storage.LastUpgradeReport.IsVersionUpgraded)
        {
            StatusMessage = Loc.F("✦ 已平滑升级至 {0}，升级前安全快照已自动留存", AppVersionInfo.DisplayBadge);
        }
        else if (Storage.LastUpgradeReport.SelfHealedCount > 0)
        {
            StatusMessage = Loc.F("✦ 已自动从历史快照修复 {0} 个损坏的世界存档", Storage.LastUpgradeReport.SelfHealedCount);
        }
    }

    public AppSettings GlobalSettings => Storage.SettingsService.Settings;
    public bool ConfirmBeforeDelete => GlobalSettings.ConfirmBeforeDelete;

    public void ApplyAutoSaveSettings()
    {
        var ms = Math.Clamp(GlobalSettings.AutoSaveDelayMs, 300, 30000);
        _autoSaveTimer.Interval = TimeSpan.FromMilliseconds(ms);
        if (!GlobalSettings.AutoSaveEnabled)
            _autoSaveTimer.Stop();
    }

    public WorldProject CurrentWorld
    {
        get => _currentWorld;
        set
        {
            if (value is not null && !ReferenceEquals(_currentWorld, value))
                SetCurrentWorld(value);
        }
    }

    public AppSection ActiveSection
    {
        get => _activeSection;
        set
        {
            if (SetProperty(ref _activeSection, value))
            {
                OnPropertyChanged(nameof(IsOverview));
                OnPropertyChanged(nameof(IsCharacters));
                OnPropertyChanged(nameof(IsGraph));
                OnPropertyChanged(nameof(IsLore));
                OnPropertyChanged(nameof(IsTimeline));
                OnPropertyChanged(nameof(IsMaps));
                OnPropertyChanged(nameof(IsSettings));

                if (value != AppSection.Settings && GlobalSettings.LastActiveSection != value.ToString())
                {
                    GlobalSettings.LastActiveSection = value.ToString();
                    Storage.SettingsService.SaveSettings();
                }
            }
        }
    }

    public bool IsOverview
    {
        get => ActiveSection == AppSection.Overview;
        set { if (value) ActiveSection = AppSection.Overview; }
    }

    public bool IsCharacters
    {
        get => ActiveSection == AppSection.Characters;
        set { if (value) ActiveSection = AppSection.Characters; }
    }

    public bool IsGraph
    {
        get => ActiveSection == AppSection.Graph;
        set { if (value) ActiveSection = AppSection.Graph; }
    }

    public bool IsLore
    {
        get => ActiveSection == AppSection.Lore;
        set { if (value) ActiveSection = AppSection.Lore; }
    }

    public bool IsTimeline
    {
        get => ActiveSection == AppSection.Timeline;
        set { if (value) ActiveSection = AppSection.Timeline; }
    }

    public bool IsMaps
    {
        get => ActiveSection == AppSection.Maps;
        set { if (value) ActiveSection = AppSection.Maps; }
    }

    public bool IsSettings
    {
        get => ActiveSection == AppSection.Settings;
        set { if (value) ActiveSection = AppSection.Settings; }
    }

    public CharacterProfile? SelectedCharacter
    {
        get => _selectedCharacter;
        set => SetProperty(ref _selectedCharacter, value);
    }

    public LoreEntry? SelectedLore
    {
        get => _selectedLore;
        set => SetProperty(ref _selectedLore, value);
    }

    public TimelineEvent? SelectedTimelineEvent
    {
        get => _selectedTimelineEvent;
        set => SetProperty(ref _selectedTimelineEvent, value);
    }

    public ParchmentMap? SelectedMap
    {
        get => _selectedMap;
        set => SetProperty(ref _selectedMap, value);
    }

    public string StatusMessage
    {
        get => _statusMessage;
        set => SetProperty(ref _statusMessage, value);
    }

    public bool HasUnsavedChanges
    {
        get => _hasUnsavedChanges;
        set => SetProperty(ref _hasUnsavedChanges, value);
    }

    public void SetCurrentWorld(WorldProject world)
    {
        if (_currentWorld is not null && HasUnsavedChanges)
            SaveCurrentWorld(silent: true);

        _currentWorld = world;
        OnPropertyChanged(nameof(CurrentWorld));

        SelectedCharacter = world.Characters.FirstOrDefault();
        SelectedLore = world.LoreEntries.FirstOrDefault();
        SelectedTimelineEvent = world.TimelineEvents.OrderBy(e => e.Order).FirstOrDefault();
        SelectedMap = world.Maps.FirstOrDefault();

        StatusMessage = Loc.F("✦ 已载入世界「{0}」", world.Name);
        if (Storage.SettingsService.Settings.LastActiveWorldId != world.Id)
        {
            Storage.SettingsService.Settings.LastActiveWorldId = world.Id;
            Storage.SettingsService.SaveSettings();
        }
        WorldChanged?.Invoke();
    }

    public void ReloadAllWorlds(string? preferredWorldId = null, string? statusNotice = null)
    {
        if (_currentWorld is not null && HasUnsavedChanges)
            SaveCurrentWorld(silent: true);

        var prevId = preferredWorldId ?? _currentWorld?.Id;
        var loaded = Storage.LoadAllWorlds();

        Worlds.Clear();
        foreach (var w in loaded)
            Worlds.Add(w);

        OnPropertyChanged(nameof(DataDirectoryPath));
        var target = Worlds.FirstOrDefault(w => w.Id == prevId) ?? Worlds[0];
        _currentWorld = null!;
        SetCurrentWorld(target);

        if (!string.IsNullOrWhiteSpace(statusNotice))
            StatusMessage = statusNotice;
    }

    public void ApplyImportedWorlds(AtlasImportResult result)
    {
        var preferredId = result.ImportedWorlds.FirstOrDefault()?.Id ?? CurrentWorld?.Id;
        ReloadAllWorlds(preferredId, $"✦ {result.SummaryMessage}");
    }

    public void ApplyRestoredWorld(WorldProject restored)
    {
        ReloadAllWorlds(restored.Id, Loc.F("✦ 已将世界「{0}」安全回滚至所选历史快照", restored.Name));
    }

    public void MarkDirty(string? note = null)
    {
        HasUnsavedChanges = true;
        if (!string.IsNullOrWhiteSpace(note))
            StatusMessage = note;
        _autoSaveTimer.Stop();
        if (GlobalSettings.AutoSaveEnabled)
            _autoSaveTimer.Start();
        DataMutated?.Invoke();
    }

    public void SaveCurrentWorld(bool silent = false)
    {
        if (_currentWorld is null) return;
        _autoSaveTimer.Stop();
        Storage.SaveWorld(_currentWorld);
        HasUnsavedChanges = false;
        if (!silent)
            StatusMessage = Loc.F("✦ 已保存 · {0}", DateTime.Now.ToString("HH:mm:ss"));
    }

    public WorldProject CreateNewWorld(string name, string genre, string tagline)
    {
        var w = new WorldProject
        {
            Name = name,
            Genre = string.IsNullOrWhiteSpace(genre) ? "原创世界观" : genre,
            Tagline = string.IsNullOrWhiteSpace(tagline) ? "于群星之间编织属于你的故事" : tagline,
            Description = "在这里写下你的世界观背景、核心冲突或最初的灵感火花。"
        };
        var cal = new WorldCalendar
        {
            Name = "通用标准历",
            Prefix = "纪元 ",
            NegativePrefix = "纪元前 ",
            Suffix = " 年",
            YearOffset = 0,
            Color = "#D9B66B"
        };
        w.Calendars.Add(cal);
        w.ActiveCalendarId = cal.Id;
        w.Eras.Add(new TimelineEra
        {
            Name = "第一纪元",
            SpanLabel = "元年 — 至今",
            Color = "#D9B66B",
            Order = 1
        });
        Storage.SaveWorld(w);
        Worlds.Insert(0, w);
        SetCurrentWorld(w);
        ActiveSection = AppSection.Overview;
        StatusMessage = $"✦ 已创建新世界「{w.Name}」";
        return w;
    }

    public bool DeleteCurrentWorld()
    {
        if (Worlds.Count <= 1) return false;
        var toDelete = CurrentWorld;
        Storage.DeleteWorld(toDelete.Id);
        Worlds.Remove(toDelete);
        SetCurrentWorld(Worlds[0]);
        StatusMessage = $"✦ 已删除世界「{toDelete.Name}」";
        return true;
    }

    public CharacterProfile CreateCharacter(string? name = null)
    {
        var count = CurrentWorld.Characters.Count;
        var angle = count * 1.15;
        var radius = 160 + (count % 3) * 45;
        var ch = new CharacterProfile
        {
            Name = string.IsNullOrWhiteSpace(name) ? $"新角色 {count + 1}" : name,
            ThemeColor = StarPalette[count % StarPalette.Length],
            GraphX = 440 + Math.Cos(angle) * radius,
            GraphY = 300 + Math.Sin(angle) * radius
        };
        CurrentWorld.Characters.Add(ch);
        SelectedCharacter = ch;
        ActiveSection = AppSection.Characters;
        MarkDirty($"✦ 已创建角色「{ch.Name}」");
        return ch;
    }

    public void DeleteCharacter(CharacterProfile character)
    {
        if (!CurrentWorld.Characters.Contains(character)) return;
        CurrentWorld.Characters.Remove(character);

        var rels = CurrentWorld.Relationships
            .Where(r => r.SourceCharacterId == character.Id || r.TargetCharacterId == character.Id)
            .ToList();
        foreach (var r in rels)
            CurrentWorld.Relationships.Remove(r);

        foreach (var lore in CurrentWorld.LoreEntries)
            lore.LinkedCharacterIds.Remove(character.Id);

        foreach (var ev in CurrentWorld.TimelineEvents)
            ev.LinkedCharacterIds.Remove(character.Id);

        foreach (var ch in CurrentWorld.Characters)
        {
            if (ch.ParentCharacterId == character.Id)
                ch.ParentCharacterId = string.Empty;
        }

        SelectedCharacter = CurrentWorld.Characters.FirstOrDefault();
        MarkDirty($"✦ 已移除角色「{character.Name}」");
    }

    public LoreEntry CreateLore(string category = "地理疆域", string? title = null, bool navigate = true)
    {
        var actualCat = category == "全部" ? "地理疆域" : category;
        var idx = CurrentWorld.LoreEntries.Count;
        var entry = new LoreEntry
        {
            Title = string.IsNullOrWhiteSpace(title) ? $"新{actualCat} {idx + 1}" : title,
            Category = actualCat,
            AccentColor = actualCat switch
            {
                "技能秘术" => "#D9B66B",
                "器物道具" => "#A78BFA",
                "种族生灵" => "#5EEAD4",
                "势力组织" => "#F06A7B",
                _ => StarPalette[(idx + 1) % StarPalette.Length]
            }
        };
        SeedCategoryTemplateAttributes(entry);
        CurrentWorld.LoreEntries.Add(entry);
        if (navigate)
        {
            SelectedLore = entry;
            ActiveSection = AppSection.Lore;
        }
        MarkDirty($"✦ 已创建词条「{entry.Title}」");
        return entry;
    }

    public static void SeedCategoryTemplateAttributes(LoreEntry entry)
    {
        string[] labels = entry.Category switch
        {
            "技能秘术" => ["品阶", "消耗 / 代价", "冷却 / 限制", "效果类型"],
            "器物道具" => ["品阶 / 稀有度", "器物类型", "核心效果", "锻造 / 出处"],
            "种族生灵" => ["平均寿命", "主要聚居地", "外貌特征", "种族天赋"],
            "势力组织" => ["政体 / 性质", "总部 / 首都", "采用历法", "核心理念"],
            _ => []
        };
        foreach (var lbl in labels)
        {
            if (!entry.Attributes.Any(a => a.Label == lbl))
                entry.Attributes.Add(new CustomFieldItem { Label = lbl, Value = "" });
        }
    }

    public void DeleteLore(LoreEntry entry)
    {
        if (!CurrentWorld.LoreEntries.Contains(entry)) return;
        CurrentWorld.LoreEntries.Remove(entry);
        foreach (var other in CurrentWorld.LoreEntries)
            other.LinkedLoreIds.Remove(entry.Id);
        foreach (var ev in CurrentWorld.TimelineEvents)
            ev.LinkedLoreIds.Remove(entry.Id);
        foreach (var ch in CurrentWorld.Characters)
        {
            if (ch.RaceLoreId == entry.Id) ch.RaceLoreId = string.Empty;
            if (ch.FactionLoreId == entry.Id) ch.FactionLoreId = string.Empty;
            for (int i = ch.LinkedSkills.Count - 1; i >= 0; i--)
                if (ch.LinkedSkills[i].LoreId == entry.Id) ch.LinkedSkills.RemoveAt(i);
            for (int i = ch.LinkedItems.Count - 1; i >= 0; i--)
                if (ch.LinkedItems[i].LoreId == entry.Id) ch.LinkedItems.RemoveAt(i);
        }
        MapLinkService.CleanupDeletedLore(CurrentWorld, entry.Id);
        SelectedLore = CurrentWorld.LoreEntries.FirstOrDefault();
        MarkDirty($"✦ 已删除词条「{entry.Title}」");
    }

    public TimelineEvent CreateTimelineEvent(string? eraId = null, string branchId = "main", int? baseYear = null)
    {
        if (CurrentWorld.Eras.Count == 0)
        {
            CurrentWorld.Eras.Add(new TimelineEra
            {
                Name = "第一纪元",
                SpanLabel = "元年 — 至今",
                Color = "#D9B66B",
                Order = 1
            });
        }

        var targetEra = CurrentWorld.Eras.FirstOrDefault(e => e.Id == eraId) ?? CurrentWorld.Eras.Last();
        var nextOrder = CurrentWorld.TimelineEvents.Count == 0
            ? 1
            : CurrentWorld.TimelineEvents.Max(e => e.Order) + 1;

        var computedYear = baseYear ?? (CurrentWorld.TimelineEvents.Count == 0
            ? 1
            : CurrentWorld.TimelineEvents.Where(e => e.BranchId == branchId).Select(e => e.BaseYear).DefaultIfEmpty(0).Max() + 1);

        var branchColor = branchId == "main"
            ? targetEra.Color
            : (CurrentWorld.TimelineBranches.FirstOrDefault(b => b.Id == branchId)?.Color ?? "#F472B6");

        var activeCal = CurrentWorld.Calendars.FirstOrDefault(c => c.Id == CurrentWorld.ActiveCalendarId)
                        ?? CurrentWorld.Calendars.FirstOrDefault();

        var ev = new TimelineEvent
        {
            EraId = targetEra.Id,
            BranchId = string.IsNullOrWhiteSpace(branchId) ? "main" : branchId,
            BaseYear = computedYear,
            DateLabel = activeCal?.FormatYear(computedYear) ?? $"纪年 {computedYear}",
            Title = $"新编年事件 {nextOrder}",
            Importance = "重大事件",
            Color = branchColor,
            Order = nextOrder
        };
        CurrentWorld.TimelineEvents.Add(ev);
        SelectedTimelineEvent = ev;
        ActiveSection = AppSection.Timeline;
        MarkDirty($"✦ 已添加事件「{ev.Title}」");
        return ev;
    }

    public void DeleteTimelineEvent(TimelineEvent ev)
    {
        if (!CurrentWorld.TimelineEvents.Contains(ev)) return;
        CurrentWorld.TimelineEvents.Remove(ev);
        SelectedTimelineEvent = CurrentWorld.TimelineEvents.OrderBy(e => e.Order).FirstOrDefault();
        MarkDirty($"✦ 已删除事件「{ev.Title}」");
    }

    public void NavigateToCharacter(string characterId)
    {
        var ch = CurrentWorld.Characters.FirstOrDefault(c => c.Id == characterId);
        if (ch is null) return;
        SelectedCharacter = ch;
        ActiveSection = AppSection.Characters;
    }

    public void NavigateToLore(string loreId)
    {
        var lore = CurrentWorld.LoreEntries.FirstOrDefault(l => l.Id == loreId);
        if (lore is null) return;
        SelectedLore = lore;
        ActiveSection = AppSection.Lore;
    }

    public void NavigateToEvent(string eventId)
    {
        var ev = CurrentWorld.TimelineEvents.FirstOrDefault(e => e.Id == eventId);
        if (ev is null) return;
        SelectedTimelineEvent = ev;
        ActiveSection = AppSection.Timeline;
    }

    public void NavigateToMapLocation(string mapId, double x, double y, string? elementId = null)
    {
        var map = CurrentWorld.Maps.FirstOrDefault(m => m.Id == mapId);
        if (map is null) return;
        SelectedMap = map;
        ActiveSection = AppSection.Maps;
        MapFocusRequested?.Invoke(mapId, x, y, elementId);
    }

    public void NavigateToMap(string mapId)
    {
        var map = CurrentWorld.Maps.FirstOrDefault(m => m.Id == mapId);
        if (map is null) return;
        SelectedMap = map;
        ActiveSection = AppSection.Maps;
    }
}
