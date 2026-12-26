using MeowCursor.Guard;
using MeowCursor.Safety;

namespace MeowCursor.Tests;

public class GuardLinkTests
{
    private sealed class FakeGuard : IGuardProcess
    {
        public bool HasExited { get; set; }
        public void Dispose() { }
    }

    private sealed class FakeLauncher : IGuardLauncher
    {
        public int Launches { get; private set; }
        public Dictionary<int, FakeGuard> Running { get; } = [];
        public void Launch() => Launches++;
        public IGuardProcess? Find(int processId) => Running.GetValueOrDefault(processId);
    }

    private readonly FakeLauncher launcher = new();
    private readonly GuardLink link;

    public GuardLinkTests() => link = new GuardLink(launcher);

    private FakeGuard Report(int processId, GuardStatus status = GuardStatus.Ready)
    {
        var guard = launcher.Running.TryGetValue(processId, out var known) ? known : launcher.Running[processId] = new FakeGuard();
        link.OnReport(processId, status);
        return guard;
    }

    [Fact]
    public void Starts_one_guard_and_waits_for_its_report()
    {
        link.Check(0);
        link.Check(1);
        Assert.Equal(1, launcher.Launches);
        Assert.False(link.IsReady);
        Report(10);
        Assert.True(link.IsReady);
    }

    [Fact]
    public void Ignores_a_report_from_an_unknown_process()
    {
        link.OnReport(999, GuardStatus.Ready);
        Assert.False(link.IsReady);
    }

    [Fact]
    public void Starts_another_guard_at_once_when_it_is_gone()
    {
        link.Check(0);
        Report(10).HasExited = true;
        Assert.False(link.IsReady);
        link.Check(0.1);
        Assert.Equal(2, launcher.Launches);
    }

    [Fact]
    public void Tries_again_when_no_report_arrives()
    {
        link.Check(0);
        link.Check(7);
        Assert.Equal(2, launcher.Launches);
    }

    [Fact]
    public void A_late_first_guard_is_not_undone_by_the_second_one()
    {
        link.Check(0);
        link.Check(7);                            // the first guard is slow, a second one starts
        var first = Report(10);                   // the first one reports after all
        Report(11, GuardStatus.HotkeyTaken);      // so the second one cannot get the hotkey
        Assert.True(link.IsReady);
        Assert.False(link.HotkeyTaken);
        first.HasExited = true;
        link.Check(8);
        Assert.Equal(3, launcher.Launches);
    }

    [Fact]
    public void Stops_when_another_program_owns_the_hotkey()
    {
        link.Check(0);
        Report(10, GuardStatus.HotkeyTaken);
        link.Check(100);
        Assert.True(link.HotkeyTaken);
        Assert.False(link.IsReady);
        Assert.Equal(1, launcher.Launches);
    }

    [Fact]
    public void Gives_up_after_too_many_guards_but_accepts_a_late_one()
    {
        for (var i = 0; i < 6; i++) link.Check(i * 7);
        Assert.True(link.GaveUp);
        Assert.Equal(4, launcher.Launches);
        Report(10);
        Assert.True(link.IsReady);
        Assert.False(link.GaveUp);
    }
}
