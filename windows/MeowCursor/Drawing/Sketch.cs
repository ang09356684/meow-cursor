using System.Numerics;
using Vortice.Direct2D1;
using Vortice.Mathematics;
using FillMode = Vortice.Direct2D1.FillMode;
using RawRectF = Vortice.RawRectF;

namespace MeowCursor.Drawing;

/// <summary>
/// Draws the way the Mac version does: the origin is where the caller put it, y goes up, the unit is a point.
/// The numbers of Marker.swift and Effects.swift can be used as they are.
/// </summary>
internal sealed class Sketch : IDisposable
{
    public const uint Ink = 0x33292A, White = 0xFFFFFF, Red = 0xFF3B3F;

    private readonly ID2D1Factory1 factory;
    private readonly ID2D1DeviceContext canvas;
    private readonly ID2D1StrokeStyle round;
    private readonly ID2D1SolidColorBrush brush;

    public Sketch(GraphicsDevice graphics)
    {
        factory = graphics.Flat;
        canvas = graphics.Canvas;
        round = factory.CreateStrokeStyle(new StrokeStyleProperties { StartCap = CapStyle.Round, EndCap = CapStyle.Round, DashCap = CapStyle.Round, LineJoin = LineJoin.Round, MiterLimit = 10 });
        brush = canvas.CreateSolidColorBrush(new Color4(0, 0, 0, 1));
    }

    /// <summary>Draws into a bitmap.</summary>
    /// <param name="target">Where to draw.</param>
    /// <param name="origin">The origin in pixels from the top left corner.</param>
    /// <param name="pixelsPerPoint">The scale of the monitor.</param>
    /// <param name="clear">Start with an empty picture.</param>
    /// <param name="draw">Does the drawing.</param>
    public void Draw(ID2D1Bitmap1 target, Vector2 origin, float pixelsPerPoint, bool clear, Action draw)
    {
        canvas.Target = target;
        canvas.BeginDraw();
        try
        {
            canvas.Transform = Matrix3x2.Identity;
            if (clear) canvas.Clear(new Color4(0, 0, 0, 0));
            canvas.Transform = Matrix3x2.CreateScale(pixelsPerPoint, -pixelsPerPoint) * Matrix3x2.CreateTranslation(origin);
            draw();
        }
        finally
        {
            var result = canvas.EndDraw();
            canvas.Target = null;
            result.CheckError();
        }
    }

    public ID2D1PathGeometry Path(Action<PathBuilder> build, bool evenOdd = false)
    {
        var path = factory.CreatePathGeometry();
        using var sink = path.Open();
        sink.SetFillMode(evenOdd ? FillMode.Alternate : FillMode.Winding);
        var builder = new PathBuilder(sink);
        build(builder);
        builder.End();
        sink.Close();
        return path;
    }

    public ID2D1Geometry Ellipse(float centreX, float centreY, float radiusX, float radiusY) =>
        factory.CreateEllipseGeometry(new Ellipse(new Vector2(centreX, centreY), radiusX, radiusY));

    public ID2D1Geometry Moved(ID2D1Geometry shape, Matrix3x2 by) => factory.CreateTransformedGeometry(shape, by);

    public ID2D1Geometry Union(ID2D1Geometry a, ID2D1Geometry b)
    {
        var path = factory.CreatePathGeometry();
        using var sink = path.Open();
        a.CombineWithGeometry(b, CombineMode.Union, null, 0.02f, sink);
        sink.Close();
        return path;
    }

    public void Fill(ID2D1Geometry shape, uint colour, float alpha = 1) => canvas.FillGeometry(shape, Brush(colour, alpha));

    public void Stroke(ID2D1Geometry shape, uint colour, float width, float alpha = 1) => canvas.DrawGeometry(shape, Brush(colour, alpha), width, round);

    /// <summary>White edge, dark line and colour, like a sticker.</summary>
    public void Sticker(ID2D1Geometry shape, uint colour, float ink, float border)
    {
        Stroke(shape, White, (ink + border) * 2);
        Stroke(shape, Ink, ink * 2);
        Fill(shape, colour);
    }

    /// <summary>Everything drawn inside moves, turns or grows. The innermost change happens first.</summary>
    public void With(Matrix3x2 change, Action draw)
    {
        var before = canvas.Transform;
        canvas.Transform = change * before;
        draw();
        canvas.Transform = before;
    }

    public void Clip(ID2D1Geometry shape, Action draw) => Layer(shape, 1, draw);

    /// <summary>Fades the group as a whole, or the lines below would shine through.</summary>
    /// <param name="alpha">0 is gone, 1 is all there.</param>
    /// <param name="draw">Does the drawing.</param>
    /// <param name="within">Everything is drawn inside of this. Without it the group takes as much work as the whole picture.</param>
    public void Faded(float alpha, Action draw, RawRectF? within = null)
    {
        if (alpha <= 0.01f) return;
        if (alpha >= 0.995f) draw();
        else Layer(null, alpha, draw, within);
    }

    /// <summary>Mixes two colours, t = 1 is all of the second one.</summary>
    public static uint Mix(uint a, uint b, float t)
    {
        uint Channel(int shift)
        {
            float from = a >> shift & 255, to = b >> shift & 255;
            return (uint)MathF.Round(from + (to - from) * t) << shift;
        }
        return Channel(16) | Channel(8) | Channel(0);
    }

