namespace MeowCursor.Guard;

/// <summary>What the main program and the guard say to each other. Both sides use this file.</summary>
public static class GuardProtocol
{
    public const string ExeName = "MeowCursor.Guard.exe";

    private const uint WmApp = 0x8000;

    /// <summary>Guard to main window, once a second. The window answers with <see cref="PingReply"/>.</summary>
    public const uint PingMessage = WmApp + 1;

    /// <summary>Guard to main window: wParam is the guard's process id, lParam a <see cref="GuardStatus"/>.</summary>
    public const uint ReadyMessage = WmApp + 2;

    public const nint PingReply = 0x4D454F57;
}

public enum GuardStatus
{
    /// <summary>Watching, and the emergency hotkey works.</summary>
    Ready = 1,

    /// <summary>Another program owns the emergency hotkey, so the guard did not start.</summary>
    HotkeyTaken = 2,
}
