using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Drawing;
using MeowCursor.Tests.Golden;

namespace MeowCursor.Tests;

/// <summary>
/// What the cat may never do, whatever its body is: hide the click, miss it with the paw, turn suddenly, or slide on its feet.
/// Port of the checks in scripts/check/main.swift, with the smallest cat.
/// </summary>
public sealed class BehaviourTests(ITestOutputHelper output)
{
    private const double Unit = 58, Way = 160;
    private const int Side = 145;
    private const float Span = 2.5f;

    private static readonly double[] Directions = Enumerable.Range(0, 12).Select(i => i * Math.PI / 6).ToArray();

    public static TheoryData<string> Bodies => ["std", "max", "min"];

    /// <summary>Moves the mouse and keeps what the cat does.</summary>
    private sealed class Run
    {
        private readonly Brain brain;
        private readonly double hz;
        private InputFrame input = new() { Pointer = new D2(500, 500) };

        public Run(Physique body, double hz = 60)
        {
            this.hz = hz;
            brain = new Brain { Scale = (float)Unit, Physique = body };
        }

        public CatFrame Now { get; private set; }
        public D2 Pointer => input.Pointer;

        public void Play(Mode mode) => brain.Play(mode);

        /// <param name="seconds">How long.</param>
        /// <param name="act">What the mouse does, by the seconds since the start.</param>
        /// <param name="each">After every frame.</param>
        public void Go(double seconds, Func<double, InputFrame, InputFrame>? act = null, Action<CatFrame>? each = null)
        {
            for (var i = 0; i < Math.Round(seconds * hz); i++)
            {
                var calm = new InputFrame { Pointer = input.Pointer, Dt = (float)(1 / hz), Time = input.Time + 1 / hz };
                input = act?.Invoke(i / hz, calm) ?? calm;
                Now = brain.Update(input);
                each?.Invoke(Now);
            }
        }

        public void Line(double x, double y, double seconds)
        {
            var from = input.Pointer;
            Go(seconds, (t, f) => f with { Pointer = from + new D2(x, y) * Math.Min(1, (t + 1 / 60.0) / seconds) });
        }
    }

    private static Coat CoatOf(string body) => GoldenCoats.Load("calico") with { Physique = GoldenBodies.Named(body) };

    // ---- The click can always be seen ----

