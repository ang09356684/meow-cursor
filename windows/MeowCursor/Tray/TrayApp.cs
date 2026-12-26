using System.Drawing;
using MeowCursor.Desktop;
using MeowCursor.Guard;

namespace MeowCursor.Tray;

/// <summary>
/// The icon in the notification area. The texts move to locales/ together with the control panel in step 5.
/// </summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly DesktopLoop loop = new();
    private readonly SynchronizationContext ui = new WindowsFormsSynchronizationContext();
    private readonly Icon icon = Sprite.TrayIcon(SystemInformation.SmallIconSize.Width);
    private readonly NotifyIcon tray;
    private readonly TestWindow tests;
    private LoopProblem told;

    public TrayApp(TimeSpan? hangAfter)
    {
        tests = new TestWindow(loop, icon);
        var pause = new ToolStripMenuItem("暫停") { CheckOnClick = true };
        pause.CheckedChanged += (_, _) => loop.SetPaused(pause.Checked);
        var menu = new ContextMenuStrip();
        menu.Items.Add("打開測試視窗", null, (_, _) => OpenTests());
        menu.Items.Add(pause);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add("結束", null, (_, _) => ExitThread());
        tray = new NotifyIcon { Icon = icon, Text = "Meow Cursor", ContextMenuStrip = menu, Visible = true };
        tray.DoubleClick += (_, _) => OpenTests();

        loop.StatusChanged += status => ui.Post(_ => Update(status), null);
        loop.CloseRequested += () => ui.Post(_ => ExitThread(), null);
        loop.Failed += error => ui.Post(_ => Fail(error), null);
        loop.Start();
        if (hangAfter is { } delay) HangLater(delay);
        else OpenTests();
    }

    protected override void ExitThreadCore()
    {
        tray.Visible = false;
        if (!loop.Stop())
        {
            // The guard would notice within seconds; there is no reason to wait for it.
            Log.Write($"the desktop thread did not stop, cursor restored = {SystemCursor.Restore()}");
        }
        base.ExitThreadCore();
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            tests.Dispose();
            tray.ContextMenuStrip?.Dispose();
            tray.Dispose();
            icon.Dispose();
        }
        base.Dispose(disposing);
    }

    private void OpenTests()
    {
        tests.Show();
        tests.Activate();
    }

    private void HangLater(TimeSpan delay)
    {
        var timer = new System.Windows.Forms.Timer { Interval = Math.Max(1, (int)delay.TotalMilliseconds) };
        timer.Tick += (_, _) => tests.HangNow();
        timer.Start();
    }

    private void Update(LoopStatus status)
    {
        tests.Update(status);
        if (status.Problem != LoopProblem.None && status.Problem != told)
            tray.ShowBalloonTip(8000, "Meow Cursor", StatusText.For(status, null), ToolTipIcon.Warning);
        told = status.Problem;
    }

    private void Fail(Exception error)
    {
        MessageBox.Show($"貓的畫面出了問題，程式會結束，系統游標已經還原。\n\n{error.GetType().Name}：{error.Message}", "Meow Cursor", MessageBoxButtons.OK, MessageBoxIcon.Error);
        ExitThread();
    }
}
