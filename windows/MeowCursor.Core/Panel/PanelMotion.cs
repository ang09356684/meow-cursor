using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;

namespace MeowCursor.Core.Panel;

/// <summary>A motion that can be tried in the control panel.</summary>
/// <param name="Mode">Which one.</param>
/// <param name="Length">How long the preview plays it, in seconds.</param>
/// <param name="Still">The moment the small picture shows.</param>
/// <param name="Yaw">Where the cat looks in the small picture.</param>
public sealed record PanelAction(Mode Mode, float Length, float Still, float Yaw);

public sealed record PanelRow(string Id, IReadOnlyList<PanelAction> Actions);

/// <summary>Port of PanelMotion.swift.</summary>
public static class PanelMotion
{
    /// <summary>Where the ball of yarn is while dragging, in the cat's coordinates.</summary>
    public static readonly Vector3 BallAt = new AnimContext().Target + new Vector3(0.12f, 0, 0);
    public const float BallRadius = 0.15f;

    public static IReadOnlyList<PanelRow> Rows { get; } =
    [
        new("click", [Action(Mode.PawL, 0.9f, 0.2f, -52), Action(Mode.PawR, 0.9f, 0.2f, -128), Action(Mode.Both, 1.4f, 0.5f, -78), Action(Mode.Drag, 2.6f, 0.4f, -35)]),
        new("move", [Action(Mode.Roll, 1.8f, 0.80f, -62), Action(Mode.Meow, 0.9f, 0.4f, -65), Action(Mode.Purr, 2.1f, 0.3f, -110), Action(Mode.Dizzy, 2.7f, 1.3f, -120), Action(Mode.Load, 3.2f, 0.1f, -80)]),
        new("idle", [Action(Mode.Sit, 2.6f, 0, -60), Action(Mode.Groom, 3.0f, 1.0f, -55), Action(Mode.Lie, 2.6f, 0, -130), Action(Mode.Sleep, 3.6f, 0, -55), Action(Mode.Stretch, 1.4f, 0.6f, -150)]),
    ];

    /// <summary>Just standing there.</summary>
    public static PanelAction Idle { get; } = Action(Mode.Move, 0, 0, -36);

    public static PanelAction For(Mode mode) => Rows.SelectMany(r => r.Actions).FirstOrDefault(a => a.Mode == mode) ?? Idle;

    /// <summary>Stands still to be painted. Seen from behind, the tail goes to the side, or it would hide the back.</summary>
    public static Pose Posing(float yaw) =>
        Anim.Stand(new AnimContext()) with { TailPitch = 0.55f, TailCurl = 0.06f, TailYawCurl = 0, TailYaw = 1.25f * Maths.Smooth(0.2f, 0.9f, MathF.Sin(yaw)) };

    /// <summary>The pose of a motion after t seconds.</summary>
    public static Pose PoseOf(Mode mode, float t, float time, float blink = 0)
    {
        var c = new AnimContext { Time = time, Blink = blink };
        return mode switch
        {
            Mode.Move => Anim.Stand(c),
            Mode.PawL or Mode.PawR => Anim.Paw(c with { Press = 1 }, t, mode == Mode.PawL),
            Mode.Both => Anim.Both(c, t),
            Mode.Drag => Anim.Drag(c with { Moving = 1, Gait = t * 1.8f }),
            Mode.Load => Anim.Load(c),
            Mode.Roll => Anim.Roll(c with { Spin = t * 7 }),
            Mode.Meow => Anim.Meow(c, t),
            Mode.Purr => Anim.Purr(c, t),
            Mode.Dizzy => Anim.Dizzy(c, t),
            Mode.Sit => Anim.Sit(c),
            Mode.Groom => Anim.Groom(c, t),
            Mode.Lie => Anim.Lie(c),
            Mode.Sleep => Anim.Sleep(c),
            Mode.Stretch => Anim.Stretch(c, t),
            _ => throw new ArgumentOutOfRangeException(nameof(mode)),
        };
    }

