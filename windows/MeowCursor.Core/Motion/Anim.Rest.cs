using System.Numerics;
using static MeowCursor.Core.Motion.Maths;
using static System.MathF;

namespace MeowCursor.Core.Motion;

/// <summary>What the cat does when the mouse rests, or while the system is busy.</summary>
internal static partial class Anim
{
    public static Pose Sit(in AnimContext c)
    {
        var p = Stand(c);
        var breath = Sin(c.Time * 2.0f);
        p.Hip = V(-0.17f, 0, 0.165f);
        p.Chest = V(0.06f, 0, 0.40f + breath * 0.006f);
        p.Head = V(0.15f, 0, 0.68f + breath * 0.008f);
        p.PawFL = V(0.17f, 0.06f, PawZ);
        p.PawFR = V(0.17f, -0.06f, PawZ);
        p.PawHL = V(0.05f, 0.135f, PawZ);
        p.PawHR = V(0.05f, -0.135f, PawZ);
        p.KneeUp = 1;
        p.Arch = 0.03f;
        p.TailPitch = -0.35f;
        p.TailCurl = 0.06f;
        p.TailYaw = c.Side * (0.75f + Sin(c.Time * 1.1f) * 0.10f);
        p.TailYawCurl = c.Side * (0.27f + Sin(c.Time * 1.1f - 0.8f) * 0.06f);
        var look = Sin(c.Time * 0.55f);
        p.HeadYaw = look * Abs(look) * 0.35f;
        p.HeadRoll = Sin(c.Time * 0.37f) * 0.05f;
        return p;
    }

    public static Pose Load(in AnimContext c)
    {
        var p = Sit(c);
        var a = c.Time * 4;
        p.HeadYaw = Cos(a) * 0.16f;
        p.HeadPitch = Sin(a) * 0.12f;
        p.LookY = Cos(a) * 0.012f;
        p.LookZ = Sin(a) * 0.012f;
        p.TailYaw = c.Side * (0.3f + Sin(c.Time * 5) * 0.40f);
        p.TailYawCurl = c.Side * (0.12f + Sin(c.Time * 5 - 0.9f) * 0.12f);
        return p;
    }

    /// <summary>Sits and licks a paw.</summary>
    public static Pose Groom(in AnimContext c, float t)
    {
        var p = Sit(c);
        var k = Smooth(0, 0.35f, t) * (1 - Smooth(2.6f, 2.95f, t));
        var lick = Sin(t * 13);
        var up = V(0.33f, 0.045f * c.Side, 0.54f + lick * 0.018f);
        if (c.Side > 0) p.PawFL = Mix(p.PawFL, up, k);
        else p.PawFR = Mix(p.PawFR, up, k);
        p.HeadPitch = (-0.30f + lick * 0.10f) * k;
        p.HeadYaw = 0.10f * k * c.Side;
        p.HeadRoll = 0.12f * k * c.Side;
        p.EyeOpen = Lerp(p.EyeOpen, 0, k);
        p.Mouth = k * (0.25f + 0.2f * lick);
        return p;
    }

    /// <summary>
    /// Belly on the ground, hind legs close to the body. The camera looks down, so legs that are too far out
    /// would seem to stand on lower ground.
    /// </summary>
    public static Pose Lie(in AnimContext c)
    {
        var p = Stand(c);
        var breath = Sin(c.Time * 1.7f);
        p.Hip = V(-0.21f, 0, 0.122f + breath * 0.003f);
        p.Chest = V(0.12f, 0, 0.128f + breath * 0.005f);
        p.Head = V(0.24f, 0, 0.36f + breath * 0.008f);
        p.PawFL = V(0.29f, 0.06f, PawZ);
        p.PawFR = V(0.29f, -0.06f, PawZ);
        p.PawHL = V(0.03f, 0.11f, PawZ);
        p.PawHR = V(0.03f, -0.11f, PawZ);
        p.KneeUp = 0.3f;
        p.Girth = 0.012f;
        p.TailPitch = -0.50f;   // down to the ground, or it would float
        p.TailCurl = 0.08f;
        p.TailYaw = 0.10f * c.Side;
        p.TailYawCurl = (0.10f + Sin(c.Time * 0.9f) * 0.05f) * c.Side;
        p.EyeOpen = Min(p.EyeOpen, 0.72f);
        return p;
    }

    /// <summary>The chin rests on the front paws.</summary>
    public static Pose Sleep(in AnimContext c)
    {
        var p = Lie(c);
        var breath = Sin(c.Time * 1.25f);
        var y = 0.02f * c.Side;
        p.Hip = V(-0.18f, y, 0.124f + breath * 0.004f);
        p.Chest = V(0.10f, y, 0.122f + breath * 0.005f);
        p.Head = V(0.25f, 0.05f * c.Side, 0.185f + breath * 0.006f);
        p.PawFL = V(0.33f, y + 0.06f, PawZ);
        p.PawFR = V(0.33f, y - 0.06f, PawZ);
        p.PawHL = V(0.01f, y + 0.10f, PawZ);
        p.PawHR = V(0.01f, y - 0.10f, PawZ);
        p.HeadPitch = -0.22f;
        p.HeadRoll = 0.16f * c.Side;
        p.Girth = 0.022f + breath * 0.004f;
        p.EyeOpen = 0;
        p.EarBack = 0.12f;
        p.TailYaw = 0.30f * c.Side;
        p.TailYawCurl = 0.46f * c.Side;
        return p;
    }

    /// <summary>After waking up: front down, bottom up, and a yawn.</summary>
    public static Pose Stretch(in AnimContext c, float t)
    {
        var s = Stand(c);
        var p = s with
        {
            Hip = V(-0.25f, 0, 0.43f),
            Chest = V(0.08f, 0, 0.20f),
            Head = V(0.27f, 0, 0.36f),
            HeadPitch = 0.22f,
            PawFL = V(0.42f, 0.085f, PawZ),
            PawFR = V(0.42f, -0.085f, PawZ),
            TailPitch = 1.35f,
            TailCurl = 0.02f,
            EyeOpen = 0,
            Arch = -0.05f,
            Mouth = 0.55f * Bump((t - 0.25f) / 0.7f),
        };
        return Pose.Mix(s, p, Smooth(0, 0.28f, t) * (1 - Smooth(1.05f, 1.35f, t)));
    }
}
