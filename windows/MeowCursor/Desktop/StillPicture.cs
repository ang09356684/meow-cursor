using MeowCursor.Drawing;
using Vortice.Direct3D11;
using Vortice.DXGI;

namespace MeowCursor.Desktop;

/// <summary>The last picture of the cat without its effects, on the graphics card.</summary>
internal sealed class StillPicture(GraphicsDevice graphics) : IDisposable
{
    private int size;
    private ID3D11Texture2D? texture;
    private ID3D11RenderTargetView? target;

    /// <summary>Where to draw a new picture. Another size starts with an empty one.</summary>
    public ID3D11RenderTargetView For(int side)
    {
        if (target is not null && size == side) return target;
        Dispose();
        texture = graphics.Device.CreateTexture2D(new Texture2DDescription
        {
            Width = (uint)side,
            Height = (uint)side,
            ArraySize = 1,
            MipLevels = 1,
            Format = CatRenderer.Pixels,
            SampleDescription = new SampleDescription(1, 0),
            BindFlags = BindFlags.RenderTarget,
        });
        size = side;
        return target = graphics.Device.CreateRenderTargetView(texture);
    }

    /// <param name="other">Has the same size.</param>
    public void CopyTo(ID3D11Texture2D other) =>
        graphics.Context.CopyResource(other, texture ?? throw new InvalidOperationException("Nothing was drawn yet."));

    public void Dispose()
    {
        target?.Dispose();
        texture?.Dispose();
        (target, texture) = (null, null);
    }
}
