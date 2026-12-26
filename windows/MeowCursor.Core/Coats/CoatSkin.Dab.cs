using System.Numerics;
using MeowCursor.Core.Motion;

namespace MeowCursor.Core.Coats;

/// <summary>One dab of the brush on the texture of one body part, as a closed outline in texture pixels.</summary>
public readonly record struct CoatDab(int Part, D2[] Ring);

/// <summary>Turns a round dab on the surface into outlines on the textures. They look bent there, and round on the cat.</summary>
public sealed partial class CoatSkin
{
    private const int Corners = 28;
    private const float Degrees = 180 / MathF.PI, WrapsAround = 150;

    /// <summary>One dab reaches every body part it touches.</summary>
    /// <param name="p">Where, from <see cref="Hit"/>.</param>
    /// <param name="r">The radius in units.</param>
    public IReadOnlyList<CoatDab> Dab(Vector3 p, float r)
    {
        var side = Ear(p, 0) < Ear(p, 1) ? 0 : 1;
        float ear = Ear(p, side), skull = Skull(p);
        var spot = EarSpot(p, side);
        // The inside of the ear has a colour of its own. No patch can cover it.
        if (ear < skull && ear < 0.01f && spot.IsInner) return [];

        var tail = Tail(p);
        var brush = new Brush(p, r);
        var torso = (Rear: Bone(p, 6), Front: Bone(p, 7), Neck: Neck(p));
        var legs = Enumerable.Range(0, 4).Select(i => new LegAt(Bone(p, 14 + i * 3), Bone(p, 15 + i * 3), Toe(p, i))).ToArray();
        // Where two parts meet, the surface swells and is a little away from both. The nearest one counts as touched, or a
        // very fine brush could not paint there.
        var nearest = Math.Min(Math.Min(torso.Rear.Far, Math.Min(torso.Front.Far, torso.Neck.Far)), Math.Min(Math.Min(skull, ear), Math.Min(tail.Far, legs.Min(l => l.Nearest))));
        brush.Swell = Math.Max(0, nearest);

        DabTorso(brush, torso.Rear, torso.Front, torso.Neck);
        for (var i = 0; i < 4; i++) DabLeg(brush, i, legs[i]);
        if (brush.Reach(tail.Far) is { } onTail)
        {
            // The tail only knows front and back, so a dab goes all the way around.
            var length = Enumerable.Range(0, 7).Sum(i => (At(27 + i) - At(26 + i)).Length());
            brush.PutBand(6, tail.Along, onTail / Math.Max(length, 1e-3f), float.MinValue, float.MaxValue);
        }
        if (brush.Reach(skull) is { } onSkull) DabHead(brush, onSkull);
        if (brush.Reach(ear) is { } onEar)
            brush.Put(7 + side, Ring(a => new Vector2(spot.Along + MathF.Cos(a) * onEar / spot.Height, spot.Across + MathF.Sin(a) * onEar / spot.Width)));
        return brush.Dabs;
    }

    private readonly record struct LegAt((float Far, float Along) Upper, (float Far, float Along) Lower, float Toe)
    {
        public float Nearest => Math.Min(Toe, Math.Min(Upper.Far, Lower.Far));
    }

