using System.Numerics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using MeowCursor.Core.Panel;

namespace MeowCursor.Panel.Craft;

/// <summary>
/// The base of the three sliders: dragging, keys, double click for the usual value, and what screen readers need.
/// A place is 0 at the left end of the track and 1 at the right.
/// </summary>
internal abstract class CraftSlider : RangeBase
{
    private bool updating;
    private double? grip;

    protected CraftSlider(string title, double least, double most, double step)
    {
        (Minimum, Maximum, SmallChange, LargeChange) = (least, most, step, step * 2);
        Focusable = true;
        Cursor = Cursors.Hand;
        AutomationProperties.SetName(this, title);
        MouseEnter += (_, _) => InvalidateVisual();
        MouseLeave += (_, _) => InvalidateVisual();
    }

    /// <summary>The user picked a value.</summary>
    public event Action<double>? Picked;

    /// <summary>True when dragging starts, false when it ends.</summary>
    public event Action<bool>? Editing;

    protected PanelTheme? Theme { get; private set; }
    protected bool IsHeld => grip is not null;
    protected bool IsRaised => IsMouseOver || IsHeld;

    /// <summary>The empty space at both ends of the track.</summary>
    protected abstract double Pad { get; }
    protected abstract double KnobSize { get; }

    /// <summary>The value a double click brings back; none when it makes no sense.</summary>
    protected virtual double? Home => null;

    protected double TrackWidth => Math.Max(1, ActualWidth - Pad * 2);
    protected double KnobX => Pad + TrackWidth * PlaceOf(Value);

    public void Update(double value, PanelTheme theme)
    {
        Theme = theme;
        FocusVisualStyle = Bare.FocusFrame(theme);
        updating = true;
        Value = value;
        updating = false;
        InvalidateVisual();
    }

    protected abstract double PlaceOf(double value);
    protected abstract double ValueAt(double place);

    /// <summary>Rounds, and jumps to the usual value when it is close.</summary>
    protected virtual double Settle(double value, double pixelsFromHome) => value;

    /// <summary>One step with an arrow key.</summary>
    protected virtual double Next(double value, int steps) => value + steps * SmallChange;

    protected override void OnValueChanged(double oldValue, double newValue)
    {
        base.OnValueChanged(oldValue, newValue);
        if (!updating) Picked?.Invoke(newValue);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        Focus();
        e.Handled = true;
        if (e.ClickCount >= 2 && Home is { } home)
        {
            Value = home;   // without a grip, the rest of this press does not move it away again
            return;
        }
        var x = e.GetPosition(this).X;
        // On the knob it follows the hand; on the track it jumps there.
        grip = Math.Abs(x - KnobX) < KnobSize * 0.7 ? KnobX - x : 0;
        CaptureMouse();
        Editing?.Invoke(true);
        MoveTo(x);
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (IsHeld) MoveTo(e.GetPosition(this).X);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    /// <summary>Also when the window closes or another page opens in the middle of dragging.</summary>
    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        base.OnLostMouseCapture(e);
        if (grip is null) return;
        grip = null;
        InvalidateVisual();
        Editing?.Invoke(false);
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        double? next = e.Key switch
        {
            Key.Left or Key.Down => Next(Value, -1),
            Key.Right or Key.Up => Next(Value, 1),
            Key.PageDown => Next(Value, -5),
            Key.PageUp => Next(Value, 5),
            Key.Space or Key.Enter => Home,
            _ => null,
        };
        if (next is not { } value) return;
        Value = value;
        e.Handled = true;
    }

    protected override AutomationPeer OnCreateAutomationPeer() => new Peer(this);

    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (Theme is { } theme && ActualWidth > Pad * 2) Draw(d, theme);
    }

    protected abstract void Draw(DrawingContext d, PanelTheme theme);

    private void MoveTo(double x)
    {
        var at = x + (grip ?? 0);
        var value = ValueAt(Math.Clamp((at - Pad) / TrackWidth, 0, 1));
        Value = Settle(value, Home is { } home ? Math.Abs(at - Pad - TrackWidth * PlaceOf(home)) : double.PositiveInfinity);
    }

    private sealed class Peer(CraftSlider owner) : RangeBaseAutomationPeer(owner)
    {
        protected override string GetClassNameCore() => "Slider";
        protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Slider;
        protected override bool IsControlElementCore() => true;
        protected override bool IsContentElementCore() => true;
    }
}

