namespace MeowCursor.Desktop;

internal enum CursorKind
{
    /// <summary>Windows gives no cursor: the program below hides it, or it cannot be read.</summary>
    Unknown,
    Arrow,
    Hand,
    Busy,

    /// <summary>Text, resizing, crosshair, a program's own cursor: the shape says what a click or drag would do.</summary>
    Shape,
}

/// <summary>What is drawn at the hot spot.</summary>
internal enum MarkerStyle { Nothing, Dot, HandDot, CursorCopy }

/// <summary>The same choice as docs/08_desktop.md: a cursor with a meaning is shown as it is, without the red dot.</summary>
internal static class MarkerRules
{
    public static MarkerStyle For(CursorKind kind, bool systemCursorHidden) => kind switch
    {
        CursorKind.Hand => systemCursorHidden ? MarkerStyle.HandDot : MarkerStyle.Nothing,
        CursorKind.Shape => systemCursorHidden ? MarkerStyle.CursorCopy : MarkerStyle.Nothing,
        _ => MarkerStyle.Dot,
    };
}
