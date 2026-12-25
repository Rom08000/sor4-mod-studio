using System.IO.Compression;
using Sor4.Core.Formats;
using Sor4.Core.Game;
using Sor4.Core.Mods;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class TextureCodecTests
{
    /// <summary>Petite image 3×2 avec des alphas variés (non prémultipliée).</summary>
    internal static RgbaImage Sample(byte shade = 200)
    {
        var px = new byte[]
        {
            shade, 100, 50, 255,   10, 20, 30, 128,   255, 255, 255, 0,
            0, 0, 0, 255,          250, 1, 2, 1,      90, 180, 45, 200,
        };
        return new RgbaImage(3, 2, px, premultiplied: false);
    }

    [Fact]
    public void Premultiplication_de_l_alpha()
    {
        var p = TextureCodec.Premultiply(Sample());
        Assert.True(p.Premultiplied);
        Assert.Equal(new byte[] { 200, 100, 50, 255 }, p.Pixels[..4]);           // opaque : inchangé
        Assert.Equal(new byte[] { 5, 10, 15, 128 }, p.Pixels[4..8]);             // 10×128/255 ≈ 5
        Assert.Equal(new byte[] { 0, 0, 0, 0 }, p.Pixels[8..12]);                // transparent : noir
        for (int i = 0; i < p.Pixels.Length; i += 4)
            Assert.True(p.Pixels[i] <= p.Pixels[i + 3] && p.Pixels[i + 1] <= p.Pixels[i + 3] && p.Pixels[i + 2] <= p.Pixels[i + 3]);
        // Inverse : les pixels opaques reviennent exactement.
        var u = TextureCodec.Unpremultiply(p);
        Assert.Equal(Sample().Pixels[..4], u.Pixels[..4]);
        Assert.Equal(Sample().Pixels[12..16], u.Pixels[12..16]);
    }

    [Fact]
    public void Xnb_aller_retour_et_entete()
    {
        var img = Sample();
        byte[] xnb = TextureCodec.BuildXnb(img);
        Assert.Equal(TextureCodec.XnbHeaderSize + 3 * 2 * 4, xnb.Length);
        Assert.Equal("XNBw"u8.ToArray(), xnb[..4]);
        Assert.Equal(5, xnb[4]);
        Assert.Equal(0, xnb[5]);
        Assert.Equal(xnb.Length, BitConverter.ToInt32(xnb, 6));
        Assert.Equal(47, xnb[11]);
        Assert.Equal(TextureCodec.Texture2DReader, System.Text.Encoding.UTF8.GetString(xnb, 12, 47));
        Assert.Equal(3, BitConverter.ToInt32(xnb, 69));
        Assert.Equal(2, BitConverter.ToInt32(xnb, 73));
        Assert.Equal(24, BitConverter.ToInt32(xnb, 81));

        var back = TextureCodec.ParseXnb(xnb);
        Assert.Equal(TextureCodec.Premultiply(img).Pixels, back.Pixels);
        Assert.Equal(xnb, TextureCodec.BuildXnb(back)); // XNB → image → XNB identique

        byte[] stored = TextureCodec.Deflate(xnb);
        Assert.Equal(xnb, TextureCodec.Inflate(stored));
        Assert.Throws<InvalidDataException>(() => TextureCodec.ParseXnb(new byte[] { 1, 2, 3, 4, 5, 6, 7, 8, 9, 10, 11 }));
    }

    [Fact]
    public void Png_vers_texture_du_jeu_puis_apercu_png()
    {
        byte[] png = TextureCodec.EncodePng(Sample());
        var decoded = TextureCodec.DecodePng(png);
        Assert.Equal(Sample().Pixels, decoded.Pixels);

        byte[] stored = TextureCodec.PngToGameTexture(png, out int w, out int h);
        Assert.Equal((3, 2), (w, h));
        var img = TextureCodec.GameTextureToImage(stored);
        Assert.True(img.Premultiplied);
        Assert.Equal(TextureCodec.Premultiply(Sample()).Pixels, img.Pixels);
        Assert.Equal(TextureCodec.DecodePng(TextureCodec.GameTextureToPng(stored)).Pixels[..4], Sample().Pixels[..4]);
        Assert.Throws<InvalidDataException>(() => TextureCodec.DecodePng(new byte[] { 1, 2, 3 }));
    }

    /// <summary>Vraie texture du jeu (flux tel qu'il est stocké dans data/textures), jamais versionnée.</summary>
    [SampleFact("texture_sor1_blaze001.bin")]
    public void Vraie_texture_du_jeu_relue_et_reconstruite_a_l_identique()
    {
        byte[] stored = File.ReadAllBytes(Samples.Require("texture_sor1_blaze001.bin"));
        byte[] xnb = TextureCodec.Inflate(stored);
        Assert.Equal(404149, xnb.Length);
        var img = TextureCodec.ParseXnb(xnb);
        Assert.Equal((276, 366), (img.Width, img.Height));
        for (int i = 0; i < img.Pixels.Length; i += 4)
            Assert.True(img.Pixels[i] <= img.Pixels[i + 3] && img.Pixels[i + 1] <= img.Pixels[i + 3] && img.Pixels[i + 2] <= img.Pixels[i + 3]);
        Assert.Equal(xnb, TextureCodec.BuildXnb(img));
        // PNG (alpha normal) → texture : mêmes pixels prémultipliés.
        var again = TextureCodec.GameTextureToImage(TextureCodec.PngToGameTexture(TextureCodec.GameTextureToPng(stored), out _, out _));
        Assert.Equal(img.Pixels, again.Pixels);
    }
}

