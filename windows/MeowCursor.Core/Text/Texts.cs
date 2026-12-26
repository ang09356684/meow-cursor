using System.Collections.ObjectModel;
using System.Text;
using MeowCursor.Core.Coats;

namespace MeowCursor.Core.Text;

/// <summary>
/// The words of the user interface in one language. The translations are the ones of the Mac version, taken from locales/
/// when the program is built. A few sentences name places that only exist on a Mac; Text/windows has the words for those.
/// </summary>
public sealed class Texts
{
    private static readonly Dictionary<Language, Lazy<ReadOnlyDictionary<string, string>>> Tables =
        Languages.All.ToDictionary(l => l, l => new Lazy<ReadOnlyDictionary<string, string>>(() => Load(l)));

    public Texts(Language language) => Language = language;

    public Language Language { get; }

    /// <summary>A missing key shows itself, so it is easy to see what was forgotten.</summary>
    public string this[string key] => Find(key) ?? key;

    /// <summary>Fills the arguments into %@, or into %1$@, %2$@ when the order can change.</summary>
    public string Format(string key, params ReadOnlySpan<string> arguments)
    {
        var text = this[key];
        var result = new StringBuilder(text.Length + 16);
        var next = 0;
        for (var i = 0; i < text.Length; i++)
        {
            if (text[i] != '%') result.Append(text[i]);
            else if (Matches(text, i, "%@"))
            {
                result.Append(next < arguments.Length ? arguments[next++] : "");
                i += 1;
            }
            else if (i + 3 < text.Length && char.IsAsciiDigit(text[i + 1]) && Matches(text, i + 2, "$@"))
            {
                var index = text[i + 1] - '1';
                result.Append(index >= 0 && index < arguments.Length ? arguments[index] : "");
                i += 3;
            }
            else if (Matches(text, i, "%%"))
            {
                result.Append('%');
                i += 1;
            }
            else result.Append('%');
        }
        return result.ToString();
    }

    /// <summary>The name of a basic coat. Names given by the user are never translated.</summary>
    public string Kind(Coat template) => this[$"coat.{template.Id}"];

    /// <summary>The name of a switch. Cats made from photos can have their own ones.</summary>
    public string Marking(string group) => Find($"marking.{group}") ?? group;

    internal static IReadOnlyDictionary<string, string> Table(Language language) => Tables[language].Value;

    private string? Find(string key) => Table(Language).GetValueOrDefault(key) ?? Table(Language.Chinese).GetValueOrDefault(key);

    private static bool Matches(string text, int at, string part) => string.CompareOrdinal(text, at, part, 0, part.Length) == 0;

    private static ReadOnlyDictionary<string, string> Load(Language language)
    {
        var words = new Dictionary<string, string>(StringsFile.Parse(Read($"mac.{language.Code()}.strings")));
        foreach (var (key, value) in StringsFile.Parse(Read($"windows.{language.Code()}.strings"))) words[key] = value;
        return words.AsReadOnly();
    }

    private static string Read(string name)
    {
        using var stream = typeof(Texts).Assembly.GetManifestResourceStream(name) ?? throw new InvalidOperationException($"{name} is missing from the program.");
        using var reader = new StreamReader(stream, Encoding.UTF8);
        return reader.ReadToEnd();
    }
}
