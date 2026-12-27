using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Desktop;
using MeowCursor.Drawing;
using MeowCursor.Tests.Golden;
using MeowCursor.Tray;

namespace MeowCursor.Tests;

/// <summary>
/// What makes the cat cheap to draw must never be seen: the shader leaves out what a ray cannot reach, pictures that look the
/// same are not drawn again, and only the coat textures in use are kept. Drawn with the software renderer.
/// </summary>
public sealed class ThriftTests : IDisposable
{
    private const int Side = 200;
    private const float Span = 3.2f;   // large enough for every body in every motion

    private readonly GraphicsDevice graphics = GraphicsDevice.Create(software: true);
    private readonly CatRenderer renderer;

    public ThriftTests() => renderer = new CatRenderer(graphics);

    public void Dispose()
    {
        renderer.Dispose();
        graphics.Dispose();
    }

    private static Coat Calico(Physique? body = null) => GoldenCoats.Load("calico") with { Physique = body };

    /// <summary>All sliders at one end, or somewhere in between.</summary>
    private static Physique Body(int kind)
    {
        var random = new Random(kind);
        return Physique.Fields.Aggregate(new Physique(), (body, f) => f.With(body, kind switch { 0 => 1, 1 => f.Min, 2 => f.Max, _ => f.Min + (f.Max - f.Min) * random.NextSingle() }));
    }

    private static Rig RigOf(Mode mode, float t, float yaw, Coat coat, int side = Side, float span = Span) =>
        Rig.Build(PanelMotion.PoseOf(mode, t, t), yaw, coat, new RigView(new Vector2(side), span / side, Ink: 0.02f, Border: 0.03f, Time: t));

    private PixelPicture Draw(Rig rig, Coat coat, int side = Side, CatRenderer? with = null)
    {
        using var picture = new Picture(graphics, side, side);
        (with ?? renderer).Draw(picture.Target, side, side, rig, coat);
        return new PixelPicture(side, side, picture.Read());
    }

    [Fact]
    public void Knows_when_there_is_no_graphics_card() => Assert.True(graphics.IsSoftware);

    // ---- What a ray can reach ----

    public static TheoryData<int> Bodies => [0, 1, 2, 3, 4, 5];

    /// <summary>The mouse finds the cat with a calculation of its own that leaves nothing out, so it knows where the cat has to be.</summary>
    [Theory]
    [MemberData(nameof(Bodies))]
    public void Every_body_in_every_motion_is_drawn_without_holes(int kind)
    {
        var coat = Calico(Body(kind));
        foreach (var mode in Enum.GetValues<Mode>())
        {
            foreach (var yaw in (float[])[-1.9f, -0.6f, 0.7f, 2.6f])
            {
                var rig = RigOf(mode, 0.6f, yaw, coat);
                var skin = new CoatSkin(rig);
                var picture = Draw(rig, coat);
                for (var y = 1; y < Side - 1; y += 3)
                {
                    for (var x = 1; x < Side - 1; x += 3)
                    {
                        var at = new Vector2(x + 0.5f - Side / 2f, Side / 2f - y - 0.5f) * Span / Side;
                        if (skin.Hit(at) is null) continue;
                        // The outline is wider than one pixel, so the pixels next to the cat are full as well.
                        foreach (var (dx, dy) in ((int, int)[])[(0, 0), (1, 0), (-1, 0), (0, 1), (0, -1)])
                            Assert.True(picture.Pixels[((y + dy) * Side + x + dx) * 4 + 3] == 255, $"{mode}, body {kind}, yaw {yaw}: a hole at {x + dx}, {y + dy}");
                    }
                }
            }
        }
    }

    [Fact]
    public void Nothing_is_drawn_outside_of_the_part_that_counts()
    {
        var coat = Calico();
        var reach = RigReach.Of(RigOf(Mode.Sit, 1, -0.6f, coat));
        Assert.True(reach.Low.X < -0.2f && reach.Low.Y < 0 && reach.High.X > 0.2f && reach.High.Y > 0.7f);
        // Far less than the whole picture, or it would not save anything.
        Assert.True((reach.High - reach.Low).X * (reach.High - reach.Low).Y < Rig.CanvasSpan * Rig.CanvasSpan * 0.6f);
    }

    // ---- Pictures that look the same ----

    [Theory]
    [InlineData(false)]
    [InlineData(true)]
    public void A_picture_that_is_not_drawn_again_would_have_looked_the_same(bool wearsCollar)
    {
        const int side = 272;
        const float span = Rig.CanvasSpan, limit = 0.25f;
        var coat = Calico() with { Collar = wearsCollar ? "#2050FF" : null, Bell = wearsCollar };
        var brain = new Brain { Scale = 87 };
        (Rig Rig, PixelPicture Picture)? last = null;
        int kept = 0, drawn = 0;
        for (var i = 0; i < 60 * 40; i++)
        {
            // Walks for a second, then rests until it sleeps.
            var frame = brain.Update(new InputFrame { Dt = 1 / 60f, Pointer = new D2(500 + 400 * Math.Min(1, i / 60.0), 500) });
            var rig = Rig.Build(frame.Pose, frame.Yaw, coat, new RigView(new Vector2(side), span / side, 0.011f, 0.022f, i / 60f));
            if (last is { } before && RigChange.Between(before.Rig, rig) * side / span < limit)
            {
                kept++;
                if (kept % 9 != 0) continue;
                var off = Draw(rig, coat, side).Compare(before.Picture);
                Assert.True(off.Average < 0.35 && off.Noticeable < 0.004, $"frame {i}, {frame.Mode}: average {off.Average:0.00}, noticeable {off.Noticeable:0.00%}");
                continue;
            }
            drawn++;
            last = (rig, Draw(rig, coat, side));
        }
        Assert.True(kept > drawn * 0.5, $"{drawn} drawn, only {kept} saved");
    }

