using System.IO.Compression;
using Sor4.Core.Formats;
using Sor4.Core.Game;
using Sor4.Core.Mods;
using Sor4.Core.Tweaks;

namespace Sor4.Core.Tests;

internal sealed class FakeSteam : ISteamEnvironment
{
    private readonly string? _reg;
    private readonly string[] _defaults;
    public FakeSteam(string? reg, params string[] defaults) { _reg = reg; _defaults = defaults; }
    public string? SteamPathFromRegistry() => _reg;
    public IEnumerable<string> DefaultSteamPaths() => _defaults;
}

/// <summary>Faux dossier Steam + jeu dans un répertoire temporaire.</summary>
internal sealed class FakeGame
{
    public static byte[] Character(int hp, bool? pickup, string replacement)
    {
        var m = new ProtoMessage();
        m.SetVarint(1, 7);
        ScaledInt.Write(m.GetOrAddMessage(9), hp);
        if (pickup.HasValue) m.SetVarint(134, pickup.Value ? 1UL : 0UL);
        m.GetOrAddMessage(135).Insert(ProtoField.CreateBytes(1, System.Text.Encoding.UTF8.GetBytes(replacement)));
        return m.ToBytes();
    }

    public static Bigfile MakeBigfile(int hp = 100)
    {
        var bf = new Bigfile();
        bf.Entries.Add(new BigfileEntry("MetaGameConfigData", "MetaGameConfig", new byte[] { 8, 1 }));
        bf.Entries.Add(new BigfileEntry("CharacterData", "characters/sor4_playables/chrsor4axel", Character(hp, true, "")));
        bf.Entries.Add(new BigfileEntry("CharacterData", "characters/sor3_playables/chrsor3roo", Character(hp, false, "")));
        bf.Entries.Add(new BigfileEntry("CharacterData", "characters/sor3_playables/chrsor3zan", Character(hp, null, "objects/pickup_zan_ball")));
        bf.Entries.Add(new BigfileEntry("CharacterData", "characters/sor4_playables/chrsor4shivaultra", Character(hp, false, "")));
        bf.Entries.Add(new BigfileEntry("CharacterData", "characters/enemies/galsia", Character(30, false, "")));
        return bf;
    }

    public FakeGame(TempDir tmp, string buildId = "12345", byte[]? bigfile = null)
    {
        SteamRoot = tmp.Sub("Steam");
        Library = tmp.Sub("Biblio2");
        Directory.CreateDirectory(Path.Combine(SteamRoot, "steamapps"));
        File.WriteAllText(Path.Combine(SteamRoot, "steamapps", "libraryfolders.vdf"),
            "\"libraryfolders\"\n{\n\t\"0\"\n\t{\n\t\t\"path\"\t\t\"" + SteamRoot.Replace("\\", "\\\\") + "\"\n\t}\n\t\"1\"\n\t{\n\t\t\"path\"\t\t\"" +
            Library.Replace("\\", "\\\\") + "\"\n\t\t\"apps\"\n\t\t{\n\t\t\t\"985890\"\t\t\"123\"\n\t\t}\n\t}\n}\n");
        Root = tmp.Sub("Biblio2", "steamapps", "common", "Streets of Rage 4");
        Directory.CreateDirectory(Path.Combine(Root, "data"));
        Directory.CreateDirectory(Path.Combine(Root, "x64"));
        File.WriteAllText(Path.Combine(Library, "steamapps", "appmanifest_985890.acf"),
            "\"AppState\"\n{\n\t\"appid\"\t\t\"985890\"\n\t\"buildid\"\t\t\"" + buildId + "\"\n}\n");
        File.WriteAllBytes(Path.Combine(Root, "data", "bigfile"), bigfile ?? MakeBigfile().ToCompressed());
        File.WriteAllBytes(Path.Combine(Root, "data", "texture_table"), new byte[] { 1, 2, 3 });
        // Fichiers d'autres mods/outils : ne doivent jamais être touchés.
        File.WriteAllText(Path.Combine(Root, "x64", "SDL2.dll"), "proxy Rage Bots");
        File.WriteAllText(Path.Combine(Root, "x64", "SDL2_real.dll"), "vraie SDL");
        File.WriteAllText(Path.Combine(Root, "x64", "SOR4.exe"), "exe");
        AppRoot = tmp.Sub("LocalAppData", "SOR4ModStudio");
    }