    public void Dispose()
    {
        brush.Dispose();
        round.Dispose();
    }

    private void Layer(ID2D1Geometry? mask, float alpha, Action draw, RawRectF? within = null)
    {
        canvas.PushLayer(new LayerParameters1
        {
            ContentBounds = within ?? new RawRectF(float.NegativeInfinity, float.NegativeInfinity, float.PositiveInfinity, float.PositiveInfinity),
            GeometricMask = mask,
            MaskAntialiasMode = AntialiasMode.PerPrimitive,
            MaskTransform = Matrix3x2.Identity,
            Opacity = alpha,
            LayerOptions = LayerOptions1.None,
        }, null!);
        draw();
        canvas.PopLayer();
    }

    private ID2D1SolidColorBrush Brush(uint colour, float alpha)
    {
        brush.Color = new Color4((colour >> 16 & 255) / 255f, (colour >> 8 & 255) / 255f, (colour & 255) / 255f, alpha);
        return brush;
    }
}

/// <summary>Lines, curves and arcs, with the angles and directions of CoreGraphics.</summary>
internal sealed class PathBuilder(ID2D1GeometrySink sink)
{
    private bool open;

    public PathBuilder Move(float x, float y)
    {
        End();
        sink.BeginFigure(new Vector2(x, y), FigureBegin.Filled);
        open = true;
        return this;
    }

    public PathBuilder Line(float x, float y)
    {
        sink.AddLine(new Vector2(x, y));
        return this;
    }

    public PathBuilder Curve(float x, float y, float c1x, float c1y, float c2x, float c2y)
    {
        sink.AddBezier(new BezierSegment { Point1 = new Vector2(c1x, c1y), Point2 = new Vector2(c2x, c2y), Point3 = new Vector2(x, y) });
        return this;
    }

    /// <summary>Goes from one angle to the other. Starts a figure, or continues the open one with a line.</summary>
    public PathBuilder Arc(float cx, float cy, float radius, float from, float to)
    {
        Vector2 At(float a) => new(cx + MathF.Cos(a) * radius, cy + MathF.Sin(a) * radius);
        var start = At(from);
        if (open) Line(start.X, start.Y);
        else Move(start.X, start.Y);
        var pieces = Math.Max(1, (int)MathF.Ceiling(MathF.Abs(to - from) / (MathF.PI / 4)));
        var step = (to - from) / pieces;
        var handle = 4f / 3 * MathF.Tan(step / 4) * radius;
        for (var i = 0; i < pieces; i++)
        {
            float a = from + step * i, b = a + step;
            Vector2 p = At(a), q = At(b);
            Curve(q.X, q.Y, p.X - MathF.Sin(a) * handle, p.Y + MathF.Cos(a) * handle, q.X + MathF.Sin(b) * handle, q.Y - MathF.Cos(b) * handle);
        }
        return this;
    }

    public PathBuilder Ellipse(float x, float y, float width, float height)
    {
        const float k = 0.5522848f;
        float rx = width / 2, ry = height / 2, cx = x + rx, cy = y + ry;
        return Move(cx + rx, cy)
            .Curve(cx, cy + ry, cx + rx, cy + ry * k, cx + rx * k, cy + ry)
            .Curve(cx - rx, cy, cx - rx * k, cy + ry, cx - rx, cy + ry * k)
            .Curve(cx, cy - ry, cx - rx, cy - ry * k, cx - rx * k, cy - ry)
            .Curve(cx + rx, cy, cx + rx * k, cy - ry, cx + rx, cy - ry * k)
            .Close();
    }

    /// <summary>An ellipse around its own middle, turned to the left by an angle.</summary>
    public PathBuilder TurnedEllipse(float cx, float cy, float radiusX, float radiusY, float angle)
    {
        const int pieces = 24;
        var (sin, cos) = MathF.SinCos(angle);
        for (var i = 0; i < pieces; i++)
        {
            var (y, x) = MathF.SinCos(MathF.Tau * i / pieces);
            (x, y) = (x * radiusX, y * radiusY);
            var (px, py) = (cx + x * cos - y * sin, cy + x * sin + y * cos);
            if (i == 0) Move(px, py);
            else Line(px, py);
        }
        return Close();
    }

    public PathBuilder RoundedRectangle(float x, float y, float width, float height, float corner)
    {
        float right = x + width, top = y + height, quarter = MathF.PI / 2;
        return Arc(right - corner, y + corner, corner, -quarter, 0)
            .Arc(right - corner, top - corner, corner, 0, quarter)
            .Arc(x + corner, top - corner, corner, quarter, quarter * 2)
            .Arc(x + corner, y + corner, corner, quarter * 2, quarter * 3)
            .Close();
    }

    public PathBuilder Rectangle(float x, float y, float width, float height) =>
        Move(x, y).Line(x + width, y).Line(x + width, y + height).Line(x, y + height).Close();

    public PathBuilder Close()
    {
        if (open) sink.EndFigure(FigureEnd.Closed);
        open = false;
        return this;
    }

    public void End()
    {
        if (open) sink.EndFigure(FigureEnd.Open);
        open = false;
    }
}
