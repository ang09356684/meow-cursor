using System.Numerics;
using MeowCursor.Core.Coats;
using MeowCursor.Core.Motion;
using Vortice.Direct2D1;
using Vortice.Direct3D11;
using Vortice.DXGI;
using Vortice.Mathematics;
using FillMode = Vortice.Direct2D1.FillMode;
using RawRect = Vortice.RawRect;
using RawRectF = Vortice.RawRectF;

namespace MeowCursor.Drawing;

/// <summary>
/// Draws each coat once, as one picture for each body part, and keeps the last few. Port of Coat.paint and of the cache in
/// Renderer.swift.
/// </summary>
internal sealed class CoatTextures(GraphicsDevice graphics) : IDisposable
{
    /// <summary>One coat takes about 50 MB on the graphics card in full size, and a quarter of that for every step down.</summary>
    private const int Kept = 4, MipLevels = 7, Spare = 1;
    private const Format Pixels = Format.R8G8B8A8_UNorm;

    private readonly List<(string Id, CoatLook Look, int Step, ID3D11Texture2D Texture, ID3D11ShaderResourceView View)> known = [];
    private Coat? last;
    private int lastStep;

    /// <summary>The largest texture a picture looks at: 0 is the full size, every step is half as wide. The same rule as "lod" in the shader.</summary>
    /// <param name="unitsPerPixel">How much of the cat one pixel covers.</param>
    public static int StepFor(float unitsPerPixel) => (int)Math.Clamp(MathF.Floor(MathF.Log2(unitsPerPixel * 800) - 0.6f), 0, MipLevels - 1);

    /// <summary>Only the parts whose look changed are drawn again. Eyes, nose and inner ears go straight to the shader.</summary>
    /// <param name="coat">The coat.</param>
    /// <param name="step">See <see cref="StepFor"/>. A new one is a step larger than that, so the cat can grow to twice its size, or go to
    /// a monitor with twice the scale, without a pause for drawing the coat again. Far too large ones are thrown away.</param>
    /// <param name="keepsLarger">Larger ones stay: the next picture will need them again.</param>
    public ID3D11ShaderResourceView For(Coat coat, int step = 0, bool keepsLarger = false)
    {
        // The cat on the desktop asks with the same coat for every picture.
        if (ReferenceEquals(coat, last) && step == lastStep && known.Count > 0) return known[^1].View;
        var look = CoatLook.Of(coat);
        var i = known.FindIndex(k => k.Id == coat.Id);
        if (i >= 0 && known[i].Step <= step && (keepsLarger || known[i].Step >= step - 1 - Spare))
        {
            var hit = known[i];
            Paint(coat, look.PartsSince(hit.Look), hit.Texture, hit.Step);
            known.RemoveAt(i);
            known.Add(hit with { Look = look });
            (last, lastStep) = (coat, step);
            return hit.View;
        }
        if (i >= 0) Drop(i);
        while (known.Count >= Kept) Drop(0);
        var size = Math.Max(0, step - Spare);
        var texture = Create(size);
        var view = graphics.Device.CreateShaderResourceView(texture);
        known.Add((coat.Id, look, size, texture, view));
        Paint(coat, Enumerable.Range(0, Coat.Parts.Count).ToList(), texture, size);
        (last, lastStep) = (coat, step);
        return view;
    }

    public void Dispose()
    {
        while (known.Count > 0) Drop(0);
    }

    private void Drop(int i)
    {
        last = null;
        known[i].View.Dispose();
        known[i].Texture.Dispose();
        known.RemoveAt(i);
    }

    private ID3D11Texture2D Create(int step) => graphics.Device.CreateTexture2D(new Texture2DDescription
    {
        Width = (uint)(CoatOutline.TextureSize >> step),
        Height = (uint)(CoatOutline.TextureSize >> step),
        ArraySize = (uint)Coat.Parts.Count,
        MipLevels = (uint)(MipLevels - step),
        Format = Pixels,
        SampleDescription = new SampleDescription(1, 0),
        BindFlags = BindFlags.ShaderResource,
    });

