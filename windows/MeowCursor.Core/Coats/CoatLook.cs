namespace MeowCursor.Core.Coats;

/// <summary>The parts of a coat that end up in its textures. When this is the same, nothing has to be drawn again.</summary>
public sealed class CoatLook : IEquatable<CoatLook>
{
    private readonly IReadOnlyList<CoatShape> shapes;
    private readonly string text;

    private CoatLook(IReadOnlyList<CoatShape> shapes, string text) => (this.shapes, this.text) = (shapes, text);

    public static CoatLook Of(Coat coat) => new(coat.Shapes,
        string.Join('|', coat.Colors.OrderBy(c => c.Key, StringComparer.Ordinal).Select(c => $"{c.Key}={c.Value}"))
        + "/" + string.Join('|', (coat.Hidden ?? []).Order(StringComparer.Ordinal)));

    public bool Equals(CoatLook? other) => other is not null && ReferenceEquals(shapes, other.shapes) && text == other.text;
    public override bool Equals(object? obj) => Equals(obj as CoatLook);
    public override int GetHashCode() => text.GetHashCode(StringComparison.Ordinal);
    public static bool operator ==(CoatLook a, CoatLook b) => a.Equals(b);
    public static bool operator !=(CoatLook a, CoatLook b) => !a.Equals(b);
}
