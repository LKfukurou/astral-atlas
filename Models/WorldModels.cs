using System.Collections.ObjectModel;
using System.Text.Json.Serialization;
using StarAtlas.Helpers;

namespace StarAtlas.Models;

public class CustomFieldItem : ObservableObject
{
    private string _label = string.Empty;
    private string _value = string.Empty;

    public string Label
    {
        get => _label;
        set => SetProperty(ref _label, value);
    }

    public string Value
    {
        get => _value;
        set => SetProperty(ref _value, value);
    }
}

public class CharacterDocSection : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _title = "新设定章节";
    private string _body = string.Empty;
    private string _imageFile = string.Empty;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Title { get => _title; set => SetProperty(ref _title, value); }
    public string Body { get => _body; set => SetProperty(ref _body, value); }
    public string ImageFile { get => _imageFile; set => SetProperty(ref _imageFile, value); }
}

public class CharacterCardLink : ObservableObject
{
    private string _loreId = string.Empty;
    private string _customNote = string.Empty;

    public string LoreId { get => _loreId; set => SetProperty(ref _loreId, value); }
    public string CustomNote { get => _customNote; set => SetProperty(ref _customNote, value); }
}

public class CharacterProfile : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _name = "未命名角色";
    private string _title = string.Empty;
    private string _alias = string.Empty;
    private string _gender = string.Empty;
    private string _age = string.Empty;
    private string _race = string.Empty;
    private string _raceLoreId = string.Empty;
    private string _faction = string.Empty;
    private string _factionLoreId = string.Empty;
    private string _birthday = string.Empty;
    private string _themeColor = "#D9B66B";
    private string _avatarFile = string.Empty;
    private string _appearance = string.Empty;
    private string _personality = string.Empty;
    private string _background = string.Empty;
    private string _abilities = string.Empty;
    private string _quote = string.Empty;
    private string _notes = string.Empty;
    private string _parentCharacterId = string.Empty;
    private string _hierarchyRole = string.Empty;
    private string _homeMapId = string.Empty;
    private string _homeLocationId = string.Empty;
    private string _homeLocationName = string.Empty;
    private string _residenceMapId = string.Empty;
    private string _residenceLocationId = string.Empty;
    private string _residenceLocationName = string.Empty;
    private double _graphX = 360;
    private double _graphY = 260;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public string Title { get => _title; set => SetProperty(ref _title, value); }
    public string Alias { get => _alias; set => SetProperty(ref _alias, value); }
    public string Gender { get => _gender; set => SetProperty(ref _gender, value); }
    public string Age { get => _age; set => SetProperty(ref _age, value); }
    public string Race { get => _race; set => SetProperty(ref _race, value); }
    public string RaceLoreId { get => _raceLoreId; set => SetProperty(ref _raceLoreId, value); }
    public string Faction { get => _faction; set => SetProperty(ref _faction, value); }
    public string FactionLoreId { get => _factionLoreId; set => SetProperty(ref _factionLoreId, value); }
    public string Birthday { get => _birthday; set => SetProperty(ref _birthday, value); }
    public string ThemeColor { get => _themeColor; set => SetProperty(ref _themeColor, value); }
    public string AvatarFile { get => _avatarFile; set => SetProperty(ref _avatarFile, value); }
    public string Appearance { get => _appearance; set => SetProperty(ref _appearance, value); }
    public string Personality { get => _personality; set => SetProperty(ref _personality, value); }
    public string Background { get => _background; set => SetProperty(ref _background, value); }
    public string Abilities { get => _abilities; set => SetProperty(ref _abilities, value); }
    public string Quote { get => _quote; set => SetProperty(ref _quote, value); }
    public string Notes { get => _notes; set => SetProperty(ref _notes, value); }
    public string ParentCharacterId { get => _parentCharacterId; set => SetProperty(ref _parentCharacterId, value); }
    public string HierarchyRole { get => _hierarchyRole; set => SetProperty(ref _hierarchyRole, value); }
    public string HomeMapId { get => _homeMapId; set => SetProperty(ref _homeMapId, value); }
    public string HomeLocationId { get => _homeLocationId; set => SetProperty(ref _homeLocationId, value); }
    public string HomeLocationName { get => _homeLocationName; set => SetProperty(ref _homeLocationName, value); }
    public string ResidenceMapId { get => _residenceMapId; set => SetProperty(ref _residenceMapId, value); }
    public string ResidenceLocationId { get => _residenceLocationId; set => SetProperty(ref _residenceLocationId, value); }
    public string ResidenceLocationName { get => _residenceLocationName; set => SetProperty(ref _residenceLocationName, value); }
    public double GraphX { get => _graphX; set => SetProperty(ref _graphX, value); }
    public double GraphY { get => _graphY; set => SetProperty(ref _graphY, value); }

    public ObservableCollection<string> Tags { get; set; } = new();
    public ObservableCollection<CustomFieldItem> CustomFields { get; set; } = new();
    public ObservableCollection<CharacterDocSection> FreeDocSections { get; set; } = new();
    public ObservableCollection<CharacterCardLink> LinkedSkills { get; set; } = new();
    public ObservableCollection<CharacterCardLink> LinkedItems { get; set; } = new();

    [JsonIgnore]
    public string SubtitleDisplay
    {
        get
        {
            var parts = new List<string>();
            if (!string.IsNullOrWhiteSpace(Title)) parts.Add(Title);
            if (!string.IsNullOrWhiteSpace(Faction)) parts.Add(Faction);
            else if (!string.IsNullOrWhiteSpace(Race)) parts.Add(Race);
            return parts.Count > 0 ? string.Join(" · ", parts) : "未设定身份";
        }
    }

    public void RefreshDisplay() => OnPropertyChanged(nameof(SubtitleDisplay));
    public override string ToString() => Name;
}

