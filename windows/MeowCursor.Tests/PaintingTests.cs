using System.Diagnostics;
using System.Numerics;
using System.Runtime.InteropServices;
using System.Text.Json;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Core.Settings;
using MeowCursor.Desktop;
using MeowCursor.Drawing;
using MeowCursor.Tests.Golden;

namespace MeowCursor.Tests;

/// <summary>The brush: does the paint land where the mouse is? Drawn with the software renderer. Port of testPaint.swift.</summary>
public sealed class PaintingTests(ITestOutputHelper output) : IDisposable
{
    private const int Pixels = 400;
    private const float Span = 1.9f;

    private static readonly float[] Views = [-MathF.PI / 2, MathF.PI, MathF.PI / 2, 0, -0.8f, 2.3f];
    internal static readonly Coat Blank = CoatTemplates.All[0] with
    {
        Id = "paint-check",
        Shapes = [],
        Colors = new Dictionary<string, string> { ["base"] = "#FFFFFF", ["main"] = "#FF0000" },
    };

    private readonly GraphicsDevice graphics = GraphicsDevice.Create(software: true);
    private CatRenderer? renderer;
    private Picture? picture;

    public void Dispose()
    {
        picture?.Dispose();
        renderer?.Dispose();
        graphics.Dispose();
    }

    internal static Rig RigOf(float yaw, Coat coat) =>
        Rig.Build(PanelMotion.Posing(yaw), yaw, coat, new RigView(new Vector2(Pixels), Span / Pixels, 0.011f, 0.026f, 0) { Centre = new Vector2(0.02f, 0.5f), HasNoShadow = true });

    private PixelPicture Draw(Coat coat, float yaw)
    {
        renderer ??= new CatRenderer(graphics);
        picture ??= new Picture(graphics, Pixels, Pixels);
        renderer.Draw(picture.Target, Pixels, Pixels, RigOf(yaw, coat), coat);
        return new PixelPicture(Pixels, Pixels, picture.Read());
    }

    internal static Vector2 InUnits(int x, int y) => new Vector2(x + 0.5f - Pixels / 2f, Pixels / 2f - y - 0.5f) * Span / Pixels;

    private static (int R, int G, int B, int A) At(PixelPicture p, int x, int y)
    {
        var i = (y * p.Width + x) * 4;
        return (p.Pixels[i + 2], p.Pixels[i + 1], p.Pixels[i], p.Pixels[i + 3]);
    }

    private static bool IsRed(PixelPicture p, int x, int y) => At(p, x, y) is var (r, g, b, a) && a > 200 && r - g > 70 && r - b > 70;

    public static TheoryData<string> Bodies => ["std", "min", "max"];

    [Theory]
    [MemberData(nameof(Bodies))]
    public void The_paint_lands_under_the_mouse(string body)
    {
        var cat = Blank with { Physique = GoldenBodies.Named(body) };
        var tried = 0;
        var missed = new List<string>();
        var parts = new HashSet<int>();
        foreach (var yaw in Views)
        {
            var skin = new CoatSkin(RigOf(yaw, cat));
            var clean = Draw(cat, yaw);
            for (var y = 20; y < Pixels - 20; y += 9)
            {
                for (var x = 20; x < Pixels - 20; x += 9)
                {
                    var (r, g, b, a) = At(clean, x, y);
                    var hit = skin.Hit(InUnits(x, y));
                    Assert.False(hit is not null && a < 200, $"{body}, {yaw * 57:0} degrees, {x},{y}: there is no cat");
                    var isFur = a == 255 && Math.Min(r, Math.Min(g, b)) > 150 && Math.Max(r, Math.Max(g, b)) - Math.Min(r, Math.Min(g, b)) < 40;
                    if (!isFur || hit is not { } at || (x + y * 3) % 7 != 0) continue;
                    var dab = skin.Dab(at, x % 2 == 0 ? 0.012f : 0.035f);
                    if (dab.Count == 0) continue;
                    tried++;
                    parts.UnionWith(dab.Select(d => d.Part));
                    var got = Draw(cat with { Shapes = CoatBrush.Add(new CoatStroke("main").With(dab), []) }, yaw);
                    if (!new[] { (0, 0), (2, 0), (-2, 0), (0, 2), (0, -2) }.Any(o => IsRed(got, x + o.Item1, y + o.Item2))) missed.Add($"{yaw * 57:0}° {x},{y}");
                }
            }
        }
        output.WriteLine($"{body}: {tried} places, {missed.Count} missed: {string.Join("; ", missed.Take(6))}");
        Assert.True(tried > 60);
        Assert.True(missed.Count <= tried * 0.03, string.Join("; ", missed));
        Assert.Equal(9, parts.Count);
    }

