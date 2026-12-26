namespace MeowCursor.Guard;

/// <summary>
/// Counts unanswered pings instead of measuring time: while the computer sleeps the guard sleeps too,
/// so waking up is never mistaken for a hang. Same rule as DesktopGuard.swift.
/// </summary>
public readonly record struct HangCounter(int Limit, int Misses = 0)
{
    public bool IsStuck => Misses >= Limit;

    public HangCounter Next(bool answered) => this with { Misses = answered ? 0 : Misses + 1 };
}
