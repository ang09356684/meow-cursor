using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Text;
using MeowCursor.Drawing;

namespace MeowCursor.Desktop;

/// <summary>Everything the desktop thread has to know about the user's choices. Never changes; a new choice is a new one.</summary>
internal sealed record CatLook
{
    public const float DefaultScale = 87;   // Settings.defaultScale in the Mac version, 100% in the control panel

    /// <summary>With the user's own colours and body shape already applied.</summary>
    public required Coat Coat { get; init; }
    public float Scale { get; init; } = DefaultScale;
    public MarkerChoice Marker { get; init; } = MarkerChoice.Laser;
    public bool Effects { get; init; } = true;
    public bool Rest { get; init; } = true;
    public Language Language { get; init; } = Language.English;

    public Physique Physique => Coat.Physique ?? Standard;

    private static readonly Physique Standard = new();
}
