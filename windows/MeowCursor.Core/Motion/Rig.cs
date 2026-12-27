using System.Numerics;
using MeowCursor.Core.Coats;
using static MeowCursor.Core.Motion.Maths;
using static System.MathF;

namespace MeowCursor.Core.Motion;

/// <summary>How the picture is taken, apart from the cat itself.</summary>
/// <param name="Pixels">Size of the picture.</param>
/// <param name="UnitsPerPixel">How much of the cat one pixel covers.</param>
/// <param name="Ink">Width of the dark outline, in units.</param>
/// <param name="Border">Width of the white edge around it, in units.</param>
/// <param name="Time">Seconds, only used by the dizzy eyes.</param>
public readonly record struct RigView(Vector2 Pixels, float UnitsPerPixel, float Ink, float Border, float Time)
{
    /// <summary>What is in the middle of the picture, in units from the feet. Missing means <see cref="Rig.CanvasCenter"/>.</summary>
    public Vector2? Centre { get; init; }

    /// <summary>Small pictures that lie on paper have no shadow on the ground.</summary>
    public bool HasNoShadow { get; init; }
}

/// <summary>
/// Turns a pose into the joints the shader draws. The numbers in <see cref="Uniforms"/> are explained at the top of
/// the shader; both have to change together. Port of Rig.swift.
/// </summary>
public sealed class Rig
{
    /// <summary>With a collar; the last ones are only used by cats that wear one.</summary>
    public const int UniformCount = Collar.First + Collar.Count;

    private const int WithoutCollar = Collar.First + 1;

    /// <summary>The side of the square picture, in units.</summary>
    public const float CanvasSpan = 2.5f;

    private const float CamPitch = 27 * PI / 180;
    private static readonly Vector3 Centre = new(0, 0, 0.27f);

    public static readonly float SinB = Sin(CamPitch), CosB = Cos(CamPitch);

    /// <summary>Where the middle of the picture is, seen from the feet.</summary>
    public static readonly Vector2 CanvasCenter = new(0, 0.58f);

    private const float ShadowDarkness = 0.26f;

    private readonly Vector4[] u = new Vector4[UniformCount];
    private bool wearsCollar;

    private Rig() { }

    public ReadOnlySpan<Vector4> Uniforms => u.AsSpan(0, wearsCollar ? UniformCount : WithoutCollar);

    /// <summary>As many as the shader has room for. Without a collar the last ones are 0.</summary>
    public ReadOnlySpan<Vector4> AllUniforms => u;

    /// <summary>The middle of the head on the screen, in units from the feet, y up.</summary>
    public Vector2 HeadScreen { get; private set; }

    /// <summary>From the world (x right, y away, z up) to the screen.</summary>
    public static Vector2 Project(Vector3 w) => new(w.X, w.Y * SinB + w.Z * CosB);

    public static Rig Build(in Pose pose, float yaw, Coat coat, in RigView view)
    {
        var rig = new Rig();
        rig.Fill(pose, yaw, coat, view);
        return rig;
    }

    /// <summary>A joint on the screen, in units from the feet, y up.</summary>
    public Vector2 OnScreen(int uniform) => Project(InWorld(uniform));

    /// <summary>A joint in the world: x right, y away, z up.</summary>
    public Vector3 InWorld(int uniform)
    {
        var inverse = new Mat3(Xyz(u[2]), Xyz(u[3]), Xyz(u[4]));
        return inverse.Transposed * (Xyz(u[uniform]) - Xyz(u[5]));
    }

    /// <summary>A direction in the world.</summary>
    internal Vector3 Turned(int uniform) => new Mat3(Xyz(u[2]), Xyz(u[3]), Xyz(u[4])).Transposed * Xyz(u[uniform]);

    /// <summary>Only the head is left: everything else becomes a small dot inside it. The dots stay apart, or the shader could not tell a direction.</summary>
    public void KeepOnlyHead()
    {
        var head = Xyz(u[9]);
        for (var i = 6; i < 34; i++)
            if (i is <= 8 or >= 14) u[i] = new Vector4(head + new Vector3(-0.05f, 0, i % 3 * 0.01f), 0.03f);
        Array.Clear(u, Collar.First, Collar.Count);   // there is no neck left
        wearsCollar = false;
    }

