using System.IO;
using System.Text;
using System.Text.Encodings.Web;
using System.Text.Json;
using StarAtlas.Models;

namespace StarAtlas.Services;

public class AppSettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,
        PropertyNameCaseInsensitive = true
    };

    public string AppConfigDirectory { get; }
    public string SettingsFilePath { get; }
    public string DefaultWorldsDirectory { get; }
    public AppSettings Settings { get; private set; }

    public AppSettingsService(string? configDirectoryOverride = null)
    {
        AppConfigDirectory = !string.IsNullOrWhiteSpace(configDirectoryOverride)
            ? configDirectoryOverride
            : ResolveConfigDirectory();

        Directory.CreateDirectory(AppConfigDirectory);
        SettingsFilePath = Path.Combine(AppConfigDirectory, "settings.json");
        DefaultWorldsDirectory = Path.Combine(AppConfigDirectory, "Worlds");
        Settings = LoadSettings();
    }

    private static string ResolveConfigDirectory()
    {
        var envOverride = Environment.GetEnvironmentVariable("STARATLAS_CONFIG_DIR");
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(envOverride))
            candidates.Add(envOverride);

        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "StarAtlas"));
        candidates.Add(Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "StarAtlas"));
        candidates.Add(Path.Combine(AppContext.BaseDirectory, "UserData"));

        foreach (var dir in candidates)
        {
            if (string.IsNullOrWhiteSpace(dir)) continue;
            try
            {
                Directory.CreateDirectory(dir);
                var probe1 = Path.Combine(dir, $".probe_{Guid.NewGuid():N}.tmp");
                var probe2 = Path.Combine(dir, $".probe_{Guid.NewGuid():N}.ok");
                File.WriteAllText(probe1, "ok");
                File.Move(probe1, probe2, overwrite: true);
                File.Delete(probe2);
                return dir;
            }
            catch
            {
                // Try next fully writable location
            }
        }

        return Path.Combine(Path.GetTempPath(), "StarAtlas");
    }

    public string GetActiveWorldsDirectory()
    {
        if (!string.IsNullOrWhiteSpace(Settings.CustomDataDirectory))
        {
            try
            {
                Directory.CreateDirectory(Settings.CustomDataDirectory);
                return Settings.CustomDataDirectory;
            }
            catch
            {
                // Fallback to default user directory if custom drive/path is unavailable
            }
        }

        Directory.CreateDirectory(DefaultWorldsDirectory);
        return DefaultWorldsDirectory;
    }

    public bool IsUsingDefaultDirectory =>
        string.IsNullOrWhiteSpace(Settings.CustomDataDirectory) ||
        PathsEqual(GetActiveWorldsDirectory(), DefaultWorldsDirectory);

    public static string NormalizePath(string path)
    {
        try
        {
            return Path.GetFullPath(path)
                .TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
        }
        catch
        {
            return path.Trim();
        }
    }

    public static bool PathsEqual(string a, string b) =>
        string.Equals(NormalizePath(a), NormalizePath(b), StringComparison.OrdinalIgnoreCase);

    private AppSettings LoadSettings()
    {
        if (!File.Exists(SettingsFilePath))
            return new AppSettings();

        try
        {
            var json = File.ReadAllText(SettingsFilePath, Encoding.UTF8);
            return JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
        }
        catch
        {
            try
            {
                var corruptPath = SettingsFilePath + $".corrupted_{DateTime.Now:yyyyMMdd_HHmmss}";
                File.Copy(SettingsFilePath, corruptPath, overwrite: true);
            }
            catch { }
            return new AppSettings();
        }
    }

    public void SaveSettings()
    {
        try
        {
            Directory.CreateDirectory(AppConfigDirectory);
            var json = JsonSerializer.Serialize(Settings, JsonOptions);
            WorldStorageService.WriteAllTextAtomic(SettingsFilePath, json);
        }
        catch
        {
            // Keep settings persistence non-fatal
        }
    }
}
