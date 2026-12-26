using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Panel;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel.Pages;

/// <summary>The colours: pick what to change, pick a colour, and switch patches on and off. Below it: export, rename, remove.</summary>
internal static class CoatPage
{
    public static UIElement Build(Ui ui)
    {
        var context = ui.Context;
        var swatches = context.Cat.Swatches();
        var picked = swatches.Contains(context.Swatch) ? context.Swatch : swatches.Contains("main") ? "main" : swatches[0];
        var page = Ui.Column(Ui.Shared(swatches.Select(s => Swatch(ui, s, s == picked)).ToList()), ToneEditor.Build(ui, picked));
        page.Margin = new Thickness(0, 4, 0, 0);
        // White cats and cats made from photos have nothing to switch.
        if (context.Cat.Groups() is { Count: > 0 } groups)
        {
            page.Children.Add(ui.Divider(10, 10));
            page.Children.Add(Markings(ui, groups));
        }
        var owner = CatOwner.Build(ui);
        DockPanel.SetDock(owner, Dock.Bottom);
        return new DockPanel { Children = { owner, page } };
    }

    private static UIElement Swatch(Ui ui, string id, bool on)
    {
        var context = ui.Context;
        var title = ui[$"swatch.{id}"];
        bool Changed() => !string.Equals(context.Dressed.ColorOf(id), context.Cat.ColorOf(id), StringComparison.OrdinalIgnoreCase);
        var patch = ui.Drawn((d, size, theme) =>
        {
            Fabric(d, new Rect(size), Coat.Rgb(context.Dressed.ColorOf(id)), theme);
            if (Changed()) d.DrawEllipse(Paint.Brush(theme.Ink), Paint.Line(theme.Page, 1.5), new Point(size.Width - 7, 7), 4, 4);
        });
        (patch.Width, patch.Height) = (42, 36);
        var label = ui.Note(title, t => t.Ink);
        if (on) label.FontWeight = FontWeights.SemiBold;
        var content = Ui.Column(patch, Ui.Fit(label, on ? 54 : 66));
        content.Margin = new Thickness(4, 7, 4, 7);
        return ui.Pick(context.Texts.Format("swatch.named", title), content, () => context.PickSwatch(id), () => on, state: () => ui[Changed() ? "swatch.changed" : "swatch.original"]);
    }

    /// <summary>A small piece of cloth with a seam.</summary>
    private static void Fabric(DrawingContext d, Rect area, Vector3 colour, PanelTheme theme)
    {
        d.DrawRoundedRectangle(Paint.Brush(colour), Paint.Line(theme.Ink, 1, 0.45), area.Inset(0.5), 9, 9);
        d.DrawRoundedRectangle(null, Paint.Seam(PanelTheme.Luminance(colour) > 0.35f ? Vector3.Zero : Vector3.One, 1.2, 3, 3, 0.45), area.Inset(4), 6, 6);
    }

    private static UIElement Markings(Ui ui, IReadOnlyList<string> groups)
    {
        var hint = ui.Note(ui["markings.hint"]);
        hint.TextWrapping = TextWrapping.Wrap;
        var chips = new FlowRow(6) { Margin = new Thickness(0, 6, 0, 0) };
        foreach (var group in groups) chips.Children.Add(Chip(ui, group));
        var title = ui.Hand(ui["markings"], 16);
        DockPanel.SetDock(title, Dock.Left);
        return Ui.Column(new DockPanel { Children = { title, Ui.At(hint, new Thickness(8, 0, 0, 0)) } }, chips);
    }

    private static UIElement Chip(Ui ui, string group)
    {
        var context = ui.Context;
        bool IsOn() => !context.Dressed.IsHidden(group);
        var dot = ui.Drawn((d, size, theme) =>
            d.DrawEllipse(IsOn() ? Paint.Brush(Coat.Rgb(context.Dressed.ColorOfGroup(group))) : null, Paint.Line(theme.Ink, 1, IsOn() ? 0.7 : 0.5), new Point(6, size.Height / 2), 5.5, 5.5));
        (dot.Width, dot.Height) = (12, 14);
        var label = ui.Add(ui.Label(context.Texts.Marking(group)), t => t.Foreground = Paint.Brush(IsOn() ? context.Theme.Ink : context.Theme.Soft));
        var frame = ui.Drawn((d, size, theme) =>
        {
            var on = IsOn();
            Paint.Capsule(d, Paint.Brush(theme.Ink, on ? 0.10 : 0.001), on ? Paint.Line(theme.Ink, 1.5) : Paint.Seam(theme.Soft, 1.5, 4, 4), new Rect(size).Inset(0.75));
        });
        var content = new Grid { Height = 34, Children = { frame, Ui.At(Ui.Row(Ui.At(dot, new Thickness(0, 0, 5, 0)), label), new Thickness(11, 0, 12, 0)) } };
        var button = new StickerButton(content, () =>
        {
            context.Change(s => s.Flip(context.Cat, group));
            context.Stage.TurnTo(context.Cat.FacingOf(group));
        });
        return ui.Add(button, b =>
        {
            b.Update(context.Theme);
            System.Windows.Automation.AutomationProperties.SetName(b, context.Texts.Marking(group));
            System.Windows.Automation.AutomationProperties.SetItemStatus(b, ui[IsOn() ? "on" : "off"]);
        });
    }
}
