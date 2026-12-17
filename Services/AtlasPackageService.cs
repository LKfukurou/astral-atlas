using System.IO;
using System.IO.Compression;
using System.Runtime.InteropServices;
using System.Text;
using System.Text.Json;
using Microsoft.Win32;
using StarAtlas.Models;

namespace StarAtlas.Services;

public static class AtlasPackageService
{
    private static readonly HashSet<string> PreCompressedExts = new(StringComparer.OrdinalIgnoreCase)
    {
        ".png", ".jpg", ".jpeg", ".webp", ".gif", ".zip", ".7z"
    };

    public static void ExportSingleWorld(WorldStorageService storage, WorldProject world, string outputPath)
    {
        storage.SaveWorld(world, allowAutoBackup: false);
        ExportWorldsInternal(storage, [world], outputPath, "SingleWorld");
    }

    public static void ExportAllWorlds(WorldStorageService storage, IEnumerable<WorldProject> worlds, string outputPath)
    {
        var list = worlds.ToList();
        if (list.Count == 0)
            throw new InvalidOperationException("当前没有可导出的世界观项目。");

        foreach (var w in list)
            storage.SaveWorld(w, allowAutoBackup: false);

        ExportWorldsInternal(storage, list, outputPath, list.Count == 1 ? "SingleWorld" : "FullLibrary");
    }

    private static void ExportWorldsInternal(
        WorldStorageService storage,
        IReadOnlyList<WorldProject> worlds,
        string outputPath,
        string packageType)
    {
        if (!outputPath.EndsWith(AppVersionInfo.AtlasExtension, StringComparison.OrdinalIgnoreCase))
            outputPath += AppVersionInfo.AtlasExtension;

        var parentDir = Path.GetDirectoryName(outputPath);
        if (!string.IsNullOrWhiteSpace(parentDir))
            Directory.CreateDirectory(parentDir);

        var tempPath = outputPath + ".tmp";
        if (File.Exists(tempPath))
            File.Delete(tempPath);

        try
        {
            var manifest = new AtlasPackageManifest
            {
                Format = AtlasPackageManifest.ExpectedFormat,
                FormatVersion = AtlasPackageManifest.CurrentFormatVersion,
                PackageType = packageType,
                AppVersion = AppVersionInfo.CurrentVersion,
                ExportedAt = DateTime.Now,
                WorldCount = worlds.Count
            };

            using (var fs = new FileStream(tempPath, FileMode.Create, FileAccess.ReadWrite, FileShare.None))
            using (var archive = new ZipArchive(fs, ZipArchiveMode.Create, leaveOpen: false, Encoding.UTF8))
            {
                foreach (var world in worlds)
                {
                    var folderName = $"worlds/{SanitizeZipSegment(world.Id)}";
                    var worldDir = storage.GetWorldDirectory(world.Id);
                    var jsonPath = Path.Combine(worldDir, "world.json");

                    // Always serialize fresh JSON to ensure latest in-memory state
                    var worldJson = File.Exists(jsonPath)
                        ? File.ReadAllText(jsonPath, Encoding.UTF8)
                        : JsonSerializer.Serialize(world, WorldStorageService.JsonOptions);

                    AddTextEntry(archive, $"{folderName}/world.json", worldJson);

                    int imageCount = 0;
                    var imgDir = Path.Combine(worldDir, "images");
                    if (Directory.Exists(imgDir))
                    {
                        foreach (var imgFile in Directory.GetFiles(imgDir))
                        {
                            var fileName = Path.GetFileName(imgFile);
                            var ext = Path.GetExtension(fileName);
                            var level = PreCompressedExts.Contains(ext)
                                ? CompressionLevel.NoCompression
                                : CompressionLevel.Optimal;

                            archive.CreateEntryFromFile(imgFile, $"{folderName}/images/{fileName}", level);
                            imageCount++;
                        }
                    }

                    manifest.Worlds.Add(new AtlasPackageWorldSummary
                    {
                        Id = world.Id,
                        Name = world.Name,
                        Genre = world.Genre,
                        SchemaVersion = world.SchemaVersion,
                        CharacterCount = world.Characters.Count,
                        LoreCount = world.LoreEntries.Count,
                        EventCount = world.TimelineEvents.Count,
                        MapCount = world.Maps.Count,
                        ImageCount = imageCount,
                        FolderName = folderName
                    });
                }

                var manifestJson = JsonSerializer.Serialize(manifest, WorldStorageService.JsonOptions);
                AddTextEntry(archive, "manifest.json", manifestJson);
            }

            File.Move(tempPath, outputPath, overwrite: true);
        }
        catch
        {
            try { if (File.Exists(tempPath)) File.Delete(tempPath); } catch { }
            throw;
        }
    }

