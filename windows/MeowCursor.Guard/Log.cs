using System.Diagnostics;
using System.Globalization;

namespace MeowCursor.Guard;

/// <summary>A small text log next to the program. Holds events only: no window titles, no paths.</summary>
public static class Log
{
    private const long MaxBytes = 512 * 1024;
    private static readonly Lock Gate = new();
    private static readonly string Folder = Path.Combine(AppContext.BaseDirectory, "logs");
    private static readonly string FilePath = Path.Combine(Folder, $"{AppDomain.CurrentDomain.FriendlyName}.log");

    /// <summary>Leaves the message out: it may contain a folder name, and people paste logs into public issues.</summary>
    public static void Write(string text, Exception e) => Write($"{text}: {e.GetType().Name} 0x{e.HResult:X8}{Environment.NewLine}{e.StackTrace}");

    public static void Write(string text)
    {
        var line = string.Create(CultureInfo.InvariantCulture, $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} [{Environment.ProcessId}] {text}{Environment.NewLine}");
        try
        {
            lock (Gate)
            {
                Directory.CreateDirectory(Folder);
                if (new FileInfo(FilePath) is { Exists: true, Length: > MaxBytes }) File.Delete(FilePath);
                File.AppendAllText(FilePath, line);
            }
        }
        catch (Exception e) when (e is IOException or UnauthorizedAccessException)
        {
            // Logging must never get in the way of giving the cursor back.
            Debug.WriteLine($"{line} (not logged: {e.Message})");
        }
    }
}
