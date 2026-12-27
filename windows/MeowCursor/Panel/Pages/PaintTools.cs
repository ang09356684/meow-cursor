using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Panel;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel.Pages;

/// <summary>The lower half of the coat page: an invitation to paint, or the tools for it.</summary>
internal static class PaintTools
{
    public static UIElement Invitation(Ui ui)
    {
        var start = ui.Seam(ui["paint.start"], ui.Context.StartPainting);
        start.Margin = new Thickness(8, 0, 0, 0);
        var note = ui.Note(ui["paint.note"]);
        note.TextWrapping = TextWrapping.Wrap;
        var title = ui.Hand(ui["paint"], 16);
        title.VerticalAlignment = VerticalAlignment.Center;
        DockPanel.SetDock(title, Dock.Left);
        var words = new DockPanel { Children = { title, Ui.At(note, new Thickness(8, 0, 0, 0)) } };
        var row = Ui.Ends(words, start);
        row.Height = 44;
        return row;
    }

    /// <param name="ui">The page.</param>
    /// <param name="ink">The colour of the brush.</param>
    public static UIElement Build(Ui ui, Func<string> ink)
    {
        var context = ui.Context;
        var size = ui.Add(new BrushSlider(ui["paint.size"]), s => s.Update(context.Stage.Brush?.Knob ?? 0, Coat.Rgb(ink()), context.Theme));
        size.Picked += knob => context.EditBrush(b => b.WithKnob(knob));

        var looks = Ui.Row([.. Enum.GetValues<PaintLook>().Select(look => (UIElement)Ui.At(
            ui.Choice(ui[$"paint.view.{look.ToString().ToLowerInvariant()}"], 38, 16, () => context.Stage.Brush?.Look == look, () => context.EditBrush(b => b with { Look = look })),
            new Thickness(8, 0, 0, 0)))]);
        var view = Ui.Row(Ui.At(ui.Hand(ui["paint.view"], 16), new Thickness(0, 0, 4, 0)), looks);
        view.Margin = new Thickness(0, 10, 0, 14);

        var undo = ui.Seam(ui["paint.undo"], context.UndoPaint, () => context.Stage.Past.Count > 0, Lettering.Undo);
        undo.ToolTip = "Ctrl+Z";
        var clear = ui.Seam(ui["paint.clear"], context.ClearPaint, () => context.Settings.PaintedOn(context.Cat).Count > 0);
        clear.Margin = new Thickness(8, 0, 0, 0);
        var done = ui.Solid(() => (ui["paint.done"], null), context.StopPainting);
        return Ui.Column(ui.Hand(ui["paint.size"], 16), size, view, Ui.Ends(Ui.Row(undo, clear), done));
    }

    /// <summary>One of a few choices in a row: a solid line around the current one, stitches around the others.</summary>
    public static StickerButton Choice(this Ui ui, string title, double height, double padding, Func<bool> selected, Action pick, string? spoken = null)
    {
        var frame = ui.Drawn((d, size, theme) =>
        {
            var on = selected();
            Paint.Capsule(d, Paint.Brush(theme.Ink, on ? 0.10 : 0.001), on ? Paint.Line(theme.Ink, 1.5) : Paint.Seam(theme.Soft, 1.5, 4, 4), new Rect(size).Inset(0.75));
        });
        var label = Ui.At(ui.Label(title), new Thickness(padding, 0, padding, 0));
        return ui.Add(new StickerButton(new Grid { Height = height, Children = { frame, label } }, pick), b =>
        {
            b.Update(ui.Context.Theme);
            AutomationProperties.SetName(b, spoken ?? title);
            AutomationProperties.SetItemStatus(b, selected() ? ui["on"] : "");
        });
    }

    /// <summary>No collar, a collar, or one with a bell.</summary>
    public static UIElement Collar(Ui ui) => Ui.Row([.. Enum.GetValues<CollarWear>().Select(wear => (UIElement)Ui.At(
        ui.Choice(ui[$"collar.{wear.ToString().ToLowerInvariant()}"], 34, 10, () => ui.Context.Dressed.Wears() == wear, () => ui.Context.Change(s => s.Wear(ui.Context.Cat, wear))),
        new Thickness(0, 0, 6, 0)))]);

    /// <summary>Both eyes, or one of them.</summary>
    public static UIElement Eyes(Ui ui) => Ui.Row([.. Enum.GetValues<EyeSide>().Select(side =>
    {
        var title = ui[$"eyes.{side.ToString().ToLowerInvariant()}"];
        // In some languages "left" is also the name of a button that turns the cat.
        return (UIElement)Ui.At(ui.Choice(title, 34, 10, () => ui.Context.Eyes == side, () => ui.Context.PickEyes(side), $"{ui["swatch.eye"]} {title}"), new Thickness(0, 0, 6, 0));
    })]);
}
