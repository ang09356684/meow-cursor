using System.Numerics;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using MeowCursor.Core.Panel;

namespace MeowCursor.Panel.Craft;

/// <summary>
/// The knitted cloth behind the large cat: yarn above, a band in the main colour of the cat below, and a row of cat heads
/// where they meet. Port of PanelKnit and KnitCloth.
/// </summary>
internal sealed class KnitCloth : FrameworkElement
{
    /// <summary>The height of the band, from the bottom.</summary>
    public const double BandHeight = 188;

    private const double CellWidth = 8, CellHeight = 7;
    private const int HeadColumns = 12, HeadWidth = 9;
    private static readonly string[] Head = ["X.......X", "XX.....XX", "XXXXXXXXX", "XX.XXX.XX", "XXXX.XXXX", ".XXXXXXX."];

    private PanelTheme? theme;
    private ImageSource? cloth;
    private (Size Size, double Scale, PanelTheme Theme)? drawnFor;

    /// <summary>The colours of one stitch.</summary>
    private enum Tone { Yarn, Band, Cream }

    public PanelTheme? Theme
    {
        get => theme;
        set
        {
            if (value == theme) return;
            theme = value;
            InvalidateVisual();
        }
    }

    protected override void OnRender(DrawingContext d)
    {
        if (theme is null || ActualWidth < 1 || ActualHeight < 1) return;
        var key = (RenderSize, VisualTreeHelper.GetDpi(this).PixelsPerDip, theme);
        if (cloth is null || drawnFor != key)
        {
            cloth = Render(RenderSize, key.PixelsPerDip, theme);
            drawnFor = key;
        }
        d.DrawImage(cloth, new Rect(RenderSize));
    }

    /// <summary>As a picture, because thousands of stitches would be slow to draw again and again.</summary>
    private static BitmapSource Render(Size size, double scale, PanelTheme theme)
    {
        var visual = new DrawingVisual();
        using (var d = visual.RenderOpen()) Draw(d, size, theme);
        var picture = new RenderTargetBitmap((int)Math.Ceiling(size.Width * scale), (int)Math.Ceiling(size.Height * scale), 96 * scale, 96 * scale, PixelFormats.Pbgra32);
        picture.Render(visual);
        picture.Freeze();
        return picture;
    }

    private static void Draw(DrawingContext d, Size size, PanelTheme theme)
    {
        var top = size.Height - BandHeight;
        d.DrawRectangle(Paint.Brush(Gap(theme.Knit)), null, new Rect(0, 0, size.Width, Math.Max(0, top)));
        d.DrawRectangle(Paint.Brush(Gap(theme.Band)), null, new Rect(0, top, size.Width, BandHeight));

        int columns = (int)(size.Width / CellWidth), heads = Math.Max(1, (columns + 3) / HeadColumns), first = (columns - (heads * HeadColumns - 3)) / 2;
        int above = (int)Math.Ceiling(top / CellHeight) + 1, below = (int)Math.Ceiling(BandHeight / CellHeight);
        var stitches = Enum.GetValues<Tone>().ToDictionary(t => t, _ => new List<Point>());
        for (var row = -above; row <= below; row++)
            for (var column = -1; column <= columns + 1; column++)
                stitches[ToneOf(column, row, column - first, heads)].Add(new Point(column * CellWidth, top + row * CellHeight));
        foreach (var (tone, places) in stitches) Stitches(d, places, ColourOf(tone, theme));
    }

    /// <param name="column">Counted from the left edge.</param>
    /// <param name="row">Counted from the top of the band; negative is above it.</param>
    /// <param name="fromHeads">Counted from the first cat head.</param>
    /// <param name="heads">How many heads fit.</param>
    private static Tone ToneOf(int column, int row, int fromHeads, int heads)
    {
        var even = column % 2 == 0;
        if (row < 0) return row == -2 && even ? Tone.Band : Tone.Yarn;
        if (row is 1 or 10) return even ? Tone.Yarn : Tone.Band;
        if (row is < 3 or > 8 || fromHeads < 0 || fromHeads >= heads * HeadColumns - 3) return Tone.Band;
        var inHead = fromHeads % HeadColumns;
        if (inHead < HeadWidth) return Head[row - 3][inHead] == 'X' ? Tone.Cream : Tone.Band;
        return inHead == 10 && row is (5 or 6) ? Tone.Yarn : Tone.Band;
    }

    private static Vector3 ColourOf(Tone tone, PanelTheme theme) => tone switch
    {
        Tone.Yarn => theme.Knit,
        Tone.Band => theme.Band,
        _ => theme.Dark ? PanelTheme.Mix(theme.Cream, theme.Band, 0.25f) : theme.Cream,
    };

    /// <summary>Between the stitches</summary>
    private static Vector3 Gap(Vector3 c) => PanelTheme.Mix(c, new Vector3(0.1f, 0.06f, 0.05f), 0.17f);

    /// <summary>A stitch is a V of two leaves; the left one is a little lighter. All stitches of one colour are drawn at once.</summary>
    private static void Stitches(DrawingContext d, List<Point> places, Vector3 colour)
    {
        const double w = CellWidth, h = CellHeight;
        foreach (var side in (int[])[-1, 1])
        {
            var leaves = new StreamGeometry { FillRule = FillRule.Nonzero };
            using (var g = leaves.Open())
            {
                foreach (var p in places)
                {
                    var middle = p.X + w / 2;
                    var start = new Point(middle + side * w * 0.46, p.Y);
                    g.BeginFigure(start, isFilled: true, isClosed: true);
                    g.QuadraticBezierTo(new Point(middle + side * w * 0.56, p.Y + h * 0.95), new Point(middle + side * w * 0.04, p.Y + h * 1.35), false, false);
                    g.QuadraticBezierTo(new Point(middle - side * w * 0.02, p.Y + h * 0.30), start, false, false);
                }
            }
            leaves.Freeze();
            d.DrawGeometry(Paint.Brush(side < 0 ? PanelTheme.Mix(colour, Vector3.One, 0.05f) : colour), null, leaves);
        }
    }
}
