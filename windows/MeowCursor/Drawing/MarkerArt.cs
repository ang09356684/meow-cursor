using System.Numerics;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Settings;
using Vortice.Direct2D1;

namespace MeowCursor.Drawing;

/// <summary>
/// The mark on the click: a dot, or a ball of yarn while dragging. Port of Marker.swift and Desktop.pointer.
/// The origin is the click, y goes up, the unit is a point.
/// </summary>
internal sealed class MarkerArt : IDisposable
{
    /// <summary>The side of the picture in points. The ball of yarn can need more, see <see cref="BallSide"/>.</summary>
    public const float Side = 64;
    public const float RippleSeconds = 0.35f;

    private readonly Sketch s;
    private readonly ID2D1Geometry dot, shine, ring, paw;

    public MarkerArt(Sketch sketch)
    {
        s = sketch;
        dot = s.Path(p => p.Ellipse(-3.3f, -3.3f, 6.6f, 6.6f));
        shine = s.Path(p => p.Ellipse(-1.9f, 0.2f, 1.9f, 1.7f));
        ring = s.Path(p => p.Ellipse(-11, -11, 22, 22));
        paw = s.Path(BuildPaw);
    }

    public static float BallSide(float scale) => MathF.Max(Side, MathF.Ceiling((float)Brain.BallRadius(scale) * 2.05f + 6) * 2);

    /// <param name="frame">What the cat does.</param>
    /// <param name="choice">The user's marker.</param>
    /// <param name="hand">The pointer is over something that can be clicked.</param>
    /// <param name="yarn">Colour of the ball.</param>
    /// <param name="scale">The size of the cat: points for one unit.</param>
    public void Draw(in CatFrame frame, MarkerChoice choice, bool hand, uint yarn, float scale)
    {
        if (frame.Yarn)
        {
            Ball(frame, yarn, scale);
            return;
        }
        if (hand && choice != MarkerChoice.Arrow) Ring();
        if (choice == MarkerChoice.None) return;
        Ripple(frame.ClickAge);
        if (choice == MarkerChoice.Arrow) return;   // Windows draws it
        // Shrinks for a moment when pressed; the large dot of a hand cursor does not.
        var grow = hand ? choice == MarkerChoice.Laser ? 1.35f : 1 : PressedSize(frame.ClickAge);
        s.With(Matrix3x2.CreateScale(grow), choice == MarkerChoice.Laser ? Laser : Paw);
    }

    /// <summary>The ring that runs outwards after a click.</summary>
    public void Ripple(float age)
    {
        if (age is < 0 or >= RippleSeconds) return;
        float t = age / RippleSeconds, eased = 1 - (1 - t) * (1 - t), radius = 10 + 14 * eased;
        using var circle = s.Ellipse(0, 0, radius, radius);
        s.Faded(1 - t * t, () =>
        {
            s.Stroke(circle, Sketch.Ink, 5.2f - 2.4f * t);
            s.Stroke(circle, Sketch.White, 4 - 2.4f * t);
            s.Stroke(circle, Sketch.Red, 1.9f - 1.1f * t);
        });
    }

    public void Dispose()
    {
        foreach (var shape in (ID2D1Geometry[])[dot, shine, ring, paw]) shape.Dispose();
    }

    private static float PressedSize(float age) => age is >= 0 and < 0.18f ? 1 - 0.22f * Maths.Bump(age / 0.18f) : 1;

    private void Ring()
    {
        s.Stroke(ring, Sketch.Ink, 4.4f, 0.8f);
        s.Stroke(ring, Sketch.White, 3.2f);
        s.Stroke(ring, Sketch.Red, 1.6f);
    }

    private void Laser()
    {
        // The faint dark line outside the white one makes the dot visible on a light background.
        s.Stroke(dot, Sketch.Ink, 4.4f, 0.55f);
        s.Stroke(dot, Sketch.White, 3.2f);
        s.Fill(dot, Sketch.Red);
        s.Fill(shine, Sketch.White, 0.75f);
    }

    private void Paw()
    {
        s.Stroke(paw, Sketch.White, 5.2f);
        s.Stroke(paw, Sketch.Ink, 1.8f);
        s.Fill(paw, 0xF58FA0);
    }

