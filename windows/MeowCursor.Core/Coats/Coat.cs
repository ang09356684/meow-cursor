using System.Globalization;
using System.Numerics;
using System.Text.Json.Serialization;
using MeowCursor.Core.Motion;

namespace MeowCursor.Core.Coats;

/// <summary>One patch or stripe. Coordinates belong to a part of the body, see docs/02_architecture.md.</summary>
public sealed record CoatShape
{
    /// <summary>One of <see cref="Coat.Parts"/>.</summary>
    [JsonRequired] public string Part { get; init; } = "";

    /// <summary>A key of <see cref="Coat.Colors"/>.</summary>
    [JsonRequired] public string Color { get; init; } = "";

    /// <summary>A closed outline …</summary>
    public float[][]? Pts { get; init; }

    /// <summary>… or a line, for stripes.</summary>
    public float[][]? Line { get; init; }
    public float? Width { get; init; }

    /// <summary>"front": flat coordinates on the face, for patches next to the nose.</summary>
    public string? Space { get; init; }

    /// <summary>How ragged the edge is, 1 when missing.</summary>
    public float? Fur { get; init; }

    /// <summary>Only drawn on top of patches in the main colour.</summary>
    public bool? Clip { get; init; }
    public float? Alpha { get; init; }
    public string? Note { get; init; }

    /// <summary>The switch in the control panel this belongs to, for example "白襪子".</summary>
    public string? Group { get; init; }

    /// <summary>Painted with the brush. It lies on top of everything else and can also reach the round ends, see <see cref="Coat.Margins"/>.</summary>
    public bool? Brush { get; init; }

    /// <summary>Compares everything that can be seen. The note is not.</summary>
    public bool LooksLike(CoatShape other)
    {
        if (ReferenceEquals(this, other)) return true;
        return (Part, Color, Space, Group, Clip, Brush) == (other.Part, other.Color, other.Space, other.Group, other.Clip, other.Brush)
            && (Width, Fur, Alpha) == (other.Width, other.Fur, other.Alpha) && Same(Pts, other.Pts) && Same(Line, other.Line);

        static bool Same(float[][]? a, float[][]? b) =>
            ReferenceEquals(a, b) || a is not null && b is not null && a.Length == b.Length && a.Zip(b).All(p => p.First.AsSpan().SequenceEqual(p.Second));
    }

    /// <summary>Where a point is on the texture of its part; 0 to 1 is inside.</summary>
    public D2 Place(float[] q, CoatRange r)
    {
        var (a, b) = (q[0], q[1]);
        if (Space == "front")
        {
            var d = Maths.Normalize(new Vector3(MathF.Sqrt(MathF.Max(0.0004f, 0.0384f - a * a - b * b)), a, b));
            a = MathF.Atan2(d.Y, d.X) * 180 / MathF.PI;
            b = MathF.Asin(d.Z) * 180 / MathF.PI;
        }
        return new D2((a - r.FromA) / (r.ToA - r.FromA), (b - r.FromB) / (r.ToB - r.FromB));
    }
}

public readonly record struct CoatRange(float FromA, float ToA, float FromB, float ToB);

/// <summary>From and to say which part of the texture it is, and Line which line fills it.</summary>
public readonly record struct CoatMargin(float From, float To, float Line);

/// <summary>What one cat looks like. The same JSON as cats/&lt;id&gt;.json and .meowcat files of the Mac version.</summary>
public sealed record Coat
{
    public const string UnknownColor = "#FF00FF";

    [JsonRequired] public string Id { get; init; } = "";
    [JsonRequired] public string Name { get; init; } = "";
    public int? Order { get; init; }

    /// <summary>Always has "base" and "main".</summary>
    [JsonRequired] public IReadOnlyDictionary<string, string> Colors { get; init; } = new Dictionary<string, string>();
    [JsonRequired] public string Eye { get; init; } = "";

    /// <summary>The right eye of the cat, only when it has another colour.</summary>
    public string? EyeR { get; init; }
    [JsonRequired] public string Nose { get; init; } = "";
    [JsonRequired] public string EarInner { get; init; } = "";
    [JsonRequired] public string Yarn { get; init; } = "";
    [JsonRequired] public IReadOnlyList<CoatShape> Shapes { get; init; } = [];

    /// <summary>Standard when missing.</summary>
    public Physique? Physique { get; init; }

    /// <summary>The colour of the collar, for cats that wear one. The Mac version draws it; this one only keeps it for now.</summary>
    public string? Collar { get; init; }

    /// <summary>There is a bell on the collar.</summary>
    public bool? Bell { get; init; }

    /// <summary>Golden when missing.</summary>
    public string? BellColor { get; init; }

    /// <summary>The groups that are switched off.</summary>
    public IReadOnlyList<string>? Hidden { get; init; }

    /// <summary>The body parts in the order of the texture layers.</summary>
    public static IReadOnlyList<string> Parts { get; } = ["torso", "head", "legFL", "legFR", "legHL", "legHR", "tail", "earL", "earR"];

    public bool IsHidden(string? group) => group is not null && Hidden is not null && Hidden.Contains(group);

    public static int PartIndex(string part)
    {
        for (var i = 0; i < Parts.Count; i++)
            if (Parts[i] == part) return i;
        return -1;
    }

    /// <summary>The coordinates the traced patches of each part use.</summary>
    public static CoatRange Range(int part) => part switch
    {
        0 => new CoatRange(-0.1f, 1.5f, -180, 180),
        1 => new CoatRange(-180, 180, -90, 90),
        7 or 8 => new CoatRange(0, 1, -1, 1),
        _ => new CoatRange(0, 1, -180, 180),
    };

    /// <summary>The coordinates each texture covers: outside of the range there is room for the round ends. The shader has the same numbers.</summary>
    public static CoatRange Canvas(int part) => part switch
    {
        0 => new CoatRange(-0.1f, 1.62f, -180, 180),
        >= 2 and <= 5 => new CoatRange(-0.1f, 1.1f, -180, 180),
        _ => Range(part),
    };

    /// <summary>
    /// The room for the round ends (rump, chest, tops of the legs, paws). Traced patches only have one line there; it is
    /// drawn all over the margin, so they look as they always did. Only the brush can put a small patch on a round end.
    /// </summary>
    public static IReadOnlyList<CoatMargin> Margins(int part) => part switch
    {
        0 => [new CoatMargin(-0.1f, 0, 0), new CoatMargin(1.5f, 1.62f, 1)],
        >= 2 and <= 5 => [new CoatMargin(-0.1f, 0, 0.01f), new CoatMargin(1, 1.1f, 0.99f)],
        _ => [],
    };

    /// <summary>"#RRGGBB" as three numbers from 0 to 1.</summary>
    public static Vector3 Rgb(string hex)
    {
        if (!uint.TryParse(hex.Replace("#", "", StringComparison.Ordinal), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var v)) v = 0xFF00FF;
        return new Vector3(v >> 16 & 255, v >> 8 & 255, v & 255) / 255;
    }
}