    [Theory]
    [MemberData(nameof(Bodies))]
    public void The_cat_never_stands_on_the_click(string body)
    {
        var coat = CoatOf(body);
        using var graphics = GraphicsDevice.Create(software: true);
        using var renderer = new CatRenderer(graphics);
        using var picture = new Picture(graphics, Side, Side);
        var trouble = new List<string>();

        // The check itself has to notice a cat that is in the way.
        var stands = new Run(coat.Physique!);
        stands.Go(0.5);
        var head = Rig.Build(stands.Now.Pose, stands.Now.Yaw, coat, new RigView(Vector2.One, 1, 0, 0, 0)).HeadScreen;
        Assert.True(IsCovered(stands.Now, stands.Now.Root + new D2(head.X, head.Y) * Unit));

        foreach (var (name, seconds, act, allowed) in new (string, double, Func<double, InputFrame, InputFrame>?, int)[]
        {
            ("stands", 0.6, null, 0), ("sits until it sleeps", 28, null, 0), ("rolls", 1, (_, f) => f with { Scroll = -5 }, 0),
            ("is busy", 1.5, (_, f) => f with { Busy = true }, 1),   // one picture has always been like that, on the Mac as well
            ("both paws", 1, (_, f) => f with { Middle = true }, 0), ("meows", 0.8, (t, f) => f with { VolumeChanged = t < 0.01 }, 0),
        })
        {
            int covered = 0, seen = 0, longest = 0;
            foreach (var direction in Directions)
            {
                var run = new Run(coat.Physique!);
                run.Line(Math.Cos(direction) * Way, Math.Sin(direction) * Way, 0.5);
                run.Go(0.35);
                int frame = 0, turning = 0;
                var yaw = run.Now.Yaw;
                run.Go(seconds, act, now =>
                {
                    frame++;
                    // After a stop the cat turns around and may pass the click, but not for long.
                    var turns = seconds > 10 && MathF.Abs(MathF.Sin(now.Yaw) - MathF.Sin(yaw)) + MathF.Abs(MathF.Cos(now.Yaw) - MathF.Cos(yaw)) > 0.01f;
                    yaw = now.Yaw;
                    if (turns)
                    {
                        turning = IsCovered(now, run.Pointer) ? turning + 1 : 0;
                        longest = Math.Max(longest, turning);
                        return;
                    }
                    turning = 0;
                    if (frame % (seconds > 10 ? 40 : 6) != 0) return;
                    seen++;
                    if (IsCovered(now, run.Pointer)) covered++;
                });
            }
            output.WriteLine($"{body} {name}: {covered} of {seen}, while it turns at most {longest} frames");
            if (covered > allowed || longest > 8) trouble.Add($"{name}: {covered} of {seen}, {longest} frames");
        }

        foreach (var mode in (Mode[])[Mode.Purr, Mode.Dizzy, Mode.Stretch])
        {
            var covered = 0;
            foreach (var x in (double[])[Way, -Way])
            {
                var run = new Run(coat.Physique!);
                run.Line(x, 0, 0.5);
                run.Go(0.4);
                run.Play(mode);
                var frame = 0;
                run.Go(1.3, each: now => covered += ++frame % 6 == 0 && IsCovered(now, run.Pointer) ? 1 : 0);
            }
            if (covered > 0) trouble.Add($"{mode}: {covered}");
        }
        Assert.Empty(trouble);

        // The cat itself, not its white edge, within two points around the click.
        bool IsCovered(CatFrame now, D2 pointer)
        {
            var rig = Rig.Build(now.Pose, now.Yaw, coat, new RigView(new Vector2(Side), Span / Side, (float)(0.95 / Unit), (float)(1.9 / Unit), 0));
            renderer.Draw(picture.Target, Side, Side, rig, coat);
            var pixels = picture.Read();
            int x = (int)(((pointer.X - now.Root.X) / Unit / Span + 0.5) * Side), y = (int)((0.5 - ((pointer.Y - now.Root.Y) / Unit - Rig.CanvasCenter.Y) / Span) * Side);
            for (var dy = -2; dy <= 2; dy++)
                for (var dx = -2; dx <= 2; dx++)
                    if (dx * dx + dy * dy <= 4 && x + dx is >= 0 and < Side && y + dy is >= 0 and < Side && pixels[((y + dy) * Side + x + dx) * 4 + 3] > 0.6 * 255) return true;
            return false;
        }
    }

    // ---- The paw reaches the click ----

    [Theory]
    [MemberData(nameof(Bodies))]
    public void One_short_click_is_touched_by_the_paw(string body)
    {
        var coat = CoatOf(body);
        foreach (var hz in (double[])[30, 60, 120])
        {
            foreach (var isLeft in (bool[])[true, false])
            {
                double worst = 0, shortest = double.MaxValue;
                foreach (var direction in Directions)
                {
                    var run = new Run(coat.Physique!, hz);
                    run.Line(Math.Cos(direction) * Way, Math.Sin(direction) * Way, 0.5);
                    run.Go(0.4);
                    double nearest = double.MaxValue, touched = 0;
                    run.Go(0.5, (t, f) => t > 0 ? f : isLeft ? f with { Left = true } : f with { Right = true }, now =>
                    {
                        var far = FromPaw(now, run.Pointer, isLeft ? 16 : 19);
                        nearest = Math.Min(nearest, far);
                        if (far < Math.Max(4, Unit * 0.044)) touched += 1 / hz;
                    });
                    (worst, shortest) = (Math.Max(worst, nearest), Math.Min(shortest, touched));
                }
                output.WriteLine($"{body} {hz} Hz {(isLeft ? "left" : "right")}: at most {worst:0.00} points away, touches for {shortest * 1000:0} ms");
                Assert.True(worst < 3 && shortest > 0.06, $"{hz} Hz, left {isLeft}: {worst:0.00} points away, {shortest * 1000:0} ms");
            }
        }

        double FromPaw(CatFrame now, D2 pointer, int uniform)
        {
            var u = Rig.Build(now.Pose, now.Yaw, coat, new RigView(Vector2.One, 1, 0, 0, 0)).Uniforms;
            var tip = Xyz(u[uniform]) + new Vector3(0.022f, 0, 0) - Xyz(u[5]);
            var on = Rig.Project(new Vector3(Vector3.Dot(Xyz(u[2]), tip), Vector3.Dot(Xyz(u[3]), tip), Vector3.Dot(Xyz(u[4]), tip)));
            return new D2(on.X - (pointer.X - now.Root.X) / Unit, on.Y - (pointer.Y - now.Root.Y) / Unit).Length * Unit;
        }
    }

