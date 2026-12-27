using System.Collections.Concurrent;
using System.Diagnostics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Guard;
using MeowCursor.Safety;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MeowCursor.Desktop;

/// <summary>
/// The desktop thread: reads the mouse, asks the brain what the cat does, draws it, and hides the system cursor only while
/// <see cref="CursorGate"/> allows it. It has its own thread so that a slow control panel never makes the cat stutter.
/// The guard pings this thread. Port of Desktop.swift.
/// </summary>
internal sealed class DesktopLoop : ICat
{
    private const double CheckEvery = 0.05, SlowCheckEvery = 0.5, UsualRefresh = 1 / 60.0;
    private const uint AwayWaitMs = 100, FastFrameLimit = 3;
    private const double FastFrame = 0.0005;
    private static readonly TimeSpan StopTimeout = TimeSpan.FromSeconds(3);

    private readonly ConcurrentQueue<Action> commands = new();
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private readonly TestOptions options;
    private readonly Thread thread;
    private volatile nint window;
    private volatile bool stopping;

    // Everything below is used from the desktop thread only.
    private readonly Brain brain = new();
    private readonly FramePace pace = new();
    private readonly CarryWatch carry;
    private Beat beat = null!;
    private CatView view = null!;
    private GuardLink guard = null!;
    private CursorSwitch cursor = null!;
    private MouseInput mouse = null!;
    private VolumeWatch volume = null!;
    private CatLook look;
    private PointSpace space;
    private DesktopState state;
    private bool redraw;
    private double lastStep, nextCheck, nextSlowCheck, refresh = UsualRefresh;
    private uint fastFrames;
    private Mode lastMode;
    private LoopStatus reported;