    /// <summary>The factors of one body shape. As a ball the differences shrink, or the ball would not be round.</summary>
    private readonly record struct Body(float Head, float Girth, float Leg, float Length, float Neck, float LegThick, float Tail, float Ear, float EarOpen, float Ball)
    {
        public static Body From(Physique b, float girth)
        {
            var ball = Clamp01(girth / 0.10f);
            float Fit(float v, float keep = 0) => 1 + (v - 1) * (1 - ball * (1 - keep));
            return new Body(Fit(b.Head, 0.3f), Fit(b.Girth, 0.4f), Fit(b.Leg), Fit(b.Length), Fit(b.Neck), b.LegThick, Fit(b.Tail), Fit(b.Ear, 0.5f), Fit(b.EarSpread) - 1, ball);
        }
    }

    private void Fill(in Pose source, float yaw, Coat coat, in RigView view)
    {
        // The whole cat: world = Rz(yaw) * (Rpr * (p - c) + c) + lift
        var rpr = Mat3.AboutY(source.Pitch) * Mat3.AboutX(source.Roll);
        var rz = Mat3.AboutZ(yaw + source.Yaw);
        var inverse = rpr.Transposed * rz.Transposed;
        var lift = new Vector3(0, 0, source.Lift);

        u[0] = new Vector4(view.Pixels, view.UnitsPerPixel, view.Time);
        var centre = view.Centre ?? CanvasCenter;
        u[1] = new Vector4(SinB, CosB, centre.X, centre.Y);
        u[2] = new Vector4(inverse.X, view.Ink);
        u[3] = new Vector4(inverse.Y, view.Border);
        u[4] = new Vector4(inverse.Z, view.HasNoShadow ? 0 : ShadowDarkness);
        u[5] = new Vector4(Centre - rpr.Transposed * Centre - inverse * lift, source.EyeOpen);

        var shape = coat.Physique ?? new Physique();
        var body = Body.From(shape, source.Girth);
        var p = Proportion(source, body, out var neck);
        var (along, up) = PlaceSpine(p, body);
        var head = p.Head + neck;
        PlaceHead(p, head, body);
        PlaceLegs(p, along, up, body);
        PlaceTail(p, along, up, body, shape.TailThick);
        PlaceColours(coat);
        var tipReach = PlaceEars(p, head, body);
        PlaceBounds(shape, body, tipReach);
        if (coat.Collar is { } collar)
            wearsCollar = Collar.Put(u, Coat.Rgb(collar), coat.Bell == true ? Coat.Rgb(coat.ColorOf("bell")) : null, body.Ball, Uprightness(p), inverse * -Vector3.UnitY);

        HeadScreen = Project(rz * (rpr * (head - Centre) + Centre) + lift);
    }

    /// <summary>Motions are written for the standard body; this moves the joints for the real one. Nothing moves when all factors are 1.</summary>
    private static Pose Proportion(in Pose source, in Body b, out Vector3 neck)
    {
        var p = source;
        var (leg, girth) = (b.Leg, b.Girth);
        // Longer legs lift the standing body; lying down it only makes room for a thicker one.
        float Rise(float z, float top) => (leg - 1) * Max(0, Min(z, top) - 0.06f) * Smooth(0.13f, 0.17f, z) + 0.12f * (girth - 1) * (1 - Smooth(0.16f, 0.32f, z));
        p.Hip += new Vector3(0, 0, Rise(p.Hip.Z, 0.45f));
        p.Chest += new Vector3(0, 0, Rise(p.Chest.Z, 0.42f));
        // The front stays, because the paws must reach the click. The body grows backwards and upwards.
        var longer = (source.Chest - source.Hip) * (b.Length - 1);
        p.Hip -= new Vector3(longer.X, longer.Y, 0);
        if (longer.Z > 0) p.Chest += new Vector3(0, 0, longer.Z);
        else p.Hip -= new Vector3(0, 0, longer.Z);

        Vector3 dHip = p.Hip - source.Hip, dChest = p.Chest - source.Chest;
        var free = 1 - Clamp01(p.Pin);
        // Paws on the ground stay, lifted ones go with the body, and a thick cat stands wider. They turn last, or the feet of a
        // long or a short cat would slide.
        Vector3 Paw(Vector3 q, Vector3 d, float free, float side, float turn)
        {
            var at = q + new Vector3(d.X, d.Y + side * 0.04f * (girth - 1) * free, d.Z * Smooth(0.10f, 0.35f, q.Z) * free);
            var (sin, cos) = SinCos(turn);
            return new Vector3(at.X * cos - at.Y * sin, at.X * sin + at.Y * cos, at.Z);
        }
        p.PawFL = Paw(p.PawFL, dChest, free, 1, p.PawTurnFL);
        p.PawFR = Paw(p.PawFR, dChest, free, -1, p.PawTurnFR);
        p.PawHL = Paw(p.PawHL, dHip, 1, 1, p.PawTurnHL);
        p.PawHR = Paw(p.PawHR, dHip, 1, -1, p.PawTurnHR);

        // A little more neck, so that the head does not hide the nape. A larger head moves out, away from the chest.
        neck = Normalize(source.Head - source.Chest + new Vector3(1e-4f, 0, 0))
            * (0.045f * Clamp01(1 - source.Girth * 12) + 0.35f * (b.Neck - 1) + 0.12f * (b.Head - 1));
        p.Head += dChest + new Vector3(0, 0, 0.17f * (b.Head - 1) * (1 - Smooth(0.25f, 0.45f, source.Head.Z)));
        return p;
    }

