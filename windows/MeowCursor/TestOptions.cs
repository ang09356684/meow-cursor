using System.Globalization;

namespace MeowCursor;

/// <summary>Switches on the command line. All but one are for automatic tests; people never need them.</summary>
/// <param name="HangAfter">Stop answering after this time, to see whether the guard notices.</param>
/// <param name="KeepCursor">Never hide the system cursor.</param>
/// <param name="LogModes">Write every change of the cat's motion to the log.</param>
/// <param name="DataFolder">Keep settings and cats somewhere else, so a test never touches the ones of the user.</param>
/// <param name="Dark">The control panel is dark, whatever Windows says.</param>
/// <param name="WithoutCard">Draw as if there was no graphics card, to see how much work that is.</param>
/// <param name="AtSignIn">Windows opened the program, not a person: see <see cref="StartupEntry"/>.</param>
internal sealed record TestOptions(TimeSpan? HangAfter = null, bool KeepCursor = false, bool LogModes = false, string? DataFolder = null, bool Dark = false, bool WithoutCard = false, bool AtSignIn = false)
{
    private const string HangFlag = "--test-hang-after", KeepFlag = "--test-keep-cursor", ModesFlag = "--test-log-modes", DataFlag = "--test-data", DarkFlag = "--test-dark", CardFlag = "--test-without-card";

    /// <summary>The options, and everything else, which are files to open.</summary>
    public static (TestOptions Options, IReadOnlyList<string> Files) Parse(IReadOnlyList<string> args)
    {
        var options = new TestOptions();
        var rest = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == KeepFlag) options = options with { KeepCursor = true };
            else if (args[i] == StartupEntry.Flag) options = options with { AtSignIn = true };
            else if (args[i] == CardFlag) options = options with { WithoutCard = true };
            else if (args[i] == DarkFlag) options = options with { Dark = true };
            else if (args[i] == ModesFlag) options = options with { LogModes = true };
            else if (args[i] == DataFlag && i + 1 < args.Count) options = options with { DataFolder = args[++i] };
            else if (args[i] == HangFlag && i + 1 < args.Count
                && double.TryParse(args[i + 1], NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds))
            {
                options = options with { HangAfter = TimeSpan.FromSeconds(seconds) };
                i++;
            }
            else rest.Add(args[i]);
        }
        return (options, rest);
    }
}
