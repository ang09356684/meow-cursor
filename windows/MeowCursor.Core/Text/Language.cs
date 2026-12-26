namespace MeowCursor.Core.Text;

/// <summary>The languages of the user interface.</summary>
public enum Language { Chinese, English, Japanese, Thai, Korean, Spanish }

public static class Languages
{
    public static IReadOnlyList<Language> All { get; } = [Language.Chinese, Language.English, Language.Japanese, Language.Thai, Language.Korean, Language.Spanish];

    /// <summary>The name of the folder in locales/, and the value in the settings.</summary>
    public static string Code(this Language language) => language switch
    {
        Language.Chinese => "zh-Hant",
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
        Language.English => "English",
        Language.Japanese => "日本語",
        Language.Thai => "ไทย",
        Language.Korean => "한국어",
        Language.Spanish => "Español",
        _ => throw new ArgumentOutOfRangeException(nameof(language)),
    };

    public static Language? FromCode(string? code) => All.Cast<Language?>().FirstOrDefault(l => l!.Value.Code() == code);

    /// <summary>The first language of the user that exists here, or English. All kinds of Chinese get the traditional one.</summary>
    public static Language Match(IEnumerable<string> preferred)
    {
        foreach (var wanted in preferred)
            foreach (var language in All)
                if (string.Equals(Start(wanted), Start(language.Code()), StringComparison.OrdinalIgnoreCase)) return language;
        return Language.English;
    }

    private static string Start(string tag) => tag.Split('-', '_')[0];
}