    private void Paint(Coat coat, IReadOnlyList<int> parts, ID3D11Texture2D all, int step)
    {
        if (parts.Count == 0) return;
        // Direct2D cannot draw into one layer of a stack, nor into a texture with smaller sizes. So every part is drawn on a page
        // of its own, made smaller in a second place, and only the sizes that are looked at are kept.
        using var page = CreatePage(1);
        using var sizes = CreatePage(MipLevels);
        using var view = graphics.Device.CreateShaderResourceView(sizes);
        using var target = graphics.OpenForDrawing(page, Pixels);
        using var painter = new CoatPainter(graphics);
        foreach (var part in parts)
        {
            painter.Paint(coat, part, target);
            graphics.Context.CopySubresourceRegion(sizes, 0, 0, 0, 0, page, 0);
            graphics.Context.GenerateMips(view);
            for (var level = step; level < MipLevels; level++)
                graphics.Context.CopySubresourceRegion(all, (uint)(part * (MipLevels - step) + level - step), 0, 0, 0, sizes, (uint)level);
        }
    }

    private ID3D11Texture2D CreatePage(int levels) => graphics.Device.CreateTexture2D(new Texture2DDescription
    {
        Width = CoatOutline.TextureSize,
        Height = CoatOutline.TextureSize,
        ArraySize = 1,
        MipLevels = (uint)levels,
        Format = Pixels,
        SampleDescription = new SampleDescription(1, 0),
        BindFlags = BindFlags.RenderTarget | BindFlags.ShaderResource,
        MiscFlags = levels > 1 ? ResourceOptionFlags.GenerateMips : ResourceOptionFlags.None,
    });
}

/// <summary>Draws the patches and stripes of one body part, later ones on top.</summary>
internal sealed class CoatPainter : IDisposable
{
    private const int Size = CoatOutline.TextureSize, Columns = 4;

    /// <summary>The coordinates of a coat go up, the ones of Direct2D go down.</summary>
    private static readonly Matrix3x2 Upright = Matrix3x2.CreateScale(1, -1) * Matrix3x2.CreateTranslation(0, Size);

    private readonly GraphicsDevice graphics;
    private readonly ID2D1StrokeStyle round;
    private ID2D1Bitmap1? strip;

    public CoatPainter(GraphicsDevice graphics)
    {
        this.graphics = graphics;
        round = graphics.Flat.CreateStrokeStyle(new StrokeStyleProperties { StartCap = CapStyle.Round, EndCap = CapStyle.Round, LineJoin = LineJoin.Round, MiterLimit = 10 });
    }

    /// <summary>The traced patches first, then the round ends get the colours next to them, and what was painted with the brush comes last.</summary>
    public void Paint(Coat coat, int part, ID2D1Bitmap1 target)
    {
        var shapes = coat.Shapes.Where(s => s.Part == Coat.Parts[part] && !coat.IsHidden(s.Group)).ToList();
        // One painted shape ends the traced ones, as on the Mac.
        var traced = shapes.FindIndex(s => s.Brush == true) is >= 0 and var first ? first : shapes.Count;
        var mains = new List<IReadOnlyList<D2>>();
        Draw(target, canvas =>
        {
            canvas.Clear(Colour(coat, "base", 1));
            PaintShapes(coat, part, shapes.Take(traced), canvas, mains);
        });
        foreach (var margin in Coat.Margins(part)) Spread(target, part, margin);
        if (traced < shapes.Count) Draw(target, canvas => PaintShapes(coat, part, shapes.Skip(traced), canvas, mains));
    }

    public void Dispose()
    {
        strip?.Dispose();
        round.Dispose();
    }

