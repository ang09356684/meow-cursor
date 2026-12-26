using System.Numerics;
using MeowCursor.Core.Motion;

namespace MeowCursor.Core.Coats;

/// <summary>One stroke of the brush while the mouse button is down: one joined area for each body part. Never changes.</summary>
public sealed record CoatStroke(string Color)
{
    public IReadOnlyDictionary<int, CoatArea> Areas { get; init; } = new Dictionary<int, CoatArea>();

    public bool IsEmpty => Areas.Count == 0;

    /// <summary>What the large cat shows before the button is up.</summary>
    public IReadOnlyList<CoatShape> Shapes() => Areas.OrderBy(a => a.Key).SelectMany(a => CoatBrush.ToShapes(a.Value, a.Key, Color)).ToList();

    public CoatStroke With(IReadOnlyList<CoatDab> dabs)
    {
        if (dabs.Count == 0) return this;
        var areas = Areas.ToDictionary();
        foreach (var group in dabs.GroupBy(d => d.Part))
        {
            var more = CoatArea.Of(group.Select(d => d.Ring));
            areas[group.Key] = areas.TryGetValue(group.Key, out var known) ? known.Join(more) : more;
        }
        return this with { Areas = areas };
    }

    /// <summary>Paints from one point of the picture to another. Without a start it is a single dab.</summary>
    public CoatStroke Drag(CoatSkin skin, Vector2? from, Vector2 to, float radius)
    {
        const int most = 400;
        const float gap = 0.25f;   // of the radius, so the edge is smooth
        var start = from ?? to;
        var steps = from is null ? 1 : Math.Clamp((int)MathF.Ceiling((to - start).Length() / (radius * gap)), 1, most);
        return With(Enumerable.Range(1, steps).SelectMany(i => skin.Hit(start + (to - start) * (i / (float)steps)) is { } at ? skin.Dab(at, radius) : []).ToList());
    }
}

/// <summary>
/// Markings painted with the brush. They are kept as closed outlines like all others, so they can be exported, and the Mac
/// version reads them too. Port of CoatPaint.swift.
/// </summary>
public static class CoatBrush
{
    /// <summary>The radius in units; 1 is about the height of the standing cat.</summary>
    public const float Finest = 0.006f, Widest = 0.12f, Usual = 0.03f;

    /// <summary>The fur colours the brush can have.</summary>
    public static IReadOnlyList<string> Colors { get; } = ["base", "main", "orange", "dark", "light", "smudge"];

    /// <summary>Colours a cat does not have from the start. They are added when they are used.</summary>
    public static IReadOnlyDictionary<string, string> Spare { get; } =
        new Dictionary<string, string> { ["orange"] = "#DE9A56", ["dark"] = "#55575F", ["light"] = "#EDBE88", ["smudge"] = "#8A919C" };

    private const double HiddenSize = 12, SmallestPiece = 4, SmallestHole = 20, PixelsPerPoint = 9, CutOverlap = 6;
    private const int FewestPoints = 10, MostCuts = 12, SpareShapes = 24, SparePoints = 2_000;

    public static D2 ToPixel(float a, float b, int part)
    {
        var r = Coat.Canvas(part);
        return new D2((a - r.FromA) / (r.ToA - r.FromA), (b - r.FromB) / (r.ToB - r.FromB)) * CoatOutline.TextureSize;
    }

    /// <summary>
    /// Adds a stroke to what was painted before. Hidden shapes go away, and shapes of one colour that touch become one, so
    /// the list does not grow for ever.
    /// </summary>
    public static IReadOnlyList<CoatShape> Add(CoatStroke stroke, IReadOnlyList<CoatShape> painted)
    {
        IEnumerable<CoatShape> all = painted;
        foreach (var (part, area) in stroke.Areas.OrderBy(a => a.Key))
        {
            var name = Coat.Parts[part];
            var before = all.ToList();
            all = before.Where(s => s.Part != name).Concat(AddTo(part, area, stroke.Color, before.Where(s => s.Part == name)));
        }
        return all.ToList();
    }

    /// <summary>A file can only hold so much. More could be exported, but nobody could import it.</summary>
    public static bool IsFull(Coat coat) =>
        coat.Shapes.Count > CatFile.MaxShapes - SpareShapes || coat.Shapes.Sum(s => s.Pts?.Length ?? s.Line?.Length ?? 0) > CatFile.MaxPoints - SparePoints;

