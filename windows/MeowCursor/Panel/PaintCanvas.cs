using System.Numerics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel;

/// <summary>
/// Turns the mouse on the large cat into strokes of the brush: on the cat it paints, next to it the cat turns.
/// Port of PaintCanvas in PanelPaint.swift.
/// </summary>
internal sealed class PaintCanvas(PanelContext context)
{
    private static readonly Pen Halo = Frozen(Colors.White, 3.5), Line = Frozen(Color.FromRgb(33, 26, 26), 1.5);

    private CoatStroke? stroke;
    /// <summary>Where the stroke was, in the world: the camera may still move.</summary>
    private Vector2? last;
    private Point? mouse;

    /// <summary>The joints of the picture that can be seen right now, so the paint lands where the mouse is even while the cat still turns.</summary>
    public Rig? Drawn { get; set; }

    /// <summary>A stroke is being painted.</summary>
    public bool IsBusy => stroke is not null;

    /// <summary>True when the press was on the cat. Otherwise the cat should turn.</summary>
    public bool Press(Point at, Size area)
    {
        if (context.Stage.Brush is not { } brush || Drawn is not { } rig || !IsInFrame(at, area) || new CoatSkin(rig).Hit(InUnits(at, area)) is null) return false;
        if (CoatBrush.IsFull(context.Dressed))
        {
            context.SayFull();
            return true;
        }
        context.Stage.Hold();
        (stroke, last) = (new CoatStroke(brush.Color), null);
        Paint(at, area);
        return true;
    }

    public void Paint(Point at, Size area)
    {
        if (stroke is null || context.Stage.Brush is not { } brush || Drawn is not { } rig) return;
        if (!IsInFrame(at, area))
        {
            last = null;   // the stroke goes on where the mouse comes back
            return;
        }
        var to = InUnits(at, area);
        var centre = new Vector2(rig.Uniforms[1].Z, rig.Uniforms[1].W);
        var longer = stroke.Drag(new CoatSkin(rig), last - centre, to, brush.Size);
        last = to + centre;
        if (ReferenceEquals(longer, stroke)) return;
        stroke = longer;
        context.Stage.Wet = stroke.Shapes();
    }

    public void Lift()
    {
        if (stroke is not { } done) return;
        (stroke, last) = (null, null);
        context.Keep(done);
    }

    /// <summary>Follows the mouse and says which pointer fits: a cross to paint, a hand to turn.</summary>
    public Cursor Follow(Point at, Size area)
    {
        var onCat = IsBusy || Drawn is { } rig && IsInFrame(at, area) && new CoatSkin(rig).Hit(InUnits(at, area)) is not null;
        mouse = onCat ? at : null;
        return onCat ? Cursors.Cross : Cursors.Hand;
    }

    public void Leave() => mouse = null;

    /// <summary>The size of the brush as a ring. While the size is changed with the slider, it is shown in the middle.</summary>
    public void DrawRing(DrawingContext d, Size area, bool isMouseOver)
    {
        if (context.Stage.Brush is not { } brush) return;
        var at = mouse ?? (!isMouseOver && context.Stage.Sample > 0 ? new Point(area.Width / 2, area.Height / 2) : null);
        if (at is not { } middle) return;
        var radius = brush.Size * area.Width / context.Stage.Span;
        d.DrawEllipse(null, Halo, middle, radius, radius);
        d.DrawEllipse(null, Line, middle, radius, radius);
    }

    /// <summary>In the close look the cat is larger than the canvas, so it gets a frame like an embroidery hoop.</summary>
    public static Rect Hoop(Size area)
    {
        var point = area.Width / Framing.Side;
        return new Rect(0, PanelLens.Lid * point, area.Width, Math.Max(1, area.Height - (PanelLens.Lid + PanelLens.Trim) * point));
    }

    /// <summary>Nobody can see what is outside of the hoop, so nothing is painted there.</summary>
    private bool IsInFrame(Point at, Size area) => !context.Stage.IsCloseUp || Hoop(area).Contains(at);

    private Vector2 InUnits(Point p, Size area)
    {
        var unit = area.Width / context.Stage.Span;
        return new Vector2((float)((p.X - area.Width / 2) / unit), (float)((area.Height / 2 - p.Y) / unit));
    }

    private static Pen Frozen(Color colour, double width)
    {
        var pen = new Pen(new SolidColorBrush(colour), width);
        pen.Freeze();
        return pen;
    }
}
