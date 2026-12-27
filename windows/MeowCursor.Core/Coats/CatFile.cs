using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace MeowCursor.Core.Coats;

public enum CatFileProblem { Unreadable, NotACat, Newer }

public sealed class CatFileException(CatFileProblem problem, Exception? inner = null) : Exception($"This cat file cannot be used: {problem}.", inner)
{
    public CatFileProblem Problem { get; } = problem;
}

/// <summary>
/// One cat in one file (.meowcat), to give to somebody else. The same format on both systems: docs/11_share_cats.md.
/// The files come from other people, so everything that would take forever to draw, or draw nonsense, is refused.
/// </summary>
public static class CatFile
{
    public const string Extension = ".meowcat";
    public const int Version = 1, MaxBytes = 2_000_000, MaxShapes = 300, MaxPoints = 20_000, MaxGroups = 16;
    private const int MaxColors = 20, MaxWordBytes = 200;
    private const double MaxLength = 1_500;

    /// <summary>
    /// Two more limits than on the Mac: here very wide lines, and lines clipped to a very long outline, take many seconds to
    /// draw. The guard would think the program hangs. The stripiest real cat has 4 and 150, and at
    /// these limits a slow computer still needs less than a second.
    /// </summary>
    private const double MaxStripes = 100, MaxClipping = 5_000, UsualWidth = 0.02;