    private (Vector3 Along, Vector3 Up) PlaceSpine(in Pose p, in Body b)
    {
        var along = Normalize(p.Chest - p.Hip + new Vector3(1e-4f, 0, 0));
        var up = Normalize(Vector3.Cross(along, Vector3.UnitY));
        var middle = (p.Hip + p.Chest) * 0.5f + up * p.Arch;
        u[6] = new Vector4(p.Hip, 0.120f * b.Girth + p.Girth);
        u[7] = new Vector4(middle, 0.114f * b.Girth + p.Girth);
        u[8] = new Vector4(p.Chest, 0.118f * b.Girth + p.Girth);
        return (along, up);
    }

    private void PlaceHead(in Pose p, Vector3 head, in Body b)
    {
        var turn = Mat3.AboutZ(p.HeadYaw) * Mat3.AboutY(-p.HeadPitch) * Mat3.AboutX(p.HeadRoll);
        u[9] = new Vector4(head, 0.196f * b.Head);
        u[10] = new Vector4(turn.X, p.EyeHappy);
        u[11] = new Vector4(turn.Y, p.Mouth);
        u[12] = new Vector4(turn.Z, p.EarBack);
        u[13] = new Vector4(p.LookY, p.LookZ, p.Dizzy, 0);
    }

    private void PlaceLegs(in Pose p, Vector3 along, Vector3 up, in Body b)
    {
        var left = Vector3.Cross(up, along);
        Vector3 shoulder = p.Chest + along * 0.02f - up * 0.05f, hip = p.Hip - along * 0.02f - up * 0.04f;
        var hindBend = Normalize(Vector3.UnitX + new Vector3(-0.4f, 0, 1.4f) * p.KneeUp);
        ReadOnlySpan<Vector3> paws = [p.PawFL, p.PawFR, p.PawHL, p.PawHR];
        // Elbows and knees never go below the ground, except when the cat rolls or lies on its side.
        var level = Uprightness(p);
        for (var i = 0; i < 4; i++)
        {
            var front = i < 2;
            float side = i % 2 == 0 ? 1 : -1, segment = (front ? 0.18f : 0.19f) * b.Leg, joint = (front ? 0.045f : 0.054f) * b.LegThick;
            var root = (front ? shoulder : hip) + left * (side * (front ? 0.070f : 0.075f) * (1 + 0.6f * (b.Girth - 1)));
            var knee = Bend(root, paws[i], segment, segment, front ? -Vector3.UnitX : hindBend);
            var ground = joint - p.Lift;
            if (knee.Z < ground) knee.Z = Lerp(knee.Z, ground, level);
            u[14 + i * 3] = new Vector4(root, (front ? 0.060f : 0.086f) * b.LegThick);
            u[15 + i * 3] = new Vector4(knee, joint);
            u[16 + i * 3] = new Vector4(paws[i], 0.041f * b.LegThick);
        }
    }

    /// <summary>1 on its feet, 0 while the cat rolls or lies on its side.</summary>
    private static float Uprightness(in Pose p) => (1 - Smooth(0.25f, 0.6f, Abs(p.Roll))) * (1 - Smooth(0.2f, 0.5f, Abs(p.Pitch)));

    /// <summary>The joint between two points for two given lengths. Too far apart, the leg gets longer instead of breaking.</summary>
    private static Vector3 Bend(Vector3 from, Vector3 to, float l1, float l2, Vector3 bend)
    {
        var d = to - from;
        var length = Max(d.Length(), 1e-4f);
        if (length >= (l1 + l2) * 0.999f) return from + d * (l1 / (l1 + l2));
        var direction = d / length;
        var a = Max(-l1, Min(l1, (l1 * l1 - l2 * l2 + length * length) / (2 * length)));
        var n = bend - direction * Vector3.Dot(bend, direction);
        n = n.Length() < 1e-4f ? Vector3.UnitZ : Normalize(n);
        return from + direction * a + n * Sqrt(Max(0, l1 * l1 - a * a));
    }

