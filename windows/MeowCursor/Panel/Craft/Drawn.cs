using System.Windows;
using System.Windows.Media;
using MeowCursor.Core.Panel;

namespace MeowCursor.Panel.Craft;

/// <summary>A small thing that is drawn by a function and drawn again when the colours change.</summary>
internal sealed class Drawn(Action<DrawingContext, Size, PanelTheme> draw) : FrameworkElement
{
    private PanelTheme? theme;

    public void Update(PanelTheme newTheme)
    {
        theme = newTheme;
        InvalidateVisual();
    }

    protected override void OnRender(DrawingContext d)
    {
        if (theme is not null && RenderSize.Width > 0) draw(d, RenderSize, theme);
    }

    /// <summary>A seam on the paper that separates two parts of a page.</summary>
    public static Drawn Seam() => new((d, size, theme) => d.DrawGeometry(null, Paint.Seam(theme.Soft, 1.5, 6, 6, 0.7), Yarn.Straight(1, size.Width - 1, size.Height / 2)));
}
