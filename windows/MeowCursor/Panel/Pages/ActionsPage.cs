using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Core.Settings;
using MeowCursor.Desktop;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel.Pages;

/// <summary>Try the motions, and set the size of the cat, the marker, effects and rest.</summary>
internal static class ActionsPage
{
    private const double LeftColumn = 240, MarkerWidth = 56;   // four markers beside each other, with the yarn around the picked one
    private const double ArrowSize = 1.05;

    public static UIElement Build(Ui ui)
    {
        var letters = ui.Context.Letters;
        var names = letters.Room(PanelMotion.Rows.Select(r => ui[$"row.{r.Id}"]), 16, hand: true, 68, 92, gap: 8);
        var page = Ui.Column();
        page.Margin = new Thickness(0, 8, 0, 0);
        foreach (var row in PanelMotion.Rows)
        {
            var title = Ui.At(Ui.Fit(ui.Hand(ui[$"row.{row.Id}"], 16), names - 6, HorizontalAlignment.Left), new Thickness());
            title.Width = names - 6;
            var stickers = Ui.Shared(row.Actions.Select(a => Motion(ui, a, tall: row.Actions.Count < 5)).ToList());
            var line = Ui.Ends(title, stickers);
            stickers.Width = PanelView.PageInner - names;
            line.Margin = new Thickness(0, 0, 0, 6);
            page.Children.Add(line);
        }
        page.Children.Add(ui.Divider(4, 8));
        page.Children.Add(Size(ui));
        page.Children.Add(Tuning(ui));
        return page;
    }

    private static UIElement Motion(Ui ui, PanelAction action, bool tall)
    {
        var fit = tall ? new Size(108, 88) : new Size(86, 74);
        var picture = ui.Add(new StickerPicture { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center }, p =>
        {
            if (ui.Context.Dragging) return;
            if (ui.Context.Art.Motion(ui.Context.Dressed, action, tall ? 78 : 68, fit) is { } sticker) p.Show(sticker.Image, sticker.Size, ui.Context.Theme);
        });
        string title = ui[$"action.{action.Mode.Name()}"], trigger = ui[$"trigger.{action.Mode.Name()}"];
        var content = Ui.Column(new Grid { Width = fit.Width, Height = fit.Height, Children = { picture } }, Ui.Fit(ui.Label(title), fit.Width), Ui.Fit(ui.Note(trigger), fit.Width));
        content.Margin = new Thickness(0, 4, 0, 4);
        return ui.Pick(ui.Context.Texts.Format("pair", title, trigger), content, () => ui.Context.Play(action.Mode), () => ui.Context.Stage.Playing == action.Mode, new Thickness(-2, 0, -2, 0));
    }

    private static UIElement Size(Ui ui)
    {
        static double Percent(UserSettings s) => Math.Round(s.Scale / UserSettings.DefaultScale * 100);
        var percent = ui.Add(ui.Note(""), t => t.Text = $"{Percent(ui.Context.Settings):0}%");
        percent.Margin = new Thickness(8, 1, 0, 0);
        var slider = ui.Add(new YarnSlider(ui["size.cat"], PanelView.PageLead), s => s.Update(Percent(ui.Context.Settings), ui.Context.Theme));
        slider.Picked += value => ui.Context.Change(s => s.WithScale(value / 100 * UserSettings.DefaultScale));
        return Ui.Column(Ui.Row(ui.Label(ui["size"]), percent), slider);
    }

