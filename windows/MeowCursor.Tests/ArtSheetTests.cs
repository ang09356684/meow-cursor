using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Settings;
using MeowCursor.Core.Text;
using MeowCursor.Drawing;
using MeowCursor.Tests.Golden;

namespace MeowCursor.Tests;

/// <summary>
/// The Mac version has no reference pictures for markers and effects. These tests check that something is drawn, that it
/// stays inside the window, and write a sheet for a person to look at.
/// </summary>
public sealed class ArtSheetTests : IDisposable
{
    private const int Side = 260;
    private const float Scale = 87;
    private static readonly string Folder = Path.Combine(GoldenFiles.Folder, "..", "TestResults", "art");

    private readonly GraphicsDevice graphics = GraphicsDevice.Create(software: true);
    private readonly Sketch sketch;

    public ArtSheetTests() => sketch = new Sketch(graphics);

    public void Dispose()
    {
        sketch.Dispose();
        graphics.Dispose();
    }

    [Fact]
    public void Markers()
    {
        using var art = new MarkerArt(sketch);
        CatFrame click = new() { ClickAge = 0.12f }, yarn = new() { Yarn = true, YarnAngle = 0.8f, Yaw = 0.2f };
        CatFrame still = new();
        var cells = new List<PixelPicture>();
        foreach (var choice in Enum.GetValues<MarkerChoice>())
            cells.AddRange([Cell(4, () => art.Draw(still, choice, false, 0, Scale)), Cell(4, () => art.Draw(click, choice, false, 0, Scale)), Cell(4, () => art.Draw(still, choice, true, 0, Scale))]);
        cells.Add(Cell(4, () => art.Draw(yarn, MarkerChoice.Laser, false, 0xF08DB3, Scale)));
        cells.Add(Cell(4, () => art.Draw(yarn with { YarnAngle = 2.6f, Yaw = 2.9f }, MarkerChoice.None, false, 0x8CC8EE, Scale)));
        Save("markers", cells);
        // Laser, paw, arrow and none: still, just clicked, and over something that can be clicked. Then the balls of yarn.
        Assert.All(cells.Where((_, i) => i is not (6 or 8 or 9 or 10)), c => Assert.True(Drawn(c) > 200));
        Assert.Equal((0, 0), (Drawn(cells[6]), Drawn(cells[8])));   // Windows draws the arrow and the hand itself; only the click gets a ripple
        Assert.Equal(0, Drawn(cells[9]));    // "none" shows nothing …
        Assert.True(Drawn(cells[11]) > 200);  // … except over something that can be clicked
    }

    [Fact]
    public void Effects()
    {
        using var art = new EffectArt(sketch);
        using var renderer = new CatRenderer(graphics);
        var cells = new List<PixelPicture>();
        foreach (var (kind, times) in new (EffectKind, float[])[]
        {
            (EffectKind.Hearts, [0.3f, 1.1f, 2.0f]), (EffectKind.Zzz, [0.8f, 2.4f, 4.0f]), (EffectKind.Meow, [0.08f, 0.35f, 0.68f]),
            (EffectKind.Stars, [0.2f, 0.9f, 1.6f]), (EffectKind.ShakeLines, [0.05f, 0.2f, 0.4f]), (EffectKind.LoadDots, [0.1f, 0.35f, 0.7f]),
        })
            foreach (var t in times) cells.Add(WithCat(renderer, art, new Effect(kind, t), Language.Chinese));
        Save("effects", cells);
        foreach (var cell in cells) Assert.Equal(0, Edge(cell));
    }

    [Fact]
    public void The_exclamation_mark_stands_beside_the_word()
    {
        foreach (var language in Languages.All.Where(l => new Texts(l)["meow"].EndsWith('！')))
        {
            var outlines = MeowText.For(language);
            var word = outlines.SkipLast(2).Max(o => o.Max(p => p.X));   // the mark is a stroke and a dot
            var gap = outlines.TakeLast(2).Min(o => o.Min(p => p.X)) - word;
            Assert.True(gap is > 0.1f and < 0.5f, $"{language}: {gap:0.00} of the height");
        }
    }

    [Fact]
    public void Meow_in_every_language()
    {
        using var art = new EffectArt(sketch);
        using var renderer = new CatRenderer(graphics);
        var cells = Languages.All.Select(l => WithCat(renderer, art, new Effect(EffectKind.Meow, 0.4f), l)).ToList();
        Save("meow", cells);
        foreach (var cell in cells) Assert.Equal(0, Edge(cell));
    }

    private PixelPicture Cell(float zoom, Action draw)
    {
        using var picture = new Picture(graphics, Side, Side);
        using var target = graphics.OpenForDrawing(picture.Texture, picture.Format);
        sketch.Draw(target, new Vector2(Side / 2f), zoom, clear: true, draw);
        return new PixelPicture(Side, Side, picture.Read());
    }

    /// <summary>The same layout as the window on the desktop: the picture of the cat plus the margin for effects.</summary>
    private PixelPicture WithCat(CatRenderer renderer, EffectArt art, Effect effect, Language language)
    {
        var side = (int)MathF.Ceiling((Rig.CanvasSpan + EffectArt.Margin * 2) * Scale);
        var canvas = (int)MathF.Ceiling(Rig.CanvasSpan * Scale);
        if ((side - canvas) % 2 != 0) side++;
        var coat = GoldenCoats.Load("calico");
        var rig = Rig.Build(Anim.Stand(new AnimContext()), -0.8f, coat, new RigView(new Vector2(side, side), 1 / Scale, 0.95f / Scale, 1.9f / Scale, 0));
        using var picture = new Picture(graphics, side, side);
        renderer.Draw(picture.Target, side, canvas, rig, coat);
        using var target = graphics.OpenForDrawing(picture.Texture, picture.Format);
        var feet = new Vector2(side / 2f, side / 2f + Rig.CanvasCenter.Y * Scale);
        sketch.Draw(target, feet, 1, clear: false, () => art.Draw([effect], rig.HeadScreen * Scale, Scale, language));
        return new PixelPicture(side, side, picture.Read());
    }

    private static int Drawn(PixelPicture p) => Enumerable.Range(0, p.Width * p.Height).Count(i => p.Pixels[i * 4 + 3] > 8);

    /// <summary>Anything visible on the outermost pixels was cut off.</summary>
    private static int Edge(PixelPicture p) => Enumerable.Range(0, p.Width).Count(i =>
        p.Pixels[i * 4 + 3] > 8 || p.Pixels[((p.Height - 1) * p.Width + i) * 4 + 3] > 8 || p.Pixels[i * p.Width * 4 + 3] > 8 || p.Pixels[(i * p.Width + p.Width - 1) * 4 + 3] > 8);

    private static void Save(string name, List<PixelPicture> cells)
    {
        var rows = cells.Select(OnGrey).Chunk(cells.Count % 6 == 0 ? 6 : cells.Count).Select(r => PixelPicture.Row(r)).ToList();
        PixelPicture.Column(rows).Save(Path.Combine(Folder, $"{name}.png"));
    }

    private static PixelPicture OnGrey(PixelPicture p)
    {
        var pixels = (byte[])p.Pixels.Clone();
        for (var i = 0; i < pixels.Length; i += 4)
        {
            for (var c = 0; c < 3; c++) pixels[i + c] = (byte)(pixels[i + c] + 170 * (255 - pixels[i + 3]) / 255);
            pixels[i + 3] = 255;
        }
        return p with { Pixels = pixels };
    }
}
