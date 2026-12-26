using Vortice.Direct3D11;
using Vortice.DirectComposition;
using Vortice.DXGI;

namespace MeowCursor.Desktop;

/// <summary>What is drawn inside one overlay window: a composition visual with a transparent swap chain.</summary>
internal sealed class OverlaySurface : IDisposable
{
    private readonly OverlayGraphics graphics;
    private readonly IDCompositionTarget target;
    private readonly IDCompositionVisual visual;
    private IDXGISwapChain1? chain;
    private int side;

    public OverlaySurface(OverlayGraphics graphics, nint window)
    {
        this.graphics = graphics;
        graphics.Composition.CreateTargetForHwnd(window, true, out target).CheckError();
        try
        {
            graphics.Composition.CreateVisual(out visual).CheckError();
            target.SetRoot(visual).CheckError();
        }
        catch
        {
            // A window takes only one target, so a forgotten one would make every later try fail.
            visual?.Dispose();
            target.Dispose();
            throw;
        }
    }

    public void Show(Sprite sprite)
    {
        if (chain is null || side != sprite.Side) Resize(sprite.Side);
        using (var buffer = chain!.GetBuffer<ID3D11Texture2D>(0))
            graphics.Context.UpdateSubresource(sprite.Pixels, buffer, 0, (uint)sprite.Stride, 0);
        chain.Present(0, PresentFlags.None).CheckError();
    }

    public void Dispose()
    {
        chain?.Dispose();
        visual.Dispose();
        target.Dispose();
    }

    private void Resize(int newSide)
    {
        chain?.Dispose();
        chain = graphics.Factory.CreateSwapChainForComposition(graphics.Device, new SwapChainDescription1
        {
            Width = (uint)newSide,
            Height = (uint)newSide,
            Format = Format.B8G8R8A8_UNorm,
            BufferCount = 2,
            BufferUsage = Usage.RenderTargetOutput,
            SampleDescription = new SampleDescription(1, 0),
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipSequential,
            AlphaMode = AlphaMode.Premultiplied,
        });
        side = newSide;
        visual.SetContent(chain).CheckError();
        graphics.Composition.Commit().CheckError();
    }
}
