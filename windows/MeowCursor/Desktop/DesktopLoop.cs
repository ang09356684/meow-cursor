using System.Collections.Concurrent;
using System.Diagnostics;
using MeowCursor.Guard;
using MeowCursor.Safety;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MeowCursor.Desktop;

/// <summary>
/// The desktop thread: moves the cat, and hides the system cursor only while <see cref="CursorGate"/> allows it.
/// It has its own thread so that a slow control panel never makes the cat stutter. The guard pings this thread.
/// </summary>
internal sealed class DesktopLoop
{
    private const double CheckEvery = 0.05, SlowCheckEvery = 0.5, RestAfter = 0.25;
    private const uint IdleWaitMs = 33, AwayWaitMs = 100, FastFrameLimit = 3;
    private const double FastFrame = 0.0005;
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(3);

    private readonly ConcurrentQueue<Action> commands = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly Thread thread;
    private volatile nint window;
    private volatile bool stopping;

    // Everything below is used from the desktop thread only.
    private CatView view = null!;
    private GuardLink guard = null!;
    private CursorSwitch cursor = null!;
    private DesktopState state;
    private HidePlan plan;
    private int trialsFinished;
    private bool hidDuringPlan;
    private double lastStep, lastMoving, nextCheck, nextSlowCheck;
    private uint fastFrames;
    private LoopStatus reported;

    public DesktopLoop() => thread = new Thread(Run) { Name = "Desktop", IsBackground = true, Priority = ThreadPriority.AboveNormal };

    /// <summary>These three are raised on the desktop thread.</summary>
    public event Action<LoopStatus>? StatusChanged;
    public event Action? CloseRequested;
    public event Action<Exception>? Failed;

    private double Now => clock.Elapsed.TotalSeconds;

    public void Start() => thread.Start();

    /// <summary>Gives the cursor back and ends the thread. False when the thread did not answer in time.</summary>
    public bool Stop()
    {
        stopping = true;
        Post(() => { });
        return thread.Join(StopTimeout);
    }

    public void StartTrial(double seconds) => Post(() => SetPlan(HidePlan.Trial(Now, seconds)));
    public void HideAlways() => Post(() => SetPlan(HidePlan.Always));
    public void ShowCursor() => Post(() => SetPlan(default));
    public void SetPaused(bool paused) => Post(() => state = state with { Paused = paused });

    /// <summary>Test only: stops answering, the way a real hang would.</summary>
    public void Hang() => Post(() =>
    {
        Log.Write("test: hanging on purpose");
        Thread.Sleep(Timeout.Infinite);
    });

    private void Post(Action command)
    {
        commands.Enqueue(command);
        if (window != 0) PInvoke.PostMessage(new HWND(window), PInvoke.WM_NULL, 0, 0);
    }

    private void SetPlan(HidePlan wanted)
    {
        plan = wanted;
        hidDuringPlan = false;
        cursor.Forgive();
    }

    private void Run()
    {
        try
        {
            using var ownView = view = new CatView(OnMessage, () => Now);
            using var ownGuard = guard = new GuardLink(new GuardLauncher(view.Handle));
            cursor = new CursorSwitch(new RealCursor(), view);
            window = view.Handle;
            try
            {
                while (!stopping) RunOnce();
            }
            finally
            {
                // The cursor comes back before the cat goes away.
                Log.Write($"stopping, cursor restored = {SystemCursor.Restore()}");
            }
        }
        catch (Exception e)
        {
            Log.Write("the desktop thread failed", e);
            Failed?.Invoke(e);
        }
    }

    private void RunOnce()
    {
        PumpMessages();
        while (commands.TryDequeue(out var command))
        {
            command();
            nextCheck = 0;
        }
        var now = Now;
        var slow = now >= nextSlowCheck;
        if (slow || now >= nextCheck) Check(now, slow);
        SwitchCursor(now);
        // Only after the newest decision, so that a prompt that just opened keeps its cursor.
        if (slow) cursor.KeepHidden();
        view.SystemCursorHidden = cursor.CursorHidden;
        if (cursor.CatVisible) Step(now);
        WaitForNextFrame(now);
    }

