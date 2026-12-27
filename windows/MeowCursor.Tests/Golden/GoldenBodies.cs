using System.Text.Json;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;

namespace MeowCursor.Tests.Golden;

internal static class GoldenBodies
{
    public static Physique Read(JsonElement body) =>
        Physique.Fields.Aggregate(new Physique(), (p, field) => field.With(p, body.GetProperty(field.Id).GetSingle()));

    /// <param name="numbers">The pose as the Mac wrote it.</param>
    /// <param name="count">How many numbers a pose had then. The ones that came later are 0.</param>
    public static Pose PoseOf(JsonElement numbers, int count = Pose.Count)
    {
        Assert.Equal(count, numbers.GetArrayLength());
        var pose = new Pose();
        for (var i = 0; i < numbers.GetArrayLength(); i++) pose[i] = numbers[i].GetSingle();
        return pose;
    }

    /// <summary>The three bodies of scripts/golden/main.swift by name.</summary>
    public static Physique Named(string name) => name switch
    {
        "std" => new Physique(),
        "max" => Physique.Fields.Aggregate(new Physique(), (p, field) => field.With(p, field.Max)),
        "min" => Physique.Fields.Aggregate(new Physique(), (p, field) => field.With(p, field.Min)),
        _ => throw new ArgumentOutOfRangeException(nameof(name)),
    };
}

/// <summary>The cats with a collar in collar.json, in the order of collar.png.</summary>
internal sealed record GoldenCollars(string Name, Coat Coat, Pose Pose, float Yaw, JsonElement Uniforms)
{
    public static IReadOnlyList<GoldenCollars> All => GoldenFiles.Read("collar.json").EnumerateArray().Select(Read).ToList();

    private static GoldenCollars Read(JsonElement row)
    {
        var coat = GoldenCoats.Load("calico") with
        {
            Collar = row.GetProperty("collar").GetString(),
            Bell = row.GetProperty("bell").GetBoolean(),
            BellColor = row.GetProperty("bellColor").GetString(),
            Physique = GoldenBodies.Read(row.GetProperty("body")),
        };
        return new GoldenCollars(row.GetProperty("name").GetString()!, coat, GoldenBodies.PoseOf(row.GetProperty("pose")), row.GetProperty("yawDegrees").GetSingle() * MathF.PI / 180, row.GetProperty("uniforms"));
    }
}