    public string SteamRoot { get; }
    public string Library { get; }
    public string Root { get; }
    public string AppRoot { get; }
    public string Bigfile => Path.Combine(Root, "data", "bigfile");

    public GameInstall Locate() => new GameLocator(new PhysicalFileSystem(), new FakeSteam(SteamRoot)).Locate()!;
}

public class GameLocatorTests
{
    [Fact]
    public void Trouve_le_jeu_dans_une_seconde_bibliotheque_et_lit_le_build()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp, "10813006");
        var locator = new GameLocator(new PhysicalFileSystem(), new FakeSteam(null, Path.Combine(tmp.Path, "absent"), fake.SteamRoot));
        var game = locator.Locate();
        Assert.NotNull(game);
        Assert.Equal(fake.Root, game!.RootPath);
        Assert.Equal("10813006", game.BuildId);
        Assert.Equal(Path.Combine(fake.Root, "data", "bigfile"), game.BigfilePath);
    }

    [Fact]
    public void Registre_prioritaire_et_jeu_absent()
    {
        using var tmp = new TempDir();
        var empty = tmp.Sub("SteamVide");
        Assert.Null(new GameLocator(new PhysicalFileSystem(), new FakeSteam(empty)).Locate());
    }

    [Fact]
    public void Dossier_choisi_a_la_main()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp, "777");
        var g = new GameLocator().FromFolder(fake.Root);
        Assert.Equal("777", g!.BuildId);
        Assert.Null(new GameLocator().FromFolder(tmp.Path));
    }

    [Fact]
    public void Analyse_vdf_avec_chemins_windows()
    {
        string vdf = "\"libraryfolders\"\n{\n\"0\"\n{\n\"path\"\t\t\"C:\\\\Program Files (x86)\\\\Steam\"\n}\n\"1\"\n{\n\"path\"\t\t\"D:\\\\SteamLibrary\"\n}\n}";
        Assert.Equal(new[] { @"C:\Program Files (x86)\Steam", @"D:\SteamLibrary" }, GameLocator.ParseLibraryFolders(vdf));
        Assert.Equal("10813006", GameLocator.ParseBuildId("\"buildid\"\t\t\"10813006\""));
    }
}

public class BackupManagerTests
{
    [Fact]
    public void Sauvegarde_unique_manifeste_et_restauration_verifiee()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        var game = fake.Locate();
        var bm = new BackupManager(Path.Combine(fake.AppRoot, "sauvegardes"));
        string originalSha = FileHash.Sha256File(fake.Bigfile);

        var rec = bm.EnsureBackup(game, "data/bigfile")!;
        Assert.Equal(originalSha, rec.Sha256);
        Assert.True(File.Exists(Path.Combine(fake.AppRoot, "sauvegardes", "12345", BackupManager.ManifestName)));

        File.WriteAllBytes(fake.Bigfile, new byte[] { 9, 9, 9 });
        // Une deuxième demande ne remplace pas la sauvegarde par le fichier modifié.
        Assert.Equal(originalSha, bm.EnsureBackup(game, "data/bigfile")!.Sha256);

        // Fichier ajouté (absent à l'origine) : supprimé à la restauration.
        Assert.Null(bm.EnsureBackup(game, "data/nouveau_fichier"));
        File.WriteAllText(Path.Combine(fake.Root, "data", "nouveau_fichier"), "x");

        var report = bm.RestoreAll(game, useVanillaBigfile: true);
        Assert.Equal(originalSha, FileHash.Sha256File(fake.Bigfile));
        Assert.Contains("data/bigfile", report.Restored);
        Assert.Contains("data/nouveau_fichier", report.Deleted);
        Assert.Equal("proxy Rage Bots", File.ReadAllText(Path.Combine(fake.Root, "x64", "SDL2.dll")));
        Assert.False(File.Exists(fake.Bigfile + AtomicFile.TempSuffix));
    }

    [Fact]
    public void Candidat_jeu_d_origine_laisse_par_un_autre_outil()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        var game = fake.Locate();
        string other = Path.Combine(fake.Root, "data", "bigfile_rep8_18163_backup");
        File.Copy(fake.Bigfile, other);
        File.WriteAllBytes(Path.Combine(fake.Root, "data", "bigfile_casse_backup"), new byte[] { 1, 2 });
        var bm = new BackupManager(Path.Combine(fake.AppRoot, "sauvegardes"));
        var cands = bm.FindVanillaCandidates(game);
        Assert.Equal(2, cands.Count);
        var good = cands.Single(c => c.Path == other);
        Assert.True(good.Readable);
        Assert.False(good.Verified); // build fictif : empreinte inconnue
        Assert.False(cands.Single(c => c.Path != other).Readable);

        string sha = FileHash.Sha256File(other);
        var refv = bm.ImportVanillaReference(game, good);
        Assert.Equal(sha, refv.Sha256);
        Assert.Equal(sha, FileHash.Sha256File(other)); // source intacte
        Assert.NotNull(bm.GetVanillaBigfilePath(game));
    }
}

