using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using FillMode = Vortice.Direct2D1.FillMode;
using RawRectF = Vortice.RawRectF;

namespace MeowCursor.Drawing;

/// <summary>
/// Draws each coat once, as one picture for each body part, and keeps the last few. Port of Coat.paint and of the cache in
/// Renderer.swift.
/// </summary>
internal sealed class CoatTextures(GraphicsDevice graphics) : IDisposable
{
    /// <summary>One coat takes about 50 MB on the graphics card.</summary>
    private const int Kept = 4, MipLevels = 7;
    private const Format Pixels = Format.R8G8B8A8_UNorm;

    private readonly List<(string Id, CoatLook Look, ID3D11Texture2D Texture, ID3D11ShaderResourceView View)> known = [];

    /// <summary>Drawn again only when a colour or a switch changed. Eyes, nose and inner ears go straight to the shader.</summary>
    public ID3D11ShaderResourceView For(Coat coat)
    {
        var look = CoatLook.Of(coat);
        var i = known.FindIndex(k => k.Id == coat.Id);
        if (i >= 0 && known[i].Look == look)
        {
            var hit = known[i];
            known.RemoveAt(i);
            known.Add(hit);
            return hit.View;
        }
        if (i >= 0) Drop(i);
        while (known.Count >= Kept) Drop(0);
        var texture = Paint(coat);
        var view = graphics.Device.CreateShaderResourceView(texture);
        known.Add((coat.Id, look, texture, view));
        return view;
    }

    public void Dispose()
    {
        while (known.Count > 0) Drop(0);
    }

    private void Drop(int i)
    {
        known[i].View.Dispose();
        known[i].Texture.Dispose();
        known.RemoveAt(i);
    }

    private ID3D11Texture2D Paint(Coat coat)
    {
        const int size = CoatOutline.TextureSize;
        var all = graphics.Device.CreateTexture2D(new Texture2DDescription
        {
            Width = size,
            Height = size,
            ArraySize = (uint)Coat.Parts.Count,
            MipLevels = MipLevels,
            Format = Pixels,
            SampleDescription = new SampleDescription(1, 0),
            BindFlags = BindFlags.ShaderResource | BindFlags.RenderTarget,
            MiscFlags = ResourceOptionFlags.GenerateMips,
        });
        // Direct2D cannot draw into one layer of a stack, so every part goes through a single picture.
        using var page = graphics.Device.CreateTexture2D(new Texture2DDescription
        {
            Width = size,
            Height = size,
            ArraySize = 1,
            MipLevels = 1,
            Format = Pixels,
            SampleDescription = new SampleDescription(1, 0),
            BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
        });
        using var target = graphics.OpenForDrawing(page, Pixels);
        using var painter = new CoatPainter(graphics);
        for (var part = 0; part < Coat.Parts.Count; part++)
        {
            painter.Paint(coat, part, target);
            graphics.Context.CopySubresourceRegion(all, (uint)(part * MipLevels), 0, 0, 0, page, 0);
        }
        using var view = graphics.Device.CreateShaderResourceView(all);
        graphics.Context.GenerateMips(view);
        return all;
    }
}

/// <summary>Draws the patches and stripes of one body part, later ones on top.</summary>
internal sealed class CoatPainter : IDisposable
{
    private readonly GraphicsDevice graphics;
    private readonly ID2D1StrokeStyle round;

    public CoatPainter(GraphicsDevice graphics)
    {
        this.graphics = graphics;
        round = graphics.Flat.CreateStrokeStyle(new StrokeStyleProperties { StartCap = CapStyle.Round, EndCap = CapStyle.Round, LineJoin = LineJoin.Round, MiterLimit = 10 });
    }

    public void Paint(Coat coat, int part, ID2D1Bitmap1 target)
    {
        const int size = CoatOutline.TextureSize;
        var canvas = graphics.Canvas;
        canvas.Target = target;
        canvas.BeginDraw();
        try
        {
            // The coordinates of a coat go up, the ones of Direct2D go down.
            canvas.Transform = Matrix3x2.CreateScale(1, -1) * Matrix3x2.CreateTranslation(0, size);
            canvas.Clear(Colour(coat, "base", 1));
            PaintShapes(coat, part, canvas);
        }
        finally
        {
            var result = canvas.EndDraw();
            canvas.Target = null;
            result.CheckError();
        }
    }

    public void Dispose() => round.Dispose();

    private void PaintShapes(Coat coat, int part, ID2D1DeviceContext canvas)
    {
        var mains = new List<IReadOnlyList<D2>>();
        foreach (var shape in coat.Shapes.Where(s => s.Part == Coat.Parts[part] && !coat.IsHidden(s.Group)))
        {
            using var brush = canvas.CreateSolidColorBrush(Colour(coat, shape.Color, shape.Alpha ?? 1));
            using var clip = shape.Clip == true ? Outline(mains, closed: true) : null;
            if (clip is not null) PushClip(canvas, clip);
            if (CoatOutline.Patch(shape, part) is { Count: > 0 } patch)
            {
                using var path = Outline([patch], closed: true);
                canvas.FillGeometry(path, brush);
                if (shape.Color == "main") mains.Add(patch);
            }
            else if (CoatOutline.Stripe(shape, part) is { Count: > 0 } stripe)
            {
                using var path = Outline([stripe], closed: false);
                canvas.DrawGeometry(path, brush, (float)CoatOutline.StripeWidth(shape), round);
            }
            if (clip is not null) canvas.PopLayer();
        }
    }

    private static void PushClip(ID2D1DeviceContext canvas, ID2D1Geometry clip) => canvas.PushLayer(new LayerParameters1
    {
        ContentBounds = new RawRectF(float.NegativeInfinity, float.NegativeInfinity, float.PositiveInfinity, float.PositiveInfinity),
        GeometricMask = clip,
        MaskAntialiasMode = AntialiasMode.PerPrimitive,
        MaskTransform = Matrix3x2.Identity,
        Opacity = 1,
    }, null!);

    private ID2D1PathGeometry Outline(IReadOnlyList<IReadOnlyList<D2>> lines, bool closed)
    {
        var path = graphics.Flat.CreatePathGeometry();
        using var sink = path.Open();
        sink.SetFillMode(FillMode.Winding);
        foreach (var line in lines)
        {
            sink.BeginFigure(ToVector(line[0]), closed ? FigureBegin.Filled : FigureBegin.Hollow);
            sink.AddLines(line.Skip(1).Select(ToVector).ToArray());
            sink.EndFigure(closed ? FigureEnd.Closed : FigureEnd.Open);
        }
        sink.Close();
        return path;
    }

    private static Vector2 ToVector(D2 p) => new((float)p.X, (float)p.Y);

    private static Color4 Colour(Coat coat, string name, float alpha)
    {
        var c = Coat.Rgb(coat.Colors.GetValueOrDefault(name, Coat.UnknownColor));
        return new Color4(c.X, c.Y, c.Z, alpha);
    }
}
