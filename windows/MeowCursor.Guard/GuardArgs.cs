using System.Globalization;

namespace MeowCursor.Guard;

public enum GuardMode
{
    /// <summary>Start a second copy that watches, then leave. See <see cref="Program"/>.</summary>
    Detach,
    Watch,

    /// <summary>Only give the cursor back. For people whose cursor is already gone.</summary>
    Restore,
}

public sealed record GuardArgs(GuardMode Mode, int MainProcess, nint MainWindow)
{
    private const string DetachFlag = "--detach", WatchFlag = "--watch", RestoreFlag = "--restore";

    public string[] ToArguments() => Mode switch
    {
        GuardMode.Restore => [RestoreFlag],
        _ => [Mode == GuardMode.Watch ? WatchFlag : DetachFlag, Text(MainProcess), Text(MainWindow)],
    };

    /// <summary>Returns null when the arguments make no sense.</summary>
    public static GuardArgs? Parse(string[] args)
    {
        if (args is [RestoreFlag]) return new GuardArgs(GuardMode.Restore, 0, 0);
        if (args is not [DetachFlag or WatchFlag, var process, var window]) return null;
        if (!int.TryParse(process, NumberStyles.None, CultureInfo.InvariantCulture, out var pid) || pid == 0) return null;
        if (!long.TryParse(window, NumberStyles.None, CultureInfo.InvariantCulture, out var handle) || handle == 0) return null;
        return new GuardArgs(args[0] == WatchFlag ? GuardMode.Watch : GuardMode.Detach, pid, (nint)handle);
    }

    private static string Text(long value) => value.ToString(CultureInfo.InvariantCulture);
}
