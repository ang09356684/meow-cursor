using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Media.Effects;
using MeowCursor.Core.Panel;

namespace MeowCursor.Panel.Craft;

/// <summary>
/// The base of all buttons: no Windows look, a bit smaller while pressed, and a frame for people who use the keyboard.
/// Everything is at least 44 points high, because the cat hides what is next to the pointer.
/// </summary>
internal class CraftButton : Button
{
    private readonly ScaleTransform size = new(1, 1);

    public CraftButton(Action onClick)
    {
        Template = Bare.Template(typeof(Button));
        Click += (_, _) => onClick();
        RenderTransform = size;
        RenderTransformOrigin = new Point(0.5, 0.5);
        Cursor = Cursors.Hand;
        IsEnabledChanged += (_, _) => Opacity = IsEnabled ? 1 : DisabledOpacity;
    }

    protected virtual double DisabledOpacity => 0.45;
    protected virtual double PressedSize => 0.95;
    protected PanelTheme? Theme { get; private set; }

    public virtual void Update(PanelTheme theme)
    {
        Theme = theme;
        FocusVisualStyle = Bare.FocusFrame(theme);
        InvalidateVisual();
    }

    protected override void OnIsPressedChanged(DependencyPropertyChangedEventArgs e)
    {
        base.OnIsPressedChanged(e);
        Motion.To(size, IsPressed ? PressedSize : 1, 80);
    }

    protected override void OnMouseEnter(MouseEventArgs e)
    {
        base.OnMouseEnter(e);
        InvalidateVisual();
    }

    protected override void OnMouseLeave(MouseEventArgs e)
    {
        base.OnMouseLeave(e);
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d) => d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
}

/// <summary>An important button: a solid shape with a seam.</summary>
internal sealed class SolidButton : CraftButton
{
    private readonly TextBlock text = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock symbol = new() { FontFamily = Lettering.Symbols, FontSize = 14, Margin = new Thickness(0, 1, 8, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };

    public SolidButton(Lettering letters, Action onClick) : base(onClick)
    {
        Height = 48;
        Padding = new Thickness(20, 0, 20, 0);
        (text.FontFamily, text.FontSize, text.FontWeight) = (letters.Text, 14, FontWeights.SemiBold);
        Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { symbol, text } };
    }

    public void Say(string label, string? icon = null)
    {
        text.Text = label;
        symbol.Text = icon ?? "";
        symbol.Visibility = icon is null ? Visibility.Collapsed : Visibility.Visible;
        AutomationProperties.SetName(this, label);
    }

    public override void Update(PanelTheme theme)
    {
        base.Update(theme);
        text.Foreground = symbol.Foreground = Paint.Brush(theme.OnSolid);
    }

    protected override void OnRender(DrawingContext d)
    {
        if (Theme is null) return;
        var area = new Rect(RenderSize);
        Paint.Capsule(d, Paint.Brush(Theme.Solid), null, area);
        Paint.Capsule(d, null, Paint.Seam(Theme.OnSolid, 1.5, 5, 4, IsMouseOver ? 0.9 : 0.4), area.Inset(4));
    }
}

/// <summary>A less important button: only the seam.</summary>
internal sealed class SeamButton : CraftButton
{
    private readonly TextBlock text = new() { VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock symbol = new() { FontFamily = Lettering.Symbols, FontSize = 14, Margin = new Thickness(0, 1, 6, 0), VerticalAlignment = VerticalAlignment.Center, Visibility = Visibility.Collapsed };

    public SeamButton(Lettering letters, string label, Action onClick, string? icon = null) : base(onClick)
    {
        Height = 44;
        Padding = new Thickness(16, 0, 16, 0);
        (text.FontFamily, text.FontSize, text.FontWeight, text.Text) = (letters.Text, 14, FontWeights.SemiBold, label);
        if (icon is not null) (symbol.Text, symbol.Visibility) = (icon, Visibility.Visible);
        Content = new StackPanel { Orientation = Orientation.Horizontal, Children = { symbol, text } };
        AutomationProperties.SetName(this, label);
    }

    public override void Update(PanelTheme theme)
    {
        base.Update(theme);
        text.Foreground = symbol.Foreground = Paint.Brush(theme.Ink);
    }

    protected override void OnRender(DrawingContext d)
    {
        if (Theme is null) return;
        var area = new Rect(RenderSize);
        Paint.Capsule(d, Paint.Brush(Theme.Ink, IsMouseOver && IsEnabled ? 0.12 : 0.001), null, area);
        Paint.Capsule(d, null, Paint.Seam(Theme.Soft, 1.5, 5, 4), area.Inset(2));
    }
}

/// <summary>A button around anything. A <see cref="StickerPicture"/> inside lifts up when the pointer is over it.</summary>
internal sealed class StickerButton : CraftButton
{
    public StickerButton(UIElement content, Action onClick) : base(onClick) => Content = content;

