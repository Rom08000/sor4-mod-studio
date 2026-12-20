using System.Text;
using Sor4.Core.Formats;
using Sor4.Core.Game;
using Sor4.Core.Players;
using Sor4.Core.Tweaks;

namespace Sor4.Core.Tests;

public class IniDocumentTests
{
    private static byte[] Fixture() => File.ReadAllBytes(Path.Combine(AppContext.BaseDirectory, "Fixtures", "SoR4Bots.ini"));

    [Fact]
    public void Aller_retour_identique_sans_modification()
    {
        byte[] original = Fixture();
        Assert.Contains((byte)'\r', original); // le vrai fichier est en CRLF
        Assert.Equal(original, IniDocument.Parse(original).ToBytes());
    }

    [Fact]
    public void Modifier_une_cle_ne_change_que_sa_ligne()
    {
        byte[] original = Fixture();
        var doc = IniDocument.Parse(original);
        Assert.Equal("Shiva", doc.Get("Bots", "P2Character"));
        Assert.Equal(1, doc.GetInt("Brain", "BotSkill"));
        Assert.True(doc.Set("Bots", "P2Character", "Axel_SOR3"));
        Assert.False(doc.Set("Brain", "BotSkill", 1)); // même valeur : aucun changement
        string before = Encoding.UTF8.GetString(original);
        string after = Encoding.UTF8.GetString(doc.ToBytes());
        var lb = before.Split("\r\n");
        var la = after.Split("\r\n");
        Assert.Equal(lb.Length, la.Length);
        var diff = Enumerable.Range(0, lb.Length).Where(i => lb[i] != la[i]).ToList();
        var i0 = Assert.Single(diff);
        Assert.Equal("P2Character=Shiva", lb[i0]);
        Assert.Equal("P2Character=Axel_SOR3", la[i0]);
    }

    [Fact]
    public void Cle_absente_ajoutee_en_fin_de_section_et_commentaires_conserves()
    {
        string text = "; commentaire\n[Bots]\nP2Bot=0 \n\n[Brain]\nX = 1\n";
        var doc = IniDocument.Parse(Encoding.UTF8.GetBytes(text));
        doc.Set("Bots", "P3Bot", true);
        doc.Set("Brain", "X", 2);
        doc.Set("Nouvelle", "K", "v");
        Assert.Equal("; commentaire\n[Bots]\nP2Bot=0 \nP3Bot=1\n\n[Brain]\nX = 2\n\n[Nouvelle]\nK=v\n", Encoding.UTF8.GetString(doc.ToBytes()));
    }

    [Fact]
    public void RageBots_lecture_et_ecriture_des_joueurs()
    {
        var cfg = new RageBotsConfig(IniDocument.Parse(Fixture()));
        Assert.False(cfg.IsBot(2));
        Assert.Equal("Adam", cfg.Character(4));
        Assert.Equal(4, cfg.Color(3));
        Assert.Equal("Normal", cfg.Aggression(2));
        Assert.True(cfg.UsePickups);
        Assert.Equal(75, cfg.FoodLifePercent);
        var players = new List<PlayerSetup>
        {
            new() { Number = 1 },
            new() { Number = 2, Kind = PlayerKind.Bot, CharacterEntry = "characters/sor3_playables/chrsor3zan", Color = 2 },
            new() { Number = 3, Kind = PlayerKind.Human },
        };
        Assert.Empty(cfg.ApplyPlayers(players));
        cfg.UsePickups = false;
        var back = new RageBotsConfig(IniDocument.Parse(cfg.Doc.ToBytes()));
        Assert.True(back.IsBot(2));
        Assert.Equal("DrZan_SOR3", back.Character(2));
        Assert.Equal(2, back.Color(2));
        Assert.False(back.IsBot(3));
        Assert.False(back.UsePickups);
        var gap = cfg.ApplyPlayers(new[] { new PlayerSetup { Number = 2 }, new PlayerSetup { Number = 3, Kind = PlayerKind.Bot, Color = 0 } });
        Assert.Single(gap);
        Assert.Equal("Default", cfg.Doc.Get("Bots", "P3Color"));
        var filled = new List<PlayerSetup> { new() { Number = 2 } };
        back.FillPlayers(filled);
        Assert.Equal(PlayerKind.Bot, filled[0].Kind);
        Assert.Equal("characters/sor3_playables/chrsor3zan", filled[0].CharacterEntry);
    }
}

public class PlayerPlannerTests
{
    private const string Axel = "characters/sor4_playables/chrsor4axel";
    private const string Roo = "characters/sor3_playables/chrsor3roo";