    // ---- Turning ----

    /// <summary>Walking in a circle, the cat turns all the time and never suddenly, also where it shows its back.</summary>
    [Theory]
    [InlineData(4)]
    [InlineData(-4)]
    [InlineData(8)]
    public void Walking_in_a_circle_turns_the_cat_evenly(double secondsForOneRound)
    {
        const double radius = 260;
        var run = new Run(new Physique());
        run.Go(0.2);
        var middle = run.Pointer - new D2(radius, 0);
        var last = float.NaN;
        double fastest = 0, back = 0, walked = 0;
        run.Go(Math.Abs(secondsForOneRound) * 2.5, (t, f) =>
        {
            var a = t / secondsForOneRound * Math.Tau;
            return f with { Pointer = middle + new D2(Math.Cos(a), Math.Sin(a)) * radius };
        }, now =>
        {
            // Setting off, the cat turns around first, and that is quick.
            if ((walked += 1 / 60.0) > Math.Abs(secondsForOneRound)) fastest = Math.Max(fastest, Math.Abs(Maths.WrapPi(now.Yaw - last)) * 60);
            last = now.Yaw;
            // Between 62 and 90 degrees there was nothing before: the cat jumped over it.
            if (MathF.Sin(now.Yaw) is > 0.90f and < 0.99f) back += 1 / 60.0;
        });
        output.WriteLine($"{secondsForOneRound} s: at most {fastest:0.0} radians a second, {back:0.00} s nearly from behind");
        Assert.True(fastest < 4.2, $"{fastest:0.0} radians a second");
        Assert.True(back > Math.Abs(secondsForOneRound) * 0.25, $"{back:0.00} s");   // it was about half a second for any speed
    }

    // ---- Purring ----

    /// <summary>The cat turns around once and walks while it does: a foot on the ground stays there.</summary>
    [Theory]
    [MemberData(nameof(Bodies))]
    public void The_feet_do_not_slide_while_the_cat_purrs(string body)
    {
        var coat = CoatOf(body);
        int[] feet = [16, 19, 22, 25];
        var landed = new Vector3?[4];
        double slid = 0, closest = double.MaxValue, standing = Nearest(FeetAt(0).Places);
        var steps = 0;
        for (var i = 0; i <= 2.3 * 240; i++)
        {
            var (places, onGround) = FeetAt(i / 240f);
            closest = Math.Min(closest, Nearest(places));
            for (var k = 0; k < 4; k++)
            {
                if (!onGround[k])
                {
                    landed[k] = null;
                    continue;
                }
                if (landed[k] is null && i > 0) steps++;
                landed[k] ??= places[k];
                slid = Math.Max(slid, Flat(places[k] - landed[k]!.Value));
            }
        }
        output.WriteLine($"{body}: slides at most {slid:0.000}, feet at least {closest / standing:0%} as far apart as when it stands, {steps - 4} steps");
        Assert.True(slid <= 0.03, $"slides {slid:0.000}");
        Assert.True(closest >= standing * 0.85, $"two feet are only {closest / standing:0%} as far apart as when the cat stands");
        Assert.True(steps >= 4 * 6, $"only {steps} steps");

        (Vector3[] Places, bool[] OnGround) FeetAt(float t)
        {
            var pose = Anim.Purr(new AnimContext(), t);
            var rig = Rig.Build(pose, 0, coat, new RigView(Vector2.One, 1, 0, 0, 0));
            return ([.. feet.Select(rig.InWorld)], [.. new[] { pose.PawFL, pose.PawFR, pose.PawHL, pose.PawHR }.Select(p => p.Z < Anim.PawZ + 0.0005f)]);
        }

        static double Flat(Vector3 d) => new Vector2(d.X, d.Y).Length();

        static double Nearest(Vector3[] at) => Enumerable.Range(0, 4).SelectMany(a => Enumerable.Range(a + 1, 3 - a).Select(b => Flat(at[a] - at[b]))).Min();
    }

    private static Vector3 Xyz(Vector4 v) => new(v.X, v.Y, v.Z);
}