/// <summary>The size of the cat in percent: a thread comes out of the cloth, and the ball at its end grows with the cat.</summary>
internal sealed class YarnSlider : CraftSlider
{
    private const double Usual = 100, SnapPercent = 3;
    private readonly double lead;

    /// <param name="title">For screen readers.</param>
    /// <param name="lead">How far to the left the cloth is.</param>
    public YarnSlider(string title, double lead) : base(title, 50, 200, step: 2)
    {
        this.lead = lead;
        Height = 52;
    }

    protected override double Pad => 26;
    protected override double KnobSize => 28 + 20 * PlaceOf(Value);
    protected override double? Home => Usual;

    protected override double PlaceOf(double value) => (value - Minimum) / (Maximum - Minimum);
    protected override double ValueAt(double place) => Minimum + place * (Maximum - Minimum);
    protected override double Settle(double value, double pixelsFromHome) => Math.Abs(value - Usual) < SnapPercent ? Usual : Math.Round(value);

    protected override void Draw(DrawingContext d, PanelTheme theme)
    {
        double x = KnobX, y = ActualHeight / 2, radius = KnobSize / 2 * (IsRaised ? 1.08 : 1);
        if (ActualWidth - 8 > x) d.DrawGeometry(null, Paint.Seam(theme.Soft, 2, 6, 6), Yarn.Straight(x, ActualWidth - 8, y));
        d.DrawEllipse(Paint.Brush(theme.Soft), null, new Point(Pad + TrackWidth * PlaceOf(Usual), y), 4.5, 4.5);

        // From the edge of the cloth down onto the line
        var thread = new StreamGeometry();
        using (var g = thread.Open())
        {
            g.BeginFigure(new Point(-lead - 6, y - 20), isFilled: false, isClosed: false);
            g.BezierTo(new Point(-lead + 20, y - 24), new Point(-lead + 18, y + 1), new Point(Math.Min(20, x), y), isStroked: true, isSmoothJoin: true);
            g.LineTo(new Point(x, y), isStroked: true, isSmoothJoin: true);
        }
        thread.Freeze();
        Yarn.Thread(d, thread, theme);
        d.DrawEllipse(Paint.Brush(Vector3.Zero, IsRaised ? 0.20 : 0.10), null, new Point(x, y + (IsRaised ? 3 : 1.5)), radius, radius);
        Yarn.Ball(d, new Point(x, y), radius - 1, x / (KnobSize / 2), theme);
    }
}

/// <summary>One part of the body: a sewing button on a seam. The usual value is always in the middle, and the yarn shows how far away it is.</summary>
internal sealed class ButtonSlider : CraftSlider
{
    private const double SnapPixels = 7;
    private readonly double home;

    public ButtonSlider(string title, double least, double most, double home) : base(title, least, most, step: 0.02)
    {
        this.home = home;
        Height = 38;
    }

    protected override double Pad => 14;
    protected override double KnobSize => 24;
    protected override double? Home => home;

    protected override double PlaceOf(double value) => Math.Clamp(value < home
        ? 0.5 * (value - Minimum) / Math.Max(1e-4, home - Minimum)
        : 0.5 + 0.5 * (value - home) / Math.Max(1e-4, Maximum - home), 0, 1);

    protected override double ValueAt(double place) => place < 0.5 ? Minimum + (home - Minimum) * place * 2 : home + (Maximum - home) * (place - 0.5) * 2;

    protected override double Settle(double value, double pixelsFromHome) => pixelsFromHome < SnapPixels ? home : Rounded(value);

    /// <summary>Stops at the usual value instead of stepping over it.</summary>
    protected override double Next(double value, int steps)
    {
        var next = value + steps * SmallChange;
        return (value - home) * (next - home) < -1e-6 ? home : Rounded(next);
    }

    private double Rounded(double value) => Math.Abs(value - home) < 0.004 ? home : Math.Round(value, 2);

