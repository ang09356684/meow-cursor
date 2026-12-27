using MeowCursor.Core.Settings;
using MeowCursor.Desktop;

namespace MeowCursor.Tests;

/// <summary>What other programs do: dragging files, showing a video, taking pictures of the screen.</summary>
public sealed class SurroundingsTests
{
    [Fact]
    public void Something_that_is_carried_stays_carried_until_the_button_is_up()
    {
        var found = false;
        var asked = 0;
        var watch = new CarryWatch(isOnPanel: () => false, isCarrying: () => { asked++; return found; });
        Assert.False(watch.Read(leftDown: false, CursorKind.Arrow));
        Assert.Equal(0, asked);                      // nobody is dragging, so nobody is asked
        Assert.False(watch.Read(leftDown: true, CursorKind.Arrow));
        found = true;
        Assert.True(watch.Read(leftDown: true, CursorKind.Arrow));
        found = false;
        Assert.True(watch.Read(leftDown: true, CursorKind.Arrow));     // the ball must not flicker when the sign is gone for a moment
        Assert.Equal(2, asked);
        Assert.False(watch.Read(leftDown: false, CursorKind.Arrow));
        Assert.False(watch.Read(leftDown: true, CursorKind.Arrow));    // the next drag starts from the beginning
    }

    [Fact]
    public void Nothing_pressed_in_the_control_panel_gets_a_ball()
    {
        var onPanel = true;
        var watch = new CarryWatch(isOnPanel: () => onPanel, isCarrying: () => false);
        Assert.False(watch.Read(leftDown: false, CursorKind.Arrow));
        Assert.True(watch.Read(leftDown: true, CursorKind.Arrow));
        onPanel = false;
        Assert.True(watch.Read(leftDown: true, CursorKind.Arrow));     // a slider is still held when the pointer leaves the panel
        Assert.False(watch.Read(leftDown: false, CursorKind.Arrow));
        Assert.False(watch.Read(leftDown: true, CursorKind.Arrow));    // pressed somewhere else ...
        onPanel = true;
        Assert.False(watch.Read(leftDown: true, CursorKind.Arrow));    // ... and dragged across the panel: the ball stays
    }

    [Theory]
    [InlineData("Arrow", false)]   // moving a window, a scroll bar, a box around some files
    [InlineData("Busy", false)]
    [InlineData("Hand", true)]     // the time line of a video
    [InlineData("Shape", true)]    // selecting text, changing the size of something
    public void The_cursor_at_the_press_says_what_is_dragged(string kind, bool expected)
    {
        var cursor = Enum.Parse<CursorKind>(kind);
        var watch = new CarryWatch(isOnPanel: () => false, isCarrying: () => false);
        watch.Read(leftDown: false, cursor);
        Assert.Equal(expected, watch.Read(leftDown: true, cursor));
        // Another cursor on the way changes nothing.
        foreach (var other in Enum.GetValues<CursorKind>()) Assert.Equal(expected, watch.Read(leftDown: true, other));
        Assert.False(watch.Read(leftDown: false, cursor));
    }

    [Fact]
    public void Knows_its_own_windows()
    {
        // Far outside of the screen there is no window at all.
        Assert.False(SystemProbe.IsOwnWindowAt(new PixelPoint(-30_000, -30_000)));
    }

