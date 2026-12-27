using System.Numerics;
using System.Runtime.InteropServices;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using Vortice.Direct3D;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using RawRect = Vortice.RawRect;

namespace MeowCursor.Drawing;

/// <summary>Draws the cat with the shader in Cat.hlsl. Port of Renderer.swift.</summary>
internal sealed class CatRenderer : IDisposable
{
    public const Format Pixels = Format.B8G8R8A8_UNorm;

    private readonly GraphicsDevice graphics;
    private readonly CoatTextures coats;
    private readonly bool keepsAllSizes;
    private readonly ID3D11VertexShader vertex;
    private readonly ID3D11PixelShader pixel;
    private readonly ID3D11Buffer uniforms, reaches;
    private readonly ID3D11RasterizerState cut;
    private readonly ID3D11SamplerState sampler;

    /// <param name="graphics">Where to draw.</param>
    /// <param name="keepsAllSizes">For the control panel, which draws the same cat small and large. Otherwise only the textures for
    /// the size of the last picture stay on the graphics card.</param>
    public CatRenderer(GraphicsDevice graphics, bool keepsAllSizes = false)
    {
        this.graphics = graphics;
        this.keepsAllSizes = keepsAllSizes;
        coats = new CoatTextures(graphics);
        vertex = graphics.Device.CreateVertexShader(Code("Cat.vertex.cso"));
        pixel = graphics.Device.CreatePixelShader(Code("Cat.pixel.cso"));
        uniforms = graphics.Device.CreateBuffer(new BufferDescription(Rig.UniformCount * 16, BindFlags.ConstantBuffer));
        reaches = graphics.Device.CreateBuffer(new BufferDescription(RigReach.ValueCount * 16, BindFlags.ConstantBuffer));
        cut = graphics.Device.CreateRasterizerState(new RasterizerDescription(CullMode.Back, Vortice.Direct3D11.FillMode.Solid) { ScissorEnable = true, DepthClipEnable = true });
        sampler = graphics.Device.CreateSamplerState(new SamplerDescription(Filter.MinMagMipLinear, TextureAddressMode.Wrap));
    }

    /// <summary>Draws into the middle square of a picture and leaves the rest transparent.</summary>
    /// <param name="target">Cleared first.</param>
    /// <param name="side">The side of the target in pixels.</param>
    /// <param name="canvas">The side of the square the cat can reach; <see cref="Rig"/> was built for the whole target.</param>
    /// <param name="rig">The pose.</param>
    /// <param name="coat">The coat.</param>
    /// <param name="inBetween">A single picture in another size than usual, which keeps the textures for the usual one.</param>
    public void Draw(ID3D11RenderTargetView target, int side, int canvas, Rig rig, Coat coat, bool inBetween = false)
    {
        var margin = (side - canvas) / 2f;
        Draw(target, new Viewport(margin, margin, canvas, canvas), rig, coat, inBetween);
    }

    /// <param name="target">Cleared first.</param>
    /// <param name="area">The part of the target the cat can reach.</param>
    /// <param name="rig">The pose, built for the whole target.</param>
    /// <param name="coat">The coat.</param>
    /// <param name="inBetween">See the other one.</param>
    public void Draw(ID3D11RenderTargetView target, Viewport area, Rig rig, Coat coat, bool inBetween = false)
    {
        var coatView = coats.For(coat, keepsAllSizes ? 0 : CoatTextures.StepFor(rig.Uniforms[0].Z), inBetween);
        var reach = RigReach.Of(rig);
        var context = graphics.Context;
        context.ClearRenderTargetView(target, new Color4(0, 0, 0, 0));
        context.UpdateSubresource(MemoryMarshal.AsBytes(rig.AllUniforms), uniforms);
        context.UpdateSubresource(MemoryMarshal.AsBytes(reach.Values), reaches);
        context.RSSetViewport(area);
        context.RSSetState(cut);
        context.RSSetScissorRect(PartOf(rig, reach));
        context.OMSetRenderTargets(target);
        context.IASetPrimitiveTopology(PrimitiveTopology.TriangleList);
        context.VSSetShader(vertex);
        context.PSSetShader(pixel);
        context.PSSetConstantBuffer(0, uniforms);
        context.PSSetConstantBuffer(1, reaches);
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
        cut.Dispose();
        reaches.Dispose();
        uniforms.Dispose();
        pixel.Dispose();
        vertex.Dispose();
        coats.Dispose();
    }

    /// <summary>The pixels that are not empty for sure. Everything else does not even get to the shader.</summary>
    private static RawRect PartOf(Rig rig, RigReach reach)
    {
        Vector4 view = rig.Uniforms[0], camera = rig.Uniforms[1];
        var middle = new Vector2(camera.Z, camera.W);
        Vector2 low = (reach.Low - middle) / view.Z, high = (reach.High - middle) / view.Z;
        return new RawRect(
            (int)Math.Clamp(MathF.Floor(view.X / 2 + low.X), 0, view.X), (int)Math.Clamp(MathF.Floor(view.Y / 2 - high.Y), 0, view.Y),
            (int)Math.Clamp(MathF.Ceiling(view.X / 2 + high.X), 0, view.X), (int)Math.Clamp(MathF.Ceiling(view.Y / 2 - low.Y), 0, view.Y));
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
