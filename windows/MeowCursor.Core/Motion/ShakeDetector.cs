namespace MeowCursor.Core.Motion;

/// <summary>Tells a shake from ordinary movement by how often, how far and how evenly the pointer goes left and right.</summary>
internal sealed class ShakeDetector
{
    private const double Memory = 1.3;   // seconds

    private readonly record struct Turn(double Time, double X, double Swing);

    private readonly List<Turn> turns = [];
    private readonly List<(double Time, double Y)> travelY = [];
    private double direction, edge;

    public double Center { get; private set; }
    public double CenterY { get; private set; }
    public double Reach { get; private set; } = 100;

    public void Reset()
    {
        turns.Clear();
        travelY.Clear();
        direction = 0;
    }

    public void Add(D2 p, D2 moved, double now)
    {
        if (direction == 0)
        {
            if (moved.X != 0) (direction, edge) = (moved.X > 0 ? 1 : -1, p.X);
            return;
        }
        travelY.Add((now, Math.Abs(moved.Y)));
        travelY.RemoveAll(t => now - t.Time > Memory);
        if ((p.X - edge) * direction >= 0)
        {
            edge = p.X;
        }
        else if (Math.Abs(p.X - edge) > 10)
        {
            turns.Add(new Turn(now, edge, Math.Abs(edge - (turns.Count > 0 ? turns[^1].X : edge))));
            direction = -direction;
            edge = p.X;
            if (turns.Count > 1)
            {
                Center = (turns[^1].X + turns[^2].X) / 2;
                CenterY = p.Y;
                Reach = turns[^1].Swing * 0.7 + 45;
            }
        }
        turns.RemoveAll(t => now - t.Time > Memory);
    }

    public bool IsActive(double now) => turns.Count > 0 && now - turns[^1].Time < 0.28;

    /// <summary>Several turns in a row, each about as long as the others, in one place, and mostly sideways.</summary>
    public Mode? Kind(double now)
    {
        if (!IsActive(now) || turns.Count < 5) return null;
        double most = 0, least = double.MaxValue, sum = 0, longest = 0, shortest = double.MaxValue;
        for (var i = turns.Count - 4; i < turns.Count; i++)
        {
            most = Math.Max(most, turns[i].Swing);
            least = Math.Min(least, turns[i].Swing);
            sum += turns[i].Swing;
            var gap = turns[i].Time - turns[i - 1].Time;
            longest = Math.Max(longest, gap);
            shortest = Math.Min(shortest, gap);
        }
        if (least <= 14 || least <= most * 0.35) return null;
        var drift = Math.Abs(turns[^1].X + turns[^2].X - (turns[^4].X + turns[^3].X)) / 2;
        if (drift >= sum / 4) return null;
        var from = turns[^5].Time;
        var time = turns[^1].Time - from;
        if (time <= 0.01 || travelY.Where(t => t.Time >= from).Sum(t => t.Y) >= sum * 0.6) return null;
        // A shake is even. Reading line by line, slowly there and quickly back, is not.
        if (shortest <= longest * 0.45) return null;
        return sum / time > 1000 && sum / 4 > 70 ? Mode.Dizzy : Mode.Purr;
    }
}
