using System.IO.Compression;
using System.Text.Json;

namespace MeowCursor.Tests.Golden;

/// <summary>Finds windows/golden, the answers of the Mac version. The format is described in its README.</summary>
internal static class GoldenFiles
{
    public static string Folder { get; } = Find("golden");

    /// <summary>The top of the repository, for the files both versions share.</summary>
    public static string Repository { get; } = Path.GetFullPath(Path.Combine(Folder, "..", ".."));

    public static JsonElement Read(string name)
    {
        using var file = File.OpenRead(Path.Combine(Folder, name));
        using Stream stream = name.EndsWith(".gz", StringComparison.Ordinal) ? new GZipStream(file, CompressionMode.Decompress) : file;
        using var document = JsonDocument.Parse(stream);
        return document.RootElement.Clone();
    }

    private static string Find(string name)
    {
        for (var folder = new DirectoryInfo(AppContext.BaseDirectory); folder is not null; folder = folder.Parent)
        {
            var candidate = Path.Combine(folder.FullName, name);
            if (File.Exists(Path.Combine(candidate, "rig.json.gz"))) return candidate;
        }
        throw new DirectoryNotFoundException($"{name} was not found above {AppContext.BaseDirectory}");
    }
}
