namespace MeowCursor.Desktop;

internal enum LoopProblem
{
    None,

    /// <summary>Another program owns Ctrl+Alt+Shift+M, so the guard refuses to work.</summary>
    HotkeyTaken,
    GuardKeepsEnding,

    /// <summary>MagShowSystemCursor refused.</summary>
    CannotHide,
}

/// <summary>What the user interface needs to know.</summary>
internal readonly record struct LoopStatus(bool CatVisible, bool CursorHidden, bool GuardReady, int TrialsFinished, LoopProblem Problem);
