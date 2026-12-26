using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using MeowCursor.Core.Panel;

namespace MeowCursor.Panel.Craft;

/// <summary>A text field sewn onto the paper.</summary>
internal sealed class StitchField : Grid
{
    private readonly TextBlock prompt = new() { VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(14, 0, 12, 0), IsHitTestVisible = false, TextTrimming = TextTrimming.CharacterEllipsis };
    private readonly Drawn frame;

    public StitchField(Lettering letters, string title, double width)
    {
        (Width, Height) = (width, 44);
        frame = new Drawn(DrawFrame) { IsHitTestVisible = false };
        Box = new TextBox
        {
            BorderThickness = new Thickness(0),
            Background = Brushes.Transparent,
            VerticalContentAlignment = VerticalAlignment.Center,
            Padding = new Thickness(10, 0, 10, 0),
            FontFamily = letters.Text,
            FontSize = 14,
            FontWeight = FontWeights.SemiBold,
            FocusVisualStyle = null,
            Template = BoxTemplate(),
        };
        (prompt.FontFamily, prompt.FontSize, prompt.FontWeight) = (letters.Text, 14, FontWeights.SemiBold);
        AutomationProperties.SetName(Box, title);
        Box.TextChanged += (_, _) => ShowPrompt();
        Box.GotKeyboardFocus += (_, _) => frame.InvalidateVisual();
        Box.LostKeyboardFocus += (_, _) =>
        {
            frame.InvalidateVisual();
            Left?.Invoke();
        };
        Box.KeyDown += (_, e) =>
        {
            if (e.Key != Key.Enter) return;
            e.Handled = true;
            Submitted?.Invoke();
        };
        Children.Add(frame);
        Children.Add(prompt);
        Children.Add(Box);
    }

    public event Action? Submitted;
    public event Action? Left;

    public TextBox Box { get; }

    public string Text
    {
        get => Box.Text;
        set
        {
            if (Box.Text != value) Box.Text = value;
        }
    }

    public string Prompt
    {
        set => prompt.Text = value;
    }

    public void Update(PanelTheme theme)
    {
        Box.Foreground = Box.CaretBrush = Paint.Brush(theme.Ink);
        Box.SelectionBrush = Paint.Brush(theme.Yarn);
        prompt.Foreground = Paint.Brush(theme.Soft);
        frame.Update(theme);
        ShowPrompt();
    }

    private void ShowPrompt() => prompt.Visibility = Box.Text.Length == 0 ? Visibility.Visible : Visibility.Hidden;

    private void DrawFrame(DrawingContext d, Size size, PanelTheme theme)
    {
        var area = new Rect(size);
        d.DrawRoundedRectangle(Paint.Brush(theme.Ink, 0.06), null, area, 10, 10);
        var line = Box.IsKeyboardFocused ? Paint.Line(theme.Ink, 2) : Paint.Seam(theme.Soft, 1.5, 5, 4);
        d.DrawRoundedRectangle(null, line, area.Inset(1), 9, 9);
    }

    /// <summary>Only the part where the text goes. The name of the part is fixed by WPF.</summary>
    private static ControlTemplate BoxTemplate()
    {
        var host = new FrameworkElementFactory(typeof(ScrollViewer), "PART_ContentHost");
        host.SetValue(MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
        host.SetValue(VerticalAlignmentProperty, VerticalAlignment.Center);
        var area = new FrameworkElementFactory(typeof(Border));
        area.SetValue(Border.BackgroundProperty, Brushes.Transparent);   // a click next to the text works too
        area.AppendChild(host);
        return new ControlTemplate(typeof(TextBox)) { VisualTree = area };
    }
}

/// <summary>Puts one thing after the other and starts a new row when there is no more space.</summary>
internal sealed class FlowRow(double gap) : System.Windows.Controls.Panel
{
    protected override Size MeasureOverride(Size available)
    {
        foreach (UIElement child in InternalChildren) child.Measure(new Size(double.PositiveInfinity, double.PositiveInfinity));
        var width = double.IsInfinity(available.Width) ? 10_000 : available.Width;
        return new Size(double.IsInfinity(available.Width) ? 0 : available.Width, Places(width).Height);
    }

    protected override Size ArrangeOverride(Size final)
    {
        var (points, _) = Places(final.Width);
        for (var i = 0; i < points.Count; i++) InternalChildren[i].Arrange(new Rect(points[i], InternalChildren[i].DesiredSize));
        return final;
    }

    private (List<Point> Points, double Height) Places(double width)
    {
        double x = 0, y = 0, row = 0;
        var points = new List<Point>();
        foreach (UIElement child in InternalChildren)
        {
            var size = child.DesiredSize;
            if (x > 0 && x + size.Width > width) (x, y, row) = (0, y + row + gap, 0);
            points.Add(new Point(x, y));
            x += size.Width + gap;
            row = Math.Max(row, size.Height);
        }
        return (points, y + row);
    }
}
