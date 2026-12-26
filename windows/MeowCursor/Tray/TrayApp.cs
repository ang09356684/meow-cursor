using System.Windows.Forms;
using System.Drawing;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Text;
using MeowCursor.Desktop;
using MeowCursor.Guard;

namespace MeowCursor.Tray;

/// <summary>The icon in the notification area, and the life of the program.</summary>
internal sealed class TrayApp : ApplicationContext
{
    private readonly DesktopLoop loop;
    private readonly SynchronizationContext ui = new WindowsFormsSynchronizationContext();
    private readonly Texts texts = new(Languages.Match([System.Globalization.CultureInfo.CurrentUICulture.Name]));
    private readonly NotifyIcon tray;
    private Icon icon;
    private LoopProblem told;

    public TrayApp(TestOptions options)
    {
        var coat = CoatTemplates.FirstPick;
        icon = TrayIcons.Program(SystemInformation.SmallIconSize.Width);
        loop = new DesktopLoop(new CatLook { Coat = coat, Language = texts.Language }, options);
        var pause = new ToolStripMenuItem(texts["menu.pause"]) { CheckOnClick = true };
        pause.CheckedChanged += (_, _) => loop.SetPaused(pause.Checked);
        var menu = new ContextMenuStrip();
        menu.Items.Add(pause);
        menu.Items.Add(new ToolStripSeparator());
        menu.Items.Add(texts["menu.quit"], null, (_, _) => ExitThread());
        tray = new NotifyIcon { Icon = icon, Text = texts["app.name"], ContextMenuStrip = menu, Visible = true };

        loop.StatusChanged += status => ui.Post(_ => Tell(status.Problem), null);
        loop.CloseRequested += () => ui.Post(_ => ExitThread(), null);
        loop.Failed += _ => ui.Post(_ => Fail(), null);
        loop.Start();
        DrawFace(coat);
        if (options.HangAfter is { } delay) HangLater(delay);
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
            tray.ContextMenuStrip?.Dispose();
            tray.Dispose();
            icon.Dispose();
        }
        base.Dispose(disposing);
    }

    /// <summary>The icon shows the face of the current cat. Drawing it must not delay the cat on the desktop.</summary>
    private void DrawFace(Coat coat)
    {
        var side = SystemInformation.SmallIconSize.Width;
        Task.Run(() => TrayIcons.Face(coat, side)).ContinueWith(drawn => ui.Post(_ =>
        {
            if (drawn.Exception is { } error)
            {
                Log.Write("could not draw the icon", error.GetBaseException());
                return;
            }
            var old = icon;
            tray.Icon = icon = drawn.Result;
            old.Dispose();
        }, null), TaskScheduler.Default);
    }

    private void HangLater(TimeSpan delay)
    {
        var timer = new System.Windows.Forms.Timer { Interval = Math.Max(1, (int)delay.TotalMilliseconds) };
        timer.Tick += (_, _) =>
        {
            loop.Hang();
            Thread.Sleep(Timeout.Infinite);   // a real hang usually takes the user interface down too
        };
        timer.Start();
    }

    private void Tell(LoopProblem problem)
    {
        if (problem != told && problem != LoopProblem.None) tray.ShowBalloonTip(10_000, texts["app.name"], texts[KeyOf(problem)], ToolTipIcon.Warning);
        told = problem;
    }

    private static string KeyOf(LoopProblem problem) => problem switch
    {
        LoopProblem.HotkeyTaken => "win.hotkey",
        LoopProblem.GuardKeepsEnding => "win.guard",
        LoopProblem.CannotHide => "win.refused",
        _ => throw new ArgumentOutOfRangeException(nameof(problem)),
    };

    private void Fail()
    {
        MessageBox.Show(texts["win.failed"], texts["app.name"], MessageBoxButtons.OK, MessageBoxIcon.Error);
        ExitThread();
    }
}
