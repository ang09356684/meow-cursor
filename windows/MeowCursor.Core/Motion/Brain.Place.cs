using System.Numerics;
using static MeowCursor.Core.Motion.Maths;

namespace MeowCursor.Core.Motion;

/// <summary>Where the cat stands, where it looks, how it steps, and where its paw goes.</summary>
public sealed partial class Brain
{
    /// <summary>How much farther head and ears reach than on the standard body, in units. Ear is only the tip.</summary>
    private readonly record struct Room(float Front, float Top, float Wide, float Ear)
    {
        public static Room For(Physique q)
        {
            var neck = 0.35f * (q.Neck - 1) + 0.12f * (q.Head - 1);
            var ear = q.Head * (0.108f + 0.206f * q.Ear) - 0.314f;
            var side = 0.110f + 0.096f * q.Ear + 0.16f * (q.EarSpread - 1);
            return new Room(
                Math.Max(-0.03f, 0.52f * neck + 0.25f * (q.Head - 1)),
                Math.Max(-0.25f, 0.34f * (q.Leg - 1) + 0.85f * neck + ear),
                Math.Max(0, q.Head * side - 0.206f),
                Math.Max(0, ear));
        }
    }

    /// <summary>Measured so that head, ears and paws never hide the click. Degrees: -90 faces the viewer, 0 sideways, 90 away.</summary>
    private static readonly (float Degrees, double X, double Y)[] Offsets =
    [
        (-90, 0, -0.27), (-60, 0.31, -0.22), (-30, 0.52, -0.07), (0, 0.60, 0.10), (25, 0.58, 0.28), (50, 0.52, 0.50),
        // From behind the ears are in the way, so the click goes around them and not straight up.
        (58, 0.525, 0.78), (64, 0.515, 1.04), (68, 0.47, 1.13), (72, 0.39, 1.17), (82, 0.19, 1.175), (90, 0, 1.14),
    ];

    /// <summary>The radius of the ball of yarn in points. The marker draws the same size, or it would not roll right.</summary>
    public static double BallRadius(double unit) => Math.Max(unit * 0.2, 8);

    /// <summary>Where the click is, seen from the feet, in units.</summary>
    private D2 Offset(float yaw)
    {
        var (sin, cos) = MathF.SinCos(yaw);
        var degrees = MathF.Asin(Math.Max(-1, Math.Min(1, sin))) * 180 / MathF.PI;
        double sign = cos < 0 ? -1 : 1;
        var i = 0;
        while (i < Offsets.Length - 2 && degrees > Offsets[i + 1].Degrees) i++;
        var (a, b) = (Offsets[i], Offsets[i + 1]);
        double k = Clamp01((degrees - a.Degrees) / (b.Degrees - a.Degrees));
        // While dragging, the click is the middle of the ball on the ground.
        var ball = Rig.Project(new Vector3(0.50f * cos, 0.50f * sin, BallZ));
        var away = new D2(cos, sin * Rig.SinB) * backOff + BodyRoom(sin, cos);
        var free = new D2((a.X + (b.X - a.X) * k) * sign, a.Y + (b.Y - a.Y) * k) + away;
        return free + (new D2(ball.X, ball.Y) - free) * dragBlend;
    }

    private D2 BodyRoom(float sin, float cos)
    {
        var back = Math.Max(0, sin);
        return new D2(cos * (room.Front + room.Wide * back), sin * Rig.SinB * room.Front + back * room.Top * Rig.CosB);
    }

    private void UpdateYaw(float dt)
    {
        PullRope();
        TurnForMode();
        // The shortest way, but between left and right never through the back: past the viewer instead.
        var shortest = WrapPi(yawTarget - yaw);
        var diff = MathF.Abs(shortest) > 1.75f ? Chart(yawTarget) - Chart(yaw) : shortest;
        if (dt <= 0) return;
        // A critically damped spring, stable for any dt.
        const float omega = 26;
        float x = omega * dt, e = 1 / (1 + x + 0.48f * x * x + 0.235f * x * x * x);
        var temp = (yawVelocity - omega * diff) * dt;
        var velocity = (yawVelocity - omega * temp) * e;
        var left = (-diff + temp) * e;
        yawVelocity = Math.Max(-18, Math.Min(18, velocity));
        yaw = Chart(yaw + Math.Max(-18 * dt, Math.Min(18 * dt, diff + left)));
        if (MathF.Abs(diff) < 1e-3f && MathF.Abs(yawVelocity) < 1e-2f) (yaw, yawVelocity) = (Chart(yawTarget), 0);

        dragBlend += ((mode == Mode.Drag ? 1 : 0) - dragBlend) * Ease(dt, 0.05f);
        if (dragBlend < 1e-3f) dragBlend = 0;
        var far = mode switch { Mode.Dizzy => 0.36f + (room.Ear + room.Wide) * 1.1f, Mode.Stretch => 0.24f, Mode.Sleep => 0.10f, Mode.Lie => 0.06f, _ => 0 };
        backOff += (far - backOff) * Ease(dt, press is not null ? 0.03f : 0.10f);
        if (MathF.Abs(far - backOff) < 1e-3f) backOff = far;
    }

