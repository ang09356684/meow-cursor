using System.Drawing;
using System.Drawing.Imaging;
using System.Runtime.InteropServices;

namespace MeowCursor.Tests.Golden;

/// <summary>A picture in memory: premultiplied blue, green, red, alpha.</summary>
internal sealed record PixelPicture(int Width, int Height, byte[] Pixels)
{
    public static PixelPicture Load(string path)
    {
        using var bitmap = new Bitmap(path);
        var pixels = new byte[bitmap.Width * bitmap.Height * 4];
        var data = bitmap.LockBits(new Rectangle(0, 0, bitmap.Width, bitmap.Height), ImageLockMode.ReadOnly, PixelFormat.Format32bppPArgb);
        for (var y = 0; y < bitmap.Height; y++) Marshal.Copy(data.Scan0 + y * data.Stride, pixels, y * bitmap.Width * 4, bitmap.Width * 4);
        bitmap.UnlockBits(data);
        return new PixelPicture(bitmap.Width, bitmap.Height, pixels);
    }

    public void Save(string path)
    {
        using var bitmap = new Bitmap(Width, Height, PixelFormat.Format32bppPArgb);
        var data = bitmap.LockBits(new Rectangle(0, 0, Width, Height), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        for (var y = 0; y < Height; y++) Marshal.Copy(Pixels, y * Width * 4, data.Scan0 + y * data.Stride, Width * 4);
        bitmap.UnlockBits(data);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        bitmap.Save(path, ImageFormat.Png);
    }

    public PixelPicture Cell(int x, int y, int side)
    {
        var cell = new byte[side * side * 4];
        for (var row = 0; row < side; row++) Buffer.BlockCopy(Pixels, ((y * side + row) * Width + x * side) * 4, cell, row * side * 4, side * 4);
        return new PixelPicture(side, side, cell);
    }

    /// <summary>Half the size, every pixel the average of four.</summary>
    public PixelPicture Halved()
    {
        int w = Width / 2, h = Height / 2;
        var half = new byte[w * h * 4];
        for (var i = 0; i < half.Length; i++)
        {
            int c = i & 3, x = i / 4 % w * 2, y = i / 4 / w * 2;
            int At(int dx, int dy) => Pixels[((y + dy) * Width + x + dx) * 4 + c];
            half[i] = (byte)((At(0, 0) + At(1, 0) + At(0, 1) + At(1, 1) + 2) / 4);
        }
        return new PixelPicture(w, h, half);
    }

    /// <summary>The average difference of a channel, and the share of pixels where a person could notice something.</summary>
    public (double Average, double Noticeable) Compare(PixelPicture other)
    {
        Assert.Equal((Width, Height), (other.Width, other.Height));
        long sum = 0;
        var noticeable = 0;
        for (var i = 0; i < Pixels.Length; i += 4)
        {
            var worst = 0;
            for (var c = 0; c < 4; c++)
            {
                var off = Math.Abs(Pixels[i + c] - other.Pixels[i + c]);
                sum += off;
                worst = Math.Max(worst, off);
            }
            if (worst > 40) noticeable++;
        }
        return (sum / (double)Pixels.Length, noticeable / (double)(Width * Height));
    }

    /// <summary>Several pictures of the same height next to each other.</summary>
    public static PixelPicture Row(params PixelPicture[] parts)
    {
        int width = parts.Sum(p => p.Width), height = parts[0].Height, x = 0;
        var pixels = new byte[width * height * 4];
        foreach (var part in parts)
        {
            for (var y = 0; y < height; y++) Buffer.BlockCopy(part.Pixels, y * part.Width * 4, pixels, (y * width + x) * 4, part.Width * 4);
            x += part.Width;
        }
        return new PixelPicture(width, height, pixels);
    }

    public static PixelPicture Column(IReadOnlyList<PixelPicture> parts) =>
        new(parts[0].Width, parts.Sum(p => p.Height), parts.SelectMany(p => p.Pixels).ToArray());
}
