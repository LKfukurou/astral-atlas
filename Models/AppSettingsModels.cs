using System.Reflection;

namespace StarAtlas.Models;

public static class AppVersionInfo
{
    public static string CurrentVersion
    {
        get
        {
            var info = Assembly.GetExecutingAssembly()
                .GetCustomAttribute<AssemblyInformationalVersionAttribute>()?.InformationalVersion;
            if (!string.IsNullOrWhiteSpace(info))
            {
                var plusIdx = info.IndexOf('+');
                return plusIdx > 0 ? info[..plusIdx] : info;
            }

            var ver = Assembly.GetExecutingAssembly().GetName().Version;
            if (ver is null) return "Beta 0.1";
            return $"{ver.Major}.{ver.Minor}.{Math.Max(0, ver.Build)}";
        }
    }

    public static string DisplayBadge =>
        CurrentVersion.StartsWith("Beta", StringComparison.OrdinalIgnoreCase) ||
        CurrentVersion.StartsWith("v", StringComparison.OrdinalIgnoreCase)
            ? CurrentVersion
            : $"v{CurrentVersion}";

    public const string AtlasExtension = ".atlas";
    public const string AtlasFileFilter = "星图世界档案包 (*.atlas)|*.atlas|所有文件 (*.*)|*.*";

    // ==================== OPEN-SOURCE & AUTHOR METADATA ====================
    public const string ProjectName = "星图 · AstralAtlas";
    public const string AuthorName = "LKfukurou";
    public const string CodeLicenseName = "MIT License";
    public const string AssetsLicenseName = "CC BY-NC 4.0";

    // GitHub 仓库地址预留（发布至 GitHub 后若仓库名有变化，只需修改此处常量）
    public const string GitHubProfileUrl = "https://github.com/LKfukurou";
    public const string GitHubRepoUrl = "https://github.com/LKfukurou/astral-atlas";
    public const string GitHubIssuesUrl = "https://github.com/LKfukurou/astral-atlas/issues";
}

public class AppSettings
{
    public int SettingsVersion { get; set; } = 2;
    public string CustomDataDirectory { get; set; } = string.Empty;
    public string LastAppVersion { get; set; } = string.Empty;
    public bool HasInitializedSampleWorld { get; set; }
    public bool HasUpgradedSampleCodexV2 { get; set; }
    public bool HasUpgradedSampleCodexV3 { get; set; }
    public bool HasCompletedOnboarding { get; set; }
    public string LastActiveWorldId { get; set; } = string.Empty;
    public int AutoBackupRetentionCount { get; set; } = 15;
    public List<string> MigratedLegacyDirectories { get; set; } = new();

    // ==================== GLOBAL USER PREFERENCES ====================
    public string Language { get; set; } = "zh-CN"; // zh-CN, zh-TW, en-US, ja-JP, ko-KR
    public double UiScale { get; set; } = 1.0; // 0.90, 1.00, 1.10, 1.20
    public string DefaultStartupSection { get; set; } = "Overview"; // LastVisited, Overview, Characters, Graph, Lore, Timeline, Maps
    public string LastActiveSection { get; set; } = "Overview";
    public bool AutoSaveEnabled { get; set; } = true;
    public int AutoSaveDelayMs { get; set; } = 750; // 750, 2000, 5000
    public bool ConfirmBeforeDelete { get; set; } = true;
    public string DefaultExportFormat { get; set; } = "Svg"; // Svg, Png4x, Png6x, Png8x
    public string DefaultMapBiomeDensity { get; set; } = "Classic"; // Sparse, Classic, Epic
    public bool DefaultMapNaturalMeander { get; set; } = true;
}

public class WorldBackupInfo
{
    public string FilePath { get; init; } = string.Empty;
    public string FileName { get; init; } = string.Empty;
    public string Kind { get; init; } = "auto";
    public string KindLabel { get; init; } = "自动快照";
    public DateTime CreatedAt { get; init; }
    public long FileSizeBytes { get; init; }

    public string TimestampDisplay => CreatedAt.ToString("yyyy-MM-dd HH:mm:ss");
    public string SizeDisplay => FileSizeBytes >= 1024 * 1024
        ? $"{FileSizeBytes / (1024.0 * 1024.0):F2} MB"
        : $"{Math.Max(1, FileSizeBytes / 1024.0):F1} KB";
}

public class AtlasPackageManifest
{
    public const string ExpectedFormat = "StarAtlasPackage";
    public const int CurrentFormatVersion = 1;

    public string Format { get; set; } = ExpectedFormat;
    public int FormatVersion { get; set; } = CurrentFormatVersion;
    public string PackageType { get; set; } = "SingleWorld"; // "SingleWorld" or "FullLibrary"
    public string AppVersion { get; set; } = AppVersionInfo.CurrentVersion;
    public DateTime ExportedAt { get; set; } = DateTime.Now;
    public int WorldCount { get; set; }
    public List<AtlasPackageWorldSummary> Worlds { get; set; } = new();
}

public class AtlasPackageWorldSummary
{
    public string Id { get; set; } = string.Empty;
    public string Name { get; set; } = string.Empty;
    public string Genre { get; set; } = string.Empty;
    public int SchemaVersion { get; set; } = WorldProject.CurrentSchemaVersion;
    public int CharacterCount { get; set; }
    public int LoreCount { get; set; }
    public int EventCount { get; set; }
    public int MapCount { get; set; }
    public int ImageCount { get; set; }
    public string FolderName { get; set; } = string.Empty;
    public bool ExistsLocally { get; set; }
}

public enum AtlasImportConflictMode
{
    ImportAsCopy,
    OverwriteExisting,
    SkipExisting
}

public class AtlasImportResult
{
    public List<WorldProject> ImportedWorlds { get; } = new();
    public int CopiedCount { get; set; }
    public int OverwrittenCount { get; set; }
    public int SkippedCount { get; set; }
    public List<string> Warnings { get; } = new();

    public string SummaryMessage =>
        $"共导入 {ImportedWorlds.Count} 个世界" +
        (CopiedCount > 0 ? $"（新建副本 {CopiedCount} 个）" : "") +
        (OverwrittenCount > 0 ? $"（安全覆写 {OverwrittenCount} 个，已备份旧档）" : "") +
        (SkippedCount > 0 ? $"（跳过已存在 {SkippedCount} 个）" : "");
}

public class StartupUpgradeReport
{
    public string PreviousAppVersion { get; set; } = string.Empty;
    public string CurrentAppVersion { get; set; } = AppVersionInfo.CurrentVersion;
    public bool IsVersionUpgraded { get; set; }
    public int LegacyWorldsMigrated { get; set; }
    public string LegacySourceDirectory { get; set; } = string.Empty;
    public int SchemaMigratedCount { get; set; }
    public int SelfHealedCount { get; set; }
    public List<string> Notices { get; } = new();

    public bool HasNotableEvents =>
        IsVersionUpgraded || LegacyWorldsMigrated > 0 || SchemaMigratedCount > 0 || SelfHealedCount > 0 || Notices.Count > 0;
}
