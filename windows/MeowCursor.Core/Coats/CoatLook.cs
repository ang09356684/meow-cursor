namespace MeowCursor.Core.Coats;

/// <summary>The parts of a coat that end up in its textures. When this is the same, nothing has to be drawn again.</summary>
public sealed class CoatLook
{
    private readonly IReadOnlyList<CoatShape> shapes;
    private readonly string colors, hidden;

    private CoatLook(Coat coat)
    {
        shapes = coat.Shapes;
        colors = string.Join('|', coat.Colors.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}"));
        hidden = string.Join('|', (coat.Hidden ?? []).Order(StringComparer.Ordinal));
    }

    public static CoatLook Of(Coat coat) => new(coat);

    /// <summary>The body parts that have to be drawn again. While the user paints these are only a few, many times a second.</summary>
    public IReadOnlyList<int> PartsSince(CoatLook old)
    {
        var all = Enumerable.Range(0, Coat.Parts.Count);
        if (colors != old.colors || hidden != old.hidden) return all.ToList();
        return ReferenceEquals(shapes, old.shapes) ? [] : all.Where(part => !SameOn(Coat.Parts[part], old)).ToList();
    }

    private bool SameOn(string part, CoatLook old)
    {
        var now = shapes.Where(s => s.Part == part).ToList();
        var then = old.shapes.Where(s => s.Part == part).ToList();
        return now.Count == then.Count && now.Zip(then).All(p => p.First.LooksLike(p.Second));
    }
}
