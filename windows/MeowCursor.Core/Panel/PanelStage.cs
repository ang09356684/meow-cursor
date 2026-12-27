using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Settings;
using static MeowCursor.Core.Motion.Maths;

namespace MeowCursor.Core.Panel;

/// <summary>How far a cat reaches from its feet when it is turned to any side, in units.</summary>
public readonly record struct Reach(float Top, float Side, float Low)
{
    private const float Outline = 0.037f, EarOutline = 0.057f;

    /// <summary>During a whole motion.</summary>
    public static Reach Of(Coat coat, PanelAction action)
    {
        const int steps = 16;
        var length = action.Length > 0 ? action.Length : 6;
        var reach = action.Mode == Mode.Drag ? default(Reach).WithBall() : default;
        for (var i = 0; i <= steps; i++)
        {
            var t = length * i / steps;
            reach = reach.With(coat, PanelMotion.PoseOf(action.Mode, t, t), t);
        }
        return reach with { Top = reach.Top + 0.02f };
    }

    public Reach With(Vector3 at, float radius)
    {
        var out2 = MathF.Sqrt(at.X * at.X + at.Y * at.Y);
        return new Reach(Math.Max(Top, out2 * Rig.SinB + at.Z * Rig.CosB + radius), Math.Max(Side, out2 + radius), Math.Max(Low, out2 * Rig.SinB - at.Z * Rig.CosB + radius));
    }

    public Reach WithBall() => With(new Vector3(PanelMotion.BallAt.X, PanelMotion.BallAt.Y, PanelMotion.BallRadius), PanelMotion.BallRadius);

    public Reach With(Coat coat, in Pose pose, float time)
    {
        var rig = Rig.Build(pose, 0, coat, new RigView(Vector2.One, 1, 0, 0, time));
        var u = rig.Uniforms;
        var reach = this;
        // Paws count up to the toes; ears are only points.
        for (var i = 6; i <= 9; i++) reach = reach.With(rig.InWorld(i), u[i].W + Outline);
        for (var i = 14; i < 34; i++) reach = reach.With(rig.InWorld(i), (i < 26 && i % 3 == 1 ? u[i].W * 1.2f + 0.024f : u[i].W) + Outline);
        for (var i = 46; i < 52; i++) reach = reach.With(rig.InWorld(i), EarOutline);
        return reach;
    }
}

/// <summary>Where the camera of the large preview is. The numbers are points of a square with side <see cref="Side"/>, y down.</summary>
/// <param name="Unit">Points for one unit.</param>
/// <param name="Foot">How far down the feet are.</param>
public readonly record struct Framing(float Unit, float Foot)
{
    public const float Side = 392;

    /// <summary>Between the text above and the buttons below.</summary>
    private const float Top = 34, Bottom = 362;

    public static readonly Framing Home = new(Side / 1.90f, 299);

    public float Span => Side / Unit;
    public Vector2 Centre => new Vector2(4, Foot - Side / 2) / Unit;

    /// <summary>Goes farther away only when something would not fit.</summary>
    public Framing Holding(Reach r)
    {
        var unit = Math.Min(Unit, Math.Min((Bottom - Top) / (r.Top + r.Low), (Side / 2 - 6) / r.Side));
        return new Framing(unit, Math.Max(Top + r.Top * unit, Math.Min(Foot, Bottom - r.Low * unit)));
    }
}

/// <summary>The large cat of the control panel: what it plays, where it looks, and the camera. Port of PanelStage.swift.</summary>
public sealed partial class PanelStage
{
    private const float RestYaw = -1.05f, BlendSeconds = 0.24f;

    private Coat coat;
    private bool asleep, held, framing;
    private float clock, since = 9, spin, blinkAt = 2;
    private float? aim;
    private Pose from;

    public PanelStage(Coat coat)
    {
        this.coat = coat;
        Shape = coat.Home();
        Pose = PanelMotion.PoseOf(Mode.Move, 0, 0);
        Settle();
    }

    /// <summary>What is played or where the cat looks has changed.</summary>
    public event Action? Changed;

    /// <summary>The cat to draw. Another cat is there at once; another body shape grows slowly.</summary>
    public Coat Coat
    {
        get => coat;
        set
        {
            var other = value.Id != coat.Id;
            coat = value;
            Wet = [];
            if (!other) return;
            Settle();
            See(PanelLook.Whole);
        }
    }

    /// <summary>Null while the cat just stands there.</summary>
    public Mode? Playing { get; private set; }
    public PanelFacing? Facing { get; private set; }
    public Physique Shape { get; private set; }
    public Framing Frame { get; private set; } = Framing.Home;
    public float Yaw { get; private set; } = RestYaw;
    public Pose Pose { get; private set; }
    public Effect? Effect { get; private set; }
    public float Time { get; private set; }

    /// <summary>While the pointer is paused, the cat sleeps here too.</summary>
    public bool Asleep
    {
        get => asleep;
        set
        {
            if (value == asleep) return;
            asleep = value;
            Blend();
            clock = 0;
        }
    }

    /// <summary>The cat of this moment, with the body shape on its way. A collar would cover what the brush should reach.</summary>
    public Coat Shown => coat with { Physique = Shape, Collar = Brush is null ? coat.Collar : null, Shapes = Wet.Count == 0 ? coat.Shapes : [.. coat.Shapes, .. Wet] };

