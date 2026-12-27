using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.System.Power;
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
    private const uint DisplayRequired = 2;   // ES_DISPLAY_REQUIRED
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

    /// <summary>
    /// True when a video is played in full screen where the pointer is. Working in full screen does not count, so some program
    /// also has to ask Windows to keep the screen on. Windows does not say which one, so a full screen program also counts while
    /// a video plays elsewhere, in a meeting, or while a tool keeps the screen on all day.
    /// </summary>
    public static bool IsWatchingVideo()
    {
        if (!IsScreenKeptOn() || !PInvoke.GetCursorPos(out var pointer)) return false;
        var monitor = new MONITORINFO { cbSize = (uint)sizeof(MONITORINFO) };
        if (!PInvoke.GetMonitorInfo(PInvoke.MonitorFromPoint(pointer, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST), ref monitor)) return false;
        var screen = ToArea(monitor.rcMonitor);
        var window = PInvoke.WindowFromPoint(pointer);
        // A menu or the buttons of a player are small windows of their own, but they belong to the one with the video.
        return Fills(PInvoke.GetAncestor(window, GET_ANCESTOR_FLAGS.GA_ROOT)) || Fills(PInvoke.GetAncestor(window, GET_ANCESTOR_FLAGS.GA_ROOTOWNER));

        bool Fills(HWND w) => !w.IsNull && LookOf(w)?.Fills(screen) == true;
    }

    public static bool IsScreenKeptOn()
    {
        uint state = 0;
        return PInvoke.CallNtPowerInformation(POWER_INFORMATION_LEVEL.SystemExecutionState, null, 0, &state, sizeof(uint)).SeverityCode == NTSTATUS.Severity.Success
            && (state & DisplayRequired) != 0;
    }

    /// <summary>
    /// True while a file, a picture or a text is dragged. Nothing in Windows says so. But the picture that follows the pointer
    /// is a window of its own, and the program that drags holds the mouse with a window of a special kind.
    /// </summary>
    public static bool IsCarrying()
    {
        var info = new GUITHREADINFO { cbSize = (uint)sizeof(GUITHREADINFO) };
        if (PInvoke.GetGUIThreadInfo(0, ref info) && !info.hwndCapture.IsNull && KindOf(info.hwndCapture) == "CLIPBRDWNDCLASS") return true;
        var picture = PInvoke.FindWindow("SysDragImage", null);
        return !picture.IsNull && PInvoke.IsWindowVisible(picture);
    }

    /// <summary>True on the control panel and its dialogs. Clicks go through the windows of the cat, so these do not count.</summary>
    public static bool IsOwnWindowAt(PixelPoint pointer)
    {
        var window = PInvoke.WindowFromPoint(new System.Drawing.Point(pointer.X, pointer.Y));
        uint owner = 0;
        return !window.IsNull && PInvoke.GetWindowThreadProcessId(window, &owner) != 0 && owner == (uint)Environment.ProcessId;
    }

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

    private static WindowLook? LookOf(HWND window)
    {
        if (!PInvoke.GetWindowRect(window, out var area)) return null;
        var style = (WINDOW_STYLE)PInvoke.GetWindowLong(window, WINDOW_LONG_PTR_INDEX.GWL_STYLE);
        return new WindowLook(KindOf(window), ToArea(area), PInvoke.IsZoomed(window), style.HasFlag(WINDOW_STYLE.WS_CAPTION));
    }

    private static PixelArea ToArea(RECT r) => new(r.left, r.top, r.right, r.bottom);

    private static string KindOf(HWND window)
    {
        const int capacity = 128;
        var name = stackalloc char[capacity];
        var length = PInvoke.GetClassName(window, name, capacity);
        return new string(name, 0, Math.Max(0, length));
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
