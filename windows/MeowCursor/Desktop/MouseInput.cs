using System.Runtime.InteropServices;
using MeowCursor.Guard;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.Input;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MeowCursor.Desktop;

/// <param name="Left">The main button, also for people who swapped the buttons.</param>
/// <param name="Right">The other one.</param>
/// <param name="Middle">The wheel as a button.</param>
/// <param name="Scroll">Points, up is positive.</param>
internal readonly record struct MouseState(bool Left, bool Right, bool Middle, float Scroll)
{
    public bool IsTouched => Left || Right || Middle || Scroll != 0;
}

/// <summary>
/// Buttons and wheel. Raw Input reports every click, also the ones that are over before the next frame, and works while
/// other programs are in front. It only listens: nothing is held back, so other programs get every click as usual.
/// </summary>
internal sealed unsafe class MouseInput
{
    private const ushort GenericDesktop = 1, MouseUsage = 2;
    private const ushort LeftDown = 0x0001, RightDown = 0x0004, MiddleDown = 0x0010, Wheel = 0x0400;   // RI_MOUSE_*
    private const uint MouseType = 0;   // RIM_TYPEMOUSE
    private const float PointsPerNotch = 10, UnitsPerNotch = 120;

    private bool leftClicked, rightClicked, middleClicked;
    private float scrolled;

    public MouseInput(nint window)
    {
        Span<RAWINPUTDEVICE> devices = [new() { usUsagePage = GenericDesktop, usUsage = MouseUsage, dwFlags = RAWINPUTDEVICE_FLAGS.RIDEV_INPUTSINK, hwndTarget = new HWND(window) }];
        if (!PInvoke.RegisterRawInputDevices(devices, (uint)sizeof(RAWINPUTDEVICE)))
            Log.Write($"Raw Input is not available, error {Marshal.GetLastPInvokeError()}; very fast clicks and the wheel are missed");
    }

    /// <summary>Handles WM_INPUT.</summary>
    public void OnRawInput(nint handle)
    {
        RAWINPUT input;
        var size = (uint)sizeof(RAWINPUT);
        var read = PInvoke.GetRawInputData(new HRAWINPUT(handle), RAW_INPUT_DATA_COMMAND_FLAGS.RID_INPUT, &input, &size, (uint)sizeof(RAWINPUTHEADER));
        if (read == uint.MaxValue || input.header.dwType != MouseType) return;
        var buttons = input.data.mouse.Anonymous.Anonymous;
        leftClicked |= (buttons.usButtonFlags & LeftDown) != 0;
        rightClicked |= (buttons.usButtonFlags & RightDown) != 0;
        middleClicked |= (buttons.usButtonFlags & MiddleDown) != 0;
        if ((buttons.usButtonFlags & Wheel) != 0) scrolled += (short)buttons.usButtonData / UnitsPerNotch * PointsPerNotch;
    }

    /// <summary>What happened since the last call. A click that is already over still counts for one frame.</summary>
    public MouseState Read()
    {
        var left = leftClicked | IsDown(VIRTUAL_KEY.VK_LBUTTON);
        var right = rightClicked | IsDown(VIRTUAL_KEY.VK_RBUTTON);
        var middle = middleClicked | IsDown(VIRTUAL_KEY.VK_MBUTTON);
        var state = PInvoke.GetSystemMetrics(SYSTEM_METRICS_INDEX.SM_SWAPBUTTON) != 0
            ? new MouseState(right, left, middle, scrolled)
            : new MouseState(left, right, middle, scrolled);
        Forget();
        return state;
    }

    /// <summary>Clicks that happened while the cat was away are over.</summary>
    public void Forget()
    {
        leftClicked = rightClicked = middleClicked = false;
        scrolled = 0;
    }

    private static bool IsDown(VIRTUAL_KEY button) => PInvoke.GetAsyncKeyState((int)button) < 0;
}