    [Fact]
    public void Everything_that_can_be_seen_counts_as_a_change()
    {
        var coat = Calico();
        var view = new RigView(new Vector2(Side), Span / Side, 0.02f, 0.03f, 0);
        var pose = PanelMotion.PoseOf(Mode.Sit, 1, 1) with { EyeOpen = 1, EyeHappy = 0, Mouth = 0, Dizzy = 0 };
        Rig Of(Pose p, Coat? c = null, RigView? v = null, float yaw = 0.3f) => Rig.Build(p, yaw, c ?? coat, v ?? view);
        var usual = Of(pose);

        Assert.Equal(0, RigChange.Between(usual, Of(pose)));
        Assert.Equal(0, RigChange.Between(usual, Of(pose, v: view with { Time = 5 })));   // only dizzy eyes look at the clock
        foreach (var (name, other) in new (string, Rig)[]
        {
            ("closed eyes", Of(pose with { EyeOpen = 0 })), ("happy eyes", Of(pose with { EyeHappy = 1 })), ("open mouth", Of(pose with { Mouth = 0.5f })),
            ("dizzy", Of(pose with { Dizzy = 1 })), ("size", Of(pose, v: view with { UnitsPerPixel = view.UnitsPerPixel * 1.01f })),
            ("eye colour", Of(pose, coat with { Eye = "#123456" })), ("nose", Of(pose, coat with { Nose = "#123456" })), ("one eye", Of(pose, coat with { EyeR = "#123456" })),
        })
            Assert.True(float.IsPositiveInfinity(RigChange.Between(usual, other)), name);
        var dizzy = pose with { Dizzy = 1 };
        Assert.True(float.IsPositiveInfinity(RigChange.Between(Of(dizzy), Of(dizzy))));

        foreach (var (name, other) in new (string, Rig)[]
        {
            ("turned", Of(pose, yaw: 0.31f)), ("head", Of(pose with { HeadYaw = pose.HeadYaw + 0.02f })), ("eyelid", Of(pose with { EyeOpen = 0.9f })),
            ("eyes", Of(pose with { LookY = pose.LookY + 0.005f })), ("tail", Of(pose with { TailYaw = pose.TailYaw + 0.02f })), ("lift", Of(pose with { Lift = 0.004f })),
        })
            Assert.InRange(RigChange.Between(usual, other), 0.0025f, 0.05f);
    }

    // ---- Coat textures ----

    [Theory]
    [InlineData(1 / 1000f, 0)]
    [InlineData(1 / 109f, 2)]
    [InlineData(1 / 218f, 1)]
    [InlineData(1 / 40f, 3)]
    [InlineData(1f, 6)]
    public void Only_the_textures_a_size_looks_at_are_kept(float unitsPerPixel, int step) => Assert.Equal(step, CoatTextures.StepFor(unitsPerPixel));

    [Theory]
    [InlineData(100)]
    [InlineData(272)]
    [InlineData(544)]
    public void Smaller_coat_textures_give_the_same_picture(int side)
    {
        var coat = GoldenCoats.Load("sample");
        using var full = new CatRenderer(graphics, keepsAllSizes: true);
        var rig = RigOf(Mode.Move, 0.4f, -0.6f, coat, side, Rig.CanvasSpan);
        var off = Draw(rig, coat, side).Compare(Draw(rig, coat, side, full));
        Assert.Equal(0, off.Average, 3);
    }

    [Theory]
    [InlineData(16)]
    [InlineData(20)]
    [InlineData(32)]
    public void The_icon_is_the_same_with_the_textures_of_the_large_cat(int side)
    {
        var coat = GoldenCoats.Load("sample");
        Draw(RigOf(Mode.Move, 0.4f, -0.6f, coat, 272, Rig.CanvasSpan), coat, 272);
        using var fresh = new CatRenderer(graphics);
        Assert.Equal(TrayIcons.Face(fresh, graphics, coat, side), TrayIcons.Face(renderer, graphics, coat, side));
    }

    [Fact]
    public void Another_size_and_back_uses_the_right_textures()
    {
        var coat = Calico();
        PixelPicture At(int side) => Draw(RigOf(Mode.Move, 0.4f, -0.6f, coat, side, Rig.CanvasSpan), coat, side);
        var first = At(120);
        At(700);
        Assert.Equal(0, At(120).Compare(first).Average, 3);
    }
}

public sealed class OverlayOrderTests
{
    [Fact]
    public void Notices_a_window_that_covers_the_cat()
    {
        using var cat = new OverlayWindow((_, _, _) => null);
        using var marker = new OverlayWindow((_, _, _) => null);
        using var menu = new OverlayWindow((_, _, _) => null);
        foreach (var window in (OverlayWindow[])[cat, marker, menu]) window.Place(new PixelPoint(-20_000, -20_000), 8);
        Assert.False(marker.IsOnTop(cat));   // nothing is visible yet

        cat.SetVisible(true);
        marker.SetVisible(true);
        // Other programs may raise a window at the same moment, so it can take more than one try.
        Assert.True(SpinWait.SpinUntil(() => { cat.Raise(); marker.Raise(); return marker.IsOnTop(cat); }, 3000));

        menu.Raise();
        Assert.False(marker.IsOnTop(cat));
        menu.SetVisible(false);
        Assert.True(SpinWait.SpinUntil(() => { cat.Raise(); marker.Raise(); return marker.IsOnTop(cat); }, 3000));
        cat.Raise();   // now the cat covers its own marker
        Assert.False(marker.IsOnTop(cat));
    }
}
