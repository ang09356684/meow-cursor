using System.Numerics;
using System.Runtime.InteropServices;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;

namespace MeowCursor.Drawing;

/// <summary>Draws the cat with the shader in Cat.hlsl. Port of Renderer.swift.</summary>
internal sealed class CatRenderer : IDisposable
{
    public const Format Pixels = Format.B8G8R8A8_UNorm;

    private readonly GraphicsDevice graphics;
    private readonly CoatTextures coats;
    private readonly ID3D11VertexShader vertex;
    private readonly ID3D11PixelShader pixel;
    private readonly ID3D11Buffer uniforms;
    private readonly ID3D11SamplerState sampler;

    public CatRenderer(GraphicsDevice graphics)
    {
        this.graphics = graphics;
        coats = new CoatTextures(graphics);
        vertex = graphics.Device.CreateVertexShader(Code("Cat.vertex.cso"));
        pixel = graphics.Device.CreatePixelShader(Code("Cat.pixel.cso"));
        uniforms = graphics.Device.CreateBuffer(new BufferDescription(Rig.UniformCount * 16, BindFlags.ConstantBuffer));
        sampler = graphics.Device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Wrap));
    }

    /// <summary>Draws into the middle square of a picture and leaves the rest transparent.</summary>
    /// <param name="target">Cleared first.</param>
    /// <param name="side">The side of the target in pixels.</param>
    /// <param name="canvas">The side of the square the cat can reach; <see cref="Rig"/> was built for the whole target.</param>
    /// <param name="rig">The pose.</param>
    /// <param name="coat">The coat.</param>
    public void Draw(ID3D11RenderTargetView target, int side, int canvas, Rig rig, Coat coat)
    {
        var margin = (side - canvas) / 2f;
        Draw(target, new Viewport(margin, margin, canvas, canvas), rig, coat);
    }

    /// <param name="target">Cleared first.</param>
    /// <param name="area">The part of the target the cat can reach.</param>
    /// <param name="rig">The pose, built for the whole target.</param>
    /// <param name="coat">The coat.</param>
    public void Draw(ID3D11RenderTargetView target, Viewport area, Rig rig, Coat coat)
    {
        var coatView = coats.For(coat);
        var context = graphics.Context;
        context.ClearRenderTargetView(target, new Color4(0, 0, 0, 0));
        context.UpdateSubresource(MemoryMarshal.AsBytes(rig.Uniforms), uniforms);
        context.RSSetViewport(area);
        context.OMSetRenderTargets(target);
        context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        context.VSSetShader(vertex);
        context.PSSetShader(pixel);
        context.PSSetConstantBuffer(0, uniforms);
        context.PSSetShaderResource(0, coatView);
        context.PSSetSampler(0, sampler);
        context.Draw(3, 0);
        // The same picture is used by Direct2D or shown right after this.
        context.OMSetRenderTargets((ID3D11RenderTargetView?)null!);
        context.PSUnsetShaderResource(0);
    }

    public void Dispose()
    {
        sampler.Dispose();
        uniforms.Dispose();
        pixel.Dispose();
        vertex.Dispose();
        coats.Dispose();
    }

    private static byte[] Code(string name)
    {
        using var stream = typeof(CatRenderer).Assembly.GetManifestResourceStream(name)
            ?? throw new InvalidOperationException($"{name} is missing from the program.");
        var code = new byte[stream.Length];
        stream.ReadExactly(code);
        return code;
    }
}
