using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MeowCursor.Desktop;

/// <summary>A square picture with premultiplied alpha, four bytes per pixel in the order blue, green, red, alpha.</summary>
internal sealed record Sprite(int Side, byte[] Pixels)
{
    private const string CatResource = "prototype-cat.png";
    private const int CellSide = 320;   // windows/golden/coats/pose.json: four cells side by side, the first one at -45 degrees

    public int Stride => Side * 4;

    public static Sprite Cat(int side) => Draw(side, g =>
    {
        using var sheet = LoadCat();
        g.InterpolationMode = InterpolationMode.HighQualityBicubic;
        g.DrawImage(sheet, new Rectangle(0, 0, side, side), new Rectangle(0, 0, CellSide, CellSide), GraphicsUnit.Pixel);
    });

    public static Sprite Empty { get; } = new(1, new byte[4]);

    /// <summary>The red dot of Marker.laser in the Mac version. It shows where a click lands.</summary>
    public static Sprite Dot(int side, double pixelsPerPoint) => DrawMarker(side, pixelsPerPoint, DrawDot);

    /// <summary>Desktop.pointer with a hand: a larger dot with a ring around it means "this can be clicked".</summary>
    public static Sprite HandDot(int side, double pixelsPerPoint) => DrawMarker(side, pixelsPerPoint, g =>
    {
        var circle = new RectangleF(-11, -11, 22, 22);
        using var shade = new Pen(Color.FromArgb(204, 0x33, 0x29, 0x2A), 4.4f);
        using var white = new Pen(Color.White, 3.2f);
        using var red = new Pen(Color.FromArgb(0xFF, 0x3B, 0x3F), 1.6f);
        g.DrawEllipse(shade, circle);
        g.DrawEllipse(white, circle);
        g.DrawEllipse(red, circle);
        g.ScaleTransform(1.35f, 1.35f);
        DrawDot(g);
    });

    private static Sprite DrawMarker(int side, double pixelsPerPoint, Action<Graphics> draw) => Draw(side, g =>
    {
        g.SmoothingMode = SmoothingMode.AntiAlias;
        g.TranslateTransform(side / 2f, side / 2f);
        g.ScaleTransform((float)pixelsPerPoint, (float)pixelsPerPoint);
        draw(g);
    });

    private static void DrawDot(Graphics g)
    {
        var dot = new RectangleF(-3.3f, -3.3f, 6.6f, 6.6f);
        using var shade = new Pen(Color.FromArgb(140, 0x33, 0x29, 0x2A), 4.4f);
        using var white = new Pen(Color.White, 3.2f);
        using var red = new SolidBrush(Color.FromArgb(0xFF, 0x3B, 0x3F));
        using var shine = new SolidBrush(Color.FromArgb(191, Color.White));
        g.DrawEllipse(shade, dot);
        g.DrawEllipse(white, dot);
        g.FillEllipse(red, dot);
        g.FillEllipse(shine, -1.9f, -1.9f, 1.9f, 1.7f);
    }

    /// <summary>The cat's face, for the notification area.</summary>
    public static Icon TrayIcon(int side)
    {
        using var sheet = LoadCat();
        using var bitmap = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bitmap))
        {
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.DrawImage(sheet, new Rectangle(0, 0, side, side), new Rectangle(152, 112, 88, 88), GraphicsUnit.Pixel);
        }
        return Icon.FromHandle(bitmap.GetHicon());
    }

    private static Bitmap LoadCat()
    {
        using var stream = typeof(Sprite).Assembly.GetManifestResourceStream(CatResource)
            ?? throw new InvalidOperationException($"The picture {CatResource} is missing from the program.");
        using var image = Image.FromStream(stream);
        return new Bitmap(image);
    }

    private static Sprite Draw(int side, Action<Graphics> draw)
    {
        using var bitmap = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
        using (var g = Graphics.FromImage(bitmap)) draw(g);
        var data = bitmap.LockBits(new Rectangle(0, 0, side, side), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        try
        {
            var pixels = new byte[side * side * 4];
            for (var y = 0; y < side; y++) Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * side * 4, side * 4);
            return new Sprite(side, pixels);
        }
        finally
        {
            bitmap.UnlockBits(data);
        }
    }
}
