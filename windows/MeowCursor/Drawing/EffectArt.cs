using System.Numerics;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Text;
using Vortice.Direct2D1;
using RawRectF = Vortice.RawRectF;

namespace MeowCursor.Drawing;

/// <summary>
/// Hearts, Zzz, the speech bubble, stars, shaking lines and loading dots. Port of Effects.swift.
/// The origin is the middle of the feet, y goes up, the unit is a point.
/// </summary>
internal sealed class EffectArt : IDisposable
{
    /// <summary>Effects can leave the picture of the cat by this much on every side, in units.</summary>
    public const float Margin = 0.42f;

    private readonly Sketch s;
    private readonly ID2D1Geometry heart, zed, star, dot;
    private readonly Dictionary<Language, ID2D1Geometry> words = [];

    public EffectArt(Sketch sketch)
    {
        s = sketch;
        // All of them are about 1 wide and high, with the middle at the origin.
        heart = s.Path(p => p.Move(0, -0.48f)
            .Curve(-0.5f, 0.16f, -0.16f, -0.34f, -0.5f, -0.12f).Curve(0, 0.24f, -0.5f, 0.50f, -0.11f, 0.54f)
            .Curve(0.5f, 0.16f, 0.11f, 0.54f, 0.5f, 0.50f).Curve(0, -0.48f, 0.5f, -0.12f, 0.16f, -0.34f).Close());
        zed = s.Path(p => p.Move(-0.42f, 0.5f).Line(0.44f, 0.5f).Line(0.44f, 0.27f).Line(-0.08f, -0.25f).Line(0.46f, -0.25f)
            .Line(0.46f, -0.5f).Line(-0.46f, -0.5f).Line(-0.46f, -0.27f).Line(0.06f, 0.25f).Line(-0.42f, 0.25f).Close());
        star = s.Path(BuildStar);
        dot = s.Path(p => p.Ellipse(-0.5f, -0.5f, 1, 1));
    }

    /// <param name="effects">What to draw.</param>
    /// <param name="head">The middle of the head, in points.</param>
    /// <param name="scale">The size of the cat: points for one unit.</param>
    /// <param name="language">The cat says meow in this language.</param>
    public void Draw(IReadOnlyList<Effect> effects, Vector2 head, float scale, Language language)
    {
        foreach (var e in effects.Where(e => e.Time >= 0))
        {
            switch (e.Kind)
            {
                case EffectKind.Hearts: Hearts(e.Time, head, scale); break;
                case EffectKind.Zzz: Zzz(e.Time, head, scale); break;
                case EffectKind.Meow: Meow(e.Time, head, scale, language); break;
                case EffectKind.Stars: Stars(e.Time, head, scale); break;
                case EffectKind.ShakeLines: ShakeLines(e.Time, scale); break;
                case EffectKind.LoadDots: LoadDots(e.Time, head, scale); break;
                default: throw new ArgumentOutOfRangeException(nameof(effects));
            }
        }
    }

    public void Dispose()
    {
        foreach (var shape in (ID2D1Geometry[])[heart, zed, star, dot, .. words.Values]) shape.Dispose();
    }

    /// <summary>Jumps a little past the final size and comes back.</summary>
    private static float Pop(float t, float seconds)
    {
        var x = Maths.Clamp01(t / seconds) - 1;
        return 1 + 2.70158f * x * x * x + 1.70158f * x * x;
    }

    /// <summary>The ones that are still alive when one starts every few moments, with their number and age.</summary>
    private static IEnumerable<(int Index, float Age)> Alive(float t, float life, float every)
    {
        for (var i = Math.Max(0, (int)((t - life) / every)); i <= Math.Max(0, (int)(t / every)); i++)
        {
            var age = t - i * every;
            if (age > 0 && age < life) yield return (i, age);
        }
    }

