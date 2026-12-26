using System.Text.Encodings.Web;
using System.Text.Json;
using System.Text.Json.Serialization;

namespace MeowCursor.Core.Coats;

/// <summary>Reads and writes a coat as JSON.</summary>
public static class CoatFile
{
    internal static JsonSerializerOptions Options { get; } = new()
    {
        PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
        RespectNullableAnnotations = true,   // "eye": null is a broken file, not an empty colour
        DefaultIgnoreCondition = JsonIgnoreCondition.WhenWritingNull,
        Encoder = JavaScriptEncoder.UnsafeRelaxedJsonEscaping,   // names stay readable; this is a file, not a web page
    };

    public static Coat Load(string path)
    {
        using var file = File.OpenRead(path);
        return JsonSerializer.Deserialize<Coat>(file, Options) ?? throw new JsonException("The file is empty.");
    }
}
