namespace MeowCursor.Core.Motion;

/// <summary>The 15 things the cat can do. See docs/07_motion.md.</summary>
public enum Mode { Move, PawL, PawR, Both, Drag, Load, Roll, Meow, Purr, Dizzy, Sit, Groom, Lie, Sleep, Stretch }

public enum EffectKind { Hearts, Zzz, Meow, Stars, ShakeLines, LoadDots }

/// <param name="Kind">Which effect.</param>
/// <param name="Time">Seconds since it appeared.</param>
public readonly record struct Effect(EffectKind Kind, float Time);

/// <summary>What the mouse does in one frame. Screen positions are points with y up, exactly like on the Mac.</summary>
public readonly record struct InputFrame
{
    public InputFrame() { }

    public double Time { get; init; }
    public float Dt { get; init; } = 1 / 60f;
    public D2 Pointer { get; init; }
    public bool Left { get; init; }
    public bool Right { get; init; }
    public bool Middle { get; init; }

    /// <summary>Points scrolled in this frame, up is positive.</summary>
    public float Scroll { get; init; }
    public bool VolumeChanged { get; init; }

    /// <summary>The system shows its busy cursor.</summary>
    public bool Busy { get; init; }

    /// <summary>The button moves something a ball of yarn would hide, such as a file: the cat pushes that instead.</summary>
    public bool Carrying { get; init; }
}

/// <summary>What the brain decided. The picture is drawn from this alone.</summary>
public readonly record struct CatFrame
{
    public CatFrame() { }

    public Pose Pose { get; init; }

    /// <summary>0 faces right, -pi/2 faces the viewer, pi/2 faces away.</summary>
    public float Yaw { get; init; } = -MathF.PI / 4;

    /// <summary>Where the middle of the feet is on the screen.</summary>
    public D2 Root { get; init; }
    public Mode Mode { get; init; }
    public IReadOnlyList<Effect> Effects { get; init; } = [];

    /// <summary>Dragging: the marker turns into a ball of yarn.</summary>
    public bool Yarn { get; init; }
    public float YarnAngle { get; init; }

    /// <summary>Seconds since the last press, negative when there was none.</summary>
    public float ClickAge { get; init; } = -1;

    /// <summary>Something is moving, so the picture needs the full frame rate.</summary>
    public bool Active { get; init; } = true;
}

public static class Names
{
    /// <summary>The name the Mac version and the files in windows/golden use, for example "pawL".</summary>
    public static string Name(this Mode mode) => Lower(mode.ToString());

    public static string Name(this EffectKind kind) => Lower(kind.ToString());

    private static string Lower(string name) => char.ToLowerInvariant(name[0]) + name[1..];
}
