namespace MeowCursor.Desktop;

/// <summary>
/// Whether a ball of yarn would hide what the button that is held down moves: a file, a text, the time line of a video, or
/// anything in the control panel. Then the cat pushes that instead. Only a press with the ordinary arrow gets a ball: moving a
/// window, a scroll bar, a box around some files. The answer stays true until the button is up.
/// </summary>
/// <param name="isOnPanel">Whether the pointer is on a window of this program. Only asked at the moment of the press.</param>
/// <param name="isCarrying">Asks Windows whether a file, a picture or a text is dragged. This starts after the press.</param>
internal sealed class CarryWatch(Func<bool> isOnPanel, Func<bool> isCarrying)
{
    private bool wasDown, carries;

    /// <summary>Called for every frame.</summary>
    /// <param name="leftDown">The main button.</param>
    /// <param name="cursor">What the program below the pointer shows: a hand on a time line, a beam on text.</param>
    public bool Read(bool leftDown, CursorKind cursor)
    {
        var isPress = leftDown && !wasDown;
        wasDown = leftDown;
        return carries = leftDown && (carries || isPress && (cursor is CursorKind.Hand or CursorKind.Shape || isOnPanel()) || isCarrying());
    }
}