    [Fact]
    public void A_dab_stays_as_small_as_it_is()
    {
        const float r = 0.04f;
        var full = MathF.PI * MathF.Pow(r / Span * Pixels, 2);
        var spilled = new List<float>();
        foreach (var yaw in Views)
        {
            var skin = new CoatSkin(RigOf(yaw, Blank));
            for (var y = 14; y < Pixels; y += 22)
            {
                for (var x = 14; x < Pixels; x += 22)
                {
                    if (skin.Hit(InUnits(x, y)) is not { } hit) continue;
                    var dab = skin.Dab(hit, r);
                    if (dab.Count == 0 || dab.Any(d => d.Part == 6)) continue;   // a dab on the tail always goes around it
                    var got = Draw(Blank with { Shapes = new CoatStroke("main").With(dab).Shapes() }, yaw);
                    var outside = 0;
                    for (var j = 0; j < Pixels; j++)
                        for (var i = 0; i < Pixels; i++)
                            if (IsRed(got, i, j) && (InUnits(i, j) - InUnits(x, y)).Length() > r * 1.4f) outside++;
                    spilled.Add(outside / full);
                }
            }
        }
        output.WriteLine($"{spilled.Count} places, average {spilled.Average():0.0%}, worst {spilled.Max():0%}");
        Assert.True(spilled.Count > 100);
        Assert.True(spilled.Average() < 0.08);
        Assert.True(spilled.Max() < 1.2);
    }

    private static IReadOnlyList<CoatShape> Stroke(string color, float radius, (int X, int Y)[] path, IReadOnlyList<CoatShape>? on = null)
    {
        var skin = new CoatSkin(RigOf(MathF.PI, Blank));
        var stroke = new CoatStroke(color);
        Vector2? last = null;
        foreach (var (x, y) in path)
        {
            stroke = stroke.Drag(skin, last, InUnits(x, y), radius);
            last = InUnits(x, y);
        }
        return CoatBrush.Add(stroke, on ?? []);
    }

    private PixelPicture Look(IReadOnlyList<CoatShape> shapes) => Draw(Blank with { Shapes = shapes }, MathF.PI);

    [Fact]
    public void Strokes_join_cover_and_keep_their_holes()
    {
        var ring = Stroke("main", 0.015f, [(175, 205), (215, 205), (215, 240), (175, 240), (175, 205)]);
        var a = Look(ring);
        Assert.True(IsRed(a, 175, 222) && IsRed(a, 195, 205) && !IsRed(a, 195, 222));   // the middle stays free
        Assert.True(ring.Count > 1);

        var one = Stroke("main", 0.03f, [(180, 220), (200, 220)]);
        var two = Stroke("main", 0.03f, [(195, 220), (220, 220)], one);
        Assert.Equal((1, 1), (one.Count, two.Count));

        var dot = Stroke("base", 0.012f, [(200, 220)], two);
        var b = Look(dot);
        Assert.True(IsRed(b, 188, 220) && !IsRed(b, 200, 220));   // the base colour takes paint away
        var more = Stroke("main", 0.03f, [(200, 236)], dot);
        Assert.True(IsRed(Look(more), 200, 236));
        Assert.False(IsRed(Look(Stroke("main", 0.012f, [(180, 218)], dot)), 200, 220));   // the dot on top survives
        Assert.All(Stroke("main", 0.12f, [(180, 220), (220, 220)], more), s => Assert.Equal("main", s.Color));
    }

