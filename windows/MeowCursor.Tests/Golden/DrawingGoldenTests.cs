using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Drawing;
using Vortice.DXGI;

namespace MeowCursor.Tests.Golden;

/// <summary>
/// Draws the same cats as the Mac version and compares the pictures. Small differences are expected: another graphics card,
/// another library for the patches. Side by side pictures for a person are written to TestResults/compare.
/// </summary>
public sealed class DrawingGoldenTests(ITestOutputHelper output) : IDisposable
{
    private const int Side = 320;
    private static readonly string Compare = Path.Combine(GoldenFiles.Folder, "..", "TestResults", "compare");

    private readonly GraphicsDevice graphics = GraphicsDevice.Create(software: true);

    public void Dispose() => graphics.Dispose();

    public static TheoryData<string> Cats =>
        ["white", "black", "grey", "tuxedo", "greywhite", "cow", "orange", "orangewhite", "tabby", "silver", "calico", "tortie", "siamese", "heitang", "fenyuan", "sample"];

    [Theory]
    [MemberData(nameof(Cats))]
    public void Every_coat_looks_like_on_the_Mac(string id)
    {
        var about = GoldenFiles.Read("coats/pose.json");
        var pose = new Pose();
        for (var i = 0; i < Pose.Count; i++) pose[i] = about.GetProperty("pose")[i].GetSingle();
        var expected = PixelPicture.Load(Path.Combine(GoldenFiles.Folder, "coats", $"{id}.png"));
        using var renderer = new CatRenderer(graphics);
        using var picture = new Picture(graphics, Side, Side);
        var got = about.GetProperty("yawDegrees").EnumerateArray()
            .Select(yaw => Draw(renderer, picture, pose, yaw.GetSingle() * MathF.PI / 180, GoldenCoats.Load(id))).ToArray();
        Judge($"coat-{id}", expected, PixelPicture.Row(got), average: 1.0, noticeable: 0.006);
    }

    [Fact]
    public void Every_motion_looks_like_on_the_Mac()
    {
        var about = GoldenFiles.Read("modes.json");
        var frames = GoldenFiles.Read("brain-std.json.gz").GetProperty("frames");
        var expected = PixelPicture.Load(Path.Combine(GoldenFiles.Folder, "modes.png"));
        var columns = about.GetProperty("columns").GetInt32();
        using var renderer = new CatRenderer(graphics);
        using var picture = new Picture(graphics, Side, Side);
        var index = 0;
        foreach (var mode in about.GetProperty("modes").EnumerateArray())
        {
            var frame = frames[mode.GetProperty("frame").GetInt32()];
            var pose = new Pose();
            for (var i = 0; i < Pose.Count; i++) pose[i] = frame[10][i].GetSingle();
            var got = Draw(renderer, picture, pose, frame[2].GetSingle(), GoldenCoats.Load("calico"));
            Judge($"mode-{mode.GetProperty("mode")}", expected.Cell(index % columns, index / columns, Side), got, average: 1.0, noticeable: 0.008);
            index++;
        }
        Assert.Equal(15, index);
    }

    [Fact]
    public void Collar_and_bell_look_like_on_the_Mac()
    {
        var expected = PixelPicture.Load(Path.Combine(GoldenFiles.Folder, "collar.png"));
        using var renderer = new CatRenderer(graphics);
        using var picture = new Picture(graphics, Side, Side);
        var all = GoldenCollars.All;
        Assert.Equal(10, all.Count);
        // A collar is small: without it only one pixel in 500 is different, so this is much stricter than the others.
        for (var i = 0; i < all.Count; i++)
            Judge($"collar-{i}", expected.Cell(i % 5, i / 5, Side), Draw(renderer, picture, all[i].Pose, all[i].Yaw, all[i].Coat), average: 0.05, noticeable: 0.0003);
    }

    [Theory]
    [InlineData("calico")]
    [InlineData("heitang")]
    [InlineData("fenyuan")]
    [InlineData("sample")]
    public void Every_body_part_is_painted_like_on_the_Mac(string id)
    {
        var expected = PixelPicture.Load(Path.Combine(GoldenFiles.Folder, "textures", $"{id}.png"));
        var coat = GoldenCoats.Load(id);
        using var painter = new CoatPainter(graphics);
        using var page = new Picture(graphics, CoatOutline.TextureSize, CoatOutline.TextureSize, Format.R8G8B8A8_UNorm);
        using var target = graphics.OpenForDrawing(page.Texture, page.Format);
        for (var part = 0; part < Coat.Parts.Count; part++)
        {
            painter.Paint(coat, part, target);
            var got = new PixelPicture(page.Width, page.Height, SwapRedAndBlue(page.Read())).Halved();
            Judge($"texture-{id}-{Coat.Parts[part]}", expected.Cell(part % 3, part / 3, 512), got, average: 1.0, noticeable: 0.006);
        }
    }

    private static PixelPicture Draw(CatRenderer renderer, Picture picture, Pose pose, float yaw, Coat coat)
    {
        var rig = Rig.Build(pose, yaw, coat, new RigView(new Vector2(Side, Side), Rig.CanvasSpan / Side, Ink: 0.0164f, Border: 0.0328f, Time: 0));
        renderer.Draw(picture.Target, Side, Side, rig, coat);
        return new PixelPicture(Side, Side, picture.Read());
    }

    private void Judge(string name, PixelPicture expected, PixelPicture got, double average, double noticeable)
    {
        PixelPicture.Column([expected, got]).Save(Path.Combine(Compare, $"{name}.png"));
        var off = got.Compare(expected);
        output.WriteLine($"{name}: average {off.Average:0.000}, noticeable {off.Noticeable:0.000%}");
        Assert.True(off.Average <= average && off.Noticeable <= noticeable, $"{name}: average {off.Average:0.00} of 255, {off.Noticeable:0.00%} of the pixels noticeable");
    }

    private static byte[] SwapRedAndBlue(byte[] pixels)
    {
        for (var i = 0; i < pixels.Length; i += 4) (pixels[i], pixels[i + 2]) = (pixels[i + 2], pixels[i]);
        return pixels;
    }
}

internal static class GoldenCoats
{
    /// <summary>One of the 13 templates, the painted "sample", or one of the two cats of the author the Mac version drew for comparison.</summary>
    public static Coat Load(string id) => id switch
    {
        "heitang" => CoatFile.Load(Path.Combine(GoldenFiles.Repository, "my-cats", "黑糖.meowcat")) with { Id = id },
        "fenyuan" => CoatFile.Load(Path.Combine(GoldenFiles.Repository, "my-cats", "粉圓.meowcat")) with { Id = id },
        _ => CoatFile.Load(Path.Combine(GoldenFiles.Folder, "templates", $"{id}.json")),
    };
}
