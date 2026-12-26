using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace MeowCursor.Desktop;

/// <summary>The graphics device shared by both overlay windows. Thrown away and rebuilt when the device is lost.</summary>
internal sealed class OverlayGraphics : IDisposable
{
    public required ID3D11Device Device { get; init; }
    public required ID3D11DeviceContext Context { get; init; }
    public required IDXGIFactory2 Factory { get; init; }
    public required IDCompositionDevice Composition { get; init; }

    public static OverlayGraphics Create()
    {
        // BgraSupport is what DirectComposition needs.
        D3D11.D3D11CreateDevice(null, DriverType.Hardware, DeviceCreationFlags.BgraSupport,
            [FeatureLevel.Level_11_1, FeatureLevel.Level_11_0, FeatureLevel.Level_10_1, FeatureLevel.Level_10_0],
            out ID3D11Device? device, out ID3D11DeviceContext? context).CheckError();
        IDXGIFactory2? factory = null;
        try
        {
            using var dxgi = device!.QueryInterface<IDXGIDevice>();
            using var adapter = dxgi.GetAdapter();
            factory = adapter.GetParent<IDXGIFactory2>();
            return new OverlayGraphics
            {
                Device = device,
                Context = context!,
                Factory = factory,
                Composition = DComp.DCompositionCreateDevice<IDCompositionDevice>(dxgi),
            };
        }
        catch
        {
            factory?.Dispose();
            context?.Dispose();
            device?.Dispose();
            throw;
        }
    }

    /// <summary>False when the device was lost, for example after a driver update.</summary>
    public bool IsHealthy() => Device.DeviceRemovedReason.Success && Composition.CheckDeviceState(out var valid).Success && valid;

    public void Dispose()
    {
        Composition.Dispose();
        Factory.Dispose();
        Context.Dispose();
        Device.Dispose();
    }
}
