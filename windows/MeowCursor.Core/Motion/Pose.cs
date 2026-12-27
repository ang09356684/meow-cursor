using System.Numerics;
using System.Runtime.CompilerServices;

namespace MeowCursor.Core.Motion;

/// <summary>
/// One posture of the cat as a row of numbers, so that any two can be subtracted, added and blended.
/// +x is forward, +y is the cat's left, +z is up, the ground is z = 0, and 1 is about the height of the standing cat.
/// This is a value: assigning it makes a copy. The numbering is the one of Pose.swift.
/// </summary>
public struct Pose
{
    public const int Count = 47;

    [InlineArray(Count)]
    private struct Values
    {
        private float first;
    }

    private Values v;

    public float this[int i]
    {
        readonly get => v[i];
        set => v[i] = value;
    }

    public Vector3 Hip { readonly get => Get(0); set => Set(0, value); }
    public Vector3 Chest { readonly get => Get(3); set => Set(3, value); }
    public Vector3 Head { readonly get => Get(6); set => Set(6, value); }

    // F front, H hind, L and R the cat's own left and right
    public Vector3 PawFL { readonly get => Get(9); set => Set(9, value); }
    public Vector3 PawFR { readonly get => Get(12); set => Set(12, value); }
    public Vector3 PawHL { readonly get => Get(15); set => Set(15, value); }
    public Vector3 PawHR { readonly get => Get(18); set => Set(18, value); }

    /// <summary>+ turns left.</summary>
    public float HeadYaw { readonly get => v[21]; set => v[21] = value; }

    /// <summary>+ looks up.</summary>
    public float HeadPitch { readonly get => v[22]; set => v[22] = value; }
    public float HeadRoll { readonly get => v[23]; set => v[23] = value; }

    // The tail: angle at the root, and how much every segment adds.
    public float TailPitch { readonly get => v[24]; set => v[24] = value; }
    public float TailCurl { readonly get => v[25]; set => v[25] = value; }
    public float TailYaw { readonly get => v[26]; set => v[26] = value; }
    public float TailYawCurl { readonly get => v[27]; set => v[27] = value; }

    public float EyeOpen { readonly get => v[28]; set => v[28] = value; }
    public float EyeHappy { readonly get => v[29]; set => v[29] = value; }
    public float Mouth { readonly get => v[30]; set => v[30] = value; }
    public float EarBack { readonly get => v[31]; set => v[31] = value; }
    public float LookY { readonly get => v[32]; set => v[32] = value; }
    public float LookZ { readonly get => v[33]; set => v[33] = value; }
    public float Dizzy { readonly get => v[34]; set => v[34] = value; }

    // The whole cat: height above the ground, onto its side, head over heels, around on the spot.
    public float Lift { readonly get => v[35]; set => v[35] = value; }
    public float Roll { readonly get => v[36]; set => v[36] = value; }
    public float Pitch { readonly get => v[37]; set => v[37] = value; }
    public float Yaw { readonly get => v[38]; set => v[38] = value; }

    /// <summary>+ arches the back, - lowers it.</summary>
    public float Arch { readonly get => v[39]; set => v[39] = value; }

    /// <summary>How much the hind knees point up, for sitting and lying.</summary>
    public float KneeUp { readonly get => v[40]; set => v[40] = value; }
    public float Girth { readonly get => v[41]; set => v[41] = value; }

    /// <summary>1 = the front paws stay where they are (on the click, on the yarn) whatever the body shape is.</summary>
    public float Pin { readonly get => v[42]; set => v[42] = value; }

    // How far each paw is ahead of the body while the cat turns on the spot, as an angle around its middle.
    public float PawTurnFL { readonly get => v[43]; set => v[43] = value; }
    public float PawTurnFR { readonly get => v[44]; set => v[44] = value; }
    public float PawTurnHL { readonly get => v[45]; set => v[45] = value; }
    public float PawTurnHR { readonly get => v[46]; set => v[46] = value; }

    public static Pose operator +(Pose a, Pose b)
    {
        for (var i = 0; i < Count; i++) a.v[i] += b.v[i];
        return a;
    }

    public static Pose operator -(Pose a, Pose b)
    {
        for (var i = 0; i < Count; i++) a.v[i] -= b.v[i];
        return a;
    }

    public static Pose operator *(Pose a, float k)
    {
        for (var i = 0; i < Count; i++) a.v[i] *= k;
        return a;
    }

    public static Pose Mix(Pose a, Pose b, float t) => a + (b - a) * t;

    private readonly Vector3 Get(int i) => new(v[i], v[i + 1], v[i + 2]);

    private void Set(int i, Vector3 n) => (v[i], v[i + 1], v[i + 2]) = (n.X, n.Y, n.Z);
}
