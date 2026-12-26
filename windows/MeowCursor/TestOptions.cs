using System.Globalization;

namespace MeowCursor;

/// <summary>Switches for automatic tests, given on the command line. People never need them.</summary>
/// <param name="HangAfter">Stop answering after this time, to see whether the guard notices.</param>
/// <param name="KeepCursor">Never hide the system cursor.</param>
/// <param name="LogModes">Write every change of the cat's motion to the log.</param>
internal sealed record TestOptions(TimeSpan? HangAfter = null, bool KeepCursor = false, bool LogModes = false)
{
    private const string HangFlag = "--test-hang-after", KeepFlag = "--test-keep-cursor", ModesFlag = "--test-log-modes";

    /// <summary>The options, and everything else, which are files to open.</summary>
    public static (TestOptions Options, IReadOnlyList<string> Files) Parse(IReadOnlyList<string> args)
    {
        var options = new TestOptions();
        var rest = new List<string>();
        for (var i = 0; i < args.Count; i++)
        {
            if (args[i] == KeepFlag) options = options with { KeepCursor = true };
            else if (args[i] == ModesFlag) options = options with { LogModes = true };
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
