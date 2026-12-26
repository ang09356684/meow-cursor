using System.Globalization;
using MeowCursor.Guard;
using MeowCursor.Tray;

namespace MeowCursor;

internal static class Program
{
    private const string InstanceName = @"Local\MeowCursor.Instance";
    private const string HangOption = "--test-hang-after";   // seconds, for automatic tests of the guard

    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        // First of all, even when another copy is running: that copy may be stuck with the cursor hidden.
        // A healthy copy hides it again within half a second.
        Log.Write($"start, cursor restored = {SystemCursor.Restore()}");
        using var instance = new Mutex(initiallyOwned: true, InstanceName, out var isFirst);
        if (!isFirst)
        {
            MessageBox.Show("Meow Cursor 已經在執行了，圖示在右下角的系統匣。\n\n貓不動的話，按 Ctrl+Alt+Shift+M 結束它，再重新打開。", "Meow Cursor", MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 1;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            SystemCursor.Restore();
            if (e.ExceptionObject is Exception error) Log.Write("unhandled", error);
        };
        using var app = new TrayApp(HangDelay(args));
        Application.Run(app);
        return 0;
    }

    private static TimeSpan? HangDelay(string[] args) =>
        args is [HangOption, var text] && double.TryParse(text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var seconds)
            ? TimeSpan.FromSeconds(seconds)
            : null;
}