    public static AtlasPackageManifest InspectPackage(WorldStorageService storage, string atlasFilePath)
    {
        if (!File.Exists(atlasFilePath))
            throw new FileNotFoundException("找不到指定的 .atlas 档案文件。", atlasFilePath);

        using var fs = new FileStream(atlasFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var archive = new ZipArchive(fs, ZipArchiveMode.Read, leaveOpen: false, Encoding.UTF8);

        AtlasPackageManifest manifest;
        var manifestEntry = archive.GetEntry("manifest.json");

        if (manifestEntry is not null)
        {
            using var reader = new StreamReader(manifestEntry.Open(), Encoding.UTF8);
            var text = reader.ReadToEnd();
            manifest = JsonSerializer.Deserialize<AtlasPackageManifest>(text, WorldStorageService.JsonOptions)
                       ?? throw new InvalidDataException("档案包 manifest.json 格式无效。");

            if (!string.Equals(manifest.Format, AtlasPackageManifest.ExpectedFormat, StringComparison.OrdinalIgnoreCase))
                throw new InvalidDataException("该文件不是有效的星图 .atlas 世界档案包。");
        }
        else
        {
            // Fallback: allow importing archives containing world.json directly
            manifest = BuildFallbackManifest(archive);
        }

        foreach (var w in manifest.Worlds)
        {
            var localJson = Path.Combine(storage.GetWorldDirectory(w.Id), "world.json");
            w.ExistsLocally = !string.IsNullOrWhiteSpace(w.Id) && File.Exists(localJson);
        }

        manifest.WorldCount = manifest.Worlds.Count;
        return manifest;
    }

    public static AtlasImportResult ImportPackage(
        WorldStorageService storage,
        string atlasFilePath,
        AtlasImportConflictMode conflictMode)
    {
        var manifest = InspectPackage(storage, atlasFilePath);
        if (manifest.Worlds.Count == 0)
            throw new InvalidDataException("该 .atlas 档案包中未包含任何世界观数据。");

        var result = new AtlasImportResult();
        var existingNames = LoadExistingWorldNames(storage);

        using var fs = new FileStream(atlasFilePath, FileMode.Open, FileAccess.Read, FileShare.Read);
        using var archive = new ZipArchive(fs, ZipArchiveMode.Read, leaveOpen: false, Encoding.UTF8);

        foreach (var summary in manifest.Worlds)
        {
            var folderPrefix = summary.FolderName.TrimEnd('/');
            var worldJsonEntryPath = string.IsNullOrWhiteSpace(folderPrefix)
                ? "world.json"
                : $"{folderPrefix}/world.json";

            var jsonEntry = FindEntryIgnoreCase(archive, worldJsonEntryPath);
            if (jsonEntry is null)
            {
                result.Warnings.Add($"跳过「{summary.Name}」：档案中缺少 world.json。");
                continue;
            }

            string jsonText;
            using (var sr = new StreamReader(jsonEntry.Open(), Encoding.UTF8))
                jsonText = sr.ReadToEnd();

            var world = JsonSerializer.Deserialize<WorldProject>(jsonText, WorldStorageService.JsonOptions);
            if (world is null)
            {
                result.Warnings.Add($"跳过「{summary.Name}」：world.json 解析失败。");
                continue;
            }

            if (string.IsNullOrWhiteSpace(world.Id))
                world.Id = string.IsNullOrWhiteSpace(summary.Id) ? Guid.NewGuid().ToString("N") : summary.Id;

            var localJsonPath = Path.Combine(storage.GetWorldDirectory(world.Id), "world.json");
            bool existsLocally = File.Exists(localJsonPath);

            if (existsLocally)
            {
                if (conflictMode == AtlasImportConflictMode.SkipExisting)
                {
                    result.SkippedCount++;
                    continue;
                }

                if (conflictMode == AtlasImportConflictMode.ImportAsCopy)
                {
                    world.Id = Guid.NewGuid().ToString("N");
                    world.Name = MakeUniqueImportedName(world.Name, existingNames);
                    existingNames.Add(world.Name);
                    result.CopiedCount++;
                }
                else if (conflictMode == AtlasImportConflictMode.OverwriteExisting)
                {
                    // Always take a safety snapshot of the existing world before overwriting
                    storage.CreateRawBackupFile(world.Id, localJsonPath, "pre_import");
                    result.OverwrittenCount++;
                }
            }
            else
            {
                existingNames.Add(world.Name);
            }

            var targetWorldDir = storage.GetWorldDirectory(world.Id);
            var targetImgDir = storage.GetImagesDirectory(world.Id);
            Directory.CreateDirectory(targetWorldDir);
            Directory.CreateDirectory(targetImgDir);

            // Extract images belonging to this world safely (with Zip-Slip guard)
            var imgPrefix = string.IsNullOrWhiteSpace(folderPrefix)
                ? "images/"
                : $"{folderPrefix}/images/";

            foreach (var entry in archive.Entries)
            {
                if (string.IsNullOrEmpty(entry.Name)) continue; // folder entry
                var normalizedEntry = entry.FullName.Replace('\\', '/');
                if (!normalizedEntry.StartsWith(imgPrefix, StringComparison.OrdinalIgnoreCase)) continue;

                var safeFileName = Path.GetFileName(normalizedEntry);
                if (string.IsNullOrWhiteSpace(safeFileName) || safeFileName.Contains(".."))
                    continue;

                var destPath = Path.Combine(targetImgDir, safeFileName);
                var fullDest = Path.GetFullPath(destPath);
                var fullRoot = Path.GetFullPath(targetImgDir);
                if (!fullDest.StartsWith(fullRoot, StringComparison.OrdinalIgnoreCase))
                    continue;

                entry.ExtractToFile(fullDest, overwrite: true);
            }

            // Run schema migration so older .atlas files upgrade cleanly to current version
            storage.MigrateIfNeeded(world, string.Empty);
            storage.SaveWorld(world, allowAutoBackup: false);
            result.ImportedWorlds.Add(world);
        }

        storage.SettingsService.Settings.HasInitializedSampleWorld = true;
        storage.SettingsService.SaveSettings();

        return result;
    }

    private static AtlasPackageManifest BuildFallbackManifest(ZipArchive archive)
    {
        var manifest = new AtlasPackageManifest
        {
            PackageType = "SingleWorld",
            AppVersion = "未知版本",
            ExportedAt = DateTime.Now
        };

        foreach (var entry in archive.Entries)
        {
            var normalized = entry.FullName.Replace('\\', '/');
            if (!normalized.EndsWith("world.json", StringComparison.OrdinalIgnoreCase)) continue;
            if (normalized.Contains("/backups/", StringComparison.OrdinalIgnoreCase)) continue;

            try
            {
                using var sr = new StreamReader(entry.Open(), Encoding.UTF8);
                var w = JsonSerializer.Deserialize<WorldProject>(sr.ReadToEnd(), WorldStorageService.JsonOptions);
                if (w is null) continue;

                var folder = normalized.Length > "world.json".Length
                    ? normalized[..^"/world.json".Length]
                    : string.Empty;

                manifest.Worlds.Add(new AtlasPackageWorldSummary
                {
                    Id = string.IsNullOrWhiteSpace(w.Id) ? Guid.NewGuid().ToString("N") : w.Id,
                    Name = w.Name,
                    Genre = w.Genre,
                    SchemaVersion = w.SchemaVersion,
                    CharacterCount = w.Characters.Count,
                    LoreCount = w.LoreEntries.Count,
                    EventCount = w.TimelineEvents.Count,
                    MapCount = w.Maps.Count,
                    FolderName = folder
                });
            }
            catch { }
        }

        if (manifest.Worlds.Count > 1)
            manifest.PackageType = "FullLibrary";

        return manifest;
    }

    private static HashSet<string> LoadExistingWorldNames(WorldStorageService storage)
    {
        var names = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        if (!Directory.Exists(storage.RootDataDirectory)) return names;

        foreach (var dir in Directory.GetDirectories(storage.RootDataDirectory))
        {
            var jsonPath = Path.Combine(dir, "world.json");
            if (!File.Exists(jsonPath)) continue;
            try
            {
                using var doc = JsonDocument.Parse(File.ReadAllText(jsonPath, Encoding.UTF8));
                if (doc.RootElement.TryGetProperty("Name", out var prop) ||
                    doc.RootElement.TryGetProperty("name", out prop))
                {
                    var n = prop.GetString();
                    if (!string.IsNullOrWhiteSpace(n))
                        names.Add(n);
                }
            }
            catch { }
        }

        return names;
    }

    private static string MakeUniqueImportedName(string baseName, HashSet<string> existingNames)
    {
        var candidate = $"{baseName}（导入）";
        if (!existingNames.Contains(candidate))
            return candidate;

        int i = 2;
        while (existingNames.Contains($"{baseName}（导入 {i}）"))
            i++;
        return $"{baseName}（导入 {i}）";
    }

    private static ZipArchiveEntry? FindEntryIgnoreCase(ZipArchive archive, string path)
    {
        var target = path.Replace('\\', '/');
        return archive.Entries.FirstOrDefault(e =>
            string.Equals(e.FullName.Replace('\\', '/'), target, StringComparison.OrdinalIgnoreCase));
    }

    private static void AddTextEntry(ZipArchive archive, string entryPath, string text)
    {
        var entry = archive.CreateEntry(entryPath, CompressionLevel.Optimal);
        using var sw = new StreamWriter(entry.Open(), new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
        sw.Write(text);
    }

    private static string SanitizeZipSegment(string raw)
    {
        var sb = new StringBuilder();
        foreach (var ch in raw)
        {
            if (char.IsLetterOrDigit(ch) || ch is '_' or '-')
                sb.Append(ch);
        }
        return sb.Length > 0 ? sb.ToString() : Guid.NewGuid().ToString("N");
    }

    public static string SanitizeFileName(string raw, string fallback = "星图世界")
    {
        var invalid = Path.GetInvalidFileNameChars();
        var sb = new StringBuilder();
        foreach (var ch in raw)
        {
            if (!invalid.Contains(ch))
                sb.Append(ch);
        }
        var cleaned = sb.ToString().Trim();
        return string.IsNullOrWhiteSpace(cleaned) ? fallback : cleaned;
    }
}

public static class AtlasFileAssociationService
{
    private const string ProgId = "StarAtlas.Archive";

    [DllImport("shell32.dll")]
    private static extern void SHChangeNotify(int wEventId, uint uFlags, IntPtr dwItem1, IntPtr dwItem2);

    private const int ShcneAssocChanged = 0x08000000;

    public static string? GetCurrentExecutablePath()
    {
        var path = Environment.ProcessPath;
        if (string.IsNullOrWhiteSpace(path) || !path.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            return null;
        return path;
    }

    public static bool IsAssociatedWithCurrentExe()
    {
        try
        {
            var exe = GetCurrentExecutablePath();
            if (exe is null) return false;

            using var extKey = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{AppVersionInfo.AtlasExtension}");
            if (extKey?.GetValue(null) as string != ProgId)
                return false;

            using var cmdKey = Registry.CurrentUser.OpenSubKey($@"Software\Classes\{ProgId}\shell\open\command");
            var cmd = cmdKey?.GetValue(null) as string;
            return !string.IsNullOrWhiteSpace(cmd) &&
                   cmd.Contains(exe, StringComparison.OrdinalIgnoreCase);
        }
        catch
        {
            return false;
        }
    }

    public static void RegisterForCurrentUser()
    {
        var exe = GetCurrentExecutablePath()
                  ?? throw new InvalidOperationException("未能获取当前可执行文件路径。");

        using (var extKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{AppVersionInfo.AtlasExtension}"))
        {
            extKey.SetValue(null, ProgId);
            extKey.SetValue("Content Type", "application/vnd.staratlas.archive");
        }

        using (var progKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}"))
        {
            progKey.SetValue(null, "星图世界档案包 (.atlas)");
        }

        using (var iconKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}\DefaultIcon"))
        {
            iconKey.SetValue(null, $"\"{exe}\",0");
        }

        using (var cmdKey = Registry.CurrentUser.CreateSubKey($@"Software\Classes\{ProgId}\shell\open\command"))
        {
            cmdKey.SetValue(null, $"\"{exe}\" \"%1\"");
        }

        SHChangeNotify(ShcneAssocChanged, 0, IntPtr.Zero, IntPtr.Zero);
    }

    public static void UnregisterForCurrentUser()
    {
        try { Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{AppVersionInfo.AtlasExtension}", throwOnMissingSubKey: false); } catch { }
        try { Registry.CurrentUser.DeleteSubKeyTree($@"Software\Classes\{ProgId}", throwOnMissingSubKey: false); } catch { }
        SHChangeNotify(ShcneAssocChanged, 0, IntPtr.Zero, IntPtr.Zero);
    }
}
