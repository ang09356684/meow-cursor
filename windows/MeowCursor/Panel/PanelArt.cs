using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Core.Settings;
using MeowCursor.Core.Text;
using MeowCursor.Drawing;
using MeowCursor.Guard;
using MeowCursor.Panel.Craft;
using SharpGen.Runtime;
using Viewport = Vortice.Mathematics.Viewport;
using Size = System.Windows.Size;

namespace MeowCursor.Panel;

/// <summary>A small picture of a cat and the size it is shown in.</summary>
internal sealed record Sticker(ImageSource Image, Size Size);

/// <summary>
/// Draws the cats of the control panel: the large one, the faces and the small pictures. Pictures are kept until the look
/// of a cat changes. It has its own graphics device, so the cat on the desktop never waits for it. User interface thread only.
/// </summary>
internal sealed class PanelArt : IDisposable
{
    private const float StickerInk = 0.015f, StickerBorder = 0.036f, StageInk = 0.011f, StageBorder = 0.026f;
    private const double PixelsPerPoint = 2;   // sharp up to a scale of 200%

    private readonly Dictionary<string, (string Look, ImageSource Image)> faces = [];
    private readonly Dictionary<string, (string Look, Dictionary<string, Sticker> Items)> stickers = [];
    private readonly Dictionary<MarkerChoice, ImageSource> markers = [];
    private Tools? tools;
    private bool closed;

    private sealed class Tools : IDisposable
    {
        public GraphicsDevice Graphics { get; } = GraphicsDevice.Create();
        public CatRenderer Renderer { get; }
        public Sketch Sketch { get; }
        public EffectArt Effects { get; }
        public MarkerArt Markers { get; }
        public Picture? Stage { get; set; }

        public Tools()
        {
            Renderer = new CatRenderer(Graphics, keepsAllSizes: true);
            Sketch = new Sketch(Graphics);
            Effects = new EffectArt(Sketch);
            Markers = new MarkerArt(Sketch);
        }

        public void Dispose()
        {
            Stage?.Dispose();
            Markers.Dispose();
            Effects.Dispose();
            Sketch.Dispose();
            Renderer.Dispose();
            Graphics.Dispose();
        }
    }

