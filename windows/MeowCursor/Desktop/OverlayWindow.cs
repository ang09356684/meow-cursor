using System.Collections.Concurrent;
using System.ComponentModel;
using System.Runtime.InteropServices;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MeowCursor.Desktop;

/// <summary>A window that is transparent, always on top, never active, and lets every click through.</summary>
internal sealed class OverlayWindow : IDisposable
{
    /// <summary>Returns null to let Windows handle the message.</summary>
    public delegate nint? MessageHandler(uint message, nuint wParam, nint lParam);

    private const string ClassName = "MeowCursor.Overlay";
    private static readonly ConcurrentDictionary<nint, MessageHandler> Handlers = new();
    private static readonly WNDPROC Procedure = OnMessage;   // kept here so it is never garbage collected
    private static readonly Lazy<bool> Class = new(RegisterClass);

    private static readonly HWND Topmost = new(-1);   // HWND_TOPMOST
    private const int MostWindows = 500;               // the order can change while it is read, so there has to be an end

    private readonly HWND window;

    public unsafe OverlayWindow(MessageHandler handler)
    {
        _ = Class.Value;
        // Layered + transparent sends clicks to the window below. No redirection bitmap: the picture comes from DirectComposition.
        const WINDOW_EX_STYLE style = WINDOW_EX_STYLE.WS_EX_TOPMOST | WINDOW_EX_STYLE.WS_EX_TRANSPARENT | WINDOW_EX_STYLE.WS_EX_LAYERED
            | WINDOW_EX_STYLE.WS_EX_NOACTIVATE | WINDOW_EX_STYLE.WS_EX_TOOLWINDOW | WINDOW_EX_STYLE.WS_EX_NOREDIRECTIONBITMAP;
        fixed (char* name = ClassName)
        {
            window = PInvoke.CreateWindowEx(style, name, null, WINDOW_STYLE.WS_POPUP, 0, 0, 1, 1, HWND.Null, HMENU.Null, PInvoke.GetModuleHandle((PCWSTR)null), null);
        }
        if (window.IsNull) throw new Win32Exception(Marshal.GetLastPInvokeError(), "Could not create the cat's window.");
        if (!PInvoke.SetLayeredWindowAttributes(window, default, byte.MaxValue, LAYERED_WINDOW_ATTRIBUTES_FLAGS.LWA_ALPHA))
            throw new Win32Exception(Marshal.GetLastPInvokeError(), "Could not make the cat's window transparent.");
        Handlers[Handle] = handler;
    }

    public nint Handle => window;

    public void Place(PixelPoint corner, int side) => PInvoke.SetWindowPos(window, HWND.Null, corner.X, corner.Y, side, side,
        SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOZORDER | SET_WINDOW_POS_FLAGS.SWP_NOOWNERZORDER);

    /// <summary>
    /// Menus and tooltips are topmost too, so the cat has to climb above them again.
    /// Also brings the window back when another program hid it.
    /// </summary>
    public void Raise() => PInvoke.SetWindowPos(window, Topmost, 0, 0, 0, 0,
        SET_WINDOW_POS_FLAGS.SWP_NOACTIVATE | SET_WINDOW_POS_FLAGS.SWP_NOMOVE | SET_WINDOW_POS_FLAGS.SWP_NOSIZE
        | SET_WINDOW_POS_FLAGS.SWP_NOOWNERZORDER | SET_WINDOW_POS_FLAGS.SWP_SHOWWINDOW);

    /// <summary>
    /// True when no other window can cover this one, and only this one can cover the other. A window in doubt counts as one
    /// that does. Windows in a higher layer, such as the Start menu, do not count: nothing gets above them.
    /// </summary>
    /// <param name="other">The other window of the cat, when it is visible.</param>
    public bool IsOnTop(OverlayWindow? other)
    {
        if (!PInvoke.IsWindowVisible(window) || other is not null && !PInvoke.IsWindowVisible(other.window)) return false;
        var passed = other is null;
        var above = (other ?? this).window;
        for (var i = 0; i < MostWindows; i++)
        {
            above = PInvoke.GetWindow(above, GET_WINDOW_CMD.GW_HWNDPREV);
            if (above.IsNull) return passed;
            if (above == window) passed = true;
            else if (PInvoke.IsWindowVisible(above) && !SystemProbe.IsInHigherLayer(above)) return false;
        }
        return false;
    }

    /// <summary>Windows 10 version 2004. An older one would put an empty rectangle into the picture instead.</summary>
    public static bool CanHideFromCapture { get; } = OperatingSystem.IsWindowsVersionAtLeast(10, 0, 19041);

    public unsafe bool IsHiddenFromCapture
    {
        get
        {
            uint now = 0;
            return PInvoke.GetWindowDisplayAffinity(window, &now) && now == (uint)WINDOW_DISPLAY_AFFINITY.WDA_EXCLUDEFROMCAPTURE;
        }
    }

    /// <summary>Leaves the window out of pictures and recordings of the screen; people at this screen still see it.</summary>
    /// <returns>False when Windows did not do it.</returns>
    public bool HideFromCapture(bool wanted)
    {
        if (IsHiddenFromCapture == wanted) return true;
        if (wanted && !CanHideFromCapture) return false;
        PInvoke.SetWindowDisplayAffinity(window, wanted ? WINDOW_DISPLAY_AFFINITY.WDA_EXCLUDEFROMCAPTURE : WINDOW_DISPLAY_AFFINITY.WDA_NONE);
        return IsHiddenFromCapture == wanted;
    }

    public void SetVisible(bool visible) =>
        PInvoke.ShowWindow(window, visible ? SHOW_WINDOW_CMD.SW_SHOWNOACTIVATE : SHOW_WINDOW_CMD.SW_HIDE);

    public void Dispose()
    {
        Handlers.TryRemove(Handle, out _);
        PInvoke.DestroyWindow(window);
    }

    private static unsafe bool RegisterClass()
    {
        fixed (char* name = ClassName)
        {
            var definition = new WNDCLASSEXW
            {
                cbSize = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc = Procedure,
                hInstance = PInvoke.GetModuleHandle((PCWSTR)null),
                lpszClassName = name,
            };
            if (PInvoke.RegisterClassEx(definition) != 0) return true;
        }
        throw new Win32Exception(Marshal.GetLastPInvokeError(), "Could not register the cat's window class.");
    }

    private static LRESULT OnMessage(HWND window, uint message, WPARAM wParam, LPARAM lParam)
    {
        if (Handlers.TryGetValue(window, out var handler) && handler(message, wParam, lParam) is { } answer) return new LRESULT(answer);
        return PInvoke.DefWindowProc(window, message, wParam, lParam);
    }
}