public class TextureMatcherTests
{
    /// <summary>Extrait des vrais noms de texture_table, texture_table02 et texture_table08 (noms seulement).</summary>
    internal static TextureIndex RealNames() => TextureIndex.From(new (string, IEnumerable<string>)[]
    {
        ("texture_table", new[]
        {
            "blank",
            "animatedsprites/sor1/playables/sprsor1blaze/sor1_blaze001",
            "animatedsprites/sor1/playables/sprsor1blaze/sor1_blaze002",
            "animatedsprites/sor1/playables/sprsor1axel/sor1_axel001",
            "animatedsprites/sor2/playables/sprsor2shiva/shiva001",
            "animatedsprites/sor3/playables/sprsor3shiva/shiva001",
            "animatedsprites/sor3/playables/sprsor3roo/roo01",
            "gui/hud/hud_sor1_blaze",
            "gui/menus/characterselect/portraits/blaze_1",
            "gui/menus/characterselect/retro_icons/blaze_1",
        }),
        ("texture_table02", new[]
        {
            "animatedsprites/sor3/playables/sprsor3roo/v2/roo01",
            "gui/menus/gallery/dlc/roo01",
        }),
        ("texture_table08", new[]
        {
            "animatedsprites/sor3/playables/sprsor3shiva_jp/shiva001",
            "gui/hud/hud_sor1_blaze_4",
        }),
    });

    [Theory]
    [InlineData("SOR3roo/animatedsprites/sor3/playables/sprsor3roo/roo01.png", "animatedsprites/sor3/playables/sprsor3roo/roo01")]
    [InlineData("sprsor1blaze/sor1_blaze001.png", "animatedsprites/sor1/playables/sprsor1blaze/sor1_blaze001")]
    [InlineData("hud/hud_sor1_blaze.png", "gui/hud/hud_sor1_blaze")]
    [InlineData("icon/blaze_1.png", "gui/menus/characterselect/retro_icons/blaze_1")]
    [InlineData("portrait/blaze_1.png", "gui/menus/characterselect/portraits/blaze_1")]
    [InlineData("spsor1axel/sor1_axel001.png", "animatedsprites/sor1/playables/sprsor1axel/sor1_axel001")]
    [InlineData("Mod\\SPRSOR1BLAZE\\Sor1_Blaze002.PNG", "animatedsprites/sor1/playables/sprsor1blaze/sor1_blaze002")]
    public void Chemins_de_vrais_mods_reconnus(string archivePath, string expected)
    {
        var m = Assert.Single(TextureMatcher.Match(new[] { archivePath }, RealNames()).Items);
        Assert.Equal(TextureMatchStatus.Recognized, m.Status);
        Assert.Equal(expected, m.Entry);
    }

