using System.Drawing;
using System.Windows;
using System.Windows.Threading;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Settings;
using MeowCursor.Core.Text;
using MeowCursor.Desktop;
using MeowCursor.Guard;
using MeowCursor.Panel;
using Microsoft.VisualBasic.FileIO;
using Microsoft.Win32;
using Forms = System.Windows.Forms;

namespace MeowCursor.Tray;

/// <summary>
/// Brings everything together: settings and cats, the desktop thread, the control panel and the icon in the notification
/// area. Port of App.swift and of the menu in ControlPanel.swift. User interface thread only.
/// </summary>
internal sealed class TrayApp : IDisposable
{
    private static readonly TimeSpan IconDelay = TimeSpan.FromMilliseconds(300);

    private readonly Application app;
    private readonly TestOptions options;
    private readonly SettingsStore store;
    private readonly CatLibrary library;
    private readonly DesktopLoop loop;
    private readonly IStartupEntry startup;
    private readonly Forms.NotifyIcon tray;
    private readonly DispatcherTimer iconTimer = new() { Interval = IconDelay };
    private Icon icon;
    private PanelWindow? window;
    private PanelContext? panel;
    private string drawnIcon = "";
    private LoopProblem told;

    public TrayApp(Application app, TestOptions options, string dataFolder)
    {
        this.app = app;
        this.options = options;
        store = new SettingsStore(Path.Combine(dataFolder, "settings.json"));
        startup = StartupFor(options);
        startup.Agree(store.Current.StartsWithWindows);
        CatLibrary.Trouble += Log.Write;
        library = new CatLibrary(Path.Combine(dataFolder, "cats"), Texts.Kind(CoatTemplates.FirstPick), Discard);

        icon = TrayIcons.Program(IconSide);
        tray = new Forms.NotifyIcon { Icon = icon, ContextMenuStrip = new Forms.ContextMenuStrip(), Visible = true };
        tray.ContextMenuStrip.Opening += (_, e) =>
        {
            FillMenu(tray.ContextMenuStrip);
            e.Cancel = false;   // it was empty until now, and Windows Forms would not open an empty menu
        };
        tray.MouseClick += (_, e) =>
        {
            if (e.Button == Forms.MouseButtons.Left) ShowPanel();
        };
        iconTimer.Tick += (_, _) => DrawIcon();

        loop = new DesktopLoop(Look, options);
        loop.SetPaused(store.Current.Paused);
        loop.StatusChanged += status => app.Dispatcher.BeginInvoke(() => Tell(status.Problem));
        loop.CloseRequested += () => app.Dispatcher.BeginInvoke(app.Shutdown);
        loop.Failed += _ => app.Dispatcher.BeginInvoke(Fail);
        store.Changed += Apply;
        library.Changed += Apply;
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        loop.Start();
        Apply();
        if (options.HangAfter is { } delay) HangLater(delay);
        if (library.Starter is not null || !store.Current.LaunchedOnce)
        {
            store.Update(s => s with { LaunchedOnce = true });
            // Nobody asked for a window when Windows opened the program.
            if (!options.AtSignIn) ShowPanel();
        }
    }

    private static IStartupEntry StartupFor(TestOptions options)
    {
        if (options.DataFolder is not null) return new PretendStartupEntry();
        // Only the copy people download has its own .NET next to it.
        var isInstalled = Directory.Exists(Path.Combine(AppContext.BaseDirectory, "runtime"));
        return new StartupEntry(Environment.ProcessPath!, Registry.CurrentUser, isInstalled);
    }

    private static int IconSide => Forms.SystemInformation.SmallIconSize.Width;

    private bool IsDark => options.Dark || SystemTheme.IsDark();
    private Texts Texts => new(SystemLanguage.Resolve(store.Current.Language));
    private Coat Cat => library.Find(store.Current.CatId) ?? library.Cats[0];

    private CatLook Look => new()
    {
        Coat = store.Current.Dressed(Cat),
        Scale = (float)store.Current.Scale,
        Marker = store.Current.Marker,
        Effects = store.Current.Effects,
        Rest = store.Current.Rest,
        HidesFromCapture = store.Current.HidesFromCapture,
        Language = Texts.Language,
    };

    /// <summary>Opens the control panel, or brings it to the front, and adds cats from files.</summary>
    public void Open(IReadOnlyList<string> files)
    {
        ShowPanel();
        if (files.Count > 0) _ = panel!.ImportAsync(files);
    }

    public void Dispose()
    {
        // The cursor of the user first, everything else can wait.
        if (!loop.Stop())
        {
            // The guard would notice within seconds; there is no reason to wait for it.
            Log.Write($"the desktop thread did not stop, cursor restored = {SystemCursor.Restore()}");
        }
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        CatLibrary.Trouble -= Log.Write;
        window?.Close();
        store.Flush();
        tray.Visible = false;
        tray.ContextMenuStrip?.Dispose();
        tray.Dispose();
        icon.Dispose();
    }

    /// <summary>Every change of settings or cats ends here.</summary>
    private void Apply()
    {
        loop.SetLook(Look);
        loop.SetPaused(store.Current.Paused);
        panel?.Refresh();
        var state = Texts.Format(store.Current.Paused ? "status.resting" : "status.working", Cat.Name);
        var tip = $"{Texts["app.name"]}\n{state}";
        tray.Text = tip.Length > 127 ? tip[..127] : tip;   // Windows does not take more
        // While a slider is dragged the face can wait.
        iconTimer.Stop();
        iconTimer.Start();
    }