public class ModLibraryTests
{
    private static string MakeZip(TempDir tmp, string name, Dictionary<string, byte[]> files)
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

    [Fact]
    public void Import_7z_via_SharpCompress()
    {
        using var tmp = new TempDir();
        var lib = new ModLibrary(tmp.Sub("mods"));
        var info = lib.ImportArchive(Path.Combine(AppContext.BaseDirectory, "Fixtures", "mod_test.7z"), "Mod 7z");
        var f = Assert.Single(info.Files);
        Assert.Equal("data/texture_table02", f.GameRelativePath);
        Assert.Equal(new byte[] { 1, 2 }, File.ReadAllBytes(lib.FilePath(info.Id, f.GameRelativePath)));
        Assert.Contains(info.IgnoredFiles, x => x.EndsWith("LISEZMOI.txt"));
    }

    [Theory]
    [InlineData("bigfile", "data/bigfile", ModFileKind.Bigfile)]
    [InlineData("MonMod/Streets of Rage 4/data/bigfile", "data/bigfile", ModFileKind.Bigfile)]
    [InlineData("texture_table02", "data/texture_table02", ModFileKind.TextureTable)]
    [InlineData("pack/textures08", "data/textures08", ModFileKind.Textures)]
    [InlineData("data/music/stage1.bnk", "data/music/stage1.bnk", ModFileKind.DataFile)]
    [InlineData("readme.txt", null, ModFileKind.DataFile)]
    [InlineData("x64/SDL2.dll", "x64/SDL2.dll", ModFileKind.ExeDirFile)]
    [InlineData("ragebots/SoR4Bots.ini", "x64/SoR4Bots.ini", ModFileKind.ExeDirFile)]
    [InlineData("autre.dll", null, ModFileKind.DataFile)]
    [InlineData("data/../x64/evil.dll", null, ModFileKind.DataFile)]
    public void Classement_des_fichiers_d_archive(string archivePath, string? expected, ModFileKind kind)
    {
        var (gp, k) = ModLibrary.Classify(archivePath);
        Assert.Equal(expected, gp);
        Assert.Equal(kind, k);
    }

    [Fact]
    public void Import_zip_et_compatibilite()
    {
        using var tmp = new TempDir();
        var lib = new ModLibrary(tmp.Sub("mods"));
        var modBf = FakeGame.MakeBigfile(hp: 200);
        string zip = MakeZip(tmp, "Super Mod.zip", new()
        {
            ["Super Mod/data/bigfile"] = modBf.ToCompressed(),
            ["Super Mod/data/texture_table"] = new byte[] { 4, 5 },
            ["Super Mod/LISEZMOI.txt"] = new byte[] { 65 },
        });
        var info = lib.ImportZip(zip, gameBuild: "12345");
        Assert.True(info.HasBigfile);
        Assert.Equal(2, info.Files.Count);
        Assert.Contains("Super Mod/LISEZMOI.txt", info.IgnoredFiles);
        Assert.Single(lib.List());

        var compat = ModLibrary.CheckCompatibility(lib.FilePath(info.Id, "data/bigfile"), FakeGame.MakeBigfile());
        Assert.True(compat.LooksCompatible);
        var reference = FakeGame.MakeBigfile();
        reference.Entries.Add(new BigfileEntry("LevelData", "niveau_inconnu", new byte[0]));
        Assert.Equal(1, ModLibrary.CheckCompatibility(lib.FilePath(info.Id, "data/bigfile"), reference).MissingEntries);

        Assert.Throws<NotSupportedException>(() => lib.ImportArchive(Path.Combine(tmp.Path, "a.exe")));
        string empty = MakeZip(tmp, "vide.zip", new() { ["readme.txt"] = new byte[] { 1 } });
        Assert.Throws<InvalidDataException>(() => lib.ImportZip(empty));
    }
}