    /// <summary>Between -270 and 90 degrees.</summary>
    private static float Chart(float a)
    {
        var w = WrapPi(a);
        return w > MathF.PI / 2 ? w - MathF.Tau : w;
    }

    /// <summary>The pointer pulls a rope, and the cat faces along the rope.</summary>
    private void PullRope()
    {
        var rope = pointer - tailEnd;
        var length = rope.Length;
        if (length <= RopeLength + 0.5) return;
        rope /= length;
        tailEnd = pointer - rope * RopeLength;
        if (Math.Abs(rope.X) > 0.25 && shakeMode is null) facingRight = rope.X > 0;
        // The screen squeezes the depth, so turn it back into a direction on the ground.
        var a = (float)Math.Atan2(rope.Y / Rig.SinB, Math.Abs(rope.X)) * 180 / MathF.PI;
        if (mode == Mode.Drag) a = Math.Min(a, 30);
        var target = (facingRight ? a : 180 - a) * MathF.PI / 180;
        if (MathF.Abs(WrapPi(target - yawTarget)) > 0.2f) yawTarget = target;
    }

    /// <summary>So many seconds after a stop the cat turns back and shows its face.</summary>
    private const double LookAway = 3;

    private void TurnForMode()
    {
        float? degrees = mode switch
        {
            Mode.Move when idle < LookAway => null,
            Mode.PawL or Mode.PawR or Mode.Meow => null,
            Mode.Drag => MathF.Sin(yawTarget) > 0.52f ? facingRight ? 30 : 150 : null,
            Mode.Both => facingRight ? -72 : -108,   // towards the viewer, or one paw would be hidden
            Mode.Roll => facingRight ? -40 : -140,
            _ => facingRight ? -50 : -130,
        };
        if (degrees is { } d) yawTarget = d * MathF.PI / 180;
    }

    private void Follow(double unit, float dt)
    {
        var goal = pointer - Offset(yaw) * unit;
        // Tighter while a button is down, because the paw has to reach the click.
        root += (goal - root) * Ease(dt, press is not null ? 0.02f : 0.05f);
        if ((root - goal).Length < 0.02) root = goal;
    }

    /// <summary>The steps follow the distance, not the time, so the feet do not slide.</summary>
    private void UpdateGait(D2 moved, double unit, float dt)
    {
        if (dt <= 0) return;
        var ground = new Vector2((float)(moved.X / unit), (float)(moved.Y / unit) / Rig.SinB);
        var (sin, cos) = MathF.SinCos(yaw);
        float along = ground.X * cos + ground.Y * sin, across = MathF.Abs(ground.X * sin - ground.Y * cos);
        var distance = (MathF.Abs(along) + across * 0.5f) * (along < -across * 0.5f ? -1 : 1);
        gaitSpeed += (MathF.Abs(distance) / dt - gaitSpeed) * Ease(dt, 0.05f);
        run += (Smooth(2.2f, 3.6f, gaitSpeed) - run) * Ease(dt, 0.08f);
        moving += (Smooth(0.12f, 0.5f, gaitSpeed) - moving) * Ease(dt, 0.045f);
        if (gaitSpeed < 0.01f)
        {
            gaitSpeed = 0;
            if (moving < 0.005f) moving = 0;
        }
        // Units per cycle, from the strides in Anim.Walk and Anim.Run. Limited, or fast legs would flicker.
        float cycle = Lerp(0.25f / 0.6f, 0.46f / 0.42f, run), cap = Lerp(6.5f, 8, run);
        float r = MathF.Abs(distance) / dt / cycle, knee = cap * 0.8f;
        var rate = r < knee ? r : knee + cap * 0.2f * (1 - MathF.Exp(-(r - knee) / (cap * 0.2f)));
        gait += (distance < 0 ? -rate : rate) * Math.Min(dt, 0.1f);
        if (playing is Mode.Move or Mode.Drag)
        {
            // Played from the control panel: walks on the spot.
            run = playing == Mode.Move ? Smooth(1.2f, 1.5f, playTime) : 0;
            moving = 1;
            gait += 2 * Math.Min(dt, 0.1f);
        }
        gait -= MathF.Floor(gait);
    }

    private void UpdateYarn(D2 moved, double unit, float dt)
    {
        if (mode != Mode.Drag) return;
        float direction = facingRight ? -1 : 1;
        var d = (float)(moved.Length / BallRadius(unit));
        if (playing == Mode.Drag) d += 5 * dt;
        // Dragged the other way before the cat turned around: the ball rolls back.
        var back = moved.X * (facingRight ? 1 : -1) < -Math.Abs(moved.Y);
        yarnAngle = WrapPi(yarnAngle + Math.Min(d, 1.2f) * (back ? -direction : direction));
    }

