using System.Numerics;
using static MeowCursor.Core.Motion.Maths;
using static System.MathF;

namespace MeowCursor.Core.Motion;

/// <summary>
/// Finds the neck in the finished joints and puts a collar with a bell around it, the same way for every pose and every body.
/// A cat without a collar does not get any of these numbers. Port of Collar in Rig.swift.
/// </summary>
internal static class Collar
{
    /// <summary>The first number, and how many there are: colour, ball around the head, neck, bell, opening of the bell, bounds, colour of the bell.</summary>
    public const int First = 55, Count = 7;

    private const float HalfWidth = 0.020f, Thickness = 0.015f, BellSize = 0.036f;

    /// <summary>How far from the middle of the head, and how far the bell goes to the side while the cat lies, as an angle.</summary>
    private const float FromHead = 0.24f, Slide = 1.2f;
    private const int Points = 8, Steps = 12, BellSteps = 8;

    /// <param name="u">The joints. The collar is written behind them.</param>
    /// <param name="colour">The colour of the collar.</param>
    /// <param name="gold">The colour of the bell, or null without one.</param>
    /// <param name="curl">How curled up the cat is: 0.12 when it lies, more than 0.18 when it sleeps, 1 as a ball.</param>
    /// <param name="upright">0 when the cat rolls or lies on its side.</param>
    /// <param name="viewer">The direction to the viewer.</param>
    /// <returns>False when there is no neck to put it on.</returns>
    public static bool Put(Vector4[] u, Vector3 colour, Vector3? gold, float curl, float upright, Vector3 viewer)
    {
        // The chin of a sleeping cat covers the bell, and a ball has no neck. Both get smaller first, or they would vanish suddenly.
        float shown = 1 - Smooth(0.3f, 0.5f, curl), hung = 1 - Smooth(0.13f, 0.17f, curl);
        if (shown <= 0) return false;
        var hasBell = gold is not null && hung > 0;
        var trunk = new Trunk(u);
        var big = u[52].X;
        float size = 0.5f + 0.5f * big, half = HalfWidth * size * shown, thick = Thickness * size * shown, bell = BellSize * size * hung;
        // The collar lies on a large ball around the head: it is the ring where that ball meets the body.
        var ring = new Ring(trunk, trunk.Head, Normalize(trunk.Head - trunk.Low + new Vector3(0, 0, 1e-4f)), FromHead * big);
        var (middle, reach) = ring.Bounds();

        // Usually at the throat. While the cat lies it would be in the ground, so it goes to the side that can be seen.
        var side = ring.Front;
        var at = ring.Hang(side, half, thick, bell);
        var flat = upright * (1 - Smooth(bell * 0.9f, bell * 3.2f, at.Z));
        if (hasBell && flat > 0)
        {
            side = ring.Towards(flat * Slide * Math.Clamp(Vector3.Dot(viewer, ring.Side) * 3, -1, 1));
            at = ring.Hang(side, half, thick, bell);
        }
        u[55] = new Vector4(colour, hasBell ? 2 : 1);
        u[56] = new Vector4(ring.Head, ring.Far);
        u[57] = new Vector4(ring.Neck, half);
        u[58] = new Vector4(at, bell);
        u[59] = new Vector4(Normalize(side + viewer * 0.9f), thick);   // turned to the viewer a little, so the opening can be seen from any side
        u[60] = new Vector4(middle, reach + thick + half);
        u[61] = new Vector4(gold ?? colour, 0);
        return true;
    }

    /// <summary>The circle around the neck.</summary>
    private readonly struct Ring(Trunk trunk, Vector3 head, Vector3 neck, float far)
    {
        public Vector3 Head { get; } = head;
        public Vector3 Neck { get; } = neck;
        public float Far { get; } = far;
        public Vector3 Front { get; } = Normalize(Vector3.Cross(Vector3.UnitY, neck));
        public Vector3 Side { get; } = Vector3.Cross(neck, Normalize(Vector3.Cross(Vector3.UnitY, neck)));

        public Vector3 Towards(float angle) => Front * Cos(angle) + Side * Sin(angle);

        private Vector3 On(Vector3 side, float angle) => side * Sin(angle) - Neck * Cos(angle);

        /// <summary>Walks from inside of the neck to one side until the skin is reached.</summary>
        private float Edge(Vector3 side)
        {
            float angle = 0;
            for (var i = 0; i < Steps; i++) angle = Min(2.6f, angle - trunk.Distance(Head + On(side, angle) * Far) / Far);
            return angle;
        }

        public (Vector3 Middle, float Reach) Bounds()
        {
            Span<Vector3> points = stackalloc Vector3[Points];
            var sum = Vector3.Zero;
            for (var i = 0; i < Points; i++)
            {
                var side = Towards(i * Tau / Points);
                sum += points[i] = Head + On(side, Edge(side)) * Far;
            }
            var middle = sum / Points;
            float reach = 0;
            foreach (var point in points) reach = Max(reach, (point - middle).Length());
            return (middle, reach);
        }

        /// <summary>Where the bell is when it hangs on one side, at the lower edge of the collar.</summary>
        public Vector3 Hang(Vector3 side, float half, float thick, float bell)
        {
            var angle = Edge(side);
            var at = Head + On(side, angle) * (Far + half * 0.4f + bell * 0.55f);
            var away = Normalize(side * Cos(angle) + Neck * Sin(angle));
            for (var i = 0; i < BellSteps; i++) at += away * (thick * 0.5f + bell * 0.6f - trunk.Distance(at));
            return at;
        }
    }

    /// <summary>Back, neck and shoulders. The same as dSpine and dUnder in the shader.</summary>
    private readonly struct Trunk
    {
        private readonly Vector4[] u;
        private readonly Vector3 top;
        private readonly float neckThick;

        public Trunk(Vector4[] u)
        {
            this.u = u;
            neckThick = u[53].Z;
            top = Head - (At(10) + At(12)) * (0.07f * u[52].X);
        }

        public Vector3 Head => At(9);
        public Vector3 Low => At(8);

        public float Distance(Vector3 p)
        {
            var torso = Melt(Melt(Bone(p, 6), Bone(p, 7), 0.05f), Capsule(p, Low, 0.098f * neckThick, top, 0.086f * neckThick).Far, 0.08f);
            var body = torso;
            for (var i = 14; i <= 17; i += 3) body = Min(body, Melt(torso, Melt(Bone(p, i), Bone(p, i + 1), 0.03f), 0.05f));
            return Max(body, torso - 0.045f);
        }

        private Vector3 At(int i) => new(u[i].X, u[i].Y, u[i].Z);

        private float Bone(Vector3 p, int i) => Capsule(p, At(i), u[i].W, At(i + 1), u[i + 1].W).Far;
    }
}
