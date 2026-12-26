using Vortice.Direct3D11;
using Vortice.DXGI;

namespace MeowCursor.Drawing;

/// <summary>A picture that can be drawn into and copied back to memory: for the control panel, icons and tests.</summary>
internal sealed class Picture : IDisposable
{
    private readonly GraphicsDevice graphics;
    private readonly ID3D11Texture2D readable;

    public Picture(GraphicsDevice graphics, int width, int height, Format format = CatRenderer.Pixels)
    {
        this.graphics = graphics;
        (Width, Height, Format) = (width, height, format);
        var description = new Texture2DDescription
        {
            Width = (uint)width,
            Height = (uint)height,
            ArraySize = 1,
            MipLevels = 1,
            Format = format,
            SampleDescription = new SampleDescription(1, 0),
            BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
        };
        Texture = graphics.Device.CreateTexture2D(description);
        Target = graphics.Device.CreateRenderTargetView(Texture);
        description.BindFlags = BindFlags.None;
        description.Usage = ResourceUsage.Staging;
        description.CPUAccessFlags = CpuAccessFlags.Read;
        readable = graphics.Device.CreateTexture2D(description);
    }

    public int Width { get; }
    public int Height { get; }
    public Format Format { get; }
    public ID3D11Texture2D Texture { get; }
    public ID3D11RenderTargetView Target { get; }

    /// <summary>Copies all rows, without gaps, into a buffer of width * height * 4 bytes.</summary>
    public unsafe void Read(Span<byte> pixels)
    {
        graphics.Context.CopyResource(readable, Texture);
        var map = graphics.Context.Map(readable, 0, MapMode.Read);
        try
        {
            var row = Width * 4;
            for (var y = 0; y < Height; y++)
                new ReadOnlySpan<byte>((byte*)map.DataPointer + y * map.RowPitch, row).CopyTo(pixels[(y * row)..]);
        }
        finally
        {
            graphics.Context.Unmap(readable, 0);
        }
    }

    public byte[] Read()
    {
        var pixels = new byte[Width * Height * 4];
        Read(pixels);
        return pixels;
    }

    public void Dispose()
    {
        readable.Dispose();
        Target.Dispose();
        Texture.Dispose();
    }
}
