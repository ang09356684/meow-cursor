using System.Diagnostics;
using Windows.Win32.Foundation;

namespace MeowCursor.Guard;

internal static class Program
{
    private static int Main(string[] args)
    {
        switch (GuardArgs.Parse(args))
        {
            case { Mode: GuardMode.Watch } watch:
                return new Watcher(watch.MainProcess, new HWND(watch.MainWindow)).Run();
            case { Mode: GuardMode.Detach } detach:
                return Detach(detach);
            case { Mode: GuardMode.Restore }:
                return SystemCursor.Restore() ? 0 : 4;
            default:
                // Opened by hand: the one useful thing to do is to give the cursor back.
                Log.Write("bad arguments, only restoring the cursor");
                SystemCursor.Restore();
                return 1;
        }
    }

    /// <summary>
    /// Once this copy leaves, the watching copy has no parent any more, so "End process tree" in
    /// Task Manager ends the main program without taking the guard down with it.
    /// </summary>
    private static int Detach(GuardArgs args)
    {
        var exe = Path.Combine(AppContext.BaseDirectory, GuardProtocol.ExeName);
        using var watcher = Process.Start(new ProcessStartInfo(exe, (args with { Mode = GuardMode.Watch }).ToArguments()) { UseShellExecute = false });
        return watcher is null ? 5 : 0;
    }
}
