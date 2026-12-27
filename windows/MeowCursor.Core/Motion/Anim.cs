using System.Numerics;
using static MeowCursor.Core.Motion.Maths;
using static System.MathF;

namespace MeowCursor.Core.Motion;

/// <summary>What a motion needs to know about the outside.</summary>
public readonly record struct AnimContext
{
    public AnimContext() { }

    /// <summary>Runs all the time, for breathing and the tail.</summary>
    public float Time { get; init; }

    /// <summary>Phase of the steps, 1 is one full cycle.</summary>
    public float Gait { get; init; }

    /// <summary>0 walks, 1 runs.</summary>
    public float Run { get; init; }

    /// <summary>0 stands, 1 moves.</summary>
    public float Moving { get; init; }

    /// <summary>The angle added up while rolling.</summary>
    public float Spin { get; init; }

    /// <summary>The click in the cat's own coordinates.</summary>
    public Vector3 Target { get; init; } = new(0.55f, 0, 0.1f);

    /// <summary>1 while the button is held, back to 0 after that.</summary>
    public float Press { get; init; }
    public float Blink { get; init; }

    /// <summary>The side the viewer sees: 1 left, -1 right. Tail, lying and grooming happen there.</summary>
    public float Side { get; init; } = 1;
}

/// <summary>Every motion is a function from time to <see cref="Pose"/>. The numbers are those of Animations.swift.</summary>
public static partial class Anim
{
    /// <summary>Height of a paw that stands on the ground.</summary>
    public const float PawZ = 0.045f;

    private static Vector3 V(float x, float y, float z) => new(x, y, z);

    public static Pose Stand(in AnimContext c)
    {
        var breath = Sin(c.Time * 2.2f);
        return new Pose
        {
            Hip = V(-0.25f, 0, 0.385f + breath * 0.003f),
            Chest = V(0.15f, 0, 0.40f + breath * 0.006f),
            Head = V(0.31f, 0, 0.66f + breath * 0.007f),
            PawFL = V(0.18f, 0.075f, PawZ),
            PawFR = V(0.18f, -0.075f, PawZ),
            PawHL = V(-0.27f, 0.085f, PawZ),
            PawHR = V(-0.27f, -0.085f, PawZ),
            TailPitch = 0.75f + Sin(c.Time * 1.3f) * 0.06f,
            TailCurl = 0.10f + Sin(c.Time * 1.3f + 0.8f) * 0.05f,
            TailYaw = Sin(c.Time * 1.7f) * 0.12f,
            TailYawCurl = Sin(c.Time * 1.7f - 0.7f) * 0.08f,
            EyeOpen = 1 - c.Blink,
        };
    }

    public static Pose Move(in AnimContext c)
    {
        var s = Stand(c);
        return c.Moving <= 0.001f ? s : Pose.Mix(s, Pose.Mix(Walk(c, s), Run(c, s), c.Run), c.Moving);
    }

    /// <summary>One foot: on the ground it slides back under the body, in the air it swings forward.</summary>
    private static Vector3 Foot(float phase, float stride, float lift, float stance)
    {
        var f = phase - Floor(phase);
        if (f < stance) return V(Lerp(stride, -stride, f / stance), 0, 0);
        var k = (f - stance) / (1 - stance);
        return V(Lerp(-stride, stride, k * k * (3 - 2 * k)), 0, Sin(k * PI) * lift);
    }

    private static Pose Walk(in AnimContext c, Pose s)
    {
        var gait = c.Gait;
        Vector3 Step(Vector3 from, float offset) => from + Foot(gait + offset, stride: 0.125f, lift: 0.085f, stance: 0.6f);
        var a = gait * Tau;
        return s with
        {
            PawHL = Step(s.PawHL, 0),
            PawFL = Step(s.PawFL, 0.25f),
            PawHR = Step(s.PawHR, 0.5f),
            PawFR = Step(s.PawFR, 0.75f),
            Hip = s.Hip + V(0, Sin(a) * 0.012f, Cos(a * 2) * 0.010f),
            Chest = s.Chest + V(0, -Sin(a) * 0.012f, Cos(a * 2 + 1.2f) * 0.010f),
            Head = s.Head + V(Cos(a * 2) * 0.008f, -Sin(a) * 0.006f, Cos(a * 2 + 1.6f) * 0.012f - 0.01f),
            TailPitch = 0.95f,
            TailCurl = 0.09f + Sin(a) * 0.03f,
            TailYaw = Sin(a) * 0.16f,
            TailYawCurl = Sin(a - 0.9f) * 0.07f,
        };
    }