public class ModStudioTests
{
    [Fact]
    public void Reglages_mod_et_retour_au_jeu_d_origine_sur_faux_jeu()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        var game = fake.Locate();
        string originalSha = FileHash.Sha256File(fake.Bigfile);
        var studio = new ModStudio(game, new AppPaths(fake.AppRoot), () => false);
        Assert.Equal(GameState.Unknown, studio.DetectState());

        var chars = studio.ReadPlayables();
        Assert.Equal(3, chars.Count); // axel, roo, zan (shivaultra exclu)

        var s = new TweakSettings { HealthMultiplier = 2.0, ZanKeepsRealWeapons = true };
        foreach (var c in chars) s.CanPickupWeapons[c.EntryName] = true;
        var res = studio.ApplySettings(s);
        Assert.Equal(GameState.ModifiedByStudio, studio.DetectState());
        var written = CharacterCatalog.Read(Bigfile.Load(fake.Bigfile));
        Assert.All(written, c => { Assert.Equal(200, c.MaxHealth); Assert.True(c.CanPickupWeapons); Assert.Equal("", c.WeaponReplacement); });
        // Réappliquer part de la base, pas du fichier déjà modifié (pas de 400).
        studio.ApplySettings(s);
        Assert.All(CharacterCatalog.Read(Bigfile.Load(fake.Bigfile)), c => Assert.Equal(200, c.MaxHealth));
        var galsia = Bigfile.Load(fake.Bigfile).Find("CharacterData", "characters/enemies/galsia")!;
        Assert.Equal(30, ScaledInt.ReadField(ProtoMessage.Parse(galsia.Payload), 9));

        // Réglages écrits par une version précédente (révision 0) : signalés, puis à jour après réécriture.
        Assert.False(studio.SettingsOutdated);
        studio.State.SettingsEngineRevision = 0;
        Assert.True(studio.SettingsOutdated);
        studio.ApplySettings(studio.State.Settings);
        Assert.False(studio.SettingsOutdated);
        Assert.Equal(ModStudio.TweakEngineRevision, studio.State.SettingsEngineRevision);

        // Mod avec bigfile + texture : réglages appliqués par-dessus le mod.
        string zip = Path.Combine(tmp.Path, "mod.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            using (var e = z.CreateEntry("data/bigfile").Open()) e.Write(FakeGame.MakeBigfile(hp: 120).ToCompressed());
            using (var e = z.CreateEntry("data/texture_table").Open()) e.Write(new byte[] { 7, 7 });
            using (var e = z.CreateEntry("data/sons/nouveau.bnk").Open()) e.Write(new byte[] { 8 });
        }
        var mod = studio.Mods.ImportZip(zip, "Mod test", game.BuildId);
        studio.ActivateMod(mod.Id);
        Assert.All(CharacterCatalog.Read(Bigfile.Load(fake.Bigfile)), c => Assert.Equal(240, c.MaxHealth));
        Assert.Equal(new byte[] { 7, 7 }, File.ReadAllBytes(Path.Combine(fake.Root, "data", "texture_table")));
        Assert.True(File.Exists(Path.Combine(fake.Root, "data", "sons", "nouveau.bnk")));

        Assert.True(studio.IsActive(mod.Id));
        studio.DeactivateMod(mod.Id);
        Assert.Equal(new byte[] { 1, 2, 3 }, File.ReadAllBytes(Path.Combine(fake.Root, "data", "texture_table")));
        Assert.False(File.Exists(Path.Combine(fake.Root, "data", "sons", "nouveau.bnk")));
        Assert.All(CharacterCatalog.Read(Bigfile.Load(fake.Bigfile)), c => Assert.Equal(200, c.MaxHealth));

