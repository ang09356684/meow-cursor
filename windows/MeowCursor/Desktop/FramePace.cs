namespace MeowCursor.Desktop;

/// <summary>
/// When to draw. While something moves: every refresh for the marker, about 60 times a second for the cat.
/// While nothing moves: 30 checks and 15 pictures a second. Times are in seconds. Same rule as docs/08_desktop.md.
/// </summary>
internal sealed class FramePace
{
    private const double RestAfter = 0.25, IdlePeriod = 1 / 30.0, CatPeriod = 1 / 60.0;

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
    public bool ShouldDrawCat(double now, double refresh)
    {
        var period = IsIdle ? IdlePeriod : refresh;
        var every = IsIdle ? 2 : Math.Max(1, Math.Round(CatPeriod / Math.Max(period, 0.001)));
        if (now - lastDraw < (every - 0.5) * period) return false;
        lastDraw = now;
        return true;
    }
}
