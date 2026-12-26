using System.Diagnostics.CodeAnalysis;
using MeowCursor.Guard;
using MeowCursor.Safety;
using SharpGen.Runtime;
using Windows.Win32;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.HiDpi;

namespace MeowCursor.Desktop;

/// <summary>The two overlay windows and what is drawn in them: the cat, and the dot that shows where a click lands.</summary>
internal sealed class CatView : ICat, IDisposable
{
    private const double RetrySeconds = 1;
    private static readonly PixelPoint Nowhere = new(int.MinValue, int.MinValue);

    private readonly OverlayWindow cat, marker;
    private readonly Func<double> clock;
    private Screen? screen;
    private Layout layout;
    private Vec root;
    private PixelPoint pointer, catCorner, markerCorner;
    private MarkerLook look;
    private int markerSide = 1;
    private double failedAt = double.NegativeInfinity;

    /// <summary>Everything that has to be rebuilt when the graphics device is lost.</summary>
    private sealed record Screen(OverlayGraphics Graphics, OverlaySurface Cat, OverlaySurface Marker) : IDisposable
    {
        public void Dispose()
        {
            Cat.Dispose();
            Marker.Dispose();
            Graphics.Dispose();
        }
    }

    public CatView(OverlayWindow.MessageHandler onMessage, Func<double> clock)
    {
        this.clock = clock;
        cat = new OverlayWindow(onMessage);
        marker = new OverlayWindow(onMessage);
    }

    /// <summary>The window that receives messages for the whole desktop thread.</summary>
    public nint Handle => marker.Handle;

    public PixelPoint Pointer => pointer;

    /// <summary>While it is hidden, this draws a copy of cursors that carry a meaning, such as the text cursor.</summary>
    public bool SystemCursorHidden { get; set; }

    /// <summary>What the marker looks like depends on these. It is drawn again only when one of them changes.</summary>
    private readonly record struct MarkerLook(MarkerStyle Style, nint Cursor);

    [MemberNotNullWhen(true, nameof(screen))]
    public bool IsReady => screen is not null;

    /// <summary>Rebuilds the graphics when they are missing or lost. Tries once a second.</summary>
    public void CheckGraphics(double now)
    {
        if (IsReady && !screen.Graphics.IsHealthy()) DropGraphics("the graphics device was lost", now);
        if (IsReady || now - failedAt < RetrySeconds) return;
        try
        {
            screen = BuildScreen();
            layout = default;   // draw everything again
        }
        catch (SharpGenException e)
        {
            DropGraphics($"could not start the graphics: {e.ResultCode}", now);
        }
    }

    private Screen BuildScreen()
    {
        var graphics = OverlayGraphics.Create();
        OverlaySurface? first = null;
        try
        {
            first = new OverlaySurface(graphics, cat.Handle);
            return new Screen(graphics, first, new OverlaySurface(graphics, marker.Handle));
        }
        catch
        {
            first?.Dispose();
            graphics.Dispose();
            throw;
        }
    }

    /// <summary>Moves both windows to the pointer. Returns true while something is moving.</summary>
    public bool Step(double now, double dt)
    {
        if (!IsReady) return false;
        var moved = ReadPointer();
        try
        {
            var wanted = new Layout(DpiAt(pointer));
            var resized = wanted != layout;
            if (resized) DrawCat(wanted);
            if (CurrentLook() is var next && (resized || next != look)) DrawMarker(next);
        }
        catch (SharpGenException e)
        {
            DropGraphics($"could not draw: {e.ResultCode}", now);
            return false;
        }
        var goal = layout.CatRoot(pointer);
        root = Layout.Follow(root, goal, dt);
        Place();
        return moved || root != goal;
    }

    public bool TryShow()
    {
        Step(clock(), 0);
        if (!IsReady) return false;
        root = layout.CatRoot(pointer);
        Place();
        Raise();
        cat.SetVisible(true);
        marker.SetVisible(true);
        return true;
    }

    public void Hide()
    {
        cat.SetVisible(false);
        marker.SetVisible(false);
    }

    public void Raise()
    {
        cat.Raise();
        marker.Raise();
    }

    public void Dispose()
    {
        screen?.Dispose();
        cat.Dispose();
        marker.Dispose();
    }

    private void DrawCat(Layout wanted)
    {
        screen!.Cat.Show(Sprite.Cat(wanted.CatSide));
        layout = wanted;
        catCorner = Nowhere;
    }

    private MarkerLook CurrentLook()
    {
        var cursor = CursorReader.Current();
        var style = MarkerRules.For(cursor.Kind, SystemCursorHidden);
        return new MarkerLook(style, style == MarkerStyle.CursorCopy ? cursor.Handle : 0);
    }

    private void DrawMarker(MarkerLook next)
    {
        var sprite = next.Style switch
        {
            MarkerStyle.Nothing => Sprite.Empty,
            MarkerStyle.HandDot => Sprite.HandDot(layout.HandDotSide, layout.PixelsPerPoint),
            // A cursor that cannot be read still needs something at the hot spot.
            MarkerStyle.CursorCopy when CursorReader.Copy(next.Cursor, layout.Dpi) is { } copy => copy,
            _ => Sprite.Dot(layout.DotSide, layout.PixelsPerPoint),
        };
        screen!.Marker.Show(sprite);
        if (SystemCursorHidden) Log.Write($"marker {next.Style} {CursorReader.NameOf(next.Cursor)}, {sprite.Side} px");
        look = next;
        markerSide = sprite.Side;
        markerCorner = Nowhere;
    }

    private void Place()
    {
        var newMarker = Layout.Centred(pointer, markerSide);
        if (newMarker != markerCorner) marker.Place(markerCorner = newMarker, markerSide);
        var newCat = layout.CatCorner(root);
        if (newCat != catCorner) cat.Place(catCorner = newCat, layout.CatSide);
    }

    private bool ReadPointer()
    {
        // Fails while another desktop is in front; the last position is still the best guess.
        if (!PInvoke.GetCursorPos(out var p)) return false;
        var now = new PixelPoint(p.X, p.Y);
        if (now == pointer) return false;
        pointer = now;
        return true;
    }

    private static uint DpiAt(PixelPoint p)
    {
        var monitor = PInvoke.MonitorFromPoint(new System.Drawing.Point(p.X, p.Y), MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONEAREST);
        return PInvoke.GetDpiForMonitor(monitor, MONITOR_DPI_TYPE.MDT_EFFECTIVE_DPI, out var dpi, out _).Succeeded ? dpi : 96;
    }

    private void DropGraphics(string reason, double now)
    {
        Log.Write(reason);
        screen?.Dispose();
        screen = null;
        failedAt = now;
    }
}