    private void Draw(ID2D1Bitmap1 target, Action<ID2D1DeviceContext> draw)
    {
        var canvas = graphics.Canvas;
        canvas.Target = target;
        canvas.BeginDraw();
        try
        {
            canvas.Transform = Upright;
            draw(canvas);
        }
        finally
        {
            canvas.Transform = Matrix3x2.Identity;
            var result = canvas.EndDraw();
            canvas.Target = null;
            result.CheckError();
        }
    }

    /// <summary>Traced patches are drawn as large as ever and then squeezed, so shape and ragged edge stay exactly the same.</summary>
    private static Matrix3x2 Squeeze(int part)
    {
        CoatRange narrow = Coat.Range(part), wide = Coat.Canvas(part);
        var width = wide.ToA - wide.FromA;
        return Matrix3x2.CreateScale((narrow.ToA - narrow.FromA) / width, 1) * Matrix3x2.CreateTranslation((narrow.FromA - wide.FromA) / width * Size, 0);
    }

    /// <summary>Fills a margin with one line of the picture. The line is the average of a few columns, as if it had been looked up in the texture.</summary>
    private void Spread(ID2D1Bitmap1 target, int part, CoatMargin margin)
    {
        var wide = Coat.Canvas(part);
        int At(float a) => (int)MathF.Round((a - wide.FromA) * Size / (wide.ToA - wide.FromA), MidpointRounding.AwayFromZero);
        int line = At(margin.Line) - Columns / 2, from = Math.Max(0, At(margin.From)), to = Math.Min(Size, At(margin.To));
        strip ??= graphics.Canvas.CreateBitmap(new SizeI(Columns, Size), 0, 0, new BitmapProperties1(target.PixelFormat, 96, 96, BitmapOptions.None));
        strip.CopyFromBitmap(new System.Drawing.Point(0, 0), target, new RawRect(line, 0, line + Columns, Size));
        Draw(target, canvas =>
        {
            canvas.Transform = Matrix3x2.Identity;
            // All of the first, half of the second, a third of the third, ...: in the end every column counts the same.
            for (var i = 0; i < Columns; i++)
                canvas.DrawBitmap(strip, new RawRectF(from, 0, to, Size), 1f / (i + 1), Vortice.Direct2D1.InterpolationMode.NearestNeighbor, new RawRectF(i, 0, i + 1, Size), null);
        });
    }

    /// <param name="coat">For its colours.</param>
    /// <param name="part">The body part.</param>
    /// <param name="shapes">In the order they lie on top of each other.</param>
    /// <param name="canvas">Where to draw.</param>
    /// <param name="mains">The patches in the main colour so far; stripes that are clipped stay inside them.</param>
    private void PaintShapes(Coat coat, int part, IEnumerable<CoatShape> shapes, ID2D1DeviceContext canvas, List<IReadOnlyList<D2>> mains)
    {
        var squeeze = Squeeze(part);
        foreach (var shape in shapes)
        {
            var painted = shape.Brush == true;
            canvas.Transform = painted ? Upright : squeeze * Upright;
            using var brush = canvas.CreateSolidColorBrush(Colour(coat, shape.Color, shape.Alpha ?? 1));
            using var clip = shape.Clip == true ? Outline(mains, closed: true) : null;
            if (clip is not null) PushClip(canvas, clip);
            if (CoatOutline.Patch(shape, part) is { Count: > 0 } patch)
            {
                using var path = Outline([patch], closed: true);
                canvas.FillGeometry(path, brush);
                if (shape.Color == "main" && !painted) mains.Add(patch);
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

    /// <summary>A stroke that is still being painted can have a colour the cat only gets when it is done.</summary>
    private static Color4 Colour(Coat coat, string name, float alpha)
    {
        var c = Coat.Rgb(coat.Colors.GetValueOrDefault(name) ?? CoatBrush.Spare.GetValueOrDefault(name, Coat.UnknownColor));
        return new Color4(c.X, c.Y, c.Z, alpha);
    }
}
