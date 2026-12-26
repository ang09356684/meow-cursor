using MeowCursor.Core.Coats;
using MeowCursor.Core.Text;

namespace MeowCursor.Panel;

/// <summary>Says in words people understand why a file could not be read or written.</summary>
internal static class PanelNotice
{
    // Windows error numbers, from winerror.h
    private const int WriteProtected = 19, HandleDiskFull = 39, DiskFull = 112;

    public static bool CanExplain(Exception e) => e is CatFileException or IOException or UnauthorizedAccessException or NotSupportedException or ArgumentException;

    public static string Explain(Texts texts, string whatFailed, Exception e)
    {
        var reason = e switch
        {
            CatFileException { Problem: CatFileProblem.Unreadable } => texts["why.unreadable"],
            CatFileException { Problem: CatFileProblem.Newer } => texts["why.newer"],
            CatFileException => texts["why.notcat"],
            UnauthorizedAccessException => texts["why.denied"],
            IOException io when (io.HResult & 0xFFFF) is DiskFull or HandleDiskFull => texts["why.full"],
            IOException io when (io.HResult & 0xFFFF) == WriteProtected => texts["why.readonly"],
            _ => texts.Format("why.other", $"0x{e.HResult:X8}"),
        };
        return texts.Format("notice", whatFailed, reason);
    }
}
