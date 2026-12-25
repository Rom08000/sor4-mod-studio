using Sor4.Core.Formats;
using Sor4.Core.Levels;
using Sor4.Core.Survival;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class SurvivalArenaTests
{
    private static CustomLevel Arena(string biome, TrapKind trap = TrapKind.None, int ground = 0)
    {
        var spec = NewMapBuilder.NewArena(biome);
        spec.Stops[0].Trap = trap; spec.Stops[0].Traps = trap == TrapKind.None ? 0 : 2;
        spec.Stops[0].GroundItems = ground;
        return new CustomLevel { Id = "arene_essai", Name = "Arène d'essai", Map = spec };
    }

    [Fact]
    public void Images_are_fitted_to_an_arena_keeping_the_floor()
    {
        // Trop large : on garde le milieu ; trop étroite : agrandie, le haut est coupé, le bas (le sol) reste.
        var wide = NewMapBuilder.FitArena(new RgbaImage(8000, 1400, new byte[8000 * 1400 * 4], false));
        Assert.Equal((NewMapBuilder.ArenaMaxWidthPx, MapImage.StandardHeight), (wide.Width, wide.Height));
        var px = new byte[1000 * 700 * 4];
        for (int x = 0; x < 1000; x++) px[((699 * 1000) + x) * 4] = 200;   // dernière ligne rouge = sol
        var narrow = NewMapBuilder.FitArena(new RgbaImage(1000, 700, px, false));
        Assert.Equal((NewMapBuilder.ArenaMinWidthPx, MapImage.StandardHeight), (narrow.Width, narrow.Height));
        Assert.True(narrow.Pixels[((narrow.Height - 1) * narrow.Width + 100) * 4] > 100);
    }

    [Fact]
    public void Arenas_stay_out_of_the_story_slots()
    {
        var levels = new List<CustomLevel> { new() { Id = "a", Name = "A", Map = new NewMapSpec() }, Arena("survival_factory_1") };
        Assert.Equal(new[] { "a" }, MyStorySlots.Normalize(null, levels));
        Assert.Equal(new[] { "a" }, MyStorySlots.Normalize(new[] { "arene_essai", "a" }, levels));
    }

    [SampleFact]
    public void Arena_level_keeps_the_survival_logic_on_the_new_floor()
    {
        var bf = Samples.Vanilla();
        var biome = SurvivalConfig.ArenaBiomes(bf).First(b => b.Key.Contains("volcano"));
        var lv = Arena(biome.Key, TrapKind.Lava, 2);
        var entries = NewMapBuilder.WriteArena(bf, lv.Id, lv.StagePath(0), lv.Map!);
        Assert.Equal(new[] { "SpriteData", "DecorData", "LevelData" }, entries.Select(e => e.TypeName));

        var level = ProtoMessage.Parse(entries[2].Payload);
        Assert.Equal(NewMapBuilder.DecorPath(lv.Id), level.GetMessage(1)!.Get(1)!.String);
        var sec = level.GetAll(101).First().AsMessage()!;   // le groupe de départ ; les suivants sont les pièges du lieu
        var nodes = sec.GetMessage(13)!.GetAll(6).Select(f => f.AsMessage()!).ToList();
        string? Ref(ProtoMessage n, int k) => n.GetMessage(k)?.GetMessage(1)?.Get(1)?.String;
        Assert.Contains(nodes, n => Ref(n, 21) == "objects/activable_portal");
        Assert.Equal(2, nodes.Count(n => Ref(n, 16) == "objects/survival/hazard_fire_jet_up"));
        Assert.Equal(2, nodes.Count(n => Ref(n, 10)?.StartsWith("objects/pickup_") == true));

        // Les points d'apparition (champ 18) sont recalés dans le nouveau sol.
        var (x0, x1, y0, y1) = NewMapBuilder.ArenaWalk(lv.Map!);
        var spawns = nodes.Where(n => n.Get(18) != null).ToList();
        Assert.True(spawns.Count > 10);
        foreach (var n in spawns)
        {
            double y = unchecked((long)n.GetMessage(2)!.GetMessage(2)!.Get(1)!.Varint) / 65536.0;
            Assert.InRange(y, y0 - 0.01, y1 + 0.01);
        }
        double xs = spawns.Average(n => unchecked((long)n.GetMessage(2)!.GetMessage(1)!.Get(1)!.Varint) / 65536.0);
        Assert.InRange(xs, x0, x1);
    }

    [Fact]
    public void Only_survival_traps_are_allowed_in_arenas()
    {
        Assert.True(NewMapBuilder.TrapWorksInArena(TrapKind.Lava));
        Assert.True(NewMapBuilder.TrapWorksInArena(TrapKind.None));
        Assert.False(NewMapBuilder.TrapWorksInArena(TrapKind.Steam));
        var s = NewMapBuilder.NewArena("survival_dojo_0");
        s.Stops[0].Trap = TrapKind.Steam;
        Assert.Throws<InvalidDataException>(() => NewMapBuilder.ValidateArena(s));
    }

    [SampleFact]
    public void Arenas_have_one_decor_state_and_a_maximum_per_place()
    {
        var bf = Samples.Vanilla();
        var cfg = SurvivalConfig.Read(bf)!;
        var factory = cfg.GetAll(SurvivalConfig.FBiome).Select(f => f.AsMessage()!).First(b => b.Get(SurvivalConfig.FBiomeAudio)!.String!.Contains("factory"));
        Assert.Equal(4UL, factory.GetAll(SurvivalConfig.FBiomeLevel).First().AsMessage()!.Get(SurvivalConfig.FDecorSteps)!.Varint);
        Assert.Equal(4UL, cfg.Get(SurvivalConfig.FLevelsByLayer)!.Varint);
        Assert.Equal(1UL, cfg.Get(SurvivalConfig.FLevelsBeforeLayers)!.Varint);
        string key = factory.Get(SurvivalConfig.FBiomeAudio)!.String!;

        // L'arène ajoutée a un seul état de décor (celle du jeu en a 4 : le décor change de niveau en niveau).
        SurvivalConfig.AddArenas(cfg, new[] { (key, "levels/mine/a") }, false);
        var after = cfg.GetAll(SurvivalConfig.FBiome).Select(f => f.AsMessage()!).First(b => b.Get(SurvivalConfig.FBiomeAudio)!.String == key);
        var mine = after.GetAll(SurvivalConfig.FBiomeLevel).Last().AsMessage()!;
        Assert.Equal("levels/mine/a", mine.GetMessage(1)!.Get(1)!.String);
        Assert.Equal(1UL, mine.Get(SurvivalConfig.FDecorSteps)!.Varint);

        // Au plus 8 arènes par lieu (la plus longue liste du jeu).
        var many = Enumerable.Range(0, SurvivalConfig.MaxArenasPerBiome).Select(i => (key, $"levels/mine/{i}")).ToList();
        Assert.Equal(SurvivalConfig.MaxArenasPerBiome, SurvivalConfig.AddArenas(SurvivalConfig.Read(Samples.Vanilla())!, many, true));
        Assert.Throws<InvalidDataException>(() => SurvivalConfig.AddArenas(SurvivalConfig.Read(Samples.Vanilla())!, many, false));
    }

    [SampleFact]
    public void An_arena_can_be_written_in_every_place()
    {
        var bf = Samples.Vanilla();
        var failed = new List<string>();
        foreach (var b in SurvivalConfig.ArenaBiomes(bf))
        {
            var lv = Arena(b.Key);
            lv.Id = "arene_" + b.Key;
            try { NewMapBuilder.WriteArena(bf, lv.Id, lv.StagePath(0), lv.Map!); }
            catch (InvalidDataException ex) { failed.Add(b.Key + " : " + ex.Message); }
        }
        Assert.Empty(failed);
    }

    [SampleFact]
    public void Place_hazards_are_kept_and_moved_onto_the_new_floor()
    {
        var bf = Samples.Vanilla();
        foreach (var (key, hazard) in new[] { ("survival_gladiator_3", "objects/survival/ball_gladiator"), ("survival_temple_5", "objects/survival/hazard_jungle_lianne_rock"),
                                              ("survival_factory_1", "objects/hazard_factory_laser"), ("survival_volcano_2", "objects/survival/projectile_meteor") })
        {
            var lv = Arena(key); lv.Id = "h_" + key;
            var tpl = NewMapBuilder.ArenaTemplate(bf, key);
            int groups = ProtoMessage.Parse(bf.Find("LevelData", tpl)!.Payload).GetAll(101).Count();
            var level = ProtoMessage.Parse(NewMapBuilder.WriteArena(bf, lv.Id, lv.StagePath(0), lv.Map!)[2].Payload);
            Assert.Equal(groups, level.GetAll(101).Count());
            Assert.Contains(hazard, System.Text.Encoding.UTF8.GetString(level.ToBytes()));
            var deps = string.Join(" ", NewMapBuilder.DepsOf(bf, lv.StagePath(0), "LevelData").Select(x => x.Name));
            Assert.Contains(hazard, deps);

            lv.Map!.GameHazards = false; lv.Id = "n_" + key;
            var bare = ProtoMessage.Parse(NewMapBuilder.WriteArena(bf, lv.Id, lv.StagePath(0), lv.Map)[2].Payload);
            Assert.Single(bare.GetAll(101));
        }
        Assert.Equal("levels/survival/lvl_biome_3_c", NewMapBuilder.ArenaTemplate(bf, "survival_gladiator_3"));
        Assert.Equal("levels/survival/lvl_biome_retro_h", NewMapBuilder.ArenaTemplate(bf, "survival_retro_6"));
    }

    [SampleFact]
    public void Flame_throwers_come_out_of_the_game_nozzles_placed_in_the_arena()
    {
        var bf = Samples.Vanilla();
        var spec = NewMapBuilder.NewArena("survival_gladiator_3");
        var nozzles = NewMapBuilder.FlameNozzles(spec);
        Assert.Equal(6, nozzles.Count);
        var lvl = ProtoMessage.Parse(NewMapBuilder.BuildArenaLevel(bf, "f1a2b3c4", "levels/custom/f1a2b3c4", spec).Payload);
        var links = new HashSet<string>();
        foreach (var sec in lvl.GetAll(101).Select(f => f.AsMessage()!))
            foreach (var n in sec.GetMessage(13)?.GetAll(6).Select(f => f.AsMessage()!) ?? Enumerable.Empty<ProtoMessage>())
                if (n.GetMessage(16) is { } h && (h.GetMessage(1)?.Get(1)?.String ?? "").Contains("hazard_flame_thrower"))
                {
                    double x = unchecked((long)n.GetMessage(2)!.GetMessage(1)!.Get(1)!.Varint) / 65536.0;
                    double y = unchecked((long)n.GetMessage(2)!.GetMessage(2)!.Get(1)!.Varint) / 65536.0;
                    bool left = h.Get(6)?.Varint == 1;
                    var z = Assert.Single(nozzles, z => Math.Abs(z.X - x) < 0.01 && Math.Abs(z.Y - y) < 0.01 && z.FacingLeft == left);
                    Assert.Null(h.Get(7));   // pas de lien vers une buse : relié, le piège ne tire plus
                    links.Add($"{z.Lane}{z.FacingLeft}");
                }
        Assert.NotEmpty(links);
        // Chaque lien mène à une buse animée du jeu posée dans le décor neuf, au bord du couloir.
        var (objects, deps) = MapEffects.DecorObjects(bf, spec);
        var bases = objects.Where(o => o.GetMessage(11)?.GetMessage(1)?.Get(1)?.String == NewMapBuilder.FlameThrowerBase).ToList();
        Assert.Equal(6, bases.Count);
        Assert.All(bases, b => Assert.Null(b.GetMessage(11)!.Get(20)));   // simple décor
        foreach (var z in nozzles)
            Assert.Contains(bases, b => Math.Abs(b.GetMessage(11)!.GetMessage(2)!.Get(1)!.Varint switch { var v => unchecked((long)v) } / 100.0
                - (z.X + (z.FacingLeft ? 1 : -1) * NewMapBuilder.NozzleToFire)) < 0.02);
        Assert.Contains(deps, d => d.Name == NewMapBuilder.FlameThrowerBase);
        Assert.Empty(NewMapBuilder.FlameNozzles(NewMapBuilder.NewArena("survival_factory_1")));
    }

    [SampleFact]
    public void Retro_place_hazards_are_not_kept_on_a_painted_arena()
    {
        var bf = Samples.Vanilla();
        var spec = NewMapBuilder.NewArena("survival_retro_6");
        var lvl = ProtoMessage.Parse(NewMapBuilder.BuildArenaLevel(bf, "f1a2b3c5", "levels/custom/f1a2b3c5", spec).Payload);
        Assert.Single(lvl.GetAll(101));
        Assert.DoesNotContain("ball_alien", System.Text.Encoding.UTF8.GetString(lvl.ToBytes()));
    }

    [Fact]
    public void Every_place_has_its_own_scene_and_the_prompt_forbids_sketches()
    {
        var keys = new[] { "survival_dojo_0", "survival_retro_6", "survival_factory_1", "survival_volcano_2", "survival_gladiator_3", "survival_carrier_4", "survival_temple_5" };
        var scenes = keys.Select(NewMapBuilder.ArenaScene).ToList();
        Assert.Equal(keys.Length, scenes.Distinct().Count());
        Assert.All(scenes, s => Assert.Contains("sol", s));
        Assert.All(keys, k => Assert.Equal(3, NewMapBuilder.ArenaScenes(k).Distinct().Count()));
        Assert.Contains("buses", NewMapBuilder.ArenaHazardHint(NewMapBuilder.NewArena("survival_gladiator_3")));
        Assert.Contains("ciel", NewMapBuilder.ArenaHazardHint(NewMapBuilder.NewArena("survival_carrier_4")));
        Assert.Equal("", NewMapBuilder.ArenaHazardHint(NewMapBuilder.NewArena("survival_retro_6")));
        var noHazards = NewMapBuilder.NewArena("survival_gladiator_3"); noHazards.GameHazards = false;
        Assert.Equal("", NewMapBuilder.ArenaHazardHint(noHazards));
        Assert.All(keys, k => Assert.All(NewMapBuilder.ArenaScenes(k), v => Assert.Contains("sol", v)));
        Assert.Equal(NewMapBuilder.ArenaScene("survival_volcano_2"), NewMapBuilder.NewArena("survival_volcano_2").Prompt);
        string prompt = Sor4.Core.Story.StoryGenerator.ImagePrompt(scenes[2], 0, 2, "mon style");
        Assert.Contains("Pas un croquis", prompt);
        Assert.Contains("mon style", prompt);
        Assert.Contains("usine", prompt);
    }

    [SampleFact]
    public void The_first_arena_dojo_can_be_replaced()
    {
        var bf = Samples.Vanilla();
        var start = SurvivalConfig.ArenaBiomes(bf).Single(b => b.IsStart);
        Assert.Equal("levels/survival/lvl_biome_start", NewMapBuilder.ArenaTemplate(bf, start.Key));
        var lv = Arena(start.Key);
        NewMapBuilder.WriteArena(bf, lv.Id, lv.StagePath(0), lv.Map!);
        SurvivalConfig.Apply(bf, new CustomSurvival { Arenas = { lv.Id }, ArenasOnly = true }, new[] { lv });
        var cfg = SurvivalConfig.Read(bf)!;
        var first = cfg.GetAll(SurvivalConfig.FBiome).First().AsMessage()!;
        Assert.Equal(lv.StagePath(0), Assert.Single(first.GetAll(SurvivalConfig.FBiomeLevel)).AsMessage()!.GetMessage(1)!.Get(1)!.String);
    }

    [SampleFact]
    public void Survival_config_gets_the_arena_in_its_place()
    {
        var bf = Samples.Vanilla();
        var biome = SurvivalConfig.ArenaBiomes(bf).First(b => b.Key.Contains("factory"));
        var lv = Arena(biome.Key);
        NewMapBuilder.WriteArena(bf, lv.Id, lv.StagePath(0), lv.Map!);
        var c = new CustomSurvival { Arenas = { lv.Id } };
        Assert.Contains(SurvivalConfig.Name, SurvivalConfig.Apply(bf, c, new[] { lv }));
        var after = SurvivalConfig.Biomes(bf).First(b => b.Key == biome.Key);
        Assert.Equal(biome.Levels + 1, after.Levels);

        // « Seulement mes arènes » : celles du jeu sont retirées de ce lieu, les autres lieux ne changent pas.
        var bf2 = Samples.Vanilla();
        NewMapBuilder.WriteArena(bf2, lv.Id, lv.StagePath(0), lv.Map!);
        SurvivalConfig.Apply(bf2, new CustomSurvival { Arenas = { lv.Id }, ArenasOnly = true }, new[] { lv });
        var only = SurvivalConfig.Biomes(bf2);
        Assert.Equal(1, only.First(b => b.Key == biome.Key).Levels);
        Assert.Equal(SurvivalConfig.Biomes(Samples.Vanilla()).Where(b => b.Key != biome.Key).Select(b => b.Levels), only.Where(b => b.Key != biome.Key).Select(b => b.Levels));
    }

    [Fact]
    public void A_random_arena_takes_one_of_the_place_scenes_and_keeps_the_place_hazards()
    {
        var rnd = new Random(7);
        foreach (var biome in new[] { "survival_dojo_0", "survival_retro_6", "survival_factory_1", "survival_volcano_2", "survival_gladiator_3", "survival_carrier_4", "survival_temple_5" })
        {
            var seen = new HashSet<string>();
            for (int i = 0; i < 30; i++)
            {
                var s = NewMapBuilder.RandomArena(biome, rnd);
                Assert.Equal(biome, s.Arena);
                Assert.Contains(s.Prompt!, NewMapBuilder.ArenaScenes(biome));
                Assert.True(s.GameHazards);
                Assert.Equal(NewMapSpec.SourceDrawn, s.Source);
                Assert.InRange(s.Stops[0].GroundItems, 0, MapEffects.MaxGroundItems);
                Assert.NotEqual(CrateLoot.Specific, s.Stops[0].GroundLoot);
                NewMapBuilder.ValidateArena(s);
                seen.Add(s.Prompt!);
            }
            Assert.Equal(NewMapBuilder.ArenaScenes(biome).Count, seen.Count);   // toutes les scènes du lieu sortent
        }
    }

    [Fact]
    public void Arena_names_come_from_the_scene_and_stay_short()
    {
        Assert.Equal("Cour intérieure d'un temple", NewMapBuilder.ArenaName("cour intérieure d'un temple d'arts martiaux : murs de bois laqué rouge"));
        Assert.Equal("Pont d'un porte-avions", NewMapBuilder.ArenaName("pont d'un porte-avions au coucher du soleil : grand îlot"));
        Assert.Equal("Ruines dans la jungle", NewMapBuilder.ArenaName("ruines dans la jungle au bord d'une cascade : escaliers"));
        Assert.Equal("Chaîne de montage robotisée de nuit", NewMapBuilder.ArenaName("chaîne de montage robotisée de nuit, éclairage sombre : bras"));
        Assert.Equal("Repaire au cœur d'un volcan", NewMapBuilder.ArenaName("repaire au cœur d'un volcan : parois"));
        Assert.Equal("Dojo", NewMapBuilder.ArenaName("dojo ; sol de parquet"));
        foreach (var b in new[] { "survival_dojo_0", "survival_retro_6", "survival_factory_1", "survival_volcano_2", "survival_gladiator_3", "survival_carrier_4", "survival_temple_5" })
            foreach (var sc in NewMapBuilder.ArenaScenes(b))
            {
                string n = NewMapBuilder.ArenaName(sc);
                Assert.InRange(n.Length, 3, 40);
                Assert.DoesNotMatch(@"\s(au|du|de|des|d'un|d'une|la|le|les|et|à)$", n);
            }
    }

    [Fact]
    public void Changing_the_scene_renames_an_automatic_name_but_keeps_a_chosen_one()
    {
        const string maya = "salle intérieure d'un temple maya : bas-reliefs", jungle = "ruines dans la jungle au bord d'une cascade : escaliers";
        Func<string, bool> none = _ => false;
        Assert.Equal("Ruines dans la jungle", NewMapBuilder.RenameForScene("Salle intérieure d'un temple maya", maya, jungle, none));
        Assert.Equal("Ruines dans la jungle", NewMapBuilder.RenameForScene("Salle intérieure d'un temple maya 2", maya, jungle, none));
        Assert.Equal("Ruines dans la jungle 2", NewMapBuilder.RenameForScene("Salle intérieure d'un temple maya", maya, jungle, n => n == "Ruines dans la jungle"));
        Assert.Equal("Mon temple", NewMapBuilder.RenameForScene("Mon temple", maya, jungle, none));
        Assert.Equal("Salle intérieure d'un temple maya bis", NewMapBuilder.RenameForScene("Salle intérieure d'un temple maya bis", maya, jungle, none));
        Assert.Equal("Ruines dans la jungle", NewMapBuilder.RenameForScene("", null, jungle, none));
    }
}