public class CharacterRelationship : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _sourceCharacterId = string.Empty;
    private string _targetCharacterId = string.Empty;
    private string _label = "羁绊";
    private string _description = string.Empty;
    private string _color = "#D9B66B";
    private bool _isBidirectional = true;
    private bool _isDashed;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string SourceCharacterId { get => _sourceCharacterId; set => SetProperty(ref _sourceCharacterId, value); }
    public string TargetCharacterId { get => _targetCharacterId; set => SetProperty(ref _targetCharacterId, value); }
    public string Label { get => _label; set => SetProperty(ref _label, value); }
    public string Description { get => _description; set => SetProperty(ref _description, value); }
    public string Color { get => _color; set => SetProperty(ref _color, value); }
    public bool IsBidirectional { get => _isBidirectional; set => SetProperty(ref _isBidirectional, value); }
    public bool IsDashed { get => _isDashed; set => SetProperty(ref _isDashed, value); }
}

public class LoreEntry : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _title = "未命名词条";
    private string _category = "地理疆域";
    private string _summary = string.Empty;
    private string _content = string.Empty;
    private string _imageFile = string.Empty;
    private string _accentColor = "#6E8EFB";
    private DateTime _updatedAt = DateTime.Now;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Title { get => _title; set => SetProperty(ref _title, value); }
    public string Category { get => _category; set => SetProperty(ref _category, value); }
    public string Summary { get => _summary; set => SetProperty(ref _summary, value); }
    public string Content { get => _content; set => SetProperty(ref _content, value); }
    public string ImageFile { get => _imageFile; set => SetProperty(ref _imageFile, value); }
    public string AccentColor { get => _accentColor; set => SetProperty(ref _accentColor, value); }
    public DateTime UpdatedAt { get => _updatedAt; set => SetProperty(ref _updatedAt, value); }

    public ObservableCollection<string> Tags { get; set; } = new();
    public ObservableCollection<CustomFieldItem> Attributes { get; set; } = new();
    public ObservableCollection<string> LinkedCharacterIds { get; set; } = new();
    public ObservableCollection<string> LinkedLoreIds { get; set; } = new();

    public override string ToString() => Title;
}

