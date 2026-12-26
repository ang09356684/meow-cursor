using System.Numerics;
using System.Windows;
using System.Windows.Media;

namespace MeowCursor.Panel.Craft;

/// <summary>Brushes, pens and small helpers for drawing with WPF.</summary>
internal static class Paint
{
    public static Color ColourOf(Vector3 c, double alpha = 1) => Color.FromArgb(Byte(alpha), Byte(c.X), Byte(c.Y), Byte(c.Z));

    public static Brush Brush(Vector3 c, double alpha = 1)
    {
        var brush = new SolidColorBrush(ColourOf(c, alpha));
        brush.Freeze();
        return brush;
    }

    public static Pen Line(Vector3 c, double width, double alpha = 1)
    {
        var pen = new Pen(Brush(c, alpha), width) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round, LineJoin = PenLineJoin.Round };
        pen.Freeze();
        return pen;
    }

    /// <summary>A seam: stitches of one length with gaps of another, both in points.</summary>
    public static Pen Seam(Vector3 c, double width, double stitch, double gap, double alpha = 1)
    {
        // WPF counts dashes in line widths. The round ends come on top of the length, as on the Mac.
        var pen = new Pen(Brush(c, alpha), width)
        {
            DashStyle = new DashStyle([Math.Max(0.01, stitch / width), gap / width], 0),
            DashCap = PenLineCap.Round,
            StartLineCap = PenLineCap.Round,
            EndLineCap = PenLineCap.Round,
        };
        pen.Freeze();
        return pen;
    }

    public static void Capsule(DrawingContext d, Brush? fill, Pen? line, Rect r) => d.DrawRoundedRectangle(fill, line, r, r.Height / 2, r.Height / 2);

    public static Rect Inset(this Rect r, double by) => new(r.X + by, r.Y + by, Math.Max(0, r.Width - by * 2), Math.Max(0, r.Height - by * 2));

    public static Point Middle(this Rect r) => new(r.X + r.Width / 2, r.Y + r.Height / 2);

    private static byte Byte(double x) => (byte)Math.Clamp(Math.Round(x * 255), 0, 255);
}
