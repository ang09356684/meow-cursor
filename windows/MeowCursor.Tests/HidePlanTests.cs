using MeowCursor.Safety;

namespace MeowCursor.Tests;

public class HidePlanTests
{
    [Fact]
    public void The_default_plan_never_hides() => Assert.False(default(HidePlan).IsOn(0));

    [Fact]
    public void A_trial_ends_by_itself()
    {
        var plan = HidePlan.Trial(now: 100, seconds: 10);
        Assert.True(plan.IsOn(100));
        Assert.True(plan.IsOn(109.9));
        Assert.False(plan.IsOn(110));
    }

    [Fact]
    public void Always_does_not_end() => Assert.True(HidePlan.Always.IsOn(1e12));

    [Fact]
    public void Only_a_finished_trial_counts_as_finished()
    {
        Assert.False(HidePlan.Trial(100, 10).IsFinishedTrial(105));
        Assert.True(HidePlan.Trial(100, 10).IsFinishedTrial(110));
        Assert.False(HidePlan.Always.IsFinishedTrial(110));
        Assert.False(default(HidePlan).IsFinishedTrial(110));
    }
}