    private void Check(double now, bool slow)
    {
        nextCheck = now + CheckEvery;
        guard.Check(now);
        if (slow)
        {
            nextSlowCheck = now + SlowCheckEvery;
            view.CheckGraphics(now);
            state = state with
            {
                SessionLocked = SystemProbe.IsSessionLocked(),
                ExclusiveFullscreen = SystemProbe.IsExclusiveFullscreen(),
                TouchInput = SystemProbe.IsTouchInput(),
            };
        }
        if (plan.IsFinishedTrial(now))
        {
            // A trial in which the cursor never went away proves nothing.
            Log.Write(hidDuringPlan ? "the trial is over" : "the trial is over, but the cursor was never hidden");
            plan = default;
            if (hidDuringPlan) trialsFinished++;
        }
        state = state with
        {
            WantHidden = plan.IsOn(now),
            GuardReady = guard.IsReady,
            GraphicsReady = view.IsReady,
            SecureDesktop = SystemProbe.IsSecureDesktop(),
            Covered = SystemProbe.IsCovered(view.Pointer),
        };
        if (cursor.CatVisible) view.Raise();
        Report();
    }

    private void SwitchCursor(double now)
    {
        var wasVisible = cursor.CatVisible;
        if (!cursor.Apply(CursorGate.Decide(state))) return;
        if (cursor.CatVisible && !wasVisible) lastStep = lastMoving = now;
        hidDuringPlan |= cursor.CursorHidden;
        Log.Write($"cat {(cursor.CatVisible ? "shown" : "away")}, cursor {(cursor.CursorHidden ? "hidden" : "visible")}, "
            + $"CURSORINFO flags {(uint)SystemProbe.CursorFlags()}, {state}");
        Report();
    }

    private void Step(double now)
    {
        // At most 0.1 seconds: after sleep or a hiccup the cat must not jump.
        var dt = Math.Clamp(now - lastStep, 0.001, 0.1);
        lastStep = now;
        if (view.Step(now, dt)) lastMoving = now;
        if (!view.IsReady) nextCheck = 0;
    }

    /// <summary>One frame per screen refresh while the mouse moves, 30 checks a second while it rests.</summary>
    private void WaitForNextFrame(double now)
    {
        if (stopping) return;
        if (!cursor.CatVisible || now - lastMoving > RestAfter)
        {
            Wait(cursor.CatVisible ? IdleWaitMs : AwayWaitMs);
            return;
        }
        var start = Now;
        var flushed = PInvoke.DwmFlush().Succeeded;
        // With the screen off DwmFlush returns at once; do not spin.
        fastFrames = flushed && Now - start > FastFrame ? 0 : fastFrames + 1;
        if (fastFrames >= FastFrameLimit) Thread.Sleep(4);
    }

    private static unsafe void Wait(uint milliseconds) => PInvoke.MsgWaitForMultipleObjectsEx(0, null, milliseconds,
        QUEUE_STATUS_FLAGS.QS_ALLINPUT, MSG_WAIT_FOR_MULTIPLE_OBJECTS_EX_FLAGS.MWMO_INPUTAVAILABLE);

    private static void PumpMessages()
    {
        while (PInvoke.PeekMessage(out var message, HWND.Null, 0, 0, PEEK_MESSAGE_REMOVE_TYPE.PM_REMOVE))
        {
            PInvoke.TranslateMessage(message);
            PInvoke.DispatchMessage(message);
        }
    }

    private nint? OnMessage(uint message, nuint wParam, nint lParam)
    {
        switch (message)
        {
            case GuardProtocol.PingMessage:
                return GuardProtocol.PingReply;
            case GuardProtocol.ReadyMessage:
                guard.OnReport((int)wParam, (GuardStatus)(int)lParam);
                nextCheck = 0;
                return 0;
            case PInvoke.WM_CLOSE:
                CloseRequested?.Invoke();
                return 0;
            default:
                return null;
        }
    }

    private void Report()
    {
        var problem = guard.HotkeyTaken ? LoopProblem.HotkeyTaken
            : guard.GaveUp ? LoopProblem.GuardKeepsEnding
            : cursor.HideRefused ? LoopProblem.CannotHide
            : LoopProblem.None;
        var status = new LoopStatus(cursor.CatVisible, cursor.CursorHidden, guard.IsReady, trialsFinished, problem);
        if (status == reported) return;
        reported = status;
        StatusChanged?.Invoke(status);
    }
}