    public static EffectKind? EffectOf(Mode mode) => mode switch
    {
        Mode.Purr => EffectKind.Hearts,
        Mode.Sleep => EffectKind.Zzz,
        Mode.Meow => EffectKind.Meow,
        Mode.Dizzy => EffectKind.Stars,
        Mode.Load => EffectKind.LoadDots,
        _ => null,
    };

    /// <summary>Where the ball is on the screen, in units from the feet, y up.</summary>
    public static Vector2 BallSpot(float yaw)
    {
        var (sin, cos) = MathF.SinCos(yaw);
        return Rig.Project(new Vector3(BallAt.X * cos - BallAt.Y * sin, BallAt.X * sin + BallAt.Y * cos, BallRadius));
    }

    public static bool IsBallInFront(float yaw) => MathF.Sin(yaw) < 0.1f;

    private static PanelAction Action(Mode mode, float length, float still, float degrees) => new(mode, length, still, degrees * MathF.PI / 180);
}

/// <summary>A body shape for one click. Values that are not named stay as the cat has them.</summary>
public sealed record PanelPreset(string Id, IReadOnlyDictionary<string, float> Values)
{
    public static IReadOnlyList<PanelPreset> All { get; } =
    [
        new("kitten", new Dictionary<string, float> { ["head"] = 1.2f, ["eye"] = 1.1f, ["ear"] = 0.85f, ["neck"] = 0.9f, ["length"] = 0.84f, ["leg"] = 0.74f, ["legThick"] = 1.1f, ["tail"] = 0.66f }),
        new("chubby", new Dictionary<string, float> { ["girth"] = 1.5f, ["legThick"] = 1.25f, ["neck"] = 0.9f, ["tailThick"] = 1.2f }),
        new("legs", new Dictionary<string, float> { ["leg"] = 1.3f, ["legThick"] = 0.85f, ["neck"] = 1.2f, ["girth"] = 0.9f }),
        new("tail", new Dictionary<string, float> { ["tail"] = 1.3f, ["tailThick"] = 1.35f }),
    ];

    public Physique On(Physique home) => Physique.Fields.Aggregate(home, (p, f) => Values.TryGetValue(f.Id, out var value) ? f.With(p, value) : p);
}

/// <summary>The four fixed directions. Left and right are the cat's own.</summary>
public enum PanelFacing { Front, Left, Back, Right }

public static class PanelFacings
{
    public static float Yaw(this PanelFacing facing) => facing switch
    {
        PanelFacing.Front => -MathF.PI / 2,
        PanelFacing.Left => MathF.PI,
        PanelFacing.Back => MathF.PI / 2,
        _ => 0,
    };

    public static PanelFacing? Nearest(float yaw)
    {
        foreach (var facing in Enum.GetValues<PanelFacing>())
            if (MathF.Abs(Maths.WrapPi(yaw - facing.Yaw())) < 0.12f) return facing;
        return null;
    }

    /// <summary>The side a patch can be seen from.</summary>
    public static PanelFacing FacingOf(this Coat coat, string group)
    {
        if (coat.Shapes.FirstOrDefault(s => s.Group == group) is not { } shape || (shape.Pts ?? shape.Line) is not { Length: > 0 } points) return PanelFacing.Front;
        // On the head the first number is the direction; more than 180 has gone around to the other side.
        if (shape.Part == "head") return points.Average(p => MathF.Abs(p[0])) > 110 ? PanelFacing.Back : PanelFacing.Front;
        float u = points.Average(p => Math.Clamp(p[0], 0, 1.2f)), v = points.Average(p => Math.Clamp(p[1], -180, 180));
        return shape.Part switch
        {
            "earL" or "earR" => PanelFacing.Front,
            "legFL" or "legHL" or "tail" => PanelFacing.Left,
            "legFR" or "legHR" => PanelFacing.Right,
            _ => MathF.Abs(v) > 110 && u > 0.7f ? PanelFacing.Front : MathF.Abs(v) < 12 ? PanelFacing.Back : v > 0 ? PanelFacing.Left : PanelFacing.Right,
        };
    }
}