    [Fact]
    public void Painting_the_same_place_again_and_again_does_not_pile_up()
    {
        IReadOnlyList<CoatShape> many = Stroke("main", 0.03f, [(180, 220), (200, 220)]);
        var one = many[0];
        var sizes = new List<int>();
        for (var i = 0; i < 400; i++)
        {
            many = Stroke(new[] { "main", "base", "dark" }[i % 3], 0.02f, [(170 + i % 100 * 7 % 55, 205 + i % 100 * 11 % 40)], many);
            if (i % 100 == 99) sizes.Add(many.Count);
        }
        output.WriteLine($"shapes: {string.Join(", ", sizes)}, points: {many.Sum(s => s.Pts!.Length)}");
        Assert.True(sizes[^1] <= sizes[0] + 10);
        Assert.True(many.Sum(s => s.Pts!.Length) < 6000);
        Assert.True(CoatBrush.IsFull(Blank with { Shapes = Enumerable.Repeat(one, 290).ToList() }));
        Assert.False(CoatBrush.IsFull(Blank));
    }

    [Fact]
    public void Painted_cats_can_be_exported_and_read_again()
    {
        var white = CoatTemplates.All[0];
        Assert.DoesNotContain("main", white.Inks());   // white on white
        Assert.All(CoatTemplates.All.Skip(1), c => Assert.Contains("main", c.Inks()));
        var painted = Stroke("dark", 0.03f, [(180, 220), (200, 220)]);
        var settings = new UserSettings().Draw(white, painted);
        var dressed = settings.Dressed(white);
        Assert.Equal(CoatBrush.Spare["dark"], dressed.Colors["dark"]);
        Assert.Equal("#B4682B", settings.Paint(white, "dark", "#B4682B").Dressed(white).Colors["dark"]);

        var back = CatFile.Read(CatFile.Write(dressed), "x");
        Assert.True(back.Shapes.Zip(dressed.Shapes).All(p => p.First.LooksLike(p.Second)) && back.Shapes.Count == dressed.Shapes.Count);
        var again = SettingsFile.FromJson(SettingsFile.ToJson(settings));
        Assert.True(again.PaintedOn(white).Zip(painted).All(p => p.First.LooksLike(p.Second)) && again.PaintedOn(white).Count == painted.Count);
        Assert.Empty(settings.Draw(white, []).CoatEdits);
        Assert.Empty(settings.ResetCoat(white).CoatEdits);

        var broken = settings.Draw(white, [painted[0], painted[0] with { Part = "wing" }, painted[0] with { Pts = [[1], [2], [3]] }]);
        Assert.Single(SettingsFile.FromJson(SettingsFile.ToJson(broken)).PaintedOn(white));
    }

    /// <summary>The brush can use colours a cat does not have. They are only added once the mouse button is up.</summary>
    [Fact]
    public void A_stroke_in_a_new_colour_has_that_colour_from_the_start()
    {
        var white = CoatTemplates.All[0];
        foreach (var color in CoatBrush.Spare.Keys)
        {
            Assert.False(white.Colors.ContainsKey(color));
            var stage = new PanelStage(white) { Brush = new PaintBrush(color) };
            stage.Wet = Stroke(color, 0.05f, [(180, 220), (200, 220)]);
            var picture = Draw(stage.Shown, MathF.PI);
            var wrong = Enumerable.Range(0, Pixels * Pixels).Count(i => At(picture, i % Pixels, i / Pixels) is { R: > 150, B: > 150, G: < 90 });
            Assert.True(wrong == 0, $"{color}: {wrong} pixels have the colour for mistakes");
            Assert.NotEqual(0, picture.Compare(Draw(white, MathF.PI)).Average);
        }
    }

    [Fact]
    public void Only_the_parts_that_changed_are_drawn_again()
    {
        var before = CoatLook.Of(Blank);
        var painted = Blank with { Shapes = Stroke("main", 0.03f, [(195, 220)]) };
        Assert.Empty(CoatLook.Of(Blank with { Eye = "#000000" }).PartsSince(before));
        Assert.Equal(painted.Shapes.Select(s => Coat.PartIndex(s.Part)).Distinct().Order(), CoatLook.Of(painted).PartsSince(before));
        Assert.Equal(9, CoatLook.Of(Blank with { Colors = new Dictionary<string, string> { ["base"] = "#000000", ["main"] = "#FF0000" } }).PartsSince(before).Count);
    }

