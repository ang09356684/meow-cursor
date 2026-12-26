using Clipper2Lib;
using MeowCursor.Core.Motion;

namespace MeowCursor.Core.Coats;

/// <summary>An area on a texture, made of closed outlines. Never changes. The cutting and joining is done by Clipper2.</summary>
public sealed class CoatArea
{
    /// <summary>Clipper2 counts in whole numbers.</summary>
    private const double Steps = 256;

    private readonly Paths64 outlines;

    private CoatArea(Paths64 outlines) => this.outlines = outlines;

    public static CoatArea Empty { get; } = new([]);

    public bool IsEmpty => outlines.Count == 0;

    /// <summary>Everything inside at least one of the outlines, whatever direction they are drawn in.</summary>
    public static CoatArea Of(IEnumerable<IReadOnlyList<D2>> rings)
    {
        var paths = new Paths64(rings.Select(ring =>
        {
            var path = new Path64(ring.Select(p => new Point64(Math.Round(p.X * Steps), Math.Round(p.Y * Steps))));
            return Clipper.IsPositive(path) ? path : Clipper.ReversePath(path);
        }));
        return new CoatArea(Clipper.Union(paths, FillRule.NonZero));
    }

    public CoatArea Join(CoatArea other) => new(Clipper.Union(outlines, other.outlines, FillRule.NonZero));

    public CoatArea Without(CoatArea other) => new(Clipper.Difference(outlines, other.outlines, FillRule.NonZero));

    public CoatArea Overlap(CoatArea other) => new(Clipper.Intersect(outlines, other.outlines, FillRule.NonZero));

    public bool Touches(CoatArea other)
    {
        Rect64 a = Clipper.GetBounds(outlines), b = Clipper.GetBounds(other.outlines);
        return !IsEmpty && !other.IsEmpty && a.Intersects(b) && !Overlap(other).IsEmpty;
    }

    /// <summary>The outer lines and the holes, without their order.</summary>
    public IReadOnlyList<CoatContour> Contours() => outlines.Select(ToContour).ToList();

    /// <summary>The pieces that are not connected to each other, each with its holes.</summary>
    public IReadOnlyList<CoatArea> Pieces()
    {
        var tree = new PolyTree64();
        Clipper.BooleanOp(ClipType.Union, outlines, null, tree, FillRule.NonZero);
        var pieces = new List<CoatArea>();
        void Collect(PolyPath64 parent)
        {
            for (var i = 0; i < parent.Count; i++)
            {
                var node = parent[i];
                if (!node.IsHole) pieces.Add(new CoatArea([node.Polygon!, .. Enumerable.Range(0, node.Count).Select(k => node[k].Polygon!)]));
                Collect(node);
            }
        }
        Collect(tree);
        return pieces;
    }

    /// <summary>Cuts straight down. The two halves overlap a little, so no gap can be seen between them.</summary>
    public (CoatArea Left, CoatArea Right) CutAt(double x, double overlap)
    {
        var box = Clipper.GetBounds(outlines);
        long margin = (long)(4 * Steps), left = (long)((x + overlap) * Steps), right = (long)((x - overlap) * Steps);
        CoatArea Half(long from, long to) => Overlap(new CoatArea([new Rect64(from, box.top - margin, to, box.bottom + margin).AsPath()]));
        return (Half(box.left - margin, left), Half(right, box.right + margin));
    }

    private static CoatContour ToContour(Path64 path) => new(path.Select(p => new D2(p.X / Steps, p.Y / Steps)).ToArray(), Math.Abs(Clipper.Area(path)) / (Steps * Steps));
}

/// <summary>One closed line, and the size of what is inside in square pixels.</summary>
public sealed record CoatContour(IReadOnlyList<D2> Points, double Size);
