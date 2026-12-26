using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Settings;
using MeowCursor.Drawing;
using MeowCursor.Guard;
using SharpGen.Runtime;
using Vortice.Direct2D1;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;

namespace MeowCursor.Desktop;

/// <summary>
/// The two overlay windows and what is drawn in them: the cat with its effects, and the marker on the click.
/// Port of the drawing half of Desktop.swift.
/// </summary>
internal sealed class CatView : IDisposable
{
    private const double RetrySeconds = 1;
    private const float TimeWraps = 600;
    private static readonly PixelPoint Nowhere = new(int.MinValue, int.MinValue);

    private readonly OverlayWindow cat, marker;
    private Screen? screen;
    private PixelPoint catCorner = Nowhere, markerCorner = Nowhere;
    private MarkerKey? drawnMarker;
    private int markerSide = 1;
    private double failedAt = double.NegativeInfinity;
    private bool shown, catVisible;

    /// <summary>Everything that has to be built again when the graphics device is lost.</summary>
    private sealed class Screen : IDisposable
    {
        private readonly Stack<IDisposable> parts = new();

        public Screen(nint catWindow, nint markerWindow)
        {
            try
            {
                Graphics = Keep(OverlayGraphics.Create());
                Cat = Keep(new OverlaySurface(Graphics, catWindow));
                Marker = Keep(new OverlaySurface(Graphics, markerWindow));
                Renderer = Keep(new CatRenderer(Graphics.Drawing));
                Sketch = Keep(new Sketch(Graphics.Drawing));
                Markers = Keep(new MarkerArt(Sketch));
                Effects = Keep(new EffectArt(Sketch));
            }
            catch
            {
                Dispose();
                throw;
            }
        }

        public OverlayGraphics Graphics { get; }
        public OverlaySurface Cat { get; }
        public OverlaySurface Marker { get; }
        public CatRenderer Renderer { get; }
        public Sketch Sketch { get; }
        public MarkerArt Markers { get; }
        public EffectArt Effects { get; }

        public void Dispose()
        {
            while (parts.TryPop(out var part)) part.Dispose();
        }

        private T Keep<T>(T part) where T : IDisposable
        {
            parts.Push(part);
            return part;
        }
    }

    /// <summary>The marker is drawn again only when one of these is different.</summary>
    private readonly record struct MarkerKey(MarkerStyle Style, MarkerChoice Choice, nint Cursor, uint Yarn, int Angle, int Yaw, int Age, Layout Layout);

    public CatView(OverlayWindow.MessageHandler onMessage)
    {
        cat = new OverlayWindow(onMessage);
        marker = new OverlayWindow(onMessage);
    }

    /// <summary>The window that receives messages for the whole desktop thread.</summary>
    public nint Handle => marker.Handle;

    public bool IsReady => screen is not null;

    /// <summary>Only the marker is shown.</summary>
    public bool IsAside { get; private set; }

    /// <summary>Builds the graphics again when they are missing or lost. Tries once a second.</summary>
    public void CheckGraphics(double now)
    {
        if (screen is { Graphics.IsHealthy: false }) Drop("the graphics device was lost", now);
        if (IsReady || now - failedAt < RetrySeconds) return;
        try
        {
            screen = new Screen(cat.Handle, marker.Handle);
            drawnMarker = null;
        }
        catch (Exception e) when (e is SharpGenException or InvalidOperationException)
        {
            Drop("could not start the graphics", now, e);
        }
    }

    /// <summary>Moves the cat and draws it. The window and the picture change together.</summary>
    public void DrawCat(in CatFrame frame, CatLook look, Layout layout, D2 feet, double now)
    {
        if (screen is not { } s) return;
        var corner = layout.CatCorner(feet);
        // Completely outside of every monitor there is nothing to see.
        if (IsOnScreen(corner, layout.CatSide))
        {
            var rig = Rig.Build(frame.Pose, frame.Yaw, look.Coat, layout.View((float)(now % TimeWraps)));
            var effects = look.Effects ? frame.Effects : [];
            try
            {
                s.Cat.Draw(layout.CatSide, (_, target, flat) =>
                {
                    s.Renderer.Draw(target, layout.CatSide, layout.Canvas, rig, look.Coat);
                    if (effects.Count == 0) return;
                    s.Sketch.Draw(flat, layout.Feet, layout.PixelsPerPoint, clear: false, () => s.Effects.Draw(effects, rig.HeadScreen * layout.Scale, layout.Scale, look.Language));
                });
            }
            catch (SharpGenException e)
            {
                Drop("could not draw the cat", now, e);
                return;
            }
        }
        if (corner != catCorner) cat.Place(catCorner = corner, layout.CatSide);
        // Back from the side: only now, or it would be seen at its old place for a moment.
        if (shown && !IsAside) ShowCat(true);
    }

