using System.Globalization;
using System.Windows;
using System.Windows.Media;
using MeowCursor.Core.Text;

namespace MeowCursor.Panel.Craft;

/// <summary>
/// The letters of the control panel. Headings look written by hand where Windows has such a font for the language;
/// everything else uses the usual font. There are only four sizes: 22, 16, 14 and 12.
/// </summary>
internal sealed class Lettering(Language language)
{
    /// <summary>Fonts for symbols such as play and pause: Windows 11, then Windows 10.</summary>
    public static readonly FontFamily Symbols = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    public const string Play = "\uE768", Pause = "\uE769", Plus = "\uE710", Minus = "\uE738", Shrink = "\uE73F", Globe = "\uE774", Back = "\uE76B", Forward = "\uE76C", Import = "\uE8B5", Warning = "\uE7BA", Taskbar = "\uE90E", Undo = "\uE7A7", Power = "\uE7E8";

    /// <summary>The names of the cats can be in any language, so the fonts of all languages follow.</summary>
    public FontFamily Hand { get; } = new(language switch
    {
        Language.Japanese => "UD Digi Kyokasho N-B, Yu Gothic UI, Segoe Print, Microsoft JhengHei UI, Malgun Gothic, Leelawadee UI",
        Language.English or Language.Spanish => "Segoe Print, Microsoft JhengHei UI, Yu Gothic UI, Malgun Gothic, Leelawadee UI",
        Language.Korean => "Malgun Gothic, Segoe Print, Microsoft JhengHei UI, Yu Gothic UI, Leelawadee UI",
        Language.Thai => "Leelawadee UI, Segoe Print, Microsoft JhengHei UI, Yu Gothic UI, Malgun Gothic",
        Language.SimplifiedChinese => "Microsoft YaHei UI, Segoe Print, Microsoft JhengHei UI, Yu Gothic UI, Malgun Gothic, Leelawadee UI",
        _ => "Microsoft JhengHei UI, Segoe Print, Yu Gothic UI, Malgun Gothic, Leelawadee UI",
    });

    public FontFamily Text { get; } = new(language switch
    {
        Language.Japanese => "Segoe UI, Yu Gothic UI, Microsoft JhengHei UI, Malgun Gothic, Leelawadee UI",
        Language.Chinese => "Segoe UI, Microsoft JhengHei UI, Yu Gothic UI, Malgun Gothic, Leelawadee UI",
        Language.SimplifiedChinese => "Segoe UI, Microsoft YaHei UI, Microsoft JhengHei UI, Yu Gothic UI, Malgun Gothic, Leelawadee UI",
        Language.Korean => "Segoe UI, Malgun Gothic, Microsoft JhengHei UI, Yu Gothic UI, Leelawadee UI",
        Language.Thai => "Segoe UI, Leelawadee UI, Microsoft JhengHei UI, Yu Gothic UI, Malgun Gothic",
        _ => "Segoe UI, Microsoft JhengHei UI, Yu Gothic UI, Malgun Gothic, Leelawadee UI",
    });

    public double WidthOf(string text, double size, bool hand) => new FormattedText(text, CultureInfo.CurrentUICulture, FlowDirection.LeftToRight,
        new Typeface(hand ? Hand : Text, FontStyles.Normal, hand ? FontWeights.Bold : FontWeights.SemiBold, FontStretches.Normal), size, Brushes.Black, 1).WidthIncludingTrailingWhitespace;

    /// <summary>The width of a column of names: as wide as the longest one in this language, within limits.</summary>
    public double Room(IEnumerable<string> texts, double size, bool hand, double least, double most, double gap = 4) =>
        Math.Clamp(texts.Max(t => WidthOf(t, size, hand)) + gap, least, most);
}
