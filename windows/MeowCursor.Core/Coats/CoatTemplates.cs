using System.Text.Json;

namespace MeowCursor.Core.Coats;

/// <summary>The 13 basic coats. The Mac version writes them to windows/golden/templates, and the program carries those files.</summary>
public static class CoatTemplates
{
    /// <summary>In the order the control panel shows them.</summary>
    private static readonly string[] Order =
        ["white", "black", "grey", "tuxedo", "greywhite", "cow", "orange", "orangewhite", "tabby", "silver", "calico", "tortie", "siamese"];

    // One by one: at the start of the program only the first pick is needed.
    private static readonly Dictionary<string, Lazy<Coat>> Loaded = Order.ToDictionary(id => id, id => new Lazy<Coat>(() => Load(id)));
    private static readonly Lazy<IReadOnlyList<Coat>> Everything = new(() => Order.Select(id => Loaded[id].Value).ToList());

    public static IReadOnlyList<Coat> All => Everything.Value;

    /// <summary>The cat that is there before the user made one.</summary>
    public static Coat FirstPick => Loaded["calico"].Value;

    private static Coat Load(string id)
    {
        using var stream = typeof(CoatTemplates).Assembly.GetManifestResourceStream($"template.{id}.json")
            ?? throw new InvalidOperationException($"The coat {id} is missing from the program.");
        return JsonSerializer.Deserialize<Coat>(stream, CoatFile.Options) ?? throw new JsonException($"The coat {id} is empty.");
    }
}
