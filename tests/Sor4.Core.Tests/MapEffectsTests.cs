using Sor4.Core.Formats;
using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class MapEffectsTests
{
    private const string Galsia = "characters/sor4_enemies/galsia/chrsor4_l0_galsia";
    private const string LevelPath = "levels/mes_niveaux/essai_fx/etape1";

    private static NewMapSpec Spec(string? ambience, params StopEvent[] events)
    {
        var s = new NewMapSpec { WidthPx = NewMapBuilder.WidthFor(events.Length), HeightPx = MapImage.StandardHeight, Ambience = ambience };
        for (int i = 0; i < events.Length; i++)
            s.Stops.Add(new MapStop { Position = events.Length == 1 ? 0 : i / (double)(events.Length - 1), Event = events[i], Enemies = { new() { Character = Galsia, Count = 4 } } });
        return s;
    }

    private static ProtoMessage Dcr(List<BigfileEntry> entries) =>
        ProtoMessage.Parse(entries.First(e => e.TypeName == "DecorData").Payload).GetAll(8).Select(f => f.AsMessage()!).First(o => o.Get(1)?.String == "DCR");

    [Fact]
    public void Spec_copies_keep_ambience_lights_and_events()
    {
        var s = Spec("pluie", StopEvent.Gate);
        s.Lights.Add(new MapLight { Kind = "bougie", XPx = 10, YPx = 20 });
        var c = s.Clone();
        Assert.Equal("pluie", c.Ambience);
        Assert.Equal(20, Assert.Single(c.Lights).YPx);
        Assert.NotSame(s.Lights[0], c.Lights[0]);
        Assert.Equal(StopEvent.Gate, c.Stops[0].Clone().Event);
        Assert.Equal(2, MapEffects.GateCount(c.Stops[0]));
    }

    [SampleFact]
    public void Every_ambience_and_flame_comes_from_the_game_and_is_declared()
    {
        var bf = Samples.Vanilla();
        foreach (var amb in MapEffects.Ambiences)
        {
            var s = Spec(amb.Key, StopEvent.None);
            s.Lights.Add(new MapLight { Kind = "torche", XPx = 900, YPx = 600 });
            var entries = NewMapBuilder.Write(bf, "essai_fx", LevelPath, s);
            var fx = Dcr(entries).GetAll(5).Select(f => f.AsMessage()!).Where(o => o.Get(1)!.String.StartsWith("effet_")).ToList();
            Assert.True(fx.Count >= 3, amb.Key);
            var deps = NewMapBuilder.DepsOf(bf, NewMapBuilder.DecorPath("essai_fx"), "DecorData").Select(d => d.Name).ToList();
            Assert.Contains(amb.Anim, deps);
            Assert.Contains("animatedsprites/sor4/decor/sprtorch01", deps);
            // La torche est posée au pixel demandé (100 px = 1 unité), défilement identique au fond.
            var torch = fx.Last().GetMessage(11)!;
            Assert.Equal((long)Math.Round((NewMapBuilder.Left + 9) * 100), (long)torch.GetMessage(2)!.Get(1)!.Varint);
            Assert.Equal(1UL, torch.GetMessage(3)!.Get(1)!.Varint);
        }
        foreach (var k in MapEffects.LightKinds) Assert.NotEmpty(MapEffects.FindInDecors(bf, k.Anim).Objects);
    }

    [SampleFact]
    public void Stop_events_add_the_game_objects_and_their_triggers()
    {
        var bf = Samples.Vanilla();
        var entries = NewMapBuilder.Write(bf, "essai_fx", LevelPath, Spec(null, StopEvent.Gate, StopEvent.DoorBreak, StopEvent.FlameThrowers, StopEvent.None));
        var groups = ProtoMessage.Parse(entries.First(e => e.TypeName == "LevelData").Payload)
            .GetAll(101).Select(f => f.AsMessage()!.GetMessage(13)).OfType<ProtoMessage>().Where(g => g.Get(1)!.String.StartsWith("Etape")).ToList();
        string Text(ProtoMessage g) => System.Text.Encoding.UTF8.GetString(g.ToBytes());
        Assert.Contains(MapEffects.GateHazard, Text(groups[0]));
        Assert.Contains("Opening", Text(groups[0]));
        Assert.Contains("Closing", Text(groups[0]));
        // Deux des quatre ennemis sortent de la grille (personnages placés), deux viennent avec la vague.
        Assert.Equal(2, groups[0].GetAll(6).Select(f => f.AsMessage()!).Count(n => n.GetMessage(4)?.GetMessage(1)?.Get(1)?.String == Galsia));
        Assert.Contains(MapEffects.Door, Text(groups[1]));
        Assert.Contains("DoorBreak", Text(groups[1]));
        Assert.Contains(MapEffects.FlameThrower, Text(groups[2]));
        Assert.DoesNotContain("flame_thrower_left", Text(groups[2])); // pas de lien vers une buse absente
        Assert.DoesNotContain("door", Text(groups[3]));
        var deps = NewMapBuilder.DepsOf(bf, LevelPath, "LevelData").Select(d => d.Name).ToList();
        Assert.Contains(MapEffects.GateHazard, deps);
        Assert.Contains(MapEffects.Door, deps);
        Assert.Contains(MapEffects.FlameThrower, deps);
    }
}