    [Fact]
    public void Shiva_v5_ambigu_puis_choix_manuel()
    {
        var idx = RealNames();
        var r = TextureMatcher.Match(new[] { "Shiva v5/shiva001.png", "inconnu/rien.png" }, idx);
        Assert.Equal(TextureMatchStatus.Ambiguous, r.Items[0].Status);
        Assert.Equal(3, r.Items[0].Candidates.Count);
        Assert.Null(r.Items[0].Entry);
        Assert.Equal(TextureMatchStatus.Unknown, r.Items[1].Status);
        Assert.Equal((0, 1, 1), (r.Recognized, r.Ambiguous, r.Unknown));
        Assert.Contains("animatedsprites/sor2/playables/sprsor2shiva", r.SuggestedFolders());

        var manual = TextureMatcher.Match(new[] { "Shiva v5/shiva001.png" }, idx, "animatedsprites/sor2/playables/sprsor2shiva");
        Assert.Equal("animatedsprites/sor2/playables/sprsor2shiva/shiva001", manual.Items[0].Entry);
        Assert.Equal("choix manuel", manual.Items[0].How);
    }

    [Fact]
    public void Ambigu_resolu_par_les_autres_images_du_meme_dossier()
    {
        var idx = TextureIndex.From(new (string, IEnumerable<string>)[]
        {
            ("texture_table", new[] { "a/spra/x01", "b/sprb/x01", "a/spra/unique02" }),
        });
        var r = TextureMatcher.Match(new[] { "pack/x01.png", "pack/unique02.png" }, idx);
        Assert.Equal("a/spra/x01", r.Items[0].Entry);
        Assert.Equal("même dossier que les autres images", r.Items[0].How);
    }

    [Fact]
    public void Dossiers_de_sprites_pour_le_choix_manuel()
    {
        var folders = RealNames().SpriteFolders();
        Assert.Equal("animatedsprites/sor1/playables/sprsor1axel", folders[0]);
        Assert.Contains("animatedsprites/sor2/playables/sprsor2shiva", folders);
        Assert.DoesNotContain("gui/hud", folders);
    }

    /// <summary>Taux de correspondance mesuré sur les chemins de 4 vrais mods GameBanana avec les vraies tables du jeu.</summary>
    [SampleFact("texture_table", "texture_table02", "texture_table08")]
    public void Taux_de_correspondance_sur_4_vrais_mods()
    {
        var idx = TextureIndex.Load(Samples.Dir!);
        var lines = File.ReadAllLines(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mods_textures_chemins.txt"))
            .Where(l => !l.StartsWith('#')).Select(l => l.Split('\t')).ToList();
        (int, int, int) Rate(string archive)
        {
            var pngs = lines.Where(l => l[0] == archive && TextureMatcher.IsImage(l[1])).Select(l => l[1]);
            var r = TextureMatcher.Match(pngs, idx);
            return (r.Recognized, r.Ambiguous, r.Unknown);
        }
        Assert.Equal((53, 0, 0), Rate("sor4nora.zip"));
        Assert.Equal((125, 0, 0), Rate("sor3roo.rar"));
        Assert.Equal((46, 0, 0), Rate("spsor1axel_-_v8.rar"));
        Assert.Equal((0, 60, 0), Rate("shiva_v5.zip"));
        var shiva = lines.Where(l => l[0] == "shiva_v5.zip").Select(l => l[1]);
        Assert.Equal(60, TextureMatcher.Match(shiva, idx, "animatedsprites/sor2/playables/sprsor2shiva").Recognized);
    }
}

/// <summary>Installation par ajout en fin de fichier + troncature, sur un faux dossier de jeu.</summary>
public class TextureInstallTests
{
    private const string Blaze = "animatedsprites/sor1/playables/sprsor1blaze/sor1_blaze001";
    private const string Hud = "gui/hud/hud_sor1_blaze";
    private const string Roo = "animatedsprites/sor3/playables/sprsor3roo/v2/roo01";

