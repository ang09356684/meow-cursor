namespace MeowCursor.Desktop;

/// <summary>A physical screen pixel, y down.</summary>
internal readonly record struct PixelPoint(int X, int Y);

internal readonly record struct Vec(double X, double Y);

/// <summary>Sizes and positions for one monitor scale. The Mac measures in points, 96 dpi here is one point per pixel.</summary>
internal readonly record struct Layout(uint Dpi)
{
    // Settings.defaultScale, Rig.canvasSpan and Rig.canvasCenter in the Mac version.
    private const double DefaultScale = 87, CanvasSpan = 2.5, CanvasCentreUp = 0.58;

    // Brain.offset at yaw -45 degrees: how far the pointer is from the feet, in units, y up.
    private const double PointerRight = 0.415, PointerUp = -0.145;

    private const double DotPoints = 17, HandDotPoints = 29, FollowSeconds = 0.05, SnapPixels = 0.02;

    public double PixelsPerPoint => Dpi / 96.0;

    /// <summary>One cat unit, about the height of the standing cat.</summary>
    public double UnitPixels => DefaultScale * PixelsPerPoint;

    public int CatSide => (int)Math.Ceiling(CanvasSpan * UnitPixels);

    /// <summary>Always odd, so that one pixel is the exact centre.</summary>
    public int DotSide => (int)Math.Ceiling(DotPoints * PixelsPerPoint) | 1;
    public int HandDotSide => (int)Math.Ceiling(HandDotPoints * PixelsPerPoint) | 1;

    /// <summary>The corner of a square with an odd side whose middle pixel is the pointer.</summary>
    public static PixelPoint Centred(PixelPoint pointer, int side) => new(pointer.X - side / 2, pointer.Y - side / 2);

    /// <summary>Where the feet belong for a pointer position.</summary>
    public Vec CatRoot(PixelPoint pointer) => new(pointer.X - PointerRight * UnitPixels, pointer.Y + PointerUp * UnitPixels);

    public PixelPoint CatCorner(Vec root) => new(
        (int)Math.Round(root.X - CatSide / 2.0),
        (int)Math.Round(root.Y - CanvasCentreUp * UnitPixels - CatSide / 2.0));

    /// <summary>The same easing as Brain.follow: never overshoots, however long the frame was.</summary>
    public static Vec Follow(Vec at, Vec goal, double dt)
    {
        var k = 1 - Math.Exp(-dt / FollowSeconds);
        var next = new Vec(at.X + (goal.X - at.X) * k, at.Y + (goal.Y - at.Y) * k);
        return Math.Abs(goal.X - next.X) < SnapPixels && Math.Abs(goal.Y - next.Y) < SnapPixels ? goal : next;
    }
}
