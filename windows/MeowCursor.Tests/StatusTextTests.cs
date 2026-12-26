using MeowCursor.Desktop;
using MeowCursor.Tray;

namespace MeowCursor.Tests;

public class StatusTextTests
{
    private static readonly LoopStatus Ready = new(CatVisible: true, CursorHidden: false, GuardReady: true, TrialsFinished: 0, LoopProblem.None);

    [Fact]
    public void Counts_down_while_a_trial_hides_the_cursor()
    {
        var text = StatusText.For(Ready with { CursorHidden = true }, secondsLeft: 6.2);
        Assert.Contains("藏起來了", text);
        Assert.Contains("7", text);   // rounded up: never shows 0 while it is still hidden
    }

    [Fact]
    public void Says_so_when_the_trial_is_over() =>
        Assert.Contains("測試跑完", StatusText.For(Ready with { TrialsFinished = 1 }, null));

    [Fact]
    public void Does_not_claim_a_finished_trial_that_never_ran() =>
        Assert.DoesNotContain("跑完", StatusText.For(Ready, null));

    [Fact]
    public void Explains_a_trial_that_was_asked_for_but_cannot_hide() =>
        Assert.Contains("還沒藏起來", StatusText.For(Ready, secondsLeft: 9));

    [Theory]
    [InlineData(nameof(LoopProblem.HotkeyTaken), "Ctrl+Alt+Shift+M")]
    [InlineData(nameof(LoopProblem.GuardKeepsEnding), "看守程式")]
    [InlineData(nameof(LoopProblem.CannotHide), "Windows")]
    public void Problems_come_first(string problem, string part) =>
        Assert.Contains(part, StatusText.For(Ready with { Problem = Enum.Parse<LoopProblem>(problem), TrialsFinished = 1 }, 5));

    [Fact]
    public void Waits_for_the_guard() => Assert.Contains("啟動中", StatusText.For(default, null));
}
