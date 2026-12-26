namespace MeowCursor.Core;

public static class SafeFile
{
    /// <summary>Writes next to the file first and then swaps, so a crash never leaves half a file.</summary>
    public static void Write(string path, ReadOnlySpan<byte> data)
    {
        var fresh = path + ".new";
        using (var file = File.Create(fresh))
        {
            file.Write(data);
            file.Flush(flushToDisk: true);   // or the swap could reach the disk before the content, and the power may fail
        }
        File.Move(fresh, path, overwrite: true);
    }
}
