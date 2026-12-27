using static MeowCursor.Core.Motion.Maths;

namespace MeowCursor.Core.Motion;

/// <summary>
/// From the mouse to the cat. Pure calculation: no windows and no clock, so recorded input always gives the same answer.
/// Port of Brain.swift; the parts have the same names, and docs/07_motion.md explains them.
/// It remembers the last frame, so frames have to come in order. Use it from one thread.
/// </summary>
public sealed partial class Brain
{
    // How it feels
    private const double SitAt = 4, GroomAt = 9, LieAt = 16, SleepAt = 25;   // sits down after LookAway: it turns around while it still stands
    private const double DragStart = 5;      // points moved with the button down before it counts as dragging
    private const double StillRadius = 3;    // trembling within this many points is not a move
    private const float BallZ = 0.17f;       // height of the middle of the ball of yarn, in units
    private const double RopeLength = 13;    // the cat only turns after the pointer went this far

    private Physique physique = new();
    private Room room = Room.For(new Physique());

    // Position and direction
    private bool started;
    private D2 pointer, root;
    private float yaw = -MathF.PI / 4, yawVelocity, yawTarget = -MathF.PI / 4;
    private D2 tailEnd;                      // the end of the "rope" the pointer pulls, so small movements do not turn the cat
    private bool facingRight = true;
    private float dragBlend, backOff;

    // Steps
    private float gait, gaitSpeed, moving, run;

    // Clocks
    private double clock;
    private D2 stillPoint;
    private double idle, rest, busyTime;
    private double nextBlink = 2, blinkTime = 1;
    private ulong seed = 7;

    // Changing from one motion to the next
    private Mode mode = Mode.Move;
    private float modeTime, side = -1;
    private Pose last, delta;
    private float blendAge = 1, blendTime = 0.2f;
    private bool unrolling;

    /// <summary>The size of the cat: how many points one unit is.</summary>
    public float Scale { get; set; } = 58;
    public bool RestEnabled { get; set; } = true;

    /// <summary>With a larger head or ears the cat has to stand farther away, or it would hide the click.</summary>
    public Physique Physique
    {
        get => physique;
        set
        {
            if (value == physique) return;
            physique = value;
            room = Room.For(value);
        }
    }

    public CatFrame Update(in InputFrame f)
    {
        // Broken input stops here, so nothing below has to check again.
        var raw = float.IsFinite(f.Dt) ? Math.Min(Math.Max(f.Dt, 0), 1) : 0;
        var dt = Math.Min(raw, 0.1f);
        var now = double.IsFinite(f.Pointer.X) && double.IsFinite(f.Pointer.Y) ? f.Pointer : pointer;
        double unit = Math.Max(float.IsFinite(Scale) ? Scale : 58, 1);
        if (!started) Begin(now, unit);
        var moved = now - pointer;
        pointer = now;
        clock += raw;

        UpdateIdle(raw, f.Busy);
        UpdateButtons(f, dt);
        UpdateScroll(f.Scroll, raw, dt);
        UpdateShake(moved, dt);
        if (f.VolumeChanged && press is null) StartMeow();
        UpdatePlay(dt);
        ChooseMode(dt);

        UpdateYaw(dt);
        var before = root;
        Follow(unit, raw);
        UpdateGait(root - before, unit, raw);
        UpdateYarn(moved, unit, dt);
        UpdateBlink(raw);

        var pose = BlendedPose(unit, dt);
        var age = clickAge >= 0 ? clickAge : -1;
        if (clickAge >= 0)
        {
            clickAge += raw;
            if (clickAge > 10) clickAge = -1;
        }
        var calm = mode is Mode.Sleep or Mode.Lie || (mode == Mode.Move && idle > SitAt + 2);
        return new CatFrame
        {
            Pose = pose,
            Yaw = yaw,
            Mode = mode,
            Root = root,
            Effects = Effects(),
            Yarn = mode == Mode.Drag && !f.Carrying,
            YarnAngle = yarnAngle,
            ClickAge = age,
            Active = !(calm && modeTime > 1 && blendAge > blendTime && moving < 0.01f && MathF.Abs(yawVelocity) < 0.02f && idle > 1),
        };
    }

