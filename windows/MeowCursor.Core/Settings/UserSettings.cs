using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Text;

namespace MeowCursor.Core.Settings;

/// <summary>What is drawn on the click.</summary>
public enum MarkerChoice
{
    Laser,
    Paw,

    /// <summary>The cursor of the system stays, and the cat walks beside it.</summary>
    Arrow,
    None,
}

/// <summary>Everything the user can choose. Never changes: every choice gives a new one. Port of Settings.swift.</summary>
public sealed record UserSettings
{
    /// <summary>100% in the control panel; 50% to 200% are possible.</summary>
    public const double DefaultScale = 87, LeastScale = DefaultScale * 0.5, MostScale = DefaultScale * 2;

    /// <summary>The cat that is the pointer. Empty or unknown means the first one.</summary>
    public string CatId { get; init; } = "";

    /// <summary>The size of the cat: points for one unit.</summary>
    public double Scale { get; init; } = DefaultScale;
    public MarkerChoice Marker { get; init; } = MarkerChoice.Laser;
    public bool Effects { get; init; } = true;
    public bool Rest { get; init; } = true;
    public bool Paused { get; init; }

    /// <summary>Pictures and recordings of the screen, and what others see of it in a meeting, show no cat and so no pointer.</summary>
    public bool HidesFromCapture { get; init; }

    /// <summary>Null follows Windows.</summary>
    public Language? Language { get; init; }

    /// <summary>Body shapes the user changed, by cat. Cats without a change are not in here.</summary>
    public IReadOnlyDictionary<string, Physique> Physiques { get; init; } = new Dictionary<string, Physique>();
    public IReadOnlyDictionary<string, CoatEdit> CoatEdits { get; init; } = new Dictionary<string, CoatEdit>();
    public (double Width, double Height)? PanelSize { get; init; }
    public bool LaunchedOnce { get; init; }

    /// <summary>The cat appears when the user signs in. What Windows really does is in its own list, see StartupEntry.</summary>
    public bool StartsWithWindows { get; init; } = true;

    /// <summary>The cat with all changes of the user. Always draw this one.</summary>
    public Coat Dressed(Coat cat)
    {
        var dressed = CoatEdits.TryGetValue(cat.Id, out var edit) ? cat.Applying(edit) : cat;
        return Physiques.TryGetValue(cat.Id, out var physique) ? dressed with { Physique = physique } : dressed;
    }

    public UserSettings WithScale(double scale) => this with { Scale = double.IsFinite(scale) ? Math.Clamp(scale, LeastScale, MostScale) : DefaultScale };

    /// <summary>Changes the body shape. Back at the standard, the entry goes away.</summary>
    /// <param name="cat">The original cat, not the dressed one.</param>
    /// <param name="wanted">The new shape.</param>
    public UserSettings Reshape(Coat cat, Physique wanted) =>
        this with { Physiques = Physiques.With(cat.Id, wanted.LooksLike(cat.Home()) ? null : wanted) };

    /// <summary>Changes one colour, null brings back the original. The cat has to be the original one.</summary>
    /// <param name="cat">The original cat.</param>
    /// <param name="id">A swatch; "eye" means both eyes, "eyeL" and "eyeR" only one of them.</param>
    /// <param name="hex">The new colour.</param>
    public UserSettings Paint(Coat cat, string id, string? hex) => Edit(cat, e => e with
    {
        Colors = id switch
        {
            "eye" => e.Colors.With("eye", hex).With("eyeR", cat.EyeR is null ? null : hex),
            // The right eye keeps the colour it has now, also when it only followed the left one so far.
            "eyeL" => e.Colors.With("eyeR", e.Colors.GetValueOrDefault("eyeR") ?? cat.EyeR ?? e.Colors.GetValueOrDefault("eye") ?? cat.Eye).With("eye", hex),
            "eyeR" => e.Colors.With("eyeR", hex ?? cat.ColorOf("eyeR")),
            _ => e.Colors.With(id, hex),
        },
        // Picking a colour for a collar means that the cat should wear it.
        Wear = id == "collar" && hex is not null && (e.Wear ?? cat.Wears()) == CollarWear.Off ? CollarWear.Band : e.Wear,
    });

    /// <summary>Puts a collar on, with or without a bell, or takes it off. The cat has to be the original one.</summary>
    public UserSettings Wear(Coat cat, CollarWear wear) => Edit(cat, e => e with { Wear = wear });

    /// <summary>Replaces everything that was painted with the brush. The cat has to be the original one.</summary>
    public UserSettings Draw(Coat cat, IReadOnlyList<CoatShape> painted) => Edit(cat, e => e with { Painted = painted });

    public IReadOnlyList<CoatShape> PaintedOn(Coat cat) => CoatEdits.GetValueOrDefault(cat.Id)?.Painted ?? [];

    /// <summary>Switches a patch on or off. The cat has to be the original one.</summary>
    public UserSettings Flip(Coat cat, string group) => Edit(cat, e =>
    {
        var hidden = (e.Hidden ?? cat.Hidden ?? []).ToHashSet();
        if (!hidden.Remove(group)) hidden.Add(group);
        return e with { Hidden = hidden.Order(StringComparer.Ordinal).ToList() };
    });

    public UserSettings ResetCoat(Coat cat) => this with { CoatEdits = CoatEdits.With(cat.Id, null) };

    /// <summary>A removed cat takes its changes with it.</summary>
    public UserSettings Forget(string id) => this with { Physiques = Physiques.With(id, null), CoatEdits = CoatEdits.With(id, null) };

    private UserSettings Edit(Coat cat, Func<CoatEdit, CoatEdit> change)
    {
        var edit = change(CoatEdits.GetValueOrDefault(cat.Id) ?? new CoatEdit());
        // A right eye without a colour of its own follows the left one, so it is compared with the new left one.
        var right = cat.EyeR ?? edit.Colors.GetValueOrDefault("eye") ?? cat.Eye;
        edit = edit with { Colors = edit.Colors.Where(c => !string.Equals(c.Value, c.Key == "eyeR" ? right : cat.ColorOf(c.Key), StringComparison.OrdinalIgnoreCase)).ToDictionary() };
        if (edit.Painted is { Count: 0 }) edit = edit with { Painted = null };
        if (edit.Wear == cat.Wears()) edit = edit with { Wear = null };
        if (edit.Hidden is { } hidden && hidden.ToHashSet().SetEquals(cat.Hidden ?? [])) edit = edit with { Hidden = null };
        return this with { CoatEdits = CoatEdits.With(cat.Id, edit.IsEmpty ? null : edit) };
    }
}

public static class PhysiqueLooks
{
    /// <summary>The shape a cat has without any change by the user.</summary>
    public static Physique Home(this Coat cat) => cat.Physique ?? Standard;

    /// <summary>The same percentages in the control panel count as the same shape.</summary>
    public static bool LooksLike(this Physique a, Physique b) => Physique.Fields.All(f => MathF.Abs(f.Get(a) - f.Get(b)) < 0.004f);

    private static readonly Physique Standard = new();
}

internal static class DictionaryChanges
{
    /// <summary>A copy with one entry changed, or removed when the value is null.</summary>
    public static IReadOnlyDictionary<string, T> With<T>(this IReadOnlyDictionary<string, T> all, string key, T? value) where T : class
    {
        var copy = all.ToDictionary();
        if (value is null) copy.Remove(key);
        else copy[key] = value;
        return copy;
    }
}
