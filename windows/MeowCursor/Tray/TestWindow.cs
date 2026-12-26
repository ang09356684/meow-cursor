using System.Diagnostics;
using System.Drawing;
using MeowCursor.Desktop;
using MeowCursor.Guard;

namespace MeowCursor.Tray;

/// <summary>Step 1 only: large buttons for the tests in docs/09_mac_windows.md, section 5, and a line that shows what is going on.</summary>
internal sealed class TestWindow : Form
{
    private const double TrialSeconds = 10;
    private const string HowToRescue = "游標沒有回來時：\n1. 按 Ctrl+Alt+Shift+M，會結束程式並還原游標。\n2. 沒有用的話，按 Ctrl+Alt+Del，用鍵盤登出再登入。";

    private readonly DesktopLoop loop;
    private readonly Label state = new() { AutoSize = true, Margin = new Padding(4, 4, 4, 12) };
    private readonly Button trial, always, show, hang;
    private readonly System.Windows.Forms.Timer ticker = new() { Interval = 200 };
    private readonly Stopwatch sinceTrial = new();
    private LoopStatus status;

    public TestWindow(DesktopLoop loop, Icon icon)
    {
        this.loop = loop;
        Font = new Font("Microsoft JhengHei UI", 11);
        state.Font = new Font(Font.FontFamily, 15, FontStyle.Bold);
        trial = MakeButton($"藏起系統游標 {TrialSeconds:0} 秒", StartTrial);
        always = MakeButton("一直藏著系統游標", HideAlways);
        show = MakeButton("顯示系統游標", ShowCursorAgain);
        hang = MakeButton("讓程式卡住（約 6 秒後看守程式會結束它）", HangNow);
        ticker.Tick += (_, _) => ShowState();

        Text = "Meow Cursor 測試";
        Icon = icon;
        AutoScaleMode = AutoScaleMode.Dpi;
        FormBorderStyle = FormBorderStyle.FixedSingle;
        MaximizeBox = false;
        StartPosition = FormStartPosition.CenterScreen;
        AutoSize = true;
        AutoSizeMode = AutoSizeMode.GrowAndShrink;
        Padding = new Padding(16);
        Controls.Add(MakeLayout());
        ShowState();
    }

    public void Update(LoopStatus next)
    {
        status = next;
        ShowState();
    }

    /// <summary>Stops both threads, the way a real hang usually does.</summary>
    public void HangNow()
    {
        loop.Hang();
        Thread.Sleep(Timeout.Infinite);
    }

    /// <summary>Closing only puts the window away; the program is ended from the notification area.</summary>
    protected override void OnFormClosing(FormClosingEventArgs e)
    {
        if (e.CloseReason == CloseReason.UserClosing)
        {
            e.Cancel = true;
            Hide();
        }
        base.OnFormClosing(e);
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing) ticker.Dispose();
        base.Dispose(disposing);
    }

    private double? SecondsLeft =>
        sinceTrial.IsRunning && sinceTrial.Elapsed.TotalSeconds < TrialSeconds ? TrialSeconds - sinceTrial.Elapsed.TotalSeconds : null;

    private void StartTrial()
    {
        Log.Write("asked for a trial");
        loop.StartTrial(TrialSeconds);
        sinceTrial.Restart();
        ticker.Start();
        ShowState();
    }

    private void HideAlways()
    {
        Log.Write("asked to keep the cursor hidden");
        sinceTrial.Reset();
        loop.HideAlways();
    }

    private void ShowCursorAgain()
    {
        Log.Write("asked for the cursor");
        sinceTrial.Reset();
        loop.ShowCursor();
    }

    private void ShowState()
    {
        if (SecondsLeft is null) ticker.Stop();
        var usable = status is { GuardReady: true, Problem: LoopProblem.None };
        state.Text = StatusText.For(status, SecondsLeft);
        state.ForeColor = status.CursorHidden ? Color.FromArgb(0xC6, 0x28, 0x28) : Color.FromArgb(0x33, 0x29, 0x2A);
        trial.Enabled = usable && SecondsLeft is null && !status.CursorHidden;
        always.Enabled = usable && (!status.CursorHidden || SecondsLeft is not null);
        show.Enabled = status.CursorHidden;
        hang.Enabled = usable;
    }

    private Control MakeLayout()
    {
        var layout = new FlowLayoutPanel { FlowDirection = FlowDirection.TopDown, WrapContents = false, AutoSize = true, AutoSizeMode = AutoSizeMode.GrowAndShrink };
        layout.Controls.AddRange([state, trial, always, show, hang, new Label { Text = HowToRescue, AutoSize = true, Margin = new Padding(4, 14, 4, 4) }]);
        return layout;
    }

    private static Button MakeButton(string text, Action onClick)
    {
        var button = new Button { Text = text, AutoSize = true, MinimumSize = new Size(420, 44), TextAlign = ContentAlignment.MiddleLeft, Padding = new Padding(10, 0, 10, 0) };
        button.Click += (_, _) => onClick();
        return button;
    }
}
