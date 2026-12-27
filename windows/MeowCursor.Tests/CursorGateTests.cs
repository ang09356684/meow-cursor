using MeowCursor.Safety;

namespace MeowCursor.Tests;

public class CursorGateTests
{
    private static readonly DesktopState AllGood = new() { WantHidden = true, GuardReady = true, GraphicsReady = true };

    [Fact]
    public void Hides_the_cursor_when_everything_is_ready() =>
        Assert.Equal(new CursorDecision(ShowCat: true, HideCursor: true), CursorGate.Decide(AllGood));

    [Fact]
    public void Never_hides_the_cursor_without_a_running_guard() =>
        Assert.Equal(new CursorDecision(true, false), CursorGate.Decide(AllGood with { GuardReady = false }));

    [Fact]
    public void Shows_only_the_cat_when_hiding_was_not_asked_for() =>
        Assert.Equal(new CursorDecision(true, false), CursorGate.Decide(AllGood with { WantHidden = false }));

    [Fact]
    public void Gives_the_cursor_back_while_another_window_covers_the_cat() =>
        Assert.Equal(new CursorDecision(true, false), CursorGate.Decide(AllGood with { Covered = true }));

    public static TheoryData<string> Blockers => ["paused", "secure", "locked", "game", "video", "touch", "graphics"];

    [Theory]
    [MemberData(nameof(Blockers))]
    public void Puts_the_cat_away_and_gives_the_cursor_back(string blocker)
    {
        var state = blocker switch
        {
            "paused" => AllGood with { Paused = true },
            "secure" => AllGood with { SecureDesktop = true },
            "locked" => AllGood with { SessionLocked = true },
            "game" => AllGood with { ExclusiveFullscreen = true },
            "video" => AllGood with { Video = true },
            "touch" => AllGood with { TouchInput = true },
            "graphics" => AllGood with { GraphicsReady = false },
            _ => throw new ArgumentOutOfRangeException(nameof(blocker)),
        };
        Assert.Equal(new CursorDecision(false, false), CursorGate.Decide(state));
    }

    [Fact]
    public void The_cat_returns_when_a_video_in_full_screen_is_paused()
    {
        var playing = AllGood with { Video = true };
        Assert.False(CursorGate.Decide(playing).ShowCat);
        Assert.Equal(new CursorDecision(ShowCat: true, HideCursor: true), CursorGate.Decide(playing with { Video = false }));
    }

    [Fact]
    public void An_empty_state_is_the_safe_state() => Assert.False(CursorGate.Decide(default).HideCursor);
}
