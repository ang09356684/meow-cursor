namespace MeowCursor.Safety;

internal interface ICursor
{
    bool Hide();

    /// <summary>The quick way back.</summary>
    bool Show();

    /// <summary>The thorough way back.</summary>
    bool Restore();
}

internal interface ICat
{
    /// <summary>False when the cat could not be drawn, and then nothing is on the screen.</summary>
    bool TryShow();
    void Hide();
}

/// <summary>
/// Swaps the cat and the system cursor. One of them is visible at any time: the cat appears before the cursor goes,
/// and stays until the cursor is really back. A failed step is tried again at the next call.
/// </summary>
internal sealed class CursorSwitch(ICursor cursor, ICat cat)
{
    private bool wantHidden;

    public bool CatVisible { get; private set; }

    /// <summary>Stays true until Windows confirms that the cursor is back.</summary>
    public bool CursorHidden { get; private set; }

    /// <summary>Windows refused to hide the cursor. Cleared by <see cref="Forgive"/>.</summary>
    public bool HideRefused { get; private set; }

    /// <summary>Returns true when something changed.</summary>
    public bool Apply(CursorDecision wanted)
    {
        var before = (CatVisible, CursorHidden, HideRefused);
        if (wanted.ShowCat && !CatVisible) CatVisible = cat.TryShow();
        wantHidden = wanted.HideCursor && CatVisible && !HideRefused;
        if (wantHidden && !CursorHidden) HideCursor();
        if (!wantHidden && CursorHidden) CursorHidden = !(cursor.Show() || cursor.Restore());
        if (!wanted.ShowCat && CatVisible && !CursorHidden)
        {
            cat.Hide();
            CatVisible = false;
        }
        return before != (CatVisible, CursorHidden, HideRefused);
    }

    /// <summary>Something else may have shown the cursor. Windows keeps no count, so hiding it again is harmless.</summary>
    public void KeepHidden()
    {
        if (CursorHidden && wantHidden) cursor.Hide();
    }

    public void Forgive() => HideRefused = false;

    private void HideCursor()
    {
        CursorHidden = cursor.Hide();
        if (CursorHidden) return;
        HideRefused = true;
        wantHidden = false;
        cursor.Restore();
    }
}
