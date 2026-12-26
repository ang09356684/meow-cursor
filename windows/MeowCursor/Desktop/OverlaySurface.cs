using MeowCursor.Drawing;
using Vortice.Direct2D1;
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
    private Buffers? buffers;

    /// <summary>The swap chain and the two ways to draw into it. All of them depend on the size.</summary>
    private sealed record Buffers(int Side, IDXGISwapChain1 Chain, ID3D11Texture2D Texture, ID3D11RenderTargetView Target, ID2D1Bitmap1 Flat) : IDisposable
    {
        public void Dispose()
        {
            Flat.Dispose();
            Target.Dispose();
            Texture.Dispose();
            Chain.Dispose();
        }
    }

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

    /// <summary>Draws one picture and shows it.</summary>
    public void Draw(int side, Action<ID3D11Texture2D, ID3D11RenderTargetView, ID2D1Bitmap1> draw)
    {
        if (buffers?.Side != side) Resize(side);
        draw(buffers!.Texture, buffers.Target, buffers.Flat);
        buffers.Chain.Present(0, PresentFlags.None).CheckError();
    }

    public void Dispose()
    {
        buffers?.Dispose();
        visual.Dispose();
        target.Dispose();
    }

    private void Resize(int side)
    {
        buffers?.Dispose();
        buffers = null;
        var drawing = graphics.Drawing;
        var chain = graphics.Factory.CreateSwapChainForComposition(drawing.Device, new SwapChainDescription1
        {
            Width = (uint)side,
            Height = (uint)side,
            Format = CatRenderer.Pixels,
            BufferCount = 2,
            BufferUsage = Usage.RenderTargetOutput,
            SampleDescription = new SampleDescription(1, 0),
            Scaling = Scaling.Stretch,
            SwapEffect = SwapEffect.FlipSequential,
            AlphaMode = AlphaMode.Premultiplied,
        });
        // Buffer 0 is always the one to draw into next, so this can be kept.
        var texture = chain.GetBuffer<ID3D11Texture2D>(0);
        buffers = new Buffers(side, chain, texture, drawing.Device.CreateRenderTargetView(texture), drawing.OpenForDrawing(texture, CatRenderer.Pixels));
        visual.SetContent(chain).CheckError();
        graphics.Composition.Commit().CheckError();
    }
}