    private void ShowPanel()
    {
        if (window is null)
        {
            panel = new PanelContext(library, store, IsDark, loop.Play, loop.SetAside, startup);
            window = new PanelWindow(panel);
            window.Closed += (_, _) =>
            {
                (window, panel) = (null, null);
                // The program runs all day and the panel is open for a minute: give its pictures back at once.
                app.Dispatcher.BeginInvoke(DispatcherPriority.ApplicationIdle, () => GC.Collect(GC.MaxGeneration, GCCollectionMode.Aggressive, blocking: true, compacting: true));
            };
            window.Show();
        }
        if (window.WindowState == WindowState.Minimized) window.WindowState = WindowState.Normal;
        window.Activate();
    }

    // ---- The notification area ----

    private void FillMenu(Forms.ContextMenuStrip menu)
    {
        var texts = Texts;
        menu.Items.Clear();
        foreach (var cat in library.Cats)
            menu.Items.Add(new Forms.ToolStripMenuItem(Escape(cat.Name), null, (_, _) => Pick(cat.Id)) { Checked = cat.Id == Cat.Id });
        menu.Items.Add(new Forms.ToolStripSeparator());
        var paused = store.Current.Paused;
        menu.Items.Add(Escape(paused ? texts.Format("menu.resume", Cat.Name) : texts["menu.pause"]), null, (_, _) => store.Update(s => s with { Paused = !paused }));
        menu.Items.Add(texts["menu.panel"], null, (_, _) => ShowPanel());
        menu.Items.Add(new Forms.ToolStripMenuItem(texts["startup"], null, (_, _) => SwitchStartup()) { Checked = startup.IsOn });
        var languages = new Forms.ToolStripMenuItem($"{texts["language"]} (Language)");   // can be found in any language
        void AddLanguage(string title, Language? language) =>
            languages.DropDownItems.Add(new Forms.ToolStripMenuItem(title, null, (_, _) => store.Update(s => s with { Language = language })) { Checked = store.Current.Language == language });
        AddLanguage(texts.Format("language.system", SystemLanguage.Current.OwnName()), null);
        languages.DropDownItems.Add(new Forms.ToolStripSeparator());
        foreach (var language in Languages.All) AddLanguage(language.OwnName(), language);
        menu.Items.Add(languages);
        menu.Items.Add(new Forms.ToolStripSeparator());
        menu.Items.Add(texts["menu.quit"], null, (_, _) => app.Shutdown());

        static string Escape(string text) => text.Replace("&", "&&");   // a single one would underline the next letter
    }

    private void SwitchStartup()
    {
        var on = !startup.IsOn;
        if (startup.TrySet(on)) store.Update(s => s with { StartsWithWindows = on });
        else tray.ShowBalloonTip(10_000, Texts["app.name"], Texts["startup.failed"], Forms.ToolTipIcon.Warning);
    }

    private void Pick(string id)
    {
        if (panel is not null) panel.PickCat(id);
        else store.Update(s => s with { CatId = id });
    }

    /// <summary>
    /// The icon is the face of the current cat. The desktop thread has this cat on the graphics card already, so drawing the
    /// small picture there takes almost no time. Without its help the face is drawn on another thread.
    /// </summary>
    private void DrawIcon()
    {
        iconTimer.Stop();
        var coat = store.Current.Dressed(Cat);
        var look = PanelArt.LookOf(coat);
        if (look == drawnIcon) return;
        drawnIcon = look;
        var side = IconSide;
        loop.DrawFace(coat, side).ContinueWith(face => TrayIcons.FromPixels(face.Result ?? TrayIcons.Face(coat, side), side), TaskScheduler.Default).ContinueWith(drawn => app.Dispatcher.BeginInvoke(() =>
        {
            if (drawn.Exception is { } error)
            {
                Log.Write("could not draw the icon", error.GetBaseException());
                return;
            }
            var old = icon;
            tray.Icon = icon = drawn.Result;
            old.Dispose();
        }), TaskScheduler.Default);
    }

    private void Tell(LoopProblem problem)
    {
        if (problem != told && problem != LoopProblem.None)
        {
            var key = problem switch
            {
                LoopProblem.HotkeyTaken => "win.hotkey",
                LoopProblem.GuardKeepsEnding => "win.guard",
                LoopProblem.CannotHide => "win.refused",
                _ => throw new ArgumentOutOfRangeException(nameof(problem)),
            };
            tray.ShowBalloonTip(10_000, Texts["app.name"], Texts[key], Forms.ToolTipIcon.Warning);
        }
        told = problem;
    }

    private void OnPreferenceChanged(object sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color) app.Dispatcher.BeginInvoke(() => panel?.SetDark(IsDark));
    }

    private void Fail()
    {
        MessageBox.Show(Texts["win.failed"], Texts["app.name"], MessageBoxButton.OK, MessageBoxImage.Error);
        app.Shutdown();
    }

    private void HangLater(TimeSpan delay)
    {
        var timer = new DispatcherTimer { Interval = delay };
        timer.Tick += (_, _) =>
        {
            loop.Hang();
            Thread.Sleep(Timeout.Infinite);   // a real hang usually takes the user interface down too
        };
        timer.Start();
    }

    /// <summary>To the recycle bin, so the user can get it back.</summary>
    private static void Discard(string path) => FileSystem.DeleteFile(path, UIOption.OnlyErrorDialogs, RecycleOption.SendToRecycleBin);
}
