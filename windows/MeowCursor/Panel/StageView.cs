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
/// The large cat. It can be turned by dragging. Drawn with every refresh while something moves, 30 times a second while it
/// just stands there, and not at all while nobody can see it.
/// </summary>
internal sealed class StageView : FrameworkElement
{
    private const double Above = 96, Beside = 48, TurnPerPoint = 0.012, StillBeforeRelease = 0.08;

    private readonly PanelContext context;
    private readonly DispatcherTimer resting = new(DispatcherPriority.Render) { Interval = TimeSpan.FromMilliseconds(33) };
    private readonly Stopwatch clock = Stopwatch.StartNew();
    private WriteableBitmap? picture;
    private byte[] pixels = [];
    private double last, lastDrag, lastX;
    private bool lively, running;

    public StageView(PanelContext context)
    {
        this.context = context;
        Cursor = Cursors.Hand;
        ToolTip = context.Texts["stage.drag"];
        resting.Tick += (_, _) => Tick();
        IsVisibleChanged += (_, _) => Refresh();
        Loaded += (_, _) => Refresh();
        Unloaded += (_, _) => Refresh();
    }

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
        if (ball is { } behind && !front) DrawBall(d, behind);
        double above = Above * ActualWidth / Framing.Side, beside = Beside * ActualWidth / Framing.Side;
        d.DrawImage(picture, new Rect(-beside, -above, ActualWidth + 2 * beside, ActualWidth + above));
        if (ball is { } before && front) DrawBall(d, before);
    }

    protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
    {
        CaptureMouse();
        context.Stage.Grab();
        (lastX, lastDrag) = (e.GetPosition(this).X, clock.Elapsed.TotalSeconds);
        Hurry();
        e.Handled = true;
    }

    protected override void OnMouseMove(MouseEventArgs e)
    {
        if (!IsMouseCaptured) return;
        double x = e.GetPosition(this).X, now = clock.Elapsed.TotalSeconds;
        if (x == lastX) return;
        context.Stage.Drag((float)((x - lastX) * TurnPerPoint), (float)(now - lastDrag));
        (lastX, lastDrag) = (x, now);
    }

    protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e) => ReleaseMouseCapture();

    protected override void OnLostMouseCapture(MouseEventArgs e) => context.Stage.Release(stopped: clock.Elapsed.TotalSeconds - lastDrag > StillBeforeRelease);

    private void DrawBall(DrawingContext d, (System.Numerics.Vector2 At, float Angle) ball)
    {
        var frame = context.Stage.Frame;
        double unit = ActualWidth / frame.Span, footX = ActualWidth / 2 - frame.Centre.X * unit, footY = ActualHeight / 2 + frame.Centre.Y * unit;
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

    private void Tick()
    {
        var now = clock.Elapsed.TotalSeconds;
        var dt = last == 0 ? 1 / 60.0 : now - last;
        if (dt < 1 / 75.0) return;   // a fast monitor does not need more than about 60 pictures
        last = now;
        context.Stage.Step((float)Math.Min(0.05, dt));
        Draw();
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
        if (!context.Art.DrawStage(context.Stage, side, above, beside, context.Settings.Effects, context.Texts.Language, pixels)) return;
        picture.WritePixels(new Int32Rect(0, 0, width, height), pixels, width * 4, 0);
        InvalidateVisual();
    }
}