    /// <summary>Faux texture_table/textures et texture_table02/textures02 avec de vraies textures XNB compressées.</summary>
    private static void MakeTextures(FakeGame fake, int extraBytes = 0)
    {
        void Write(string table, string textures, string[] names)
        {
            var t = new TextureTable();
            using var data = new MemoryStream();
            byte shade = 1;
            foreach (var n in names)
            {
                byte[] tex = TextureCodec.Deflate(TextureCodec.BuildXnb(TextureCodecTests.Sample(shade++)));
                t.Entries.Add(new TextureEntry(n, data.Position, tex.Length));
                data.Write(tex);
            }
            data.Write(new byte[extraBytes]);
            File.WriteAllBytes(Path.Combine(fake.Root, "data", table), t.ToBytes());
            File.WriteAllBytes(Path.Combine(fake.Root, "data", textures), data.ToArray());
        }
        Write("texture_table", "textures", new[] { "blank", Blaze, Hud });
        Write("texture_table02", "textures02", new[] { Roo });
    }

    private static string MakeModZip(TempDir tmp, string name, Dictionary<string, byte[]> files)
    {
        string p = Path.Combine(tmp.Path, name);
        using var zip = ZipFile.Open(p, ZipArchiveMode.Create);
        foreach (var (path, data) in files)
        {
            using var s = zip.CreateEntry(path).Open();
            s.Write(data);
        }
        return p;
    }

    private static byte[] Png(byte shade, int w = 3) =>
        TextureCodec.EncodePng(new RgbaImage(w, 2, Enumerable.Range(0, w * 2).SelectMany(_ => new byte[] { shade, shade, shade, 255 }).ToArray(), false));

    private static RgbaImage ReadInstalled(FakeGame fake, string table, string textures, string name)
    {
        var e = TextureTable.Load(Path.Combine(fake.Root, "data", table)).Entries.Single(x => x.Name == name);
        using var fs = File.OpenRead(Path.Combine(fake.Root, "data", textures));
        fs.Seek(e.Offset, SeekOrigin.Begin);
        var buf = new byte[e.Size];
        fs.ReadExactly(buf);
        return TextureCodec.GameTextureToImage(buf);
    }

    private static Dictionary<string, string> Snapshot(FakeGame fake) =>
        new[] { "texture_table", "textures", "texture_table02", "textures02", "bigfile" }
            .ToDictionary(f => f, f => FileHash.Sha256File(Path.Combine(fake.Root, "data", f)));

    [Fact]
    public void Import_installation_combinaison_et_retour_exact_a_l_origine()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        MakeTextures(fake);
        var game = fake.Locate();
        bool running = false;
        var studio = new ModStudio(game, new AppPaths(fake.AppRoot), () => running);
        var before = Snapshot(fake);
        long texLen = new FileInfo(Path.Combine(fake.Root, "data", "textures")).Length;

        // Mod 1 (façon « Nora ») : un sprite, un HUD, un lisez-moi.
        var nora = studio.Mods.ImportArchive(MakeModZip(tmp, "nora.zip", new()
        {
            ["sprsor1blaze/sor1_blaze001.png"] = Png(10, w: 4),
            ["hud/hud_sor1_blaze.png"] = Png(20),
            ["Readme.txt"] = new byte[] { 65 },
        }), "Nora", textureIndex: studio.LoadTextureIndex());
        Assert.True(nora.IsTextureMod);
        Assert.Empty(nora.Files);
        Assert.Equal((2, 0, 0), (nora.TexturesRecognized, nora.TexturesAmbiguous, nora.TexturesUnknown));
        Assert.Contains("Readme.txt", nora.IgnoredFiles);

        studio.ActivateMod(nora.Id);
        Assert.True(studio.IsActive(nora.Id));
        var blaze = ReadInstalled(fake, "texture_table", "textures", Blaze);
        Assert.Equal((4, 2), (blaze.Width, blaze.Height));                // dimensions du PNG acceptées telles quelles
        Assert.Equal(10, blaze.Pixels[0]);
        Assert.True(new FileInfo(Path.Combine(fake.Root, "data", "textures")).Length > texLen); // ajout en fin
        Assert.Equal(before["textures02"], FileHash.Sha256File(Path.Combine(fake.Root, "data", "textures02"))); // table 02 non touchée
        Assert.Equal(before["bigfile"], FileHash.Sha256File(fake.Bigfile));
        var origin = studio.Backups.GetTextureOrigin(game, "data/texture_table")!;
        Assert.Equal(texLen, origin.Length);
        Assert.Equal(before["textures"], origin.Sha256);
        Assert.False(origin.ModifiedBeforeUs);