    private void Hearts(float t, Vector2 head, float scale)
    {
        const float life = 1.35f;
        foreach (var (i, age) in Alive(t, life, 0.42f))
        {
            float side = i % 2 == 0 ? 1 : -1, k = age / life;
            var x = head.X + side * scale * (0.20f + 0.10f * (i % 3)) + MathF.Sin(age * 5 + i) * scale * 0.04f;
            Sticker(heart, new Vector2(x, head.Y + scale * (0.30f + 0.62f * k)), scale * (i % 3 == 1 ? 0.17f : 0.22f) * Pop(age, 0.25f),
                MathF.Sin(age * 4 + i * 2) * 0.18f, 0xF4708A, 1 - Maths.Smooth(0.62f, 1, k), shine: true);
        }
    }

    private void Zzz(float t, Vector2 head, float scale)
    {
        const float life = 2.7f;
        foreach (var (_, age) in Alive(t, life, 0.9f))
        {
            var k = age / life;
            var at = new Vector2(head.X + scale * (0.14f + 0.52f * k) + MathF.Sin(age * 2.6f) * scale * 0.035f, head.Y + scale * (0.26f + 0.68f * k));
            Sticker(zed, at, scale * (0.105f + 0.115f * k), -0.10f + MathF.Sin(age * 2) * 0.12f, 0x8FB8EE,
                Maths.Smooth(0, 0.10f, k) * (1 - Maths.Smooth(0.78f, 1, k)));
        }
    }

    /// <summary>The speech bubble: pops up within 0.2 seconds and is gone before the meow ends at 0.8.</summary>
    private void Meow(float t, Vector2 head, float scale, Language language)
    {
        var gone = Maths.Smooth(0.62f, 0.76f, t);
        if (gone >= 1) return;
        float side = head.X < -0.02f * scale ? -1 : 1, height = MathF.Max(13, scale * 0.235f);
        var text = Word(language);
        var bounds = text.GetBounds();
        float width = (bounds.Right - bounds.Left) * height + height * 0.95f, boxHeight = height * 1.62f, corner = boxHeight * 0.46f, tip = height * 0.55f;
        var left = side > 0 ? -height * 0.62f : height * 0.62f - width;

        using var box = s.Path(p => p.RoundedRectangle(left, tip, width, boxHeight, corner));
        using var tail = s.Path(p => p.Move(side * height * 0.18f, tip + boxHeight * 0.3f).Line(0, 0).Line(side * height * 0.86f, tip + boxHeight * 0.3f).Close());
        using var bubble = s.Union(box, tail);
        var size = MathF.Max(0.01f, Pop(t, 0.2f)) * (1 - 0.25f * gone);
        var swing = MathF.Sin(MathF.Min(t, 0.5f) * 22) * 0.05f * (1 - MathF.Min(1, t / 0.5f));
        var place = Matrix3x2.CreateScale(size) * Matrix3x2.CreateRotation(swing) * Matrix3x2.CreateTranslation(head.X + side * scale * 0.24f, head.Y + scale * 0.36f);
        s.With(place, () => s.Faded(1 - gone, () =>
        {
            s.Sticker(bubble, Sketch.White, 1.05f, 1.7f);
            s.With(Matrix3x2.CreateScale(height) * Matrix3x2.CreateTranslation(left + width / 2, tip + boxHeight / 2), () => s.Fill(text, Sketch.Ink));
        }));
    }

    /// <summary>Around the head, small behind it and large in front.</summary>
    private void Stars(float t, Vector2 head, float scale)
    {
        const int count = 4;
        var grow = Pop(t, 0.3f);
        var y = MathF.Max(head.Y + scale * 0.30f, scale * 0.70f);   // above the body when the cat lies on the ground
        foreach (var (angle, i) in Enumerable.Range(0, count).Select(i => (Angle: t * 4.6f + i * MathF.Tau / count, i)).OrderByDescending(a => MathF.Sin(a.Angle)))
        {
            var depth = MathF.Sin(angle);   // 1 is behind, -1 in front
            Sticker(star, new Vector2(head.X + MathF.Cos(angle) * scale * 0.44f, y + depth * scale * 0.13f), scale * (0.205f - 0.055f * depth) * grow,
                MathF.Sin(t * 5 + i) * 0.3f, i % 2 == 0 ? 0xFFC93Cu : 0xFFE07A, 1);
        }
    }

