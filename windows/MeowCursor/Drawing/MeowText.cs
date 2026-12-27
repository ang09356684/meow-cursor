using System.Collections.Concurrent;
using System.Globalization;
using System.Numerics;
using System.Windows;
using System.Windows.Media;
using MeowCursor.Core.Text;

namespace MeowCursor.Drawing;

/// <summary>
/// The outline of "Meow!" in each language: height 1, the middle at the origin, y up. WPF does the lettering, because it
/// knows how to put Thai vowels in place and which font has which letters.
/// </summary>
internal static class MeowText
{
    private const double Size = 100, WidestAllowed = 2.6, Tolerance = 0.15;
    private static readonly ConcurrentDictionary<Language, IReadOnlyList<Vector2[]>> Known = new();

    public static IReadOnlyList<Vector2[]> For(Language language) => Known.GetOrAdd(language, Build);

    private static IReadOnlyList<Vector2[]> Build(Language language)
    {
        var text = new Texts(language)["meow"];
        var face = new Typeface(new FontFamily(FontsFor(language)), FontStyles.Normal, FontWeights.Heavy, FontStretches.Normal);
        var group = new GeometryGroup { FillRule = FillRule.Nonzero };
        double x = 0;
        // A full-width exclamation mark has a lot of empty space around it, so it moves closer.
        foreach (var part in SplitMark(text))
        {
            var line = new FormattedText(part, CultureInfo.GetCultureInfo(language.Code()), FlowDirection.LeftToRight, face, Size, Brushes.Black, 1);
            if (part == "！") x -= Size * SpaceBeforeMark(language);
            group.Children.Add(line.BuildGeometry(new Point(x, 0)));
            x += line.WidthIncludingTrailingWhitespace;
        }
        var flat = group.GetFlattenedPathGeometry(Tolerance, ToleranceType.Absolute);
        var bounds = flat.Bounds;
        // A long word gets smaller, or the bubble would be larger than the cat.
        var scale = Math.Min(1 / bounds.Height, WidestAllowed / bounds.Width);
        double cx = bounds.X + bounds.Width / 2, cy = bounds.Y + bounds.Height / 2;
        Vector2 Place(Point p) => new((float)((p.X - cx) * scale), (float)((cy - p.Y) * scale));
        return flat.Figures.Select(f => (Vector2[])[Place(f.StartPoint), .. f.Segments.SelectMany(Points).Select(Place)]).Where(f => f.Length > 2).ToList();
    }

    private static IEnumerable<string> SplitMark(string text) => text.EndsWith('！') ? [text[..^1], "！"] : [text];

    private static IEnumerable<Point> Points(PathSegment segment) => segment switch
    {
        PolyLineSegment many => many.Points,
        LineSegment one => [one.Point],
        _ => throw new InvalidOperationException($"A flat outline only has lines, not {segment.GetType().Name}."),
    };

    /// <summary>The fonts put the mark in different places: in the middle of its square, or at the left as in Simplified Chinese.</summary>
    private static double SpaceBeforeMark(Language language) => language switch
    {
        Language.SimplifiedChinese => 0,
        Language.Japanese => 0.12,
        _ => 0.27,
    };

    private static string FontsFor(Language language) => language switch
    {
        Language.Chinese => "Microsoft JhengHei UI, Microsoft JhengHei, Segoe UI",
        Language.SimplifiedChinese => "Microsoft YaHei UI, Microsoft YaHei, Segoe UI",
        Language.Japanese => "Yu Gothic UI, Meiryo UI, Segoe UI",
        Language.Korean => "Malgun Gothic, Segoe UI",
        Language.Thai => "Leelawadee UI, Segoe UI",
        _ => "Segoe UI Black, Segoe UI",
    };
}
