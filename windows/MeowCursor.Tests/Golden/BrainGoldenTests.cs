using System.Text.Json;
using MeowCursor.Core.Motion;

namespace MeowCursor.Tests.Golden;

/// <summary>Feeds the recorded mouse to the Brain and compares every frame with the Mac version.</summary>
public class BrainGoldenTests(ITestOutputHelper output)
{
    private const double Tolerance = 0.01;

    [Theory]
    [InlineData("std")]
    [InlineData("max")]
    [InlineData("min")]
    public void Every_frame_matches_the_Mac(string body)
    {
        var file = GoldenFiles.Read($"brain-{body}.json.gz");
        var brain = new Brain { Physique = GoldenBodies.Read(file.GetProperty("body")), Scale = file.GetProperty("scale").GetSingle() };
        var worst = new Dictionary<string, (double Off, int Frame)>();
        var tick = 0;
        foreach (var row in file.GetProperty("frames").EnumerateArray())
        {
            var got = brain.Update(Input(row[0], tick));
            Assert.True(row[1].GetString() == got.Mode.Name(), $"frame {tick}: expected {row[1]}, got {got.Mode.Name()}");
            Assert.Equal(row[8].GetInt32() == 1, got.Active);
            Assert.Equal(row[5].GetInt32() == 1, got.Yarn);
            Measure("yaw", Turn(row[2].GetDouble() - got.Yaw));
            Measure("root x", row[3].GetDouble() - got.Root.X);
            Measure("root y", row[4].GetDouble() - got.Root.Y);
            Measure("yarn angle", Turn(row[6].GetDouble() - got.YarnAngle));
            Measure("click age", row[7].GetDouble() - got.ClickAge);
            CompareEffects(row[9], got.Effects, tick);
            Assert.Equal(Pose.Count, row[10].GetArrayLength());
            for (var i = 0; i < Pose.Count; i++) Measure($"pose {i}", row[10][i].GetDouble() - got.Pose[i]);
            tick++;
        }
        output.WriteLine($"{body}: {tick} frames; largest differences: "
            + string.Join(", ", worst.OrderByDescending(w => w.Value.Off).Take(5).Select(w => $"{w.Key} {w.Value.Off:0.#####} at {w.Value.Frame}")));
        Assert.True(tick > 4000);
        Assert.All(worst, w => Assert.True(w.Value.Off <= Tolerance, $"{w.Key} is off by {w.Value.Off:0.####} at frame {w.Value.Frame}"));

        void Measure(string what, double difference)
        {
            var off = Math.Abs(difference);
            if (!worst.TryGetValue(what, out var known) || off > known.Off) worst[what] = (off, tick);
        }
    }

    private static InputFrame Input(JsonElement e, int tick) => new()
    {
        Time = tick / 60.0,
        Dt = (float)(1 / 60.0),
        Pointer = new D2(e[0].GetDouble(), e[1].GetDouble()),
        Left = e[2].GetInt32() == 1,
        Right = e[3].GetInt32() == 1,
        Middle = e[4].GetInt32() == 1,
        Scroll = e[5].GetSingle(),
        VolumeChanged = e[6].GetInt32() == 1,
        Busy = e[7].GetInt32() == 1,
    };

    private static void CompareEffects(JsonElement expected, IReadOnlyList<Effect> got, int tick)
    {
        Assert.Equal(expected.GetArrayLength(), got.Count);
        for (var i = 0; i < got.Count; i++)
        {
            Assert.Equal(expected[i][0].GetString(), got[i].Kind.Name());
            Assert.True(Math.Abs(expected[i][1].GetDouble() - got[i].Time) <= Tolerance, $"effect time at frame {tick}");
        }
    }

    /// <summary>A full turn is no difference.</summary>
    private static double Turn(double radians) => Math.IEEERemainder(radians, Math.Tau);
}
