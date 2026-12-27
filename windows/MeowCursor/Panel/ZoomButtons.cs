using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using MeowCursor.Core.Panel;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel;

/// <summary>Closer and farther, next to the large cat. In a close look there is one more, back to the whole cat. Port of ZoomButtons in PanelZoom.swift.</summary>
internal static class ZoomButtons
{
    public const double Width = 40;
    private const double Height = 40, End = 4, Faded = 0.35;
    private const float Step = 1.5f;

    /// <summary>Ctrl and plus, minus or 0, as in a browser.</summary>
    /// <returns>False for any other key.</returns>
    public static bool OnShortcut(PanelStage stage, Key key, ModifierKeys modifiers)
    {
        // On some keyboards the plus needs the shift key.
        if ((modifiers & ~ModifierKeys.Shift) != ModifierKeys.Control) return false;
        switch (key)
        {
            case Key.OemPlus or Key.Add: stage.Zoom(Step); return true;
            case Key.OemMinus or Key.Subtract: stage.Zoom(1 / Step); return true;
            case Key.D0 or Key.NumPad0: stage.See(PanelLook.Whole); return true;
            default: return false;
        }
    }

    /// <param name="ui">The left side.</param>
    /// <param name="hurry">Shows the change at once.</param>
    public static UIElement Build(Ui ui, Action hurry)
    {
        var stage = ui.Context.Stage;
        // At the end they only fade: a button that is switched off would lose the keyboard.
        var closer = Button(Lettering.Plus, "zoom.in", "+", () => stage.IsClosest, () => stage.Zoom(Step));
        var farther = Button(Lettering.Minus, "zoom.out", "-", () => stage.Look == PanelLook.Whole, () => stage.Zoom(1 / Step));
        var whole = Button(Lettering.Shrink, "paint.view.whole", "0", () => false, () => stage.See(PanelLook.Whole));
        ui.Add(whole, b =>
        {
            var isNeeded = stage.Look != PanelLook.Whole;
            if (!isNeeded && b.IsKeyboardFocusWithin) closer.Focus();
            b.Visibility = isNeeded ? Visibility.Visible : Visibility.Collapsed;
        });
        var cloth = ui.Drawn((d, size, theme) =>
        {
            // A capsule that stands: round at the top and at the bottom.
            d.DrawRoundedRectangle(Paint.Brush(theme.Solid), null, new Rect(size), Width / 2, Width / 2);
            d.DrawRoundedRectangle(null, Paint.Seam(theme.OnSolid, 1.2, 4, 4, 0.4), new Rect(size).Inset(3), Width / 2 - 3, Width / 2 - 3);
        });
        return new Grid { Width = Width, Children = { cloth, Ui.At(Ui.Column(closer, farther, whole), new Thickness(0, End, 0, End)) } };

        StickerButton Button(string symbol, string name, string key, Func<bool> isFaded, Action press)
        {
            var sign = ui.Symbol(symbol, 14, t => t.OnSolid);
            (sign.HorizontalAlignment, sign.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
            var button = new StickerButton(new Grid { Width = Width, Height = Height, Children = { sign } }, () => { press(); hurry(); }) { ToolTip = $"{ui[name]} (Ctrl {key})" };
            return ui.Add(button, b =>
            {
                b.Update(ui.Context.Theme);
                sign.Opacity = isFaded() ? Faded : 1;
                AutomationProperties.SetName(b, ui[name]);
            });
        }
    }
}