        // Mod 2, plus récent : remplace aussi le HUD (conflit) et une texture de la table 02.
        var other = studio.Mods.ImportArchive(MakeModZip(tmp, "autre.zip", new()
        {
            ["Pack/gui/hud/hud_sor1_blaze.png"] = Png(99),
            ["Pack/animatedsprites/sor3/playables/sprsor3roo/v2/roo01.png"] = Png(77),
        }), "Autre", textureIndex: studio.LoadTextureIndex());
        studio.ActivateMod(other.Id);
        Assert.True(studio.IsActive(nora.Id));
        Assert.Contains(studio.LastTextureReport!.Conflicts, c => c.Contains(Hud));
        Assert.Equal(99, ReadInstalled(fake, "texture_table", "textures", Hud).Pixels[0]);   // le plus récent l'emporte
        Assert.Equal(10, ReadInstalled(fake, "texture_table", "textures", Blaze).Pixels[0]); // l'autre mod reste
        Assert.Equal(77, ReadInstalled(fake, "texture_table02", "textures02", Roo).Pixels[0]);

        // Jeu lancé : refus.
        running = true;
        Assert.Throws<GameRunningException>(() => studio.DeactivateMod(other.Id));
        running = false;

        // Désactiver le 2e : textures02 revient exactement à l'origine, le HUD de Nora revient.
        studio.DeactivateMod(other.Id);
        Assert.Equal(before["textures02"], FileHash.Sha256File(Path.Combine(fake.Root, "data", "textures02")));
        Assert.Equal(before["texture_table02"], FileHash.Sha256File(Path.Combine(fake.Root, "data", "texture_table02")));
        Assert.Equal(20, ReadInstalled(fake, "texture_table", "textures", Hud).Pixels[0]);

        // Désactiver le dernier : tout revient à l'octet près.
        studio.DeactivateMod(nora.Id);
        Assert.Equal(before, Snapshot(fake));

        // Réactiver puis « Revenir au jeu d'origine ».
        studio.ActivateMod(nora.Id);
        studio.ActivateMod(other.Id);
        Assert.NotEqual(before["textures"], FileHash.Sha256File(Path.Combine(fake.Root, "data", "textures")));
        var rep = studio.RestoreOriginal();
        Assert.Empty(rep.Warnings);
        Assert.Contains("data/textures", rep.Truncated);
        Assert.Equal(before, Snapshot(fake));
        Assert.Empty(studio.State.ActiveMods);
    }

