using MeowCursor.Desktop;

namespace MeowCursor.Tests;

public class PlacementTests
{
    [Fact]
    public void Scale_follows_the_monitor()
    {
        Assert.Equal(87, new Layout(96).UnitPixels, 3);
        Assert.Equal(108.75, new Layout(120).UnitPixels, 3);
        Assert.Equal(272, new Layout(120).CatSide);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(23)]
    [InlineData(63)]
    public void Markers_are_centred_on_the_hot_spot(int side)
    {
        var corner = Layout.Centred(new PixelPoint(500, 300), side);
        Assert.Equal(new PixelPoint(500 - side / 2, 300 - side / 2), corner);
    }

    [Fact]
    public void Drawn_markers_have_one_pixel_exactly_in_the_middle()
    {
        foreach (var dpi in new uint[] { 96, 120, 144, 168, 192 })
        {
            Assert.Equal(1, new Layout(dpi).DotSide % 2);
            Assert.Equal(1, new Layout(dpi).HandDotSide % 2);
        }
    }

    [Fact]
    public void The_cat_stands_left_of_and_above_the_pointer_like_on_the_Mac()
    {
        // Brain.offset at -45 degrees, standard body: (0.415, -0.145) with y up.
        var root = new Layout(96).CatRoot(new PixelPoint(1000, 1000));
        Assert.Equal(1000 - 0.415 * 87, root.X, 2);
        Assert.Equal(1000 - 0.145 * 87, root.Y, 2);
    }

    [Fact]
    public void The_canvas_centre_is_above_the_feet()
    {
        var layout = new Layout(96);
        var corner = layout.CatCorner(new Vec(400, 400));
        Assert.Equal(400, corner.X + layout.CatSide / 2.0, 0);
        Assert.Equal(400 - 0.58 * 87, corner.Y + layout.CatSide / 2.0, 0);
    }

    [Fact]
    public void Following_settles_and_never_overshoots()
    {
        var at = new Vec(0, 0);
        var goal = new Vec(100, -50);
        for (var i = 0; i < 200; i++)
        {
            at = Layout.Follow(at, goal, 1 / 144.0);
            Assert.InRange(at.X, 0, 100);
            Assert.InRange(at.Y, -50, 0);
        }
        Assert.Equal(goal, at);
        Assert.Equal(goal, Layout.Follow(new Vec(0, 0), goal, 1000));
    }
}
