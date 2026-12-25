using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Textures;

namespace Sor4.Core.Ai;

/// <summary>
/// Temps estimé pour créer l'image d'une carte avec l'IA locale, d'après des mesures faites sur une RTX 3060 12 Go
/// (images de 2 048 x 880) : tronçon FLUX.3 ≈ 58 s, 9B ≈ 38 s, 4B ≈ 20 s ; raccord 9B ≈ 30 s ; chargement d'un modèle ≈ 25 s ;
/// morceau de qualité haute (1 024 x 1 024) 9B ≈ 20 s, 4B ≈ 9 s. Ce n'est qu'un ordre de grandeur.
/// </summary>
public static class MapTime
{
    public const double Load = 25;

    /// <summary>(tronçon, raccord, morceau de qualité haute) en secondes pour le modèle qui dessine.</summary>
    static (double Section, double Seam, double Tile) Speeds(ImageModelPreset p) =>
        p == ImageModelPreset.Best ? (58, 30, 20) : p == ImageModelPreset.Pretty ? (38, 30, 20) : (20, 15, 9);

    /// <summary>
    /// Secondes pour une carte de <paramref name="width"/> px (1 400 de haut). Null si le modèle n'est pas un modèle local connu
    /// (OpenAI, autre modèle) : pas d'estimation fiable.
    /// </summary>
    public static double? Seconds(ImageModelPreset? chosen, int width, bool arena, bool high, int wanted = 0, int w = 2048, int h = 880)
    {
        if (chosen == null) return null;
        var sp = Speeds(chosen);
        // FLUX.3 ne repeint pas une zone : raccords et qualité haute par le 9B (vitesses du 9B), avec un chargement aller-retour.
        var fix = chosen.Inpaint ? sp : Speeds(ImageModelPreset.Pretty);
        int n = arena ? 1 : SectionMap.Plan(width, wanted, w, h, NewMapBuilder.MinWidthPx, NewMapBuilder.MaxWidthPx).Sections;
        int seams = Math.Max(0, n - 1);
        double t = n * sp.Section + seams * fix.Seam;
        if (high) t += ImageScale.Tiles(Math.Max(width, arena ? width : n * SectionMap.SectionWidth(w, h)), MapImage.StandardHeight).Count * fix.Tile;
        if (!chosen.Inpaint && (seams > 0 || high)) t += 2 * Load;
        return t;
    }

    /// <summary>« environ 6 min », « environ 1 h 20 ».</summary>
    public static string Text(double seconds)
    {
        int m = Math.Max(1, (int)Math.Round(seconds / 60));
        return m < 60 ? $"environ {m} min" : $"environ {m / 60} h {m % 60:00}";
    }
}
