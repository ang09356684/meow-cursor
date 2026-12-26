using MeowCursor.Guard;
using MeowCursor.Safety;

namespace MeowCursor.Tests;

public class GuardLogicTests
{
    [Fact]
    public void Five_unanswered_pings_in_a_row_mean_stuck()
    {
        var counter = new HangCounter(Limit: 5);
        for (var i = 0; i < 4; i++) counter = counter.Next(answered: false);
        Assert.False(counter.IsStuck);
        Assert.True(counter.Next(answered: false).IsStuck);
    }

    [Fact]
    public void One_answer_starts_the_count_again()
    {
        var counter = new HangCounter(Limit: 2).Next(false).Next(true).Next(false);
        Assert.False(counter.IsStuck);
    }

    [Fact]
    public void Watch_arguments_survive_the_round_trip()
    {
        var args = new GuardArgs(GuardMode.Watch, 4321, 0x1A2B3C);
        Assert.Equal(args, GuardArgs.Parse(args.ToArguments()));
        var detach = args with { Mode = GuardMode.Detach };
        Assert.Equal(detach, GuardArgs.Parse(detach.ToArguments()));
    }

    [Fact]
    public void Restore_needs_no_process() => Assert.Equal(GuardMode.Restore, GuardArgs.Parse(["--restore"])?.Mode);

    [Theory]
    [InlineData()]
    [InlineData("--watch")]
    [InlineData("--watch", "0", "12")]
    [InlineData("--watch", "-5", "12")]
    [InlineData("--watch", "12", "0")]
    [InlineData("--watch", "abc", "12")]
    [InlineData("--unknown", "12", "12")]
    public void Bad_arguments_are_refused(params string[] args) => Assert.Null(GuardArgs.Parse(args));

    [Fact]
    public void Gives_up_when_the_guard_keeps_dying()
    {
        var policy = new RestartPolicy(Limit: 3, WindowSeconds: 30);
        for (var i = 0; i < 3; i++)
        {
            Assert.True(policy.Allows(i));
            policy = policy.Record(i);
        }
        Assert.False(policy.Allows(3));
        Assert.True(policy.Allows(31.5));
    }
}

public class TroubleTests
{
    [Theory]
    [InlineData(Trouble.MainGone, false)]
    [InlineData(Trouble.WindowGone, false)]   // it stopped drawing on its own and may be showing an error message
    [InlineData(Trouble.MainStuck, true)]
    [InlineData(Trouble.Hotkey, true)]
    public void Only_ends_the_main_program_when_it_is_stuck_or_the_user_asks(Trouble trouble, bool ends) =>
        Assert.Equal(ends, trouble.EndsMain());
}
