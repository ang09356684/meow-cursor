using MeowCursor.Drawing;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace MeowCursor.Desktop;

/// <summary>What the two overlay windows need on top of a <see cref="GraphicsDevice"/>: a way to show pictures on the desktop.</summary>
internal sealed class OverlayGraphics : IDisposable
{
    private OverlayGraphics(GraphicsDevice drawing, IDXGIFactory2 factory, IDCompositionDevice composition) =>
        (Drawing, Factory, Composition) = (drawing, factory, composition);

    public GraphicsDevice Drawing { get; }
    public IDXGIFactory2 Factory { get; }
    public IDCompositionDevice Composition { get; }

    /// <summary>False when a device was lost, for example after a driver update.</summary>
    public bool IsHealthy => Drawing.IsHealthy && Composition.CheckDeviceState(out var valid).Success && valid;

    public static OverlayGraphics Create()
    {
        var drawing = GraphicsDevice.Create();
        IDXGIFactory2? factory = null;
        try
        {
            using var dxgi = drawing.Device.QueryInterface<IDXGIDevice>();
            using var adapter = dxgi.GetAdapter();
            factory = adapter.GetParent<IDXGIFactory2>();
            return new OverlayGraphics(drawing, factory, DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgi));
        }
        catch
        {
            factory?.Dispose();
            drawing.Dispose();
            throw;
        }
    }

    public void Dispose()
    {
        Composition.Dispose();
        Factory.Dispose();
        Drawing.Dispose();
    }
}
