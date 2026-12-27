using System.Numerics;
using MeowCursor.Core.Motion;
using static MeowCursor.Core.Motion.Maths;

namespace MeowCursor.Core.Panel;

/// <summary>Places one click away. After zooming or moving by hand it is none of them.</summary>
public enum PanelLook { Whole, Head, Body }

/// <summary>
/// How close the large cat is, and what of it is looked at. It remembers a place on the cat, not on the picture: when the cat
/// turns or moves, the same part stays in view. Lengths are in units, like the joints. Port of PanelLens in PanelZoom.swift.
/// </summary>
public readonly record struct PanelLens()
{
    /// <summary>The edges of the patches are still sharp, and one eye fills about half of the picture. Closer than that there is only fur.</summary>
    public const float Most = 8;

    /// <summary>In a close look the canvas leaves this much to the name above it and to the buttons below it, in points of <see cref="Framing.Side"/>.</summary>
    public const float Lid = 16, Trim = 34;

    /// <summary>So close to the whole cat that it is meant.</summary>
    private const float NearlyWhole = 1.06f;

    private const int Chest = 7, FirstBone = 6, LastBone = 9;

    /// <summary>The middle of what can be seen, seen from the middle of the canvas. 1 is the width of the canvas.</summary>
    public static readonly Vector2 Middle = new(0, (Trim - Lid) / 2 / Framing.Side);

    /// <summary>How many times larger it is now, and will be.</summary>
    public float Scale { get; init; } = 1;
    public float Goal { get; private init; } = 1;

    /// <summary>How far the camera still is from a new place.</summary>
    public Vector2 Slip { get; init; }

    /// <summary>The joint it follows: three of the spine, or the head. And how far from it, in the directions of the cat.</summary>
    private int Bone { get; init; } = Chest;
    private Vector3 Away { get; init; }

    /// <summary>Where on the canvas that place is.</summary>
    private Vector2 Spot { get; init; }

    public bool IsMoving => Scale != Goal || Slip != Vector2.Zero;

    public PanelLens To(float goal) => this with { Goal = Math.Clamp(goal < NearlyWhole && goal < Goal ? 1 : goal, 1, Most) };

    /// <summary>Holds a point of the picture at a place on the canvas.</summary>
    public PanelLens Holding(Vector2 point, Vector2 spot, Rig rig, float yaw)
    {
        var bone = Enumerable.Range(FirstBone, LastBone - FirstBone + 1).MinBy(i => Vector2.Distance(rig.OnScreen(i), point));
        var d = point - rig.OnScreen(bone);
        return this with { Bone = bone, Away = Turned(new Vector3(d.X, 0, d.Y / Rig.CosB), -yaw), Spot = spot, Slip = Vector2.Zero };
    }

    /// <summary>Looks at a joint, or a little above it.</summary>
    public PanelLens LookingAt(int bone, float above) => this with { Bone = bone, Away = new Vector3(0, 0, above / Rig.CosB), Spot = Middle };

    /// <summary>Where the middle of the canvas should be now.</summary>
    public Vector2 CentreFor(Rig rig, float yaw, float span) => rig.OnScreen(Bone) + Rig.Project(Turned(Away, yaw)) - Spot * span;

    public PanelLens Step(float dt)
    {
        var k = 1 - MathF.Exp(-dt * 12);
        return this with
        {
            Scale = MathF.Abs(MathF.Log(Goal / Scale)) < 0.004f ? Goal : MathF.Exp(Lerp(MathF.Log(Scale), MathF.Log(Goal), k)),
            Slip = Slip.Length() < 0.0005f ? Vector2.Zero : Slip * (1 - k),
        };
    }

    private static Vector3 Turned(Vector3 v, float a)
    {
        var (sin, cos) = MathF.SinCos(a);
        return new Vector3(v.X * cos - v.Y * sin, v.X * sin + v.Y * cos, v.Z);
    }
}
