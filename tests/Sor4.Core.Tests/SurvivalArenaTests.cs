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
        var sec = Assert.Single(level.GetAll(101)).AsMessage()!;   // seul le groupe de départ : pas les pièges de l'ancienne carte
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
}
