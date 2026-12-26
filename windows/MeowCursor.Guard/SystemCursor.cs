using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MeowCursor.Guard;

/// <summary>
/// The only place that hides the system cursor or gives it back.
/// MagShowSystemCursor keeps no count, so the last call always wins.
/// </summary>
public static class SystemCursor
{
    /// <summary>The documentation does not say whether this belongs to the thread or the process, so every thread does it.</summary>
    private static readonly ThreadLocal<bool> Magnifier = new(StartMagnifier);
    private static int failures;

    public static bool Hide() => SetVisible(false);

    /// <summary>The quick way back, for short interruptions such as the Start menu.</summary>
    public static bool Show() => SetVisible(true);

    /// <summary>
    /// The thorough way back: show the cursor, then reload the user's own cursor images.
    /// The result is about the first part only, because nothing here ever replaces the images.
    /// </summary>
    public static unsafe bool Restore()
    {
        var shown = Show();
        if (!GuardNative.SystemParametersInfo(SYSTEM_PARAMETERS_INFO_ACTION.SPI_SETCURSORS, 0, null, 0))
            Log.Write($"SPI_SETCURSORS failed, error {Marshal.GetLastPInvokeError()}");
        return shown;
    }

    private static bool SetVisible(bool visible)
    {
        if (Magnifier.Value && GuardNative.MagShowSystemCursor(visible))
        {
            Interlocked.Exchange(ref failures, 0);
            return true;
        }
        // Callers try again many times a second; the first failure says enough.
        if (Interlocked.Increment(ref failures) == 1)
            Log.Write($"MagShowSystemCursor({visible}) failed, error {Marshal.GetLastPInvokeError()}");
        return false;
    }

    private static bool StartMagnifier()
    {
        if (GuardNative.MagInitialize()) return true;
        Log.Write($"MagInitialize failed, error {Marshal.GetLastPInvokeError()}");
        return false;
    }
}
