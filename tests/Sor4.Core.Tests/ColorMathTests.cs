using Sor4.Core.Characters;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class ColorMathTests
{
    [Fact]
    public void Hex_aller_retour_et_codes_invalides()
    {
        var c = ColorMath.ParseHex("#9656D6")!.Value;
        Assert.Equal(270, c.H, 0);
        Assert.Equal("#9656D6", ColorMath.ToHex(c));
        Assert.Equal("#FF0000", ColorMath.ToHex(ColorMath.ParseHex("f00")!.Value));
        Assert.Null(ColorMath.ParseHex("#12345"));
        Assert.Null(ColorMath.ParseHex("bonjour"));
    }

    [Fact]
    public void Couleurs_assorties()
    {
        var h = ColorMath.Harmonies(new Hsv(270, 0.6, 0.84));
        Assert.Equal(new[] { 240.0, 270, 300 }, h[0].Colors.Select(x => x.H));
        Assert.Equal(90, h[1].Colors[1].H, 6);
        Assert.Equal(new[] { 270.0, 30, 150 }, h[3].Colors.Select(x => Math.Round(x.H)));
    }

    private static RgbaImage Build(int w, int h, Func<int, int, Hsv?> f)
    {
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                if (f(x, y) is not { } c) continue;
                var (r, g, b) = ColorMath.ToRgb(c);
                px[i] = r; px[i + 1] = g; px[i + 2] = b; px[i + 3] = 255;
            }
        return new RgbaImage(w, h, px, premultiplied: false);
    }

    private static Hsv Px(RgbaImage img, int x, int y) { int i = (y * img.Width + x) * 4; return ColorMath.FromRgb(img.Pixels[i], img.Pixels[i + 1], img.Pixels[i + 2]); }

    // Haut : veste rouge ombrée (luminosité 0,30 → 0,95 de gauche à droite). Milieu : peau (teinte 25, peu saturée)
    // à côté d'une ceinture orange (teinte 25, saturée). Bas : pantalon bleu. Contour gris à gauche.
    private static readonly RgbaImage Doll = Build(20, 30, (x, y) =>
        x == 0 ? new Hsv(0, 0, 0.5) :
        y < 10 ? new Hsv(2, 0.8, 0.30 + 0.65 * x / 19.0) :
        y < 20 ? (x < 10 ? new Hsv(25, 0.40, 0.85) : new Hsv(25, 0.90, 0.75)) :
        new Hsv(220, 0.7, 0.5 + 0.02 * x));

    [Fact]
    public void Un_clic_choisit_une_partie_et_lui_donne_un_nom()
    {
        var veste = CharacterLook.ZoneAt(Doll, 10, 3)!;
        Assert.Equal(19 * 10, veste.Pixels);                 // toute la veste, sans le contour gris
        Assert.Equal("Rouge, en haut", veste.Rule.Name);
        Assert.Equal("Bleu, en bas", CharacterLook.ZoneAt(Doll, 5, 25)!.Rule.Name);
        Assert.Null(CharacterLook.ZoneAt(Doll, 0, 5) is { } z && z.Pixels < 5 ? null : (object?)null);
        Assert.NotNull(CharacterLook.ZoneAt(Doll, 0, 5));    // clic sur le contour : pixel coloré le plus proche
    }

    [Fact]
    public void La_peau_et_la_ceinture_de_meme_teinte_sont_separees()
    {
        var ceinture = CharacterLook.ZoneAt(Doll, 15, 15)!;
        var outImg = CharacterLook.Recolor(Doll, new[] { CharacterLook.WithColor(ceinture.Rule, new Hsv(120, 0.8, 0.6)) });
        Assert.Equal(120, Px(outImg, 15, 15).H, 0);           // ceinture verte
        Assert.Equal(25, Px(outImg, 5, 15).H, 0);             // peau inchangée
        Assert.Equal(Px(Doll, 5, 25), Px(outImg, 5, 25));     // pantalon inchangé
    }

    [Fact]
    public void Les_ombres_restent_coherentes()
    {
        var veste = CharacterLook.ZoneAt(Doll, 10, 3)!;
        foreach (var cible in new[] { new Hsv(120, 0.8, 0.95), new Hsv(220, 0.9, 0.2), new Hsv(60, 0.3, 0.9) })
        {
            var outImg = CharacterLook.Recolor(Doll, new[] { CharacterLook.WithColor(veste.Rule, cible) });
            var v = Enumerable.Range(1, 19).Select(x => Px(outImg, x, 3).V).ToList();
            for (int i = 1; i < v.Count; i++) Assert.True(v[i] > v[i - 1], $"ordre des ombres perdu ({cible})");   // pas d'aplat
            Assert.True(v[^1] - v[0] > 0.25, $"modelé écrasé ({cible})");
            // Le ton moyen de la partie devient la couleur choisie (ombres plus foncées, reflets plus clairs autour).
            var median = v.OrderBy(x => x).ElementAt(v.Count / 2);
            Assert.InRange(median, cible.V - 0.06, cible.V + 0.06);
            Assert.InRange(Px(outImg, 10, 3).H, cible.H - 6, cible.H + 6);
            Assert.Equal(Px(Doll, 0, 3), Px(outImg, 0, 3));   // contour gris intact
        }
    }

    [Fact]
    public void Une_partie_noire_se_recolore_en_gardant_son_modele()
    {
        // Cheveux noirs ombrés (luminosité 0,10 → 0,40) au-dessus d'une chemise blanche.
        var img = Build(10, 20, (x, y) => y < 10 ? new Hsv(0, 0.05, 0.10 + 0.3 * x / 9.0) : new Hsv(0, 0.02, 0.95));
        var cheveux = CharacterLook.ZoneAt(img, 5, 5)!;
        Assert.True(cheveux.Rule.Grey);
        Assert.Equal("Noir, en haut", cheveux.Rule.Name);
        var outImg = CharacterLook.Recolor(img, new[] { CharacterLook.WithColor(cheveux.Rule, new Hsv(220, 0.8, 0.5)) });
        var v = Enumerable.Range(0, 10).Select(x => Px(outImg, x, 5)).ToList();
        Assert.All(v, c => Assert.InRange(c.H, 214, 226));
        for (int i = 1; i < v.Count; i++) Assert.True(v[i].V > v[i - 1].V);
        Assert.Equal(Px(img, 5, 15), Px(outImg, 5, 15));       // chemise blanche intacte
    }

    [Fact]
    public void Pixel_art_toute_la_rampe_de_la_peau_est_prise()
    {
        // Bras en pixel art : reflet, ton moyen et ombre très saturée en bandes nettes, contre un gilet presque noir
        // et à côté d'un pantalon gris. Un clic sur le reflet doit prendre les trois tons, et seulement eux.
        var img = Build(24, 12, (x, y) =>
            y >= 9 ? new Hsv(0, 0.03, 0.6) :
            x < 4 ? new Hsv(240, 0.2, 0.12) :
            x < 10 ? new Hsv(30, 0.57, 0.93) : x < 16 ? new Hsv(24, 0.83, 0.8) : x < 20 ? new Hsv(20, 1.0, 0.4) :
            new Hsv(240, 0.2, 0.12));
        var peau = CharacterLook.ZoneAt(img, 6, 4)!;
        Assert.True(peau.Pixels == 16 * 9, $"pixels {peau.Pixels}");
        var outImg = CharacterLook.Recolor(img, new[] { CharacterLook.WithColor(peau.Rule, new Hsv(140, 0.8, 0.8)) });
        foreach (int x in new[] { 6, 12, 18 }) Assert.InRange(Px(outImg, x, 4).H, 130, 150);
        Assert.True(Px(outImg, 6, 4).V > Px(outImg, 12, 4).V && Px(outImg, 12, 4).V > Px(outImg, 18, 4).V);   // ordre des tons gardé
        Assert.Equal(Px(img, 2, 4), Px(outImg, 2, 4));      // gilet intact
        Assert.Equal(Px(img, 6, 10), Px(outImg, 6, 10));    // pantalon intact
    }

    [Fact]
    public void Les_raccourcis_trouvent_cheveux_peau_haut_bas_chaussures()
    {
        // Silhouette simple : cheveux noirs, visage et bras en peau, t-shirt vert, pantalon bleu, chaussures rouges.
        var img = Build(40, 100, (x, y) =>
            y < 10 ? (x is >= 12 and < 28 ? new Hsv(0, 0.03, 0.10 + 0.005 * x) : null) :
            y < 20 ? (x is >= 13 and < 27 ? new Hsv(25, 0.5, 0.75 + 0.005 * x) : null) :
            y < 50 ? (x is >= 10 and < 30 ? new Hsv(120, 0.7, 0.4 + 0.01 * x) : x is >= 4 and < 36 ? new Hsv(25, 0.5, 0.7 + 0.005 * x) : null) :
            y < 90 ? (x is >= 10 and < 30 && !(x is >= 19 and < 21 && y > 60) ? new Hsv(220, 0.7, 0.35 + 0.01 * x) : null) :
            (x is >= 8 and < 32 ? new Hsv(0, 0.8, 0.5 + 0.005 * x) : null));
        var parts = CharacterLook.BodyParts(img);
        Assert.StartsWith("Cheveux (noir", parts["Cheveux"].Rule.Name);
        Assert.StartsWith("Peau (", parts["Peau"].Rule.Name);
        Assert.StartsWith("Haut (vert", parts["Haut"].Rule.Name);
        Assert.StartsWith("Bas (bleu", parts["Bas"].Rule.Name);
        Assert.StartsWith("Chaussures (rouge", parts["Chaussures"].Rule.Name);
        // Le raccourci « Haut » ne recolore que le t-shirt.
        var outImg = CharacterLook.Recolor(img, new[] { CharacterLook.WithColor(parts["Haut"].Rule, new Hsv(280, 0.7, 0.6)) });
        Assert.InRange(Px(outImg, 20, 30).H, 270, 290);
        Assert.Equal(Px(img, 6, 30), Px(outImg, 6, 30));
        Assert.Equal(Px(img, 20, 70), Px(outImg, 20, 70));
    }

    [Fact]
    public void La_courbe_de_tons_garde_noir_blanc_et_moyenne()
    {
        Assert.Equal(0, CharacterLook.Tone(0, 0.5, 0.9), 6);
        Assert.Equal(1, CharacterLook.Tone(1, 0.5, 0.2), 6);
        Assert.Equal(0.9, CharacterLook.Tone(0.5, 0.5, 0.9), 6);
        Assert.True(CharacterLook.Tone(0.8, 0.5, 0.9) < 1);  // le reflet ne sature pas
    }
}
