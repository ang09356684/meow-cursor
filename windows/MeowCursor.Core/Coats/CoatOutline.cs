using MeowCursor.Core.Motion;

namespace MeowCursor.Core.Coats;

/// <summary>
/// Turns the few points of a patch into the line that is really drawn: a smooth curve through every point, with a slightly
/// ragged edge that looks like fur. Port of Coat.path in the Mac version.
/// </summary>
public static class CoatOutline
{
    /// <summary>The side of one coat texture in pixels.</summary>
    public const int TextureSize = 1024;

    private const double PixelsPerStep = 7, FurPixels = 7, LinePixels = 800;

    /// <summary>The closed outline of a patch in texture pixels, y up.</summary>
    public static IReadOnlyList<D2> Patch(CoatShape shape, int part) =>
        shape.Pts is { Length: > 2 } points ? Curve(OnTexture(shape, points, part), closed: true, (shape.Fur ?? 1) * FurPixels) : [];

    /// <summary>The open line of a stripe in texture pixels, y up.</summary>
    public static IReadOnlyList<D2> Stripe(CoatShape shape, int part) =>
        shape.Line is { Length: > 1 } points ? Curve(OnTexture(shape, points, part), closed: false, 0) : [];

    public static double StripeWidth(CoatShape shape) => (shape.Width ?? 0.02f) * LinePixels;

    private static D2[] OnTexture(CoatShape shape, float[][] points, int part)
    {
        // Painted shapes use the whole texture. CoatPainter squeezes the traced ones into their part of it.
        var range = shape.Brush == true ? Coat.Canvas(part) : Coat.Range(part);
        return Array.ConvertAll(points, q => shape.Place(q, range) * TextureSize);
    }

    /// <summary>A Catmull-Rom curve.</summary>
    private static List<D2> Curve(D2[] p, bool closed, double fur)
    {
        var n = p.Length;
        var curve = new List<D2>();
        D2 At(int k) => closed ? p[(k + n) % n] : p[Math.Clamp(k, 0, n - 1)];
        for (var i = 0; i < (closed ? n : n - 1); i++)
        {
            D2 a = At(i - 1), b = At(i), c = At(i + 1), d = At(i + 2);
            var steps = Math.Max(2, (int)((c - b).Length / PixelsPerStep));
            for (var s = 0; s < steps; s++)
            {
                var t = s / (double)steps;
                curve.Add(new D2(Blend(a.X, b.X, c.X, d.X, t), Blend(a.Y, b.Y, c.Y, d.Y, t)));
            }
        }
        if (!closed) curve.Add(p[n - 1]);
        return closed && fur > 0 ? Ragged(curve, fur) : curve;
    }

    private static double Blend(double a, double b, double c, double d, double t) =>
        0.5 * (2 * b + (c - a) * t + (2 * a - 5 * b + 4 * c - d) * t * t + (3 * b - a - 3 * c + d) * t * t * t);

    /// <summary>Moves every point a little out or in. Always the same way, so a coat never changes between two drawings.</summary>
    private static List<D2> Ragged(List<D2> source, double fur)
    {
        var count = source.Count;
        var result = new List<D2>(count);
        for (var i = 0; i < count; i++)
        {
            D2 along = source[(i + 1) % count] - source[(i + count - 1) % count];
            var length = Math.Max(along.Length, 0.001);
            var k = Noise(i) * fur * (i % 2 == 0 ? 1 : -0.6);
            result.Add(source[i] + new D2(-along.Y / length * k, along.X / length * k));
        }
        return result;
    }

    /// <summary>From -1 to 1.</summary>
    private static float Noise(int i)
    {
        var s = MathF.Sin(i * 127.1f + 311.7f) * 43758.5453f;
        return (s - MathF.Floor(s)) * 2 - 1;
    }
}