    /// <summary>Two short curves on each side of the body.</summary>
    private void ShakeLines(float t, float scale)
    {
        var jitter = MathF.Sin(t * 34) * scale * 0.022f;
        s.Faded(Maths.Smooth(0, 0.08f, t), () =>
        {
            foreach (var side in (float[])[-1, 1])
            {
                foreach (var (radius, half, direction) in ((float, float, float)[])[(0.72f, 0.30f, 1), (0.86f, 0.20f, -1)])
                {
                    var middle = side > 0 ? 0 : MathF.PI;
                    using var arc = s.Path(p => p.Arc(side * jitter * direction, scale * 0.36f, scale * radius, middle - half, middle + half));
                    s.Stroke(arc, Sketch.White, 5.2f);
                    s.Stroke(arc, Sketch.Ink, 2.1f);
                }
            }
        });
    }

    /// <summary>Three dots above the head that jump one after the other.</summary>
    private void LoadDots(float t, Vector2 head, float scale)
    {
        float radius = MathF.Max(2.6f, scale * 0.056f), grow = Pop(t, 0.25f);
        for (var i = 0; i < 3; i++)
        {
            var phase = (t * 1.25f - i * 0.16f) % 1;
            var up = phase is > 0 and < 0.45f ? MathF.Sin(phase / 0.45f * MathF.PI) : 0;
            Sticker(dot, new Vector2(head.X + (i - 1) * radius * 3.5f, head.Y + scale * 0.47f + up * scale * 0.12f), radius * 2 * grow, 0, up > 0.05f ? 0xF9A94Bu : 0xFFD9A0, 1);
        }
    }

    /// <summary>A shape of size 1, made larger without making its lines thicker.</summary>
    /// <summary>Room for one of the small pictures in any direction, with its white edge.</summary>
    private static RawRectF Around(Vector2 at, float size)
    {
        var far = size * 0.8f + 4;
        return new RawRectF(at.X - far, at.Y - far, at.X + far, at.Y + far);
    }

    private void Sticker(ID2D1Geometry shape, Vector2 at, float size, float turn, uint colour, float alpha, bool shine = false)
    {
        if (size <= 0.5f) return;
        var place = Matrix3x2.CreateScale(size) * Matrix3x2.CreateRotation(turn) * Matrix3x2.CreateTranslation(at);
        using var placed = s.Moved(shape, place);
        s.Faded(alpha, () =>
        {
            s.Sticker(placed, colour, 0.95f, 1.5f);
            if (!shine) return;
            using var glint = s.Path(p => p.Ellipse(-0.33f, 0.10f, 0.2f, 0.16f));
            using var glintPlaced = s.Moved(glint, place);
            s.Fill(glintPlaced, Sketch.White, 0.8f);
        }, Around(at, size));
    }

    private static void BuildStar(PathBuilder p)
    {
        for (var i = 0; i < 10; i++)
        {
            float angle = i * MathF.PI / 5 + MathF.PI / 2, radius = i % 2 == 0 ? 0.55f : 0.27f;
            var (x, y) = (MathF.Cos(angle) * radius, MathF.Sin(angle) * radius);
            if (i == 0) p.Move(x, y);
            else p.Line(x, y);
        }
        p.Close();
    }

    private ID2D1Geometry Word(Language language)
    {
        if (words.TryGetValue(language, out var known)) return known;
        return words[language] = s.Path(p =>
        {
            foreach (var figure in MeowText.For(language))
            {
                p.Move(figure[0].X, figure[0].Y);
                foreach (var point in figure.Skip(1)) p.Line(point.X, point.Y);
                p.Close();
            }
        });
    }
}
