using System.Numerics;
using MeowCursor.Core.Motion;
using static MeowCursor.Core.Motion.Maths;

namespace MeowCursor.Core.Coats;

/// <summary>
/// Finds out where on the cat a point of the picture is. The body is the same as in Cat.hlsl: when one changes, the other
/// has to follow. PaintingTests compares both with real pictures. Port of CoatSkin.swift.
/// </summary>
public sealed partial class CoatSkin(Rig rig)
{
    private const float EarCup = 0.040f;

    private readonly Vector4[] u = rig.Uniforms.ToArray();

    private float HeadSize => u[52].X;
    private float LegThickness => u[52].W;

    /// <param name="s">From the middle of the picture, in units, y up.</param>
    /// <returns>A place on the surface, or null next to the cat.</returns>
    public Vector3? Hit(Vector2 s)
    {
        float sin = u[1].X, cos = u[1].Y, x = s.X + u[1].Z, y = s.Y + u[1].W;
        var forward = At(3) * cos - At(4) * sin;
        var start = At(2) * x + (At(3) * sin + At(4) * cos) * y + At(5) - forward * 2.2f;
        var t = 0f;
        for (var i = 0; i < 72 && t < 4.6f; i++)
        {
            var d = Distance(start + forward * t);
            if (d < 0.0012f) return start + forward * t;
            t += Math.Max(d * 0.85f, 0.003f);
        }
        return null;
    }

    // ---- The body: how far a point is from the surface ----

    private Vector3 At(int i) => new(u[i].X, u[i].Y, u[i].Z);

    private static float Melt(float a, float b, float k)
    {
        var h = Math.Max(k - MathF.Abs(a - b), 0) / k;
        return Math.Min(a, b) - h * h * k * 0.25f;
    }

    /// <summary>One bone: the distance, and how far along it is (0 to 1).</summary>
    private static (float Far, float Along) Capsule(Vector3 p, Vector3 a, float ra, Vector3 b, float rb)
    {
        Vector3 pa = p - a, ba = b - a;
        var h = Clamp01(Vector3.Dot(pa, ba) / Math.Max(Vector3.Dot(ba, ba), 1e-6f));
        return ((pa - ba * h).Length() - Lerp(ra, rb, h), h);
    }

    private (float Far, float Along) Bone(Vector3 p, int i) => Capsule(p, At(i), u[i].W, At(i + 1), u[i + 1].W);

    private Vector3 NeckEnd => At(9) - (At(10) + At(12)) * (0.07f * HeadSize);

    private (float Far, float Along) Neck(Vector3 p) => Capsule(p, At(8), 0.098f * u[53].Z, NeckEnd, 0.086f * u[53].Z);

    private float Spine(Vector3 p) => Melt(Melt(Bone(p, 6).Far, Bone(p, 7).Far, 0.05f), Neck(p).Far, 0.08f);

    private Vector3 ToeAt(int leg) => At(16 + leg * 3) + new Vector3(0.022f, 0, -0.002f) * LegThickness;

    private float Toe(Vector3 p, int leg) => ((p - ToeAt(leg)) * new Vector3(0.88f, 1, 1)).Length() - 0.050f * LegThickness;

    private float Leg(Vector3 p, int leg) => Melt(Melt(Bone(p, 14 + leg * 3).Far, Bone(p, 15 + leg * 3).Far, 0.03f), Toe(p, leg), 0.02f);

    private (float Far, float Along) Tail(Vector3 p)
    {
        var nearest = (Far: 1e9f, Along: 0f);
        for (var i = 0; i < 7; i++)
            if (Bone(p, 26 + i) is var bone && bone.Far < nearest.Far) nearest = (bone.Far, (i + bone.Along) / 7);
        return nearest;
    }

    private Vector3 InHead(Vector3 p)
    {
        var d = p - At(9);
        return new Vector3(Vector3.Dot(d, At(10)), Vector3.Dot(d, At(11)), Vector3.Dot(d, At(12))) / HeadSize;
    }

    private float Skull(Vector3 p)
    {
        var q = InHead(p);
        var half = q with { Y = MathF.Abs(q.Y) };
        var d = (q * new Vector3(1.04f, 0.95f, 1.06f) - new Vector3(0, 0, 0.012f)).Length() - 0.188f;
        d = Melt(d, (half - new Vector3(0.060f, 0.066f, -0.055f)).Length() - 0.104f, 0.07f);
        return Melt(d, (half - new Vector3(0.166f, 0.022f, -0.070f)).Length() - 0.058f, 0.055f) * HeadSize;
    }

    private static float Triangle(Vector3 p, Vector3 a, Vector3 b, Vector3 c)
    {
        Vector3 ba = b - a, pa = p - a, cb = c - b, pb = p - b, ac = a - c, pc = p - c, n = Vector3.Cross(ba, ac);
        float Side(Vector3 e, Vector3 v) => Vector3.Dot(Vector3.Cross(e, n), v) < 0 ? -1 : 1;
        static float Edge(Vector3 e, Vector3 v) => (e * Clamp01(Vector3.Dot(e, v) / e.LengthSquared()) - v).LengthSquared();
        if (Side(ba, pa) + Side(cb, pb) + Side(ac, pc) < 2) return MathF.Sqrt(Math.Min(Edge(ba, pa), Math.Min(Edge(cb, pb), Edge(ac, pc))));
        return MathF.Abs(Vector3.Dot(n, pa)) / n.Length();
    }

    /// <param name="p">The point.</param>
    /// <param name="side">0 is the left ear.</param>
    private float Ear(Vector3 p, int side)
    {
        Vector3 a = At(46 + side * 3), b = At(47 + side * 3), tip = At(48 + side * 3);
        var middle = (a + b) * 0.5f - Vector3.Normalize(Vector3.Cross(b - a, tip - a)) * ((side == 0 ? EarCup : -EarCup) * u[53].Y);
        return Math.Min(Triangle(p, a, middle, tip), Triangle(p, middle, b, tip)) - 0.028f;
    }

    private float Distance(Vector3 p)
    {
        var far = (p - new Vector3(0.03f, 0, 0.38f)).Length() - u[52].Z;
        if (far > 0.25f) return far;
        var torso = Spine(p);
        var body = torso;
        for (var i = 0; i < 4; i++) body = Math.Min(body, Melt(torso, Leg(p, i), 0.05f));
        body = Math.Min(body, Melt(torso, Tail(p).Far, 0.035f));
        var near = (p - At(9)).Length() - u[53].X;
        return near > body ? body : Melt(body, Melt(Skull(p), Math.Min(Ear(p, 0), Ear(p, 1)), 0.03f), 0.012f);
    }
}
