using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Panel;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel;

/// <summary>The left side: the name, pause, the large cat, four directions, and the row of all cats.</summary>
internal sealed class PanelLeft : Canvas
{
    private const double Side = 24, CellWidth = 88, PlusWidth = 72;

    private readonly PanelContext context;
    private readonly KnitCloth cloth = new();
    private readonly Grid title = new();
    private readonly Border angles = new(), strip = new(), zoom = new();
    private Ui? ui;
    private object? builtFor;

    public PanelLeft(PanelContext context)
    {
        this.context = context;
        Stage = new StageView(context);
        ClipToBounds = true;
        foreach (var part in (UIElement[])[cloth, Stage, title, zoom, angles, strip]) Children.Add(part);
        SizeChanged += (_, _) => Place();
    }

    public StageView Stage { get; }

    public void Update()
    {
        cloth.Theme = context.Theme;
        var key = (context.Texts.Language, string.Join('|', context.Library.Cats.Select(c => $"{c.Id}/{c.Name}")), context.Cat.Id, context.Draft?.Title(context.Texts));
        if (!key.Equals(builtFor))
        {
            builtFor = key;
            KeepFocus.Around(this, () =>
            {
                ui = new Ui(context);
                title.Children.Clear();
                title.Children.Add(Title(ui));
                angles.Child = Angles(ui);
                zoom.Child = ZoomButtons.Build(ui, Stage.Hurry);
                strip.Child = Strip(ui);
            });
        }
        else
        {
            ui!.Update();
        }
        Stage.ToolTip = context.IsPainting ? null : $"{context.Texts["stage.drag"]}\n{context.Texts["stage.zoom"]}";
    }

    /// <summary>Wider shows more cats, higher makes the large cat larger. The band stays at the bottom.</summary>
    private void Place()
    {
        double width = ActualWidth, height = ActualHeight, band = height - KnitCloth.BandHeight, side = Math.Max(1, Math.Min(width, band - 140));
        (cloth.Width, cloth.Height) = (width, height);
        (Stage.Width, Stage.Height) = (side, side);
        SetLeft(Stage, (width - side) / 2);
        SetTop(Stage, 98 + (band - 140 - side) / 2);
        // At the right edge of the canvas, where the cat hardly ever is. A third button appears below, so the top stays where it is.
        SetLeft(zoom, Math.Min(width - 6, (width + side) / 2 + 18) - ZoomButtons.Width);
        SetTop(zoom, 98 + (band - 140) / 2 - 49);
        title.Width = Math.Max(0, width - Side * 2);
        SetLeft(title, Side);
        SetTop(title, 36);
        angles.Width = width;
        SetTop(angles, band - 68);
        strip.Width = width;
        SetTop(strip, band + 90);
    }

    private UIElement Title(Ui u)
    {
        var name = context.Draft?.Title(context.Texts) ?? context.Cat.Name;
        // Long names get two lines and smaller letters, but never more height, so nothing below moves.
        var letters = context.Letters;
        var size = letters.WidthOf(name, 44, hand: true) <= 210 ? 44 : letters.WidthOf(name, 28, hand: true) <= 230 ? 28 : 23;
        var heading = u.Hand(name, size, t => t.OnKnit);
        (heading.TextWrapping, heading.TextTrimming, heading.VerticalAlignment, heading.MaxHeight) = (size == 44 ? TextWrapping.NoWrap : TextWrapping.Wrap, TextTrimming.CharacterEllipsis, VerticalAlignment.Center, 72);
        AutomationProperties.SetHeadingLevel(heading, AutomationHeadingLevel.Level1);
        var state = u.Add(u.Label("", t => t.OnKnit), t => t.Text = u[context.Draft is not null ? "stage.draft" : context.Settings.Paused ? "stage.resting" : "stage.working"]);
        // The close look needs the room.
        u.Add(state, t => t.Visibility = context.IsPainting || context.Stage.IsCloseUp ? Visibility.Hidden : Visibility.Visible);
        var pause = u.Solid(() => context.Settings.Paused ? (u["resume"], Lettering.Play) : (u["pause"], Lettering.Pause), () => context.Change(s => s with { Paused = !s.Paused }));
        u.Add(pause, b => b.ToolTip = context.Settings.Paused ? context.Texts.Format("resume.hint", context.Cat.Name) : u["pause.hint"]);
        var top = Ui.Ends(heading, pause);
        top.Height = 68;
        return Ui.Column(top, state);
    }

    private UIElement Angles(Ui u)
    {
        var facings = Enum.GetValues<PanelFacing>();
        string Name(PanelFacing f) => u[$"facing.{f.ToString().ToLowerInvariant()}"];
        var width = context.Letters.Room(facings.Select(Name), 14, hand: false, 56, 74) + 16;
        var row = Ui.Row([.. facings.Select(f =>
        {
            bool IsOn() => context.Stage.Facing == f;
            var patch = u.Drawn((d, size, theme) =>
            {
                var (colour, alpha) = theme.Patch(IsOn());
                var area = new Rect(size);
                Paint.Capsule(d, Paint.Brush(colour, alpha), null, area);
                if (IsOn()) Paint.Capsule(d, null, Paint.Line(theme.OnKnit, 2), area.Inset(1));
            });
            var label = Ui.Fit(u.Label(Name(f), t => t.OnKnit), width - 10);
            label.VerticalAlignment = VerticalAlignment.Center;
            var button = new StickerButton(new Grid { Width = width, Height = 44, Children = { patch, label } }, () => { context.Stage.TurnTo(f); Stage.Hurry(); }) { Margin = new Thickness(2, 0, 2, 0) };
            return (UIElement)u.Add(button, b =>
            {
                b.Update(context.Theme);
                AutomationProperties.SetName(b, context.Texts.Format("facing.see", Name(f)));
                AutomationProperties.SetItemStatus(b, IsOn() ? u["on"] : "");
            });
        })]);
        row.HorizontalAlignment = HorizontalAlignment.Center;
        return row;
    }