    protected override double DisabledOpacity => 0.25;
    protected override double PressedSize => 0.94;
}

/// <summary>A picture that lifts up when the pointer is over the button it belongs to.</summary>
internal sealed class StickerPicture : Border
{
    private readonly Image image = new() { Stretch = Stretch.Uniform };
    private readonly DropShadowEffect shadow = new() { Color = Colors.Black, Direction = 270, ShadowDepth = 1, BlurRadius = 4, Opacity = 0.16 };
    private readonly ScaleTransform size = new(1, 1);
    private readonly RotateTransform turn = new();
    private readonly double tilt;
    private bool lifted, dark;

    public StickerPicture(double tilt = -4)
    {
        this.tilt = tilt;
        Child = image;
        Effect = shadow;
        RenderTransform = new TransformGroup { Children = { size, turn } };
        RenderTransformOrigin = new Point(0.5, 0.5);
        RenderOptions.SetBitmapScalingMode(image, BitmapScalingMode.HighQuality);
        Loaded += (_, _) =>
        {
            if (Ancestor() is not { } button) return;
            button.MouseEnter += (_, _) => Lift(true);
            button.MouseLeave += (_, _) => Lift(false);
        };
    }

    public void Show(ImageSource? picture, Size shown, PanelTheme theme)
    {
        image.Source = picture;
        (Width, Height) = (shown.Width, shown.Height);
        dark = theme.Dark;
        Shade();
    }

    private void Lift(bool wanted)
    {
        lifted = wanted;
        Motion.To(size, wanted ? 1.09 : 1, 220, bounce: true);
        Motion.To(turn, RotateTransform.AngleProperty, wanted ? tilt : 0, 220, bounce: true);
        Shade();
    }

    private void Shade() => (shadow.Opacity, shadow.BlurRadius, shadow.ShadowDepth) = lifted ? (dark ? 0.5 : 0.26, 10, 4) : (dark ? 0.5 : 0.16, 4, 1);

    private ButtonBase? Ancestor()
    {
        for (DependencyObject? at = this; at is not null; at = VisualTreeHelper.GetParent(at))
            if (at is ButtonBase button) return button;
        return null;
    }
}

/// <summary>A switch: the ball of yarn rolls to the right and leaves its thread behind.</summary>
internal sealed class YarnToggle : ToggleButton
{
    private static readonly DependencyProperty RollProperty = DependencyProperty.Register(
        nameof(Roll), typeof(double), typeof(YarnToggle), new FrameworkPropertyMetadata(0.0, FrameworkPropertyMetadataOptions.AffectsRender));

    private const double TrackWidth = 64, TrackHeight = 36;
    private readonly Action<bool> onChange;
    private PanelTheme? theme;
    private bool updating;
    private bool? shown;

    public YarnToggle(string title, UIElement label, Action<bool> onChange)
    {
        this.onChange = onChange;
        Template = Bare.Template(typeof(ToggleButton));
        HorizontalContentAlignment = HorizontalAlignment.Left;
        Content = label;
        Padding = new Thickness(0, 0, TrackWidth + 16, 0);
        MinHeight = 44;
        Cursor = Cursors.Hand;
        AutomationProperties.SetName(this, title);
        MouseEnter += (_, _) => InvalidateVisual();
        MouseLeave += (_, _) => InvalidateVisual();
    }

    private double Roll => (double)GetValue(RollProperty);