    public static TheoryData<string, bool, string, bool, bool, int, int, int, int> Windows => new()
    {
        { "full screen video", true, "Chrome_WidgetWin_1", false, false, 0, 0, 2560, 1440 },
        { "a little larger than the screen", true, "player", false, false, -1, -1, 2561, 1441 },
        { "full screen, but still with a title", true, "player", false, true, 0, 0, 2560, 1440 },
        { "above the taskbar", false, "Chrome_WidgetWin_1", false, false, 0, 0, 2560, 1392 },
        { "maximised while the taskbar hides", false, "Notepad", true, true, -8, -8, 2568, 1448 },
        { "only a part", false, "player", false, false, 100, 100, 900, 700 },
        { "the desktop", false, "Progman", false, false, 0, 0, 2560, 1440 },
        { "the desktop with pictures", false, "WorkerW", false, false, 0, 0, 2560, 1440 },
        { "choosing a window with Alt+Tab", false, "XamlExplorerHostIslandWindow", false, false, 0, 0, 2560, 1440 },
        { "the same in Windows 10", false, "MultitaskingViewFrame", false, false, 0, 0, 2560, 1440 },
        { "on the monitor beside it", false, "player", false, false, 2560, 0, 5120, 1440 },
    };

    [Theory]
    [MemberData(nameof(Windows))]
    public void Knows_a_window_that_fills_the_screen(string what, bool expected, string kind, bool isMaximised, bool hasTitle, int left, int top, int right, int bottom)
    {
        var screen = new PixelArea(0, 0, 2560, 1440);
        Assert.True(expected == new WindowLook(kind, new PixelArea(left, top, right, bottom), isMaximised, hasTitle).Fills(screen), what);
    }

    [Fact]
    public void The_screen_stays_on_while_a_program_asks_for_it()
    {
        var before = SystemProbe.IsScreenKeptOn();   // whoever runs the tests may be watching something
        using (new PretendVideo()) Assert.True(SystemProbe.IsScreenKeptOn());
        Assert.Equal(before, SystemProbe.IsScreenKeptOn());   // a paused video no longer asks for it
    }

    [Fact]
    public void The_windows_of_the_cat_can_be_left_out_of_pictures()
    {
        using var window = new OverlayWindow((_, _, _) => null);
        Assert.False(window.IsHiddenFromCapture);
        if (!OverlayWindow.CanHideFromCapture) return;   // an older Windows
        Assert.True(window.HideFromCapture(true));
        Assert.True(window.IsHiddenFromCapture);
        Assert.True(window.HideFromCapture(false));
        Assert.False(window.IsHiddenFromCapture);
    }

    [Fact]
    public void Only_the_arrow_leaves_the_system_cursor_where_it_is()
    {
        var look = new CatLook { Coat = Golden.GoldenCoats.Load("calico") };
        foreach (var choice in Enum.GetValues<MarkerChoice>())
            Assert.Equal(choice != MarkerChoice.Arrow, (look with { Marker = choice }).HidesSystemCursor);
    }

    [Fact]
    public void Being_left_out_of_pictures_is_off_at_first_and_remembered()
    {
        Assert.False(new UserSettings().HidesFromCapture);
        Assert.False(SettingsFile.FromJson("{}"u8).HidesFromCapture);
        Assert.True(SettingsFile.FromJson("{\"capture\": true}"u8).HidesFromCapture);
        Assert.True(SettingsFile.FromJson(SettingsFile.ToJson(new UserSettings { HidesFromCapture = true })).HidesFromCapture);
        Assert.False(SettingsFile.FromJson("{\"capture\": \"yes\"}"u8).HidesFromCapture);
    }
}

/// <summary>Asks Windows to keep the screen on, the way a video player does. Nothing appears.</summary>
internal sealed class PretendVideo : IDisposable
{
    private readonly Thread thread;
    private readonly ManualResetEventSlim started = new(), done = new();

    public PretendVideo()
    {
        // Windows forgets the wish together with the thread.
        thread = new Thread(() =>
        {
            SetThreadExecutionState(0x80000002);   // ES_CONTINUOUS | ES_DISPLAY_REQUIRED
            started.Set();
            done.Wait();
            SetThreadExecutionState(0x80000000);
        });
        thread.Start();
        started.Wait();
    }

    public void Dispose()
    {
        done.Set();
        thread.Join();
    }

    [System.Runtime.InteropServices.DllImport("kernel32.dll")]
    private static extern uint SetThreadExecutionState(uint flags);
}
