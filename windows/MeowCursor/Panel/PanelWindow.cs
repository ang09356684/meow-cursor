using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Dwm;

namespace MeowCursor.Panel;

/// <summary>
/// The window around the control panel. Closing it lets go of everything, also of the memory on the graphics card.
/// </summary>
internal sealed class PanelWindow : Window
{
    private const double LeastHeight = 560, MostWidth = 1600, MostHeight = 960;

    private readonly PanelContext context;
    private readonly PanelView view;

    public PanelWindow(PanelContext context)
    {
        this.context = context;
        view = new PanelView(context);
        Title = context.Texts["app.name"];
        Content = view;
        UseLayoutRounding = true;
        SnapsToDevicePixels = true;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        using (var icon = typeof(PanelWindow).Assembly.GetManifestResourceStream("MeowCursor.ico"))
            if (icon is not null) Icon = BitmapFrame.Create(icon, BitmapCreateOptions.None, BitmapCacheOption.OnLoad);
        SourceInitialized += (_, _) =>
        {
            FitToScreen();
            ColourTitleBar();
        };
        KeyDown += (_, e) => view.OnShortcut(e);
        StateChanged += (_, _) => view.Stage.Refresh();
        IsVisibleChanged += (_, _) => view.Stage.Refresh();
        context.Changed += OnChanged;
    }

    protected override void OnClosed(EventArgs e)
    {
        base.OnClosed(e);
        if (WindowState == WindowState.Normal && view.ActualWidth > 0)
        {
            var size = (Math.Round(view.ActualWidth), Math.Round(view.ActualHeight));
            context.Change(s => s with { PanelSize = size });
        }
        context.Changed -= OnChanged;
        view.Detach();
        Content = null;
        context.Art.Dispose();
    }

    private void OnChanged()
    {
        Title = context.Texts["app.name"];
        ColourTitleBar();
    }

    /// <summary>The size is the one of the content; the frame around it is different on every computer.</summary>
    private void FitToScreen()
    {
        var frame = FrameSize();
        var room = SystemParameters.WorkArea;
        var (width, height) = context.Settings.PanelSize ?? (PanelView.Usual.Width, PanelView.Usual.Height);
        MinWidth = Math.Min(PanelView.Usual.Width + frame.Width, room.Width);
        MinHeight = Math.Min(LeastHeight, room.Height);
        (MaxWidth, MaxHeight) = (Math.Max(MostWidth, room.Width) + frame.Width, Math.Max(MostHeight, room.Height) + frame.Height);
        Width = Math.Clamp(width + frame.Width, MinWidth, room.Width);
        Height = Math.Clamp(height + frame.Height, MinHeight, room.Height);
        Left = room.X + (room.Width - Width) / 2;
        Top = room.Y + (room.Height - Height) / 2;
    }

    private Size FrameSize()
    {
        var handle = new HWND(new WindowInteropHelper(this).Handle);
        if (!PInvoke.GetWindowRect(handle, out var outer) || !PInvoke.GetClientRect(handle, out var inner)) return default;
        var scale = VisualTreeHelper.GetDpi(this);
        return new Size((outer.Width - inner.Width) / scale.DpiScaleX, (outer.Height - inner.Height) / scale.DpiScaleY);
    }

    /// <summary>Windows 11 paints the title bar like the paper. Windows 10 only knows light and dark.</summary>
    private void ColourTitleBar()
    {
        if (new WindowInteropHelper(this).Handle is not (not 0 and var handle)) return;
        static uint Colour(System.Numerics.Vector3 c) => (uint)(c.X * 255) | (uint)(c.Y * 255) << 8 | (uint)(c.Z * 255) << 16;
        Set(DWMWINDOWATTRIBUTE.DWMWA_USE_IMMERSIVE_DARK_MODE, context.Theme.Dark ? 1u : 0);
        Set(DWMWINDOWATTRIBUTE.DWMWA_CAPTION_COLOR, Colour(context.Theme.Page));
        Set(DWMWINDOWATTRIBUTE.DWMWA_TEXT_COLOR, Colour(context.Theme.Ink));

        // A Windows that does not know one of them says so, and the usual title bar stays. That is fine.
        unsafe void Set(DWMWINDOWATTRIBUTE attribute, uint value) => _ = PInvoke.DwmSetWindowAttribute(new HWND(handle), attribute, &value, sizeof(uint));
    }
}
