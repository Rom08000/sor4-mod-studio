using Sor4.Core.Formats;
using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Survival;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class GenerationTests
{
    private const string Galsia = "characters/sor4_enemies/galsia/chrsor4_l0_galsia";

    private static NewMapSpec Wide(int stops, int width)
    {
        var s = new NewMapSpec { WidthPx = width, HeightPx = MapImage.StandardHeight };
        for (int i = 0; i < stops; i++) s.Stops.Add(new MapStop { Enemies = { new() { Character = Galsia, Count = 5 } } });
        NewMapBuilder.Spread(s);
        return s;
    }

    [Fact]
    public void Long_maps_get_relay_stops_so_the_walk_without_enemies_stays_short()
    {
        var s = Wide(3, 18410);   // la carte « Docks » de l'essai : 3 étapes sur 184 unités
        int added = NewMapBuilder.Densify(s);
        Assert.True(added >= 2, $"ajoutées : {added}");
        Assert.True(s.Stops.Count >= NewMapBuilder.MinStops);
        var xs = s.Stops.Select(st => NewMapBuilder.StopX(s, st)).OrderBy(x => x).ToList();
        for (int i = 1; i < xs.Count; i++) Assert.InRange(xs[i] - xs[i - 1] - NewMapBuilder.ArenaWidth, 2, NewMapBuilder.MaxWalkGap);
        Assert.All(s.Stops, st => Assert.True(st.Total > 0));
        NewMapBuilder.Validate(s, _ => true);
    }

    [Fact]
    public void Short_maps_are_left_alone()
    {
        var s = Wide(2, NewMapBuilder.WidthFor(2));
        Assert.Equal(0, NewMapBuilder.Densify(s));
        Assert.Equal(2, s.Stops.Count);
    }

    [Fact]
    public void Mixed_loot_varies_and_is_mostly_apples_and_money_like_the_game()
    {
        var s = Wide(1, 8000);
        s.Seed = 1234;
        var counts = new Dictionary<string, int>();
        for (int i = 0; i < 200; i++)
            foreach (var it in NewMapBuilder.DrawLoot(s, i, new MapStop { Loot = CrateLoot.Mix }, 4))
                counts[it] = counts.GetValueOrDefault(it) + 1;
        int total = counts.Values.Sum();
        Assert.Equal(4, counts.Count);
        Assert.InRange(counts["objects/pickup_chicken"] / (double)total, 0.08, 0.30);
        Assert.True(counts["objects/pickup_apple"] > counts["objects/pickup_chicken"]);
        // Jamais deux fois le même objet de suite dans une étape.
        var one = NewMapBuilder.DrawLoot(s, 0, new MapStop { Loot = CrateLoot.Mix }, 8);
        for (int i = 1; i < one.Count; i++) Assert.NotEqual(one[i - 1], one[i]);
        // Même niveau, même étape : même butin (pas de surprise d'une application à l'autre).
        Assert.Equal(one, NewMapBuilder.DrawLoot(s, 0, new MapStop { Loot = CrateLoot.Mix }, 8));
    }

    private static List<EnemyKind> Kinds() => new[]
    {
        "galsia/chrsor4_l0_galsia", "galsia/chrsor4_l3_bt", "galsia/chrsor4_l6_garam", "donovan/chrsor4_l0_donovan", "donovan/chrsor4_l2_gudden",
        "signal/chrsor4_l0_signal_y", "dylan/chrsor4_l0_dylan", "cop/chrsor4cop_l0_cop", "sugar/chrsor4sugar_l0_sugar",
        "diamond/chrsor4_l0_diamond", "raven/chrsor4raven_l0_raven", "gold/chrsor4_l0_gold", "victoria/chrsor4victoria_l1_victoria",
        "karate/chrsor4karate_l0_masa", "karate/chrsor4karate_l7_tiger", "bigben/chrsor4bigben_l0_bigben", "koobo/chrsor4baabo", "elite/chrsor4_l0_elite",
    }.Select(p => new EnemyKind("characters/sor4_enemies/" + p, p, "SOR4")).ToList();

    [Fact]
    public void Generated_story_goes_crescendo_with_a_boss_per_level()
    {
        var r = new StoryRequest { Levels = 8, Difficulty = 1, Volume = 1, Seed = 42 };
        var levels = StoryGenerator.Generate(r, Kinds(), StoryGenerator.DefaultIdeas(r));
        Assert.Equal(8, levels.Count);
        Assert.Equal(8, levels.Select(l => l.Name).Distinct().Count());
        double Strength(CustomLevel l) => l.Map!.Stops.SelectMany(s => s.Enemies).Where(e => !LevelBuilder.IsBoss(e.Character) && !e.Character.EndsWith("koobo"))
            .Sum(e => e.Count * (1 + StoryGenerator.FamilyRank(e.Character) / 4.0 + StoryGenerator.Variant(e.Character) / 8.0));
        Assert.True(Strength(levels[^1]) > Strength(levels[0]) * 1.8, $"{Strength(levels[0])} → {Strength(levels[^1])}");
        Assert.True(levels[^1].Map!.Stops.Count >= levels[0].Map!.Stops.Count);
        var bosses = new List<string>();
        foreach (var l in levels)
        {
            Assert.True(l.Map!.Stops.Count >= NewMapBuilder.MinStops);
            var last = l.Map.Stops[^1];
            // Adversaire de fin : un seul, dans la dernière étape, absent des étapes précédentes ; sa mort termine le niveau.
            var boss = last.Enemies.Single(e => e.Character == l.Map.FinalBoss);
            Assert.Equal(1, boss.Count);
            Assert.Contains(StoryGenerator.FinalOpponents, f => f.Path == boss.Character);
            Assert.DoesNotContain(l.Map.Stops.Take(l.Map.Stops.Count - 1).SelectMany(s => s.Enemies), e => e.Character == boss.Character);
            Assert.Equal(boss.Character, NewMapBuilder.FinalBossOf(l.Map));
            bosses.Add(boss.Character);
            NewMapBuilder.Validate(l.Map, _ => true);
            Assert.Equal(0, NewMapBuilder.Densify(l.Map.Clone()) > 1 ? 1 : 0); // déjà bien réparti
        }
        Assert.Equal(bosses.Count, bosses.Distinct().Count());
        // Crescendo des adversaires de fin : des ennemis coriaces au début, les boss les plus durs à la fin.
        int Force(string p) => StoryGenerator.FinalOpponents.First(f => f.Path == p).Strength;
        Assert.True(Force(bosses[0]) <= 260, bosses[0]);
        Assert.True(Force(bosses[^1]) >= 560, bosses[^1]);
        for (int i = 1; i < bosses.Count; i++) Assert.True(Force(bosses[i]) >= Force(bosses[i - 1]) - 60, $"{bosses[i - 1]} → {bosses[i]}");
        // Le premier niveau ne présente que les familles de début de jeu.
        Assert.All(levels[0].Map!.Stops.SelectMany(s => s.Enemies).Where(e => !LevelBuilder.IsBoss(e.Character) && !LevelBuilder.Bosses.Any(b => b.Path == e.Character)),
            e => Assert.True(StoryGenerator.FamilyRank(e.Character) <= 2.5, e.Character));
        Assert.Equal(8, StoryGenerator.Chapters(levels).Count);
    }

    [Fact]
    public void Ai_design_is_checked_against_the_game_lists()
    {
        var r = new StoryRequest { Levels = 3, Seed = 1 };
        string json = "Voici : {\"title\":\"Nuit rouge\",\"levels\":[{\"name\":\"Quai 9\",\"scene\":\"docks\",\"families\":[\"galsia\",\"ninja\",\"COP\"],\"boss\":\"diva\"},{\"name\":\"\",\"families\":[]}]}";
        var (title, ideas) = StoryGenerator.ParseDesign(json, r);
        Assert.Equal("Nuit rouge", title);
        Assert.Equal(3, ideas.Count);
        Assert.Equal(new[] { "galsia", "cop" }, ideas[0].Families);
        Assert.Equal(LevelBuilder.Bosses[0].Path, ideas[0].Boss);
        Assert.False(string.IsNullOrEmpty(ideas[1].Name));
        Assert.NotEmpty(ideas[2].Families);
        // Personnages nommés et adversaire de fin ordinaire (non boss) reconnus à leur nom.
        var (_, more) = StoryGenerator.ParseDesign("{\"levels\":[{\"name\":\"A\",\"families\":[\"nora\"],\"characters\":[\"Electra\",\"Inconnu\"],\"boss\":\"Goro\"}]}", r);
        Assert.Equal(new[] { "characters/sor4_enemies/nora/chrsor4electra" }, more[0].Characters);
        Assert.Equal("characters/sor4_enemies/karate/chrsor4karate_l3_goro", more[0].Boss);
    }

    [SampleFact]
    public void Enemies_change_from_one_stop_to_the_next()
    {
        var kinds = LevelBuilder.EnemyKinds(Samples.Vanilla());
        var r = new StoryRequest { Levels = 6, Difficulty = 1, Seed = 3 };
        var levels = StoryGenerator.Generate(r, kinds, StoryGenerator.DefaultIdeas(r));
        // Dans les niveaux avancés, deux étapes qui se suivent n'ont jamais exactement les mêmes ennemis.
        foreach (var l in levels.Skip(levels.Count / 2))
        {
            for (int k = 1; k < l.Map!.Stops.Count; k++)
                Assert.False(l.Map.Stops[k].Enemies.Select(e => e.Character).ToHashSet().SetEquals(l.Map.Stops[k - 1].Enemies.Select(e => e.Character)), $"{l.Name} étape {k + 1}");
            Assert.True(l.Map.Stops.SelectMany(st => st.Enemies).Select(e => e.Character).Distinct().Count() >= 8, l.Name);
        }
    }

    [Fact]
    public void Random_level_goes_crescendo_and_ends_with_a_final_opponent()
    {
        var kinds = Kinds();
        for (int seed = 1; seed <= 20; seed++)
        {
            var spec = new NewMapSpec();
            for (int k = 0; k < 6; k++) spec.Stops.Add(new MapStop());
            StoryGenerator.RandomizeLevel(spec, kinds, new Random(seed));
            foreach (var st in spec.Stops)
            {
                Assert.InRange(st.Total, 2, 31);
                Assert.InRange(st.Crates, 0, NewMapBuilder.MaxCrates);
                Assert.Contains(NewMapBuilder.CrateKinds, c => c.Path == st.CrateKind);
                Assert.All(st.Enemies, e => Assert.True(e.Count >= 1));
            }
            // Début : familles faibles seulement ; fin : l'adversaire de fin, seul de son espèce.
            Assert.All(spec.Stops[0].Enemies, e => Assert.True(StoryGenerator.FamilyRank(e.Character) <= 1.5, e.Character));
            Assert.Equal(spec.FinalBoss, NewMapBuilder.FinalBossOf(spec));
            Assert.Single(spec.Stops[^1].Enemies, e => e.Character == spec.FinalBoss);
            Assert.DoesNotContain(spec.Stops.Take(5).SelectMany(st => st.Enemies), e => e.Character == spec.FinalBoss);
            Assert.True(spec.Stops[^1].Total > spec.Stops[0].Total, $"{spec.Stops[0].Total} → {spec.Stops[^1].Total}");
        }
        // Une étape seule : un boss déjà présent est gardé.
        var one = new MapStop { Enemies = { new StopEnemy { Character = LevelBuilder.Bosses[0].Path, Count = 1 } } };
        StoryGenerator.RandomizeStop(one, 1, kinds, new Random(3));
        Assert.Contains(one.Enemies, e => e.Character == LevelBuilder.Bosses[0].Path);
        Assert.True(one.Enemies.Count >= 2);
    }

    [Fact]
    public void Last_stop_reaches_the_map_end_when_a_boss_ends_the_level()
    {
        var spec = new NewMapSpec { WidthPx = 18400 };
        for (int k = 0; k < 5; k++) spec.Stops.Add(new MapStop { Position = k / 4.0, Enemies = { new StopEnemy { Character = "characters/sor4_enemies/galsia/chrsor4galsia", Count = 2 } } });
        double withExit = NewMapBuilder.StopX(spec, spec.Stops[^1]);
        Assert.True(NewMapBuilder.Right(spec) - (withExit + NewMapBuilder.ArenaWidth) >= 20, "place libre pour le portail");
        spec.Stops[^1].Enemies.Add(new StopEnemy { Character = LevelBuilder.Bosses[0].Path, Count = 1 });
        double withBoss = NewMapBuilder.StopX(spec, spec.Stops[^1]);
        Assert.InRange(NewMapBuilder.Right(spec) - (withBoss + NewMapBuilder.ArenaWidth), 0, 4);
    }

    [Fact]
    public void Design_prompt_lists_every_sor4_character_and_final_opponent()
    {
        var (_, prompt) = StoryGenerator.DesignPrompt(new StoryRequest { Levels = 6 });
        foreach (var name in new[] { "Electra", "Stiletto", "Queen", "Tania", "Wayne", "Vulture", "Adjoint", "Lieutenant", "Goro", "Heart", "Kalaas", "Mariah", "Diva", "Ms. Y" })
            Assert.Contains(name, prompt);
        Assert.Equal(71, StoryGenerator.Members.Length);
        Assert.Equal(StoryGenerator.Members.Length, StoryGenerator.Members.Select(m => m.Path).Distinct().Count());
        // Les hommes de main rangés dans le dossier d'un boss sont des ennemis ordinaires.
        Assert.False(LevelBuilder.IsBoss("characters/sor4_enemies/nora/chrsor4electra"));
        Assert.True(LevelBuilder.IsBoss("characters/sor4_enemies/diva/chrsor4mariah_survival"));
        // Un adversaire trop fort pour le premier niveau est remplacé ; un adversaire qui convient est gardé.
        var rnd = new Random(1);
        string ms = LevelBuilder.Bosses.First(b => b.Label == "Ms. Y").Path;
        Assert.NotEqual(ms, StoryGenerator.PickFinal(0, 1, ms, new HashSet<string>(), rnd));
        Assert.Equal(ms, StoryGenerator.PickFinal(1, 1, ms, new HashSet<string>(), rnd));
    }

    [Fact]
    public void Ai_images_are_joined_into_one_long_map()
    {
        var a = new RgbaImage(64, 32, Enumerable.Repeat((byte)200, 64 * 32 * 4).ToArray(), false);
        var b = new RgbaImage(64, 32, Enumerable.Repeat((byte)20, 64 * 32 * 4).ToArray(), false);
        var map = StoryGenerator.Compose(new[] { a, b }, 900, 140, blend: 20);
        Assert.Equal(900, map.Width);
        Assert.Equal(140, map.Height);
        Assert.Equal(200, map.Pixels[0]);
        Assert.Equal(20, map.Pixels[(10 * 900 + 300) * 4]);
        Assert.InRange(StoryGenerator.PartsFor(15000, 1792, 768), 4, 6);
    }

    [SampleFact]
    public void Custom_survival_changes_the_game_survival_settings()
    {
        var bf = Samples.Vanilla();
        var before = SurvivalConfig.Read(bf)!;
        ulong first = before.Get(SurvivalConfig.FFirstRank)!.Varint;
        var biomes = SurvivalConfig.Biomes(bf);
        Assert.True(biomes.Count >= 4, string.Join(", ", biomes.Select(x => x.Key)));
        Assert.True(biomes[0].IsStart);
        var c = new CustomSurvival { StartPercent = 50, StarsPerLevel = 2, HealingItem = SurvivalConfig.Chicken, PauseSeconds = 4 };
        var changed = SurvivalConfig.Apply(bf, c);
        Assert.Equal(new[] { SurvivalConfig.Name }, changed);
        var after = SurvivalConfig.Read(bf)!;
        Assert.Equal(Math.Max(1, Math.Round(first * 0.5)), after.Get(SurvivalConfig.FFirstRank)!.Varint);
        Assert.Equal(2, ScaledInt.Read(after.GetMessage(SurvivalConfig.FStars)!));
        Assert.Equal(SurvivalConfig.Chicken, after.GetMessage(SurvivalConfig.FHealing)!.Get(1)!.String);
        Assert.Equal(240UL, after.Get(SurvivalConfig.FPause)!.Varint);
        Assert.Equal(biomes.Count, SurvivalConfig.Biomes(bf).Count);
        // La Survie d'origine, sans réglage : rien ne change.
        var bf2 = Samples.Vanilla();
        Assert.Empty(SurvivalConfig.Apply(bf2, new CustomSurvival()));
    }

    [SampleFact]
    public void Generated_story_is_written_into_the_game_data()
    {
        var bf = Samples.Vanilla();
        var kinds = LevelBuilder.EnemyKinds(bf);
        var r = new StoryRequest { Levels = 4, Difficulty = 2, Volume = 2, Retro = true, Seed = 7 };
        var levels = StoryGenerator.Generate(r, kinds, StoryGenerator.DefaultIdeas(r));
        var known = kinds.Select(k => k.Path).Concat(LevelBuilder.Bosses.Select(b => b.Path)).ToHashSet();
        foreach (var l in levels) NewMapBuilder.Validate(l.Map!, known.Contains);
        var written = LevelBuilder.Write(bf, levels);
        Assert.NotEmpty(written);
        foreach (var l in levels) Assert.NotNull(bf.Find("LevelData", l.StagePath(0)));
        Assert.True(StoryCampaign.Write(bf, StoryCampaign.PadToGameChapters(StoryGenerator.Chapters(levels), 12)));
    }
}