    private static Pose Run(in AnimContext c, Pose s)
    {
        var gait = c.Gait;
        Vector3 Step(Vector3 from, float offset) => from + Foot(gait + offset, stride: 0.23f, lift: 0.13f, stance: 0.42f);
        var a = gait * Tau;
        var reach = Sin(a + 0.6f);
        return s with
        {
            PawHL = Step(s.PawHL, 0),
            PawHR = Step(s.PawHR, 0.1f),
            PawFL = Step(s.PawFL, 0.52f),
            PawFR = Step(s.PawFR, 0.62f),
            Hip = s.Hip + V(-0.03f * reach - 0.02f, 0, 0.035f * Sin(a + 2.2f) - 0.03f),
            Chest = s.Chest + V(0.05f * reach + 0.02f, 0, 0.035f * Sin(a - 0.9f) - 0.04f),
            Head = s.Head + V(0.05f * reach + 0.07f, 0, 0.025f * Sin(a - 1.4f) - 0.10f),
            Arch = -0.05f * reach,
            Lift = Max(0, Sin(a + 1.2f)) * 0.05f,
            EarBack = 0.55f,
            TailPitch = 0.25f + Sin(a) * 0.12f,
            TailCurl = 0.03f - Sin(a + 0.6f) * 0.05f,
            TailYaw = 0,
            TailYawCurl = 0,
        };
    }

    /// <summary>One paw on the click, for as long as the button is held. Stands up when the click is high up.</summary>
    public static Pose Paw(in AnimContext c, float t, bool left)
    {
        var p = Move(c);
        float k = Smooth(0, 0.06f, t) * c.Press, side = left ? 1 : -1;
        float up = Smooth(0.45f, 0.85f, c.Target.Z), low = 1 - up;
        var far = Clamp01((c.Target.X - 0.45f) / 0.3f) * low;
        Vector3 rest = left ? p.PawFL : p.PawFR, other = left ? p.PawFR : p.PawFL;
        p.Hip = Mix(p.Hip, V(-0.12f, 0, 0.32f), up * k) + V(0.03f * far, 0, 0.01f * low) * k;
        p.Chest = Mix(p.Chest, V(0.05f, 0, 0.62f), up * k) + V(0.05f + 0.05f * far, side * 0.01f, -0.03f - 0.04f * far) * (k * low);
        p.Head = Mix(p.Head, V(0.06f, -side * 0.05f, 0.84f), up * k) + V(0.05f + 0.03f * far, -side * 0.03f, -0.05f - 0.03f * far) * (k * low);
        var hit = rest + (c.Target - rest) * k + V(-0.02f, 0, 0.10f) * Bump(t / 0.09f);
        var idle = Mix(other, V(0.20f, -side * 0.08f, 0.50f), up * k);
        (p.PawFL, p.PawFR) = left ? (hit, idle) : (idle, hit);
        p.Pin = k;
        p.HeadYaw = side * 0.10f * k;
        p.HeadPitch = (0.25f * up - 0.12f * low) * k;
        p.HeadRoll = -side * 0.06f * k;
        p.TailPitch = Lerp(p.TailPitch, 0.25f, up * k);
        p.TailCurl = 0.10f + Sin(t * 16) * 0.05f;
        return p;
    }

    /// <summary>The middle button: up on the hind legs with both paws in the air.</summary>
    public static Pose Both(in AnimContext c, float t)
    {
        var p = Stand(c);
        float k = Smooth(0, 0.12f, t), wave = Sin(t * 11) * 0.02f;
        p.Hip = Mix(p.Hip, V(-0.12f, 0, 0.30f), k);
        p.Chest = Mix(p.Chest, V(0.02f, 0, 0.60f), k);
        p.Head = Mix(p.Head, V(0.09f, 0, 0.87f), k);
        p.PawFL = Mix(p.PawFL, V(0.22f, 0.31f, 0.76f + wave), k);
        p.PawFR = Mix(p.PawFR, V(0.22f, -0.31f, 0.76f - wave), k);
        p.PawHL = V(-0.08f, 0.10f, PawZ);
        p.PawHR = V(-0.08f, -0.10f, PawZ);
        p.TailPitch = Lerp(p.TailPitch, 0.15f, k);
        p.Lift = Bump(t / 0.22f) * 0.06f;
        return p;
    }

