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
    [JsonRequired] public string Nose { get; init; } = "";
    [JsonRequired] public string EarInner { get; init; } = "";
    [JsonRequired] public string Yarn { get; init; } = "";
    [JsonRequired] public IReadOnlyList<CoatShape> Shapes { get; init; } = [];

    /// <summary>Standard when missing.</summary>
    public Physique? Physique { get; init; }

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

    /// <summary>The coordinates each texture covers. The shader has the same numbers.</summary>
    public static CoatRange Range(int part) => part switch
    {
        0 => new CoatRange(-0.1f, 1.5f, -180, 180),
        1 => new CoatRange(-180, 180, -90, 90),
        7 or 8 => new CoatRange(0, 1, -1, 1),
        _ => new CoatRange(0, 1, -180, 180),
    };

    /// <summary>"#RRGGBB" as three numbers from 0 to 1.</summary>
    public static Vector3 Rgb(string hex)
    {
        if (!uint.TryParse(hex.Replace("#", "", StringComparison.Ordinal), NumberStyles.AllowHexSpecifier, CultureInfo.InvariantCulture, out var v)) v = 0xFF00FF;
        return new Vector3(v >> 16 & 255, v >> 8 & 255, v & 255) / 255;
    }
}
