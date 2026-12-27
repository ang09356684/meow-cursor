using System.Text.RegularExpressions;
using MeowCursor.Core.Text;

namespace MeowCursor.Tests;

public partial class TextTests
{
    [Fact]
    public void Every_language_has_the_same_keys_and_arguments()
    {
        var chinese = Texts.Table(Language.Chinese);
        Assert.True(chinese.Count > 230);
        foreach (var language in Languages.All)
        {
            var table = Texts.Table(language);
            Assert.Equal(chinese.Keys.Order(), table.Keys.Order());
            foreach (var (key, text) in chinese)
            {
                Assert.False(string.IsNullOrWhiteSpace(table[key]), $"{language} {key}");
                Assert.True(Argument().Count(text) == Argument().Count(table[key]), $"{language} {key}");
            }
        }
    }

    [Fact]
    public void Simplified_Chinese_uses_no_traditional_characters()
    {
        // One character of each pair that the program uses a lot and that is written differently in the two.
        const string traditional = "貓滾輪鍵開關動選單檔設體邊顏圖畫後會個這點應該還沒對時間機標";
        foreach (var (key, text) in Texts.Table(Language.SimplifiedChinese).Where(e => !e.Key.StartsWith("marking.", StringComparison.Ordinal)))
            Assert.True(text.IndexOfAny(traditional.ToCharArray()) < 0, $"{key}: {text}");
        Assert.Equal("简体中文", Language.SimplifiedChinese.OwnName());
        Assert.Equal(Language.SimplifiedChinese, Languages.FromCode("zh-Hans"));
    }

    [Fact]
    public void Nothing_mentions_a_Mac()
    {
        foreach (var language in Languages.All)
            Assert.All(Texts.Table(language), entry => Assert.DoesNotMatch(MacWords(), entry.Value));
    }

    [Fact]
    public void Fills_arguments_in_any_order()
    {
        var texts = new Texts(Language.English);
        Assert.Equal("Meow, sleeping", new Texts(Language.Chinese).Format("pair", "Meow", "sleeping").Replace("，", ", "));
        Assert.Contains("Momo", texts.Format("cat.pick", "Momo"));
        Assert.Equal("no.such.key", texts["no.such.key"]);
        Assert.Equal("自己取的", texts.Marking("自己取的"));
    }

    [Theory]
    [InlineData("zh-TW", "Chinese")]
    [InlineData("zh-HK", "Chinese")]
    [InlineData("zh-MO", "Chinese")]
    [InlineData("zh-Hant-TW", "Chinese")]
    [InlineData("zh-CN", "SimplifiedChinese")]
    [InlineData("zh-SG", "SimplifiedChinese")]
    [InlineData("zh-Hans-HK", "SimplifiedChinese")]
    [InlineData("zh", "SimplifiedChinese")]
    [InlineData("fr-FR,zh-CN", "SimplifiedChinese")]
    [InlineData("ja-JP", "Japanese")]
    [InlineData("fr-FR", "English")]
    [InlineData("fr-FR,ko-KR", "Korean")]
    public void Picks_the_first_language_it_knows(string preferred, string expected) =>
        Assert.Equal(expected, Languages.Match(preferred.Split(',')).ToString());

    [Fact]
    public void Reads_comments_escapes_and_refuses_broken_files()
    {
        var table = StringsFile.Parse("/* note \"x\" = */ \"a\" = \"one \\\"two\\\"\\n\"; // more\n\"b\"=\"3\";");
        Assert.Equal("one \"two\"\n", table["a"]);
        Assert.Equal("3", table["b"]);
        Assert.Throws<FormatException>(() => StringsFile.Parse("\"a\" = \"never closed"));
        Assert.Throws<FormatException>(() => StringsFile.Parse("\"a\" \"b\";"));
    }

    [GeneratedRegex(@"%(\d\$)?@")]
    private static partial Regex Argument();

    [GeneratedRegex(@"\bMac\b|Finder|Dock\b|menu bar|barra de menús|選單列|メニューバー|메뉴 막대|แถบเมนู|垃圾桶|菜单栏|废纸篓|系统设置|the Trash")]
    private static partial Regex MacWords();
}