    public void DrawMarker(in CatFrame frame, CatLook look, Layout layout, PixelPoint pointer, CurrentCursor cursor, bool systemCursorHidden, double now)
    {
        if (screen is not { } s) return;
        var style = MarkerRules.For(cursor.Kind, systemCursorHidden);
        var rippling = frame.ClickAge is >= 0 and < MarkerArt.RippleSeconds;
        var key = new MarkerKey(style, look.Marker, style == MarkerStyle.CursorCopy ? cursor.Handle : 0, frame.Yarn ? ColourOf(look.Coat.Yarn) : 0,
            frame.Yarn ? (int)(frame.YarnAngle * 60) : 0, frame.Yarn ? (int)(frame.Yaw * 40) : 0, rippling ? (int)(frame.ClickAge * 240) : -1, layout);
        if (key != drawnMarker)
        {
            try
            {
                markerSide = Draw(s, frame, key);
            }
            catch (SharpGenException e)
            {
                Drop("could not draw the marker", now, e);
                return;
            }
            drawnMarker = key;
            markerCorner = Nowhere;
        }
        var corner = Layout.Centred(pointer, markerSide);
        if (corner != markerCorner) marker.Place(markerCorner = corner, markerSide);
    }

    public void Show()
    {
        shown = true;
        ShowCat(!IsAside);
        Raise();
        marker.SetVisible(true);
    }

    public void SetAside(bool wanted)
    {
        IsAside = wanted;
        if (wanted) ShowCat(false);
    }

    public void Hide()
    {
        shown = false;
        ShowCat(false);
        marker.SetVisible(false);
    }

    private void ShowCat(bool visible)
    {
        if (visible == catVisible) return;
        catVisible = visible;
        cat.SetVisible(visible);
    }

    /// <summary>The marker is always above the cat.</summary>
    public void Raise()
    {
        if (catVisible) cat.Raise();   // raising also shows it
        marker.Raise();
    }

    public void Dispose()
    {
        screen?.Dispose();
        cat.Dispose();
        marker.Dispose();
    }

    /// <summary>Returns the side of the picture.</summary>
    private static int Draw(Screen s, CatFrame frame, MarkerKey key)
    {
        // A cursor that cannot be read still needs something at the hot spot, so it falls back to the dot.
        var copy = !frame.Yarn && key.Style == MarkerStyle.CursorCopy ? CursorReader.Copy(key.Cursor, key.Layout.Dpi) : null;
        var ripple = key.Choice != MarkerChoice.None;
        var side = Math.Max(key.Layout.MarkerSide(frame.Yarn ? MarkerArt.BallSide(key.Layout.Scale) : MarkerArt.Side), copy?.Side ?? 0);
        s.Marker.Draw(side, (_, _, flat) => s.Sketch.Draw(flat, new Vector2(side / 2f), key.Layout.PixelsPerPoint, clear: true, () =>
        {
            if (key.Style == MarkerStyle.Nothing && !frame.Yarn) return;
            if (copy is null)
            {
                s.Markers.Draw(frame, key.Choice, key.Style == MarkerStyle.HandDot, key.Yarn, key.Layout.Scale);
                return;
            }
            if (ripple) s.Markers.Ripple(frame.ClickAge);
            DrawCopy(s, copy, key.Layout.PixelsPerPoint);
        }));
        return side;
    }

    private static unsafe void DrawCopy(Screen s, CursorImage copy, float pixelsPerPoint)
    {
        var canvas = s.Graphics.Drawing.Canvas;
        fixed (byte* pixels = copy.Pixels)
        {
            var format = new BitmapProperties1(new Vortice.DCommon.PixelFormat(CatRenderer.Pixels, Vortice.DCommon.AlphaMode.Premultiplied));
            using var bitmap = canvas.CreateBitmap(new Vortice.Mathematics.SizeI(copy.Side, copy.Side), (nint)pixels, (uint)copy.Side * 4, format);
            // The sketch goes up and is scaled; a cursor has to stay exactly as it is.
            var half = copy.Side / 2f;
            s.Sketch.With(Matrix3x2.CreateTranslation(-half, -half) * Matrix3x2.CreateScale(1 / pixelsPerPoint, -1 / pixelsPerPoint),
                () => canvas.DrawBitmap(bitmap, 1, InterpolationMode.NearestNeighbor));
        }
    }

    private static bool IsOnScreen(PixelPoint corner, int side)
    {
        var area = new RECT(corner.X, corner.Y, corner.X + side, corner.Y + side);
        return !PInvoke.MonitorFromRect(area, MONITOR_FROM_FLAGS.MONITOR_DEFAULTTONULL).IsNull;
    }

    private static uint ColourOf(string hex)
    {
        var c = Coat.Rgb(hex) * 255;
        return (uint)c.X << 16 | (uint)c.Y << 8 | (uint)c.Z;
    }

    private void Drop(string reason, double now, Exception? error = null)
    {
        if (error is null) Log.Write(reason);
        else Log.Write(reason, error);
        screen?.Dispose();
        screen = null;
        failedAt = now;
    }
}
