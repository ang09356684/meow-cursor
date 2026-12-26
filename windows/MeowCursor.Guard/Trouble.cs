namespace MeowCursor.Guard;

/// <summary>Why the guard has to act. It always gives the cursor back.</summary>
public enum Trouble
{
    MainGone,

    /// <summary>The program still runs but closed its window, so it hides nothing any more. It may be showing an error message.</summary>
    WindowGone,
    MainStuck,
    Hotkey,
}

public static class TroubleExtensions
{
    public static bool EndsMain(this Trouble trouble) => trouble is Trouble.MainStuck or Trouble.Hotkey;
}
