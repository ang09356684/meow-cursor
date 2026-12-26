using static MeowCursor.Core.Motion.Maths;

namespace MeowCursor.Core.Motion;

/// <summary>Buttons, wheel, shaking, volume, and playing a motion from the control panel.</summary>
public sealed partial class Brain
{
    // Buttons
    private (bool Left, bool Right, bool Middle) wasDown;
    private Mode? press;
    private float pressTime, pressed;
    private D2 downPoint;
    private bool dragging;
    private float yarnAngle, clickAge = -1;

    // Wheel, meow, shake, stretch, play
    private float rollLeft, spin, spinVelocity;
    private float? meowTime;
    private readonly ShakeDetector shake = new();
    private Mode? shakeMode;
    private float shakeTime, shakeSpin;
    private D2? shakeRest;
    private bool napping, wantStretch, stretching;
    private Mode? playing;
    private float playTime;
    private D2 playPoint;

    /// <summary>Shows one motion once, for the buttons in the control panel.</summary>
    public void Play(Mode wanted)
    {
        playing = wanted;
        playTime = 0;
        playPoint = pointer;
        press = null;
        dragging = false;
        rollLeft = 0;
        meowTime = null;
        shakeMode = null;
        stretching = false;
        if (wanted is Mode.PawL or Mode.PawR or Mode.Both) clickAge = 0;
        if (wanted == Mode.Roll) (spin, spinVelocity) = (0, 8);
        if (mode == wanted) Restart(0.15f);
    }

    private void UpdateIdle(double dt, bool busy)
    {
        if ((pointer - stillPoint).Length > StillRadius)
        {
            stillPoint = pointer;
            Wake();
        }
        else
        {
            idle += dt;
            rest += dt;
        }
        busyTime = busy ? busyTime + dt : 0;
        if (busy || !RestEnabled) rest = 0;
    }

    /// <summary>A click always interrupts whatever is going on, in the same frame.</summary>
    private void Hit(Mode paw)
    {
        playing = null;
        meowTime = null;
        rollLeft = 0;
        shakeMode = null;
        stretching = false;
        shake.Reset();
        if (mode == paw) Restart(0.05f);
        press = paw;
        pressTime = 0;
        pressed = 1;
        clickAge = 0;
        Wake();
    }

    private void UpdateButtons(in InputFrame f, float dt)
    {
        pressTime += dt;
        if (f.Left && !wasDown.Left)
        {
            Hit(Mode.PawL);
            downPoint = pointer;
            dragging = false;
        }
        if (f.Right && !wasDown.Right) Hit(Mode.PawR);
        if (f.Middle && !wasDown.Middle) Hit(Mode.Both);
        wasDown = (f.Left, f.Right, f.Middle);

        if (f.Left && press == Mode.PawL && !dragging && (pointer - downPoint).Length > DragStart) dragging = true;
        if (!f.Left && dragging)
        {
            // Letting go after a drag is not another tap.
            dragging = false;
            if (press == Mode.PawL) press = null;
        }
        if (press is not { } paw) return;
        var held = paw switch { Mode.PawL => f.Left, Mode.PawR => f.Right, _ => f.Middle };
        if (held)
        {
            pressed = 1;
            Wake();
            return;
        }
        // A quick click only lasts a frame or two, but the tap is still played to the end.
        if (pressTime < (paw == Mode.Both ? 0.45f : 0.18f)) return;
        pressed = paw == Mode.Both ? 0 : Math.Max(0, pressed - dt / 0.12f);
        if (pressed != 0) return;
        // Back to another button that is still down.
        press = f.Left ? Mode.PawL : f.Right ? Mode.PawR : f.Middle ? Mode.Both : null;
        if (press is not null) (pressTime, pressed) = (0, 1);
    }

    private void UpdateScroll(float scroll, float raw, float dt)
    {
        rollLeft = Math.Max(0, rollLeft - raw);
        if (float.IsFinite(scroll) && scroll != 0 && press is null)
        {
            // One notch has to be visible, and a fast wheel must not become a blur.
            var v = Math.Min(Math.Max(MathF.Abs(scroll) / Math.Max(raw, 1 / 120f) / (0.3f * Math.Max(Scale, 1)), 6), 15);
            if (mode != Mode.Roll) (spin, spinVelocity) = (0, 0);
            spinVelocity += ((scroll > 0 ? v : -v) - spinVelocity) * Math.Max(Ease(dt, 0.05f), 0.2f);
            rollLeft = 0.25f;
            playing = null;
            meowTime = null;
            shakeMode = null;
            stretching = false;
            Wake();
        }
        else if (rollLeft < 0.18f && playing != Mode.Roll)
        {
            spinVelocity *= 1 - Ease(dt, 0.12f);
        }
        spin = WrapPi(spin + spinVelocity * dt);
    }

    private void UpdateShake(D2 moved, float dt)
    {
        if (press is not null || rollLeft > 0) shake.Reset();
        shake.Add(pointer, moved, clock);
        if (playing is null && shake.Kind(clock) is { } kind && shakeMode != Mode.Dizzy && shakeMode != kind)
        {
            shakeMode = kind;
            shakeTime = 0;
            shakeSpin = 0;
            shakeRest = null;
            meowTime = null;
            stretching = false;
        }
        if (shakeMode is not { } current) return;
        shakeTime += dt;
        var shaking = shake.IsActive(clock);
        if (current == Mode.Dizzy && shaking && shakeTime > 0.45f)
        {
            // Still shaking, still turning.
            shakeTime = 0.45f;
            shakeSpin = WrapPi(shakeSpin + 17 * dt);
        }
        // Moving again after a pause, or going far away: get up at once and follow.
        if (shaking) shakeRest = null;
        else if (shakeRest is null && idle > 0.08) shakeRest = pointer;
        var left = shakeRest is { } still
            ? (pointer - still).Length > 8
            : Math.Abs(pointer.X - shake.Center) > shake.Reach || Math.Abs(pointer.Y - shake.CenterY) > shake.Reach;
        if (left)
        {
            shakeMode = null;
            shake.Reset();
        }
        else if (shakeTime > (current == Mode.Purr ? 2.1f : 2.65f))
        {
            Wake();
            shakeTime = 0;
            if (current == Mode.Purr && shaking) Restart(0.15f);
            else shakeMode = null;
        }
    }

    private void StartMeow()
    {
        Wake();
        if ((meowTime ?? 1) <= 0.4f) return;
        meowTime = 0;
        if (mode == Mode.Meow) Restart(0.08f);
    }

    private void UpdatePlay(float dt)
    {
        if (meowTime is { } t) meowTime = t + dt > 0.8f ? null : t + dt;
        if (playing is not { } played) return;
        playTime += dt;
        if (playTime < 0.6f) playPoint = pointer;   // the hand still moves a little after pressing the button
        if (playTime > PlayLength(played) || (pointer - playPoint).Length > 24)
        {
            playing = null;
            Wake();
        }
    }

    private static float PlayLength(Mode played) => played switch
    {
        Mode.Move or Mode.Load => 2.6f,
        Mode.PawL or Mode.PawR => 0.75f,
        Mode.Both => 1.3f,
        Mode.Drag => 2.2f,
        Mode.Roll => 1.6f,
        Mode.Meow => 0.8f,
        Mode.Purr => 2.1f,
        Mode.Dizzy => 2.65f,
        Mode.Sleep => 4,
        Mode.Stretch => 1.4f,
        _ => 3,
    };
}