    /// <summary>One or two cats have their names next to them; more of them only show their faces, and can be scrolled.</summary>
    private UIElement Strip(Ui u)
    {
        var cats = context.Library.Cats;
        var roomy = cats.Count <= 2;
        var row = Ui.Row([.. cats.Select(c => Face(u, c, roomy))]);
        var scroll = new ScrollViewer
        {
            Content = row,
            HorizontalScrollBarVisibility = ScrollBarVisibility.Hidden,
            VerticalScrollBarVisibility = ScrollBarVisibility.Disabled,
            Focusable = false,
            VerticalAlignment = VerticalAlignment.Center,
        };
        StickerButton Arrow(string symbol, string name, int direction)
        {
            var button = new StickerButton(Ui.At(u.Symbol(symbol, 15, t => t.OnBand), new Thickness(5, 0, 5, 0)), () => scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset + direction * CellWidth * 2)) { Height = 84 };
            return u.Add(button, b =>
            {
                b.Update(context.Theme);
                AutomationProperties.SetName(b, name);
            });
        }
        StickerButton back = Arrow(Lettering.Back, u["strip.back"], -1), forward = Arrow(Lettering.Forward, u["strip.forward"], 1);
        // The arrows are only there when not all cats fit.
        scroll.ScrollChanged += (_, _) =>
        {
            back.Visibility = forward.Visibility = scroll.ScrollableWidth > 0.5 ? Visibility.Visible : Visibility.Collapsed;
            back.IsEnabled = scroll.HorizontalOffset > 0.5;
            forward.IsEnabled = scroll.HorizontalOffset < scroll.ScrollableWidth - 0.5;
        };
        scroll.PreviewMouseWheel += (_, e) =>
        {
            scroll.ScrollToHorizontalOffset(scroll.HorizontalOffset - e.Delta / 120.0 * CellWidth);
            e.Handled = true;
        };
        // The current cat is always visible.
        if (context.Draft is null && cats.ToList().FindIndex(c => c.Id == context.Cat.Id) is >= 0 and var current)
            scroll.Loaded += (_, _) => ((FrameworkElement)row.Children[current]).BringIntoView();

        var plus = Plus(u);
        DockPanel.SetDock(plus, Dock.Right);
        DockPanel.SetDock(back, Dock.Left);
        DockPanel.SetDock(forward, Dock.Right);
        return new DockPanel { Margin = new Thickness(10, 0, 4, 0), Children = { plus, back, forward, scroll } };
    }

    private UIElement Face(Ui u, Coat cat, bool roomy)
    {
        var picture = u.Add(new StickerPicture(-6), p =>
        {
            if (context.Art.Face(context.Settings.Dressed(cat), fresh: !context.Dragging) is { } face) p.Show(face, new Size(72, 72), context.Theme);
        });
        UIElement content = picture;
        if (roomy)
        {
            var name = Ui.At(u.Hand(cat.Name, 16, t => t.OnBand), new Thickness(8, 0, 0, 0));
            (name.MaxWidth, name.TextTrimming) = (92, TextTrimming.CharacterEllipsis);
            content = Ui.Row(picture, name);
        }
        var frame = new Border { Height = 84, Padding = roomy ? new Thickness(12, 6, 16, 6) : new Thickness(8, 6, 8, 6), Child = content };
        var button = u.Pick(context.Texts.Format("cat.pick", cat.Name), frame, () => context.PickCat(cat.Id), () => context.Draft is null && context.Cat.Id == cat.Id, new Thickness(roomy ? 1 : 2));
        button.ToolTip = cat.Name;
        // Walking through the cats with the keyboard brings them into view.
        button.GotKeyboardFocus += (_, _) => button.BringIntoView();
        return button;
    }

    private UIElement Plus(Ui u)
    {
        var symbol = u.Symbol(Lettering.Plus, 20, t => t.OnBand);
        (symbol.HorizontalAlignment, symbol.VerticalAlignment) = (HorizontalAlignment.Center, VerticalAlignment.Center);
        var ring = u.Drawn((d, size, theme) => d.DrawEllipse(Brushes.Transparent, Paint.Seam(theme.OnBand, 1.5, 5, 4, 0.8), new Point(size.Width / 2, size.Height / 2), 23, 23));
        var button = u.Pick(u["cat.add"], new Grid { Width = 64, Height = 64, Children = { ring, symbol } }, context.StartDraft, () => context.Draft is not null);
        (button.Width, button.ToolTip, button.VerticalAlignment, button.Cursor) = (PlusWidth, u["cat.add"], VerticalAlignment.Center, Cursors.Hand);
        return button;
    }
}
