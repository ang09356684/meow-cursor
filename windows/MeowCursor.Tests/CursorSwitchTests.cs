using MeowCursor.Safety;

namespace MeowCursor.Tests;

public class CursorSwitchTests
{
    private static readonly CursorDecision Hidden = new(ShowCat: true, HideCursor: true);
    private static readonly CursorDecision CatOnly = new(true, false);
    private static readonly CursorDecision Away = new(false, false);

    /// <summary>Records every call in order, and refuses the ones a test wants to fail.</summary>
    private sealed class Fake : ICursor, ICat
    {
        public List<string> Calls { get; } = [];
        public HashSet<string> Refuse { get; } = [];

        bool ICursor.Hide() => Do("hide cursor");
        bool ICursor.Show() => Do("show cursor");
        bool ICursor.Restore() => Do("restore cursor");
        bool ICat.TryShow() => Do("show cat");
        void ICat.Hide() => Do("hide cat");

        private bool Do(string call)
        {
            Calls.Add(call);
            return !Refuse.Contains(call);
        }
    }

    private readonly Fake fake = new();
    private readonly CursorSwitch sut;

    public CursorSwitchTests() => sut = new CursorSwitch(fake, fake);

    [Fact]
    public void The_cat_comes_first_and_leaves_last()
    {
        sut.Apply(Hidden);
        sut.Apply(Away);
        Assert.Equal(["show cat", "hide cursor", "show cursor", "hide cat"], fake.Calls);
    }

    [Fact]
    public void Does_nothing_twice()
    {
        Assert.True(sut.Apply(Hidden));
        Assert.False(sut.Apply(Hidden));
        Assert.Equal(["show cat", "hide cursor"], fake.Calls);
    }

    [Fact]
    public void Never_hides_the_cursor_when_the_cat_could_not_be_drawn()
    {
        fake.Refuse.Add("show cat");
        sut.Apply(Hidden);
        Assert.DoesNotContain("hide cursor", fake.Calls);
        Assert.False(sut.CatVisible);
        Assert.False(sut.CursorHidden);
    }

    [Fact]
    public void A_refused_hide_gives_up_and_restores()
    {
        fake.Refuse.Add("hide cursor");
        sut.Apply(Hidden);
        sut.Apply(Hidden);
        Assert.True(sut.HideRefused);
        Assert.False(sut.CursorHidden);
        Assert.Equal(["show cat", "hide cursor", "restore cursor"], fake.Calls);
    }

    [Fact]
    public void Keeps_trying_until_the_cursor_is_really_back()
    {
        sut.Apply(Hidden);
        fake.Refuse.UnionWith(["show cursor", "restore cursor"]);
        sut.Apply(Away);
        Assert.True(sut.CursorHidden);
        Assert.True(sut.CatVisible);   // one of them must stay

        fake.Refuse.Clear();
        sut.Apply(Away);
        Assert.False(sut.CursorHidden);
        Assert.False(sut.CatVisible);
    }

    [Fact]
    public void Falls_back_to_the_thorough_way_when_the_quick_one_fails()
    {
        sut.Apply(Hidden);
        fake.Refuse.Add("show cursor");
        sut.Apply(CatOnly);
        Assert.False(sut.CursorHidden);
        Assert.Equal("restore cursor", fake.Calls[^1]);
    }

    [Fact]
    public void Hides_again_only_while_it_should_be_hidden()
    {
        sut.KeepHidden();
        Assert.Empty(fake.Calls);

        sut.Apply(Hidden);
        sut.KeepHidden();
        Assert.Equal(2, fake.Calls.Count(c => c == "hide cursor"));

        fake.Refuse.UnionWith(["show cursor", "restore cursor"]);
        sut.Apply(CatOnly);   // still hidden, but not wanted any more
        sut.KeepHidden();
        Assert.Equal(2, fake.Calls.Count(c => c == "hide cursor"));
    }
}
