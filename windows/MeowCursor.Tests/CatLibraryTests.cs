using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Settings;
using MeowCursor.Core.Text;

namespace MeowCursor.Tests;

public sealed class CatLibraryTests : IDisposable
{
    private readonly string folder = Path.Combine(Path.GetTempPath(), "MeowCursor.Tests", Guid.NewGuid().ToString("N"));
    private readonly List<string> discarded = [];

    public void Dispose()
    {
        if (Directory.Exists(folder)) Directory.Delete(folder, recursive: true);
    }

    private CatLibrary Open() => new(folder, "三花貓", path =>
    {
        discarded.Add(path);
        File.Delete(path);
    });

    private static Coat Template(string id) => CoatTemplates.All.First(c => c.Id == id);

    [Fact]
    public void The_first_start_has_one_cat_and_the_first_own_one_replaces_it()
    {
        var library = Open();
        var starter = Assert.Single(library.Cats);
        Assert.Equal(library.Starter, starter.Id);
        Assert.Equal("三花貓", starter.Name);

        var own = library.Adopt(Template("black"), " 墨墨 ");
        Assert.Equal(starter.Id, own.Id);
        Assert.Null(library.Starter);
        var again = Open();
        Assert.Null(again.Starter);
        Assert.Equal("墨墨", Assert.Single(again.Cats).Name);
    }

    [Fact]
    public void A_start_after_doing_nothing_does_not_ask_again()
    {
        Open();
        Assert.Null(Open().Starter);
    }

    [Fact]
    public void Adds_renames_removes_and_keeps_the_order()
    {
        var library = Open();
        library.EndWelcome();
        var second = library.Add(Template("orange"), "");
        var third = library.Add(Template("black"), "小黑");
        Assert.Equal("橘貓", second.Name);
        library.Rename(third.Id, "黑黑");
        library.Rename(second.Id, "   ");   // nothing left of the name: the old one stays
        Assert.Equal(["三花貓", "橘貓", "黑黑"], Open().Cats.Select(c => c.Name));

        library.Remove(second.Id);
        Assert.Single(discarded);
        library.Remove(third.Id);
        Assert.False(library.CanRemove(library.Cats[0].Id));
        library.Remove(library.Cats[0].Id);
        Assert.Single(library.Cats);
        Assert.Single(Open().Cats);
    }

    [Fact]
    public void The_same_cat_is_not_added_twice()
    {
        var library = Open();
        var file = CatFile.Write(Template("cow") with { Name = "牛奶" });
        var came = library.Bring(CatFile.Read(file, "x"));
        Assert.Single(library.Cats);   // took the place of the starter
        Assert.Equal(came.Id, library.Bring(CatFile.Read(file, "x")).Id);
        Assert.Single(library.Cats);
        library.Bring(CatFile.Read(CatFile.Write(Template("grey")), "x"));
        Assert.Equal(2, library.Cats.Count);
    }

    [Fact]
    public void A_broken_or_foreign_file_does_not_disturb_the_others()
    {
        Open();
        File.WriteAllText(Path.Combine(folder, "broken.json"), "{");
        File.WriteAllText(Path.Combine(folder, "evil.json"), File.ReadAllText(Directory.GetFiles(folder, "my-*.json")[0]).Replace("\"id\": \"my-", "\"id\": \"../my-"));
        Assert.Single(Open().Cats);
    }

    [Fact]
    public void A_failed_save_changes_nothing()
    {
        var library = Open();
        library.EndWelcome();
        Directory.Delete(folder, recursive: true);
        File.WriteAllText(folder, "a file where the folder should be");
        try
        {
            Assert.ThrowsAny<IOException>(() => library.Add(Template("grey"), "灰灰"));
            Assert.Single(library.Cats);
        }
        finally
        {
            File.Delete(folder);
        }
    }
}

public class UserSettingsTests
{
    private static readonly Coat Calico = CoatTemplates.FirstPick with { Id = "my-1" };

    [Fact]
    public void Everything_survives_being_saved()
    {
        var settings = new UserSettings { CatId = "my-1", Marker = MarkerChoice.Paw, Effects = false, Rest = false, Paused = true, Language = Language.Japanese, PanelSize = (1200, 800), LaunchedOnce = true }
            .WithScale(120).Paint(Calico, "orange", "#123456").Flip(Calico, "左臉橘斑").Reshape(Calico, new Physique { Girth = 1.4f });
        var again = SettingsFile.FromJson(SettingsFile.ToJson(settings));
        Assert.Equal(SettingsFile.ToJson(settings), SettingsFile.ToJson(again));
        var dressed = again.Dressed(Calico);
        Assert.Equal("#123456", dressed.Colors["orange"]);
        Assert.Contains("左臉橘斑", dressed.Hidden!);
        Assert.Equal(1.4f, dressed.Physique!.Girth);
        Assert.Equal((120, Language.Japanese, (1200, 800)), (again.Scale, again.Language, again.PanelSize!.Value));
    }

    [Fact]
    public void One_broken_value_does_not_take_the_others_with_it()
    {
        var read = SettingsFile.FromJson("""{"catID":"a","scale":"big","marker":"rainbow","effects":0,"rest":false,"language":"xx","physiques":{"a":{"head":99},"b":7},"panelSize":[1],"coatEdits":[]}"""u8);
        Assert.Equal(MarkerChoice.Arrow, SettingsFile.FromJson(SettingsFile.ToJson(new UserSettings { Marker = MarkerChoice.Arrow })).Marker);
        Assert.Equal(MarkerChoice.Arrow, SettingsFile.FromJson("{\"marker\": \"arrow\"}"u8).Marker);   // as the Mac version writes it
        Assert.Equal(("a", UserSettings.DefaultScale, MarkerChoice.Laser, true, false), (read.CatId, read.Scale, read.Marker, read.Effects, read.Rest));
        Assert.Null(read.Language);
        Assert.Null(read.PanelSize);
        Assert.Equal(1.3f, Assert.Single(read.Physiques).Value.Head);   // pulled back into the range
        Assert.Equal(1000 / 1000.0 * UserSettings.MostScale, SettingsFile.FromJson("""{"scale":100000}"""u8).Scale);
        Assert.Equal(SettingsFile.ToJson(new UserSettings()), SettingsFile.ToJson(SettingsFile.FromJson("not json"u8)));
    }

    [Fact]
    public void Changes_that_change_nothing_leave_no_trace()
    {
        var s = new UserSettings().Paint(Calico, "main", "#4A4041".ToLowerInvariant()).Reshape(Calico, new Physique { Head = 1.001f });
        Assert.Empty(s.CoatEdits);
        Assert.Empty(s.Physiques);
        s = s.Flip(Calico, "左臉橘斑");
        Assert.Single(s.CoatEdits);
        Assert.Empty(s.Flip(Calico, "左臉橘斑").CoatEdits);
        s = s.Paint(Calico, "eye", "#000000").Paint(Calico, "eye", null);
        Assert.Empty(s.CoatEdits["my-1"].Colors);
        Assert.Empty(s.ResetCoat(Calico).CoatEdits);
        Assert.Empty(s.Reshape(Calico, new Physique { Leg = 0.8f }).Forget("my-1").Physiques);
    }
}
