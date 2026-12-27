namespace MeowCursor.Desktop;

/// <summary>
/// When to draw. While something moves: every refresh for the marker, about 60 times a second for the cat.
/// While nothing moves: 30 checks and 15 pictures a second, or 30 while the Zzz rise. Times are in seconds. Same rule as
/// docs/08_desktop.md, except for the Zzz: the Mac version plays them from pictures it drew before.
/// </summary>
internal sealed class FramePace
{
    /// <summary>The time between two checks while nothing moves.</summary>
    public const double IdlePeriod = 1 / 30.0;

    private const double RestAfter = 0.25, CatPeriod = 1 / 60.0;

    private double lastActive, lastDraw = double.NegativeInfinity;

    public bool IsIdle { get; private set; }

    public void Restart(double now)
    {
        lastActive = now;
        lastDraw = double.NegativeInfinity;
        IsIdle = false;
    }

    public void Note(double now, bool active)
    {
        if (active) lastActive = now;
        IsIdle = now - lastActive > RestAfter;
    }

    /// <param name="now">The time.</param>
    /// <param name="refresh">How long the screen shows one picture.</param>
    /// <param name="hasEffects">Something moves beside the cat.</param>
    public bool ShouldDrawCat(double now, double refresh, bool hasEffects = false)
    {
        var period = IsIdle ? IdlePeriod : refresh;
        var every = IsIdle ? hasEffects ? 1 : 2 : Math.Max(1, Math.Round(CatPeriod / Math.Max(period, 0.001)));
        if (now - lastDraw < (every - 0.5) * period) return false;
        lastDraw = now;
        return true;
    }
}
