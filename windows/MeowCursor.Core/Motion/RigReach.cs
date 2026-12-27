using System.Numerics;
using static System.MathF;

namespace MeowCursor.Core.Motion;

/// <summary>
/// The parts of a cat as seen from the camera: flat lines and dots with a thickness. The shader needs many steps to find out
/// that a ray passes the cat, and most rays do. The distance on the picture is never more than the real one, so it tells in one
/// step which rays can miss everything, which parts the others come near to, and where on their way.
/// The shader reads <see cref="Values"/> as "Reach"; both have to change together. Only the Windows version has this.
/// </summary>
public sealed class RigReach
{
    /// <summary>Back and neck, four legs, tail, two ears, in this order.</summary>
    public const int LineCount = 3 + 4 * 2 + 7 + 2;

    /// <summary>Four paws, then the skull: the whole, both cheeks, both sides of the muzzle. Then collar and bell, for cats that wear them.</summary>
    public const int DotCount = 4 + 5 + 2;

    public const int ValueCount = LineCount * 3 + DotCount;

    // How far the shadow reaches on the ground, and how much higher than the ground it is calculated. The same as in the shader.
    private const float ShadowReach = 0.17f, ShadowHeight = 0.07f;

    /// <summary>More than parts that melt into each other ever bulge out (smin in the shader).</summary>
    private const float Bulge = 0.04f;

    /// <summary>The camera is this far away from the middle of the picture, as in the shader.</summary>
    private const float CameraDistance = 2.2f;

    private readonly Vector4[] values = new Vector4[ValueCount];
    private readonly Vector3 right, up, forward, origin;
    private int lines, dots;
    private Vector2 low = new(float.MaxValue), high = new(float.MinValue);

    private RigReach(ReadOnlySpan<Vector4> u)
    {
        float sin = u[1].X, cos = u[1].Y;
        right = Xyz(u[2]);
        up = Xyz(u[3]) * sin + Xyz(u[4]) * cos;
        forward = Xyz(u[3]) * cos - Xyz(u[4]) * sin;
        origin = Xyz(u[5]);
        AddLines(u);
        AddDots(u);
        var edge = new Vector2(Max(u[2].W + u[3].W + 2 * u[0].Z, ShadowReach) + Bulge);
        Low = low - edge - new Vector2(0, ShadowHeight * cos);
        High = high + edge;
    }

    public ReadOnlySpan<Vector4> Values => values;

    /// <summary>Outside of these two corners there is neither cat nor outline nor shadow. In units from the feet, y up.</summary>
    public Vector2 Low { get; }
    public Vector2 High { get; }

    public static RigReach Of(Rig rig) => new(rig.AllUniforms);

    private void AddLines(ReadOnlySpan<Vector4> u)
    {
        float headSize = u[52].X, neckThick = u[53].Z;
        AddLine(u[6], u[7]);
        AddLine(u[7], u[8]);
        AddLine(new Vector4(Xyz(u[8]), 0.098f * neckThick), new Vector4(Xyz(u[9]) - (Xyz(u[10]) + Xyz(u[12])) * (0.07f * headSize), 0.086f * neckThick));
        for (var i = 14; i < 26; i += 3)
        {
            AddLine(u[i], u[i + 1]);
            AddLine(u[i + 1], u[i + 2]);
        }
        for (var i = 26; i < 33; i++) AddLine(u[i], u[i + 1]);
        for (var i = 46; i < 52; i += 3)
        {
            // An ear is a triangle, folded in the middle: as wide as its root at the bottom, a point at the top.
            Vector3 inner = Xyz(u[i]), outer = Xyz(u[i + 1]);
            var wide = Max((inner - outer).Length() * 0.5f, 0.040f * u[53].Y);
            AddLine(new Vector4((inner + outer) * 0.5f, wide + 0.028f), new Vector4(Xyz(u[i + 2]), 0.028f));
        }
    }

    private void AddDots(ReadOnlySpan<Vector4> u)
    {
        float headSize = u[52].X, legThick = u[52].W;
        for (var i = 16; i < 28; i += 3) AddDot(Xyz(u[i]) + new Vector3(0.022f, 0, -0.002f) * legThick, 0.050f * legThick, 0.88f);
        Vector3 head = Xyz(u[9]), ahead = Xyz(u[10]), left = Xyz(u[11]), above = Xyz(u[12]);
        Vector3 InHead(float x, float y, float z) => head + (ahead * x + left * y + above * z) * headSize;
        AddDot(InHead(0, 0, 0.012f / 1.06f), 0.188f * headSize, 0.95f);
        AddDot(InHead(0.060f, 0.066f, -0.055f), 0.104f * headSize, 1);
        AddDot(InHead(0.060f, -0.066f, -0.055f), 0.104f * headSize, 1);
        AddDot(InHead(0.166f, 0.022f, -0.070f), 0.058f * headSize, 1);
        AddDot(InHead(0.166f, -0.022f, -0.070f), 0.058f * headSize, 1);
        if (u[55].W > 0.5f) AddDot(Xyz(u[60]), u[60].W, 1);
        if (u[55].W > 1.5f) AddDot(Xyz(u[58]), u[58].W, 1);
    }

    /// <summary>The fourth number of an end is its thickness.</summary>
    private void AddLine(Vector4 from, Vector4 to)
    {
        Vector2 a = Flat(Xyz(from)), b = Flat(Xyz(to)), along = b - a;
        float length = Max(along.Length(), 1e-4f), grows = to.W - from.W;
        // Towards the thicker end the nearest circle is not the one straight below. Seen from its end, a line is only its thicker circle.
        var lean = grows / length;
        lean = Abs(lean) > 0.99f ? Sign(lean) * 1e4f : lean / Sqrt(1 - lean * lean);
        values[lines * 3] = new Vector4(a, along.X, along.Y);
        values[lines * 3 + 1] = new Vector4(1 / (length * length), lean, from.W, grows);
        values[lines * 3 + 2] = new Vector4(Depth(Xyz(from)), Depth(Xyz(to)) - Depth(Xyz(from)), 1 / length, 0);
        lines++;
        Grow(a, from.W);
        Grow(b, to.W);
    }

    /// <param name="at">The middle.</param>
    /// <param name="thick">The radius.</param>
    /// <param name="shrink">The shader squeezes some of them: the distance is at least this much of the real one.</param>
    private void AddDot(Vector3 at, float thick, float shrink)
    {
        var flat = Flat(at);
        values[LineCount * 3 + dots++] = new Vector4(flat, Depth(at), thick);
        Grow(flat, thick / shrink);
    }

    private void Grow(Vector2 at, float thick)
    {
        low = Vector2.Min(low, at - new Vector2(thick));
        high = Vector2.Max(high, at + new Vector2(thick));
    }

    private float Depth(Vector3 p) => Vector3.Dot(p - origin, forward) + CameraDistance;

    private Vector2 Flat(Vector3 p) => new(Vector3.Dot(p - origin, right), Vector3.Dot(p - origin, up));

    private static Vector3 Xyz(Vector4 v) => new(v.X, v.Y, v.Z);
}
