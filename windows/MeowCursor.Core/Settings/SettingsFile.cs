using System.Text.Json;
using System.Text.Json.Nodes;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Text;

namespace MeowCursor.Core.Settings;

/// <summary>Reads and writes the settings. A value that makes no sense becomes the default, and the others stay.</summary>
public static class SettingsFile
{
    public static byte[] ToJson(UserSettings s) => JsonSerializer.SerializeToUtf8Bytes(new JsonObject
    {
        ["catID"] = s.CatId,
        ["scale"] = s.Scale,
        ["marker"] = s.Marker.ToString().ToLowerInvariant(),
        ["effects"] = s.Effects,
        ["rest"] = s.Rest,
        ["paused"] = s.Paused,
        ["capture"] = s.HidesFromCapture,
        ["language"] = s.Language?.Code(),
        ["physiques"] = JsonSerializer.SerializeToNode(s.Physiques, CoatFile.Options),
        ["coatEdits"] = JsonSerializer.SerializeToNode(s.CoatEdits, CoatFile.Options),
        ["panelSize"] = s.PanelSize is { } size ? new JsonArray(size.Width, size.Height) : null,
        ["launchedOnce"] = s.LaunchedOnce,
        ["startsWithWindows"] = s.StartsWithWindows,
    }, new JsonSerializerOptions(CoatFile.Options) { WriteIndented = true });

    public static UserSettings FromJson(ReadOnlySpan<byte> json) => TryFromJson(json) ?? new UserSettings();

    /// <summary>Null when this is not a settings file at all.</summary>
    public static UserSettings? TryFromJson(ReadOnlySpan<byte> json)
    {
        JsonObject? file;
        try
        {
            file = JsonNode.Parse(json) as JsonObject;
        }
        catch (JsonException)
        {
            return null;
        }
        if (file is null) return null;
        var defaults = new UserSettings();
        return defaults with
        {
            CatId = Read<string>(file, "catID") ?? defaults.CatId,
            Scale = Read<double?>(file, "scale") is { } scale ? defaults.WithScale(scale).Scale : defaults.Scale,
            Marker = Enum.TryParse<MarkerChoice>(Read<string>(file, "marker"), ignoreCase: true, out var marker) && Enum.IsDefined(marker) ? marker : defaults.Marker,
            Effects = Read<bool?>(file, "effects") ?? defaults.Effects,
            Rest = Read<bool?>(file, "rest") ?? defaults.Rest,
            Paused = Read<bool?>(file, "paused") ?? defaults.Paused,
            HidesFromCapture = Read<bool?>(file, "capture") ?? defaults.HidesFromCapture,
            Language = Languages.FromCode(Read<string>(file, "language")),
            Physiques = ReadEach<Physique>(file, "physiques"),
            CoatEdits = ReadEach<CoatEdit>(file, "coatEdits").ToDictionary(e => e.Key, e => OnlyDrawable(e.Value)),
            PanelSize = Read<double[]>(file, "panelSize") is [var width and > 0 and < 10_000, var height and > 0 and < 10_000] ? (width, height) : null,
            LaunchedOnce = Read<bool?>(file, "launchedOnce") ?? defaults.LaunchedOnce,
            StartsWithWindows = Read<bool?>(file, "startsWithWindows") ?? defaults.StartsWithWindows,
        };
    }

    /// <summary>A broken shape would fail every time the cat is drawn, so it is left out here.</summary>
    private static CoatEdit OnlyDrawable(CoatEdit edit)
    {
        if (edit.Painted is null) return edit;
        var good = edit.Painted.Where(s => s is { Pts.Length: > 2, Line: null } && Coat.PartIndex(s.Part) >= 0 && CoatBrush.Colors.Contains(s.Color)
            && s.Pts.All(p => p is [var a, var b] && float.IsFinite(a) && float.IsFinite(b))).ToList();
        return edit with { Painted = good.Count == 0 ? null : good };
    }

    private static IReadOnlyDictionary<string, T> ReadEach<T>(JsonObject file, string key) where T : class
    {
        var result = new Dictionary<string, T>();
        if (file[key] is not JsonObject entries) return result;
        foreach (var (id, _) in entries)
            if (Read<T>(entries, id) is { } value) result[id] = value;
        return result;
    }

    private static T? Read<T>(JsonObject file, string key)
    {
        try
        {
            return file[key] is { } node ? node.Deserialize<T>(CoatFile.Options) : default;
        }
        catch (JsonException)
        {
            return default;
        }
    }
}
