using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;

namespace MeowCursor.Tests.Golden;

public class RigGoldenTests(ITestOutputHelper output)
{
    private const double Tolerance = 0.01;

    [Fact]
    public void Every_joint_matches_the_Mac()
    {
        var calico = CoatFile.Load(Path.Combine(GoldenFiles.Folder, "templates", "calico.json"));
        double worst = 0;
        var count = 0;
        foreach (var row in GoldenFiles.Read("rig.json.gz").EnumerateArray())
        {
            var where = $"{row.GetProperty("body")} frame {row.GetProperty("frame")}";
            var pose = new Pose();
            for (var i = 0; i < Pose.Count; i++) pose[i] = row.GetProperty("pose")[i].GetSingle();
            var coat = calico with { Physique = GoldenBodies.Named(row.GetProperty("body").GetString()!) };
            var rig = Rig.Build(pose, row.GetProperty("yaw").GetSingle(), coat,
                new RigView(new Vector2(320, 320), Rig.CanvasSpan / 320, Ink: 0.0164f, Border: 0.0328f, Time: row.GetProperty("time").GetSingle()));

            CheckAll(row.GetProperty("uniforms"), rig, where);
            Check(row.GetProperty("head")[0].GetDouble() - rig.HeadScreen.X, $"{where}, head x");
            Check(row.GetProperty("head")[1].GetDouble() - rig.HeadScreen.Y, $"{where}, head y");
            count++;
        }
        output.WriteLine($"{count} rigs, largest difference {worst:0.######}");
        Assert.True(count > 200);

        // Collar and bell: sitting, lying, asleep, half a ball, a ball, the largest and the smallest body.
        foreach (var cat in GoldenCollars.All)
        {
            var rig = Rig.Build(cat.Pose, cat.Yaw, cat.Coat, new RigView(new Vector2(320, 320), Rig.CanvasSpan / 320, Ink: 0.0164f, Border: 0.0328f, Time: 0));
            CheckAll(cat.Uniforms, rig, cat.Name);
        }

        void CheckAll(System.Text.Json.JsonElement uniforms, Rig rig, string where)
        {
            Assert.Equal(uniforms.GetArrayLength(), rig.Uniforms.Length);
            for (var i = 0; i < rig.Uniforms.Length; i++)
                for (var j = 0; j < 4; j++)
                    Check(uniforms[i][j].GetDouble() - rig.Uniforms[i][j], $"{where}, uniform {i}.{j}");
        }

        void Check(double difference, string what)
        {
            worst = Math.Max(worst, Math.Abs(difference));
            Assert.True(Math.Abs(difference) <= Tolerance, $"{what} is off by {difference:0.#####}");
        }
    }
}
