using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Media;

namespace StarAtlas.Services;

public sealed record LanguageOption(string Code, string NativeName, string EnglishName, string Subtitle);

/// <summary>
/// Multi-language localization service supporting 5 curated languages:
/// zh-CN (Simplified Chinese), zh-TW (Traditional Chinese), en-US (English),
/// ja-JP (Japanese), and ko-KR (Korean).
/// </summary>
public static partial class Loc
{
    public static readonly IReadOnlyList<LanguageOption> SupportedLanguages =
    [
        new("zh-CN", "简体中文", "Simplified Chinese", "默认源语言 · 完整精校"),
        new("zh-TW", "繁體中文", "Traditional Chinese", "正體中文 · 術語精校"),
        new("en-US", "English", "English", "Worldbuilding & OC Terminology"),
        new("ja-JP", "日本語", "Japanese", "創作・世界観設定用語対応"),
        new("ko-KR", "한국어", "Korean", "창작·세계관 설정 용어 지원")
    ];

    public static string CurrentLanguage { get; private set; } = "zh-CN";

    public static event Action? LanguageChanged;

    public static string NormalizeLanguage(string? code)
    {
        if (string.IsNullOrWhiteSpace(code)) return "zh-CN";
        return code.Trim() switch
        {
            "zh-CN" or "zh-Hans" or "zh" => "zh-CN",
            "zh-TW" or "zh-Hant" or "zh-HK" => "zh-TW",
            "en-US" or "en" or "en-GB" => "en-US",
            "ja-JP" or "ja" => "ja-JP",
            "ko-KR" or "ko" => "ko-KR",
            _ => "zh-CN"
        };
    }

    public static void SetLanguage(string? code, bool notify = true)
    {
        var normalized = NormalizeLanguage(code);
        var changed = !string.Equals(CurrentLanguage, normalized, StringComparison.Ordinal);
        CurrentLanguage = normalized;

        ApplyTypographyForLanguage(normalized);

        if (notify && changed)
            LanguageChanged?.Invoke();
    }

    public static void ApplyTypographyForLanguage(string langCode)
    {
        var app = Application.Current;
        if (app?.Resources is null) return;

        var (bodyFont, displayFont) = langCode switch
        {
            "zh-TW" => ("Microsoft JhengHei UI, Segoe UI, PingFang TC", "PMingLiU, MingLiU, Microsoft JhengHei UI"),
            "en-US" => ("Segoe UI, Calibri, Microsoft YaHei UI", "Georgia, Cambria, Palatino Linotype, Segoe UI"),
            "ja-JP" => ("Yu Gothic UI, Meiryo UI, Segoe UI, Microsoft YaHei UI", "Yu Mincho, MS PMincho, Yu Gothic UI"),
            "ko-KR" => ("Malgun Gothic, Segoe UI, Microsoft YaHei UI", "Batang, Malgun Gothic, Segoe UI"),
            _ => ("Microsoft YaHei UI, Segoe UI, PingFang SC", "STZhongsong, SimSun, Microsoft YaHei UI")
        };

        app.Resources["FontBody"] = new FontFamily(bodyFont);
        app.Resources["FontDisplay"] = new FontFamily(displayFont);
    }

    private static IReadOnlyDictionary<string, string>? GetActiveDictionary() => CurrentLanguage switch
    {
        "zh-TW" => ZhTwMap,
        "en-US" => EnUsMap,
        "ja-JP" => JaJpMap,
        "ko-KR" => KoKrMap,
        _ => null
    };

    /// <summary>
    /// Translate an exact Simplified Chinese UI string into the active language.
    /// Returns the original text untouched when not in the curated UI dictionary (safe for user data).
    /// </summary>
    public static string Tr(string? zhText)
    {
        if (string.IsNullOrEmpty(zhText)) return zhText ?? string.Empty;
        var dict = GetActiveDictionary();
        if (dict is null) return zhText;

        // 1. Exact direct lookup (fast path)
        if (dict.TryGetValue(zhText, out var direct))
            return direct;

        // 2. Normalize CRLF -> LF for multiline XAML strings
        if (zhText.Contains('\r'))
        {
            var normalized = zhText.Replace("\r\n", "\n");
            if (dict.TryGetValue(normalized, out var normHit))
                return normHit;
        }

        // 3. Preserve leading/trailing whitespace if core matches
        var trimmed = zhText.Trim();
        if (trimmed.Length != zhText.Length && dict.TryGetValue(trimmed, out var trimHit))
        {
            int lead = zhText.Length - zhText.TrimStart().Length;
            int trail = zhText.Length - zhText.TrimEnd().Length;
            return zhText[..lead] + trimHit + (trail > 0 ? zhText[^trail..] : string.Empty);
        }

        // 4. Dynamic parameterized UI pattern fallback
        if (TryTranslateDynamicPattern(zhText, out var dynamicHit))
            return dynamicHit;

        // 5. Line-by-line fallback for multi-line bullet blocks
        if (zhText.Contains('\n'))
        {
            var lines = zhText.Replace("\r\n", "\n").Split('\n');
            bool anyChanged = false;
            for (int i = 0; i < lines.Length; i++)
            {
                if (dict.TryGetValue(lines[i], out var lineHit))
                {
                    lines[i] = lineHit;
                    anyChanged = true;
                }
            }
            if (anyChanged) return string.Join("\n", lines);
        }

        return zhText;
    }

    /// <summary>
    /// Translate a composite format template and format it with arguments.
    /// </summary>
    public static string F(string zhFormat, params object[] args)
    {
        var template = Tr(zhFormat);
        try
        {
            return string.Format(template, args);
        }
        catch
        {
            return string.Format(zhFormat, args);
        }
    }

    private static readonly Regex RxCountStamps = new(@"^共 (\d+) 枚$", RegexOptions.Compiled);
    private static readonly Regex RxCountPlaces = new(@"^(\d+) 处$", RegexOptions.Compiled);
    private static readonly Regex RxGraphStats = new(@"^✦ (\d+) 人物 · (\d+) 关系$", RegexOptions.Compiled);
    private static readonly Regex RxTourStep = new(@"^新手导览 · (\d+) / (\d+)$", RegexOptions.Compiled);

    private static bool TryTranslateDynamicPattern(string text, out string result)
    {
        var m = RxCountStamps.Match(text);
        if (m.Success)
        {
            result = F("共 {0} 枚", m.Groups[1].Value);
            return true;
        }

        m = RxCountPlaces.Match(text);
        if (m.Success)
        {
            result = F("{0} 处", m.Groups[1].Value);
            return true;
        }

        m = RxGraphStats.Match(text);
        if (m.Success)
        {
            result = F("✦ {0} 人物 · {1} 关系", m.Groups[1].Value, m.Groups[2].Value);
            return true;
        }

        m = RxTourStep.Match(text);
        if (m.Success)
        {
            result = F("新手导览 · {0} / {1}", m.Groups[1].Value, m.Groups[2].Value);
            return true;
        }

        result = text;
        return false;
    }
}
