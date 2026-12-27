using MeowCursor.Core.Settings;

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
    /// <summary>
    /// What is really drawn. The arrow comes from Windows, and until that is back the dot takes its place, so that there is
    /// always something at the pointer.
    /// </summary>
    public static MarkerChoice Shown(MarkerChoice wanted, bool systemCursorHidden) =>
        wanted == MarkerChoice.Arrow && systemCursorHidden ? MarkerChoice.Laser : wanted;

    /// <param name="kind">What the program below the pointer shows.</param>
    /// <param name="systemCursorHidden">Otherwise Windows draws that itself.</param>
    /// <param name="isPushing">A slider or a time line is being moved. The ring only says that something can be clicked, and it would hide
    /// what is moved, so only the dot stays.</param>
    public static MarkerStyle For(CursorKind kind, bool systemCursorHidden, bool isPushing = false) => kind switch
    {
        CursorKind.Hand => !systemCursorHidden ? MarkerStyle.Nothing : isPushing ? MarkerStyle.Dot : MarkerStyle.HandDot,
        CursorKind.Shape => systemCursorHidden ? MarkerStyle.CursorCopy : MarkerStyle.Nothing,
        _ => MarkerStyle.Dot,
    };
}
