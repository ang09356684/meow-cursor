using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.RemoteDesktop;
using Windows.Win32.System.StationsAndDesktops;
using Windows.Win32.UI.HiDpi;
using Windows.Win32.UI.Shell;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MeowCursor.Desktop;

/// <summary>
/// Asks Windows what is going on. Always asks for the current state instead of trusting notifications,
/// so a missed one cannot leave the cursor hidden. Same rule as docs/08_desktop.md.
/// </summary>
internal static unsafe class SystemProbe
{
    private const uint NormalBand = 1;   // ZBID_DESKTOP: where ordinary and topmost windows live
    private static readonly delegate* unmanaged[Stdcall]<HWND, uint*, int> GetWindowBand = FindGetWindowBand();

    /// <summary>True for a permission prompt or the sign-in screen: Windows switched to a desktop this program cannot draw on.</summary>
    public static bool IsSecureDesktop()
    {
        var input = PInvoke.OpenInputDesktop(default, false, DESKTOP_ACCESS_FLAGS.DESKTOP_READOBJECTS);
        if (input.IsNull) return true;
        try
        {
            var own = PInvoke.GetThreadDesktop(PInvoke.GetCurrentThreadId());
            return NameOf(input) != NameOf(own);
        }
        finally
        {
            PInvoke.CloseDesktop(input);
        }
    }

    /// <summary>True when the session is locked, or when another user is at the screen.</summary>
    public static bool IsSessionLocked()
    {
        if (!PInvoke.WTSQuerySessionInformation(HANDLE.Null, PInvoke.WTS_CURRENT_SESSION, WTS_INFO_CLASS.WTSSessionInfoEx, out var buffer, out var bytes)) return false;
        try
        {
            if (bytes < sizeof(WTSINFOEXW)) return false;
            var info = ((WTSINFOEXW*)buffer.Value)->Data.WTSInfoExLevel1;
            return info.SessionState != WTS_CONNECTSTATE_CLASS.WTSActive || (uint)info.SessionFlags == PInvoke.WTS_SESSIONSTATE_LOCK;
        }
        finally
        {
            PInvoke.WTSFreeMemory(buffer.Value);
        }
    }

    public static bool IsExclusiveFullscreen() =>
        PInvoke.SHQueryUserNotificationState(out var state).Succeeded && state == QUERY_USER_NOTIFICATION_STATE.QUNS_RUNNING_D3D_FULL_SCREEN;

    /// <summary>The raw flags of CURSORINFO: 0 hidden, 1 showing, 2 put away because of touch or pen.</summary>
    public static CURSORINFO_FLAGS CursorFlags()
    {
        var info = new CURSORINFO { cbSize = (uint)sizeof(CURSORINFO) };
        return PInvoke.GetCursorInfo(ref info) ? info.flags : CURSORINFO_FLAGS.CURSOR_SHOWING;
    }

    public static bool IsTouchInput() => CursorFlags().HasFlag(CURSORINFO_FLAGS.CURSOR_SUPPRESSED);

    /// <summary>
    /// True when the window under the pointer belongs to a layer above every topmost window, such as the Start menu
    /// or the notification centre. The cat cannot be drawn over those.
    /// </summary>
    public static bool IsCovered(PixelPoint pointer)
    {
        if (GetWindowBand is null) return false;
        var window = PInvoke.GetAncestor(PInvoke.WindowFromPoint(new System.Drawing.Point(pointer.X, pointer.Y)), GET_ANCESTOR_FLAGS.GA_ROOT);
        return !window.IsNull && BandOf(window) > NormalBand && !IsCloaked(window);
    }

    /// <summary>False when it is not known.</summary>
    public static bool IsInHigherLayer(HWND window) => GetWindowBand is not null && BandOf(window) > NormalBand;

    /// <summary>The scale of the monitor a point is on; 96 is 100%.</summary>
    public static uint DpiAt(PixelPoint p)
    {
        var monitor = PInvoke.MonitorFromPoint(new System.Drawing.Point(p.X, p.Y), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        return PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpi, out _).Succeeded ? dpi : 96;
    }

    /// <summary>How many seconds the desktop shows one picture.</summary>
    public static double? RefreshPeriod()
    {
        var timing = new DWM_TIMING_INFO { cbSize = (uint)sizeof(DWM_TIMING_INFO) };
        if (PInvoke.DwmGetCompositionTimingInfo(HWND.Null, &timing).Failed || timing.rateRefresh.uiNumerator == 0) return null;
        return Math.Clamp(timing.rateRefresh.uiDenominator / (double)timing.rateRefresh.uiNumerator, 0.001, 0.1);
    }

    private static uint BandOf(HWND window)
    {
        uint band = 0;
        return GetWindowBand(window, &band) != 0 ? band : 0;
    }

    /// <summary>Cloaked windows count as visible for most functions, but nothing of them is on the screen.</summary>
    private static bool IsCloaked(HWND window)
    {
        uint cloaked = 0;
        return PInvoke.DwmGetWindowAttribute(window, DWMWINDOWATTRIBUTE.DWMWA_CLOAKED, &cloaked, sizeof(uint)).Succeeded && cloaked != 0;
    }

    private static string NameOf(HDESK desktop)
    {
        const int capacity = 64;
        var name = stackalloc char[capacity];
        uint needed;
        var ok = PInvoke.GetUserObjectInformation((HANDLE)desktop.Value, USER_OBJECT_INFORMATION_INDEX.UOI_NAME, name, (capacity - 1) * sizeof(char), &needed);
        return ok ? new string(name) : "";
    }

    /// <summary>Not documented, so it may be missing one day. Without it the cat simply stays below those windows.</summary>
    private static delegate* unmanaged[Stdcall]<HWND, uint*, int> FindGetWindowBand() =>
        NativeLibrary.TryGetExport(NativeLibrary.Load("user32.dll"), "GetWindowBand", out var address)
            ? (delegate* unmanaged[Stdcall]<HWND, uint*, int>)address
            : null;
}
