namespace MeowCursor.Safety;

/// <summary>Until when the user wants the cursor hidden. The default value is "do not hide". Times are in seconds.</summary>
internal readonly record struct HidePlan
{
    private readonly double until;

    private HidePlan(double until) => this.until = until;

    public static HidePlan Always { get; } = new(double.PositiveInfinity);

    public static HidePlan Trial(double now, double seconds) => new(now + seconds);

    public bool IsOn(double now) => now < until;

    public bool IsFinishedTrial(double now) => until > 0 && !IsOn(now);
}