    /// <summary>Something moves that needs the full frame rate.</summary>
    public bool IsLively => Wet.Count > 0 || lens.IsMoving || Playing is not null || Shape != coat.Home() || framing || held || aim is not null || MathF.Abs(spin) > 0.02f || since < BlendSeconds;

    /// <summary>The ball of yarn: in units from the feet, and how far it has rolled.</summary>
    public (Vector2 At, float Angle)? Ball => Playing == Mode.Drag ? (PanelMotion.BallSpot(Yaw), clock * 5) : null;

    private Mode Current => Brush is not null ? Mode.Move : Playing ?? (asleep ? Mode.Sleep : Mode.Move);

    private Framing Goal => Framing.Home.Holding(Reach.Of(Shown, Current == Mode.Move ? PanelMotion.Idle : PanelMotion.For(Current)));

    public void Play(Mode mode)
    {
        Blend();
        clock = 0;
        Playing = mode;
        Changed?.Invoke();
    }

    public void TurnTo(PanelFacing facing)
    {
        Recentre();
        (aim, spin) = (facing.Yaw(), 0);
    }

    public void Grab()
    {
        Recentre();
        (held, spin, aim) = (true, 0, null);
    }

    public void Drag(float turn, float dt)
    {
        Yaw = WrapPi(Yaw + turn);
        spin = dt > 0 ? Math.Clamp(turn / dt, -12, 12) : 0;
        NoteFacing();
    }

    /// <param name="stopped">The mouse stood still before letting go, so the cat does not keep turning.</param>
    public void Release(bool stopped)
    {
        held = false;
        if (stopped) spin = 0;
    }

    public void Step(float dt)
    {
        Time += dt;
        clock += dt;
        since += dt;
        Grow(dt);
        if (Playing is { } played && clock >= PanelMotion.For(played).Length)
        {
            Blend();
            Playing = null;
            clock = 0;
            Changed?.Invoke();
        }
        var mode = Current;
        if (Time > blinkAt + 0.16f) blinkAt = Time + 1.8f + 2.6f * MathF.Abs(MathF.Sin(Time * 12.9f));
        var target = Brush is not null ? PanelMotion.Posing(Yaw) : PanelMotion.PoseOf(mode, clock, Time, Bump((Time - blinkAt) / 0.16f));
        Pose = since < BlendSeconds ? Pose.Mix(from, target, Smooth(0, BlendSeconds, since)) : target;
        MoveCamera(dt);
        Effect = PanelMotion.EffectOf(mode) is { } kind ? new Effect(kind, clock) : null;
        Turn(dt);
        Sample = Math.Max(0, Sample - dt);
        MoveLens(dt);
    }

    private void Settle()
    {
        Shape = coat.Home();
        Frame = Goal;
        framing = false;
    }

    private void Blend()
    {
        since = 0;
        // Full turns are taken out, or the blend would spin back.
        from = Pose with { Yaw = WrapPi(Pose.Yaw), Pitch = WrapPi(Pose.Pitch), Roll = WrapPi(Pose.Roll) };
    }

    private void Grow(float dt)
    {
        var goal = coat.Home();
        if (Shape == goal) return;
        var k = 1 - MathF.Exp(-dt * 20);
        var far = false;
        foreach (var field in Physique.Fields)
        {
            var d = field.Get(goal) - field.Get(Shape);
            if (MathF.Abs(d) <= 0.001f) continue;
            far = true;
            Shape = field.Set(Shape, field.Get(Shape) + d * k);
        }
        if (!far) Shape = goal;
    }

    /// <summary>Slowly to the place for this motion. When the pose is faster than the camera, the pose decides.</summary>
    private void MoveCamera(float dt)
    {
        var goal = Goal;
        var k = 1 - MathF.Exp(-dt * (goal.Unit < Frame.Unit ? 18 : 7));
        framing = MathF.Abs(goal.Unit - Frame.Unit) + MathF.Abs(goal.Foot - Frame.Foot) > 0.05f;
        Frame = framing ? new Framing(Lerp(Frame.Unit, goal.Unit, k), Lerp(Frame.Foot, goal.Foot, k)) : goal;
        var now = default(Reach).With(Shown, Pose, Time);
        Frame = Frame.Holding(Playing == Mode.Drag ? now.WithBall() : now);
    }

    private void Turn(float dt)
    {
        if (aim is { } goal)
        {
            var d = WrapPi(goal - Yaw);
            Yaw = WrapPi(Yaw + d * (1 - MathF.Exp(-dt * 9)));
            if (MathF.Abs(d) < 0.004f) (Yaw, aim) = (goal, null);
            NoteFacing();
        }
        else if (!held && MathF.Abs(spin) > 0.02f)
        {
            Yaw = WrapPi(Yaw + spin * dt);
            spin *= MathF.Exp(-dt * 5);
            NoteFacing();
        }
    }

    private void NoteFacing()
    {
        var facing = PanelFacings.Nearest(Yaw);
        if (facing == Facing) return;
        Facing = facing;
        Changed?.Invoke();
    }
}