    private void DabTorso(Brush brush, (float Far, float Along) rear, (float Far, float Along) front, (float Far, float Along) neck)
    {
        var p = brush.At;
        // The neck starts at 1 and does not continue the back, so it is painted on its own.
        Vector3 Axis(int i) => Vector3.Normalize(At(i + 1) - At(i) + new Vector3(1e-4f, 0, 0));
        Vector3 back = Axis(6), chest = Axis(7), up = Axis(8);
        float pastRump = Vector3.Dot(At(6) - p, back), pastChest = Vector3.Dot(p - At(8), chest), underNeck = Vector3.Dot(At(8) - p, up);
        if (brush.Reach(Math.Min(rear.Far, front.Far)) is { } k)
        {
            var isRear = rear.Far < front.Far;
            var i = isRear ? 6 : 7;
            var around = Around(p - At(i), isRear ? back : chest);
            brush.Wrap(0, isRear ? rear.Along * 0.5f : 0.5f + front.Along * 0.5f, around, (At(i + 1) - At(i)).Length() * 2, k, -0.005f, 1, isRear ? pastRump : pastChest);
            if (isRear && pastRump > -k)
            {
                brush.Ball(0, At(6), k, (-0.1f, 0), q =>
                {
                    var s = Vector3.Dot(Vector3.Normalize(At(6) - q), back);
                    return new Vector2(s > 0 ? -0.015f - 0.07f * s : -0.005f, Around(q - At(6), back).Angle);
                });
            }
        }
        if (brush.Reach(neck.Far) is { } n)
            brush.Wrap(0, 1 + neck.Along * 0.4f, Around(p - At(8), up), (NeckEnd - At(8)).Length() * 2.5f, n, 1, 1.5f, underNeck);
        if (brush.Reach(Math.Min(front.Far, neck.Far)) is { } c && (front.Far < neck.Far ? pastChest > -c : underNeck > -c))
        {
            brush.Ball(0, At(8), c, (1.62f, 1.505f), q =>
                new Vector2(1.605f - 0.09f * (0.5f + 0.5f * Vector3.Dot(Vector3.Normalize(q - At(8)), up)), Around(q - At(8), up).Angle));
        }
    }

    private void DabLeg(Brush brush, int leg, LegAt at)
    {
        int top = 14 + leg * 3, part = 2 + leg;
        var mirror = leg % 2 == 0 ? 1f : -1f;
        (float Angle, float Far) Spin(Vector3 q, int joint)
        {
            var d = Vector3.Normalize(At(joint + 1) - At(joint));
            var off = q - At(joint);
            off -= d * Vector3.Dot(off, d);
            return (MathF.Atan2(off.X, off.Y * mirror) * Degrees, off.Length());
        }
        if (brush.Reach(Math.Min(at.Upper.Far, at.Lower.Far)) is { } k)
        {
            var isUpper = at.Upper.Far < at.Lower.Far;
            var joint = isUpper ? top : top + 1;
            var length = (At(joint + 1) - At(joint)).Length();
            var d = (At(joint + 1) - At(joint)) / length;
            var pastTop = Vector3.Dot(At(top) - brush.At, d);
            if (isUpper) brush.Wrap(part, at.Upper.Along * 0.5f, Spin(brush.At, joint), length / 0.5f, k, -0.005f, 0.97f, pastTop);
            else brush.Wrap(part, 0.5f + at.Lower.Along * 0.45f, Spin(brush.At, joint), length / 0.45f, k, 0, 0.97f);
            if (isUpper && pastTop > -k)
            {
                brush.Ball(part, At(top), k, (-0.1f, 0), q =>
                {
                    var s = Vector3.Dot(Vector3.Normalize(At(top) - q), d);
                    return new Vector2(s > 0 ? -0.015f - 0.07f * s : -0.005f, Spin(q, top).Angle);
                });
            }
        }
        if (brush.Reach(at.Toe) is { } onToe)
        {
            var toe = ToeAt(leg);
            var d = Vector3.Normalize(At(top + 2) - At(top + 1));
            brush.Ball(part, toe, onToe, (1.005f, 1.1f), q => new Vector2(1.015f + 0.07f * (0.5f + 0.5f * Vector3.Dot(Vector3.Normalize(q - toe), d)), Spin(q, top + 1).Angle));
        }
    }