    private void PlaceTail(in Pose p, Vector3 along, Vector3 up, in Body b, float thick)
    {
        var segment = 0.088f * b.Tail;
        var at = p.Hip - along * 0.09f + up * (0.055f * b.Girth);
        // A long body with a long tail stretched out would leave the picture; the part that is too long is shortened.
        var flat = new Vector2(at.X, at.Y);
        var start = flat.Length();
        float pitch = p.TailPitch, yaw = p.TailYaw;
        for (var i = 0; i < 7; i++)
        {
            flat += new Vector2(-Cos(pitch) * Cos(yaw), Cos(pitch) * Sin(yaw)) * segment;
            pitch += p.TailCurl;
            yaw += p.TailYawCurl;
        }
        var room = CanvasSpan / 2 - 0.04f - 0.05f * thick;
        var shrink = flat.Length() > room ? Max(0.3f, (room - start) / (flat.Length() - start)) : 1;

        var upright = Abs(p.Roll) < 0.6f && Abs(p.Pitch) < 0.4f;
        (pitch, yaw) = (p.TailPitch, p.TailYaw);
        for (var i = 0; i < 8; i++)
        {
            u[26 + i] = new Vector4(at, (i == 0 ? 0.046f : Lerp(0.043f, 0.034f, i / 7f)) * thick);
            at += new Vector3(-Cos(pitch) * Cos(yaw), Cos(pitch) * Sin(yaw), Sin(pitch)) * (segment * shrink);
            if (upright) at.Z = Max(at.Z, 0.045f * thick);
            pitch += p.TailCurl;
            yaw += p.TailYawCurl;
        }
    }

    private void PlaceColours(Coat coat)
    {
        u[42] = new Vector4(Coat.Rgb(coat.Eye), 1);
        u[43] = new Vector4(Coat.Rgb(coat.Nose), 1);
        u[54] = new Vector4(Coat.Rgb(coat.EyeR ?? coat.Eye), 1);
        u[44] = new Vector4(Coat.Rgb(coat.EarInner), 1);
        u[45] = new Vector4(0.20f, 0.16f, 0.16f, 1);
    }

    /// <summary>Three points for each ear: inner root, outer root, tip. Returns how far the tips are from the middle of the head.</summary>
    private float PlaceEars(in Pose p, Vector3 head, in Body b)
    {
        var e = p.EarBack;
        // Large ears that open to the outside, so that they have a width from the side as well.
        ReadOnlySpan<Vector3> points =
        [
            new(0.046f, 0.050f, 0.142f),
            new(-0.056f, 0.170f, 0.074f),
            new(-0.020f - 0.19f * e, 0.206f + 0.04f * e + 0.16f * b.EarOpen, 0.314f - 0.10f * e - 0.10f * Max(0, b.EarOpen)),
        ];
        var root = new Vector3(-0.005f, 0.110f, 0.108f);
        Vector3 forward = Xyz(u[10]), left = Xyz(u[11]), up = Xyz(u[12]);
        float reach = 0;
        for (var s = 0; s < 2; s++)
        {
            for (var j = 0; j < 3; j++)
            {
                var w = b.Ear == 1 ? points[j] : root + (points[j] - root) * b.Ear;
                var side = s == 0 ? w.Y : -w.Y;
                u[46 + s * 3 + j] = new Vector4(head + (forward * w.X + left * side + up * w.Z) * b.Head, 0);
                reach = Max(reach, w.Length() * b.Head);
            }
        }
        return reach;
    }

    /// <summary>Spheres around the cat and the head let the shader skip empty space early.</summary>
    private void PlaceBounds(Physique shape, in Body b, float tipReach)
    {
        var middle = new Vector3(0.03f, 0, 0.38f);
        float far = 0;
        foreach (var i in (ReadOnlySpan<int>)[26, 27, 28, 29, 30, 31, 32, 33, 6, 16, 19, 22, 25, 48, 51]) far = Max(far, (Xyz(u[i]) - middle).Length());
        u[52] = new Vector4(b.Head, shape.Eye, Max(0.95f, far + 0.08f), b.LegThick);
        u[53] = new Vector4(Max(0.46f * b.Head, tipReach + 0.09f), b.Head * b.Ear, 1 + (b.Girth - 1) * 0.6f, 0);
    }

    private static Vector3 Xyz(Vector4 v) => new(v.X, v.Y, v.Z);
}