    /// <summary>Everything that changes how a cat looks.</summary>
    public static string LookOf(Coat c, bool withShape = true) => string.Join('|', [
        .. c.Colors.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => p.Value), c.Eye, c.ColorOf("eyeR"), c.Nose, c.EarInner, c.Yarn, c.Collar ?? "", c.Wears() == CollarWear.Bell ? c.ColorOf("bell") : "", PaintOf(c), .. (c.Hidden ?? []).Order(StringComparer.Ordinal),
        .. withShape ? Physique.Fields.Select(f => f.Get(c.Home()).ToString("0.###", System.Globalization.CultureInfo.InvariantCulture)) : []]);

    /// <summary>The traced patches of a cat never change, the painted ones do.</summary>
    private static string PaintOf(Coat c)
    {
        var hash = new HashCode();
        foreach (var shape in c.Shapes.Where(s => s.Brush == true))
        {
            hash.Add(shape.Part);
            hash.Add(shape.Color);
            foreach (var number in (shape.Pts ?? []).SelectMany(p => p)) hash.Add(number);
        }
        return hash.ToHashCode().ToString(System.Globalization.CultureInfo.InvariantCulture);
    }

    // ---- Small pictures ----

    /// <summary>Only the head.</summary>
    /// <param name="cat">With the user's changes.</param>
    /// <param name="fresh">False while a slider is dragged: an old picture is good enough then.</param>
    public ImageSource? Face(Coat cat, bool fresh = true)
    {
        var look = LookOf(cat);
        if (faces.TryGetValue(cat.Id, out var known) && (!fresh || known.Look == look)) return known.Image;
        if (Try(t => ToImage(DrawFace(t.Renderer, t.Graphics, Borrowed(cat), 192, -MathF.PI / 2 + 0.10f, 0.06f, 0.013f, 0.030f), 192, 192, 1)) is not { } image) return null;
        faces[cat.Id] = (look, image);
        return image;
    }

    /// <summary>A motion, as a sticker.</summary>
    public Sticker? Motion(Coat cat, PanelAction action, double unit, Size fit) => Keep(cat.Id, LookOf(cat), $"{action.Mode}/{unit}", () => Render(cat, action, unit, fit));

    /// <summary>The cat with another body shape. The four pictures belong together, so only the coat decides whether they are old.</summary>
    public Sticker? Preset(Coat cat, string id) => Keep(cat.Id + "/presets", LookOf(cat, withShape: false), id, () => Render(cat, PanelMotion.Idle, 56, new Size(92, 86)));

    public Sticker? Template(Coat template, Size fit) => Keep("templates", "", template.Id, () => Render(template, PanelMotion.Idle, 78, fit));

    public ImageSource? Marker(MarkerChoice choice)
    {
        if (markers.TryGetValue(choice, out var known)) return known;
        const int width = 120, height = 80;
        var image = Try(t =>
        {
            using var picture = new Picture(t.Graphics, width, height);
            using var target = t.Graphics.OpenForDrawing(picture.Texture, picture.Format);
            t.Sketch.Draw(target, new Vector2(width / 2f, height / 2f), 1.8f * 2, clear: true, () => t.Markers.Draw(new CatFrame(), choice, hand: false, 0, 58));
            return ToImage(picture.Read(), width, height, 2);
        });
        if (image is not null) markers[choice] = image;
        return image;
    }

    /// <summary>Removed cats leave nothing behind.</summary>
    public void KeepOnly(IEnumerable<string> ids)
    {
        var alive = ids.ToHashSet();
        foreach (var id in faces.Keys.Where(k => !alive.Contains(k)).ToList()) faces.Remove(id);
        foreach (var id in stickers.Keys.Where(k => k != "templates" && !alive.Contains(k.Split('/')[0])).ToList()) stickers.Remove(id);
    }

    // ---- The large cat ----

    /// <summary>Draws the large cat with its effects.</summary>
    /// <param name="stage">What to draw.</param>
    /// <param name="side">The side of the square for the cat, in pixels.</param>
    /// <param name="above">More pixels above the square, because hearts fly up.</param>
    /// <param name="beside">More pixels on the left and on the right, because "Meow!" is long in some languages.</param>
    /// <param name="effects">With effects.</param>
    /// <param name="language">The cat says meow in this language.</param>
    /// <returns>The joints it was drawn with, or null when there is no picture.</returns>
    /// <param name="pixels">Receives (side + 2 * beside) * (side + above) * 4 bytes.</param>
    public Rig? DrawStage(PanelStage stage, int side, int above, int beside, bool effects, Language language, byte[] pixels)
    {
        int width = side + 2 * beside, height = side + above;
        if (tools?.Stage is { } old && (old.Width != width || old.Height != height))
        {
            old.Dispose();
            tools.Stage = null;
        }
        return Try(t =>
        {
            var target = t.Stage ??= new Picture(t.Graphics, width, height);
            var unit = side / stage.Span;
            var coat = stage.Shown with { Id = "stage" };
            // The middle of a picture that would be as high above as below: this way the square sits at the bottom.
            var rig = Rig.Build(stage.Pose, stage.Yaw, coat, new RigView(new Vector2(width, side + 2 * above), 1 / unit, StageInk, StageBorder, stage.Time) { Centre = stage.Centre });
            t.Renderer.Draw(target.Target, new Viewport(beside, above, side, side), rig, coat);
            if (effects && stage.Effect is { } effect)
            {
                using var flat = t.Graphics.OpenForDrawing(target.Texture, target.Format);
                var feet = new Vector2(width / 2f - stage.Centre.X * unit, above + side / 2f + stage.Centre.Y * unit);
                // The effects are made for points, so the lines keep their width on every monitor.
                const float shrink = 0.88f;
                var points = side / (float)Framing.Side;
                t.Sketch.Draw(flat, feet, points, clear: false, () => t.Effects.Draw([effect], rig.HeadScreen * unit / points, unit / points * shrink, language));
            }
            target.Read(pixels);
            return rig;
        });
    }

    /// <summary>Gives the memory on the graphics card back. Pictures that were still waiting are not drawn any more.</summary>
    public void Dispose()
    {
        closed = true;
        DropTools();
    }

    private void DropTools()
    {
        tools?.Dispose();
        tools = null;
    }

    /// <summary>The face of a cat as pixels: premultiplied, blue first.</summary>
    public static byte[] DrawFace(CatRenderer renderer, GraphicsDevice graphics, Coat cat, int side, float yaw, float tilt, float ink, float border)
    {
        var pose = new Pose { Head = new Vector3(0, 0, 0.55f), Chest = new Vector3(0, 0, 0.55f), EyeOpen = 1, HeadPitch = 0.34f, HeadRoll = tilt };
        byte[] Shoot(Vector2 centre, float span, int size)
        {
            using var picture = new Picture(graphics, size, size);
            var rig = Rig.Build(pose, yaw, cat, new RigView(new Vector2(size), span / size, ink, border, 0) { Centre = centre, HasNoShadow = true });
            rig.KeepOnlyHead();
            renderer.Draw(picture.Target, size, size, rig, cat);
            return picture.Read();
        }
        // A small picture first, to see how large the head and the ears are.
        const float probe = 1.6f;
        const int probeSide = 128;
        Vector2 at = new(0, 0.60f), centre = new(0, 0.575f);
        var span = 0.68f;
        if (BoundsOf(Shoot(at, probe, probeSide), probeSide, probeSide, margin: 0) is { } b)
        {
            const float unit = probe / probeSide;
            centre = at + new Vector2(b.X + b.Width / 2f - probeSide / 2f, probeSide / 2f - (b.Y + b.Height / 2f)) * unit;
            span = Math.Max(span, Math.Max(b.Width, b.Height) * unit * 1.05f);
        }
        return Shoot(centre, span, side);
    }

    private static Coat Borrowed(Coat cat) => cat with { Id = "small" };   // all small pictures share one place on the graphics card

    private Sticker? Keep(string shelf, string look, string key, Func<Sticker?> draw)
    {
        if (!stickers.TryGetValue(shelf, out var known) || known.Look != look) stickers[shelf] = known = (look, []);
        if (known.Items.TryGetValue(key, out var found)) return found;
        var drawn = draw();
        if (drawn is not null) known.Items[key] = drawn;
        return drawn;
    }

    /// <summary>Drawn large and then cut out, so every pose is centred by itself.</summary>
    private Sticker? Render(Coat cat, PanelAction action, double unit, Size fit) => Try(t =>
    {
        var reach = Reach.Of(cat, action);
        var usual = reach is { Top: < 1.68f, Low: < 0.68f, Side: < 1.18f };
        var span = usual ? 2.4f : 2 * Math.Max(reach.Side, (reach.Top + reach.Low) / 2) + 0.06f;
        var centre = new Vector2(0, usual ? 0.5f : (reach.Top - reach.Low) / 2);
        var side = (int)(span * unit * PixelsPerPoint);
        var coat = Borrowed(cat);
        var rig = Rig.Build(PanelMotion.PoseOf(action.Mode, action.Still, action.Still), action.Yaw, coat,
            new RigView(new Vector2(side), span / side, StickerInk, StickerBorder, action.Still) { Centre = centre, HasNoShadow = true });
        using var picture = new Picture(t.Graphics, side, side);
        t.Renderer.Draw(picture.Target, side, side, rig, coat);
        var pixels = picture.Read();
        var image = action.Mode == Mode.Drag ? WithBall(pixels, side, cat, action.Yaw, centre, span) : ToImage(pixels, side, side, 1);
        if (action.Mode == Mode.Drag) image.CopyPixels(pixels, side * 4, 0);
        if (BoundsOf(pixels, side, side, margin: 3) is not { } box) return null;
        var cut = new CroppedBitmap(image, box);
        cut.Freeze();
        double w = box.Width / PixelsPerPoint, h = box.Height / PixelsPerPoint, k = Math.Min(1, Math.Min(fit.Width / w, fit.Height / h));
        return new Sticker(cut, new Size(w * k, h * k));
    });

    private static BitmapSource WithBall(byte[] pixels, int side, Coat cat, float yaw, Vector2 centre, float span)
    {
        var image = ToImage(pixels, side, side, 1);
        var spot = (PanelMotion.BallSpot(yaw) - centre) / span;
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen())
        {
            void Ball() => Yarn.Ball(d, new Point((spot.X + 0.5) * side, (0.5 - spot.Y) * side), PanelMotion.BallRadius / span * side, -0.5, new PanelTheme(cat, dark: false));
            void Cat() => d.DrawImage(image, new Rect(0, 0, side, side));
            if (PanelMotion.IsBallInFront(yaw)) { Cat(); Ball(); }
            else { Ball(); Cat(); }
        }
        var both = new RenderTargetBitmap(side, side, 96, 96, PixelFormats.Pbgra32);
        both.Render(visual);
        both.Freeze();
        return both;
    }

    private static BitmapSource ToImage(byte[] pixels, int width, int height, double scale)
    {
        var image = BitmapSource.Create(width, height, 96 * scale, 96 * scale, PixelFormats.Pbgra32, null, pixels, width * 4);
        image.Freeze();
        return image;
    }

    /// <summary>The part of a picture that can be seen.</summary>
    private static Int32Rect? BoundsOf(byte[] pixels, int width, int height, int margin)
    {
        int left = width, right = -1, top = height, bottom = -1;
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                if (pixels[(y * width + x) * 4 + 3] <= 80) continue;
                (left, right, top, bottom) = (Math.Min(left, x), Math.Max(right, x), Math.Min(top, y), Math.Max(bottom, y));
            }
        }
        if (right < left) return null;
        (left, top, right, bottom) = (Math.Max(0, left - margin), Math.Max(0, top - margin), Math.Min(width - 1, right + margin), Math.Min(height - 1, bottom + margin));
        return new Int32Rect(left, top, right - left + 1, bottom - top + 1);
    }

    /// <summary>A lost graphics device is thrown away. This picture is missing then, and the next one gets a new device.</summary>
    private T? Try<T>(Func<Tools, T?> draw) where T : class
    {
        if (closed) return null;
        try
        {
            return draw(tools ??= new Tools());
        }
        catch (Exception e) when (e is SharpGenException or InvalidOperationException)
        {
            Log.Write("could not draw for the control panel", e);
            DropTools();
            return null;
        }
    }
}