    // ---- The posture ----

    private Pose BlendedPose(double unit, float dt)
    {
        var context = new AnimContext
        {
            Time = (float)(clock % (200 * Math.PI)),   // every motion repeats after this, so the jump cannot be seen
            Gait = gait,
            Run = run,
            Moving = moving,
            Spin = spin,
            Side = side,
            Press = pressed,
            Blink = Bump((float)blinkTime / 0.16f),
            Target = Reach((pointer - root) / unit),
        };
        var p = CurrentPose(context);
        // Remember the jump of the first frame and let it fade, so a new motion starts at once but never snaps.
        if (blendAge <= dt) delta = Difference(last, p);
        var k = 1 - Smooth(unrolling ? blendTime * 0.35f : 0, blendTime, blendAge);
        // Out of the ball: first the right way up, then unfold.
        var turn = unrolling ? 1 - Smooth(0, blendTime * 0.6f, blendAge) : k;
        var pitch = delta.Pitch * turn;
        p += delta * k;
        p.Pitch += pitch - delta.Pitch * k;
        last = p;
        return p;
    }

    private Pose CurrentPose(AnimContext c)
    {
        var played = playing is not null;
        var t = played ? playTime : modeTime;
        switch (mode)
        {
            case Mode.Move: return Anim.Move(c);
            case Mode.PawL or Mode.PawR:
                if (played) c = c with { Press = 1 - Smooth(0.5f, 0.65f, t) };
                return Anim.Paw(c, played ? t : pressTime, mode == Mode.PawL);
            case Mode.Both: return Anim.Both(c, t);
            case Mode.Drag: return Anim.Drag(c);
            case Mode.Load: return Anim.Load(c);
            case Mode.Roll: return Anim.Roll(c);
            case Mode.Meow: return Anim.Meow(c, played ? t : meowTime ?? 0);
            case Mode.Purr: return Anim.Purr(c, played ? t : shakeTime);
            case Mode.Dizzy:
                var p = Anim.Dizzy(c, played ? t : shakeTime);
                if (!played) p.Yaw += shakeSpin * (1 - Smooth(0.55f, 0.9f, shakeTime));
                return p;
            case Mode.Sit: return Anim.Sit(c);
            case Mode.Groom: return Anim.Groom(c, t);
            case Mode.Lie: return Anim.Lie(c);
            case Mode.Sleep: return Anim.Sleep(c);
            case Mode.Stretch: return Anim.Stretch(c, t);
            default: throw new InvalidOperationException($"No pose for {mode}.");
        }
    }

    /// <summary>Turns count for less than one round, or the cat would spin back several times.</summary>
    private Pose Difference(Pose a, Pose b)
    {
        var d = a - b;
        d.Roll = WrapPi(d.Roll);
        d.Yaw = WrapPi(d.Yaw);
        d.Pitch = WrapPi(d.Pitch);
        // A ball that is still rolling ends in the direction it rolls.
        if (spinVelocity > 1 && d.Pitch > 1.2f) d.Pitch -= MathF.Tau;
        else if (spinVelocity < -1 && d.Pitch < -1.2f) d.Pitch += MathF.Tau;
        return d;
    }

    /// <summary>
    /// The click in the cat's coordinates. One point on the screen is a whole line of sight;
    /// the point on it closest to the shoulder looks most natural.
    /// </summary>
    private Vector3 Reach(D2 s)
    {
        float sx = (float)s.X, sy = (float)s.Y;
        var (sin, cos) = MathF.SinCos(yaw);
        Vector3 OnRay(float z)
        {
            var wy = (sy - z * Rig.CosB) / Rig.SinB;
            return new Vector3(sx * cos + wy * sin, -sx * sin + wy * cos, z);
        }
        if (mode == Mode.Drag) return Limit(OnRay(BallZ), new Vector3(0.2f, 0, 0.25f), 0.6f);
        var shoulder = new Vector3(0.2f, mode == Mode.PawR ? -0.07f : 0.07f, 0.36f + 0.34f * (physique.Leg - 1));
        Vector3 a = OnRay(0), b = OnRay(1) - a;
        var more = Math.Max(0, room.Top);   // a large head or long legs put the click farther away
        var q = OnRay(Math.Max(0.035f, Math.Min(1.1f + more, Vector3.Dot(shoulder - a, b) / Vector3.Dot(b, b))));
        // The middle of the paw stays back a little, so the tip is on the click.
        var d = q - shoulder;
        return Limit(q - d / Math.Max(d.Length(), 1e-3f) * 0.03f, shoulder, 0.8f + more);
    }

    /// <summary>An arm is only so long, even when the pointer races ahead.</summary>
    private static Vector3 Limit(Vector3 q, Vector3 from, float most)
    {
        var d = q - from;
        var length = d.Length();
        return length > most ? from + d * (most / length) : q;
    }
}
