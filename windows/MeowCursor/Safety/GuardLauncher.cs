using System.ComponentModel;
using System.Diagnostics;
using MeowCursor.Guard;

namespace MeowCursor.Safety;

/// <summary>Starts MeowCursor.Guard.exe and finds the copy that stays.</summary>
internal sealed class GuardLauncher(nint window) : IGuardLauncher
{
    private static readonly string GuardPath = Path.Combine(AppContext.BaseDirectory, GuardProtocol.ExeName);

    private sealed class Running(Process process) : IGuardProcess
    {
        public bool HasExited => process.HasExited;
        public void Dispose() => process.Dispose();
    }

    /// <summary>On another thread: starting a program takes long enough to make the cat stutter.</summary>
    public void Launch() => Task.Run(() =>
    {
        try
        {
            var args = new GuardArgs(GuardMode.Detach, Environment.ProcessId, window).ToArguments();
            using var launcher = Process.Start(new ProcessStartInfo(GuardPath, args) { UseShellExecute = false });
        }
        catch (Exception e) when (e is Win32Exception or FileNotFoundException or InvalidOperationException)
        {
            // GuardLink tries again and gives up after a few times; the cursor stays visible meanwhile.
            Log.Write("could not start the guard", e);
        }
    });

    public IGuardProcess? Find(int processId)
    {
        Process? found = null;
        try
        {
            found = Process.GetProcessById(processId);
            if (string.Equals(found.MainModule?.FileName, GuardPath, StringComparison.OrdinalIgnoreCase) && !found.HasExited)
                return new Running(found);
        }
        catch (Exception e) when (e is ArgumentException or Win32Exception or InvalidOperationException)
        {
            Log.Write("could not open the guard process", e);
        }
        found?.Dispose();
        return null;
    }
}