    private static void BuildPaw(PathBuilder p)
    {
        // The pad: a rounded triangle, narrow at the top
        p.Move(0, 1.6f)
            .Curve(4.7f, -3.3f, 2.6f, 1.6f, 4.7f, -1.2f)
            .Curve(0, -4.7f, 4.7f, -5.9f, 1.7f, -4.7f)
            .Curve(-4.7f, -3.3f, -1.7f, -4.7f, -4.7f, -5.9f)
            .Curve(0, 1.6f, -4.7f, -1.2f, -2.6f, 1.6f)
            .Close();
        foreach (var (x, y, angle) in ((float, float, float)[])[(-5.6f, 1.5f, 0.45f), (-2.1f, 5.0f, 0.12f), (2.1f, 5.0f, -0.12f), (5.6f, 1.5f, -0.45f)])
            p.TurnedEllipse(x, y, 1.45f, 1.95f, angle);
    }

    /// <summary>The middle of the ball is the click. The threads turn with it, the light does not.</summary>
    private void Ball(in CatFrame f, uint colour, float scale)
    {
        var r = (float)Brain.BallRadius(scale);
        var line = MathF.Max(0.9f, r * 0.085f);
        uint dark = Sketch.Mix(colour, Sketch.Ink, 0.38f), light = Sketch.Mix(colour, Sketch.White, 0.45f);
        using var ball = s.Path(p => p.Ellipse(-r, -r, r * 2, r * 2));
        using var tail = Tail(f, r);
        var thread = MathF.Max(1.7f, r * 0.17f);
        s.Stroke(tail, Sketch.White, thread + 5.4f);
        s.Stroke(ball, Sketch.White, 5.6f);
        s.Stroke(tail, Sketch.Ink, thread + 1.8f);
        s.Stroke(ball, Sketch.Ink, 1.9f);
        s.Stroke(tail, colour, thread);
        s.Fill(ball, colour);

        var angle = f.YarnAngle;
        s.Clip(ball, () =>
        {
            s.With(Matrix3x2.CreateRotation(angle), () =>
            {
                foreach (var (turn, offset) in ((float, float)[])[(0.3f, 0.55f), (2.45f, 0.35f), (4.5f, 0.62f)])
                    s.With(Matrix3x2.CreateRotation(turn), () => Threads(r, offset, line, colour, dark, light));
            });
            // Dark at the lower right …
            using var shade = s.Path(p => p.Rectangle(-r * 2, -r * 2, r * 4, r * 4).Ellipse(-r * 1.22f, -r * 0.80f, r * 2.05f, r * 2.05f), evenOdd: true);
            s.Fill(shade, Sketch.Ink, 0.16f);
        });
        // … and light at the upper left
        using var glint = s.Path(p => p.Ellipse(-r * 0.24f, -r * 0.12f, r * 0.48f, r * 0.24f));
        s.With(Matrix3x2.CreateRotation(0.7f) * Matrix3x2.CreateTranslation(-r * 0.42f, r * 0.48f), () => s.Fill(glint, Sketch.White, 0.6f));
    }

    /// <summary>The loose end lies on the ground in front of the cat and wags while the ball rolls.</summary>
    private ID2D1PathGeometry Tail(in CatFrame f, float r)
    {
        var (sin, cos) = MathF.SinCos(f.Yaw);
        Vector2 along = new(cos, sin * 0.55f), across = new(-along.Y, along.X);
        var wag = MathF.Sin(f.YarnAngle * 0.7f) * r * 0.22f;
        Vector2 At(float d, float side) => new(along.X * d + across.X * side, -r * 0.62f + along.Y * d + across.Y * side);
        Vector2 start = At(r * 0.3f, 0), middle = At(r * 1.45f, wag), end = At(r * 1.95f, r * 0.05f + wag);
        Vector2 a = At(r * 0.8f, -r * 0.40f), b = At(r * 1.15f, -r * 0.42f + wag), c = At(r * 1.62f, r * 0.28f + wag), d = At(r * 1.85f, r * 0.34f + wag);
        return s.Path(p => p.Move(start.X, start.Y).Curve(middle.X, middle.Y, a.X, a.Y, b.X, b.Y).Curve(end.X, end.Y, c.X, c.Y, d.X, d.Y));
    }

    /// <summary>One bundle of curved threads. Three of them in different directions cover the ball.</summary>
    private void Threads(float r, float offset, float line, uint colour, uint dark, uint light)
    {
        float cy = -r * (1.5f + offset), inner = r * (1.25f + offset * 0.55f);
        using var band = s.Path(p => p.Arc(0, cy, inner + r * 0.92f, 0, MathF.PI).Arc(0, cy, inner, MathF.PI, 0).Close());
        s.Fill(band, colour);
        for (var i = 0; i <= 4; i++)
        {
            var radius = inner + r * 0.23f * i;
            using var arc = s.Path(p => p.Arc(0, cy, radius, 0, MathF.PI));
            s.Stroke(arc, i == 2 ? light : dark, line);
        }
    }
}
