using MeowCursor.Core.Coats;

namespace MeowCursor.Core.Panel;

/// <summary>What the large cat shows while it is painted.</summary>
public enum PaintLook { Whole, Head, Body }

/// <summary>The brush in the hand of the user.</summary>
/// <param name="Color">One of <see cref="CoatBrush.Colors"/>.</param>
/// <param name="Size">The radius in units.</param>
/// <param name="Look">How close the cat is.</param>
public sealed record PaintBrush(string Color, float Size = CoatBrush.Usual, PaintLook Look = PaintLook.Whole)
{
    /// <summary>The size from 0 to 1. The fine end needs more care, so the slider follows the ratio.</summary>
    public double Knob => Math.Log(Size / CoatBrush.Finest) / Math.Log(CoatBrush.Widest / CoatBrush.Finest);

    public PaintBrush WithKnob(double knob) =>
        this with { Size = CoatBrush.Finest * MathF.Pow(CoatBrush.Widest / CoatBrush.Finest, (float)Math.Clamp(knob, 0, 1)) };
}

/// <summary>Which eye gets a new colour. Left and right are the ones of the cat.</summary>
public enum EyeSide { Both, Left, Right }

public static class EyeSides
{
    /// <summary>The name <see cref="Settings.UserSettings.Paint"/> uses.</summary>
    public static string SwatchId(this EyeSide side) => side switch { EyeSide.Left => "eyeL", EyeSide.Right => "eyeR", _ => "eye" };

    /// <summary>A cat with two colours starts with one eye, or the first click would make both the same.</summary>
    public static EyeSide StartFor(Coat cat) => cat.EyeR is null ? EyeSide.Both : EyeSide.Left;
}
