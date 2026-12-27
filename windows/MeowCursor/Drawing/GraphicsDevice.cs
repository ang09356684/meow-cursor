using MeowCursor.Guard;
using SharpGen.Runtime;
using Vortice.Direct2D1;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using FeatureLevel = Vortice.Direct3D.FeatureLevel;

namespace MeowCursor.Drawing;

/// <summary>
/// Direct3D for the cat and Direct2D for everything flat, on the same graphics card.
/// One of these belongs to one thread. When the device is lost, all of it is thrown away and built again.
/// </summary>
internal sealed class GraphicsDevice : IDisposable
{
    // D3D 11.0 is what the shader needs. Every card that Windows 11 supports has it.
    private const int Microsoft = 0x1414, BasicRender = 0x8C;
    private static readonly FeatureLevel[] Levels = [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0];

    public ID3D11Device Device { get; }
    public ID3D11DeviceContext Context { get; }
    public ID2D1Factory1 Flat { get; }
    public ID2D1DeviceContext Canvas { get; }

    private GraphicsDevice(ID3D11Device device, ID3D11DeviceContext context)
    {
        Device = device;
        Context = context;
        Flat = D2D1.D2D1CreateFactory<ID2D1Factory1>();
        using var dxgi = device.QueryInterface<IDXGIDevice>();
        using var adapter = dxgi.GetAdapter();
        // Without a card, Windows offers its own "card", which is software as well.
        IsSoftware = adapter.Description is { VendorId: Microsoft, DeviceId: BasicRender };
        using var flat = Flat.CreateDevice(dxgi);
        Canvas = flat.CreateDeviceContext(DeviceContextOptions.None);
        // Everything here is measured in pixels.
        Canvas.SetDpi(96, 96);
        Canvas.UnitMode = UnitMode.Pixels;
    }

    /// <summary>Test only: pretend that this computer has no graphics card.</summary>
    public static bool WithoutCard { get; set; }

    /// <summary>Falls back to drawing without a graphics card, slower but correct.</summary>
    /// <param name="software">Always without the card. Tests use it to get the same pixels everywhere.</param>
    public static GraphicsDevice Create(bool software = false)
    {
        software |= WithoutCard;
        if (!software && TryCreate(DriverType.Hardware) is { } hardware) return hardware;
        if (!software) Log.Write("no usable graphics card, drawing in software");
        return TryCreate(DriverType.Warp) ?? throw new InvalidOperationException("Direct3D 11 is not available on this computer.");
    }

    /// <summary>True when the processor does all the drawing, so every picture is expensive.</summary>
    public bool IsSoftware { get; }

    /// <summary>False when the device was lost, for example after a driver update.</summary>
    public bool IsHealthy => Device.DeviceRemovedReason.Success;

    /// <summary>Lets Direct2D draw into a Direct3D texture. Disposing the bitmap does not touch the texture.</summary>
    public ID2D1Bitmap1 OpenForDrawing(ID3D11Texture2D texture, Format format)
    {
        using var surface = texture.QueryInterface<IDXGISurface>();
        var properties = new BitmapProperties1(new Vortice.DCommon.PixelFormat(format, Vortice.DCommon.AlphaMode.Premultiplied), 96, 96,
            BitmapOptions.Target | BitmapOptions.CannotDraw);
        return Canvas.CreateBitmapFromDxgiSurface(surface, properties);
    }

    public void Dispose()
    {
        Canvas.Dispose();
        Flat.Dispose();
        Context.Dispose();
        Device.Dispose();
    }

    private static GraphicsDevice? TryCreate(DriverType type)
    {
        // BgraSupport is what Direct2D and DirectComposition need.
        var result = D3D11.D3D11CreateDevice(null, type, DeviceCreationFlags.BgraSupport, Levels, out ID3D11Device? device, out ID3D11DeviceContext? context);
        if (result.Failure || device is null || context is null) return null;
        try
        {
            return new GraphicsDevice(device, context);
        }
        catch (SharpGenException e)
        {
            Log.Write($"could not use the {type} device: {e.ResultCode}");
            context.Dispose();
            device.Dispose();
            return null;
        }
    }
}
