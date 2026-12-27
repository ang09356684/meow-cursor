using System.Numerics;

namespace MeowCursor.Core.Panel;

public enum DragWay { Open, Turn, Move }

/// <summary>
/// Dragging the large cat with the left button. In a close look, sideways turns it and up or down moves the picture. The first
/// few points decide, for as long as the button is down, so that a cat that is moved does not turn a little as well.
/// </summary>
/// <param name="Way">What the drag does.</param>
/// <param name="Waiting">How far the mouse went before that was clear, in points, y down.</param>
public readonly record struct StageDrag(DragWay Way, Vector2 Waiting = default)
{
    /// <summary>So far the mouse has to go, in points.</summary>
    public const float Decision = 4;

    /// <summary>The whole cat can only be turned.</summary>
    public static StageDrag Start(bool isCloseUp) => new(isCloseUp ? DragWay.Open : DragWay.Turn);

    /// <summary>Nothing happens until the way is clear; then everything so far counts at once.</summary>
    /// <param name="by">How far the mouse went, in points, y down.</param>
    /// <returns>The drag from now on, and how far to turn or to move.</returns>
    public (StageDrag Next, float Turn, float Move) Add(Vector2 by)
    {
        var all = Waiting + by;
        var way = Way != DragWay.Open ? Way
            : all.Length() < Decision ? DragWay.Open
            : MathF.Abs(all.Y) > MathF.Abs(all.X) ? DragWay.Move
            : DragWay.Turn;
        return way switch
        {
            DragWay.Turn => (new StageDrag(way), all.X, 0),
            DragWay.Move => (new StageDrag(way), 0, all.Y),
            _ => (new StageDrag(way, all), 0, 0),
        };
    }
}
