using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Imaging;
using Windows.Win32;
using Windows.Win32.Foundation;
using Windows.Win32.Graphics.Gdi;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MeowCursor.Desktop;

internal readonly record struct CurrentCursor(CursorKind Kind, nint Handle);

/// <summary>Reads which cursor the program below the pointer asked for, and copies its picture.</summary>
internal static unsafe class CursorReader
{
    // OCR_ and IDC_ numbers from winuser.h
    private static readonly (string Name, int Id, CursorKind Kind)[] SystemCursors =
    [
        ("arrow", 32512, CursorKind.Arrow), ("hand", 32649, CursorKind.Hand),
        ("wait", 32514, CursorKind.Busy), ("starting", 32650, CursorKind.Busy),
        ("text", 32513, CursorKind.Shape), ("cross", 32515, CursorKind.Shape), ("up", 32516, CursorKind.Shape),
        ("size nwse", 32642, CursorKind.Shape), ("size nesw", 32643, CursorKind.Shape), ("size we", 32644, CursorKind.Shape),
        ("size ns", 32645, CursorKind.Shape), ("size all", 32646, CursorKind.Shape), ("no", 32648, CursorKind.Shape), ("help", 32651, CursorKind.Shape),
    ];

    /// <summary>System cursors are shared, so every program that uses one has the same handle.</summary>
    private static readonly Dictionary<nint, (string Name, CursorKind Kind)> Known = LoadKnown();

    public static CurrentCursor Current()
    {
        var info = new CURSORINFO { cbSize = (uint)sizeof(CURSORINFO) };
        if (!PInvoke.GetCursorInfo(ref info) || info.hCursor.IsNull) return default;
        nint handle = info.hCursor;
        return new CurrentCursor(Known.TryGetValue(handle, out var known) ? known.Kind : CursorKind.Shape, handle);
    }

    public static string NameOf(nint handle) => handle == 0 ? "" : Known.TryGetValue(handle, out var known) ? known.Name : "own cursor";

    /// <summary>Null when the cursor is already gone or its format is unknown.</summary>
    public static CursorImage? Copy(nint handle, uint dpi)
    {
        if (Read(handle) is not { } picture) return null;
        // Windows draws its own cursors in the size of the monitor; a program's own cursor keeps its size.
        var side = PInvoke.GetSystemMetricsForDpi(SYSTEM_METRICS_INDEX.SM_CXCURSOR, dpi);
        return (Known.ContainsKey(handle) && side > 0 && side != picture.Width ? Resize(picture, side) : picture).Centred();
    }

    private static CursorPicture? Read(nint handle)
    {
        ICONINFO info;
        if (!PInvoke.GetIconInfo(new HICON(handle), &info)) return null;
        try
        {
            if (ReadBitmap(info.hbmMask) is not { } mask) return null;
            int hotX = (int)info.xHotspot, hotY = (int)info.yHotspot;
            if (!info.hbmColor.IsNull)
            {
                return ReadBitmap(info.hbmColor) is { } colour && colour.Pixels.Length == mask.Pixels.Length
                    ? CursorPicture.FromColour(colour.Width, colour.Height, hotX, hotY, colour.Pixels, IsSet(mask.Pixels))
                    : null;
            }
            // Without a colour bitmap both masks are in one, the first above the second.
            var half = mask.Pixels.Length / 2;
            return CursorPicture.FromMasks(mask.Width, mask.Height / 2, hotX, hotY, IsSet(mask.Pixels[..half]), IsSet(mask.Pixels[half..]));
        }
        finally
        {
            PInvoke.DeleteObject(info.hbmMask);
            if (!info.hbmColor.IsNull) PInvoke.DeleteObject(info.hbmColor);
        }
    }

    private static bool[] IsSet(uint[] pixels) => Array.ConvertAll(pixels, p => (p & 0xFFFFFF) != 0);

    private static (int Width, int Height, uint[] Pixels)? ReadBitmap(HBITMAP bitmap)
    {
        BITMAP size;
        if (PInvoke.GetObject(bitmap, sizeof(BITMAP), &size) == 0 || size.bmWidth <= 0 || size.bmHeight <= 0) return null;
        var pixels = new uint[size.bmWidth * size.bmHeight];
        var format = new BITMAPINFO
        {
            bmiHeader = new BITMAPINFOHEADER
            {
                biSize = (uint)sizeof(BITMAPINFOHEADER),
                biWidth = size.bmWidth,
                biHeight = -size.bmHeight,   // negative: top row first
                biPlanes = 1,
                biBitCount = 32,
            },
        };
        var dc = PInvoke.GetDC(HWND.Null);
        try
        {
            fixed (uint* target = pixels)
            {
                var lines = PInvoke.GetDIBits(dc, bitmap, 0, (uint)size.bmHeight, target, &format, DIB_USAGE.DIB_RGB_COLORS);
                return lines == size.bmHeight ? (size.bmWidth, size.bmHeight, pixels) : null;
            }
        }
        finally
        {
            _ = PInvoke.ReleaseDC(HWND.Null, dc);
        }
    }

    private static CursorPicture Resize(CursorPicture picture, int side)
    {
        var height = Math.Max(1, picture.Height * side / picture.Width);
        var scale = side / (double)picture.Width;
        var pixels = new uint[side * height];
        fixed (uint* from = picture.Pixels)
        fixed (uint* to = pixels)
        {
            using var source = new Bitmap(picture.Width, picture.Height, picture.Width * 4, PixelFormat.Format32bppPArgb, (nint)from);
            using var target = new Bitmap(side, height, side * 4, PixelFormat.Format32bppPArgb, (nint)to);
            using var g = Graphics.FromImage(target);
            g.InterpolationMode = InterpolationMode.HighQualityBicubic;
            g.PixelOffsetMode = PixelOffsetMode.HighQuality;
            g.DrawImage(source, new Rectangle(0, 0, side, height), new Rectangle(0, 0, picture.Width, picture.Height), GraphicsUnit.Pixel);
        }
        return new CursorPicture(side, height, (int)(picture.HotX * scale), (int)(picture.HotY * scale), pixels);
    }

    private static Dictionary<nint, (string, CursorKind)> LoadKnown()
    {
        var known = new Dictionary<nint, (string, CursorKind)>();
        foreach (var (name, id, kind) in SystemCursors)
        {
            nint handle = PInvoke.LoadCursor(HINSTANCE.Null, new PCWSTR((char*)id));
            if (handle != 0) known.TryAdd(handle, (name, kind));
        }
        return known;
    }
}
