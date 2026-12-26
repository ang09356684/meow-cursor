using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using MeowCursor.Core.Panel;

namespace MeowCursor.Panel.Craft;

/// <summary>Yarn, balls of yarn and buttons, drawn with the colours of the current cat. Port of PanelCraft.swift.</summary>
internal static class Yarn
{
    /// <summary>A thread with a dark edge and a twist.</summary>
    public static void Thread(DrawingContext d, Geometry shape, PanelTheme theme, double width = 4)
    {
        d.DrawGeometry(null, Paint.Line(theme.YarnEdge, width + 2), shape);
        d.DrawGeometry(null, Paint.Line(theme.Yarn, width), shape);
        var twist = new Pen(Paint.Brush(theme.YarnEdge, 0.45), width * 0.8) { DashStyle = new DashStyle([1 / (width * 0.8), 4 / (width * 0.8)], 0), DashCap = PenLineCap.Flat };
        twist.Freeze();
        d.DrawGeometry(null, twist, shape);
    }

    /// <param name="d">Where to draw.</param>
    /// <param name="centre">The middle of the ball.</param>
    /// <param name="r">The radius.</param>
    /// <param name="angle">How far it has rolled, in radians.</param>
    /// <param name="theme">The colours.</param>
    /// <param name="on">Without colour when false.</param>
    public static void Ball(DrawingContext d, Point centre, double r, double angle, PanelTheme theme, bool on = true)
    {
        Vector3 fill = on ? theme.Yarn : PanelTheme.Mix(theme.Page, theme.Soft, 0.22f), edge = on ? theme.YarnEdge : theme.Soft;
        d.PushTransform(new TranslateTransform(centre.X, centre.Y));
        d.PushTransform(new RotateTransform(angle * 180 / Math.PI));
        var disc = new EllipseGeometry(new Point(), r, r);
        d.DrawGeometry(Paint.Brush(fill), null, disc);
        d.PushClip(disc);
        // Three bundles of thread in different directions, one over the other
        foreach (var (turn, tone) in ((double, Vector3)[])[(0.4, fill), (2.5, PanelTheme.Mix(fill, Vector3.One, 0.18f)), (4.55, fill)]) Bundle(d, r, turn, tone, edge);
        d.Pop();
        d.Pop();
        d.DrawEllipse(null, Paint.Line(edge, Math.Max(1.5, r * 0.12)), new Point(), r * 0.95, r * 0.95);
        d.Pop();
    }

    /// <summary>A knob in the shape of a sewing button.</summary>
    public static void Button(DrawingContext d, Point c, double r, double angle, PanelTheme theme, Vector3? fill = null)
    {
        var body = fill ?? theme.Solid;
        var mark = fill is { } f ? PanelTheme.Luminance(f) > 0.35f ? Vector3.Zero : Vector3.One : theme.OnSolid;
        d.DrawEllipse(Paint.Brush(body), null, c, r, r);
        d.DrawEllipse(null, Paint.Line(mark, 1, 0.45), c, r * 0.72, r * 0.72);
        d.DrawEllipse(null, Paint.Line(theme.Ink, 1, 0.55), c, r * 0.96, r * 0.96);
        for (var i = 0; i < 4; i++)
        {
            var a = angle + Math.PI / 4 + i * Math.PI / 2;
            d.DrawEllipse(Paint.Brush(mark), null, new Point(c.X + Math.Cos(a) * r * 0.33, c.Y + Math.Sin(a) * r * 0.33), 1.5, 1.5);
        }
    }

    public static Geometry Straight(double from, double to, double y)
    {
        var line = new LineGeometry(new Point(from, y), new Point(to, y));
        line.Freeze();
        return line;
    }