        studio.RestoreOriginal();
        Assert.Equal(originalSha, FileHash.Sha256File(fake.Bigfile));
        Assert.Equal("proxy Rage Bots", File.ReadAllText(Path.Combine(fake.Root, "x64", "SDL2.dll")));
        Assert.True(new ModStudio(game, new AppPaths(fake.AppRoot), () => false).State.Settings.IsNeutral);
    }

    [Fact]
    public void Mod_Rage_Bots_dll_sauvegardees_et_ini_utilisateur_conserve()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        string ini = Path.Combine(fake.Root, "x64", "SoR4Bots.ini");
        File.WriteAllText(ini, "[Bots]\r\nP2Bot=1\r\n");
        string bigSha = FileHash.Sha256File(fake.Bigfile);
        string zip = Path.Combine(tmp.Path, "ragebots.zip");
        using (var z = ZipFile.Open(zip, ZipArchiveMode.Create))
        {
            foreach (var (n, c) in new[] { ("SDL2.dll", "nouveau proxy"), ("SDL2_real.dll", "sdl"), ("SoR4Bots.ini", "[Bots]\r\nP2Bot=0\r\n"), ("README.txt", "doc") })
                using (var w = new StreamWriter(z.CreateEntry(n).Open())) w.Write(c);
        }
        var studio = new ModStudio(fake.Locate(), new AppPaths(fake.AppRoot), () => false);
        var mod = studio.Mods.ImportArchive(zip, "Rage Bots");
        Assert.False(mod.HasBigfile);
        studio.ActivateMod(mod.Id);
        Assert.Equal("nouveau proxy", File.ReadAllText(Path.Combine(fake.Root, "x64", "SDL2.dll")));
        Assert.Equal("[Bots]\r\nP2Bot=1\r\n", File.ReadAllText(ini));
        Assert.Equal(bigSha, FileHash.Sha256File(fake.Bigfile)); // pas de bigfile dans ce mod : jeu intact
        studio.UninstallMod(mod.Id);
        Assert.Equal("proxy Rage Bots", File.ReadAllText(Path.Combine(fake.Root, "x64", "SDL2.dll")));
        Assert.Empty(studio.Mods.List());
    }

    [Fact]
    public void Refus_d_ecrire_si_le_jeu_tourne()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        string sha = FileHash.Sha256File(fake.Bigfile);
        var studio = new ModStudio(fake.Locate(), new AppPaths(fake.AppRoot), () => true);
        Assert.Throws<GameRunningException>(() => studio.ApplySettings(new TweakSettings { HealthMultiplier = 2 }));
        Assert.Equal(sha, FileHash.Sha256File(fake.Bigfile));
    }

    [SampleFact]
    public void Jeu_reel_vanilla_detecte_original_puis_modifie_puis_restaure()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp, "10813006", File.ReadAllBytes(Samples.Require("bigfile.vanilla")));
        var studio = new ModStudio(fake.Locate(), new AppPaths(fake.AppRoot), () => false);
        Assert.Equal(GameState.Original, studio.DetectState());
        var bf = studio.LoadBase();
        studio.ApplySettings(TweakSettings.WeaponsForAll(bf));
        Assert.Equal(GameState.ModifiedByStudio, studio.DetectState());
        Assert.All(CharacterCatalog.Read(Bigfile.Load(fake.Bigfile)), c => Assert.True(c.CanPickupWeapons));
        Assert.NotNull(studio.Backups.LoadManifest(studio.Game).Vanilla); // sauvegarde reconnue comme jeu d'origine
        studio.RestoreOriginal();
        Assert.Equal(GameState.Original, studio.DetectState());
    }

    [SampleFact("bigfile.vanilla", "bigfile.current")]
    public void Jeu_reel_modifie_par_un_autre_outil_et_reference_d_origine()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp, "10813006", File.ReadAllBytes(Samples.Require("bigfile.current")));
        File.Copy(Samples.Require("bigfile.vanilla"), Path.Combine(fake.Root, "data", "bigfile_rep8_18163_backup"));
        var studio = new ModStudio(fake.Locate(), new AppPaths(fake.AppRoot), () => false);
        Assert.Equal(GameState.ModifiedByOtherTool, studio.DetectState());
        var cand = Assert.Single(studio.Backups.FindVanillaCandidates(studio.Game));
        Assert.True(cand.Verified);
        studio.Backups.ImportVanillaReference(studio.Game, cand);
        studio.State.Base = BaseChoice.Vanilla;
        studio.ApplySettings(new TweakSettings { HealthMultiplier = 1.5 });
        // Base = jeu d'origine : les 418 changements du mod tiers ne sont plus là, seule la vie change.
        var written = Bigfile.Load(fake.Bigfile);
        var vanilla = Samples.Vanilla();
        int diff = written.Entries.Zip(vanilla.Entries).Count(p => !p.First.Payload.AsSpan().SequenceEqual(p.Second.Payload));
        Assert.Equal(21, diff);
        studio.RestoreOriginal();
        Assert.Equal(cand.Sha256, FileHash.Sha256File(fake.Bigfile));
        Assert.True(File.Exists(Path.Combine(fake.Root, "data", "bigfile_rep8_18163_backup")));
    }
}
