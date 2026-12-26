namespace MeowCursor.Desktop;

/// <summary>A square picture with the hot spot in the middle pixel: premultiplied, four bytes per pixel, blue first.</summary>
internal sealed record CursorImage(int Side, byte[] Pixels);

/// <summary>A cursor image as premultiplied 0xAARRGGBB pixels, one per element, top row first.</summary>
internal sealed record CursorPicture(int Width, int Height, int HotX, int HotY, uint[] Pixels)
{
    private const uint Black = 0xFF000000, White = 0xFFFFFFFF, OpaqueAlpha = 0xFF000000;

    /// <summary>
    /// The old two-mask format of the text cursor and the crosshair. keep = leave the screen as it is, flip = invert.
    /// Both together invert the screen, which an overlay cannot do, so those pixels become black with a white edge.
    /// </summary>
    public static CursorPicture FromMasks(int width, int height, int hotX, int hotY, bool[] keep, bool[] flip)
    {
        var inverting = keep.Zip(flip, (k, f) => k && f).ToArray();
        var pixels = new uint[width * height];
        for (var i = 0; i < pixels.Length; i++)
            pixels[i] = inverting[i] ? Black : keep[i] ? HasNeighbour(inverting, width, height, i) ? White : 0 : flip[i] ? White : Black;
        return new CursorPicture(width, height, hotX, hotY, pixels);
    }

    /// <summary>A colour cursor. Old ones have no alpha at all and use the mask instead.</summary>
    public static CursorPicture FromColour(int width, int height, int hotX, int hotY, uint[] colour, bool[] keep)
    {
        var hasAlpha = colour.Any(c => c >> 24 != 0);
        var pixels = hasAlpha ? colour.Select(Premultiply) : colour.Zip(keep, (c, k) => k ? 0 : c | OpaqueAlpha);
        return new CursorPicture(width, height, hotX, hotY, pixels.ToArray());
    }

    /// <summary>A square with the hot spot in the middle pixel, ready for the marker window.</summary>
    public CursorImage Centred()
    {
        int hotX = Math.Clamp(HotX, 0, Width - 1), hotY = Math.Clamp(HotY, 0, Height - 1);
        var reach = Math.Max(Math.Max(hotX, Width - 1 - hotX), Math.Max(hotY, Height - 1 - hotY));
        var side = reach * 2 + 1;
        var bytes = new byte[side * side * 4];
        for (var y = 0; y < Height; y++)
            Buffer.BlockCopy(Pixels, y * Width * 4, bytes, ((y + reach - hotY) * side + reach - hotX) * 4, Width * 4);
        return new CursorImage(side, bytes);
    }

    private static bool HasNeighbour(bool[] mask, int width, int height, int index)
    {
        int cx = index % width, cy = index / width;
        for (var y = Math.Max(0, cy - 1); y <= Math.Min(height - 1, cy + 1); y++)
            for (var x = Math.Max(0, cx - 1); x <= Math.Min(width - 1, cx + 1); x++)
                if (mask[y * width + x]) return true;
        return false;
    }

    private static uint Premultiply(uint c)
    {
        var alpha = c >> 24;
        uint Channel(int shift) => ((c >> shift & 255) * alpha + 127) / 255 << shift;
        return alpha << 24 | Channel(16) | Channel(8) | Channel(0);
    }
}
