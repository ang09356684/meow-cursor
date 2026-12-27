using System.Diagnostics;
using System.Windows;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Threading;
using MeowCursor.Core.Panel;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel;

/// <summary>
/// The large cat. It can be turned by dragging, and the wheel goes closer; then dragging up and down moves the picture. Drawn with every refresh while something moves, 30 times a second while it
/// just stands there, and not at all while nobody can see it.
/// </summary>
internal sealed class StageView : FrameworkElement
{
    private const double Above = 96, Beside = 48, HoopCorner = 28, TurnPerPoint = 0.012, ZoomPerNotch = 1.18, MostNotches = 4, StillBeforeRelease = 0.08;

    /// <summary>What a pressed button does.</summary>
    private enum Grip { None, Paint, Drag, Slide }

    private readonly PanelContext context;
    private readonly PaintCanvas canvas;
    private readonly DispatcherTimer resting = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private WriteableBitmap? picture;
    private byte[] pixels = [];
    private double last, lastDrag;
    private (double Now, double Before) cost;
    private Grip grip;
    private StageDrag drag;
    private Point heldAt;
    private bool lively, running, aside;

    public StageView(PanelContext context)
    {
        this.context = context;
        canvas = new PaintCanvas(context);
        Cursor = Cursors.Hand;
        ToolTip = context.Texts["stage.drag"];
        resting.Tick += (_, _) => Tick();
        IsVisibleChanged += (_, _) => Refresh();
        Loaded += (_, _) => Refresh();
        Unloaded += (_, _) =>
        {
            Refresh();
            StepAside(false);
        };
    }

    /// <summary>A stroke is being painted, so the camera has to stay.</summary>
    public bool IsBusy => canvas.IsBusy;

    internal PaintCanvas Canvas => canvas;

    /// <summary>Starts or stops drawing, depending on whether the window can be seen.</summary>
    public void Refresh()
    {
        var wanted = IsLoaded && IsVisible && Window.GetWindow(this) is { WindowState: not WindowState.Minimized };
        if (wanted == running) return;
        running = wanted;
        last = 0;
        Pace(wanted && context.Stage.IsLively, wanted);
    }

    /// <summary>Something new to show; do not wait for the next slow picture.</summary>
    public void Hurry()
    {
        if (running) Pace(fast: true, on: true);
    }

