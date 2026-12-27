using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Core.Settings;
using MeowCursor.Core.Text;
using MeowCursor.Panel;

namespace MeowCursor.Tests;

/// <summary>Builds the real pages without showing a window. Nothing appears on the screen and no settings of the user are touched.</summary>
public sealed class PanelPageTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "MeowCursor.Tests", Guid.NewGuid().ToString("N"));
    private readonly PretendStartupEntry startup = new();

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    /// <summary>WPF only works on threads of this kind.</summary>
    internal static void OnUiThread(Action test)
    {
        System.Runtime.ExceptionServices.ExceptionDispatchInfo? failed = null;
        var thread = new Thread(() =>
        {
            try
            {
                test();
            }
            catch (Exception e)
            {
                failed = System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(e);
            }
            System.Windows.Threading.Dispatcher.CurrentDispatcher.InvokeShutdown();
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
        failed?.Throw();
    }

    private (PanelContext Context, CatLibrary Library, SettingsStore Store, List<Mode> Played) Open()
    {
        var library = new CatLibrary(folder: null, "三花貓", _ => { });
        var store = new SettingsStore(Path.Combine(folder, "settings.json"));
        store.Update(s => s with { Language = Language.Chinese });
        var played = new List<Mode>();
        var context = new PanelContext(library, store, dark: false, played.Add, _ => { }, startup);
        store.Changed += context.Refresh;
        library.Changed += context.Refresh;
        return (context, library, store, played);
    }

    internal static PanelView Lay(PanelContext context)
    {
        var view = new PanelView(context);
        view.Measure(PanelView.Usual);
        view.Arrange(new Rect(PanelView.Usual));
        view.UpdateLayout();
        return view;
    }

    internal static IEnumerable<DependencyObject> All(DependencyObject root)
    {
        for (var i = 0; i < VisualTreeHelper.GetChildrenCount(root); i++)
        {
            var child = VisualTreeHelper.GetChild(root, i);
            yield return child;
            foreach (var inner in All(child)) yield return inner;
        }
    }

    [Fact]
    public void Every_page_fits_in_every_language() => OnUiThread(() =>
    {
        foreach (var language in Languages.All)
        {
            var (context, _, _, _) = Open();
            context.Change(s => s with { Language = language });
            Check(context, language, "welcome");
            context.AddDraft();
            foreach (var page in Enum.GetValues<PanelPage>())
            {
                context.Open(page);
                Check(context, language, page.ToString());
            }
            context.PickSwatch("eye");
            Check(context, language, "eyes");
            context.PickSwatch("collar");
            Check(context, language, "without a collar");
            context.Change(s => s.Wear(context.Cat, CollarWear.Bell));
            Check(context, language, "collar");
            context.PickSwatch("bell");
            Check(context, language, "bell");
            context.StartPainting();
            Check(context, language, "painting");
            context.Art.Dispose();
        }

        static void Check(PanelContext context, Language language, string page)
        {
            var view = Lay(context);
            // At the usual size nobody should have to scroll.
            var scroll = All(view).OfType<ScrollViewer>().Single(s => s.VerticalScrollBarVisibility == ScrollBarVisibility.Auto);
            Assert.True(scroll.ScrollableHeight < 1, $"{language} {page}: {scroll.ScrollableHeight:0} too high");
            foreach (var text in All(view).OfType<TextBlock>().Where(t => t.IsVisible || t.ActualWidth > 0))
            {
                Assert.DoesNotContain("%@", text.Text);
                Assert.DoesNotMatch(@"^[a-z]+\.[a-zA-Z.]+$", text.Text);   // a key without a translation
                var right = text.TransformToAncestor(view).TransformBounds(new Rect(text.RenderSize)).Right;
                Assert.True(right <= PanelView.Usual.Width + 1, $"{language} {page}: \"{text.Text}\" ends at {right:0}");
            }
        }
    });

    [Fact]
    public void Making_changing_and_removing_a_cat() => OnUiThread(() =>
    {
        var (context, library, store, played) = Open();
        Assert.NotNull(context.Draft);   // the first start
        context.EditDraft(d => d with { Template = "orange", Name = "橘子" });
        Assert.Equal("orange", context.Shown.Id == "draft" ? context.Draft!.Template : "");
        context.AddDraft();
        Assert.Equal((1, "橘子", PanelPage.Actions), (library.Cats.Count, context.Cat.Name, context.Page));

        context.Play(Mode.PawL);
        Assert.Equal([Mode.PawL], played);
        context.Change(s => s with { Paused = true });
        context.Play(Mode.Purr);
        Assert.Single(played);           // paused: only the large cat plays

        context.StartDraft();
        context.EditDraft(d => d with { Template = "grey" });
        context.AddDraft();
        Assert.Equal((2, "灰貓", PanelPage.Coat), (library.Cats.Count, context.Cat.Name, context.Page));
        context.Change(s => s.Paint(context.Cat, "main", "#112233").Reshape(context.Cat, new Physique { Leg = 1.2f }));
        Assert.Equal("#112233", context.Shown.Colors["main"]);
        context.Rename("  小灰  ");
        Assert.Equal("小灰", context.Cat.Name);

        var gone = context.Cat.Id;
        context.Remove();
        Assert.Equal("橘子", context.Cat.Name);
        Assert.DoesNotContain(gone, store.Current.CoatEdits.Keys);
        Assert.Null(context.Notice);
    });

    [Fact]
    public void Painting_undoing_and_leaving() => OnUiThread(() =>
    {
        var (context, _, store, _) = Open();
        context.EditDraft(d => d with { Template = "white" });
        context.AddDraft();
        context.Open(PanelPage.Coat);
        CoatStroke Dab(string color, double at) =>
            new CoatStroke(color).With([new CoatDab(0, [new D2(at, 400), new D2(at + 60, 400), new D2(at + 60, 460), new D2(at, 460)])]);
        IReadOnlyList<CoatShape> Painted() => store.Current.PaintedOn(context.Cat);

        context.StartPainting();
        Assert.Equal("orange", context.Stage.Brush!.Color);   // white on white could not be seen
        context.PickSwatch("dark");
        Assert.Equal(("dark", "main"), (context.Stage.Brush!.Color, context.Swatch));
        context.Keep(Dab("dark", 300));
        context.Keep(Dab("orange", 500));
        Assert.Equal((2, 2), (Painted().Count, context.Stage.Past.Count));
        context.UndoPaint();
        Assert.Single(Painted());
        context.ClearPaint();
        Assert.Empty(Painted());
        context.UndoPaint();                                   // clearing can be taken back too
        Assert.Single(Painted());
        context.Keep(new CoatStroke("dark"));                  // next to the cat: nothing happens
        Assert.Single(Painted());

        context.EditBrush(b => b.WithKnob(1));
        context.Stage.See(PanelLook.Head);
        Assert.Equal(CoatBrush.Widest, context.Stage.Brush!.Size, 0.0001);
        Assert.True(context.Stage.IsCloseUp && context.Stage.Sample > 0);
        for (var i = 0; i < 120; i++) context.Stage.Step(1 / 60f);
        Assert.True(context.Stage.Span < 1.2f);

        context.Open(PanelPage.Shape);
        Assert.False(context.IsPainting);
        Assert.Single(Painted());                              // what was painted stays
        context.StartPainting();
        context.ResetCoat();
        Assert.Empty(store.Current.CoatEdits);
        context.StartDraft();
        Assert.False(context.IsPainting);
    });

    [Fact]
    public void The_two_eyes_are_picked_one_by_one() => OnUiThread(() =>
    {
        var (context, _, store, _) = Open();
        context.EditDraft(d => d with { Template = "white" });
        context.AddDraft();
        context.PickSwatch("eye");
        Assert.Equal(EyeSide.Both, context.Eyes);
        context.PickEyes(EyeSide.Right);
        context.Change(s => s.Paint(context.Cat, context.Eyes.SwatchId(), "#112233"));
        Assert.Equal(("#112233", context.Cat.Eye), (context.Dressed.EyeR, context.Dressed.Eye));
        var odd = context.Cat.Id;
        context.StartDraft();
        context.AddDraft();
        Assert.Equal(EyeSide.Both, context.Eyes);
        context.PickCat(odd);
        Assert.Equal(EyeSide.Left, context.Eyes);              // or the first click would make both the same
        Assert.NotEmpty(store.Current.CoatEdits);
    });

    [Fact]
    public void The_colour_of_a_collar_that_is_not_worn_cannot_be_reset() => OnUiThread(() =>
    {
        var (context, library, _, _) = Open();
        context.PickCat(library.Add(CoatTemplates.FirstPick with { Collar = "#5B8DD6" }, "豆花").Id);
        context.Open(PanelPage.Coat);
        context.PickSwatch("collar");
        bool CanReset() => All(Lay(context)).OfType<Button>().Single(b => System.Windows.Automation.AutomationProperties.GetName(b) == context.Texts["tone.reset"]).IsEnabled;

        Assert.False(CanReset());                              // still its own colour
        context.Change(s => s.Paint(context.Cat, "collar", "#7CC47F"));
        Assert.True(CanReset());
        context.Change(s => s.Wear(context.Cat, CollarWear.Off));
        Assert.False(CanReset());                              // nothing would be seen of it
        context.Change(s => s.Wear(context.Cat, CollarWear.Band));
        Assert.True(CanReset());
    });

    [Fact]
    public void Importing_good_and_bad_files() => OnUiThread(() =>
    {
        var (context, library, _, _) = Open();
        Directory.CreateDirectory(folder);
        string good = Path.Combine(folder, "好.meowcat"), bad = Path.Combine(folder, "壞.meowcat");
        File.WriteAllBytes(good, CatFile.Write(CoatTemplates.All[1] with { Name = "墨墨" }));
        File.WriteAllText(bad, "not a cat");
        context.ImportAsync([bad, good]).GetAwaiter().GetResult();
        Assert.Equal((1, "墨墨"), (library.Cats.Count, context.Cat.Name));   // took the place of the first cat
        Assert.Contains("壞.meowcat", context.Notice);
        Assert.Null(context.Draft);
        Lay(context);
        context.CloseNotice();

        var copy = Path.Combine(folder, "copy.meowcat");
        context.Change(s => s.Paint(context.Cat, "eye", "#00FF00"));
        context.Export(copy);
        Assert.Equal("#00FF00", CatFile.Load(copy).Eye);
        context.Export(Path.Combine(folder, "no such folder", "x.meowcat"));
        Assert.Contains("沒有匯出成功", context.Notice);
    });

    [Fact]
    public void The_start_with_Windows_can_be_switched_in_the_panel() => OnUiThread(() =>
    {
        var (context, _, store, _) = Open();
        Assert.True(store.Current.StartsWithWindows);          // wanted from the start
        context.StartsWithWindows = false;
        Assert.False(startup.IsOn || store.Current.StartsWithWindows || context.StartsWithWindows);
        context.StartsWithWindows = true;
        Assert.True(startup.IsOn && store.Current.StartsWithWindows);
    });

    [Fact]
    public void Settings_are_saved_and_read_again() => OnUiThread(() =>
    {
        var store = new SettingsStore(Path.Combine(folder, "settings.json"));
        store.Update(s => s.WithScale(130));
        store.Flush();
        Assert.Equal(130, new SettingsStore(Path.Combine(folder, "settings.json")).Current.Scale);
    });

    [Fact]
    public void Settings_that_cannot_be_used_are_never_thrown_away() => OnUiThread(() =>
    {
        Directory.CreateDirectory(folder);
        var path = Path.Combine(folder, "settings.json");
        File.WriteAllText(path, "broken, but maybe somebody can repair it");
        var store = new SettingsStore(path);
        Assert.Equal(UserSettings.DefaultScale, store.Current.Scale);
        store.Update(s => s.WithScale(130));
        store.Flush();
        Assert.Equal("broken, but maybe somebody can repair it", File.ReadAllText(path + ".damaged"));
        Assert.Equal(130, new SettingsStore(path).Current.Scale);

        // Another program holds the file for a long time.
        var before = File.ReadAllBytes(path);
        using (File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None))
        {
            store = new SettingsStore(path);
        }
        store.Update(s => s.WithScale(60));
        store.Flush();
        Assert.Equal(before, File.ReadAllBytes(path));

        // And for a short time only.
        var held = File.Open(path, FileMode.Open, FileAccess.Read, FileShare.None);
        // A thread of its own: on a busy computer a timer may come much too late.
        var release = new Thread(() =>
        {
            Thread.Sleep(250);
            held.Dispose();
        });
        release.Start();
        Assert.Equal(130, new SettingsStore(path).Current.Scale);
        release.Join();
    });

    [Fact]
    public void A_stroke_that_would_not_fit_into_a_file_is_refused() => OnUiThread(() =>
    {
        var (context, _, store, _) = Open();
        context.AddDraft();
        context.Open(PanelPage.Coat);
        context.StartPainting();
        var many = Enumerable.Range(0, 320).Select(i => new CoatDab(0, [new D2(i % 32 * 30, i / 32 * 60), new D2(i % 32 * 30 + 12, i / 32 * 60), new D2(i % 32 * 30 + 12, i / 32 * 60 + 12)])).ToList();
        context.Keep(new CoatStroke("dark").With(many));
        Assert.Empty(store.Current.PaintedOn(context.Cat));
        Assert.NotNull(context.Notice);
    });
}