    /// <summary>Dragging: both front paws on top of the ball of yarn, pushing.</summary>
    public static Pose Drag(in AnimContext c)
    {
        var p = Move(c);
        var w = Sin(c.Time * 7) * 0.04f;
        p.Chest = V(0.13f, 0, 0.31f);
        p.Hip = V(-0.23f, w * 0.4f, 0.40f);
        p.Head = V(0.22f, 0, 0.55f);
        p.HeadPitch = -0.15f;
        p.PawFL = c.Target + V(-0.07f, 0.08f, 0.17f + w * 0.4f);
        p.PawFR = c.Target + V(-0.07f, -0.08f, 0.17f - w * 0.4f);
        p.Pin = 1;
        p.TailPitch = 1.15f;
        p.TailYaw = Sin(c.Time * 6) * 0.35f;
        p.TailYawCurl = Sin(c.Time * 6 - 1) * 0.08f;
        p.EarBack = 0;
        p.Lift = 0;
        p.Arch = -0.03f;
        return p;
    }

    /// <summary>The wheel: a ball that rolls around the centre of <see cref="Rig"/>, tail and ears tucked in.</summary>
    public static Pose Roll(in AnimContext c) => new()
    {
        Hip = V(-0.05f, 0, 0.25f),
        Chest = V(0.05f, 0, 0.29f),
        Girth = 0.13f,
        Arch = 0.02f,
        Head = V(0.10f, 0, 0.19f),
        HeadPitch = 0.25f,
        PawFL = V(0.15f, 0.10f, 0.085f),
        PawFR = V(0.15f, -0.10f, 0.085f),
        PawHL = V(0, 0.11f, 0.045f),
        PawHR = V(0, -0.11f, 0.045f),
        KneeUp = 1,
        EarBack = 0.65f,
        EyeOpen = 1,
        TailPitch = -1.32f,
        TailCurl = -0.46f,
        Lift = 0.03f,
        Pitch = c.Spin,
    };

    public static Pose Meow(in AnimContext c, float t)
    {
        var p = Move(c);
        var k = Smooth(0, 0.10f, t) * (1 - Smooth(0.62f, 0.8f, t));
        p.HeadPitch += 0.28f * k;
        p.Head += V(0.01f, 0, 0.02f) * k;
        p.Mouth = k;
        p.EyeOpen = Lerp(p.EyeOpen, 0.55f, k);
        return p;
    }

    /// <summary>A gentle shake: purrs with closed eyes and walks around on the spot once.</summary>
    public static Pose Purr(in AnimContext c, float t)
    {
        var p = Stand(c);
        var w = Sin(t * 38) * 0.006f;
        p.Hip += V(0, w, 0);
        p.Chest -= V(0, w, 0);
        p.Head += V(0, w, 0);
        p.EyeHappy = Smooth(0, 0.15f, t);
        p.HeadPitch = 0.10f;
        p.HeadRoll = Sin(t * 5) * 0.13f;
        p.TailPitch = 1.30f;
        p.TailCurl = 0.05f;
        p.TailYaw = Sin(t * 7) * 0.20f;
        p.Yaw = Smooth(0.35f, 1.95f, t) * Tau;

        // It looks where it goes, and the body sways a little with every step.
        float k = Smooth(0.25f, 0.6f, t) * (1 - Smooth(1.65f, 2.0f, t)), steps = p.Yaw / Tau * TurnSteps;
        p.HeadYaw = 0.38f * k;
        p.TailYaw += 0.35f * k;
        var bob = Cos(steps * Tau * 2) * 0.008f * k;
        p.Hip += V(0, 0, bob);
        p.Chest += V(0, 0.025f * k, -bob);
        p.Head += V(0, 0.045f * k, -bob * 0.8f);
        (p.PawFL, p.PawTurnFL) = StepAround(p.PawFL, steps, 0);
        (p.PawFR, p.PawTurnFR) = StepAround(p.PawFR, steps, 0.2f);
        (p.PawHR, p.PawTurnHR) = StepAround(p.PawHR, steps, 0.4f);
        (p.PawHL, p.PawTurnHL) = StepAround(p.PawHL, steps, 0.6f);
        return p;
    }

