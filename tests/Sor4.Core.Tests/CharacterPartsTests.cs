using Sor4.Core.Characters;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

/// <summary>Catalogue des parties par personnage (raccourcis Jupe, Bottes, Pelage…) et recoloriage limité à une partie.</summary>
public class CharacterPartsTests
{
    private static int PartIndex(PartModel m, string key) => m.Parts.Select((p, i) => (p, i)).First(x => x.p.Key == key).i;

    [Fact]
    public void Le_catalogue_couvre_les_22_personnages_et_respecte_leurs_tenues()
    {
        Assert.Equal(22, PartModel.Catalog.Count);
        var roo = PartModel.For("animatedsprites/characters/playables/sor3/roo/sprsor3roo")!;
        Assert.DoesNotContain(roo.Parts, p => p.Key == "chaussures");              // Roo est pieds nus
        var blaze = PartModel.For("animatedsprites/characters/playables/sor4/blaze/sprsor4blaze_b")!;
        Assert.Contains(blaze.Parts, p => p.Key == "bas" && p.Name == "Jupe");
        Assert.Contains(blaze.Parts, p => p.Key == "chaussures" && p.Name == "Bottes");
        Assert.All(PartModel.Catalog.Values, m => Assert.All(m.Parts, p => Assert.NotEmpty(p.Seeds)));
    }

    /// <summary>Chaque personnage jouable du jeu (tenue d'origine) a sa carte des parties.</summary>
    [SampleFact("texture_table")]
    public void Chaque_personnage_du_jeu_a_sa_carte_des_parties()
    {
        var index = TextureIndex.Load(Samples.Dir!);
        var outfits = CharacterLook.ListOutfits(index).Where(o => o.Variant == 0).ToList();
        Assert.Equal(22, outfits.Count);
        Assert.All(outfits, o => Assert.True(PartModel.For(o.Folder) != null, o.Folder));
    }

    /// <summary>Blaze : jupe et bottes du même rouge, séparées par un contour. Chaque pièce garde sa partie, et recolorer la jupe ne touche pas aux bottes.</summary>
    [Fact]
    public void Jupe_et_bottes_du_meme_rouge_restent_deux_parties()
    {
        var blaze = PartModel.Catalog["sprsor4blaze"];
        // Rouge à mi-chemin entre celui de la jupe et celui des bottes : seule la place de la pièce peut trancher.
        var rs = blaze.Parts[PartIndex(blaze, "bas")].Seeds[0]; var rb = blaze.Parts[PartIndex(blaze, "chaussures")].Seeds[0];
        var red = new PartSeed((byte)((rs.R + rb.R) / 2), (byte)((rs.G + rb.G) / 2), (byte)((rs.B + rb.B) / 2), 0);
        var skin = blaze.Parts[PartIndex(blaze, "peau")].Seeds[0];
        var hair = blaze.Parts[PartIndex(blaze, "cheveux")].Seeds[0];
        const int W = 24, H = 100;
        var px = new byte[W * H * 4];
        for (int y = 0; y < H; y++)
            for (int x = 4; x < W - 4; x++)
            {
                int i = (y * W + x) * 4;
                (byte r, byte g, byte b) c = y is 20 or 44 or 74 || x == 4 || x == W - 5 ? ((byte)10, (byte)8, (byte)8)   // contours
                    : y < 20 ? (hair.R, hair.G, hair.B) : y < 44 ? (skin.R, skin.G, skin.B) : y >= 45 && y < 52 ? (red.R, red.G, red.B)      // jupe
                    : y >= 52 && y < 74 ? (skin.R, skin.G, skin.B) : y >= 75 && y < 99 ? (red.R, red.G, red.B)      // jambes, bottes
                    : ((byte)0, (byte)0, (byte)0);
                if (y < 2 || y >= 99) continue;
                px[i] = c.r; px[i + 1] = c.g; px[i + 2] = c.b; px[i + 3] = 255;
            }
        var img = new RgbaImage(W, H, px, premultiplied: false);
        var owner = blaze.Classify(img);
        int skirt = PartIndex(blaze, "bas"), boots = PartIndex(blaze, "chaussures");
        Assert.Equal(skirt, owner[48 * W + 12]);
        Assert.Equal(boots, owner[90 * W + 12]);

        var zones = CharacterLook.ModelParts(blaze, img);
        var rule = zones.First(z => z.Rule.Part == skirt).Rule;
        var after = CharacterLook.Recolor(img, new[] { CharacterLook.WithColor(rule, new Hsv(210, 0.8, 0.8)) });
        int k = (48 * W + 12) * 4, b = (90 * W + 12) * 4;
        Assert.True(after.Pixels[k + 2] > after.Pixels[k]);                         // jupe devenue bleue
        Assert.Equal(img.Pixels.AsSpan(b, 3).ToArray(), after.Pixels.AsSpan(b, 3).ToArray());   // bottes intactes

        // Autre tenue (mêmes dessins, rouge devenu vert sombre, peau plus pâle) : même découpage que la tenue d'origine.
        var vpx = (byte[])img.Pixels.Clone();
        for (int i = 0; i < vpx.Length; i += 4)
            if (vpx[i + 3] > 0 && vpx[i] == red.R && vpx[i + 1] == red.G) { vpx[i] = 20; vpx[i + 1] = 90; vpx[i + 2] = 40; }
            else if (vpx[i + 3] > 0 && vpx[i] == skin.R && vpx[i + 1] == skin.G) { vpx[i] = 250; vpx[i + 1] = 220; vpx[i + 2] = 200; }
        var variant = new RgbaImage(W, H, vpx, premultiplied: false);
        Assert.Equal(owner, blaze.Derive(img, variant).Classify(variant));
    }
}
