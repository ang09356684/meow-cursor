using System.Windows;
using MeowCursor.Core.Text;
using MeowCursor.Drawing;
using MeowCursor.Guard;
using MeowCursor.Panel;
using MeowCursor.Tray;

namespace MeowCursor;

internal static class Program
{
    [STAThread]
    private static int Main(string[] args)
    {
        var (options, files) = TestOptions.Parse(args);
        // First of all, even when another copy is running: that copy may be stuck with the cursor hidden.
        // A healthy copy hides it again within half a second.
        Log.Write($"start, cursor restored = {SystemCursor.Restore()}");
        using var instance = new SingleInstance(isTest: options.DataFolder is not null);
        if (!instance.IsFirst)
        {
            if (instance.Send(files)) return 0;
            var texts = new Texts(SystemLanguage.Current);
            MessageBox.Show(texts["win.running"], texts["app.name"], MessageBoxButton.OK, MessageBoxImage.Information);
            return 1;
        }

        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
        {
            SystemCursor.Restore();
            if (e.ExceptionObject is Exception error) Log.Write("unhandled", error);
        };
        GraphicsDevice.WithoutCard = options.WithoutCard;
        var app = new Application { ShutdownMode = ShutdownMode.OnExplicitShutdown };
        using var tray = new TrayApp(app, options, options.DataFolder ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "MeowCursor"));
        instance.Opened += opened => app.Dispatcher.BeginInvoke(() => tray.Open(opened));
        instance.Listen();
        if (files.Count > 0) app.Dispatcher.BeginInvoke(() => tray.Open(files));
        app.Run();
        return 0;
    }
}