    /// <summary>So many steps every paw takes for one turn.</summary>
    private const int TurnSteps = 6;

    /// <summary>
    /// One paw of a cat that turns on the spot. On the ground it stays where it is while the body goes on; then it is lifted and
    /// put down as far ahead as the body will turn until the next step.
    /// </summary>
    /// <param name="paw">Where the paw is when the cat stands.</param>
    /// <param name="steps">How far the body has turned, in steps.</param>
    /// <param name="late">How much later than the first paw this one is, in steps.</param>
    /// <returns>Where the paw is, and how far it is turned against the body.</returns>
    private static (Vector3 Paw, float Turn) StepAround(Vector3 paw, float steps, float late)
    {
        const float swing = 0.4f;
        var i = (int)Floor(steps - late);
        float f = Clamp01((steps - late - i) / swing), k = f * f * (3 - 2 * f);
        // Where the paw stands after so many steps. The first and the last one are only half as long, so it ends as it began.
        float Planted(int n) => n <= 0 ? 0 : n >= TurnSteps ? TurnSteps : n - 1 + late + swing / 2 + 0.5f;
        // The feet go a little wider, or they would step on each other.
        float Wide(int n) => n <= 0 || n >= TurnSteps ? 1 : 1.35f;
        var up = i < 0 || i >= TurnSteps ? 0 : Sin(f * PI) * 0.075f;
        return (new Vector3(paw.X, paw.Y * Lerp(Wide(i), Wide(i + 1), k), paw.Z + up), (Lerp(Planted(i), Planted(i + 1), k) - steps) / TurnSteps * Tau);
    }

    /// <summary>A hard shake: two turns, falls over with twitching legs, gets up again.</summary>
    public static Pose Dizzy(in AnimContext c, float t)
    {
        var p = Stand(c);
        float up = Smooth(2.3f, 2.6f, t), k = Smooth(0.55f, 0.80f, t) * (1 - up);
        p.Yaw = Smooth(0, 0.65f, t) * Tau * 2;
        p.Dizzy = Smooth(0.1f, 0.3f, t) * (1 - up);
        p.EyeOpen = 1;
        p.EarBack = 0.15f * (1 - up);
        p.HeadRoll = Sin(t * 20) * 0.12f * Smooth(0, 0.2f, t) * (1 - k);

        var fallen = p;
        var twitch = Sin(t * 15) * 0.02f;
        fallen.Hip = V(-0.18f, 0, 0.20f);
        fallen.Chest = V(0.10f, 0, 0.20f);
        fallen.Head = V(0.29f, 0, 0.27f);
        fallen.HeadPitch = -0.70f + Sin(t * 3) * 0.06f;
        fallen.HeadYaw = 0.12f * c.Side;
        fallen.HeadRoll = 0;
        Vector3 near = V(0.24f, 0.10f * c.Side, -0.08f + twitch), far = V(0.18f, -0.08f * c.Side, -0.06f - twitch);
        (fallen.PawFL, fallen.PawFR) = c.Side > 0 ? (near, far) : (far, near);
        fallen.PawHL = V(-0.16f, 0.11f, -0.10f - twitch);
        fallen.PawHR = V(-0.20f, -0.11f, -0.08f + twitch);
        fallen.Roll = 1.95f * c.Side;
        fallen.Lift = -0.05f;
        fallen.TailPitch = 0.1f;
        fallen.TailCurl = 0;
        fallen.TailYaw = 0.35f * c.Side;
        fallen.TailYawCurl = (0.12f + Sin(t * 6) * 0.05f) * c.Side;
        fallen.Mouth = 0.25f;
        return Pose.Mix(p, fallen, k);
    }
}
