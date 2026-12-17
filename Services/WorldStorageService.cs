using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.RegularExpressions;
using System.Windows.Media.Imaging;
using StarAtlas.Models;

namespace StarAtlas.Services;

public class WorldStorageService
{
    internal static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    private readonly Dictionary<string, DateTime> _lastAutoBackupUtc = new(StringComparer.OrdinalIgnoreCase);

    public AppSettingsService SettingsService { get; }
    public string RootDataDirectory { get; private set; }
    public StartupUpgradeReport LastUpgradeReport { get; private set; } = new();

    public WorldStorageService(AppSettingsService? settingsService = null)
    {
        SettingsService = settingsService ?? new AppSettingsService();
        RootDataDirectory = SettingsService.GetActiveWorldsDirectory();
        Directory.CreateDirectory(RootDataDirectory);
    }

    public string GetWorldDirectory(string worldId) => Path.Combine(RootDataDirectory, worldId);

    public string GetBackupsDirectory(string worldId)
    {
        var dir = Path.Combine(GetWorldDirectory(worldId), "backups");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public string GetImagesDirectory(string worldId)
    {
        var dir = Path.Combine(GetWorldDirectory(worldId), "images");
        Directory.CreateDirectory(dir);
        return dir;
    }

    public string? ResolveImageFullPath(string worldId, string? relativeFileName)
    {
        if (string.IsNullOrWhiteSpace(relativeFileName))
            return null;
        if (Path.IsPathRooted(relativeFileName))
            return relativeFileName;
        return Path.Combine(GetImagesDirectory(worldId), relativeFileName);
    }

    public string ImportImage(string worldId, string sourceFilePath)
    {
        var ext = Path.GetExtension(sourceFilePath);
        if (string.IsNullOrWhiteSpace(ext)) ext = ".png";
        var fileName = $"{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..8]}{ext}";
        var dest = Path.Combine(GetImagesDirectory(worldId), fileName);
        File.Copy(sourceFilePath, dest, overwrite: true);
        return fileName;
    }

    public string SaveCroppedImage(string worldId, BitmapSource croppedBitmap)
    {
        var fileName = $"{DateTime.Now:yyyyMMdd_HHmmss}_{Guid.NewGuid().ToString("N")[..8]}.png";
        var dest = Path.Combine(GetImagesDirectory(worldId), fileName);
        var encoder = new PngBitmapEncoder();
        encoder.Frames.Add(BitmapFrame.Create(croppedBitmap));
        using var fs = File.Create(dest);
        encoder.Save(fs);
        return fileName;
    }

    public List<WorldProject> LoadAllWorlds()
    {
        Directory.CreateDirectory(RootDataDirectory);
        var report = new StartupUpgradeReport
        {
            PreviousAppVersion = SettingsService.Settings.LastAppVersion,
            CurrentAppVersion = AppVersionInfo.CurrentVersion
        };

        // 1. Auto-detect and seamlessly migrate legacy portable Worlds directory next to the exe
        var portableLegacyDir = Path.Combine(AppContext.BaseDirectory, "Worlds");
        if (Directory.Exists(portableLegacyDir) &&
            !AppSettingsService.PathsEqual(portableLegacyDir, RootDataDirectory))
        {
            var normalizedLegacy = AppSettingsService.NormalizePath(portableLegacyDir);
            bool alreadyMigrated = SettingsService.Settings.MigratedLegacyDirectories
                .Any(p => AppSettingsService.PathsEqual(p, normalizedLegacy));

            if (!alreadyMigrated)
            {
                var migrated = MigrateWorldsFromLegacyDirectory(portableLegacyDir);
                if (migrated > 0)
                {
                    report.LegacyWorldsMigrated = migrated;
                    report.LegacySourceDirectory = portableLegacyDir;
                    report.Notices.Add($"已从旧版程序目录自动无损迁移 {migrated} 个历史世界至独立用户数据目录（原目录已保留作为额外备份）。");
                    SettingsService.Settings.HasInitializedSampleWorld = true;
                }
                SettingsService.Settings.MigratedLegacyDirectories.Add(normalizedLegacy);
                SettingsService.SaveSettings();
            }
        }

        // 2. Detect software version upgrade and create pre-upgrade safety snapshots for all existing worlds
        bool isVersionUpgrade = !string.IsNullOrWhiteSpace(report.PreviousAppVersion) &&
                                !string.Equals(report.PreviousAppVersion, report.CurrentAppVersion, StringComparison.OrdinalIgnoreCase);
        if (isVersionUpgrade)
        {
            report.IsVersionUpgraded = true;
            CreatePreUpgradeSnapshots(report.PreviousAppVersion);
            report.Notices.Add($"检测到软件已从 v{report.PreviousAppVersion} 升级至 v{report.CurrentAppVersion}，已自动为所有历史世界建立升级前安全快照。");
        }

        // 3. Load every world with schema migration & corruption self-healing
        var list = new List<WorldProject>();
        foreach (var dir in Directory.GetDirectories(RootDataDirectory))
        {
            var world = LoadSingleWorldWithRecovery(dir, report);
            if (world is not null)
                list.Add(world);
        }

        // 4. First-ever launch initialization: respect HasInitializedSampleWorld so deleted sample won't respawn on update
        if (list.Count == 0 && !SettingsService.Settings.HasInitializedSampleWorld)
        {
            var sample = CreateSampleWorld();
            SaveWorld(sample, allowAutoBackup: false);
            list.Add(sample);
            SettingsService.Settings.HasInitializedSampleWorld = true;
            SettingsService.Settings.HasUpgradedSampleCodexV2 = true;
            SettingsService.Settings.HasUpgradedSampleCodexV3 = true;
        }
        else if (list.Count > 0 && !SettingsService.Settings.HasInitializedSampleWorld)
        {
            SettingsService.Settings.HasInitializedSampleWorld = true;
        }

        // 4b. Seamless one-time upgrade of legacy sample_astral_codex to the full-feature ecosystem showcase
        //     (detects missing story continuation character char_orion, saves a rollback snapshot first, never touches user-created worlds!)
        if (!SettingsService.Settings.HasUpgradedSampleCodexV3)
        {
            int sampleIdx = list.FindIndex(w => string.Equals(w.Id, "sample_astral_codex", StringComparison.OrdinalIgnoreCase));
            if (sampleIdx >= 0)
            {
                var existing = list[sampleIdx];
                bool needsFullShowcaseUpgrade = !existing.Characters.Any(c => string.Equals(c.Id, "char_orion", StringComparison.OrdinalIgnoreCase))
                    || existing.Maps.Count < 3;

                if (needsFullShowcaseUpgrade)
                {
                    var oldJsonPath = Path.Combine(GetWorldDirectory(existing.Id), "world.json");
                    CreateRawBackupFile(existing.Id, oldJsonPath, "pre_sample_codex_v3");
                    var upgraded = CreateSampleWorld();
                    SaveWorld(upgraded, allowAutoBackup: false);
                    list[sampleIdx] = upgraded;
                    report.Notices.Add("已将示例世界「星海遗典」升级为全功能联动典藏版（含续章剧情、三张多层级手绘舆图与全模块双向定位，原版已留存快照）。");
                }
            }
            SettingsService.Settings.HasUpgradedSampleCodexV2 = true;
            SettingsService.Settings.HasUpgradedSampleCodexV3 = true;
        }

        // Ensure there is always at least one world if user somehow emptied the folder externally
        if (list.Count == 0)
        {
            var fresh = new WorldProject
            {
                Name = "新星图世界",
                Genre = "原创世界观",
                Tagline = "于群星之间编织属于你的故事"
            };
            MigrateIfNeeded(fresh, string.Empty);
            SaveWorld(fresh, allowAutoBackup: false);
            list.Add(fresh);
        }

        SettingsService.Settings.LastAppVersion = AppVersionInfo.CurrentVersion;
        SettingsService.SaveSettings();
        LastUpgradeReport = report;

        return list.OrderByDescending(w => w.UpdatedAt).ToList();
    }

    public WorldProject? LoadSingleWorld(string worldId)
    {
        var dir = GetWorldDirectory(worldId);
        if (!Directory.Exists(dir)) return null;
        return LoadSingleWorldWithRecovery(dir, new StartupUpgradeReport());
    }

    private WorldProject? LoadSingleWorldWithRecovery(string dir, StartupUpgradeReport report)
    {
        var jsonPath = Path.Combine(dir, "world.json");
        var folderId = Path.GetFileName(dir);

        if (File.Exists(jsonPath))
        {
            try
            {
                var json = File.ReadAllText(jsonPath, Encoding.UTF8);
                var world = JsonSerializer.Deserialize<WorldProject>(json, JsonOptions);
                if (world is not null)
                {
                    if (string.IsNullOrWhiteSpace(world.Id))
                        world.Id = folderId;

                    if (world.SchemaVersion > WorldProject.CurrentSchemaVersion)
                    {
                        // Forward-compatibility guard: protect files written by a newer release
                        CreateRawBackupFile(world.Id, jsonPath, $"future_v{world.SchemaVersion}");
                        report.Notices.Add($"世界「{world.Name}」由更新版本创建（Schema v{world.SchemaVersion}），已自动保留原始备份。");
                    }
                    else if (MigrateIfNeeded(world, jsonPath))
                    {
                        report.SchemaMigratedCount++;
                        SaveWorld(world, allowAutoBackup: false);
                    }

                    return world;
                }
            }
            catch
            {
                // Fall through to backup self-healing below
            }
        }

        // Self-healing: attempt recovery from newest valid snapshot in backups/
        var backupsDir = Path.Combine(dir, "backups");
        if (Directory.Exists(backupsDir))
        {
            var candidates = Directory.GetFiles(backupsDir, "*.json")
                .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                .ToList();

            foreach (var backupFile in candidates)
            {
                try
                {
                    var bJson = File.ReadAllText(backupFile, Encoding.UTF8);
                    var recovered = JsonSerializer.Deserialize<WorldProject>(bJson, JsonOptions);
                    if (recovered is null) continue;

                    if (string.IsNullOrWhiteSpace(recovered.Id))
                        recovered.Id = folderId;

                    if (File.Exists(jsonPath))
                    {
                        var corruptCopy = Path.Combine(backupsDir, $"world_corrupted_{DateTime.Now:yyyyMMdd_HHmmss}.json");
                        File.Copy(jsonPath, corruptCopy, overwrite: true);
                    }

                    MigrateIfNeeded(recovered, backupFile);
                    SaveWorld(recovered, allowAutoBackup: false);
                    report.SelfHealedCount++;
                    report.Notices.Add($"世界「{recovered.Name}」主存档损坏，已自动从历史快照（{Path.GetFileName(backupFile)}）恢复！");
                    return recovered;
                }
                catch
                {
                    // Try next older backup
                }
            }
        }

        return null;
    }

    public int MigrateWorldsFromLegacyDirectory(string sourceDirectory)
    {
        if (string.IsNullOrWhiteSpace(sourceDirectory) || !Directory.Exists(sourceDirectory))
            return 0;

        // Allow selecting either the app root (containing a Worlds subfolder) or the Worlds folder itself
        string worldsSource = sourceDirectory;
        var nestedWorlds = Path.Combine(sourceDirectory, "Worlds");
        if (Directory.Exists(nestedWorlds) && !Directory.GetFiles(sourceDirectory, "world.json", SearchOption.TopDirectoryOnly).Any())
            worldsSource = nestedWorlds;

        if (AppSettingsService.PathsEqual(worldsSource, RootDataDirectory))
            return 0;

        int migratedCount = 0;
        var candidateDirs = new List<string>();

        if (File.Exists(Path.Combine(worldsSource, "world.json")))
            candidateDirs.Add(worldsSource);
        else
            candidateDirs.AddRange(Directory.GetDirectories(worldsSource));

        foreach (var srcDir in candidateDirs)
        {
            var srcJson = Path.Combine(srcDir, "world.json");
            if (!File.Exists(srcJson)) continue;

            try
            {
                var srcWorld = JsonSerializer.Deserialize<WorldProject>(File.ReadAllText(srcJson, Encoding.UTF8), JsonOptions);
                if (srcWorld is null) continue;

                var worldId = string.IsNullOrWhiteSpace(srcWorld.Id) ? Path.GetFileName(srcDir) : srcWorld.Id;
                var dstDir = GetWorldDirectory(worldId);
                var dstJson = Path.Combine(dstDir, "world.json");

                if (File.Exists(dstJson))
                {
                    // Compare UpdatedAt: only overwrite if legacy copy is strictly newer, backing up target first
                    DateTime dstUpdated = File.GetLastWriteTimeUtc(dstJson);
                    try
                    {
                        var existing = JsonSerializer.Deserialize<WorldProject>(File.ReadAllText(dstJson, Encoding.UTF8), JsonOptions);
                        if (existing is not null) dstUpdated = existing.UpdatedAt.ToUniversalTime();
                    }
                    catch { }

                    DateTime srcUpdated = srcWorld.UpdatedAt.ToUniversalTime();
                    if (srcUpdated <= dstUpdated)
                    {
                        // Still ensure any missing images are copied over safely
                        CopyDirectoryContents(Path.Combine(srcDir, "images"), Path.Combine(dstDir, "images"), overwrite: false);
                        continue;
                    }

                    CreateRawBackupFile(worldId, dstJson, "pre_legacy_merge");
                }

                CopyDirectoryContents(srcDir, dstDir, overwrite: true);
                migratedCount++;
            }
            catch
            {
                // Continue migrating remaining worlds even if one fails
            }
        }

        return migratedCount;
    }

    public int ChangeDataDirectory(string newRootDirectory, bool migrateExistingWorlds)
    {
        if (string.IsNullOrWhiteSpace(newRootDirectory))
            throw new ArgumentException("目标目录不能为空。", nameof(newRootDirectory));

        var normalizedNew = AppSettingsService.NormalizePath(newRootDirectory);
        Directory.CreateDirectory(normalizedNew);

        // Verify write permissions before switching
        var probe = Path.Combine(normalizedNew, $".write_probe_{Guid.NewGuid():N}");
        File.WriteAllText(probe, "ok");
        File.Delete(probe);

        var oldRoot = RootDataDirectory;
        int copiedWorlds = 0;

        if (migrateExistingWorlds && !AppSettingsService.PathsEqual(oldRoot, normalizedNew) && Directory.Exists(oldRoot))
        {
            foreach (var srcDir in Directory.GetDirectories(oldRoot))
            {
                if (!File.Exists(Path.Combine(srcDir, "world.json"))) continue;
                var worldFolder = Path.GetFileName(srcDir);
                var dstDir = Path.Combine(normalizedNew, worldFolder);
                CopyDirectoryContents(srcDir, dstDir, overwrite: true);
                copiedWorlds++;
            }
        }

        RootDataDirectory = normalizedNew;
        SettingsService.Settings.CustomDataDirectory =
            AppSettingsService.PathsEqual(normalizedNew, SettingsService.DefaultWorldsDirectory)
                ? string.Empty
                : normalizedNew;
        SettingsService.SaveSettings();
        _lastAutoBackupUtc.Clear();

        return copiedWorlds;
    }

    private void CreatePreUpgradeSnapshots(string fromVersion)
    {
        var safeVer = Regex.Replace(fromVersion, @"[^\w\.-]+", "_");
        foreach (var dir in Directory.GetDirectories(RootDataDirectory))
        {
            var jsonPath = Path.Combine(dir, "world.json");
            if (!File.Exists(jsonPath)) continue;
            var worldId = Path.GetFileName(dir);
            CreateRawBackupFile(worldId, jsonPath, $"upgrade_from_v{safeVer}");
        }
    }

    public bool MigrateIfNeeded(WorldProject world, string jsonPath)
    {
        bool changed = false;

        if (world.SchemaVersion < WorldProject.CurrentSchemaVersion)
        {
            if (!string.IsNullOrWhiteSpace(jsonPath) && File.Exists(jsonPath))
                CreateRawBackupFile(world.Id, jsonPath, $"schema_v{world.SchemaVersion}");

            // Step-by-step schema migration pipeline: v1 -> v2 -> v3
            if (world.SchemaVersion < 2)
                world.SchemaVersion = 2;

            if (world.SchemaVersion < 3)
            {
                world.Maps ??= new();
                world.HierarchyNodePositions ??= new();
                if (world.CreatedAt == default) world.CreatedAt = DateTime.Now;
                if (world.UpdatedAt == default) world.UpdatedAt = DateTime.Now;
                world.SchemaVersion = 3;
            }

            world.SchemaVersion = WorldProject.CurrentSchemaVersion;
            changed = true;
        }

        if (world.Calendars.Count == 0)
        {
            var defaultCal = new WorldCalendar
            {
                Id = "cal_default",
                Name = "通用标准历",
                Prefix = "纪元 ",
                NegativePrefix = "纪元前 ",
                Suffix = " 年",
                YearOffset = 0,
                Color = "#D9B66B"
            };
            world.Calendars.Add(defaultCal);
            world.ActiveCalendarId = defaultCal.Id;
            changed = true;
        }
        else if (string.IsNullOrWhiteSpace(world.ActiveCalendarId) ||
                 !world.Calendars.Any(c => c.Id == world.ActiveCalendarId))
        {
            world.ActiveCalendarId = world.Calendars[0].Id;
            changed = true;
        }

        // Ensure all events have a valid branch & parsed base year
        foreach (var ev in world.TimelineEvents)
        {
            if (string.IsNullOrWhiteSpace(ev.BranchId))
            {
                ev.BranchId = "main";
                changed = true;
            }
            if (ev.BaseYear == 0 && !string.IsNullOrWhiteSpace(ev.DateLabel))
            {
                var m = Regex.Match(ev.DateLabel, @"-?\d+");
                if (m.Success && int.TryParse(m.Value, out var parsedYear))
                {
                    ev.BaseYear = parsedYear;
                    changed = true;
                }
            }
        }

        // Auto-link matching Race & Faction lore entries by title if unset
        foreach (var ch in world.Characters)
        {
            if (string.IsNullOrWhiteSpace(ch.RaceLoreId) && !string.IsNullOrWhiteSpace(ch.Race))
            {
                var match = world.LoreEntries.FirstOrDefault(l =>
                    l.Category == "种族生灵" && string.Equals(l.Title, ch.Race, StringComparison.OrdinalIgnoreCase));
                if (match is not null) { ch.RaceLoreId = match.Id; changed = true; }
            }
            if (string.IsNullOrWhiteSpace(ch.FactionLoreId) && !string.IsNullOrWhiteSpace(ch.Faction))
            {
                var match = world.LoreEntries.FirstOrDefault(l =>
                    l.Category == "势力组织" && string.Equals(l.Title, ch.Faction, StringComparison.OrdinalIgnoreCase));
                if (match is not null) { ch.FactionLoreId = match.Id; changed = true; }
            }
        }

        return changed;
    }

    public void SaveWorld(WorldProject world, bool allowAutoBackup = true)
    {
        if (world.SchemaVersion < WorldProject.CurrentSchemaVersion)
            world.SchemaVersion = WorldProject.CurrentSchemaVersion;

        world.UpdatedAt = DateTime.Now;
        var dir = GetWorldDirectory(world.Id);
        Directory.CreateDirectory(dir);
        Directory.CreateDirectory(Path.Combine(dir, "images"));

        var jsonPath = Path.Combine(dir, "world.json");

        // Throttled rolling auto-snapshot (every 10 minutes of active editing)
        if (allowAutoBackup && File.Exists(jsonPath))
        {
            var nowUtc = DateTime.UtcNow;
            bool shouldSnapshot = !_lastAutoBackupUtc.TryGetValue(world.Id, out var lastUtc) ||
                                  (nowUtc - lastUtc).TotalMinutes >= 10.0;
            if (shouldSnapshot)
            {
                CreateRawBackupFile(world.Id, jsonPath, "auto");
                PruneAutoBackups(world.Id);
                _lastAutoBackupUtc[world.Id] = nowUtc;
            }
        }

        var json = JsonSerializer.Serialize(world, JsonOptions);
        WriteAllTextAtomic(jsonPath, json);
    }

    public static void WriteAllTextAtomic(string targetPath, string content)
    {
        var dir = Path.GetDirectoryName(targetPath);
        if (!string.IsNullOrWhiteSpace(dir))
            Directory.CreateDirectory(dir);

        var tempPath = targetPath + ".tmp";
        File.WriteAllText(tempPath, content, Encoding.UTF8);

        if (File.Exists(targetPath))
        {
            try
            {
                var attrs = File.GetAttributes(targetPath);
                if ((attrs & FileAttributes.ReadOnly) != 0)
                    File.SetAttributes(targetPath, attrs & ~FileAttributes.ReadOnly);
            }
            catch { }
        }

        try
        {
            File.Move(tempPath, targetPath, overwrite: true);
            return;
        }
        catch (Exception ex) when (ex is UnauthorizedAccessException or IOException)
        {
            // Fallback for antivirus / cloud-sync / restricted move filters
            File.Copy(tempPath, targetPath, overwrite: true);
            try { File.Delete(tempPath); } catch { }
        }
    }

    public string CreateManualSnapshot(WorldProject world, string? tag = null)
    {
        SaveWorld(world, allowAutoBackup: false);
        var jsonPath = Path.Combine(GetWorldDirectory(world.Id), "world.json");
        var prefix = string.IsNullOrWhiteSpace(tag) ? "manual" : $"manual_{SanitizeFileToken(tag)}";
        return CreateRawBackupFile(world.Id, jsonPath, prefix)
               ?? throw new IOException("无法创建快照文件。");
    }

    public string? CreateRawBackupFile(string worldId, string sourceJsonPath, string prefix)
    {
        try
        {
            if (!File.Exists(sourceJsonPath)) return null;
            var backupDir = GetBackupsDirectory(worldId);
            var safePrefix = SanitizeFileToken(prefix);
            var fileName = $"{safePrefix}_{DateTime.Now:yyyyMMdd_HHmmss_fff}.json";
            var dest = Path.Combine(backupDir, fileName);
            File.Copy(sourceJsonPath, dest, overwrite: true);
            return dest;
        }
        catch
        {
            return null;
        }
    }

    private void PruneAutoBackups(string worldId)
    {
        try
        {
            int keep = Math.Clamp(SettingsService.Settings.AutoBackupRetentionCount, 5, 100);
            var backupDir = GetBackupsDirectory(worldId);
            var autoFiles = Directory.GetFiles(backupDir, "auto_*.json")
                .OrderByDescending(f => File.GetLastWriteTimeUtc(f))
                .Skip(keep)
                .ToList();

            foreach (var old in autoFiles)
            {
                try { File.Delete(old); } catch { }
            }
        }
        catch { }
    }

    public List<WorldBackupInfo> ListWorldBackups(string worldId)
    {
        var result = new List<WorldBackupInfo>();
        var backupDir = Path.Combine(GetWorldDirectory(worldId), "backups");
        if (!Directory.Exists(backupDir)) return result;

        foreach (var file in Directory.GetFiles(backupDir, "*.json"))
        {
            var fi = new FileInfo(file);
            var name = fi.Name;
            var (kind, label) = ClassifyBackupFile(name);
            result.Add(new WorldBackupInfo
            {
                FilePath = fi.FullName,
                FileName = name,
                Kind = kind,
                KindLabel = label,
                CreatedAt = fi.LastWriteTime,
                FileSizeBytes = fi.Length
            });
        }

        return result.OrderByDescending(b => b.CreatedAt).ToList();
    }

    public WorldProject RestoreWorldFromBackup(string worldId, string backupFilePath)
    {
        if (!File.Exists(backupFilePath))
            throw new FileNotFoundException("找不到指定的历史快照文件。", backupFilePath);

        var json = File.ReadAllText(backupFilePath, Encoding.UTF8);
        var restored = JsonSerializer.Deserialize<WorldProject>(json, JsonOptions)
                       ?? throw new InvalidDataException("该快照文件内容无效，无法解析。");

        restored.Id = worldId;
        var currentJsonPath = Path.Combine(GetWorldDirectory(worldId), "world.json");
        if (File.Exists(currentJsonPath))
            CreateRawBackupFile(worldId, currentJsonPath, "pre_restore");

        MigrateIfNeeded(restored, backupFilePath);
        SaveWorld(restored, allowAutoBackup: false);
        return restored;
    }

    private static (string Kind, string Label) ClassifyBackupFile(string fileName)
    {
        if (fileName.StartsWith("upgrade_", StringComparison.OrdinalIgnoreCase))
            return ("upgrade", "版本升级前快照");
        if (fileName.StartsWith("schema_", StringComparison.OrdinalIgnoreCase) || fileName.StartsWith("world_v", StringComparison.OrdinalIgnoreCase))
            return ("schema", "结构升级前快照");
        if (fileName.StartsWith("manual", StringComparison.OrdinalIgnoreCase))
            return ("manual", "手动安全快照");
        if (fileName.StartsWith("pre_import", StringComparison.OrdinalIgnoreCase))
            return ("import", "导入覆写前备份");
        if (fileName.StartsWith("pre_restore", StringComparison.OrdinalIgnoreCase))
            return ("restore", "回滚前安全备份");
        if (fileName.StartsWith("future_", StringComparison.OrdinalIgnoreCase))
            return ("future", "高版本兼容保护");
        if (fileName.StartsWith("world_corrupted", StringComparison.OrdinalIgnoreCase))
            return ("corrupted", "已隔离的损坏存档");
        return ("auto", "自动滚动快照");
    }

    public static void CopyDirectoryContents(string sourceDir, string destDir, bool overwrite)
    {
        if (!Directory.Exists(sourceDir)) return;
        Directory.CreateDirectory(destDir);

        foreach (var file in Directory.GetFiles(sourceDir))
        {
            var destFile = Path.Combine(destDir, Path.GetFileName(file));
            if (overwrite || !File.Exists(destFile))
                File.Copy(file, destFile, overwrite);
        }

        foreach (var subDir in Directory.GetDirectories(sourceDir))
        {
            var destSub = Path.Combine(destDir, Path.GetFileName(subDir));
            CopyDirectoryContents(subDir, destSub, overwrite);
        }
    }

    private static string SanitizeFileToken(string raw)
    {
        var cleaned = Regex.Replace(raw, @"[^\w\.-]+", "_").Trim('_');
        return string.IsNullOrWhiteSpace(cleaned) ? "snap" : cleaned;
    }

    public void DeleteWorld(string worldId)
    {
        var dir = GetWorldDirectory(worldId);
        if (Directory.Exists(dir))
            Directory.Delete(dir, recursive: true);
    }

    public void ExportWorldToMarkdown(WorldProject world, string outputPath)
    {
        var sb = new StringBuilder();
        var activeCal = world.Calendars.FirstOrDefault(c => c.Id == world.ActiveCalendarId) ?? world.Calendars.FirstOrDefault();
        var loreMap = world.LoreEntries.ToDictionary(l => l.Id, l => l);

        sb.AppendLine($"# {world.Name}");
        if (!string.IsNullOrWhiteSpace(world.Tagline))
            sb.AppendLine($"> {world.Tagline}");
        sb.AppendLine();
        sb.AppendLine($"- **题材定位**：{world.Genre}");
        sb.AppendLine($"- **当前历法**：{activeCal?.DisplayTitle ?? "默认"}");
        sb.AppendLine($"- **最后更新**：{world.UpdatedAt:yyyy-MM-dd HH:mm}");
        sb.AppendLine();

        if (!string.IsNullOrWhiteSpace(world.Description))
        {
            sb.AppendLine("## 世界观概述");
            sb.AppendLine(world.Description);
            sb.AppendLine();
        }

        if (!string.IsNullOrWhiteSpace(world.RulesNote))
        {
            sb.AppendLine("## 核心法则与创作备忘");
            sb.AppendLine(world.RulesNote);
            sb.AppendLine();
        }

        sb.AppendLine("---");
        sb.AppendLine("## 角色档案");
        sb.AppendLine();
        foreach (var c in world.Characters)
        {
            sb.AppendLine($"### {c.Name}{(string.IsNullOrWhiteSpace(c.Title) ? "" : $" · {c.Title}")}");
            if (!string.IsNullOrWhiteSpace(c.Quote))
                sb.AppendLine($"> 「{c.Quote}」");
            sb.AppendLine();
            sb.AppendLine($"| 性别 | 年龄 | 种族/身份 | 所属势力 | 生日/星象 |");
            sb.AppendLine($"| --- | --- | --- | --- | --- |");
            sb.AppendLine($"| {SafeCell(c.Gender)} | {SafeCell(c.Age)} | {SafeCell(c.Race)} | {SafeCell(c.Faction)} | {SafeCell(c.Birthday)} |");
            sb.AppendLine();

            if (c.Tags.Count > 0)
                sb.AppendLine($"**标签**：{string.Join("、", c.Tags)}\n");
            if (c.CustomFields.Count > 0)
            {
                foreach (var f in c.CustomFields)
                    sb.AppendLine($"- **{f.Label}**：{f.Value}");
                sb.AppendLine();
            }
            if (c.LinkedSkills.Count > 0)
            {
                sb.AppendLine("**掌握技能卡**：");
                foreach (var s in c.LinkedSkills)
                {
                    if (loreMap.TryGetValue(s.LoreId, out var sk))
                        sb.AppendLine($"- {sk.Title}{(string.IsNullOrWhiteSpace(s.CustomNote) ? "" : $"（{s.CustomNote}）")}");
                }
                sb.AppendLine();
            }
            if (c.LinkedItems.Count > 0)
            {
                sb.AppendLine("**持有道具卡**：");
                foreach (var it in c.LinkedItems)
                {
                    if (loreMap.TryGetValue(it.LoreId, out var item))
                        sb.AppendLine($"- {item.Title}{(string.IsNullOrWhiteSpace(it.CustomNote) ? "" : $"（{it.CustomNote}）")}");
                }
                sb.AppendLine();
            }
            if (!string.IsNullOrWhiteSpace(c.Appearance))
                sb.AppendLine($"**外貌特征**：{c.Appearance}\n");
            if (!string.IsNullOrWhiteSpace(c.Personality))
                sb.AppendLine($"**性格解析**：{c.Personality}\n");
            if (!string.IsNullOrWhiteSpace(c.Abilities))
                sb.AppendLine($"**能力与特长**：{c.Abilities}\n");
            if (!string.IsNullOrWhiteSpace(c.Background))
                sb.AppendLine($"**背景故事**：\n{c.Background}\n");
            if (c.FreeDocSections.Count > 0)
            {
                sb.AppendLine("#### 自由设定文档");
                foreach (var sec in c.FreeDocSections)
                {
                    sb.AppendLine($"##### {sec.Title}");
                    sb.AppendLine(sec.Body);
                    sb.AppendLine();
                }
            }
        }

        if (world.Relationships.Count > 0)
        {
            sb.AppendLine("---");
            sb.AppendLine("## 人物关系图谱");
            sb.AppendLine();
            var charMap = world.Characters.ToDictionary(x => x.Id, x => x.Name);
            foreach (var r in world.Relationships)
            {
                var from = charMap.GetValueOrDefault(r.SourceCharacterId, "未知");
                var to = charMap.GetValueOrDefault(r.TargetCharacterId, "未知");
                var arrow = r.IsBidirectional ? "↔" : "→";
                sb.AppendLine($"- **{from}** {arrow} **{to}**【{r.Label}】{(string.IsNullOrWhiteSpace(r.Description) ? "" : $"：{r.Description}")}");
            }
            sb.AppendLine();
        }

        if (world.LoreEntries.Count > 0)
        {
            sb.AppendLine("---");
            sb.AppendLine("## 世界观设定集（含种族 / 势力 / 技能 / 道具卡）");
            sb.AppendLine();
            foreach (var grp in world.LoreEntries.GroupBy(l => l.Category))
            {
                sb.AppendLine($"### 【{grp.Key}】");
                sb.AppendLine();
                foreach (var entry in grp)
                {
                    sb.AppendLine($"#### {entry.Title}");
                    if (!string.IsNullOrWhiteSpace(entry.Summary))
                        sb.AppendLine($"*{entry.Summary}*\n");
                    if (entry.Attributes.Count > 0)
                    {
                        foreach (var a in entry.Attributes)
                            sb.AppendLine($"- **{a.Label}**：{a.Value}");
                        sb.AppendLine();
                    }
                    if (!string.IsNullOrWhiteSpace(entry.Content))
                        sb.AppendLine($"{entry.Content}\n");
                }
            }
        }

        if (world.TimelineEvents.Count > 0)
        {
            sb.AppendLine("---");
            sb.AppendLine("## 编年史与时间线（含 IF 分支）");
            sb.AppendLine();
            var branchMap = world.TimelineBranches.ToDictionary(b => b.Id, b => b.Name);
            foreach (var ev in world.TimelineEvents.OrderBy(e => e.BranchId != "main").ThenBy(e => e.BaseYear).ThenBy(e => e.Order))
            {
                var branchTag = ev.BranchId == "main" ? "主线" : $"IF·{branchMap.GetValueOrDefault(ev.BranchId, "分支")}";
                var dateText = ev.FormatDateForCalendar(activeCal);
                sb.AppendLine($"### [{branchTag}] {dateText} — {ev.Title}（{ev.Importance}）");
                if (!string.IsNullOrWhiteSpace(ev.MapLocationName))
                    sb.AppendLine($"- **发生地点**：{ev.MapLocationName}");
                if (!string.IsNullOrWhiteSpace(ev.Summary))
                    sb.AppendLine($"> {ev.Summary}");
                if (!string.IsNullOrWhiteSpace(ev.Details))
                    sb.AppendLine($"\n{ev.Details}");
                sb.AppendLine();
            }
        }

        if (world.Maps.Count > 0)
        {
            sb.AppendLine("---");
            sb.AppendLine("## 手绘舆图与生态联动");
            sb.AppendLine();
            foreach (var map in world.Maps)
            {
                var crumbs = MapLinkService.BuildBreadcrumbChain(world, map);
                sb.AppendLine($"### {map.Name}{(crumbs.Count > 1 ? $"（层级：{string.Join(" › ", crumbs.Select(m => m.Name))}）" : "")}");
                if (map.Territories.Count > 0)
                    sb.AppendLine($"- **势力疆域**：{string.Join("、", map.Territories.Select(t => t.Name))}");
                var linkedLocs = MapLinkService.GetLocationsOnMap(world, map, onlyLinked: true)
                    .Where(l => l.ElementKind != "territory")
                    .ToList();
                if (linkedLocs.Count > 0)
                    sb.AppendLine($"- **已联动地点**：{string.Join("、", linkedLocs.Select(l => l.DisplayName).Distinct())}");
                sb.AppendLine();
            }
        }

        File.WriteAllText(outputPath, sb.ToString(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: true));
    }

    private static string SafeCell(string? value)
        => string.IsNullOrWhiteSpace(value) ? "—" : value.Replace("|", "｜").Replace("\r", " ").Replace("\n", " ");

    public static WorldProject CreateSampleWorld() => SampleWorldBuilder.Build();
}
