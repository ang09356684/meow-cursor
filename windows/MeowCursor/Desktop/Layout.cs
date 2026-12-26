using System.Numerics;
using MeowCursor.Core.Motion;
using MeowCursor.Drawing;

namespace MeowCursor.Desktop;

/// <summary>A physical screen pixel, y down.</summary>
internal readonly record struct PixelPoint(int X, int Y);

/// <summary>Sizes in pixels for one monitor and one size of the cat.</summary>
/// <param name="Dpi">96 is one pixel for each point.</param>
/// <param name="Scale">The size of the cat: points for one unit.</param>
internal readonly record struct Layout(uint Dpi, float Scale)
{
    private const float InkPoints = 0.95f, BorderPoints = 1.9f;

    public float PixelsPerPoint => Dpi / 96f;
    public float UnitPixels => Scale * PixelsPerPoint;

    /// <summary>The square the cat itself is drawn in.</summary>
    public int Canvas => (int)MathF.Ceiling(Rig.CanvasSpan * UnitPixels);

    /// <summary>The window: the canvas and room for effects on every side.</summary>
    public int CatSide => Canvas + 2 * (int)MathF.Ceiling(EffectArt.Margin * UnitPixels);

    /// <summary>Where the feet are in the picture, in pixels from its top left corner.</summary>
    public Vector2 Feet => new Vector2(CatSide / 2f) - new Vector2(Rig.CanvasCenter.X, -Rig.CanvasCenter.Y) * UnitPixels;

    public RigView View(float time) => new(new Vector2(CatSide), 1 / UnitPixels, InkPoints / Scale, BorderPoints / Scale, time);

    /// <summary>The corner of the window for a position of the feet on the screen.</summary>
    public PixelPoint CatCorner(D2 feet) => new((int)Math.Round(feet.X - Feet.X), (int)Math.Round(feet.Y - Feet.Y));

    /// <summary>Always odd, so that one pixel is the exact centre.</summary>
    public int MarkerSide(float points) => (int)MathF.Ceiling(points * PixelsPerPoint) | 1;

    /// <summary>The corner of a square with an odd side whose middle pixel is the pointer.</summary>
    public static PixelPoint Centred(PixelPoint pointer, int side) => new(pointer.X - side / 2, pointer.Y - side / 2);
}

/// <summary>
/// The brain works in points with y up, the screen in pixels with y down, and every monitor can have its own scale.
/// This adds up the movements in points, so crossing to another monitor is never a jump for the brain.
/// </summary>
internal readonly record struct PointSpace(PixelPoint Pointer, D2 Points, float PixelsPerPoint)
{
    public static PointSpace Start(PixelPoint pointer, float pixelsPerPoint) => new(pointer, default, pixelsPerPoint);

    public PointSpace MovedTo(PixelPoint pointer, float pixelsPerPoint) => new(pointer,
        Points + new D2(pointer.X - Pointer.X, Pointer.Y - pointer.Y) / pixelsPerPoint, pixelsPerPoint);

    /// <summary>Where something the brain placed is on the screen.</summary>
    public D2 ToScreen(D2 points) => new(Pointer.X + (points.X - Points.X) * PixelsPerPoint, Pointer.Y - (points.Y - Points.Y) * PixelsPerPoint);
}
