using Sor4.Core.Formats;
using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Tweaks;

namespace Sor4.Core.Tests;

public class CustomLevelTests
{
    private const string L11 = "levels/main_campaign/lvl_stage1_1", L13 = "levels/main_campaign/lvl_stage1_3", L12 = "levels/main_campaign/lvl_stage1_2";
    private const string Galsia = "characters/sor4_enemies/galsia/chrsor4_l0_galsia";

    private static (int spawns, int placed) Count(Bigfile bf, string name) => LevelBuilder.CountEnemies(ProtoMessage.Parse(bf.Find("LevelData", name)!.Payload));
    private static List<string> Chars(Bigfile bf, string name) => LevelBuilder.CharacterRefs(ProtoMessage.Parse(bf.Find("LevelData", name)!.Payload)).ToList();

    [SampleFact]
    public void Catalog_lists_bases_enemies_and_existing_bosses()
    {
        var bf = Samples.Vanilla();
        var bases = LevelBuilder.Bases(bf, p => p);
        Assert.Equal(43, bases.Count);
        Assert.True(bases.Single(b => b.Path == L13).HasBoss);
        Assert.False(bases.Single(b => b.Path == L11).HasBoss);
        Assert.True(bases.Single(b => b.Path == L11).Spawns > 30);
        var kinds = LevelBuilder.EnemyKinds(bf);
        Assert.Contains(kinds, k => k.Path == Galsia && k.Label == "Galsia");
        Assert.DoesNotContain(kinds, k => LevelBuilder.IsBoss(k.Path) || k.Path.Contains("survival"));
        var chars = bf.OfType("CharacterData").Select(e => e.Name).ToHashSet();
        Assert.All(LevelBuilder.Bosses, b => Assert.Contains(b.Path, chars));
    }

    [SampleFact]
    public void Builds_stages_with_chosen_enemies_count_and_boss_then_plays_them_in_a_story()
    {
        var bf = Bigfile.ParseRaw(Samples.VanillaRaw());
        int before = bf.Entries.Count;
        var vanilla11 = bf.Find("LevelData", L11)!.Payload.ToArray();
        var (s11, p11) = Count(bf, L11);
        var lv = new CustomLevel
        {
            Id = "test0001", Name = "Essai", Stages = { L11, L12, L13 }, EnemyFactor = 2,
            Enemies = { "characters/sor4_enemies/donovan/chrsor4_l0_donovan" }, Boss = "characters/sor4_enemies/shiva/chrsor4shivasurvival",
        };
        var story = new CustomStory { Name = "Mes niveaux", Chapters = { lv.StagePaths().ToList() } };
        var report = TweakEngine.Apply(bf, new TweakSettings { Levels = { lv }, Story = story });
        Assert.Equal(3, report.ChangedByTweak["niveaux"].Count);

        var re = Bigfile.ParseRaw(bf.ToRaw());
        Assert.Equal(before + 3, re.Entries.Count);
        Assert.True(vanilla11.AsSpan().SequenceEqual(re.Find("LevelData", L11)!.Payload)); // l'original ne change pas
        var e1 = lv.StagePath(0);
        Assert.Equal((s11 * 2, p11), Count(re, e1));
        Assert.All(Chars(re, e1).Where(LevelBuilder.IsEnemy), c => Assert.Equal("characters/sor4_enemies/donovan/chrsor4_l0_donovan", c));
        // Le décor reste celui du niveau d'origine.
        Assert.Equal(ProtoMessage.Parse(vanilla11).GetMessage(1)!.Get(1)!.String, ProtoMessage.Parse(re.Find("LevelData", e1)!.Payload).GetMessage(1)!.Get(1)!.String);
        // Dernière étape (arène de Diva) : Diva remplacée par Shiva, plus aucune Diva.
        var last = Chars(re, lv.StagePath(2));
        Assert.DoesNotContain(last, c => c.Contains("/diva/"));
        Assert.Contains("characters/sor4_enemies/shiva/chrsor4shivasurvival", last);
        // L'histoire joue les 3 étapes.
        Assert.Equal(lv.StagePaths(), StoryCampaign.ReadCustomChapters(re)[0]);
    }

    [SampleFact]
    public void Adds_the_boss_to_the_last_wave_when_the_map_has_none_and_halves_enemies()
    {
        var bf = Bigfile.ParseRaw(Samples.VanillaRaw());
        var (s11, p11) = Count(bf, L11);
        var lv = new CustomLevel { Id = "test0002", Name = "Court", Stages = { L11 }, EnemyFactor = 0.5, Boss = "characters/sor4_enemies/diva/chrsor4diva_survival" };
        LevelBuilder.Write(bf, new[] { lv });
        var (s, p) = Count(bf, lv.StagePath(0));
        Assert.InRange(s, s11 / 2 - 6, s11 / 2 + 6);
        Assert.Equal(p11, p);
        Assert.Single(Chars(bf, lv.StagePath(0)), c => c == "characters/sor4_enemies/diva/chrsor4diva_survival");
        // Réécrire remplace l'étape au lieu de l'ajouter deux fois.
        int n = bf.Entries.Count;
        LevelBuilder.Write(bf, new[] { lv });
        Assert.Equal(n, bf.Entries.Count);
    }

    [SampleFact]
    public void Enemy_labels_are_readable()
    {
        Assert.Equal("Signal jaune", LevelBuilder.EnemyLabel("characters/sor4_enemies/signal/chrsor4_l0_signal_y"));
        Assert.Equal("Grab", LevelBuilder.EnemyLabel("characters/sor4_enemies/cop/chrsor4cop_l6_grab"));
        Assert.Equal("Jack (SOR2)", LevelBuilder.EnemyLabel("characters/sor2_enemies/chrsor2jack"));
    }
}
