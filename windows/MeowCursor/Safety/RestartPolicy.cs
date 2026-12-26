using System.Collections.Immutable;

namespace MeowCursor.Safety;

/// <summary>Lets the guard be started again, but not forever when something keeps ending it. Times are in seconds.</summary>
internal sealed record RestartPolicy(int Limit, double WindowSeconds)
{
    private ImmutableArray<double> Starts { get; init; } = [];

    public bool Allows(double now) => Recent(now).Length < Limit;

    public RestartPolicy Record(double now) => this with { Starts = Recent(now).Add(now) };

    private ImmutableArray<double> Recent(double now) => Starts.RemoveAll(t => now - t > WindowSeconds);
}