public class WorldCalendar : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _name = "标准星历";
    private string _factionName = string.Empty;
    private string _prefix = "星历 ";
    private string _negativePrefix = "星历前 ";
    private string _suffix = " 年";
    private int _yearOffset;
    private string _color = "#D9B66B";
    private string _description = string.Empty;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public string FactionName { get => _factionName; set => SetProperty(ref _factionName, value); }
    public string Prefix { get => _prefix; set => SetProperty(ref _prefix, value); }
    public string NegativePrefix { get => _negativePrefix; set => SetProperty(ref _negativePrefix, value); }
    public string Suffix { get => _suffix; set => SetProperty(ref _suffix, value); }
    public int YearOffset { get => _yearOffset; set => SetProperty(ref _yearOffset, value); }
    public string Color { get => _color; set => SetProperty(ref _color, value); }
    public string Description { get => _description; set => SetProperty(ref _description, value); }

    public string FormatYear(int baseYear)
    {
        var y = baseYear + YearOffset;
        if (y < 0)
            return $"{(string.IsNullOrWhiteSpace(NegativePrefix) ? Prefix + "-" : NegativePrefix)}{Math.Abs(y)}{Suffix}";
        return $"{Prefix}{y}{Suffix}";
    }

    [JsonIgnore]
    public string DisplayTitle => string.IsNullOrWhiteSpace(FactionName) ? Name : $"{Name}（{FactionName}）";

    public override string ToString() => DisplayTitle;
}

public class TimelineBranch : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _name = "IF 分支线";
    private string _parentBranchId = "main";
    private string _forkFromEventId = string.Empty;
    private string _color = "#F472B6";
    private string _description = string.Empty;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public string ParentBranchId { get => _parentBranchId; set => SetProperty(ref _parentBranchId, value); }
    public string ForkFromEventId { get => _forkFromEventId; set => SetProperty(ref _forkFromEventId, value); }
    public string Color { get => _color; set => SetProperty(ref _color, value); }
    public string Description { get => _description; set => SetProperty(ref _description, value); }

    public override string ToString() => Name;
}

public class TimelineEra : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _name = "新纪元";
    private string _spanLabel = string.Empty;
    private string _description = string.Empty;
    private string _color = "#D9B66B";
    private int _order;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public string SpanLabel { get => _spanLabel; set => SetProperty(ref _spanLabel, value); }
    public string Description { get => _description; set => SetProperty(ref _description, value); }
    public string Color { get => _color; set => SetProperty(ref _color, value); }
    public int Order { get => _order; set => SetProperty(ref _order, value); }

    public override string ToString() => Name;
}

public class TimelineEvent : ObservableObject
{
    private string _id = Guid.NewGuid().ToString("N");
    private string _eraId = string.Empty;
    private string _branchId = "main";
    private int _baseYear;
    private string _subDateLabel = string.Empty;
    private string _dateLabel = "星历 1 年";
    private string _title = "未命名事件";
    private string _summary = string.Empty;
    private string _details = string.Empty;
    private string _importance = "重大事件";
    private string _color = "#D9B66B";
    private int _order;
    private double? _customX;
    private string _mapId = string.Empty;
    private string _mapLocationId = string.Empty;
    private string _mapLocationName = string.Empty;

    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string EraId { get => _eraId; set => SetProperty(ref _eraId, value); }
    public string BranchId { get => _branchId; set => SetProperty(ref _branchId, value); }
    public int BaseYear { get => _baseYear; set => SetProperty(ref _baseYear, value); }
    public string SubDateLabel { get => _subDateLabel; set => SetProperty(ref _subDateLabel, value); }
    public string DateLabel { get => _dateLabel; set => SetProperty(ref _dateLabel, value); }
    public string Title { get => _title; set => SetProperty(ref _title, value); }
    public string Summary { get => _summary; set => SetProperty(ref _summary, value); }
    public string Details { get => _details; set => SetProperty(ref _details, value); }
    public string Importance { get => _importance; set => SetProperty(ref _importance, value); }
    public string Color { get => _color; set => SetProperty(ref _color, value); }
    public int Order { get => _order; set => SetProperty(ref _order, value); }
    public double? CustomX { get => _customX; set => SetProperty(ref _customX, value); }
    public string MapId { get => _mapId; set => SetProperty(ref _mapId, value); }
    public string MapLocationId { get => _mapLocationId; set => SetProperty(ref _mapLocationId, value); }
    public string MapLocationName { get => _mapLocationName; set => SetProperty(ref _mapLocationName, value); }