    [Fact]
    public void Conflit_meme_personnage_le_plus_petit_numero_gagne()
    {
        var plan = PlayerPlanner.Resolve(new[]
        {
            new PlayerSetup { Number = 3, CharacterEntry = Axel, HealthMultiplier = 3, CanPickupWeapons = false },
            new PlayerSetup { Number = 1, CharacterEntry = Axel, HealthMultiplier = 1.5, CanPickupWeapons = true },
            new PlayerSetup { Number = 2, CharacterEntry = Roo, HealthMultiplier = 2, CanPickupWeapons = true },
            new PlayerSetup { Number = 4, CharacterEntry = Roo, HealthMultiplier = 2, CanPickupWeapons = true }, // identique : pas d'avertissement
        });
        Assert.Equal(1.5, plan.PerCharacter[Axel].HealthMultiplier);
        Assert.True(plan.PerCharacter[Axel].CanPickupWeapons);
        Assert.Equal(1, plan.PerCharacter[Axel].DecidedBy);
        Assert.Equal(2, plan.PerCharacter[Roo].DecidedBy);
        var w = Assert.Single(plan.Warnings);
        Assert.Contains("J3", w);
        Assert.Contains("J1", w);
    }

    [Fact]
    public void Joueur_desactive_ignore()
    {
        var plan = PlayerPlanner.Resolve(new[]
        {
            new PlayerSetup { Number = 1, CharacterEntry = Axel, Enabled = false, HealthMultiplier = 3 },
            new PlayerSetup { Number = 2, CharacterEntry = Axel, HealthMultiplier = 2 },
        });
        Assert.Equal(2, plan.PerCharacter[Axel].HealthMultiplier);
        Assert.Empty(plan.Warnings);
    }

    [Fact]
    public void Roster_couvre_les_21_jouables_du_catalogue()
    {
        Assert.Equal(21, Roster.All.Count);
        Assert.Equal(21, Roster.All.Select(r => r.EntryName).Distinct().Count());
        Assert.All(Roster.All, r => Assert.True(CharacterCatalog.IsPlayable(new BigfileEntry("CharacterData", r.EntryName, Array.Empty<byte>())), r.EntryName));
    }

    [SampleFact]
    public void Roster_correspond_aux_entrees_du_jeu()
    {
        var names = CharacterCatalog.Playables(Samples.Vanilla()).Select(e => e.Name).ToHashSet();
        Assert.Equal(names, Roster.All.Select(r => r.EntryName).ToHashSet());
    }

    [Fact]
    public void Appliquer_les_joueurs_sur_faux_jeu_avec_Rage_Bots()
    {
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp);
        string ini = Path.Combine(fake.Root, "x64", "SoR4Bots.ini");
        File.Copy(Path.Combine(AppContext.BaseDirectory, "Fixtures", "SoR4Bots.ini"), ini);
        string iniSha = FileHash.Sha256File(ini);
        var studio = new ModStudio(fake.Locate(), new AppPaths(fake.AppRoot), () => false);
        var players = new List<PlayerSetup>
        {
            new() { Number = 1, CharacterEntry = Axel, HealthMultiplier = 2, CanPickupWeapons = true },
            new() { Number = 2, Kind = PlayerKind.Bot, CharacterEntry = Roo, HealthMultiplier = 0.5, CanPickupWeapons = true },
        };
        var plan = studio.ApplyPlayers(players, editBrain: b => b.BotSkill = 2);
        Assert.Empty(plan.Warnings);
        var chars = CharacterCatalog.Read(Bigfile.Load(fake.Bigfile)).ToDictionary(c => c.EntryName);
        Assert.Equal(200, chars[Axel].MaxHealth);
        Assert.Equal(50, chars[Roo].MaxHealth);
        Assert.True(chars[Roo].CanPickupWeapons);
        Assert.Equal(100, chars["characters/sor3_playables/chrsor3zan"].MaxHealth);
        var cfg = RageBotsConfig.Load(studio.Game)!;
        Assert.True(cfg.IsBot(2));
        Assert.Equal("Roo_SOR3", cfg.Character(2));
        Assert.Equal(2, cfg.BotSkill);
        Assert.Equal("proxy Rage Bots", File.ReadAllText(Path.Combine(fake.Root, "x64", "SDL2.dll")));
        // La restauration remet aussi l'INI d'origine.
        studio.RestoreOriginal();
        Assert.Equal(iniSha, FileHash.Sha256File(ini));
    }
}
