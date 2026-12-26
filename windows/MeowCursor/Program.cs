using System.Globalization;
using System.Windows.Forms;
using MeowCursor.Core.Text;
using MeowCursor.Guard;
using MeowCursor.Tray;

namespace MeowCursor;

internal static class Program
{
    private const string InstanceName = @"Local\MeowCursor.Instance";

    [STAThread]
    private static int Main(string[] args)
    {
        ApplicationConfiguration.Initialize();
        var (options, _) = TestOptions.Parse(args);
        // First of all, even when another copy is running: that copy may be stuck with the cursor hidden.
        // A healthy copy hides it again within half a second.
        Log.Write($"start, cursor restored = {SystemCursor.Restore()}");
        using var instance = new Mutex(initiallyOwned: true, InstanceName, out var isFirst);
        if (!isFirst)
        {
            var texts = new Texts(Languages.Match([CultureInfo.CurrentUICulture.Name]));
            MessageBox.Show(texts["win.running"], texts["app.name"], MessageBoxButtons.OK, MessageBoxIcon.Information);
            return 1;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            SystemCursor.Restore();
            if (e.ExceptionObject is Exception error) Log.Write("unhandled", error);
        };
        using var app = new TrayApp(options);
        Application.Run(app);
        return 0;
    }
}
