using MeowCursor.Guard;

namespace MeowCursor.Safety;

internal interface IGuardProcess : IDisposable
{
    bool HasExited { get; }
}

internal interface IGuardLauncher
{
    /// <summary>Returns at once. The guard reports when it is ready.</summary>
    void Launch();

    /// <summary>Null when the process is gone or is not our guard.</summary>
    IGuardProcess? Find(int processId);
}

/// <summary>
/// The main program's side of the guard: starts it, waits until it reports, and starts it again when it is gone.
/// Used from the desktop thread only. Times are in seconds.
/// </summary>
internal sealed class GuardLink(IGuardLauncher launcher) : IDisposable
{
    private const double ReportWithinSeconds = 6;

    private RestartPolicy restarts = new(Limit: 4, WindowSeconds: 60);
    private IGuardProcess? guard;
    private double startedAt = double.NegativeInfinity;

    public bool HotkeyTaken { get; private set; }

    /// <summary>The guard kept ending, so the cursor stays visible.</summary>
    public bool GaveUp { get; private set; }

    public bool IsReady => guard is { HasExited: false };

    /// <summary>Called often. Returns quickly.</summary>
    public void Check(double now)
    {
        if (IsReady || HotkeyTaken || GaveUp) return;
        if (guard is not null)
        {
            Log.Write("the guard is gone");
            guard.Dispose();
            guard = null;
            startedAt = double.NegativeInfinity;
        }
        if (now - startedAt < ReportWithinSeconds) return;
        if (!restarts.Allows(now))
        {
            GaveUp = true;
            Log.Write("the guard keeps ending, the cursor will not be hidden any more");
            return;
        }
        restarts = restarts.Record(now);
        startedAt = now;
        launcher.Launch();
    }

    /// <summary>Handles <see cref="GuardProtocol.ReadyMessage"/>.</summary>
    public void OnReport(int processId, GuardStatus status)
    {
        // Only one guard can own the hotkey. When one is working already, a second one failing means nothing.
        if (IsReady) return;
        if (status == GuardStatus.HotkeyTaken)
        {
            HotkeyTaken = true;
            return;
        }
        if (status != GuardStatus.Ready || launcher.Find(processId) is not { } found)
        {
            Log.Write("ignored a report that did not come from the guard");
            return;
        }
        guard?.Dispose();
        guard = found;
        HotkeyTaken = GaveUp = false;
        Log.Write($"guard ready, process {processId}");
    }

    public void Dispose() => guard?.Dispose();
}