    private static UIElement Tuning(Ui ui)
    {
        var markers = Ui.Column(ui.Label(ui["marker"]), Ui.At(Ui.Row([.. Enum.GetValues<MarkerChoice>().Select(m => Marker(ui, m))]), new Thickness(0, 4, 0, 0)));
        var left = Ui.Column(markers, Switch(ui, "effects", () => ui.Context.Settings.Effects, on => ui.Context.Change(s => s with { Effects = on })));
        left.Width = LeftColumn;
        var right = Ui.Column(Switch(ui, "rest", () => ui.Context.Settings.Rest, on => ui.Context.Change(s => s with { Rest = on })));
        // An older Windows cannot do it, and a switch that does nothing would be worse than none.
        if (OverlayWindow.CanHideFromCapture)
            right.Children.Add(Switch(ui, "capture", () => ui.Context.Settings.HidesFromCapture, on => ui.Context.Change(s => s with { HidesFromCapture = on }),
                // Windows draws the arrow itself, so others still see that one.
                () => ui.Context.Settings.Marker == MarkerChoice.Arrow ? "capture.note.arrow" : "capture.note"));
        right.Children.Add(Switch(ui, "startup", () => ui.Context.StartsWithWindows, on => ui.Context.StartsWithWindows = on));
        right.Margin = new Thickness(16, 0, 0, 0);
        DockPanel.SetDock(left, Dock.Left);
        return new DockPanel { Children = { left, right } };
    }

    private static UIElement Marker(Ui ui, MarkerChoice choice)
    {
        var title = ui[$"marker.{choice.ToString().ToLowerInvariant()}"];
        // "None" is an empty dashed circle. The dot and the paw are drawn exactly as on the desktop.
        FrameworkElement icon = choice switch
        {
            MarkerChoice.None => ui.Drawn((d, size, theme) => d.DrawEllipse(null, Paint.Seam(theme.Soft, 2, 4, 5), new Point(size.Width / 2, size.Height / 2), 12, 12)),
            MarkerChoice.Arrow => ui.Drawn((d, size, _) => Arrow(d, new Point(size.Width / 2 - 6, size.Height / 2 - 10))),
            _ => new Image { Source = ui.Context.Art.Marker(choice), Stretch = Stretch.None },
        };
        (icon.Width, icon.Height) = (MarkerWidth, 40);
        var content = Ui.Column(icon, Ui.Fit(ui.Note(title, t => t.Ink), MarkerWidth));
        (content.Width, content.Height, content.Margin) = (MarkerWidth, 64, new Thickness(0, 4, 0, 4));
        return ui.Pick(ui.Context.Texts.Format("marker.named", title), content, () => ui.Context.Change(s => s with { Marker = choice }), () => ui.Context.Settings.Marker == choice, new Thickness(2));
    }

    /// <summary>The usual arrow of Windows, whatever cursors the user has.</summary>
    /// <param name="d">Where to draw.</param>
    /// <param name="tip">The place it points at.</param>
    private static void Arrow(DrawingContext d, Point tip)
    {
        Point At(double x, double y) => new(tip.X + x * ArrowSize, tip.Y + y * ArrowSize);
        var shape = new StreamGeometry();
        using (var pen = shape.Open())
        {
            pen.BeginFigure(tip, isFilled: true, isClosed: true);
            pen.PolyLineTo([At(0, 17), At(3.9, 13.4), At(6.6, 19.6), At(9.3, 18.4), At(6.7, 12.4), At(12, 12.2)], isStroked: true, isSmoothJoin: true);
        }
        shape.Freeze();
        d.DrawGeometry(Brushes.White, new Pen(Brushes.Black, 1.4) { LineJoin = PenLineJoin.Round }, shape);
    }

    /// <param name="ui">The page.</param>
    /// <param name="key">The words, and with ".note" the line below.</param>
    /// <param name="read">Whether it is on.</param>
    /// <param name="write">The user used it.</param>
    /// <param name="noteKey">When the line below depends on something else.</param>
    private static UIElement Switch(Ui ui, string key, Func<bool> read, Action<bool> write, Func<string>? noteKey = null)
    {
        var note = ui.Add(ui.Note(""), n => n.Text = ui[noteKey?.Invoke() ?? $"{key}.note"]);
        note.TextWrapping = TextWrapping.Wrap;
        return ui.Add(new YarnToggle(ui[key], Ui.Column(ui.Label(ui[key]), note), write), t => t.Update(read(), ui.Context.Theme));
    }
}