    protected override void OnRender(DrawingContext d)
    {
        // Without this the empty parts could not be dragged.
        d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (picture is null) return;
        var ball = context.Stage.Ball;
        var front = PanelMotion.IsBallInFront(context.Stage.Yaw);
        double above = Above * ActualWidth / Framing.Side, beside = Beside * ActualWidth / Framing.Side;
        var closeUp = context.Stage.IsCloseUp;
        var hoop = PaintCanvas.Hoop(RenderSize);
        if (closeUp) d.PushClip(new RectangleGeometry(hoop, HoopCorner, HoopCorner));
        if (ball is { } behind && !front) DrawBall(d, behind);
        d.DrawImage(picture, new Rect(-beside, -above, ActualWidth + 2 * beside, ActualWidth + above));
        if (ball is { } before && front) DrawBall(d, before);
        canvas.DrawRing(d, RenderSize, IsMouseOver);
        if (!closeUp) return;
        d.Pop();
        d.DrawRoundedRectangle(null, Paint.Seam(context.Theme.OnKnit, 2.5, 8, 6, 0.75), hoop.Inset(1.5), HoopCorner, HoopCorner);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e) => OnPress(e);

    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e) => OnPress(e);

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (grip is Grip.Paint or Grip.Drag) ReleaseMouseCapture();
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        if (grip == Grip.Slide) ReleaseMouseCapture();
    }

    protected override void OnMouseMove(MouseEventArgs e) => MoveTo(e.GetPosition(this));

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        LetGo();
        if (!IsMouseOver) StepAside(false);
    }

    private void OnPress(MouseButtonEventArgs e)
    {
        e.Handled = true;
        Press(e.GetPosition(this), e.ChangedButton);
        // Without the mouse nobody would say when the button is up again.
        if (grip != Grip.None && !CaptureMouse()) LetGo();
    }

    /// <summary>The left button paints on the cat, and turns or moves it everywhere else. In a close look the right button moves it any way.</summary>
    internal void Press(Point at, MouseButton button)
    {
        if (grip != Grip.None) return;   // the other button is still down
        (heldAt, lastDrag) = (at, clock.Elapsed.TotalSeconds);
        if (button == MouseButton.Right)
        {
            if (context.Stage.Look == PanelLook.Whole) return;
            grip = Grip.Slide;
            canvas.Leave();   // no ring that stays behind
            Cursor = Cursors.ScrollAll;
            return;
        }
        if (canvas.Press(at, RenderSize))
        {
            // Without a stroke the coat is full, and there is nothing to follow.
            if (canvas.IsBusy) grip = Grip.Paint;
        }
        else
        {
            grip = Grip.Drag;
            drag = StageDrag.Start(context.Stage.Look != PanelLook.Whole);
            context.Stage.Grab();
        }
        Hurry();
    }

    internal void MoveTo(Point at)
    {
        var by = at - heldAt;
        heldAt = at;
        if (grip == Grip.Slide)
        {
            Slide(by);
            return;
        }
        if (context.IsPainting)
        {
            canvas.Paint(at, RenderSize);
            Cursor = canvas.Follow(at, RenderSize);
            StepAside(true);
            InvalidateVisual();
        }
        if (grip != Grip.Drag) return;
        (drag, var turn, var move) = drag.Add(new System.Numerics.Vector2((float)by.X, (float)by.Y));
        if (move != 0) Slide(new Vector(0, move));
        if (turn == 0) return;
        var now = clock.Elapsed.TotalSeconds;
        context.Stage.Drag((float)(turn * TurnPerPoint), (float)(now - lastDrag));
        lastDrag = now;
    }

    internal void LetGo()
    {
        var was = grip;
        grip = Grip.None;
        if (was == Grip.Slide) Cursor = Cursors.Hand;
        if (was == Grip.Drag) context.Stage.Release(stopped: clock.Elapsed.TotalSeconds - lastDrag > StillBeforeRelease);
        if (canvas.IsBusy) canvas.Lift();
        Hurry();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        canvas.Leave();
        if (!canvas.IsBusy) StepAside(false);
        InvalidateVisual();
    }

    /// <summary>Two fingers that spread on a touchpad arrive as the wheel too.</summary>
    protected override void OnMouseWheel(MouseWheelEventArgs e)
    {
        e.Handled = true;
        Wheel(e.GetPosition(this), e.Delta);
    }

    /// <summary>Forward is closer, and what the pointer is on stays there.</summary>
    internal void Wheel(Point at, int delta)
    {
        if (canvas.IsBusy || grip == Grip.Slide || ActualWidth < 1) return;
        var notches = Math.Clamp(delta / (double)Mouse.MouseWheelDeltaForOneLine, -MostNotches, MostNotches);
        var spot = new System.Numerics.Vector2((float)((at.X - ActualWidth / 2) / ActualWidth), (float)((ActualHeight / 2 - at.Y) / ActualWidth));
        context.Stage.Zoom((float)Math.Pow(ZoomPerNotch, notches), spot);
        Hurry();
    }

    /// <summary>The picture goes with the mouse, so the camera goes the other way.</summary>
    internal void Slide(Vector by)
    {
        context.Stage.Pan(new System.Numerics.Vector2((float)-by.X, (float)by.Y) * (float)(context.Stage.Span / Math.Max(1, ActualWidth)));
        Hurry();
    }

    /// <summary>Tells the cat on the desktop only when something changes.</summary>
    private void StepAside(bool wanted)
    {
        if (wanted == aside) return;
        aside = wanted;
        context.StepAside(wanted);
    }

    private void DrawBall(DrawingContext d, (System.Numerics.Vector2 At, float Angle) ball)
    {
        var centre = context.Stage.Centre;
        double unit = ActualWidth / context.Stage.Span, footX = ActualWidth / 2 - centre.X * unit, footY = ActualHeight / 2 + centre.Y * unit;
        var direction = Math.Cos(context.Stage.Yaw) > 0 ? 1 : -1;
        Yarn.Ball(d, new Point(footX + ball.At.X * unit, footY - ball.At.Y * unit), PanelMotion.BallRadius * unit, ball.Angle * direction, context.Theme);
    }

    private void Pace(bool fast, bool on)
    {
        if (fast != lively)
        {
            if (fast) CompositionTarget.Rendering += OnRendering;
            else CompositionTarget.Rendering -= OnRendering;
            lively = fast;
        }
        resting.IsEnabled = on && !fast;
    }

    private void OnRendering(object? sender, EventArgs e) => Tick();

    /// <summary>
    /// A fast monitor does not need more than about 60 pictures. And a close look fills the whole canvas, which is slow without a
    /// graphics card: half of the time is left for the mouse and the keyboard. A single slow picture, like the first one, does not count.
    /// </summary>
    internal static double ShortestWait(double cost, double costBefore) => Math.Max(1 / 75.0, 2 * Math.Min(cost, costBefore));

    private void Tick()
    {
        var now = clock.Elapsed.TotalSeconds;
        var dt = last == 0 ? 1 / 60.0 : now - last;
        if (dt < ShortestWait(cost.Now, cost.Before)) return;
        last = now;
        // The painting can end without the mouse, for example with a key.
        if (!context.IsPainting)
        {
            StepAside(false);
            if (grip != Grip.Slide) Cursor = Cursors.Hand;
        }
        context.Stage.Step((float)Math.Min(0.05, dt));
        Draw();
        cost = (clock.Elapsed.TotalSeconds - now, cost.Now);
        Pace(context.Stage.IsLively, running);
    }

    private void Draw()
    {
        var scale = VisualTreeHelper.GetDpi(this).PixelsPerDip;
        int side = (int)Math.Round(ActualWidth * scale), above = (int)Math.Round(side * Above / Framing.Side), beside = (int)Math.Round(side * Beside / Framing.Side);
        int width = side + 2 * beside, height = side + above;
        if (side < 8) return;
        if (picture is null || picture.PixelWidth != width || picture.PixelHeight != height)
        {
            picture = new WriteableBitmap(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null);
            pixels = new byte[width * height * 4];
        }
        if (context.Art.DrawStage(context.Stage, side, above, beside, context.Settings.Effects, context.Texts.Language, pixels) is not { } rig) return;
        canvas.Drawn = rig;
        // The cat may have moved under a mouse that stands still.
        if (context.IsPainting && IsMouseOver && grip != Grip.Slide) Cursor = canvas.Follow(Mouse.GetPosition(this), RenderSize);
        picture.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
        InvalidateVisual();
    }
}
