using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using MeowCursor.Core.Coats;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel.Pages;

/// <summary>A new cat: pick one of the basic coats and give it a name. On the first start this is what people see.</summary>
internal static class NewCatPage
{
    private const int Columns = 5;
    private static readonly Size Fit = new(94, 98);

    public static UIElement Build(Ui ui)
    {
        var context = ui.Context;
        var first = context.Library.Starter is not null;
        var page = Ui.Column();
        page.Margin = new Thickness(0, 8, 0, 0);
        foreach (var row in CoatTemplates.All.Chunk(Columns)) page.Children.Add(Ui.At(Ui.Shared(row.Select(t => Cell(ui, t)).ToList(), Columns), new Thickness(0, 0, 0, 2)));
        page.Children.Add(ui.Divider(12, 14));

        var field = new NameField(ui, "", 180) { Text = context.Draft?.Name ?? "" };
        ui.Add(field, f => f.Prompt = context.Draft is { } draft ? context.Texts.Kind(draft.Coat) : "");
        field.Edited += () => context.EditDraft(d => d with { Name = field.Text });
        field.Submitted += context.AddDraft;
        var add = ui.Solid(() => (ui[first ? "welcome.start" : "new.add"], null), context.AddDraft);
        page.Children.Add(Ui.Ends(Ui.Row(Ui.At(ui.Hand(ui["name"], 16), new Thickness(0, 0, 8, 0)), field.View), add));

        page.Children.Add(Hint(ui, Lettering.Import, ui["import.hint"], 14));
        // There is no window in the taskbar later on, so say right away where the cat can be found again.
        if (first)
        {
            page.Children.Add(Hint(ui, Lettering.Taskbar, ui["welcome.menu"], 8));
            page.Children.Add(Hint(ui, Lettering.Power, ui["startup.hint"], 8));
            page.Children.Add(Hint(ui, Lettering.Warning, ui["win.rescue"], 8));
        }
        return page;
    }

    private static UIElement Hint(Ui ui, string symbol, string text, double above)
    {
        var words = ui.Note(text);
        words.TextWrapping = TextWrapping.Wrap;
        var icon = Ui.At(ui.Symbol(symbol, 13, t => t.Soft), new Thickness(0, 1, 6, 0), VerticalAlignment.Top);
        DockPanel.SetDock(icon, Dock.Left);
        return new DockPanel { Margin = new Thickness(0, above, 0, 0), Children = { icon, words } };
    }

    private static UIElement Cell(Ui ui, Coat template)
    {
        var context = ui.Context;
        var picture = new StickerPicture { VerticalAlignment = VerticalAlignment.Bottom, HorizontalAlignment = HorizontalAlignment.Center };
        void Draw()
        {
            if (context.Art.Template(template, Fit) is { } sticker) picture.Show(sticker.Image, sticker.Size, context.Theme);
        }
        // Thirteen coats take a moment to paint, so they appear one after the other instead of holding up the window.
        picture.Dispatcher.BeginInvoke(DispatcherPriority.Background, Draw);
        var name = context.Texts.Kind(template);
        var content = Ui.Column(new Grid { Width = Fit.Width, Height = Fit.Height, Children = { picture } }, Ui.Fit(ui.Label(name), 96));
        content.Margin = new Thickness(2, 10, 2, 8);
        return ui.Pick(name, content, () => context.EditDraft(d => d with { Template = template.Id }), () => context.Draft?.Template == template.Id);
    }
}
