using System.Windows;
using System.Windows.Controls;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Core.Panel;
using MeowCursor.Core.Settings;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel.Pages;

/// <summary>The body shape: four ready ones, and a slider for every part.</summary>
internal static class ShapePage
{
    private const double PercentWidth = 44;

    public static UIElement Build(Ui ui)
    {
        var letters = ui.Context.Letters;
        var groups = Physique.Fields.GroupBy(f => f.Group).ToList();
        var side = letters.Room([ui["preset"], .. groups.Select(g => ui[$"shape.group.{g.Key}"])], 16, hand: true, 78, 112, gap: 12);
        var name = letters.Room(Physique.Fields.Select(f => ui[$"shape.{f.Id}"]), 14, hand: false, 68, 112, gap: 8);

        var presets = Ui.Shared(PanelPreset.All.Select(p => Preset(ui, p)).ToList());
        presets.Width = PanelView.PageInner - side;
        var page = Ui.Column(Ui.Ends(Title(ui, ui["preset"], side), presets));
        page.Margin = new Thickness(0, 8, 0, 0);

        var standard = ui.Note(ui["standard"]);
        standard.HorizontalAlignment = HorizontalAlignment.Center;
        page.Children.Add(new Grid { Margin = new Thickness(side + name, 6, PercentWidth, 0), Children = { standard } });
        foreach (var group in groups)
        {
            var sliders = Ui.Column([.. group.Select(f => Slider(ui, f, name))]);
            sliders.Width = PanelView.PageInner - side;
            var title = Title(ui, ui[$"shape.group.{group.Key}"], side);
            (title.VerticalAlignment, title.Margin) = (VerticalAlignment.Top, new Thickness(0, 9, 0, 0));
            var row = Ui.Ends(title, sliders);
            row.Margin = new Thickness(0, 0, 0, 10);
            page.Children.Add(row);
        }
        return page;
    }

    private static Viewbox Title(Ui ui, string text, double width)
    {
        var title = Ui.Fit(ui.Hand(text, 16), width - 8, HorizontalAlignment.Left);
        title.VerticalAlignment = VerticalAlignment.Center;
        return title;
    }

    private static UIElement Preset(Ui ui, PanelPreset preset)
    {
        var context = ui.Context;
        Physique Target() => preset.On(context.Cat.Home());
        var picture = ui.Add(new StickerPicture { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center }, p =>
        {
            if (context.Dragging) return;
            if (context.Art.Preset(context.Dressed with { Physique = Target() }, preset.Id) is { } sticker) p.Show(sticker.Image, sticker.Size, context.Theme);
        });
        var title = ui[$"preset.{preset.Id}"];
        var content = Ui.Column(new Grid { Width = 92, Height = 86, Children = { picture } }, Ui.Fit(ui.Label(title), 96));
        content.Margin = new Thickness(6, 4, 6, 7);
        return ui.Pick(context.Texts.Format("preset.apply", title), content, () => context.Change(s => s.Reshape(context.Cat, Target())), () => context.Dressed.Home().LooksLike(Target()));
    }

    private static UIElement Slider(Ui ui, PhysiqueField field, double nameWidth)
    {
        var context = ui.Context;
        var title = ui[$"shape.{field.Id}"];
        var home = Math.Round(field.Get(context.Cat.Home()), 2);
        double Now() => Math.Round(field.Get(context.Dressed.Home()), 2);

        var slider = ui.Add(new ButtonSlider(title, field.Min, field.Max, home) { ToolTip = ui["standard.double"] }, s => s.Update(Now(), context.Theme));
        slider.Picked += value => context.Change(s => s.Reshape(context.Cat, field.With(context.Dressed.Home(), (float)value)));
        slider.Editing += on => context.Dragging = on;

        var percent = ui.Add(ui.Note("", _ => context.Theme.Ink), t =>
        {
            var same = Math.Abs(Now() - home) < 0.004;
            t.Text = $"{Now() * 100:0}%";
            t.FontWeight = same ? FontWeights.Normal : FontWeights.SemiBold;
            t.Foreground = Paint.Brush(same ? context.Theme.Soft : context.Theme.Ink);
        });
        (percent.Width, percent.TextAlignment, percent.VerticalAlignment) = (PercentWidth, TextAlignment.Right, VerticalAlignment.Center);
        var label = Ui.Fit(ui.Label(title), nameWidth - 6, HorizontalAlignment.Left);
        (label.Width, label.Margin) = (nameWidth - 6, new Thickness(0, 0, 6, 0));
        DockPanel.SetDock(label, Dock.Left);
        DockPanel.SetDock(percent, Dock.Right);
        return new DockPanel { Height = 38, Children = { label, percent, slider } };
    }
}
