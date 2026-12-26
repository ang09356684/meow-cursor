using System.Numerics;
using MeowCursor.Core.Coats;

namespace MeowCursor.Core.Panel;

/// <summary>
/// The colours of the control panel, all of them made from the current cat. People can give a cat any colour, so every
/// text colour is pushed darker or lighter until it can be read. Port of PanelTheme.swift. Colours are 0 to 1.
/// </summary>
public sealed record PanelTheme
{
    private static readonly Vector3 Black = new(0.075f, 0.062f, 0.058f), Kraft = new(0.90f, 0.82f, 0.73f), White = Vector3.One, Pure = Vector3.Zero;

    /// <summary>The paper on the right, the text on it, and less important text.</summary>
    public Vector3 Page { get; }
    public Vector3 Ink { get; }
    public Vector3 Soft { get; }

    /// <summary>The knitted cloth on the left, in the colour of the yarn, and text on it.</summary>
    public Vector3 Knit { get; }
    public Vector3 OnKnit { get; }

    /// <summary>The band in the main colour of the cat, text on it, and the cat heads in it.</summary>
    public Vector3 Band { get; }
    public Vector3 OnBand { get; }
    public Vector3 Cream { get; }

    /// <summary>The important buttons.</summary>
    public Vector3 Solid { get; }
    public Vector3 OnSolid { get; }

    /// <summary>The yarn and its edge, which keeps it apart from the paper.</summary>
    public Vector3 Yarn { get; }
    public Vector3 YarnEdge { get; }
    public bool Dark { get; }

    public PanelTheme(Coat cat, bool dark)
    {
        Dark = dark;
        Vector3 light = Coat.Rgb(cat.Colors.GetValueOrDefault("base", "#FBF7F3")), main = Coat.Rgb(cat.Colors.GetValueOrDefault("main", "#333333"));
        Yarn = Coat.Rgb(cat.Yarn);
        var deep = Mix(main, Black, 0.78f);
        if (dark)
        {
            Page = Mix(Mix(Black, main, 0.10f), light, 0.035f);
            Ink = Push(Mix(light, Page, 0.05f), Page, 7);
            Soft = Push(Mix(light, Page, 0.34f), Page, 4.6f);
            Knit = Mix(Yarn, Black, 0.60f);
            OnKnit = Readable(Knit, light, Black);
            Band = Mix(main, Black, Luminance(main) > 0.1f ? 0.45f : 0.15f);
            OnBand = Readable(Band, light, Black);
        }
        else
        {
            // A very colourful base leaves only a hint on the paper, and a dark one still gives light paper.
            var vivid = Math.Min(1, Math.Max(0, Highest(light) - Lowest(light) - 0.2f) * 1.4f);
            var paper = Mix(light, new Vector3(0.98f, 0.97f, 0.95f), vivid * 0.88f);
            Page = Push(Mix(Mix(paper, Kraft, 0.30f), main, 0.015f), Pure, 12);
            Ink = Push(deep, Page, 7);
            Soft = Push(Mix(Ink, Page, 0.30f), Page, 4.6f);
            Knit = Yarn;
            OnKnit = Readable(Knit, deep, light);
            Band = main;
            OnBand = Readable(main, light, deep);
        }
        // For a cat in one colour the heads in the band have to be darker, or they cannot be seen.
        Cream = Contrast(light, Band) >= 1.25f ? light : Mix(Band, Luminance(Band) > 0.35f ? Black : White, 0.28f);
        // A black cat in dark mode gets light buttons.
        var enough = dark ? 3 : 1.8f;
        Solid = Contrast(main, Page) >= enough ? main : Contrast(light, Page) >= enough ? light : Ink;
        OnSolid = Readable(Solid, light, deep);
        YarnEdge = dark && Contrast(Yarn, Page) >= 3 ? Mix(Yarn, Black, 0.45f) : EdgeOf(Yarn, Page, dark ? White : deep);
    }

    /// <summary>The see-through shape behind a button on the cloth, and how opaque it is.</summary>
    public (Vector3 Colour, float Alpha) Patch(bool selected)
    {
        var c = Dark ? Page : Luminance(OnKnit) > 0.4f ? Pure : White;
        return Contrast(c, Knit) < 1.3f ? (OnKnit, selected ? 0.30f : 0.12f) : (c, selected ? 0.62f : 0.28f);
    }

    public static Vector3 Mix(Vector3 a, Vector3 b, float t) => a + (b - a) * t;

    public static float Luminance(Vector3 c)
    {
        static float Linear(float x) => x <= 0.04045f ? x / 12.92f : MathF.Pow((x + 0.055f) / 1.055f, 2.4f);
        return 0.2126f * Linear(c.X) + 0.7152f * Linear(c.Y) + 0.0722f * Linear(c.Z);
    }

    /// <summary>1 is no difference, 21 is black on white. The rule of WCAG.</summary>
    public static float Contrast(Vector3 a, Vector3 b)
    {
        float x = Luminance(a) + 0.05f, y = Luminance(b) + 0.05f;
        return Math.Max(x, y) / Math.Min(x, y);
    }

    /// <summary>The better of two colours for text, pushed further when it is still not clear enough.</summary>
    public static Vector3 Readable(Vector3 background, Vector3 a, Vector3 b) => Push(Contrast(a, background) >= Contrast(b, background) ? a : b, background, 4.6f);

    private static Vector3 EdgeOf(Vector3 yarn, Vector3 page, Vector3 toward)
    {
        var edge = yarn;
        for (var k = 0.05f; Contrast(edge, page) < 3 && k <= 1.001f; k += 0.05f) edge = Mix(yarn, toward, k);
        return edge;
    }

    private static Vector3 Push(Vector3 c, Vector3 background, float goal)
    {
        // Away from the background, unless even the end of that way is not enough.
        var (near, other) = Luminance(c) > Luminance(background) ? (White, Pure) : (Pure, White);
        var end = Contrast(near, background) >= Math.Min(goal, Contrast(other, background)) ? near : other;
        var result = c;
        for (var k = 0.05f; Contrast(result, background) < goal && k <= 1.001f; k += 0.05f) result = Mix(c, end, k);
        return result;
    }

    private static float Highest(Vector3 c) => Math.Max(c.X, Math.Max(c.Y, c.Z));
    private static float Lowest(Vector3 c) => Math.Min(c.X, Math.Min(c.Y, c.Z));
}
