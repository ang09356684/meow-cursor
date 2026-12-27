using System.Drawing;
using System.Drawing.Imaging;
using System.Numerics;
using System.Runtime.InteropServices;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using MeowCursor.Drawing;
using Windows.Win32;
using Windows.Win32.UI.WindowsAndMessaging;

namespace MeowCursor.Tray;

/// <summary>The face of the current cat, for the notification area.</summary>
internal static class TrayIcons
{
    private const float FaceUnits = 0.62f;   // how much of the cat fits into the icon

    /// <summary>The icon of the program, until the face is drawn.</summary>
    public static Icon Program(int side)
    {
        using var stream = typeof(TrayIcons).Assembly.GetManifestResourceStream("MeowCursor.ico")
            ?? throw new InvalidOperationException("The icon is missing from the program.");
        return new Icon(stream, side, side);
    }

    /// <summary>Draws the face on a graphics device of its own. Takes a moment, so call it from another thread.</summary>
    public static byte[] Face(Coat coat, int side)
    {
        using var graphics = GraphicsDevice.Create();
        using var renderer = new CatRenderer(graphics);
        return Face(renderer, graphics, coat, side);
    }

    /// <summary>Draws the face with what is there already.</summary>
    public static byte[] Face(CatRenderer renderer, GraphicsDevice graphics, Coat coat, int side)
    {
        var pose = Anim.Stand(new AnimContext());
        // Looking at the viewer, with a little more ink so the small picture stays readable
        var probe = Build(pose, coat, side, FaceUnits / side);
        using var picture = new Picture(graphics, side, side);
        renderer.Draw(picture.Target, side, side, probe, coat, inBetween: true);
        return picture.Read();
    }

    private static Rig Build(in Pose pose, Coat coat, int side, float unitsPerPixel) =>
        Rig.Build(pose, -MathF.PI / 2, coat, new RigView(new Vector2(side), unitsPerPixel, 0.022f, 0.02f, 0));

    public static Icon FromPixels(byte[] pixels, int side)
    {
        using var bitmap = new Bitmap(side, side, PixelFormat.Format32bppPArgb);
        var data = bitmap.LockBits(new Rectangle(0, 0, side, side), ImageLockMode.WriteOnly, PixelFormat.Format32bppPArgb);
        for (var y = 0; y < side; y++) Marshal.Copy(pixels, y * side * 4, data.Scan0 + y * data.Stride, side * 4);
        bitmap.UnlockBits(data);
        var handle = bitmap.GetHicon();
        try
        {
            using var borrowed = Icon.FromHandle(handle);
            return (Icon)borrowed.Clone();   // owns its own copy, so the handle can go
        }
        finally
        {
            PInvoke.DestroyIcon(new HICON(handle));
        }
    }
}
