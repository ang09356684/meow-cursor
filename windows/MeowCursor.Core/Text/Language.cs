namespace MeowCursor.Core.Text;

/// <summary>The languages of the user interface. <see cref="Chinese"/> is written with traditional characters.</summary>
public enum Language { Chinese, SimplifiedChinese, English, Japanese, Thai, Korean, Spanish }

public static class Languages
{
    public static IReadOnlyList<Language> All { get; } = [Language.Chinese, Language.SimplifiedChinese, Language.English, Language.Japanese, Language.Thai, Language.Korean, Language.Spanish];

    /// <summary>The name of the folder in locales/, and the value in the settings.</summary>
    public static string Code(this Language language) => language switch
    {
        Language.Chinese => "zh-Hant",
        Language.SimplifiedChinese => "zh-Hans",
        Language.English => "en",
        Language.Japanese => "ja",
        Language.Thai => "th",
        Language.Korean => "ko",
        Language.Spanish => "es",
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };

    /// <summary>In its own script, so people can find it even when they cannot read the current language.</summary>
    public static string OwnName(this Language language) => language switch
    {
        Language.Chinese => "繁體中文",
        Language.SimplifiedChinese => "简体中文",
        Language.English => "English",
        Language.Japanese => "日本語",
        Language.Thai => "ไทย",
        Language.Korean => "한국어",
        Language.Spanish => "Español",
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };

    public static Language? FromCode(string? code) => All.Cast<Language?>().FirstOrDefault(l => l!.Value.Code() == code);

    /// <summary>The first language of the user that exists here, or English. Chinese depends on the characters the user reads.</summary>
    public static Language Match(IEnumerable<string> preferred)
    {
        foreach (var wanted in preferred)
        {
            var parts = wanted.Split('-', '_');
            if (Is(parts[0], "zh")) return IsTraditional(parts) ? Language.Chinese : Language.SimplifiedChinese;
            foreach (var language in All)
                if (Is(parts[0], language.Code())) return language;
        }
        return Language.English;
    }

    /// <summary>The script says it, and without one the place: Taiwan, Hong Kong and Macao write traditional characters.</summary>
    private static bool IsTraditional(string[] parts)
    {
        if (parts.Any(p => Is(p, "Hans"))) return false;
        return parts.Any(p => Is(p, "Hant") || Is(p, "TW") || Is(p, "HK") || Is(p, "MO"));
    }

    private static bool Is(string part, string wanted) => string.Equals(part, wanted, StringComparison.OrdinalIgnoreCase);
}
