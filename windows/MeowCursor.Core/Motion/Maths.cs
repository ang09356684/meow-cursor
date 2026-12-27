using System.Numerics;

namespace MeowCursor.Core.Motion;

/// <summary>The small helpers at the end of Pose.swift and the top of Brain.swift.</summary>
public static class Maths
{
    public static float Clamp01(float x) => MathF.Min(1, MathF.Max(0, x));

    public static float Smooth(float a, float b, float x)
    {
        var t = Clamp01((x - a) / (b - a));
        return t * t * (3 - 2 * t);
    }

    public static float Lerp(float a, float b, float t) => a + (b - a) * t;

    public static Vector3 Mix(Vector3 a, Vector3 b, float t) => a + (b - a) * t;

    /// <summary>Up and down once: 0, 1, 0.</summary>
    public static float Bump(float x) => x is <= 0 or >= 1 ? 0 : MathF.Sin(x * MathF.PI);

    /// <summary>How far to go in this frame. Never overshoots, and does nothing when dt is 0.</summary>
    public static float Ease(float dt, float tau) => 1 - MathF.Exp(-dt / tau);

    /// <summary>The smaller of two distances, with a soft seam where they are about the same. "smin" in the shader.</summary>
    public static float Melt(float a, float b, float k)
    {
        var h = MathF.Max(k - MathF.Abs(a - b), 0) / k;
        return MathF.Min(a, b) - h * h * k * 0.25f;
    }

    /// <summary>One bone: the distance to it, and how far along it is (0 to 1). "cap" in the shader.</summary>
    public static (float Far, float Along) Capsule(Vector3 p, Vector3 a, float ra, Vector3 b, float rb)
    {
        Vector3 pa = p - a, ba = b - a;
        var h = Clamp01(Vector3.Dot(pa, ba) / MathF.Max(Vector3.Dot(ba, ba), 1e-6f));
        return ((pa - ba * h).Length() - Lerp(ra, rb, h), h);
    }

    /// <summary>The same angle between -pi and pi.</summary>
    public static float WrapPi(float a) => a - MathF.Tau * MathF.Floor((a + MathF.PI) / MathF.Tau);

    /// <summary>Like simd_normalize, but a zero vector stays zero.</summary>
    public static Vector3 Normalize(Vector3 v)
    {
        var length = v.Length();
        return length > 0 ? v / length : v;
    }
}

/// <summary>
/// A rotation written the way the Mac does it: three columns, and the vector goes on the right (matrix * vector).
/// System.Numerics puts the vector on the left, which is why this does not use Matrix4x4.
/// </summary>
internal readonly record struct Mat3(Vector3 X, Vector3 Y, Vector3 Z)
{
    public static Mat3 AboutX(float a)
    {
        var (s, c) = MathF.SinCos(a);
        return new Mat3(Vector3.UnitX, new Vector3(0, c, s), new Vector3(0, -s, c));
    }

    public static Mat3 AboutY(float a)
    {
        var (s, c) = MathF.SinCos(a);
        return new Mat3(new Vector3(c, 0, -s), Vector3.UnitY, new Vector3(s, 0, c));
    }

    public static Mat3 AboutZ(float a)
    {
        var (s, c) = MathF.SinCos(a);
        return new Mat3(new Vector3(c, s, 0), new Vector3(-s, c, 0), Vector3.UnitZ);
    }

    public Mat3 Transposed => new(new Vector3(X.X, Y.X, Z.X), new Vector3(X.Y, Y.Y, Z.Y), new Vector3(X.Z, Y.Z, Z.Z));

    public static Vector3 operator *(Mat3 m, Vector3 v) => m.X * v.X + m.Y * v.Y + m.Z * v.Z;

    /// <summary>The right one happens first.</summary>
    public static Mat3 operator *(Mat3 a, Mat3 b) => new(a * b.X, a * b.Y, a * b.Z);
}

/// <summary>A position on the screen or a direction on it. Points, y up, like on the Mac.</summary>
public readonly record struct D2(double X, double Y)
{
    public double Length => Math.Sqrt(X * X + Y * Y);

    public static D2 operator +(D2 a, D2 b) => new(a.X + b.X, a.Y + b.Y);
    public static D2 operator -(D2 a, D2 b) => new(a.X - b.X, a.Y - b.Y);
    public static D2 operator *(D2 a, double k) => new(a.X * k, a.Y * k);
    public static D2 operator /(D2 a, double k) => new(a.X / k, a.Y / k);
}