    [Fact]
    public void Carte_neuve_sans_image_refusee_sans_rien_ecrire()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        var studio = new ModStudio(fake.Locate(), new AppPaths(fake.AppRoot), () => false);
        string sha = FileHash.Sha256File(fake.Bigfile);
        var lv = new Levels.CustomLevel { Id = "absent01", Name = "Chantier", Map = new Levels.NewMapSpec(), FolderName = "09_chantier" };
        var s = new Tweaks.TweakSettings { HealthMultiplier = 2.0, Levels = new() { lv } };
        var ex = Assert.Throws<FileNotFoundException>(() => studio.ApplySettings(s));
        Assert.Contains("Chantier", ex.Message);
        Assert.Equal(sha, FileHash.Sha256File(fake.Bigfile));
    }

    [Fact]
    public void Cohabite_avec_les_reglages_maison_et_un_mod_bigfile()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        MakeTextures(fake);
        var game = fake.Locate();
        var studio = new ModStudio(game, new AppPaths(fake.AppRoot), () => false);
        studio.ApplySettings(new Tweaks.TweakSettings { HealthMultiplier = 2.0 });
        string bigfileSha = FileHash.Sha256File(fake.Bigfile);
        var mod = studio.Mods.ImportArchive(MakeModZip(tmp, "m.zip", new() { ["hud/hud_sor1_blaze.png"] = Png(5) }),
            "Hud", textureIndex: studio.LoadTextureIndex());
        studio.ActivateMod(mod.Id);
        Assert.Equal(bigfileSha, FileHash.Sha256File(fake.Bigfile));
        Assert.Equal(200, Tweaks.CharacterCatalog.Read(Bigfile.Load(fake.Bigfile))[0].MaxHealth);
        studio.DeactivateMod(mod.Id);
        Assert.Equal(bigfileSha, FileHash.Sha256File(fake.Bigfile));
    }

    [Fact]
    public void Textures_deja_modifiees_par_un_autre_outil_prises_comme_origine()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        MakeTextures(fake, extraBytes: 500); // données en trop après la zone utilisée par la table
        var game = fake.Locate();
        var studio = new ModStudio(game, new AppPaths(fake.AppRoot), () => false);
        var before = Snapshot(fake);
        var mod = studio.Mods.ImportArchive(MakeModZip(tmp, "m.zip", new() { ["sprsor1blaze/sor1_blaze001.png"] = Png(3) }),
            "M", textureIndex: studio.LoadTextureIndex());
        studio.ActivateMod(mod.Id);
        Assert.True(studio.Backups.GetTextureOrigin(game, "data/texture_table")!.ModifiedBeforeUs);
        Assert.Contains(studio.LastTextureReport!.Warnings, w => w.Contains("autre outil"));
        studio.DeactivateMod(mod.Id);
        Assert.Equal(before, Snapshot(fake));
    }

    [Fact]
    public void Mod_ambigu_non_installe_puis_choix_manuel_du_personnage()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        var t = new TextureTable();
        using (var data = new MemoryStream())
        {
            foreach (var n in new[] { "animatedsprites/sor2/playables/sprsor2shiva/shiva001", "animatedsprites/sor3/playables/sprsor3shiva/shiva001" })
            {
                byte[] tex = TextureCodec.Deflate(TextureCodec.BuildXnb(TextureCodecTests.Sample()));
                t.Entries.Add(new TextureEntry(n, data.Position, tex.Length));
                data.Write(tex);
            }
            File.WriteAllBytes(Path.Combine(fake.Root, "data", "textures"), data.ToArray());
        }
        File.WriteAllBytes(Path.Combine(fake.Root, "data", "texture_table"), t.ToBytes());
        var studio = new ModStudio(fake.Locate(), new AppPaths(fake.AppRoot), () => false);
        var mod = studio.Mods.ImportArchive(MakeModZip(tmp, "shiva.zip", new() { ["Shiva v5/shiva001.png"] = Png(42) }),
            "Shiva", textureIndex: studio.LoadTextureIndex());
        Assert.Equal((0, 1), (mod.TexturesRecognized, mod.TexturesAmbiguous));
        Assert.Throws<InvalidOperationException>(() => studio.ActivateMod(mod.Id));
        Assert.Equal(2, ModLibrary.SuggestedTargets(mod).Count);

        mod = studio.SetTextureTarget(mod.Id, "animatedsprites/sor3/playables/sprsor3shiva");
        Assert.Equal(1, mod.TexturesRecognized);
        studio.ActivateMod(mod.Id);
        Assert.Equal(42, ReadInstalled(fake, "texture_table", "textures", "animatedsprites/sor3/playables/sprsor3shiva/shiva001").Pixels[0]);
        // Changer de cible alors que le mod est actif : réinstallation immédiate.
        studio.SetTextureTarget(mod.Id, "animatedsprites/sor2/playables/sprsor2shiva");
        Assert.Equal(42, ReadInstalled(fake, "texture_table", "textures", "animatedsprites/sor2/playables/sprsor2shiva/shiva001").Pixels[0]);
        Assert.NotEqual(42, ReadInstalled(fake, "texture_table", "textures", "animatedsprites/sor3/playables/sprsor3shiva/shiva001").Pixels[0]);
    }

    [Fact]
    public void Table_de_textures_relue_et_reecrite_a_l_identique()
    {
        var t = new TextureTable();
        t.Entries.Add(new TextureEntry("blank", 0, 76));
        t.Entries.Add(new TextureEntry("gui/hud/éèà", 5_000_000_000, 123));
        byte[] b = t.ToBytes();
        Assert.Equal(b, TextureTable.Parse(b).ToBytes());
        Assert.Equal(t.Entries, TextureTable.Parse(b).Entries);
    }
}