    /// <summary>A loop thrown around something by hand: the ends cross.</summary>
    public static Geometry Loop(Rect r, double progress)
    {
        const int steps = 72;
        const double start = 0.62;
        var sweep = (2 * Math.PI + 0.34) * Math.Clamp(progress, 0, 1);
        if (sweep <= 0.01 || r.Width <= 0 || r.Height <= 0) return Geometry.Empty;
        // A flat frame gets squarer, or the yarn would cut into what is inside.
        var n = 2 / Math.Min(4.2, Math.Max(2.6, 2.2 * Math.Max(r.Width, r.Height) / Math.Max(1, Math.Min(r.Width, r.Height))));
        var middle = r.Middle();
        Point At(int i)
        {
            double a = start + sweep * i / steps, c = Math.Cos(a), s = Math.Sin(a);
            var wobble = 1 + 0.018 * Math.Sin(a * 2 + 0.7)
                + (a > start + 2 * Math.PI - 0.25 ? (a - start - 2 * Math.PI + 0.25) * 0.16 : 0)
                - (a < start + 0.3 ? 0.03 * (start + 0.3 - a) / 0.3 : 0);
            return new Point(middle.X + Math.Sign(c) * Math.Pow(Math.Abs(c), n) * r.Width / 2 * wobble, middle.Y + Math.Sign(s) * Math.Pow(Math.Abs(s), n) * r.Height / 2 * wobble);
        }
        return Through(Enumerable.Range(0, steps + 1).Select(At));
    }

    /// <summary>The gentle wave below the current page.</summary>
    public static Geometry Wave(double width, double y) => Through(Enumerable.Range(0, (int)(width / 3) + 1).Select(i => new Point(i * 3, y + Math.Sin(i * 3 / 11.0) * 1.8)));

    private static Geometry Through(IEnumerable<Point> points)
    {
        var all = points.ToList();
        var line = new StreamGeometry();
        using (var g = line.Open())
        {
            g.BeginFigure(all[0], isFilled: false, isClosed: false);
            g.PolyLineTo(all.Skip(1).ToList(), isStroked: true, isSmoothJoin: true);
        }
        line.Freeze();
        return line;
    }

    private static void Bundle(DrawingContext d, double r, double turn, Vector3 tone, Vector3 edge)
    {
        d.PushTransform(new RotateTransform(turn * 180 / Math.PI));
        d.PushTransform(new TranslateTransform(r * 0.55, 0));
        var patch = new EllipseGeometry(new Point(), r * 0.78, r * 1.1);
        d.PushClip(patch);
        d.DrawGeometry(Paint.Brush(tone), null, patch);
        var line = Paint.Line(edge, Math.Max(1, r * 0.09), 0.62);
        var threads = new StreamGeometry();
        using (var g = threads.Open())
        {
            for (var k = -3; k <= 3; k++)
            {
                var x = k * r * 0.26;
                g.BeginFigure(new Point(x - r * 0.2, -r * 1.2), isFilled: false, isClosed: false);
                g.QuadraticBezierTo(new Point(x + r * 0.38, 0), new Point(x - r * 0.2, r * 1.2), isStroked: true, isSmoothJoin: true);
            }
        }
        threads.Freeze();
        d.DrawGeometry(null, line, threads);
        d.DrawGeometry(null, line, patch);
        d.Pop();
        d.Pop();
        d.Pop();
    }
}

/// <summary>A loop of yarn around the selected thing. It is laid down when it appears.</summary>
internal sealed class YarnLoop : FrameworkElement
{
    private static readonly DependencyProperty ProgressProperty = DependencyProperty.Register(
        nameof(Progress), typeof(double), typeof(YarnLoop), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private PanelTheme? theme;
    private bool? shown;

    public YarnLoop() => IsHitTestVisible = false;

    private double Progress => (double)GetValue(ProgressProperty);

    public void Show(bool wanted, PanelTheme newTheme)
    {
        if (theme != newTheme)
        {
            theme = newTheme;
            InvalidateVisual();
        }
        if (shown == wanted) return;
        // The first time it is simply there; only a change is animated.
        var time = shown is null || !SystemParameters.ClientAreaAnimation ? 0 : wanted ? 380 : 120;
        shown = wanted;
        BeginAnimation(ProgressProperty, new DoubleAnimation(wanted ? 1 : 0, TimeSpan.FromMilliseconds(time)) { EasingFunction = new QuadraticEase { EasingMode = EasingMode.EaseOut } });
    }

    protected override void OnRender(DrawingContext d)
    {
        if (theme is null || Progress <= 0.01) return;
        Yarn.Thread(d, Yarn.Loop(new Rect(RenderSize), Progress), theme, 3.5);
    }
}
