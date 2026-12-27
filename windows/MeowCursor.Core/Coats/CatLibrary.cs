using System.Text.Json;

namespace MeowCursor.Core.Coats;

/// <summary>
/// The user's cats, one JSON file each. The program comes without any cat, so on the first start one is put there and the
/// user is asked to make their own. Port of CatLibrary.swift. Used from one thread.
/// </summary>
public sealed class CatLibrary
{
    private readonly string? folder;
    private readonly Action<string> discard;
    private readonly List<Coat> cats;

    /// <param name="folder">Where the files are; null keeps everything in memory, for tests.</param>
    /// <param name="starterName">The name of the cat that is there at first.</param>
    /// <param name="discard">Moves a file to the recycle bin.</param>
    public CatLibrary(string? folder, string starterName, Action<string> discard)
    {
        this.folder = folder;
        this.discard = discard;
        cats = folder is null ? [] : LoadAll(folder);
        if (cats.Count > 0) return;
        var first = Made(CoatTemplates.FirstPick, starterName);
        cats.Add(first);
        Starter = first.Id;
        try
        {
            Save(first);
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // It still works without a file; the next start simply puts another one there.
            Trouble?.Invoke("could not save the first cat", e);
        }
    }

    /// <summary>Something went wrong that the user does not need to know.</summary>
    public static event Action<string, Exception>? Trouble;

    /// <summary>A cat was added, changed or removed.</summary>
    public event Action? Changed;

    /// <summary>Never empty.</summary>
    public IReadOnlyList<Coat> Cats => cats;

    /// <summary>The cat that was put there on this start, until the user made their first one.</summary>
    public string? Starter { get; private set; }

    public Coat? Find(string id) => cats.Find(c => c.Id == id);

    /// <summary>Adds a cat with a basic coat.</summary>
    public Coat Add(Coat template, string name)
    {
        var cat = Made(template, name);
        Save(cat);
        cats.Add(cat);
        Changed?.Invoke();
        return cat;
    }

    /// <summary>The first own cat takes the place of the one that was there, instead of being a second one.</summary>
    public Coat Adopt(Coat template, string name)
    {
        var i = cats.FindIndex(c => c.Id == Starter);
        if (i < 0) return Add(template, name);
        var cat = Made(template, name) with { Id = cats[i].Id, Order = cats[i].Order };
        Save(cat);
        cats[i] = cat;
        Starter = null;
        Changed?.Invoke();
        return cat;
    }

    public void EndWelcome() => Starter = null;

    /// <summary>A cat from somebody else. When there is already one that looks the same, that one is used.</summary>
    public Coat Bring(Coat cat)
    {
        var wanted = CatFile.Plain(cat);
        if (cats.Find(c => CatFile.Plain(c).AsSpan().SequenceEqual(wanted)) is { } known) return known;
        return Starter is not null ? Adopt(cat, cat.Name) : Add(cat, cat.Name);
    }

    public void Rename(string id, string name)
    {
        var i = cats.FindIndex(c => c.Id == id);
        if (i < 0) return;
        var cat = cats[i] with { Name = CatNames.Clean(name, cats[i].Name) };
        Save(cat);
        cats[i] = cat;
        Changed?.Invoke();
    }

    /// <summary>The last one has to stay: a pointer without a cat is no pointer.</summary>
    public bool CanRemove(string id) => cats.Count > 1 && Find(id) is not null;

    /// <summary>The file goes to the recycle bin, so it can be brought back.</summary>
    public void Remove(string id)
    {
        if (!CanRemove(id)) return;
        if (PathOf(id) is { } path && File.Exists(path)) discard(path);
        cats.RemoveAll(c => c.Id == id);
        Changed?.Invoke();
    }

    /// <summary>A broken file is left out and does not disturb the others.</summary>
    private static List<Coat> LoadAll(string folder)
    {
        if (!Directory.Exists(folder)) return [];
        var found = new List<Coat>();
        foreach (var path in Directory.EnumerateFiles(folder, "*.json"))
        {
            try
            {
                var cat = CoatFile.Load(path);
                // People may copy files into the folder themselves.
                if (!CatFile.IsSound(cat)) throw new JsonException("The cat cannot be drawn.");
                found.Add(cat with
                {
                    Hidden = cat.Hidden is null ? null : cat.Groups().Intersect(cat.Hidden).ToList(),
                    Collar = CatFile.HexOrNothing(cat.Collar),
                    BellColor = CatFile.HexOrNothing(cat.BellColor),
                });
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException or JsonException)
            {
                Trouble?.Invoke("a cat file could not be read", e);
            }
        }
        return found.Where(c => IsOwnId(c.Id)).OrderBy(c => c.Order ?? 99).ThenBy(c => c.Id, StringComparer.Ordinal).ToList();
    }

    private Coat Made(Coat template, string name) => template with
    {
        Id = $"my-{Guid.NewGuid():N}"[..11],
        Name = CatNames.Clean(name, template.Name),
        Order = (cats?.Max(c => c.Order) ?? 0) + 1,
    };

    /// <summary>The number becomes a file name, so nothing else is allowed in it.</summary>
    private static bool IsOwnId(string id) => id.Length is > 0 and <= 40 && id.All(c => char.IsAsciiLetterOrDigit(c) || c is '-' or '_');

    private string? PathOf(string id) => folder is null ? null : Path.Combine(folder, id + ".json");

    private void Save(Coat cat)
    {
        if (PathOf(cat.Id) is not { } path) return;
        Directory.CreateDirectory(folder!);
        SafeFile.Write(path, JsonSerializer.SerializeToUtf8Bytes(cat, new JsonSerializerOptions(CoatFile.Options) { WriteIndented = true }));
    }
}
