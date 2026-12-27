namespace MeowCursor.Safety;

/// <summary>Everything that decides whether the system cursor may be hidden right now. The default value is safe.</summary>
internal readonly record struct DesktopState
{
    /// <summary>The user asked for the cursor to be hidden.</summary>
    public bool WantHidden { get; init; }
    public bool GuardReady { get; init; }
    public bool GraphicsReady { get; init; }
    public bool Paused { get; init; }

    /// <summary>Windows shows a desktop that is not ours: a permission prompt, the sign-in screen.</summary>
    public bool SecureDesktop { get; init; }
    public bool SessionLocked { get; init; }
    public bool ExclusiveFullscreen { get; init; }

    /// <summary>A video fills the screen the pointer is on, and the cat would run through it.</summary>
    public bool Video { get; init; }

    /// <summary>The last input was touch or pen, so Windows put its own cursor away.</summary>
    public bool TouchInput { get; init; }

    /// <summary>The window under the pointer is one that is always drawn above the cat, such as the Start menu.</summary>
    public bool Covered { get; init; }
}

internal readonly record struct CursorDecision(bool ShowCat, bool HideCursor);

internal static class CursorGate
{
    /// <summary>The cursor is only ever hidden while the cat is really visible in its place.</summary>
    public static CursorDecision Decide(DesktopState s)
    {
        var showCat = s.GraphicsReady && !s.Paused && !s.SecureDesktop && !s.SessionLocked && !s.ExclusiveFullscreen && !s.Video && !s.TouchInput;
        return new CursorDecision(showCat, showCat && s.WantHidden && s.GuardReady && !s.Covered);
    }
}
