using System.Collections.ObjectModel;
using System.Text;

namespace MeowCursor.Core.Text;

/// <summary>Reads the .strings files of the Mac version: lines of "key" = "value"; with /* comments */ in between.</summary>
public static class StringsFile
{
    public static ReadOnlyDictionary<string, string> Parse(string text)
    {
        var table = new Dictionary<string, string>();
        var at = 0;
        while (SkipSpace(text, ref at))
        {
            var key = Quoted(text, ref at);
            Expect(text, ref at, '=');
            var value = Quoted(text, ref at);
            Expect(text, ref at, ';');
            table[key] = value;
        }
        return table.AsReadOnly();
    }

    /// <summary>False at the end of the file.</summary>
    private static bool SkipSpace(string text, ref int at)
    {
        while (at < text.Length)
        {
            if (char.IsWhiteSpace(text[at]) || text[at] == '\uFEFF') at++;
            else if (string.CompareOrdinal(text, at, "/*", 0, 2) == 0) at = After(text, "*/", at + 2);
            else if (string.CompareOrdinal(text, at, "//", 0, 2) == 0) at = After(text, "\n", at + 2);
            else return true;
        }
        return false;
    }

    private static int After(string text, string end, int from)
    {
        var found = text.IndexOf(end, from, StringComparison.Ordinal);
        return found < 0 ? text.Length : found + end.Length;
    }

    private static void Expect(string text, ref int at, char wanted)
    {
        if (!SkipSpace(text, ref at) || text[at] != wanted) throw Broken(at, $"'{wanted}'");
        at++;
    }

    private static string Quoted(string text, ref int at)
    {
        Expect(text, ref at, '"');
        var value = new StringBuilder();
        for (; at < text.Length; at++)
        {
            if (text[at] == '"')
            {
                at++;
                return value.ToString();
            }
            if (text[at] != '\\')
            {
                value.Append(text[at]);
                continue;
            }
            at++;
            if (at >= text.Length) break;
            value.Append(text[at] switch { 'n' => '\n', 't' => '\t', var other => other });
        }
        throw Broken(at, "the end of a text");
    }

    private static FormatException Broken(int at, string wanted) => new($"Expected {wanted} at character {at} of a .strings file.");
}
