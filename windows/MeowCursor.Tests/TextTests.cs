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
    [InlineData("zh-CN", "Chinese")]
    [InlineData("zh-Hant-TW", "Chinese")]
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

    [GeneratedRegex(@"\bMac\b|Finder|Dock\b|menu bar|barra de menús|選單列|メニューバー|메뉴 막대|แถบเมนู|垃圾桶|the Trash")]
    private static partial Regex MacWords();
}
