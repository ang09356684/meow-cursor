using System.Text.Json.Serialization;

namespace MeowCursor.Core.Coats;

/// <summary>What the user changed about a coat. It lies on top of the original, so taking it away brings everything back.</summary>
public sealed record CoatEdit
{
    /// <summary>The keys are the ones of <see cref="CoatParts.Swatches"/>.</summary>
    public IReadOnlyDictionary<string, string> Colors { get; init; } = new Dictionary<string, string>();

    /// <summary>The groups that are switched off; null keeps the switches of the original.</summary>
    public IReadOnlyList<string>? Hidden { get; init; }

    /// <summary>Painted with the brush. Lies on top of the original patches.</summary>
    public IReadOnlyList<CoatShape>? Painted { get; init; }

    [JsonIgnore]
    public bool IsEmpty => Colors.Count == 0 && Hidden is null && Painted is null;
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

    /// <summary>The colours the brush can have. A main colour that is the same as the base could not be seen, so it is left out.</summary>
    public static IReadOnlyList<string> Inks(this Coat coat)
    {
        var used = coat.Shapes.Select(s => s.Color).ToHashSet();
        var mainIsBase = !used.Contains("main") && coat.ColorOf("main") == coat.ColorOf("base");
        return CoatBrush.Colors.Where(c => c switch { "smudge" => used.Contains(c), "main" => !mainIsBase, _ => true }).ToList();
    }

    /// <summary>The patches that can be switched on and off, in the order they appear in the coat.</summary>
    public static IReadOnlyList<string> Groups(this Coat coat) => coat.Shapes.Select(s => s.Group).OfType<string>().Distinct().ToList();

    public static string ColorOf(this Coat coat, string id) => id switch
    {
        "eye" or "eyeL" => coat.Eye,
        "eyeR" => coat.EyeR ?? coat.Eye,
        "nose" => coat.Nose,
        "earInner" => coat.EarInner,
        "yarn" => coat.Yarn,
        _ => coat.Colors.GetValueOrDefault(id) ?? CoatBrush.Spare.GetValueOrDefault(id, Coat.UnknownColor),
    };

    /// <summary>The colour a group is drawn with.</summary>
    public static string ColorOfGroup(this Coat coat, string group) => coat.ColorOf(coat.Shapes.FirstOrDefault(s => s.Group == group)?.Color ?? "main");

    public static Coat Applying(this Coat coat, CoatEdit edit)
    {
        var colors = new Dictionary<string, string>(coat.Colors);
        var painted = edit.Painted ?? [];
        // The brush can use colours the cat did not have.
        foreach (var (id, spare) in CoatBrush.Spare)
            if (edit.Colors.ContainsKey(id) || painted.Any(s => s.Color == id)) colors.TryAdd(id, spare);
        var result = coat with { Shapes = painted.Count == 0 ? coat.Shapes : [.. coat.Shapes, .. painted] };
        foreach (var (id, value) in edit.Colors.Where(c => IsHex(c.Value)))
        {
            switch (id)
            {
                case "eye": result = result with { Eye = value }; break;
                case "eyeR": result = result with { EyeR = value }; break;
                case "nose": result = result with { Nose = value }; break;
                case "earInner": result = result with { EarInner = value }; break;
                case "yarn": result = result with { Yarn = value }; break;
                default:
                    if (colors.ContainsKey(id)) colors[id] = value;
                    break;
            }
        }
        if (string.Equals(result.EyeR, result.Eye, StringComparison.OrdinalIgnoreCase)) result = result with { EyeR = null };
        return result with { Colors = colors, Hidden = edit.Hidden ?? coat.Hidden };
    }

    /// <summary>"#" and six digits.</summary>
    public static bool IsHex(string? s) => s is { Length: 7 } && s[0] == '#' && s.AsSpan(1).IndexOfAnyExcept("0123456789abcdefABCDEF") < 0;
}
