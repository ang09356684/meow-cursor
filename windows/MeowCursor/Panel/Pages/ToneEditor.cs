using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Panel;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel.Pages;

/// <summary>Picks one colour: common ones, the code, or three sliders.</summary>
internal static class ToneEditor
{
    /// <summary>Painting the patches takes a moment, so a slider changes them at most 20 times a second.</summary>
    private static readonly TimeSpan Gap = TimeSpan.FromMilliseconds(50);

    public static UIElement Build(Ui ui, string part)
    {
        var context = ui.Context;
        var swatch = part == "eye" ? context.Eyes.SwatchId() : part;
        string Now() => context.Dressed.ColorOf(swatch).ToUpperInvariant();
        // Nothing would be seen of a collar that is not worn, so there is nothing to bring back.
        bool IsOriginal() => swatch == "collar" && context.Dressed.Collar is null || !CoatPage.IsChanged(context, swatch);
        void Paint(string? hex) => context.Change(s => s.Paint(context.Cat, swatch, hex));

        // Grey has no hue, so the sliders remember where they were instead of reading it from the colour.
        var tone = Hsb.FromHex(Now());
        string? hovered = null;
        var pen = new Throttle(Gap);
        Hsb Live() => context.Dragging || pen.IsWaiting || tone.Hex == Now() ? tone : tone = Hsb.FromHex(Now());

        var name = ui.Add(ui.Note(""), t => t.Text = hovered ?? NameOf(ui, part, Live().Hex, isOriginal: IsOriginal() && !context.Dragging));
        name.TextTrimming = TextTrimming.CharacterEllipsis;
        var page = Ui.Column(
            Head(ui, part, name, () => Live().Hex, hex => { pen.Flush(); Paint(hex); }, () => !IsOriginal()),
            Buttons(ui, part, () => Live().Hex, hex => { pen.Flush(); Paint(hex); }, over =>
            {
                // The cat hides what is next to the pointer, so the name is shown up here.
                hovered = over;
                name.Text = over ?? NameOf(ui, part, Live().Hex, IsOriginal());
            }));
        page.Margin = new Thickness(0, 8, 0, 0);

        var width = context.Letters.Room([ui["tone.hue"], ui["tone.saturation"], ui["tone.brightness"]], 14, hand: false, 44, 90, gap: 10);
        page.Children.Add(Slider("tone.hue", t => t.H, (t, v) => t with { H = v }, _ => Enumerable.Range(0, 7).Select(i => new Hsb(i / 6.0, 0.75, 0.9).Rgb).ToList()));
        page.Children.Add(Slider("tone.saturation", t => t.S, (t, v) => t with { S = v }, t => [(t with { S = 0 }).Rgb, (t with { S = 1 }).Rgb]));
        page.Children.Add(Slider("tone.brightness", t => t.B, (t, v) => t with { B = v }, t => [(t with { B = 0 }).Rgb, (t with { B = 1 }).Rgb]));
        return page;

        UIElement Slider(string key, Func<Hsb, double> read, Func<Hsb, double, Hsb> write, Func<Hsb, IReadOnlyList<System.Numerics.Vector3>> track)
        {
            var label = Ui.Fit(ui.Label(ui[key]), width - 6, HorizontalAlignment.Left);
            (label.Width, label.Margin) = (width - 6, new Thickness(0, 0, 6, 0));
            DockPanel.SetDock(label, Dock.Left);
            var slider = ui.Add(new ToneSlider(ui[key]), s => s.Update(read(Live()), track(Live()), Coat.Rgb(Live().Hex), context.Theme));
            slider.Picked += value =>
            {
                tone = write(Live(), value);
                pen.Run(() => Paint(tone.Hex));
                ui.Update();   // the other two tracks show other colours now
            };
            slider.Editing += on =>
            {
                if (on) tone = Live();
                else pen.Flush();
                context.Dragging = on;
            };
            return new DockPanel { Height = 34, Children = { label, slider } };
        }
    }

