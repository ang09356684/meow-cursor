using System.Numerics;
using MeowCursor.Core.Coats;

namespace MeowCursor.Core.Panel;

/// <summary>A colour as hue, saturation and brightness, each 0 to 1.</summary>
public readonly record struct Hsb(double H, double S, double B)
{
    public static Hsb FromHex(string hex)
    {
        var c = Coat.Rgb(hex);
        double r = c.X, g = c.Y, u = c.Z, top = Math.Max(r, Math.Max(g, u)), d = top - Math.Min(r, Math.Min(g, u));
        var s = top > 0 ? d / top : 0;
        if (d <= 0) return new Hsb(0, s, top);
        var k = top == r ? (g - u) / d : top == g ? (u - r) / d + 2 : (r - g) / d + 4;
        return new Hsb((k < 0 ? k + 6 : k) / 6, s, top);
    }

    public Vector3 Rgb
    {
        get
        {
            var (h, s, b) = this;
            float Channel(double n)
            {
                var k = (n + h * 6) % 6;
                return (float)(b - b * s * Math.Max(0, Math.Min(k, Math.Min(4 - k, 1))));
            }
            return new Vector3(Channel(5), Channel(3), Channel(1));
        }
    }

    public string Hex
    {
        get
        {
            var c = Rgb;
            static int Byte(float x) => (int)Math.Round(x * 255.0, MidpointRounding.AwayFromZero);
            return $"#{Byte(c.X):X2}{Byte(c.Y):X2}{Byte(c.Z):X2}";
        }
    }
}

/// <summary>Common colours of cats. The names are the part after "color." in the translations.</summary>
public static class CatPalette
{
    public readonly record struct Tone(string Name, string Hex);

    private static readonly Tone[] Fur =
    [
        new("snow", "#FBF8F4"), new("cream", "#F1E2CB"), new("silver", "#BFC1C5"), new("bluegray", "#8A919C"), new("charcoal", "#55575F"), new("black", "#29262B"),
        new("apricot", "#EDBE88"), new("orange", "#DE9A56"), new("rust", "#B4682B"), new("sand", "#A98D6C"), new("chocolate", "#54423A"),
    ];
    private static readonly Tone[] Eye =
    [
        new("amber", "#C48E3E"), new("gold", "#E2B53C"), new("copper", "#A8622C"), new("hazel", "#9C7A45"), new("chartreuse", "#B9B04A"), new("grass", "#8FB26A"),
        new("emerald", "#4F9B78"), new("teal", "#5AA6A6"), new("sky", "#6FA6D2"), new("sapphire", "#4C78B8"), new("slate", "#8FA3B5"),
    ];
    private static readonly Tone[] Skin =
    [
        new("palepink", "#F2C4BE"), new("pink", "#E99A9C"), new("coral", "#E58C88"), new("peach", "#DDA79C"), new("brick", "#C0695E"), new("rosebrown", "#A67E78"),
        new("mauve", "#8C7078"), new("coffee", "#6B5049"), new("darkbrown", "#4B3A36"), new("charcoal", "#4A464C"), new("black", "#2E2A2D"),
    ];
    private static readonly Tone[] Yarn =
    [
        new("hotpink", "#F08DB3"), new("red", "#E2574C"), new("orange", "#F2A65A"), new("yellow", "#F3C64B"), new("grass", "#7CC47F"), new("mint", "#7FC8A9"),
        new("sky", "#8CC8EE"), new("blue", "#5B8DD6"), new("purple", "#B79BE0"), new("beige", "#E9D9C0"), new("gray", "#9BA0A8"),
    ];

    /// <summary>Three metals, and the colours of yarn that are not nearly the same.</summary>
    private static readonly Tone[] Bell =
        [new("gold", CoatParts.BellGold), new("silver", "#CDD2DA"), new("copper", "#D08A5B"), .. Yarn.Where(t => t.Name is not ("yellow" or "beige" or "gray"))];

    /// <summary>The suggestions for one of the swatches of a cat.</summary>
    public static IReadOnlyList<Tone> For(string swatch) => swatch switch
    {
        "eye" => Eye,
        "nose" or "earInner" => Skin,
        "yarn" or "collar" => Yarn,
        "bell" => Bell,
        _ => Fur,
    };
}
