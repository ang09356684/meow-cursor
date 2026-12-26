using System.Windows;
using System.Windows.Controls;
using MeowCursor.Core.Coats;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel.Pages;

/// <summary>Export, rename and remove the current cat. Before it is removed, the same place asks once more.</summary>
internal static class CatOwner
{
    public static FrameworkElement Build(Ui ui)
    {
        var context = ui.Context;
        var hint = ui.Note(ui["share.hint"]);
        hint.TextWrapping = TextWrapping.Wrap;
        var export = ui.Seam(ui["export"], () => CatDialogs.Export(context));
        var share = ui.Hand(ui["share"], 16);
        DockPanel.SetDock(share, Dock.Left);
        var sharing = Ui.Ends(new DockPanel { VerticalAlignment = VerticalAlignment.Center, Children = { Ui.At(share, new Thickness(0, 0, 8, 0)), Ui.At(hint, new Thickness(0, 0, 8, 0)) } }, export);
        sharing.Height = 48;

        var naming = new Grid { Height = 48 };
        void Show(bool asking)
        {
            naming.Children.Clear();
            naming.Children.Add(asking ? Ask(ui, () => Show(false)) : Name(ui, () => Show(true)));
        }
        Show(false);
        var owner = Ui.Column(sharing, naming);
        owner.Margin = new Thickness(0, 8, 0, 0);
        return owner;
    }

    private static UIElement Name(Ui ui, Action ask)
    {
        var context = ui.Context;
        var field = new NameField(ui, context.Cat.Name, 160) { Text = context.Cat.Name };
        string Clean() => CatNames.Clean(field.Text, context.Cat.Name);
        void Save() => context.Rename(Clean());
        var save = ui.Seam(ui["name.save"], Save, () => Clean() != context.Cat.Name);
        field.Submitted += Save;
        field.Edited += () => save.IsEnabled = Clean() != context.Cat.Name;
        save.Margin = new Thickness(8, 0, 0, 0);
        var left = Ui.Row(Ui.At(ui.Hand(ui["name"], 16), new Thickness(0, 0, 8, 0)), field.View, save);
        return context.Library.CanRemove(context.Cat.Id) ? Ui.Ends(left, ui.Seam(ui["delete.cat"], ask)) : left;
    }

    private static UIElement Ask(Ui ui, Action back)
    {
        var context = ui.Context;
        var note = ui.Note(ui["delete.note"]);
        note.TextWrapping = TextWrapping.Wrap;
        var cancel = ui.Seam(ui["cancel"], back);
        var remove = ui.Solid(() => (ui["delete"], null), context.Remove);
        cancel.Margin = new Thickness(8, 0, 8, 0);
        return Ui.Ends(Ui.At(Ui.Column(ui.Label(context.Texts.Format("delete.ask", context.Cat.Name)), note), new Thickness()), Ui.Row(cancel, remove));
    }
}

/// <summary>A field for a name and a counter. While somebody types Chinese the text is longer for a moment, so it only warns and never cuts.</summary>
internal sealed class NameField
{
    private readonly StitchField input;
    private readonly TextBlock count;
    private readonly Ui ui;

    public NameField(Ui ui, string prompt, double width)
    {
        this.ui = ui;
        input = ui.Add(new StitchField(ui.Context.Letters, ui["name"], width) { Prompt = prompt }, f => f.Update(ui.Context.Theme));
        count = ui.Note("");
        ui.Add(this, me => me.Count());
        input.Box.TextChanged += (_, _) =>
        {
            Count();
            Edited?.Invoke();
        };
        input.Submitted += () => Submitted?.Invoke();
        View = Ui.Row(input, Ui.At(count, new Thickness(8, 0, 0, 0)));
    }

    public event Action? Submitted;
    public event Action? Edited;

    public UIElement View { get; }

    public string Text
    {
        get => input.Text;
        set => input.Text = value;
    }

    public string Prompt
    {
        set => input.Prompt = value;
    }

    private void Count()
    {
        var length = CatNames.LengthOf(input.Text);
        var over = length > CatNames.Limit;
        count.Text = over ? ui.Context.Texts.Format("name.over", $"{CatNames.Limit}") : $"{length}/{CatNames.Limit}";
        count.FontWeight = over ? FontWeights.SemiBold : FontWeights.Normal;
        count.Foreground = Paint.Brush(over ? ui.Context.Theme.Ink : ui.Context.Theme.Soft);
    }
}
