namespace MeowCursor.Desktop;

/// <summary>A part of the desktop in physical pixels. Right and bottom are just outside.</summary>
internal readonly record struct PixelArea(int Left, int Top, int Right, int Bottom)
{
    public bool Covers(PixelArea other) => Left <= other.Left && Top <= other.Top && Right >= other.Right && Bottom >= other.Bottom;
}

/// <summary>What a window of another program looks like from outside.</summary>
/// <param name="Kind">The name of its window class.</param>
/// <param name="Area">Where it is.</param>
/// <param name="IsMaximised">It fills the screen because the user maximised it.</param>
/// <param name="HasTitle">It has a title bar.</param>
internal readonly record struct WindowLook(string Kind, PixelArea Area, bool IsMaximised, bool HasTitle)
{
    /// <summary>Parts of Windows that are as large as the screen: the desktop itself, and the choice of windows with Alt+Tab (Windows 11, then 10).</summary>
    private static readonly string[] Shell = ["Progman", "WorkerW", "XamlExplorerHostIslandWindow", "MultitaskingViewFrame"];

    /// <summary>
    /// True for a program in full screen. A maximised window can be just as large when the taskbar hides itself, but it keeps
    /// its title bar.
    /// </summary>
    /// <param name="screen">The whole monitor, with the taskbar.</param>
    public bool Fills(PixelArea screen) => Area.Covers(screen) && !(IsMaximised && HasTitle) && !Shell.Contains(Kind);
}