    private static string NameOf(Ui ui, string part, string hex, bool isOriginal)
    {
        if (isOriginal && part != "collar") return ui["tone.original"];   // next to the choice of a collar it would sound as if that was meant
        return CatPalette.For(part).FirstOrDefault(t => t.Hex == hex) is { Name: { } name } ? ui[$"color.{name}"] : ui["tone.custom"];
    }

    private static UIElement Head(Ui ui, string part, TextBlock name, Func<string> now, Action<string?> paint, Func<bool> changed)
    {
        var field = ui.Add(new StitchField(ui.Context.Letters, ui["tone.code"], 104) { Prompt = "#RRGGBB" }, f =>
        {
            f.Update(ui.Context.Theme);
            if (!f.Box.IsKeyboardFocused) f.Text = now();
        });
        void Commit()
        {
            var text = "#" + field.Text.Trim().Replace("#", "", StringComparison.Ordinal).ToUpperInvariant();
            if (CoatParts.IsHex(text) && text != now()) paint(text);
            field.Text = CoatParts.IsHex(text) ? text : now();
        }
        field.Submitted += Commit;
        field.Left += Commit;
        var reset = ui.Seam(ui["tone.reset"], () => paint(null), changed);
        reset.Margin = new Thickness(8, 0, 0, 0);
        var title = part switch
        {
            "eye" => (FrameworkElement)PaintTools.Eyes(ui),
            "collar" => (FrameworkElement)PaintTools.Collar(ui),
            _ => ui.Hand(ui[$"swatch.{part}"], 16),
        };
        DockPanel.SetDock(title, Dock.Left);
        return Ui.Ends(Ui.At(new DockPanel { Children = { Ui.At(title, new Thickness()), Ui.At(name, new Thickness(part is "eye" or "collar" ? 2 : 8, 2, 4, 0)) } }, new Thickness()), Ui.Row(field, reset));
    }

    /// <summary>Sewing buttons in the usual colours of cats.</summary>
    private static UIElement Buttons(Ui ui, string part, Func<string> now, Action<string?> paint, Action<string?> hover)
    {
        var buttons = CatPalette.For(part).Select(tone =>
        {
            var name = ui[$"color.{tone.Name}"];
            var knob = ui.Drawn((d, size, theme) =>
            {
                var middle = new Point(size.Width / 2, size.Height / 2);
                Yarn.Button(d, middle, 16, 0, theme, Coat.Rgb(tone.Hex));
                if (now() == tone.Hex) d.DrawEllipse(null, Craft.Paint.Line(theme.Ink, 2.5), middle, 20, 20);
            });
            (knob.Width, knob.Height) = (44, 46);
            var button = new StickerButton(knob, () => paint(tone.Hex));
            button.MouseEnter += (_, _) => hover(name);
            button.MouseLeave += (_, _) => hover(null);
            return (UIElement)ui.Add(button, b =>
            {
                b.Update(ui.Context.Theme);
                System.Windows.Automation.AutomationProperties.SetName(b, name);
            });
        }).ToList();
        var row = Ui.Shared(buttons);
        row.Margin = new Thickness(0, 2, 0, 2);
        return row;
    }
}

/// <summary>Runs at most once in a while; the last call is never lost.</summary>
internal sealed class Throttle
{
    private readonly DispatcherTimer timer;
    private Action? waiting;

    public Throttle(TimeSpan gap)
    {
        timer = new DispatcherTimer { Interval = gap };
        timer.Tick += (_, _) =>
        {
            if (waiting is null) timer.Stop();
            else RunWaiting();
        };
    }

    /// <summary>A call has not run yet.</summary>
    public bool IsWaiting => waiting is not null;

    public void Run(Action action)
    {
        waiting = action;
        if (timer.IsEnabled) return;
        timer.Start();
        RunWaiting();
    }

    public void Flush() => RunWaiting();

    private void RunWaiting()
    {
        var action = waiting;
        waiting = null;
        action?.Invoke();
    }
}