    [Fact]
    public void No_file_that_is_accepted_takes_long_to_draw()
    {
        // As many points, as much length and as many crossings as possible. The guard ends the program after 5 seconds.
        var random = new Random(3);
        float[] Anywhere() => [(float)random.NextDouble() * 1.4f, (float)random.NextDouble() * 340 - 170];
        float[][] Scribble(int n) => Enumerable.Range(0, n).Select(_ => Anywhere()).ToArray();
        CoatShape Patch(int n) => new() { Part = "torso", Color = "main", Fur = 5, Pts = Scribble(n) };
        CoatShape Stripe(int n, float width) => new() { Part = "torso", Color = "main", Width = width, Line = Scribble(n) };
        IEnumerable<CoatShape> Clipped(int n) => Enumerable.Repeat(new CoatShape { Part = "torso", Color = "base", Clip = true, Line = [[0.1f, 0], [0.12f, 1]] }, n);

        var slowest = 0.0;
        foreach (var (name, shapes, isAccepted) in new (string, IEnumerable<CoatShape>, bool)[]
        {
            ("many points", [Patch(19_900)], false), ("long patch", [Patch(2_800)], true),
            ("thin stripe", [Stripe(2_800, 0.02f)], true), ("wide stripe", [Stripe(180, 1)], true), ("very wide stripe", [Stripe(2_800, 1)], false),
            ("clipped", [Patch(30), .. Clipped(290)], true), ("clipped to a long patch", [Patch(2_500), .. Clipped(290)], false),
        })
        {
            var data = JsonSerializer.SerializeToUtf8Bytes(Blank with { Shapes = shapes.ToList() }, CoatFile.Options);
            if (!isAccepted)
            {
                Assert.Throws<CatFileException>(() => CatFile.Read(data, name));
                continue;
            }
            var coat = CatFile.Read(data, name) with { Id = name };
            var watch = Stopwatch.StartNew();
            Draw(coat, MathF.PI);
            slowest = Math.Max(slowest, watch.Elapsed.TotalSeconds);
            output.WriteLine($"{name}: {watch.Elapsed.TotalSeconds:0.00} s");
        }
        Assert.True(slowest < 2);
    }

    [Fact]
    public void The_right_eye_of_the_cat_is_on_the_left_of_the_picture()
    {
        var odd = CoatTemplates.All[0] with { Eye = "#0000FF", EyeR = "#FF0000" };
        (int Red, double RedX, int Blue, double BlueX) Eyes(Coat coat)
        {
            var p = Draw(coat, -MathF.PI / 2);
            List<int> red = [], blue = [];
            for (var y = 0; y < Pixels; y++)
            {
                for (var x = 0; x < Pixels; x++)
                {
                    var (r, g, b, _) = At(p, x, y);
                    if (g < 60 && r > 150 && b < 60) red.Add(x);
                    if (g < 60 && b > 150 && r < 60) blue.Add(x);
                }
            }
            return (red.Count, red.DefaultIfEmpty().Average(), blue.Count, blue.DefaultIfEmpty().Average());
        }
        var both = Eyes(odd);
        Assert.True(both is { Red: > 100, Blue: > 100 } && both.RedX < both.BlueX - 20, both.ToString());
        var one = Eyes(odd with { EyeR = null });
        Assert.True(one.Red == 0 && one.Blue > both.Blue * 1.5, one.ToString());
    }

    [Fact]
    public void Changing_one_eye_never_changes_the_other()
    {
        var white = CoatTemplates.All[0];
        var random = new Random(7);
        string[] hexes = ["#111111", "#22AA22", "#6FA6D2", "#C48E3E", white.Eye], sides = ["eye", "eyeL", "eyeR"];
        foreach (var home in new[] { white, white with { Id = "odd", EyeR = "#22AA22" } })
        {
            var settings = new UserSettings();
            string left = home.Eye, right = home.ColorOf("eyeR");
            for (var i = 0; i < 300; i++)
            {
                var side = sides[random.Next(3)];
                var hex = i % 4 == 0 ? null : hexes[random.Next(hexes.Length)];
                settings = settings.Paint(home, side, hex);
                if (side != "eyeR") left = hex ?? home.Eye;
                if (side != "eyeL") right = hex ?? home.ColorOf("eyeR");
                var cat = settings.Dressed(home);
                Assert.Equal((left, right, left == right), (cat.Eye, cat.ColorOf("eyeR"), cat.EyeR is null));
            }
            Assert.Empty(settings.Paint(home, "eyeR", null).Paint(home, "eyeL", null).CoatEdits);
            Assert.Empty(new UserSettings().Paint(home, "eyeR", "#111111").Paint(home, "eye", null).CoatEdits);
        }
        var odd = new UserSettings().Paint(white, "eyeR", "#FF0000").Dressed(white);
        Assert.Equal("#FF0000", CatFile.Read(CatFile.Write(odd), "x").EyeR);
        Assert.DoesNotContain("eyeR", System.Text.Encoding.UTF8.GetString(CatFile.Write(white)));
        Assert.Throws<CatFileException>(() => CatFile.Write(odd with { EyeR = "red" }));
    }
}

