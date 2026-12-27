using MeowCursor.Core.Motion;
using MeowCursor.Desktop;

namespace MeowCursor.Tests;

public class LayoutTests
{
    [Fact]
    public void Sizes_follow_the_monitor_and_the_cat()
    {
        Assert.Equal(218, new Layout(96, 87).Canvas);
        Assert.Equal(272, new Layout(120, 87).Canvas);
        Assert.Equal(272 + 2 * 46, new Layout(120, 87).CatSide);
        Assert.Equal(new Layout(96, 174).Canvas, new Layout(192, 87).Canvas);
    }

    [Fact]
    public void The_feet_are_below_the_middle_of_the_picture()
    {
        var layout = new Layout(96, 100);
        Assert.Equal(layout.CatSide / 2f, layout.Feet.X);
        Assert.Equal(layout.CatSide / 2f + 58, layout.Feet.Y, 3);
        var corner = layout.CatCorner(new D2(1000, 700));
        Assert.Equal(1000, corner.X + layout.Feet.X, 0.51f);
        Assert.Equal(700, corner.Y + layout.Feet.Y, 0.51f);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(23)]
    [InlineData(63)]
    public void Markers_are_centred_on_the_hot_spot(int side) =>
        Assert.Equal(new PixelPoint(500 - side / 2, 300 - side / 2), Layout.Centred(new PixelPoint(500, 300), side));

    [Fact]
    public void Markers_always_have_a_middle_pixel()
    {
        foreach (var dpi in new uint[] { 96, 120, 144, 168, 192 }) Assert.Equal(1, new Layout(dpi, 87).MarkerSide(64) % 2);
    }
}

public class PointSpaceTests
{
    [Fact]
    public void Up_on_the_screen_is_up_for_the_brain()
    {
        var space = PointSpace.Start(new PixelPoint(100, 100), 1).MovedTo(new PixelPoint(130, 60), 1);
        Assert.Equal(new D2(30, 40), space.Points);
    }

    [Fact]
    public void The_pointer_itself_is_always_exactly_where_it_is()
    {
        var space = PointSpace.Start(new PixelPoint(100, 100), 1.25f).MovedTo(new PixelPoint(731, 402), 1.25f);
        Assert.Equal(new D2(731, 402), space.ToScreen(space.Points));
    }

    [Fact]
    public void Crossing_to_a_monitor_with_another_scale_is_not_a_jump()
    {
        var space = PointSpace.Start(new PixelPoint(2559, 500), 1);
        var cat = space.Points - new D2(40, 0);
        var next = space.MovedTo(new PixelPoint(2560, 500), 2);
        Assert.True((next.Points - space.Points).Length < 1.01);   // one pixel, not the whole width of the monitor
        Assert.Equal(2560 - 2 * 40.5, next.ToScreen(cat).X, 3);    // and the same distance in points
    }
}

public class FramePaceTests
{
    [Theory]
    [InlineData(60, 60)]
    [InlineData(120, 60)]
    [InlineData(144, 72)]
    [InlineData(240, 60)]
    public void The_cat_is_drawn_about_sixty_times_a_second(int hz, int expected)
    {
        var pace = new FramePace();
        pace.Restart(0);
        var drawn = 0;
        for (var i = 0; i < hz * 10; i++)
        {
            pace.Note(i / (double)hz, active: true);
            if (pace.ShouldDrawCat(i / (double)hz, 1.0 / hz)) drawn++;
        }
        Assert.InRange(drawn / 10.0, expected - 1, expected + 1);
    }

    [Fact]
    public void Rests_after_a_quarter_of_a_second_and_wakes_at_once()
    {
        var pace = new FramePace();
        pace.Restart(0);
        pace.Note(0.2, active: false);
        Assert.False(pace.IsIdle);
        pace.Note(0.3, active: false);
        Assert.True(pace.IsIdle);
        var drawn = Enumerable.Range(0, 300).Count(i =>
        {
            pace.Note(0.3 + i / 30.0, active: false);
            return pace.ShouldDrawCat(0.3 + i / 30.0, 1 / 144.0);
        });
        Assert.InRange(drawn, 145, 155);
        pace.Note(20, active: true);
        Assert.False(pace.IsIdle);
    }

    [Fact]
    public void The_Zzz_get_a_picture_at_every_check()
    {
        var pace = new FramePace();
        pace.Restart(0);
        var drawn = Enumerable.Range(0, 300).Count(i =>
        {
            pace.Note(1 + i / 30.0, active: false);
            return pace.ShouldDrawCat(1 + i / 30.0, 1 / 144.0, hasEffects: true);
        });
        Assert.InRange(drawn, 295, 300);
    }
}

public class TestOptionsTests
{
    [Fact]
    public void Everything_that_is_not_an_option_is_a_file()
    {
        var (options, rest) = TestOptions.Parse(["a.meowcat", "--test-hang-after", "1.5", "--test-keep-cursor", "b.json", "--test-hang-after"]);
        Assert.Equal(new TestOptions(TimeSpan.FromSeconds(1.5), true), options);
        Assert.Equal(["a.meowcat", "b.json", "--test-hang-after"], rest);
        Assert.True(TestOptions.Parse(["--test-without-card"]).Options.WithoutCard);
    }
}
