using Sor4.Core.Characters;
using Sor4.Core.Formats;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class CharacterLookTests
{
    private const string Base = "animatedsprites/sor4/playables/sprsor4axel";

    // Image 4×2 : moitié rouge vif (veste), moitié gris (peau/contour), un pixel transparent.
    private static RgbaImage Frame()
    {
        var px = new byte[4 * 2 * 4];
        for (int i = 0; i < 8; i++)
        {
            byte[] c = i < 4 ? new byte[] { 220, 30, 30, 255 } : new byte[] { 120, 120, 120, 255 };
            if (i == 7) c = new byte[] { 0, 0, 0, 0 };
            c.CopyTo(px, i * 4);
        }
        return new RgbaImage(4, 2, px, false);
    }

    private static void MakeGame(string dataDir)
    {
        Directory.CreateDirectory(dataDir);
        var t = new TextureTable();
        using var data = new MemoryStream();
        foreach (var n in new[] { Base + "/axel_anim0000", Base + "/axel_anim0002", Base + "/ultra/ultra_axel_0099",
                                  Base + "_b/axel_anim0000", "animatedsprites/sor4/playables/sprsor4shivaultra/x",
                                  "animatedsprites/sor4/playables/sprsor4estel_playable_a/e0", "animatedsprites/sor3/playables/sprsor3shiva_jp/s0",
                                  "animatedsprites/sor4/enemies/sprgalsia/g0", "gui/hud/hud_axel" })
        {
            byte[] tex = TextureCodec.Deflate(TextureCodec.BuildXnb(TextureCodec.Premultiply(Frame())));
            t.Entries.Add(new TextureEntry(n, data.Position, tex.Length));
            data.Write(tex);
        }
        File.WriteAllBytes(Path.Combine(dataDir, "texture_table"), t.ToBytes());
        File.WriteAllBytes(Path.Combine(dataDir, "textures"), data.ToArray());
    }

    [Fact]
    public void Tenues_Export_Recoloriage_Controle_Et_Archive()
    {
        using var tmp = new TempDir();
        string data = Path.Combine(tmp.Path, "data");
        MakeGame(data);
        var index = TextureIndex.Load(data);

        var outfits = CharacterLook.ListOutfits(index);
        Assert.Equal(new[] { Base, Base + "_b", "animatedsprites/sor4/playables/sprsor4estel_playable_a" }, outfits.Select(o => o.Folder));
        Assert.Equal("Estel (SOR4) – tenue 2", outfits[2].Label);
        Assert.True(outfits[1].IsPalette);   // une seule image dans une variante : traitée comme palette
        Assert.Equal("Axel (SOR4) – tenue 1 (d'origine)", outfits[0].Label);
        Assert.Equal(3, outfits[0].Images);
        Assert.Equal(2, outfits[1].Variant);

        string export = Path.Combine(tmp.Path, "export");
        Assert.Equal(3, CharacterLook.Export(data, Base, export));
        Assert.True(File.Exists(Path.Combine(export, "ultra", "ultra_axel_0099.png")));
        var img = TextureCodec.DecodePng(File.ReadAllBytes(Path.Combine(export, "axel_anim0000.png")));
        Assert.Equal((4, 2), (img.Width, img.Height));
        Assert.Equal(220, img.Pixels[0]);

        Assert.True(CharacterLook.DominantHues(img)[0].Hue < 30);       // rouge proposé en premier

        string blue = Path.Combine(tmp.Path, "bleu");
        Assert.Equal(3, CharacterLook.RecolorFolder(export, blue, new[] { new RecolorRule(0, 220) }));
        var b = TextureCodec.DecodePng(File.ReadAllBytes(Path.Combine(blue, "axel_anim0000.png")));
        Assert.True(b.Pixels[2] > b.Pixels[0]);                           // la veste est devenue bleue
        Assert.Equal(new byte[] { 120, 120, 120, 255 }, b.Pixels[16..20]); // le gris ne bouge pas
        Assert.Equal(0, b.Pixels[31]);                                     // la transparence reste

        Assert.Empty(CharacterLook.Check(blue, export));
        File.WriteAllBytes(Path.Combine(blue, "axel_anim0002.png"), TextureCodec.EncodePng(new RgbaImage(5, 2, new byte[40], false)));
        File.WriteAllBytes(Path.Combine(blue, "inconnue.png"), TextureCodec.EncodePng(Frame()));
        var problems = CharacterLook.Check(blue, export);
        Assert.Contains(problems, p => p.Contains("5×2 au lieu de 4×2"));
        Assert.Contains(problems, p => p.StartsWith("inconnue.png"));
        File.Delete(Path.Combine(blue, "inconnue.png"));

        // L'archive est reconnue à 100 % par le circuit des mods d'images.
        string zip = Path.Combine(tmp.Path, "axel-bleu.zip");
        Assert.Equal(1, CharacterLook.BuildModArchive(blue, Base + "_b", zip, index));   // _b n'a qu'une image : rien ne va dans une autre tenue
        using var z = System.IO.Compression.ZipFile.OpenRead(zip);
        var report = TextureMatcher.Match(z.Entries.Select(e => e.FullName), index, Base + "_b");
        Assert.Equal(1, report.Recognized);
        Assert.Equal(Base + "_b/axel_anim0000", report.Items.Single().Entry);
    }

    [Fact]
    public void Noms_Des_Personnages()
    {
        Assert.Equal("Axel (SOR4)", CharacterLook.CharacterName("sor4axel"));
        Assert.Equal("Skate (SOR2)", CharacterLook.CharacterName("sor2skate"));
    }
}