    private void Begin(D2 now, double unit)
    {
        started = true;
        pointer = stillPoint = tailEnd = now;
        root = now - Offset(yaw) * unit;
        last = Anim.Stand(new AnimContext());
    }

    private void Wake() => (idle, rest) = (0, 0);

    private void Restart(float time) => (blendAge, blendTime, modeTime) = (0, time, 0);

    // ---- Which motion ----

    private void ChooseMode(float dt)
    {
        var next = PickMode();
        if (napping && next is not (Mode.Lie or Mode.Sleep)) wantStretch = true;
        napping = playing is null && next is (Mode.Lie or Mode.Sleep);
        if (next != mode)
        {
            Restart(BlendFor(mode, next));
            unrolling = mode == Mode.Roll && next == Mode.Move;
            mode = next;
            side = facingRight ? -1 : 1;
        }
        else
        {
            modeTime += dt;
        }
        blendAge += dt;
    }

    /// <summary>The first one that fits wins.</summary>
    private Mode PickMode()
    {
        if (playing is { } played) return played;
        if (press is { } pressedMode) return pressedMode == Mode.PawL && dragging ? Mode.Drag : pressedMode;
        if (rollLeft > 0) return Mode.Roll;
        if (shakeMode is { } shaken) return shaken;
        if (meowTime is not null) return Mode.Meow;
        if (idle < 0.15)
        {
            stretching = false;
            return Mode.Move;
        }
        if (busyTime > 0)
        {
            stretching = false;
            return Mode.Load;
        }
        // After waking up, the cat stretches as soon as there is time for it.
        if (stretching)
        {
            if (mode != Mode.Stretch || modeTime < 1.4f) return Mode.Stretch;
            stretching = false;
            wantStretch = false;
            rest = 0.6;
        }
        else if (wantStretch && RestEnabled && idle > 0.5)
        {
            stretching = true;
            return Mode.Stretch;
        }
        return rest switch
        {
            < SitAt => Mode.Move,
            < GroomAt => Mode.Sit,
            < GroomAt + 3 => Mode.Groom,
            < LieAt => Mode.Sit,
            < SleepAt => Mode.Lie,
            _ => Mode.Sleep,
        };
    }

    private static float BlendFor(Mode from, Mode to) => to switch
    {
        Mode.PawL or Mode.PawR or Mode.Drag => 0.07f,
        Mode.Both => 0.09f,
        Mode.Move => from == Mode.Roll ? 0.32f : from is Mode.PawL or Mode.PawR or Mode.Meow ? 0.10f : 0.18f,
        Mode.Roll => 0.14f,
        Mode.Dizzy or Mode.Meow or Mode.Purr => 0.12f,
        Mode.Sit or Mode.Load or Mode.Groom or Mode.Stretch => 0.35f,
        Mode.Lie or Mode.Sleep => 0.7f,
        _ => throw new ArgumentOutOfRangeException(nameof(to)),
    };

    private void UpdateBlink(double dt)
    {
        blinkTime += dt;
        nextBlink -= dt;
        if (nextBlink > 0) return;
        // The numbers overflow on purpose; with the same ones as on the Mac both cats blink together.
        seed = unchecked(seed * 6364136223846793005 + 1442695040888963407);
        nextBlink = 2.2 + (seed >> 40) / (double)(1 << 24) * 3.5;
        blinkTime = 0;
    }

    private IReadOnlyList<Effect> Effects()
    {
        var t = playing is not null ? playTime : modeTime;
        switch (mode)
        {
            case Mode.Purr: return [new Effect(EffectKind.Hearts, t)];
            case Mode.Sleep: return t > 0.6f ? [new Effect(EffectKind.Zzz, t - 0.6f)] : [];
            case Mode.Meow: return [new Effect(EffectKind.Meow, playing is not null ? t : meowTime ?? 0)];
            case Mode.Load: return [new Effect(EffectKind.LoadDots, t)];
            case Mode.Dizzy:
                var s = playing is not null ? playTime : shakeTime;
                return s < 0.6f ? [new Effect(EffectKind.ShakeLines, t)] : s < 2.4f ? [new Effect(EffectKind.Stars, s - 0.6f)] : [];
            case Mode.Move when busyTime > 0.15: return [new Effect(EffectKind.LoadDots, (float)busyTime)];
            default: return [];
        }
    }
}