    public void Update(bool on, PanelTheme newTheme)
    {
        theme = newTheme;
        FocusVisualStyle = Bare.FocusFrame(newTheme);
        updating = true;
        IsChecked = on;
        updating = false;
        if (shown != on)
        {
            var time = shown is null || !SystemParameters.ClientAreaAnimation ? 0 : 280;
            shown = on;
            BeginAnimation(RollProperty, new DoubleAnimation(on ? 1 : 0, TimeSpan.FromMilliseconds(time)) { EasingFunction = new CubicEase { EasingMode = EasingMode.EaseOut } });
        }
        InvalidateVisual();
    }

    protected override void OnChecked(RoutedEventArgs e)
    {
        base.OnChecked(e);
        if (!updating) onChange(true);
    }

    protected override void OnUnchecked(RoutedEventArgs e)
    {
        base.OnUnchecked(e);
        if (!updating) onChange(false);
    }

    protected override void OnRender(DrawingContext d)
    {
        d.DrawRectangle(Brushes.Transparent, null, new Rect(RenderSize));
        if (theme is null) return;
        var track = new Rect(ActualWidth - TrackWidth, (ActualHeight - TrackHeight) / 2, TrackWidth, TrackHeight);
        Paint.Capsule(d, Paint.Brush(theme.Ink, IsMouseOver ? 0.16 : 0.09), null, track);
        Paint.Capsule(d, null, Paint.Seam(theme.Soft, 1.5, 4, 4), track.Inset(1));
        double ball = track.X + 18 + 28 * Roll, y = track.Middle().Y;
        if (Roll > 0.05) Yarn.Thread(d, Yarn.Straight(track.X + 9, ball - 8, y), theme);
        Yarn.Ball(d, new Point(ball, y), 14, 2.4 * Roll, theme, on: Roll > 0.5);
    }
}

/// <summary>Controls without the Windows look.</summary>
internal static class Bare
{
    /// <summary>Only the content, with the padding around it.</summary>
    public static ControlTemplate Template(Type control)
    {
        var content = new FrameworkElementFactory(typeof(ContentPresenter));
        content.SetValue(FrameworkElement.MarginProperty, new TemplateBindingExtension(Control.PaddingProperty));
        content.SetValue(FrameworkElement.HorizontalAlignmentProperty, new TemplateBindingExtension(Control.HorizontalContentAlignmentProperty));
        content.SetValue(FrameworkElement.VerticalAlignmentProperty, new TemplateBindingExtension(Control.VerticalContentAlignmentProperty));
        return new ControlTemplate(control) { VisualTree = content };
    }

    /// <summary>Windows only shows this for the keyboard, never for the mouse.</summary>
    public static Style FocusFrame(PanelTheme theme)
    {
        var frame = new FrameworkElementFactory(typeof(Border));
        frame.SetValue(Border.BorderBrushProperty, Paint.Brush(theme.Ink));
        frame.SetValue(Border.BorderThicknessProperty, new Thickness(2));
        frame.SetValue(Border.CornerRadiusProperty, new CornerRadius(14));
        frame.SetValue(FrameworkElement.MarginProperty, new Thickness(-3));
        return new Style { Setters = { new Setter(Control.TemplateProperty, new ControlTemplate(typeof(Control)) { VisualTree = frame }) } };
    }
}

internal static class Motion
{
    public static void To(ScaleTransform target, double value, double milliseconds, bool bounce = false)
    {
        To(target, ScaleTransform.ScaleXProperty, value, milliseconds, bounce);
        To(target, ScaleTransform.ScaleYProperty, value, milliseconds, bounce);
    }

    /// <summary>At once for people who turned animations off in Windows.</summary>
    public static void To(Animatable target, DependencyProperty property, double value, double milliseconds, bool bounce = false)
    {
        IEasingFunction easing = bounce ? new BackEase { EasingMode = EasingMode.EaseOut, Amplitude = 0.6 } : new QuadraticEase { EasingMode = EasingMode.EaseOut };
        target.BeginAnimation(property, new DoubleAnimation(value, TimeSpan.FromMilliseconds(SystemParameters.ClientAreaAnimation ? milliseconds : 0)) { EasingFunction = easing });
    }
}
