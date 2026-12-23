using Sor4.Core.Formats;
using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class NewMapTests
{
    private const string Galsia = "characters/sor4_enemies/galsia/chrsor4_l0_galsia";
    private const string Donovan = "characters/sor4_enemies/donovan/chrsor4_l0_donovan";
    private const string LevelPath = "levels/mes_niveaux/essai/etape1";

    private static NewMapSpec Spec() => new()
    {
        WidthPx = NewMapBuilder.WidthFor(2),
        HeightPx = MapImage.StandardHeight,
        Stops =
        {
            new MapStop { Position = 0, Rhythm = SpawnRhythm.Groups, GroupSize = 2, Enemies = { new() { Character = Galsia, Count = 4 }, new() { Character = Donovan, Count = 1 } } },
            new MapStop { Position = 1, Rhythm = SpawnRhythm.Steady, DelaySeconds = 3, Side = SpawnSide.Left, Enemies = { new() { Character = Galsia, Count = 3 } } },
        },
    };

    private static IEnumerable<ProtoMessage> Nodes(ProtoMessage group) => group.GetAll(6).Select(f => f.AsMessage()!);

    private static List<ProtoMessage> Spawns(ProtoMessage section) =>
        Nodes(section.GetMessage(13)!).Select(n => n.GetMessage(9)).OfType<ProtoMessage>()
            .SelectMany(t => t.GetAll(1)).Select(k => k.AsMessage()!.GetMessage(2)!.GetMessage(44)).OfType<ProtoMessage>().ToList();

    [Fact]
    public void The_exit_is_close_to_the_last_fight()
    {
        var s = Spec();
        double x = NewMapBuilder.ExitTriggerX(s), mark = NewMapBuilder.ExitMarkX(s);
        Assert.InRange(mark, x, x + NewMapBuilder.ExitTriggerWidth / 2);   // portail dans la bande (ancrée à gauche ou au centre)
        double lastEnd = s.Stops.Max(st => NewMapBuilder.StopX(s, st)) + NewMapBuilder.ArenaWidth;
        Assert.InRange(x - lastEnd, 0, 10);
    }

    [SampleFact]
    public void The_exit_shows_the_survival_portal_in_every_game_mode()
    {
        var bf = Samples.Vanilla();
        var entries = NewMapBuilder.Write(bf, "essai", LevelPath, Spec());
        var portal = ProtoMessage.Parse(Assert.Single(entries, e => e.TypeName == "ActivableData").Payload);
        var vanilla = ProtoMessage.Parse(bf.Find("ActivableData", NewMapBuilder.VanillaPortal)!.Payload);
        Assert.Null(portal.Get(6));                                        // plus de « Survie seulement »
        Assert.NotNull(vanilla.Get(6));                                    // le portail d'origine est intact
        Assert.Equal(NewMapBuilder.PortalSprite, portal.GetMessage(1)!.Get(1)!.String);
        var back = Bigfile.ParseRaw(bf.ToRaw());
        var lvl = ProtoMessage.Parse(back.Find("LevelData", LevelPath)!.Payload);
        var exit = lvl.GetAll(101).Last().AsMessage()!.GetMessage(13)!;
        var node = Assert.Single(exit.GetAll(6).Select(f => f.AsMessage()!), n => n.GetMessage(21) != null);
        Assert.Equal(NewMapBuilder.PortalPath, node.GetMessage(21)!.GetMessage(1)!.Get(1)!.String);
        Assert.NotNull(back.Find("ActivableData", NewMapBuilder.PortalPath));
    }

    [SampleFact]
    public void Crates_can_hold_weapons_stars_or_a_precise_item_that_exist_in_the_game()
    {
        var bf = Samples.Vanilla();
        foreach (var it in NewMapBuilder.LootItems) Assert.NotNull(bf.Find("PickupData", it.Path));
        foreach (CrateLoot l in Enum.GetValues<CrateLoot>())
            foreach (var p in NewMapBuilder.LootFor(l, "objects/pickup_katana")) Assert.NotNull(bf.Find("PickupData", p));
        var s = Spec();
        s.Stops[0].Crates = 3; s.Stops[0].Loot = CrateLoot.Specific; s.Stops[0].LootItem = "objects/pickup_katana";
        s.Stops[1].Crates = 2; s.Stops[1].Loot = CrateLoot.Star;
        Assert.All(NewMapBuilder.CratePlaces(s, s.Stops[0]), c => Assert.Equal("objects/pickup_katana", c.Pickup));
        Assert.All(NewMapBuilder.CratePlaces(s, s.Stops[1]), c => Assert.Equal("objects/pickup_star", c.Pickup));
        NewMapBuilder.Write(bf, "essai", LevelPath, s); // tous les objets existent : pas d'erreur
    }

    [Fact]
    public void Order_mixes_types_and_counts_every_enemy()
    {
        var stop = new MapStop { Enemies = { new() { Character = "a", Count = 3 }, new() { Character = "b", Count = 1 } } };
        Assert.Equal(new[] { "a", "b", "a", "a" }, NewMapBuilder.Order(stop));
    }

    [Fact]
    public void Validate_refuses_a_map_too_short_for_its_stops()
    {
        var s = Spec();
        s.WidthPx = NewMapBuilder.MinWidthPx;
        s.Stops.Add(s.Stops[0].Clone());
        NewMapBuilder.Spread(s);
        Assert.Throws<InvalidDataException>(() => NewMapBuilder.Validate(s, _ => true));
        s.WidthPx = NewMapBuilder.WidthFor(3);
        NewMapBuilder.Validate(s, _ => true);
    }

    [Fact]
    public void Image_is_cut_in_1024_tiles_and_fitted_to_standard_height()
    {
        var img = new RgbaImage(500, 200, new byte[500 * 200 * 4], premultiplied: false);
        var fit = MapImage.FitHeight(img);
        Assert.Equal(MapImage.StandardHeight, fit.Height);
        Assert.Equal(NewMapBuilder.MinWidthPx, fit.Width); // trop courte : répétée jusqu'à la largeur minimale
        var tex = NewMapBuilder.BuildTextures("essai", MapImage.Generate(2100, 1400, 30, 420));
        Assert.Equal(3 * 2, tex.Count);
        Assert.Equal("decors/mes_niveaux/essai/fond_5", tex[^1].Name);
        Assert.All(tex, t => Assert.True(t.Data.Length > 0));
    }

    [SampleFact]
    public void New_map_writes_sprite_decor_level_and_dependencies()
    {
        var bf = Samples.Vanilla();
        int before = bf.Entries.Count;
        var s = Spec();
        var entries = NewMapBuilder.Write(bf, "essai", LevelPath, s);
        Assert.Equal(before + 4, bf.Entries.Count);

        var back = Bigfile.ParseRaw(bf.ToRaw());
        var sprite = ProtoMessage.Parse(back.Find("SpriteData", NewMapBuilder.SpritePath("essai"))!.Payload);
        Assert.Equal(NewMapBuilder.Tiles(s.WidthPx, s.HeightPx).Count, sprite.GetAll(2).Count());

        var decor = ProtoMessage.Parse(back.Find("DecorData", NewMapBuilder.DecorPath("essai"))!.Payload);
        Assert.Equal(new[] { "camera", "walkable", "DCR" }, decor.GetAll(8).Select(o => o.AsMessage()!.Get(1)!.String).ToArray());
        string decorText = System.Text.Encoding.UTF8.GetString(back.Find("DecorData", NewMapBuilder.DecorPath("essai"))!.Payload);
        Assert.Contains(NewMapBuilder.SpritePath("essai"), decorText);
        Assert.DoesNotContain("stage_1/lvl_1/png", decorText); // rien de l'image du niveau modèle

        var level = ProtoMessage.Parse(back.Find("LevelData", LevelPath)!.Payload);
        Assert.Equal(NewMapBuilder.DecorPath("essai"), level.GetMessage(1)!.Get(1)!.String);
        var sections = level.GetAll(101).Select(f => f.AsMessage()!).ToList();
        Assert.Equal(new[] { "Init", "Etape1", "Etape2", "NextLevel" }, sections.Select(x => x.GetMessage(13)!.Get(1)!.String).ToArray());
        Assert.Equal(5, Spawns(sections[1]).Count);
        Assert.Equal(3, Spawns(sections[2]).Count);
        // Ennemis : seulement ceux choisis (le modèle 1-1 en a d'autres).
        var chars = LevelBuilder.CharacterRefs(level).Where(LevelBuilder.IsEnemy).Distinct().OrderBy(x => x).ToArray();
        Assert.Equal(new[] { Donovan, Galsia }, chars);
        // Étape 2 « par la gauche » : emplacement 1 seulement.
        Assert.All(Spawns(sections[2]), sp => Assert.Equal(1, sp.GetAll(15).ToList().FindIndex(f => f.Varint == 1)));

        var cache = ProtoMessage.Parse(back.Find(NewMapBuilder.CacheType, NewMapBuilder.CacheName)!.Payload);
        var keys = cache.GetAll(1).Select(f => f.AsMessage()!.GetMessage(1)!.Get(1)!.String).ToHashSet();
        Assert.Contains(LevelPath, keys);
        Assert.Contains(NewMapBuilder.DecorPath("essai"), keys);

        // Objets cassables (2 par étape par défaut) avec leur ravitaillement, et déclarés dans les dépendances.
        var crates = Nodes(sections[1].GetMessage(13)!).Select(n => n.GetMessage(11)).OfType<ProtoMessage>().ToList();
        Assert.Equal(2, crates.Count);
        Assert.All(crates, c => Assert.Equal("objects/object_barrel_blue", c.GetMessage(1)!.Get(1)!.String));
        Assert.Equal("objects/pickup_apple", crates[0].GetMessage(2)!.Get(1)!.String);
        var levelDeps = cache.GetAll(1).Select(f => f.AsMessage()!).First(e => e.GetMessage(1)!.Get(1)!.String == LevelPath)
            .GetAll(2).Select(d => d.AsMessage()!.Get(1)!.String).ToList();
        Assert.Contains("objects/object_barrel_blue", levelDeps);
        Assert.Contains("objects/pickup_apple", levelDeps);
        Assert.Contains("gui/gui_stage_clear", levelDeps);
        Assert.Contains(NewMapBuilder.PortalPath, levelDeps);

        // Sortie : bien à l'intérieur de la dernière zone, haute, sans temps de marche minimal.
        var exitNodes = Nodes(sections[3].GetMessage(13)!).ToList();
        var trig = exitNodes.First(n => n.Get(8) != null);
        double tx = (long)trig.GetMessage(2)!.GetMessage(1)!.Get(1)!.Varint / 65536.0;
        Assert.InRange(tx, NewMapBuilder.ExitArenaX(s) + 5, NewMapBuilder.ExitArenaX(s) + NewMapBuilder.ExitArenaWidth - 4);
        Assert.Equal(0UL, trig.GetMessage(8)!.GetMessage(5)!.Get(1)!.Varint);

        // La sortie termine le chapitre comme le jeu : elle lance une timeline « Stage clear », fin de chapitre (84), niveau suivant (11).
        var act = trig.GetMessage(8)!.GetMessage(3)!.GetMessage(3)!.GetMessage(1)!;
        Assert.Null(act.Get(11));
        var target = act.GetMessage(19)!.GetMessage(1)!.Get(1)!.String;
        var endTl = exitNodes.First(n => n.GetMessage(9) != null && n.Get(1)!.Varint.ToString() == target).GetMessage(9)!;
        Assert.Equal(0UL, endTl.Get(3)!.Varint);
        var endFns = endTl.GetAll(1).Select(k => k.AsMessage()!.GetMessage(2)!).ToList();
        Assert.Contains(endFns, f => f.Get(83) != null);
        Assert.Contains(endFns, f => f.Get(84) != null);
        Assert.Contains(endFns, f => f.Get(11) != null);
        Assert.True(Sor4.Core.Story.StoryCampaign.EndsChapter(back, LevelPath));
        Assert.True(NewMapBuilder.IsNewMap(back, LevelPath));

        // Le jeu (protobuf-net) exige le champ de sous-type AVANT les champs communs, sinon il plante au démarrage.
        void DecorFirst(ProtoMessage o)
        {
            Assert.DoesNotContain(o.Fields[0].Number, new[] { 1, 2, 3, 4, 5 });
            foreach (var c in o.GetAll(5)) DecorFirst(c.AsMessage()!);
        }
        foreach (var o in decor.GetAll(8)) DecorFirst(o.AsMessage()!);
        foreach (var sec in sections)
        {
            Assert.Equal(13, sec.Fields[0].Number);
            foreach (var n in Nodes(sec.GetMessage(13)!)) Assert.DoesNotContain(n.Fields[0].Number, new[] { 1, 2, 20 });
        }

        // Deuxième écriture : remplace, sans doublon.
        NewMapBuilder.Write(bf, "essai", LevelPath, s);
        Assert.Equal(before + 4, bf.Entries.Count);
        var cache2 = ProtoMessage.Parse(bf.Find(NewMapBuilder.CacheType, NewMapBuilder.CacheName)!.Payload);
        Assert.Equal(1, cache2.GetAll(1).Count(f => f.AsMessage()!.GetMessage(1)!.Get(1)!.String == LevelPath));
    }

    [SampleFact]
    public void Level_ends_when_the_final_opponent_dies_without_exit_portal()
    {
        foreach (var (final, isBoss) in new[] { ("characters/sor4_enemies/diva/chrsor4diva_survival", true), ("characters/sor4_enemies/karate/chrsor4karate_l3_goro", false) })
        {
            var bf = Samples.Vanilla();
            var s = Spec();
            s.Stops[^1].Enemies.Add(new StopEnemy { Character = final, Count = 1 });
            s.FinalBoss = final;
            var entries = NewMapBuilder.Write(bf, "essai", LevelPath, s);
            var back = Bigfile.ParseRaw(bf.ToRaw());
            var level = ProtoMessage.Parse(back.Find("LevelData", LevelPath)!.Payload);
            var sections = level.GetAll(101).Select(f => f.AsMessage()!).ToList();
            // Plus d'étape de sortie ni de portail.
            Assert.Equal(new[] { "Init", "Etape1", "Etape2" }, sections.Select(x => x.GetMessage(13)!.Get(1)!.String).ToArray());
            Assert.DoesNotContain(NewMapBuilder.PortalPath, LevelBuilder.CharacterRefs(level).Concat(System.Text.RegularExpressions.Regex.Matches(System.Text.Encoding.UTF8.GetString(back.Find("LevelData", LevelPath)!.Payload), "objects/mes_niveaux/[a-z_]+").Select(m => m.Value)));
            string who = isBoss ? final : NewMapBuilder.BossCopyFolder + "chrsor4karate_l3_goro";
            if (!isBoss)
            {
                // Ennemi ordinaire : copie marquée « boss » (barre de vie), déclarée avec les dépendances de l'original.
                var copy = ProtoMessage.Parse(back.Find("CharacterData", who)!.Payload);
                Assert.Equal(1UL, copy.Get(25)!.Varint);
                Assert.Equal(0UL, ProtoMessage.Parse(back.Find("CharacterData", final)!.Payload).Get(25)!.Varint);
                Assert.NotEmpty(NewMapBuilder.DepsOf(back, who, "CharacterData"));
            }
            var lastSpawns = Spawns(sections[2]).Select(sp => sp.GetMessage(1)!.Get(1)!.String).ToList();
            Assert.Equal(who, lastSpawns[^1]); // il arrive en dernier
            var nodes = sections[2].GetMessage(13)!.GetAll(6).Select(f => f.AsMessage()!).ToList();
            var wave = nodes.Select(n => n.GetMessage(9)).OfType<ProtoMessage>().Select(t => t.GetAll(1).Select(k => k.AsMessage()!.GetMessage(2)!).ToList()).First(f => f.Any(x => x.Get(44) != null));
            Assert.Contains(wave, f => f.Get(54) != null); // barre de vie du boss
            Assert.Contains(wave, f => f.GetMessage(19)?.GetMessage(1)?.Get(1)?.String == "5");
            var end = nodes.First(n => n.Get(1)?.Varint == 5 && n.GetMessage(9) != null).GetMessage(9)!;
            Assert.Equal(0UL, end.Get(3)!.Varint);
            var fns = end.GetAll(1).Select(k => k.AsMessage()!).OrderBy(k => k.Get(1)!.Varint).Select(k => k.GetMessage(2)!).ToList();
            Assert.Equal(who, fns[0].GetMessage(48)!.GetMessage(2)!.Get(1)!.String); // attendre sa mort
            Assert.Equal(1UL, fns[0].GetMessage(48)!.Get(3)!.Varint);
            Assert.Contains(fns, f => f.Get(83) != null);
            Assert.Contains(fns, f => f.Get(84) != null);
            Assert.Contains(fns, f => f.Get(11) != null);
            Assert.True(Sor4.Core.Story.StoryCampaign.EndsChapter(back, LevelPath));
        }
    }
}