    private void DabHead(Brush brush, float k)
    {
        var q = InHead(brush.At);
        var direction = Vector3.Normalize(q);
        var wide = k / Math.Max(q.Length() * HeadSize, 1e-3f);
        var side = Vector3.Normalize(Vector3.Cross(MathF.Abs(direction.Z) < 0.9f ? Vector3.UnitZ : Vector3.UnitX, direction));
        var up = Vector3.Cross(direction, side);
        var ring = Ring(a =>
        {
            var d = direction * MathF.Cos(wide) + (side * MathF.Cos(a) + up * MathF.Sin(a)) * MathF.Sin(wide);
            return new Vector2(MathF.Atan2(d.Y, d.X) * Degrees, MathF.Asin(Math.Clamp(d.Z, -1, 1)) * Degrees);
        });
        // Continuous around the back of the head.
        for (var i = 1; i < ring.Count; i++) ring[i] = ring[i] with { X = ring[i - 1].X + Short(ring[i].X - ring[i - 1].X) };
        Vector2 first = ring[0], last = ring[^1];
        var turned = last.X + Short(first.X - last.X) - first.X;
        if (MathF.Abs(turned) > 180)
        {
            // The very top of the head is inside. On the texture that is a whole line, so fill up to the edge.
            float edge = direction.Z > 0 ? 100 : -100;
            ring.AddRange([new Vector2(first.X + turned, first.Y), new Vector2(first.X + turned, edge), new Vector2(first.X, edge)]);
        }
        brush.PutAround(1, ring, ring.Max(v => v.X), ring.Min(v => v.X));
    }

    /// <summary>Where on an ear: along from the root (0) to the tip (1), across from the inner rim (-1) to the outer one (1).</summary>
    private (float Along, float Across, float Height, float Width, bool IsInner) EarSpot(Vector3 p, int side)
    {
        Vector3 a = At(46 + side * 3), b = At(47 + side * 3), tip = At(48 + side * 3), root = (a + b) * 0.5f;
        var across = Vector3.Normalize(b - a);
        var outward = Vector3.Normalize(Vector3.Cross(b - a, tip - a)) * (side == 0 ? 1 : -1);
        var up = Vector3.Normalize(Vector3.Cross(outward, across));
        if (Vector3.Dot(up, tip - root) < 0) up = -up;
        var height = Vector3.Dot(tip - root, up);
        var along = Maths.Clamp01(Vector3.Dot(p - root, up) / height);
        var width = (b - a).Length() * 0.5f * (1 - along) + 0.016f;
        var w = (Vector3.Dot(p - root, across) - Vector3.Dot(tip - root, across) * along) / width;
        var depth = Vector3.Dot(p - root, outward) + EarCup * u[53].Y * (1 - along) * (1 - Math.Min(MathF.Abs(w), 1));
        return (along, w, height, width, depth > 0.004f && MathF.Abs(w) < 0.82f && along < 0.88f);
    }

    /// <summary>The angle around a bone, and how far away from it.</summary>
    private static (float Angle, float Far) Around(Vector3 r, Vector3 axis)
    {
        var up = Vector3.Normalize(Vector3.Cross(axis, Vector3.UnitY));
        var left = Vector3.Cross(up, axis);
        var q = r - axis * Vector3.Dot(r, axis);
        return (MathF.Atan2(Vector3.Dot(q, left), Vector3.Dot(q, up)) * Degrees, q.Length());
    }

    private static List<Vector2> Ring(Func<float, Vector2> at) => Enumerable.Range(0, Corners).Select(i => at(i / (float)Corners * 2 * MathF.PI)).ToList();

    private static float Short(float angle) => angle - 360 * MathF.Floor((angle + 180) / 360);

    /// <summary>One dab while it is put together. First and second coordinate are the ones of docs/02_architecture.md.</summary>
    private sealed class Brush(Vector3 at, float radius)
    {
        private readonly List<CoatDab> dabs = [];

        public Vector3 At => at;
        public float Swell { get; set; }
        public IReadOnlyList<CoatDab> Dabs => dabs;

        /// <summary>The radius that is left at this distance from a part, or null when the dab does not touch it.</summary>
        public float? Reach(float distance)
        {
            var h = Math.Max(distance - Swell, 0);
            return h < radius * 0.85f ? MathF.Sqrt(radius * radius - h * h) : null;
        }