    public Dictionary<string, string> CalendarOverrides { get; set; } = new();
    public ObservableCollection<string> LinkedCharacterIds { get; set; } = new();
    public ObservableCollection<string> LinkedLoreIds { get; set; } = new();

    public string FormatDateForCalendar(WorldCalendar? calendar)
    {
        if (calendar is null)
            return string.IsNullOrWhiteSpace(DateLabel) ? $"{BaseYear} 年" : DateLabel;

        if (CalendarOverrides.TryGetValue(calendar.Id, out var custom) && !string.IsNullOrWhiteSpace(custom))
            return custom;

        var yearStr = calendar.FormatYear(BaseYear);
        return string.IsNullOrWhiteSpace(SubDateLabel) ? yearStr : $"{yearStr} · {SubDateLabel}";
    }

    public override string ToString() => Title;
}

public class WorldProject : ObservableObject
{
    public const int CurrentSchemaVersion = 3;

    private int _schemaVersion = CurrentSchemaVersion;
    private string _id = Guid.NewGuid().ToString("N");
    private string _name = "新星图世界";
    private string _tagline = "于群星之间编织属于你的故事";
    private string _genre = "奇幻 / 原创世界观";
    private string _description = string.Empty;
    private string _rulesNote = string.Empty;
    private string _accentColor = "#D9B66B";
    private string _activeCalendarId = string.Empty;
    private DateTime _createdAt = DateTime.Now;
    private DateTime _updatedAt = DateTime.Now;

    public int SchemaVersion { get => _schemaVersion; set => SetProperty(ref _schemaVersion, value); }
    public string Id { get => _id; set => SetProperty(ref _id, value); }
    public string Name { get => _name; set => SetProperty(ref _name, value); }
    public string Tagline { get => _tagline; set => SetProperty(ref _tagline, value); }
    public string Genre { get => _genre; set => SetProperty(ref _genre, value); }
    public string Description { get => _description; set => SetProperty(ref _description, value); }
    public string RulesNote { get => _rulesNote; set => SetProperty(ref _rulesNote, value); }
    public string AccentColor { get => _accentColor; set => SetProperty(ref _accentColor, value); }
    public string ActiveCalendarId { get => _activeCalendarId; set => SetProperty(ref _activeCalendarId, value); }
    public DateTime CreatedAt { get => _createdAt; set => SetProperty(ref _createdAt, value); }
    public DateTime UpdatedAt { get => _updatedAt; set => SetProperty(ref _updatedAt, value); }

    public ObservableCollection<CharacterProfile> Characters { get; set; } = new();
    public ObservableCollection<CharacterRelationship> Relationships { get; set; } = new();
    public ObservableCollection<LoreEntry> LoreEntries { get; set; } = new();
    public ObservableCollection<WorldCalendar> Calendars { get; set; } = new();
    public ObservableCollection<TimelineBranch> TimelineBranches { get; set; } = new();
    public ObservableCollection<TimelineEra> Eras { get; set; } = new();
    public ObservableCollection<TimelineEvent> TimelineEvents { get; set; } = new();
    public ObservableCollection<ParchmentMap> Maps { get; set; } = new();
    public Dictionary<string, HierarchyNodePosition> HierarchyNodePositions { get; set; } = new();

    public override string ToString() => Name;
}

public class HierarchyNodePosition
{
    public double X { get; set; }
    public double Y { get; set; }
}

public record SelectOption(string Key, string Label)
{
    public override string ToString() => Label;
}
