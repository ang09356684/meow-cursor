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
/// The large cat. It can be turned by dragging, and the wheel goes closer. Drawn with every refresh while something moves, 30 times a second while it
/// just stands there, and not at all while nobody can see it.
/// </summary>
internal sealed class StageView : FrameworkElement
{
    private const double Above = 96, Beside = 48, HoopCorner = 28, TurnPerPoint = 0.012, ZoomPerNotch = 1.18, MostNotches = 4, StillBeforeRelease = 0.08;

    private readonly PanelContext context;
    private readonly PaintCanvas canvas;
    private readonly DispatcherTimer resting = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private WriteableBitmap? picture;
    private byte[] pixels = [];
    private double last, lastDrag, lastX;
    private (double Now, double Before) cost;
    private Point? sliding;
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

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (sliding is not null) return;
        if (canvas.Press(e.GetPosition(this), RenderSize))
        {
            // Without a stroke the coat is full, and there is nothing to follow.
            if (canvas.IsBusy) CaptureMouse();
            Hurry();
            return;
        }
        CaptureMouse();
        context.Stage.Grab();
        (lastX, lastDrag) = (e.GetPosition(this).X, clock.Elapsed.TotalSeconds);
        Hurry();
    }

    /// <summary>In a close look the right button moves the picture.</summary>
    protected override void OnMouseRightButtonDown(MouseButtonEventArgs e)
    {
        e.Handled = true;
        if (!context.Stage.IsCloseUp || IsMouseCaptured) return;
        sliding = e.GetPosition(this);
        CaptureMouse();
        canvas.Leave();   // no ring that stays behind
        Cursor = Cursors.ScrollAll;
    }

    protected override void OnMouseRightButtonUp(MouseButtonEventArgs e)
    {
        if (sliding is not null) ReleaseMouseCapture();
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (sliding is { } from)
        {
            var to = e.GetPosition(this);
            sliding = to;
            Slide(to - from);
            return;
        }
        if (context.IsPainting)
        {
            var at = e.GetPosition(this);
            canvas.Paint(at, RenderSize);
            Cursor = canvas.Follow(at, RenderSize);
            StepAside(true);
            InvalidateVisual();
            if (canvas.IsBusy) return;
        }
        if (!IsMouseCaptured) return;
        double x = e.GetPosition(this).X, now = clock.Elapsed.TotalSeconds;
        if (x == lastX) return;
        context.Stage.Drag((float)((x - lastX) * TurnPerPoint), (float)(now - lastDrag));
        (lastX, lastDrag) = (x, now);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
    {
        if (sliding is null) ReleaseMouseCapture();
    }

    protected override void OnLostMouseCapture(MouseEventArgs e)
    {
        if (sliding is not null) (sliding, Cursor) = (null, Cursors.Hand);
        else if (canvas.IsBusy) canvas.Lift();
        else context.Stage.Release(stopped: clock.Elapsed.TotalSeconds - lastDrag > StillBeforeRelease);
        if (!IsMouseOver) StepAside(false);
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
        if (canvas.IsBusy || sliding is not null || ActualWidth < 1) return;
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
            if (sliding is null) Cursor = Cursors.Hand;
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
        if (context.IsPainting && IsMouseOver && sliding is null) Cursor = canvas.Follow(Mouse.GetPosition(this), RenderSize);
        picture.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
        InvalidateVisual();
    }
}
