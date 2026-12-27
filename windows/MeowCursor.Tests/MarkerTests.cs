using MeowCursor.Core.Settings;
using MeowCursor.Desktop;

namespace MeowCursor.Tests;

public class MarkerRulesTests
{
    [Theory]
    [InlineData(nameof(CursorKind.Arrow), nameof(MarkerStyle.Dot))]
    [InlineData(nameof(CursorKind.Busy), nameof(MarkerStyle.Dot))]
    [InlineData(nameof(CursorKind.Unknown), nameof(MarkerStyle.Dot))]
    [InlineData(nameof(CursorKind.Hand), nameof(MarkerStyle.HandDot))]
    [InlineData(nameof(CursorKind.Shape), nameof(MarkerStyle.CursorCopy))]
    public void With_the_system_cursor_hidden_the_marker_says_what_a_click_would_do(string kind, string marker) =>
        Assert.Equal(marker, MarkerRules.For(Enum.Parse<CursorKind>(kind), systemCursorHidden: true).ToString());

    [Theory]
    [InlineData(nameof(CursorKind.Arrow), nameof(MarkerStyle.Dot))]
    [InlineData(nameof(CursorKind.Hand), nameof(MarkerStyle.Nothing))]
    [InlineData(nameof(CursorKind.Shape), nameof(MarkerStyle.Nothing))]
    public void With_the_system_cursor_visible_the_dot_never_sits_on_top_of_a_shape(string kind, string marker) =>
        Assert.Equal(marker, MarkerRules.For(Enum.Parse<CursorKind>(kind), systemCursorHidden: false).ToString());

    [Theory]
    [InlineData(nameof(CursorKind.Hand), nameof(MarkerStyle.Dot))]          // a slider, the time line of a video: no ring around the dot
    [InlineData(nameof(CursorKind.Arrow), nameof(MarkerStyle.Dot))]         // a file
    [InlineData(nameof(CursorKind.Shape), nameof(MarkerStyle.CursorCopy))]  // the beam still shows where the text is selected
    public void The_ring_goes_while_something_is_pushed(string kind, string marker) =>
        Assert.Equal(marker, MarkerRules.For(Enum.Parse<CursorKind>(kind), systemCursorHidden: true, isPushing: true).ToString());

    [Fact]
    public void The_dot_stands_in_for_the_arrow_until_Windows_shows_it()
    {
        Assert.Equal(MarkerChoice.Laser, MarkerRules.Shown(MarkerChoice.Arrow, systemCursorHidden: true));
        Assert.Equal(MarkerChoice.Arrow, MarkerRules.Shown(MarkerChoice.Arrow, systemCursorHidden: false));
        foreach (var other in (MarkerChoice[])[MarkerChoice.Laser, MarkerChoice.Paw, MarkerChoice.None])
            Assert.Equal(other, MarkerRules.Shown(other, systemCursorHidden: true));
    }

    [Fact]
    public void A_visible_system_cursor_gets_no_dot_on_top_while_pushing() =>
        Assert.Equal(MarkerStyle.Nothing, MarkerRules.For(CursorKind.Hand, systemCursorHidden: false, isPushing: true));
}

public class CursorPictureTests
{
    private const uint Clear = 0, Black = 0xFF000000, White = 0xFFFFFFFF;

    private static uint At(CursorImage s, int x, int y) => BitConverter.ToUInt32(s.Pixels, (y * s.Side + x) * 4);

    [Fact]
    public void The_hot_spot_ends_up_exactly_in_the_middle()
    {
        var pixels = new uint[4 * 3];
        pixels[2 * 4 + 1] = White;   // x 1, y 2
        var sprite = new CursorPicture(4, 3, HotX: 1, HotY: 2, pixels).Centred();
        Assert.Equal(5, sprite.Side);   // two pixels to the farthest edge, on both sides of the middle
        Assert.Equal(White, At(sprite, 2, 2));
        Assert.Equal(1, Enumerable.Range(0, 25).Count(i => At(sprite, i % 5, i / 5) != Clear));
    }

    [Fact]
    public void A_hot_spot_outside_the_picture_is_moved_inside() =>
        Assert.Equal(3, new CursorPicture(2, 2, 9, -4, new uint[4]).Centred().Side);

    [Fact]
    public void Inverting_pixels_become_black_with_a_white_edge()
    {
        // The text cursor inverts what is below it. That cannot be done in an overlay, so it has to be readable on any background.
        var keep = Enumerable.Repeat(true, 25).ToArray();
        var flip = new bool[25];
        flip[12] = true;
        var picture = CursorPicture.FromMasks(5, 5, 2, 2, keep, flip);
        Assert.Equal(Black, picture.Pixels[12]);
        Assert.Equal(8, picture.Pixels.Count(p => p == White));
        Assert.Equal(16, picture.Pixels.Count(p => p == Clear));
    }

    [Fact]
    public void Plain_mask_pixels_are_black_or_white()
    {
        var picture = CursorPicture.FromMasks(2, 1, 0, 0, keep: [false, false], flip: [false, true]);
        Assert.Equal([Black, White], picture.Pixels);
    }

    [Fact]
    public void Colours_are_multiplied_by_their_alpha()
    {
        var picture = CursorPicture.FromColour(2, 1, 0, 0, colour: [0x80FF8000, 0x00FFFFFF], keep: [false, true]);
        Assert.Equal([0x80804000u, Clear], picture.Pixels);
    }

    [Fact]
    public void Old_colour_cursors_without_alpha_use_the_mask()
    {
        var picture = CursorPicture.FromColour(3, 1, 0, 0, colour: [0x00112233, 0x00000000, 0x00FFFFFF], keep: [false, true, false]);
        Assert.Equal([0xFF112233u, Clear, White], picture.Pixels);
    }
}
