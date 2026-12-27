using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Text;
using MeowCursor.Core.Settings;

namespace MeowCursor.Desktop;

/// <summary>Everything the desktop thread has to know about the user's choices. Never changes; a new choice is a new one.</summary>
internal sealed record CatLook
{
    /// <summary>With the user's own colours and body shape already applied.</summary>
    public required Coat Coat { get; init; }
    public float Scale { get; init; } = (float)UserSettings.DefaultScale;
    public MarkerChoice Marker { get; init; } = MarkerChoice.Laser;

    /// <summary>False when the user wants to keep the arrow.</summary>
    public bool HidesSystemCursor => Marker != MarkerChoice.Arrow;
    public bool Effects { get; init; } = true;
    public bool Rest { get; init; } = true;

    /// <summary>Not in pictures and recordings of the screen.</summary>
    public bool HidesFromCapture { get; init; }
    public Language Language { get; init; } = Language.English;

    public Physique Physique => Coat.Home();
}
