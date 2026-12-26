namespace MeowCursor.Core;

public static class SafeFile
{
    /// <summary>Writes next to the file first and then swaps, so a crash never leaves half a file.</summary>
    public static void Write(string path, ReadOnlySpan<byte> data)
    {
        var fresh = path + ".new";
        File.WriteAllBytes(fresh, data);
        File.Move(fresh, path, overwrite: true);
    }
}