    /// <summary>
    /// Only the looks: number and order belong to each user, and the notes of the patches mention photos.
    /// Two cats that look the same give the same text.
    /// </summary>
    public static byte[] Plain(Coat coat)
    {
        var looks = coat with
        {
            Id = "cat",
            Order = null,
            Colors = new SortedDictionary<string, string>(coat.Colors.ToDictionary(), StringComparer.Ordinal),
            Shapes = coat.Shapes.Select(s => s with { Note = null }).ToList(),
            Hidden = coat.Hidden is { Count: > 0 } hidden ? hidden : null,
            Collar = HexOrNothing(coat.Collar),
            BellColor = HexOrNothing(coat.BellColor),
        };
        var node = JsonSerializer.SerializeToNode(looks, CoatFile.Options)!.AsObject();
        node["format"] = Version;
        return JsonSerializer.SerializeToUtf8Bytes(new JsonObject(node.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => KeyValuePair.Create(p.Key, p.Value?.DeepClone()))), CoatFile.Options);
    }

    /// <summary>What goes into the file. Read back once, so the other person can certainly read it too.</summary>
    public static byte[] Write(Coat coat)
    {
        var data = Plain(coat);
        Read(data, coat.Name);
        return data;
    }

    public static Coat Load(string path)
    {
        try
        {
            using var file = File.OpenRead(path);
            var data = new byte[MaxBytes + 1];
            var length = file.ReadAtLeast(data, data.Length, throwOnEndOfStream: false);
            return Read(data.AsSpan(0, length), Path.GetFileNameWithoutExtension(path));
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException)
        {
            throw new CatFileException(CatFileProblem.Unreadable, e);
        }
    }

    /// <param name="data">The content of the file.</param>
    /// <param name="fileName">Becomes the name when there is none inside.</param>
    public static Coat Read(ReadOnlySpan<byte> data, string fileName)
    {
        if (data.Length > MaxBytes) throw new CatFileException(CatFileProblem.NotACat);
        try
        {
            if (data.StartsWith(Encoding.UTF8.Preamble)) data = data[Encoding.UTF8.Preamble.Length..];
            var head = JsonSerializer.Deserialize<Head>(data, CoatFile.Options);
            if ((head?.Format ?? 1) > Version) throw new CatFileException(CatFileProblem.Newer);
            var coat = JsonSerializer.Deserialize<Coat>(data, CoatFile.Options);
            if (coat is null || !IsSound(coat)) throw new CatFileException(CatFileProblem.NotACat);
            return coat with
            {
                Name = CatNames.Clean(coat.Name, CatNames.Clean(fileName, "?")),
                Shapes = coat.Shapes.Select(s => s with { Note = null }).ToList(),
                Collar = HexOrNothing(coat.Collar),
                BellColor = HexOrNothing(coat.BellColor),
                // Only what can really be switched. A list of a million names would slow down every picture of this cat.
                Hidden = coat.Hidden is null ? null : coat.Groups().Intersect(coat.Hidden).ToList(),
            };
        }
        catch (JsonException e)
        {
            throw new CatFileException(CatFileProblem.NotACat, e);
        }
    }

    /// <summary>For colours a cat can do without.</summary>
    internal static string? HexOrNothing(string? color) => color is not null && CoatParts.IsHex(color) ? color : null;

    private sealed record Head
    {
        public int? Format { get; init; }
    }

    /// <summary>Can be drawn, and quickly.</summary>
    internal static bool IsSound(Coat c)
    {
        IEnumerable<string> words = [c.Name, .. c.Colors.Keys, .. c.Hidden ?? [], .. c.Shapes.Select(s => s.Group).OfType<string>()];
        IEnumerable<string> colors = [.. c.Colors.Values, c.Eye, c.EyeR ?? c.Eye, c.Nose, c.EarInner, c.Yarn];
        if (!c.Colors.ContainsKey("base") || !c.Colors.ContainsKey("main") || c.Colors.Count > MaxColors || !colors.All(CoatParts.IsHex)) return false;
        if (c.Shapes.Count > MaxShapes || c.Shapes.Any(s => s is null) || c.Groups().Count > MaxGroups) return false;
        if (words.Any(w => w is null || Encoding.UTF8.GetByteCount(w) > MaxWordBytes)) return false;
        return AreShapesSound(c);
    }

    private static bool AreShapesSound(Coat c)
    {
        var points = 0;
        double length = 0, stripes = 0, clipping = 0;
        var mains = new double[Coat.Parts.Count];
        foreach (var shape in c.Shapes)
        {
            var part = Coat.PartIndex(shape.Part);
            if (part < 0 || !c.Colors.ContainsKey(shape.Color) || shape.Space is not (null or "front")) return false;
            if (!IsWithin(shape.Width, 1) || !IsWithin(shape.Fur, 5) || !IsWithin(shape.Alpha, 1)) return false;
            var before = length;
            foreach (var list in new[] { shape.Pts, shape.Line }.OfType<float[][]>())
            {
                points += list.Length;
                if (points > MaxPoints || list.Any(q => q is not { Length: 2 })) return false;
                var places = Array.ConvertAll(list, q => shape.Place(q, Coat.Range(part)));
                // Far outside the texture the curve would be cut into millions of pieces.
                if (places.Any(p => !(p.X is >= -2 and <= 3 && p.Y is >= -2 and <= 3))) return false;
                for (var i = 0; i < places.Length; i++) length += (places[(i + 1) % places.Length] - places[i]).Length;
            }
            var mine = length - before;
            if (shape.Line is not null) stripes += mine * Math.Max(shape.Width ?? UsualWidth, UsualWidth);
            if (shape.Clip == true) clipping += mains[part];
            if (shape.Color == "main") mains[part] += mine;
        }
        return length <= MaxLength && stripes <= MaxStripes && clipping <= MaxClipping;
    }

    private static bool IsWithin(float? value, float most) => value is null or >= 0 && !(value > most);
}

public static class CatNames
{
    /// <summary>The longest name, counted in letters as people see them.</summary>
    public const int Limit = 16;

    public static int LengthOf(string name) => new StringInfo(name).LengthInTextElements;

    /// <summary>Without control characters and outer spaces, and not too long.</summary>
    public static string Clean(string name, string fallback)
    {
        var text = new string(name.Where(c => !char.IsControl(c)).ToArray()).Trim();
        if (text.Length == 0) return fallback;
        var letters = new StringInfo(text);
        return letters.LengthInTextElements > Limit ? letters.SubstringByTextElements(0, Limit) : text;
    }
}