        /// <summary>A part like a tube.</summary>
        /// <param name="part">The body part.</param>
        /// <param name="along">Along the bone.</param>
        /// <param name="around">The angle around it, and how far away from it.</param>
        /// <param name="length">How long 1 is along the bone.</param>
        /// <param name="k">The radius of the dab.</param>
        /// <param name="least">The start of this piece on the texture.</param>
        /// <param name="most">The end of this piece on the texture.</param>
        /// <param name="past">How far behind the end of the bone it is; then only a part of the dab is on the tube.</param>
        public void Wrap(int part, float along, (float Angle, float Far) around, float length, float k, float least, float most, float past = 0)
        {
            if (past >= k) return;
            if (past > 0) k = MathF.Sqrt(k * k - past * past);
            float du = k / length, dv = k / Math.Max(around.Far, 1e-3f) * Degrees;
            if (dv > WrapsAround) PutBand(part, along, du, least, most);
            else PutAround(part, Ring(a => new Vector2(Math.Clamp(along + MathF.Cos(a) * du, least, most), around.Angle + MathF.Sin(a) * dv)), around.Angle + dv, around.Angle - dv);
        }

        /// <summary>A round end. Every point of the rim is looked up by itself, in the margin of the texture.</summary>
        /// <param name="part">The body part.</param>
        /// <param name="centre">The middle of the ball.</param>
        /// <param name="k">The radius of the dab.</param>
        /// <param name="ends">The two ends of the margin.</param>
        /// <param name="find">From a place in the room to the texture.</param>
        public void Ball(int part, Vector3 centre, float k, (float A, float B) ends, Func<Vector3, Vector2> find)
        {
            var n = Vector3.Normalize(at - centre);
            var e1 = Vector3.Normalize(Vector3.Cross(n, MathF.Abs(n.Y) < 0.9f ? Vector3.UnitY : Vector3.UnitX));
            var e2 = Vector3.Cross(n, e1);
            var ring = Ring(a => find(at + (e1 * MathF.Cos(a) + e2 * MathF.Sin(a)) * k));
            for (var i = 1; i < ring.Count; i++) ring[i] = ring[i] with { Y = ring[i - 1].Y + Short(ring[i].Y - ring[i - 1].Y) };
            Vector2 first = ring[0], last = ring[^1];
            var turned = last.Y + Short(first.Y - last.Y) - first.Y;
            if (MathF.Abs(turned) > 180)
            {
                // The very middle is inside the dab. On the texture that is a whole line, so fill up to the end.
                var middle = find(at).X;
                var edge = MathF.Abs(middle - ends.A) < MathF.Abs(middle - ends.B) ? ends.A : ends.B;
                ring.AddRange([new Vector2(first.X, first.Y + turned), new Vector2(edge, first.Y + turned), new Vector2(edge, first.Y)]);
            }
            PutAround(part, ring, ring.Max(v => v.Y), ring.Min(v => v.Y));
        }

        /// <summary>All the way around.</summary>
        public void PutBand(int part, float along, float du, float least, float most)
        {
            float from = Math.Clamp(along - du, least, most), to = Math.Clamp(along + du, least, most);
            Put(part, [new Vector2(from, -200), new Vector2(to, -200), new Vector2(to, 200), new Vector2(from, 200)]);
        }

        /// <summary>Across the seam at 180 degrees the other side needs a copy.</summary>
        public void PutAround(int part, List<Vector2> ring, float highest, float lowest)
        {
            Put(part, ring);
            if (highest > 180) Put(part, ring, -360);
            if (lowest < -180) Put(part, ring, 360);
        }

        public void Put(int part, List<Vector2> ring, float turn = 0) =>
            dabs.Add(new CoatDab(part, ring.Select(v => part == 1 ? CoatBrush.ToPixel(v.X + turn, v.Y, part) : CoatBrush.ToPixel(v.X, v.Y + turn, part)).ToArray()));
    }
}