    protected override void Draw(DrawingContext d, PanelTheme theme)
    {
        double x = KnobX, y = ActualHeight / 2, middle = Pad + TrackWidth / 2;
        // Every slider draws a piece of it; together they are one long line for the usual value.
        d.DrawRectangle(Paint.Brush(theme.Soft, 0.45), null, new Rect(middle - 0.75, 0, 1.5, ActualHeight));
        d.DrawGeometry(null, Paint.Seam(theme.Soft, 1.5, 4, 5, 0.8), Yarn.Straight(Pad, ActualWidth - Pad, y));
        if (Math.Abs(x - middle) > 1) Yarn.Thread(d, Yarn.Straight(Math.Min(x, middle), Math.Max(x, middle), y), theme, 3);
        Knob.Draw(d, new Point(x, y), KnobSize / 2, IsRaised, (x - middle) / 26, theme, null);
    }
}

/// <summary>Hue, saturation or brightness: the track shows the colours it leads to.</summary>
internal sealed class ToneSlider : CraftSlider
{
    private IReadOnlyList<Vector3> track = [];
    private Vector3 colour;

    public ToneSlider(string title) : base(title, 0, 1, step: 0.02) => Height = 34;

    protected override double Pad => 14;
    protected override double KnobSize => 26;

    public void Update(double value, IReadOnlyList<Vector3> newTrack, Vector3 newColour, PanelTheme theme)
    {
        (track, colour) = (newTrack, newColour);
        Update(value, theme);
    }

    protected override double PlaceOf(double value) => value;
    protected override double ValueAt(double place) => place;

    protected override void Draw(DrawingContext d, PanelTheme theme)
    {
        var bar = new Rect(Pad - 6, ActualHeight / 2 - 6, ActualWidth - (Pad - 6) * 2, 12);
        var fill = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (var i = 0; i < track.Count; i++) fill.GradientStops.Add(new GradientStop(Paint.ColourOf(track[i]), i / Math.Max(1.0, track.Count - 1)));
        fill.Freeze();
        Paint.Capsule(d, fill, Paint.Line(theme.Ink, 1, 0.45), bar);
        Knob.Draw(d, new Point(KnobX, ActualHeight / 2), KnobSize / 2, IsRaised, 0, theme, colour);
    }
}

/// <summary>The size of the brush: the line gets thicker to the right, and the knob has the colour of the brush.</summary>
internal sealed class BrushSlider : CraftSlider
{
    private const double Thin = 1.5, Thick = 9;
    private Vector3 colour;

    public BrushSlider(string title) : base(title, 0, 1, step: 0.04) => Height = 44;

    protected override double Pad => 20;
    protected override double KnobSize => 12 + 24 * Value;

    public void Update(double value, Vector3 ink, PanelTheme theme)
    {
        colour = ink;
        Update(value, theme);
    }

    protected override double PlaceOf(double value) => value;
    protected override double ValueAt(double place) => place;

    protected override void Draw(DrawingContext d, PanelTheme theme)
    {
        double y = ActualHeight / 2, left = Pad - 6 + Thin, right = ActualWidth - Pad + 6 - Thick;
        var wedge = new StreamGeometry();
        using (var g = wedge.Open())
        {
            g.BeginFigure(new Point(left, y - Thin), isFilled: true, isClosed: true);
            g.LineTo(new Point(right, y - Thick), isStroked: true, isSmoothJoin: true);
            g.ArcTo(new Point(right, y + Thick), new Size(Thick, Thick), 0, isLargeArc: false, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: true);
            g.LineTo(new Point(left, y + Thin), isStroked: true, isSmoothJoin: true);
            g.ArcTo(new Point(left, y - Thin), new Size(Thin, Thin), 0, isLargeArc: false, SweepDirection.Clockwise, isStroked: true, isSmoothJoin: true);
        }
        wedge.Freeze();
        d.DrawGeometry(Paint.Brush(theme.Ink, 0.14), Paint.Line(theme.Ink, 1, 0.45), wedge);
        Knob.Draw(d, new Point(KnobX, y), KnobSize / 2, IsRaised, 0, theme, colour);
    }
}

internal static class Knob
{
    /// <summary>A sewing button with a shadow, larger while the pointer is on it.</summary>
    public static void Draw(DrawingContext d, Point at, double radius, bool raised, double angle, PanelTheme theme, Vector3? fill)
    {
        var r = radius * (raised ? 1.14 : 1);
        d.DrawEllipse(Paint.Brush(Vector3.Zero, raised ? 0.22 : 0.12), null, new Point(at.X, at.Y + (raised ? 2 : 1)), r + 0.5, r + 0.5);
        Yarn.Button(d, at, r - 1, angle, theme, fill);
    }
}
