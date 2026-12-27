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
        var swatches = context.IsPainting ? context.Cat.Inks() : context.Dressed.Swatches();
        var wanted = context.Stage.Brush?.Color ?? context.Swatch;
        var picked = swatches.Contains(wanted) ? wanted : swatches.Contains("main") ? "main" : swatches[0];
        var page = Ui.Column(Ui.Shared(swatches.Select(s => Swatch(ui, s, s == picked, 512 / swatches.Count)).ToList()), ToneEditor.Build(ui, picked), ui.Divider(8, 6));
        page.Margin = new Thickness(0, 4, 0, 0);
        if (context.IsPainting)
        {
            page.Children.Add(PaintTools.Build(ui, () => context.Dressed.ColorOf(picked)));
            return page;
        }
        page.Children.Add(PaintTools.Invitation(ui));
        // White cats and cats made from photos have nothing to switch.
        if (context.Cat.Groups() is { Count: > 0 } groups) page.Children.Add(Markings(ui, groups));
        var owner = CatOwner.Build(ui);
        DockPanel.SetDock(owner, Dock.Bottom);
        return new DockPanel { Children = { owner, page } };
    }

    /// <summary>Whether the user changed a colour. "eye" is changed when one of the two is.</summary>
    public static bool IsChanged(PanelContext context, string id) => (id == "eye" ? new[] { "eyeL", "eyeR" } : [id])
        .Any(part => !string.Equals(context.Dressed.ColorOf(part), context.Cat.ColorOf(part), StringComparison.OrdinalIgnoreCase));

    private static UIElement Swatch(Ui ui, string id, bool on, int room)
    {
        var context = ui.Context;
        var title = ui[$"swatch.{id}"];
        bool Changed() => IsChanged(context, id) || id == "collar" && context.Dressed.Wears() != context.Cat.Wears();
        var patch = ui.Drawn((d, size, theme) =>
        {
            // Face to face, the right eye of the cat is on the left.
            var colour = Coat.Rgb(context.Dressed.ColorOf(id));
            if (id == "collar" && context.Dressed.Collar is null) d.DrawRoundedRectangle(Brushes.Transparent, Paint.Seam(theme.Soft, 1.5, 4, 4), new Rect(size).Inset(0.75), 9, 9);
            else Fabric(d, new Rect(size), id == "eye" ? Coat.Rgb(context.Dressed.ColorOf("eyeR")) : colour, colour, theme);
            if (Changed()) d.DrawEllipse(Paint.Brush(theme.Ink), Paint.Line(theme.Page, 1.5), new Point(size.Width - 7, 7), 4, 4);
        });
        // The loop of yarn goes around the name too.
        var margin = room > 80 ? 8 : room > 60 ? 6 : 3;
        (patch.Width, patch.Height) = (Math.Min(42, room - margin * 2), 36);
        var label = ui.Note(title, t => t.Ink);
        if (on) label.FontWeight = FontWeights.SemiBold;
        var content = Ui.Column(patch, Ui.Fit(label, Math.Min(66, room - margin * 2)));
        content.Margin = new Thickness(margin, 7, margin, 7);
        return ui.Pick(context.Texts.Format("swatch.named", title), content, () => context.PickSwatch(id), () => on, state: () => ui[Changed() ? "swatch.changed" : "swatch.original"]);
    }

    /// <summary>A small piece of cloth with a seam, or two sewn together.</summary>
    private static void Fabric(DrawingContext d, Rect area, Vector3 left, Vector3 colour, PanelTheme theme)
    {
        var halves = new LinearGradientBrush([new GradientStop(Paint.ColourOf(left), 0.5), new GradientStop(Paint.ColourOf(colour), 0.5)], 0);
        halves.Freeze();
        d.DrawRoundedRectangle(halves, Paint.Line(theme.Ink, 1, 0.45), area.Inset(0.5), 9, 9);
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
            context.Stage.See(PanelLook.Whole);   // in a close look the patch may be somewhere else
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
