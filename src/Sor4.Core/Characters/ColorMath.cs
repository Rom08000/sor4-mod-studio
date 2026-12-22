using System.Globalization;

namespace Sor4.Core.Characters;

/// <summary>Couleur en teinte (0-360), saturation et luminosité (0-1), comme le sélecteur de couleur de l'appli.</summary>
public readonly record struct Hsv(double H, double S, double V);

/// <summary>Une couleur assortie proposée par la palette (nom affiché + couleur).</summary>
public sealed record Harmony(string Label, Hsv Color);

/// <summary>Calculs de la palette de couleurs : conversions, code Hex, couleurs assorties.</summary>
public static class ColorMath
{
    public static Hsv FromRgb(byte r8, byte g8, byte b8)
    {
        double r = r8 / 255.0, g = g8 / 255.0, b = b8 / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        double h = d == 0 ? 0 : max == r ? 60 * (((g - b) / d % 6 + 6) % 6) : max == g ? 60 * ((b - r) / d + 2) : 60 * ((r - g) / d + 4);
        return new Hsv(h, max == 0 ? 0 : d / max, max);
    }

    public static (byte R, byte G, byte B) ToRgb(Hsv c)
    {
        double h = ((c.H % 360) + 360) % 360, s = Math.Clamp(c.S, 0, 1), v = Math.Clamp(c.V, 0, 1);
        double ch = v * s, x = ch * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - ch;
        var (r, g, b) = h switch { < 60 => (ch, x, 0.0), < 120 => (x, ch, 0.0), < 180 => (0.0, ch, x), < 240 => (0.0, x, ch), < 300 => (x, 0.0, ch), _ => (ch, 0.0, x) };
        return ((byte)Math.Round((r + m) * 255), (byte)Math.Round((g + m) * 255), (byte)Math.Round((b + m) * 255));
    }

    public static string ToHex(Hsv c) { var (r, g, b) = ToRgb(c); return $"#{r:X2}{g:X2}{b:X2}"; }

    /// <summary>Lit « #9656D6 », « 9656d6 » ou « #96D » ; null si le code n'est pas valable.</summary>
    public static Hsv? ParseHex(string? text)
    {
        var t = (text ?? "").Trim().TrimStart('#');
        if (t.Length == 3) t = string.Concat(t.Select(ch => new string(ch, 2)));
        if (t.Length != 6 || !int.TryParse(t, NumberStyles.HexNumber, CultureInfo.InvariantCulture, out int v)) return null;
        return FromRgb((byte)(v >> 16), (byte)(v >> 8 & 0xFF), (byte)(v & 0xFF));
    }

    private static Hsv Turn(Hsv c, double deg) => c with { H = ((c.H + deg) % 360 + 360) % 360 };

    /// <summary>Couleurs assorties à une couleur : analogues, complémentaire, complémentaires divisées, triadiques.</summary>
    public static IReadOnlyList<(string Group, IReadOnlyList<Hsv> Colors)> Harmonies(Hsv c) => new (string, IReadOnlyList<Hsv>)[]
    {
        ("Analogues", new[] { Turn(c, -30), c, Turn(c, 30) }),
        ("Complémentaire", new[] { c, Turn(c, 180) }),
        ("Complémentaires divisées", new[] { c, Turn(c, 150), Turn(c, 210) }),
        ("Triadiques", new[] { c, Turn(c, 120), Turn(c, 240) }),
    };

    /// <summary>Couleur au hasard, assez vive pour une tenue.</summary>
    public static Hsv Random(Random rng) => new(rng.NextDouble() * 360, 0.55 + rng.NextDouble() * 0.4, 0.55 + rng.NextDouble() * 0.4);
}
