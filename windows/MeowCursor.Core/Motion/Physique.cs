using System.Text.Json;
using System.Text.Json.Serialization;

namespace MeowCursor.Core.Motion;

/// <summary>One slider: the name in the files, the allowed range, and how to read and change it.</summary>
public sealed record PhysiqueField(string Id, string Group, float Min, float Max, Func<Physique, float> Get, Func<Physique, float, Physique> Set)
{
    /// <summary>Values outside the range are pulled back to it.</summary>
    public Physique With(Physique p, float value) => Set(p, Math.Clamp(value, Min, Max));
}

/// <summary>
/// The body shape: factors on top of the standard skeleton, 1 is standard. Only <see cref="Rig"/> and the shader use them,
/// so motions and coats need no change.
/// </summary>
[JsonConverter(typeof(PhysiqueJson))]
public sealed record Physique
{
    public float Head { get; init; } = 1;
    public float Eye { get; init; } = 1;
    public float Ear { get; init; } = 1;
    public float EarSpread { get; init; } = 1;
    public float Neck { get; init; } = 1;
    public float Length { get; init; } = 1;
    public float Girth { get; init; } = 1;
    public float Leg { get; init; } = 1;
    public float LegThick { get; init; } = 1;
    public float Tail { get; init; } = 1;
    public float TailThick { get; init; } = 1;

    /// <summary>In the order of the sliders in the control panel.</summary>
    public static IReadOnlyList<PhysiqueField> Fields { get; } =
    [
        new("head", "head", 0.8f, 1.3f, p => p.Head, (p, v) => p with { Head = v }),
        new("eye", "head", 0.75f, 1.2f, p => p.Eye, (p, v) => p with { Eye = v }),
        new("ear", "head", 0.6f, 1.4f, p => p.Ear, (p, v) => p with { Ear = v }),
        new("earSpread", "head", 0.6f, 1.2f, p => p.EarSpread, (p, v) => p with { EarSpread = v }),
        new("neck", "body", 0.85f, 1.35f, p => p.Neck, (p, v) => p with { Neck = v }),
        new("length", "body", 0.8f, 1.3f, p => p.Length, (p, v) => p with { Length = v }),
        new("girth", "body", 0.8f, 1.5f, p => p.Girth, (p, v) => p with { Girth = v }),
        new("leg", "limbs", 0.7f, 1.3f, p => p.Leg, (p, v) => p with { Leg = v }),
        new("legThick", "limbs", 0.75f, 1.4f, p => p.LegThick, (p, v) => p with { LegThick = v }),
        new("tail", "limbs", 0.4f, 1.3f, p => p.Tail, (p, v) => p with { Tail = v }),
        new("tailThick", "limbs", 0.7f, 1.6f, p => p.TailThick, (p, v) => p with { TailThick = v }),
    ];
}

/// <summary>Written as {"ear":1.1, …}. Missing values are 1, and values out of range are pulled back.</summary>
internal sealed class PhysiqueJson : JsonConverter<Physique>
{
    public override Physique Read(ref Utf8JsonReader reader, Type type, JsonSerializerOptions options)
    {
        var values = JsonSerializer.Deserialize<Dictionary<string, float>>(ref reader, options) ?? throw new JsonException("The body shape is empty.");
        return Physique.Fields.Aggregate(new Physique(),
            (p, field) => values.TryGetValue(field.Id, out var value) && float.IsFinite(value) ? field.With(p, value) : p);
    }

    public override void Write(Utf8JsonWriter writer, Physique value, JsonSerializerOptions options)
    {
        writer.WriteStartObject();
        foreach (var field in Physique.Fields.OrderBy(f => f.Id, StringComparer.Ordinal)) writer.WriteNumber(field.Id, field.Get(value));
        writer.WriteEndObject();
    }
}
