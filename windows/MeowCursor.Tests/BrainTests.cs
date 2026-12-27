using MeowCursor.Core.Motion;

namespace MeowCursor.Tests;

public class BrainTests
{
    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void Random_input_never_gives_a_broken_number(int seed)
    {
        var random = new Random(seed);
        var brain = new Brain { Scale = 87 };
        double x = 500, y = 500;
        for (var i = 0; i < 20_000; i++)
        {
            if (random.NextDouble() < 0.3) (x, y) = (x + random.NextDouble() * 400 - 200, y + random.NextDouble() * 400 - 200);
            if (random.NextDouble() < 0.001) brain.Play((Mode)random.Next(15));
            var broken = random.NextDouble() < 0.001;
            var frame = brain.Update(new InputFrame
            {
                Dt = broken ? float.NaN : (float)random.NextDouble() * (random.NextDouble() < 0.01 ? 5 : 0.03f),
                Pointer = broken ? new D2(double.NaN, double.PositiveInfinity) : new D2(x, y),
                Left = random.NextDouble() < 0.1,
                Right = random.NextDouble() < 0.05,
                Middle = random.NextDouble() < 0.05,
                Scroll = random.NextDouble() < 0.05 ? (float)(random.NextDouble() * 400 - 200) : 0,
                VolumeChanged = random.NextDouble() < 0.01,
                Busy = random.NextDouble() < 0.1,
            });
            for (var k = 0; k < Pose.Count; k++) Assert.True(float.IsFinite(frame.Pose[k]), $"pose {k} at {i}");
            Assert.True(double.IsFinite(frame.Root.X) && double.IsFinite(frame.Root.Y) && float.IsFinite(frame.Yaw), $"position at {i}");
        }
    }

    [Fact]
    public void Dragging_a_file_moves_the_same_but_without_a_ball()
    {
        Brain drags = new() { Scale = 87 }, carries = new() { Scale = 87 };
        var balls = 0;
        for (var i = 0; i < 240; i++)
        {
            var input = new InputFrame { Dt = 1 / 60f, Pointer = new D2(500 + Math.Max(0, i - 30) * 4, 500), Left = i is > 30 and < 200 };
            CatFrame a = drags.Update(input), b = carries.Update(input with { Carrying = true });
            Assert.False(b.Yarn);
            if (a.Yarn) balls++;
            // Everything else is the same, so the cat pushes the file.
            Assert.Equal((a.Mode, a.Yaw, a.Root, a.YarnAngle, a.Active), (b.Mode, b.Yaw, b.Root, b.YarnAngle, b.Active));
            for (var k = 0; k < Pose.Count; k++) Assert.Equal(a.Pose[k], b.Pose[k]);
        }
        Assert.True(balls > 100);
    }

    [Theory]
    [InlineData(nameof(Mode.PawL), 1.0)]
    [InlineData(nameof(Mode.Dizzy), 3.0)]
    [InlineData(nameof(Mode.Sleep), 4.5)]
    public void Playing_a_motion_ends_by_itself(string name, double seconds)
    {
        var mode = Enum.Parse<Mode>(name);
        var brain = new Brain { RestEnabled = false };
        var still = new InputFrame { Pointer = new D2(100, 100) };
        brain.Update(still);
        brain.Play(mode);
        Assert.Equal(mode, brain.Update(still).Mode);
        CatFrame last = default;
        for (var i = 0; i < seconds * 60; i++) last = brain.Update(still);
        Assert.Equal(Mode.Move, last.Mode);
    }

    [Fact]
    public void Without_rest_the_cat_never_sits_down()
    {
        var brain = new Brain { RestEnabled = false };
        for (var i = 0; i < 60 * 30; i++) Assert.Equal(Mode.Move, brain.Update(new InputFrame { Pointer = new D2(5, 5) }).Mode);
    }
}
