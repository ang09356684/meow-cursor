using System.Numerics;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using MeowCursor.Core.Panel;
using MeowCursor.Core.Text;
using MeowCursor.Panel.Craft;

namespace MeowCursor.Panel;

/// <summary>
/// Builds a page and remembers how to bring every part of it up to date. A page is built once; after that a change of the
/// settings only runs these small updates, so animations and the keyboard focus are not lost.
/// </summary>
internal sealed class Ui(PanelContext context)
{
    private readonly List<Action> updates = [];

    public PanelContext Context => context;

    public string this[string key] => context.Texts[key];

    public void Update()
    {
        foreach (var update in updates) update();
    }

    /// <summary>Runs now and after every change.</summary>
    public T Add<T>(T element, Action<T> update)
    {
        update(element);
        updates.Add(() => update(element));
        return element;
    }

    // ---- Text ----

    /// <summary>Written by hand: headings and names.</summary>
    public TextBlock Hand(string text, double size, Func<PanelTheme, Vector3>? colour = null) =>
        Text(new TextBlock { Text = text, FontFamily = context.Letters.Hand, FontSize = size, FontWeight = FontWeights.Bold }, colour ?? (t => t.Ink));

    public TextBlock Label(string text, Func<PanelTheme, Vector3>? colour = null) =>
        Text(new TextBlock { Text = text, FontFamily = context.Letters.Text, FontSize = 14, FontWeight = FontWeights.SemiBold }, colour ?? (t => t.Ink));

    public TextBlock Note(string text, Func<PanelTheme, Vector3>? colour = null) =>
        Text(new TextBlock { Text = text, FontFamily = context.Letters.Text, FontSize = 12 }, colour ?? (t => t.Soft));

    public TextBlock Symbol(string symbol, double size, Func<PanelTheme, Vector3> colour) =>
        Text(new TextBlock { Text = symbol, FontFamily = Lettering.Symbols, FontSize = size }, colour);

    // ---- Buttons ----

    public SeamButton Seam(string label, Action onClick, Func<bool>? enabled = null, string? icon = null) => Add(new SeamButton(context.Letters, label, onClick, icon), b =>
    {
        b.Update(context.Theme);
        b.IsEnabled = enabled?.Invoke() ?? true;
    });

    public SolidButton Solid(Func<(string Label, string? Icon)> face, Action onClick) => Add(new SolidButton(context.Letters, onClick), b =>
    {
        var (label, icon) = face();
        b.Say(label, icon);
        b.Update(context.Theme);
    });

    /// <summary>Something that can be picked: a loop of yarn lies around it while it is.</summary>
    public StickerButton Pick(string name, UIElement content, Action onClick, Func<bool> selected, Thickness loop = default, Func<string>? state = null)
    {
        var yarn = new YarnLoop { Margin = loop };
        return Add(new StickerButton(new Grid { Children = { content, yarn } }, onClick), b =>
        {
            var on = selected();
            yarn.Show(on, context.Theme);
            b.Update(context.Theme);
            AutomationProperties.SetName(b, name);
            // Says "on" or "selected" to people who cannot see the yarn.
            AutomationProperties.SetItemStatus(b, state?.Invoke() ?? (on ? context.Texts["on"] : ""));
        });
    }

    public Drawn Drawn(Action<DrawingContext, Size, PanelTheme> draw) => Add(new Drawn(draw), d => d.Update(context.Theme));

    /// <summary>A seam across the page.</summary>
    public Drawn Divider(double above, double below)
    {
        var seam = Add(Craft.Drawn.Seam(), d => d.Update(context.Theme));
        (seam.Height, seam.Margin) = (2, new Thickness(0, above, 0, below));
        return seam;
    }

    // ---- Places ----

    public static StackPanel Column(params UIElement[] children) => Fill(new StackPanel(), children);

    public static StackPanel Row(params UIElement[] children) => Fill(new StackPanel { Orientation = Orientation.Horizontal }, children);

    /// <summary>All children get the same width.</summary>
    public static Grid Shared(IReadOnlyList<UIElement> children, int columns = 0)
    {
        var grid = new Grid();
        for (var i = 0; i < Math.Max(columns, children.Count); i++) grid.ColumnDefinitions.Add(new ColumnDefinition());
        for (var i = 0; i < children.Count; i++)
        {
            Grid.SetColumn(children[i], i);
            grid.Children.Add(children[i]);
        }
        return grid;
    }

    /// <summary>One thing at each end, with all the space between them.</summary>
    public static DockPanel Ends(UIElement left, UIElement right)
    {
        DockPanel.SetDock(right, Dock.Right);
        return new DockPanel { LastChildFill = true, Children = { right, left } };
    }

    /// <summary>Gets smaller instead of being cut off, for long words in some languages.</summary>
    public static Viewbox Fit(UIElement child, double width, HorizontalAlignment side = HorizontalAlignment.Center) =>
        new() { Child = child, StretchDirection = StretchDirection.DownOnly, MaxWidth = width, HorizontalAlignment = side };

    public static T At<T>(T element, Thickness margin, VerticalAlignment vertical = VerticalAlignment.Center) where T : FrameworkElement
    {
        element.Margin = margin;
        element.VerticalAlignment = vertical;
        return element;
    }

    private static StackPanel Fill(StackPanel panel, UIElement[] children)
    {
        foreach (var child in children) panel.Children.Add(child);
        return panel;
    }

    private TextBlock Text(TextBlock text, Func<PanelTheme, Vector3> colour)
    {
        text.Language = System.Windows.Markup.XmlLanguage.GetLanguage(context.Texts.Language.Code());   // Chinese and Japanese share characters that look different
        return Add(text, t => t.Foreground = Paint.Brush(colour(context.Theme)));
    }
}
