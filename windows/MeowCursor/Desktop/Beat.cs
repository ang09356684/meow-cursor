using System.Runtime.InteropServices;
using MeowCursor.Guard;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Security;
using Windows.Win32.System.Threading;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MeowCursor.Desktop;

/// <summary>
/// Wakes the thread at a steady pace, or earlier when there is input. An ordinary wait only ends every 15.6 ms, so 33 ms
/// become 47, and a sleeping cat would get a third fewer pictures than it should.
/// </summary>
internal sealed unsafe class Beat : IDisposable
{
    private const uint HighResolution = 0x2, AllAccess = 0x1F0003;   // CREATE_WAITABLE_TIMER_HIGH_RESOLUTION, TIMER_ALL_ACCESS
    private const double TicksPerSecond = 10_000_000, Shortest = 0.001;

    private readonly double period;
    private readonly HANDLE timer;
    private double due;

    /// <param name="period">Seconds between two beats.</param>
    public Beat(double period)
    {
        this.period = period;
        timer = PInvoke.CreateWaitableTimerEx((SECURITY_ATTRIBUTES*)null, default(PCWSTR), HighResolution, AllAccess);
        // Without it the ordinary wait still works, only less evenly.
        if (timer.IsNull) Log.Write($"no exact timer, error {Marshal.GetLastPInvokeError()}");
    }

    /// <summary>Waits for the next beat. After a longer break it starts anew instead of catching up.</summary>
    /// <param name="now">The time in seconds.</param>
    /// <returns>True for a beat, false for input.</returns>
    public bool Wait(double now)
    {
        // Input came before the beat: the beat stays where it was.
        if (due <= now) due = due + period > now ? due + period : now + period;
        var left = Math.Max(due - now, Shortest);
        var milliseconds = (uint)Math.Ceiling(left * 1000);
        var relative = -(long)(left * TicksPerSecond);   // negative: from now on
        if (timer.IsNull || !PInvoke.SetWaitableTimer(timer, &relative, 0, null, null, false))
            return PInvoke.MsgWaitForMultipleObjectsEx(0, null, milliseconds, QUEUE_STATUS_FLAGS.QS_ALLINPUT, MSG_WAIT_FOR_MULTIPLE_OBJECTS_EX_FLAGS.MWMO_INPUTAVAILABLE) == WAIT_EVENT.WAIT_TIMEOUT;
        var handle = timer;
        // The second limit is only there in case the timer never comes.
        return PInvoke.MsgWaitForMultipleObjectsEx(1, &handle, milliseconds + 50, QUEUE_STATUS_FLAGS.QS_ALLINPUT, MSG_WAIT_FOR_MULTIPLE_OBJECTS_EX_FLAGS.MWMO_INPUTAVAILABLE)
            != WAIT_EVENT.WAIT_OBJECT_0 + 1;
    }

    public void Dispose()
    {
        if (!timer.IsNull) PInvoke.CloseHandle(timer);
    }
}
