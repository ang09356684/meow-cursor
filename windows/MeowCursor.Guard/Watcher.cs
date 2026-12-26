using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.Input.KeyboardAndMouse;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MeowCursor.Guard;

/// <summary>
/// Watches the main program and gives the cursor back when it is gone, when it stops answering,
/// or when the user presses Ctrl+Alt+Shift+M.
/// </summary>
internal sealed class Watcher(int mainProcess, HWND mainWindow)
{
    private const int HotkeyId = 1, PingEveryMs = 1000, PingTimeoutMs = 800, MissesUntilStuck = 5;
    private const int HotkeyTries = 15, HotkeyRetryMs = 200;
    private const uint KillWaitMs = 2000;
    private const int RestoreRetryMs = 500;

    public int Run()
    {
        using var main = OpenMain();
        if (main is null)
        {
            Log.Write("main program not found, restoring the cursor");
            SystemCursor.Restore();
            return 2;
        }
        if (!TakeHotkey())
        {
            Log.Write("the emergency hotkey belongs to another program");
            Report(GuardStatus.HotkeyTaken);
            return 3;
        }
        Report(GuardStatus.Ready);
        Log.Write($"watching process {mainProcess}");

        var trouble = WaitForTrouble(main);
        if (trouble.EndsMain()) Kill(main);
        GuardNative.UnregisterHotKey(HWND.Null, HotkeyId);   // the next guard needs it
        RestoreForSure(trouble);
        return 0;
    }

    /// <summary>
    /// Windows may refuse while the sign-in screen is in front. Nobody else is left to give the cursor back,
    /// so this keeps trying for as long as it takes.
    /// </summary>
    private static void RestoreForSure(Trouble trouble)
    {
        var tries = 1;
        for (; !SystemCursor.Restore(); tries++) Thread.Sleep(RestoreRetryMs);
        Log.Write($"{trouble}: cursor restored, tries: {tries}");
    }

    private SafeFileHandle? OpenMain()
    {
        const PROCESS_ACCESS_RIGHTS access = PROCESS_ACCESS_RIGHTS.PROCESS_SYNCHRONIZE | PROCESS_ACCESS_RIGHTS.PROCESS_TERMINATE;
        var handle = GuardNative.OpenProcess_SafeHandle(access, false, (uint)mainProcess);
        if (handle.IsInvalid) return null;
        // The process id could have been reused; the window must belong to the same process.
        if (OwnsWindow()) return handle;
        handle.Dispose();
        return null;
    }

    private unsafe bool OwnsWindow()
    {
        uint owner = 0;
        return GuardNative.GetWindowThreadProcessId(mainWindow, &owner) != 0 && owner == (uint)mainProcess;
    }

    /// <summary>A guard from a moment ago may still hold the hotkey, so try for a few seconds.</summary>
    private static bool TakeHotkey()
    {
        const HOT_KEY_MODIFIERS modifiers = HOT_KEY_MODIFIERS.MOD_CONTROL | HOT_KEY_MODIFIERS.MOD_ALT
            | HOT_KEY_MODIFIERS.MOD_SHIFT | HOT_KEY_MODIFIERS.MOD_NOREPEAT;
        for (var i = 0; i < HotkeyTries; i++)
        {
            if (GuardNative.RegisterHotKey(HWND.Null, HotkeyId, modifiers, 'M')) return true;
            Thread.Sleep(HotkeyRetryMs);
        }
        return false;
    }

    private void Report(GuardStatus status)
    {
        if (!GuardNative.PostMessage(mainWindow, GuardProtocol.ReadyMessage, (nuint)Environment.ProcessId, (nint)(int)status))
            Log.Write($"could not report {status}, error {Marshal.GetLastPInvokeError()}");
    }

    private Trouble WaitForTrouble(SafeFileHandle main)
    {
        var counter = new HangCounter(MissesUntilStuck);
        var nextPing = Environment.TickCount64 + PingEveryMs;
        while (true)
        {
            var wait = (uint)Math.Max(0, nextPing - Environment.TickCount64);
            if (WaitForMainOrMessage(main, wait)) return Trouble.MainGone;
            if (HotkeyPressed()) return Trouble.Hotkey;
            if (Environment.TickCount64 < nextPing) continue;

            nextPing = Environment.TickCount64 + PingEveryMs;
            var answered = Ping();
            if (!answered && !OwnsWindow()) return Trouble.WindowGone;
            counter = counter.Next(answered);
            if (counter.Misses > 0) Log.Write($"no answer, {counter.Misses} of {counter.Limit}");
            if (counter.IsStuck) return Trouble.MainStuck;
        }
    }

    /// <summary>Returns true when the main program is gone.</summary>
    private static bool WaitForMainOrMessage(SafeFileHandle main, uint milliseconds)
    {
        Span<HANDLE> handles = [(HANDLE)main.DangerousGetHandle()];
        var result = GuardNative.MsgWaitForMultipleObjects(handles, false, milliseconds, QUEUE_STATUS_FLAGS.QS_ALLINPUT);
        return result is WAIT_EVENT.WAIT_OBJECT_0 or WAIT_EVENT.WAIT_FAILED;
    }

    private static bool HotkeyPressed()
    {
        var pressed = false;
        while (GuardNative.PeekMessage(out var message, HWND.Null, 0, 0, PEEK_MESSAGE_REMOVE_TYPE.PM_REMOVE))
            pressed |= message.message == GuardNative.WM_HOTKEY;
        return pressed;
    }

    private unsafe bool Ping()
    {
        nuint reply = 0;
        const SEND_MESSAGE_TIMEOUT_FLAGS flags = SEND_MESSAGE_TIMEOUT_FLAGS.SMTO_ABORTIFHUNG | SEND_MESSAGE_TIMEOUT_FLAGS.SMTO_BLOCK;
        var sent = GuardNative.SendMessageTimeout(mainWindow, GuardProtocol.PingMessage, 0, 0, flags, PingTimeoutMs, &reply);
        return sent != 0 && reply == (nuint)GuardProtocol.PingReply;
    }

    private static void Kill(SafeFileHandle main)
    {
        if (!GuardNative.TerminateProcess(main, 1)) Log.Write($"could not end the main program, error {Marshal.GetLastPInvokeError()}");
        GuardNative.WaitForSingleObject(main, KillWaitMs);
    }
}