    /// <param name="look">The cat to start with.</param>
    /// <param name="options">For automatic tests.</param>
    public DesktopLoop(CatLook look, TestOptions options)
    {
        this.look = look;
        this.options = options;
        carry = new CarryWatch(() => SystemProbe.IsOwnWindowAt(space.Pointer), SystemProbe.IsCarrying);
        thread = new Thread(Run) { Name = "Desktop", IsBackground = true, Priority = ThreadPriority.AboveNormal };
    }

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
        return !thread.IsAlive || thread.Join(StopTimeout);
    }

    public void SetPaused(bool paused) => Post(() => state = state with { Paused = paused });

    /// <summary>Another cat, colour, size or marker.</summary>
    public void SetLook(CatLook wanted) => Post(() =>
    {
        look = wanted;
        ApplyLook();
    });

    /// <summary>Hides only the cat; the pointer stays. While a coat is painted, the cat would cover the place under the mouse.</summary>
    public void SetAside(bool wanted) => Post(() =>
    {
        view.SetAside(wanted);
        redraw = true;
    });

    /// <summary>Shows one motion, for the buttons in the control panel.</summary>
    public void Play(Mode mode) => Post(() =>
    {
        brain.Play(mode);
        pace.Restart(Now);
    });

    /// <summary>The face of a cat for the notification area, premultiplied and blue first. Null when it cannot be drawn here.</summary>
    public Task<byte[]?> DrawFace(Coat coat, int side)
    {
        // The answer must not continue on the desktop thread.
        var answer = new TaskCompletionSource<byte[]?>(TaskCreationOptions.RunContinuationsAsynchronously);
        Post(() =>
        {
            try
            {
                answer.SetResult(view.DrawFace(coat, side));
            }
            catch (Exception e)
            {
                // Whoever asked has to deal with it. The cat goes on without an icon.
                answer.SetException(e);
            }
        });
        return answer.Task;
    }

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

    private void ApplyLook()
    {
        brain.Scale = look.Scale;
        brain.RestEnabled = look.Rest;
        brain.Physique = look.Physique;
        view.HideFromCapture(look.HidesFromCapture);
        redraw = true;
    }

    private void Run()
    {
        try
        {
            using var ownView = view = new CatView(OnMessage);
            using var ownGuard = guard = new GuardLink(new GuardLauncher(view.Handle));
            using var ownVolume = volume = new VolumeWatch();
            using var ownBeat = beat = new Beat(FramePace.IdlePeriod);
            mouse = new MouseInput(view.Handle);
            cursor = new CursorSwitch(new RealCursor(), this);
            ApplyLook();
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
        SwitchCursor();
        // Only after the newest decision, so that a prompt that just opened keeps its cursor.
        if (slow) cursor.KeepHidden();
        if (cursor.CatVisible) Step(now);
        WaitForNextFrame();
    }

    // ---- What Windows is doing ----

    private void Check(double now, bool slow)
    {
        nextCheck = now + CheckEvery;
        guard.Check(now);
        if (slow)
        {
            nextSlowCheck = now + SlowCheckEvery;
            view.CheckGraphics(now);
            volume.Check();
            refresh = SystemProbe.RefreshPeriod() ?? UsualRefresh;
            state = state with
            {
                SessionLocked = SystemProbe.IsSessionLocked(),
                ExclusiveFullscreen = SystemProbe.IsExclusiveFullscreen(),
                Video = SystemProbe.IsWatchingVideo(),
                TouchInput = SystemProbe.IsTouchInput(),
            };
        }
        state = state with
        {
            WantHidden = !options.KeepCursor && look.HidesSystemCursor,
            GuardReady = guard.IsReady,
            GraphicsReady = view.IsReady,
            SecureDesktop = SystemProbe.IsSecureDesktop(),
            Covered = SystemProbe.IsCovered(space.Pointer),
        };
        if (cursor.CatVisible) view.Raise();
        Report();
    }

    private void SwitchCursor()
    {
        if (!cursor.Apply(CursorGate.Decide(state))) return;
        Log.Write($"cat {(cursor.CatVisible ? "shown" : "away")}, cursor {(cursor.CursorHidden ? "hidden" : "visible")}, "
            + $"CURSORINFO flags {(uint)SystemProbe.CursorFlags()}, {state}");
        Report();
    }

    /// <summary>First the picture, then the windows: nothing old is ever visible for a moment.</summary>
    bool ICat.TryShow()
    {
        var now = Now;
        lastStep = now;
        redraw = true;
        mouse.Forget();
        pace.Restart(now);
        Step(now);
        if (!view.IsReady) return false;
        view.Show();
        return true;
    }

    void ICat.Hide() => view.Hide();

    // ---- One frame ----

    private void Step(double now)
    {
        // At most 0.1 seconds: after sleep or a hiccup the cat must not jump.
        var dt = Math.Clamp(now - lastStep, 0.001, 0.1);
        lastStep = now;
        var layout = new Layout(SystemProbe.DpiAt(space.Pointer), look.Scale);
        var moved = FollowPointer(layout.PixelsPerPoint);
        var shape = CursorReader.Current();
        // While it is aside, the cat does not notice what the mouse does.
        var buttons = mouse.Read() is var read && view.IsAside ? default : read;
        var louder = volume.TakeChange();
        var carries = carry.Read(buttons.Left, shape.Kind);
        var frame = brain.Update(new InputFrame
        {
            Time = now,
            Dt = (float)dt,
            Pointer = space.Points,
            Left = buttons.Left,
            Right = buttons.Right,
            Middle = buttons.Middle,
            Scroll = buttons.Scroll,
            VolumeChanged = louder,
            Busy = shape.Kind == CursorKind.Busy,
            Carrying = carries,
        });
        if (options.LogModes && frame.Mode != lastMode) Log.Write($"mode {frame.Mode.Name()}");
        lastMode = frame.Mode;
        pace.Note(now, moved || buttons.IsTouched || louder || frame.Active || redraw);
        // Both are always asked, so that the pace stays even.
        var due = pace.ShouldDrawCat(now, refresh, hasEffects: look.Effects && frame.Effects.Count > 0);
        if ((due || redraw) && !view.IsAside) view.DrawCat(frame, look, layout, space.ToScreen(frame.Root), now, always: redraw, atRest: pace.IsIdle);
        // A click that does not move anything looks as usual.
        view.DrawMarker(frame, look, layout, space.Pointer, shape, cursor.CursorHidden, isPushing: carries && frame.Mode == Mode.Drag, now);
        redraw = false;
        if (!view.IsReady) nextCheck = 0;
    }

    /// <summary>True when the pointer moved.</summary>
    private bool FollowPointer(float pixelsPerPoint)
    {
        // Fails while another desktop is in front; the last position is still the best guess.
        if (!PInvoke.GetCursorPos(out var p)) return false;
        var pointer = new PixelPoint(p.X, p.Y);
        if (space.PixelsPerPoint == 0) space = PointSpace.Start(pointer, pixelsPerPoint);
        var moved = pointer != space.Pointer;
        space = space.MovedTo(pointer, pixelsPerPoint);
        return moved;
    }

    /// <summary>One frame per screen refresh while something moves. Otherwise 30 a second, and any mouse input ends the wait.</summary>
    private void WaitForNextFrame()
    {
        if (stopping) return;
        if (!cursor.CatVisible)
        {
            Wait(AwayWaitMs);
            return;
        }
        if (pace.IsIdle)
        {
            // Not DwmFlush: with nothing new on the screen it comes back late, and at another time every time.
            beat.Wait(Now);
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

    // ---- Messages ----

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
            case PInvoke.WM_INPUT:
                mouse.OnRawInput(lParam);
                return null;   // Windows has to clean up after it
            case GuardProtocol.PingMessage:
                return GuardProtocol.PingReply;
            case GuardProtocol.ReadyMessage:
                guard.OnReport((int)wParam, (GuardStatus)(int)lParam);
                nextCheck = 0;
                return 0;
            case PInvoke.WM_CLOSE:
                // The cursor comes back now, not after the rest of the program has cleaned up.
                stopping = true;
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
        var status = new LoopStatus(cursor.CatVisible, cursor.CursorHidden, guard.IsReady, problem);
        if (status == reported) return;
        reported = status;
        StatusChanged?.Invoke(status);
    }
}