/// <summary>
/// Tests with a clock. All others run at the same time, and drawing without a graphics card takes every core there is, so on
/// a slow computer these would only measure how busy it is.
/// </summary>
[CollectionDefinition(nameof(AloneOnTheComputer), DisableParallelization = true)]
public sealed class AloneOnTheComputer;

[Collection(nameof(AloneOnTheComputer))]
public sealed class BeatTests(ITestOutputHelper output)
{
    [StructLayout(LayoutKind.Sequential)]
    private readonly record struct Message(nint Window, uint Kind, nint W, nint L, uint Time, int X, int Y);

    [DllImport("user32.dll")]
    private static extern bool PeekMessageW(out Message message, nint window, uint from, uint to, bool remove);

    [DllImport("user32.dll")]
    private static extern bool PostMessageW(nint window, uint kind, nint w, nint l);

    [Fact]
    public void Comes_every_thirtieth_of_a_second()
    {
        using var beat = new Beat(1 / 30.0);
        var clock = Stopwatch.StartNew();
        for (var i = 0; i < 10; i++) beat.Wait(clock.Elapsed.TotalSeconds);
        var start = clock.Elapsed.TotalMilliseconds;
        // What the work between two beats takes must not add up.
        for (var i = 0; i < 40; i++)
        {
            Thread.Sleep(3);
            beat.Wait(clock.Elapsed.TotalSeconds);
        }
        var average = (clock.Elapsed.TotalMilliseconds - start) / 40;
        output.WriteLine($"average {average:0.0} ms");
        Assert.InRange(average, 32, 38);   // an ordinary wait takes 47
    }

    [Fact]
    public void Input_does_not_put_off_the_next_one()
    {
        // Long enough that a busy computer does not get past the first beat while it is still sending input.
        using var beat = new Beat(1);
        var clock = Stopwatch.StartNew();
        var wakes = 0;
        PeekMessageW(out _, 0, 0, 0, remove: false);   // now this thread can get messages
        do
        {
            while (PeekMessageW(out _, 0, 0, 0, remove: true)) { }
            if (++wakes < 12) PostMessageW(0, 0, 0, 0);
            Thread.Sleep(25);
        }
        while (!beat.Wait(clock.Elapsed.TotalSeconds) && clock.Elapsed.TotalSeconds < 3);
        output.WriteLine($"{wakes} times awake, beat after {clock.ElapsedMilliseconds} ms");
        Assert.True(wakes >= 11);
        Assert.InRange(clock.ElapsedMilliseconds, 990, 1200);   // put off by every input, it would come after 1300 at the earliest
    }
}

[Collection(nameof(AloneOnTheComputer))]
public sealed class BrushSpeedTests(ITestOutputHelper output)
{
    [Fact]
    public void Every_move_of_the_mouse_is_quick()
    {
        var skin = new CoatSkin(PaintingTests.RigOf(MathF.PI, PaintingTests.Blank));
        var stroke = new CoatStroke("main");
        Vector2? last = null;
        var times = new List<double>();
        for (var i = 0; i < 300; i++)
        {
            var k = i / 20f;
            var to = PaintingTests.InUnits((int)(200 + 45 * MathF.Cos(k)), (int)(222 + 22 * MathF.Sin(k * 1.7f)));
            var watch = Stopwatch.StartNew();
            stroke = stroke.Drag(skin, last, to, 0.02f);
            _ = stroke.Shapes();
            times.Add(watch.Elapsed.TotalMilliseconds);
            last = to;
        }
        times.Sort();
        output.WriteLine($"median {times[150]:0.0} ms, slowest {times[^1]:0.0} ms");
        Assert.True(times[150] < 10);
    }
}