    /// <summary>One very long stroke can still be too much. Then it is not kept, or the cat could never be exported.</summary>
    public static bool Fits(Coat coat) =>
        coat.Shapes.Count <= CatFile.MaxShapes && coat.Shapes.Sum(s => s.Pts?.Length ?? s.Line?.Length ?? 0) <= CatFile.MaxPoints;

    internal static IEnumerable<CoatShape> ToShapes(CoatArea area, int part, string color) =>
        area.Pieces().SelectMany(p => Solid(p, 0)).Select(ring => new CoatShape
        {
            Part = Coat.Parts[part],
            Color = color,
            Pts = Even(ring).Select(p => ToNumbers(p, part)).ToArray(),
            Fur = 0,
            Brush = true,
        });

    private static IEnumerable<CoatShape> AddTo(int part, CoatArea area, string color, IEnumerable<CoatShape> before)
    {
        // The line that is drawn, not the few points it is made of: otherwise the edge would shrink with every stroke.
        var layers = before.Select(s => (Shape: s, Area: CoatArea.Of([CoatOutline.Patch(s, part)]))).ToList();
        for (var i = layers.Count - 1; i >= 0; i--)
        {
            var (shape, mine) = layers[i];
            if (shape.Color != color || !mine.Touches(area)) continue;
            // With another colour on top of it, joining them would cover that colour.
            if (layers.Skip(i + 1).Any(l => l.Shape.Color != color && l.Area.Touches(mine))) continue;
            area = area.Join(mine);
            layers.RemoveAt(i);
        }
        // From the top down: what is completely covered goes away.
        var cover = area;
        var kept = new List<CoatShape>();
        foreach (var (shape, mine) in Enumerable.Reverse(layers))
        {
            if (mine.Without(cover).Contours().All(c => c.Size < HiddenSize)) continue;
            kept.Insert(0, shape);
            cover = cover.Join(mine);
        }
        return kept.Concat(ToShapes(area, part, color));
    }

    /// <summary>A shape cannot have a hole. It is cut in two through the hole.</summary>
    private static IEnumerable<IReadOnlyList<D2>> Solid(CoatArea piece, int depth)
    {
        var lines = piece.Contours().OrderByDescending(c => c.Size).ToList();
        if (lines.Count == 0 || lines[0].Size <= SmallestPiece) return [];
        var hole = lines.Skip(1).FirstOrDefault(c => c.Size > SmallestHole);
        if (hole is null || depth >= MostCuts) return [lines[0].Points];
        var (left, right) = piece.CutAt((hole.Points.Min(p => p.X) + hole.Points.Max(p => p.X)) / 2, CutOverlap);
        return left.Pieces().Concat(right.Pieces()).SelectMany(p => Solid(p, depth + 1));
    }

    /// <summary>Points with the same distance along the line. A smooth curve goes through them when it is drawn.</summary>
    private static List<D2> Even(IReadOnlyList<D2> line)
    {
        D2 After(int i) => line[(i + 1) % line.Count];
        var length = line.Select((p, i) => (After(i) - p).Length).Sum();
        var count = Math.Max(FewestPoints, (int)Math.Round(length / PixelsPerPoint, MidpointRounding.AwayFromZero));
        var points = new List<D2>(count);
        double next = 0, gone = 0;
        for (var i = 0; i < line.Count; i++)
        {
            var step = (After(i) - line[i]).Length;
            while (next < gone + step && points.Count < count)
            {
                points.Add(line[i] + (After(i) - line[i]) * ((next - gone) / Math.Max(step, 1e-6)));
                next += length / count;
            }
            gone += step;
        }
        return points;
    }

    /// <summary>Only the digits that can be seen, so the files stay small.</summary>
    private static float[] ToNumbers(D2 p, int part)
    {
        var r = Coat.Canvas(part);
        static float Round(double v, float span)
        {
            double k = span > 10 ? 10 : 10_000;
            return (float)(Math.Round(v * k, MidpointRounding.AwayFromZero) / k);
        }
        return
        [
            Round(r.FromA + p.X / CoatOutline.TextureSize * (r.ToA - r.FromA), r.ToA - r.FromA),
            Round(r.FromB + p.Y / CoatOutline.TextureSize * (r.ToB - r.FromB), r.ToB - r.FromB),
        ];
    }
}
