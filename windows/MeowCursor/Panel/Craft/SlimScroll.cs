using System.Numerics;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;

namespace MeowCursor.Panel.Craft;

/// <summary>
/// Scrolls up and down with a slim bar that lies over the margin of the page. The usual bar takes width away, and then
/// long words no longer fit.
/// </summary>
internal static class SlimScroll
{
    private const double BarWidth = 12, ThumbWidth = 5;

    public static ScrollViewer Around(UIElement content, Vector3 ink) => new()
    {
        VerticalScrollBarVisibility = ScrollBarVisibility.Auto,
        HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled,
        Focusable = false,
        Content = content,
        Template = ViewerTemplate(ink),
    };

    private static ControlTemplate ViewerTemplate(Vector3 ink)
    {
        var content = new FrameworkElementFactory(typeof(ScrollContentPresenter), "PART_ScrollContentPresenter");
        content.SetValue(ScrollContentPresenter.CanContentScrollProperty, new TemplateBindingExtension(ScrollViewer.CanContentScrollProperty));

        var bar = new FrameworkElementFactory(typeof(ScrollBar), "PART_VerticalScrollBar");
        bar.SetValue(FrameworkElement.HorizontalAlignmentProperty, HorizontalAlignment.Right);
        bar.SetValue(FrameworkElement.WidthProperty, BarWidth);
        bar.SetValue(FrameworkElement.MinWidthProperty, BarWidth);
        bar.SetValue(FrameworkElement.MarginProperty, new Thickness(0, 6, 3, 6));
        bar.SetValue(Control.TemplateProperty, BarTemplate(ink));
        bar.SetValue(RangeBase.MaximumProperty, new TemplateBindingExtension(ScrollViewer.ScrollableHeightProperty));
        bar.SetValue(ScrollBar.ViewportSizeProperty, new TemplateBindingExtension(ScrollViewer.ViewportHeightProperty));
        bar.SetValue(UIElement.VisibilityProperty, new TemplateBindingExtension(ScrollViewer.ComputedVerticalScrollBarVisibilityProperty));
        bar.SetBinding(RangeBase.ValueProperty, new Binding(nameof(ScrollViewer.VerticalOffset)) { RelativeSource = RelativeSource.TemplatedParent, Mode = BindingMode.OneWay });

        var both = new FrameworkElementFactory(typeof(Grid));
        both.AppendChild(content);
        both.AppendChild(bar);
        return new ControlTemplate(typeof(ScrollViewer)) { VisualTree = both };
    }

    private static ControlTemplate BarTemplate(Vector3 ink)
    {
        var shape = new FrameworkElementFactory(typeof(Border));
        shape.SetValue(Border.BackgroundProperty, Paint.Brush(ink, 0.35));
        shape.SetValue(Border.CornerRadiusProperty, new CornerRadius(ThumbWidth / 2));
        shape.SetValue(FrameworkElement.WidthProperty, ThumbWidth);
        var grip = new FrameworkElementFactory(typeof(Grid));
        grip.SetValue(System.Windows.Controls.Panel.BackgroundProperty, System.Windows.Media.Brushes.Transparent);   // easier to catch than it looks
        grip.AppendChild(shape);

        var track = new FrameworkElementFactory(typeof(ThumbTrack), "PART_Track");
        track.SetValue(Track.IsDirectionReversedProperty, true);
        track.SetValue(ThumbTrack.GripProperty, new ControlTemplate(typeof(Thumb)) { VisualTree = grip });
        return new ControlTemplate(typeof(ScrollBar)) { VisualTree = track };
    }

    /// <summary>A track makes its thumb itself, because a template written in code can only set properties.</summary>
    internal sealed class ThumbTrack : Track
    {
        public static readonly DependencyProperty GripProperty = DependencyProperty.Register("Grip", typeof(ControlTemplate), typeof(ThumbTrack),
            new PropertyMetadata(null, (track, e) => ((ThumbTrack)track).Thumb = new Thumb { Template = (ControlTemplate)e.NewValue }));
    }
}
