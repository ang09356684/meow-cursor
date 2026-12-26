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

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    /// <summary>WPF only works on threads of this kind.</summary>
    private static void OnUiThread(Action test)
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
        var context = new PanelContext(library, store, dark: false, played.Add);
        store.Changed += context.Refresh;
        library.Changed += context.Refresh;
        return (context, library, store, played);
    }

    private static PanelView Lay(PanelContext context)
    {
        var view = new PanelView(context);
        view.Measure(PanelView.Usual);
        view.Arrange(new Rect(PanelView.Usual));
        view.UpdateLayout();
        return view;
    }

    private static IEnumerable<DependencyObject> All(DependencyObject root)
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
            context.Art.Dispose();
        }

        static void Check(PanelContext context, Language language, string page)
        {
            var view = Lay(context);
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
    public void Settings_are_saved_and_read_again() => OnUiThread(() =>
    {
        var store = new SettingsStore(Path.Combine(folder, "settings.json"));
        store.Update(s => s.WithScale(130));
        store.Flush();
        Assert.Equal(130, new SettingsStore(Path.Combine(folder, "settings.json")).Current.Scale);
        File.WriteAllText(Path.Combine(folder, "settings.json"), "broken");
        Assert.Equal(UserSettings.DefaultScale, new SettingsStore(Path.Combine(folder, "settings.json")).Current.Scale);
    });
}
