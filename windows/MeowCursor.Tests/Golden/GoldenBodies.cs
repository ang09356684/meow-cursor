using System.Text.Json;
using MeowCursor.Core.Motion;

namespace MeowCursor.Tests.Golden;

internal static class GoldenBodies
{
    public static Physique Read(JsonElement body) =>
        Physique.Fields.Aggregate(new Physique(), (p, field) => field.With(p, body.GetProperty(field.Id).GetSingle()));

    /// <summary>The three bodies of scripts/golden/main.swift by name.</summary>
    public static Physique Named(string name) => name switch
    {
        "std" => new Physique(),
        "max" => Physique.Fields.Aggregate(new Physique(), (p, field) => field.With(p, field.Max)),
        "min" => Physique.Fields.Aggregate(new Physique(), (p, field) => field.With(p, field.Min)),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };
}
