using MeowCursor.Desktop;

namespace MeowCursor.Tray;

/// <summary>One line that says what is happening right now, so that a test that did not run is never mistaken for one that did.</summary>
internal static class StatusText
{
    /// <param name="status">What the desktop thread reports.</param>
    /// <param name="secondsLeft">Set while a trial is meant to be running.</param>
    public static string For(LoopStatus status, double? secondsLeft) => status switch
    {
        { Problem: LoopProblem.HotkeyTaken } => "Ctrl+Alt+Shift+M 被別的程式占用，不會藏游標",
        { Problem: LoopProblem.GuardKeepsEnding } => "看守程式一直被結束，不會藏游標",
        { Problem: LoopProblem.CannotHide } => "Windows 不讓程式藏游標",
        { GuardReady: false } => "看守程式啟動中…",
        { CursorHidden: true } when secondsLeft is { } left => $"系統游標藏起來了，還有 {Math.Ceiling(left):0} 秒",
        { CursorHidden: true } => "系統游標藏起來了，會一直藏著",
        _ when secondsLeft is not null => "測試中，但游標還沒藏起來",
        { TrialsFinished: > 0 } => "10 秒測試跑完了，系統游標應該回來了",
        _ => "系統游標沒有藏，還沒開始測試",
    };
}
