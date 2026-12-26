namespace MeowCursor.Core.Coats;

/// <summary>What the user changed about a coat. It lies on top of the original, so taking it away brings everything back.</summary>
public sealed record CoatEdit
{
    /// <summary>The keys are the ones of <see cref="CoatParts.Swatches"/>.</summary>
    public IReadOnlyDictionary<string, string> Colors { get; init; } = new Dictionary<string, string>();

    /// <summary>The groups that are switched off; null keeps the switches of the original.</summary>
    public IReadOnlyList<string>? Hidden { get; init; }

    public bool IsEmpty => Colors.Count == 0 && Hidden is null;
}

/// <summary>The parts of a coat the user can change. Port of the extensions in CatLibrary.swift and PanelCoat.swift.</summary>
public static class CoatParts
{
    private static readonly string[] Fur = ["base", "main", "orange", "dark", "light", "smudge"];
    private static readonly string[] Details = ["eye", "nose", "earInner", "yarn"];

    /// <summary>The colours of this cat, only the ones that can be seen.</summary>
    public static IReadOnlyList<string> Swatches(this Coat coat)
    {
        var used = coat.Shapes.Select(s => s.Color).Append("base").ToHashSet();
        return [.. Fur.Where(used.Contains), .. Details];
    }

    /// <summary>The patches that can be switched on and off, in the order they appear in the coat.</summary>
    public static IReadOnlyList<string> Groups(this Coat coat) => coat.Shapes.Select(s => s.Group).OfType<string>().Distinct().ToList();

    public static string ColorOf(this Coat coat, string id) => id switch
    {
        "eye" => coat.Eye,
        "nose" => coat.Nose,
        "earInner" => coat.EarInner,
        "yarn" => coat.Yarn,
        _ => coat.Colors.GetValueOrDefault(id, Coat.UnknownColor),
    };

    /// <summary>The colour a group is drawn with.</summary>
    public static string ColorOfGroup(this Coat coat, string group) => coat.ColorOf(coat.Shapes.FirstOrDefault(s => s.Group == group)?.Color ?? "main");

    public static Coat Applying(this Coat coat, CoatEdit edit)
    {
        var colors = new Dictionary<string, string>(coat.Colors);
        var result = coat;
        foreach (var (id, value) in edit.Colors.Where(c => IsHex(c.Value)))
        {
            switch (id)
            {
                case "eye": result = result with { Eye = value }; break;
                case "nose": result = result with { Nose = value }; break;
                case "earInner": result = result with { EarInner = value }; break;
                case "yarn": result = result with { Yarn = value }; break;
                default:
                    if (colors.ContainsKey(id)) colors[id] = value;
                    break;
            }
        }
        return result with { Colors = colors, Hidden = edit.Hidden ?? coat.Hidden };
    }

    /// <summary>"#" and six digits.</summary>
    public static bool IsHex(string? s) => s is { Length: 7 } && s[0] == '#' && s.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0;
}
