using Sor4.Core.Formats;
using Sor4.Core.Levels;
using Sor4.Core.Story;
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

    [Fact]
    public void Automatic_flames_get_a_painted_support_exactly_under_them()
    {
        var s = Spec(null, StopEvent.None, StopEvent.None, StopEvent.None);
        s.AutoLights = "torche";
        var lights = MapSupports.Effective(s);
        Assert.InRange(lights.Count, 3, 60);
        Assert.All(lights, l => { Assert.True(l.Support && l.Auto); Assert.InRange(l.XPx, 0, s.WidthPx); Assert.True(l.YPx > s.FloorTopPx); });
        Assert.Empty(s.Lights); // recalculées, jamais enregistrées
        var img = MapImage.Generate(s.WidthPx, s.HeightPx, s.FloorBottomPx, s.FloorTopPx);
        var painted = MapSupports.Paint(img, s);
        int Diff(int x, int yTop) { int i = (yTop * img.Width + x) * 4; return Math.Abs(painted.Pixels[i] - img.Pixels[i]) + Math.Abs(painted.Pixels[i + 1] - img.Pixels[i + 1]); }
        var l0 = lights[0];
        Assert.True(Diff(l0.XPx, s.HeightPx - l0.YPx + 20) > 30);       // manche de la torche sous la flamme
        Assert.Equal(0, Diff(l0.XPx + 400, s.HeightPx - l0.YPx + 20));  // rien entre deux supports
        Assert.Same(img, MapSupports.Paint(img, Spec(null, StopEvent.None)));
        // Chandelier posé à la main : trois bougies.
        var hand = Spec(null, StopEvent.None);
        hand.Lights.Add(new MapLight { Kind = "bougie", XPx = 900, YPx = 700, Support = true });
        Assert.Equal(3, MapSupports.Effective(hand).Count(l => l.Kind == "bougie"));
    }

    [Fact]
    public void Broken_door_gets_a_painted_doorway_behind_it()
    {
        var s = Spec(null, StopEvent.None, StopEvent.DoorBreak);
        var img = MapImage.Generate(s.WidthPx, s.HeightPx, s.FloorBottomPx, s.FloorTopPx);
        int x = Assert.Single(MapEffects.DoorwaysPx(s));
        Assert.InRange(x, 0, s.WidthPx);
        var painted = MapSupports.Paint(img, s);
        int foot = s.HeightPx - s.FloorTopPx + 20;
        int Lum(RgbaImage im, int px, int py) { int i = (py * im.Width + px) * 4; return im.Pixels[i] + im.Pixels[i + 1] + im.Pixels[i + 2]; }
        Assert.True(Lum(painted, x + 40, foot - 300) < 120);                 // ouverture sombre juste derrière la porte
        Assert.NotEqual(Lum(img, x - 150, foot - 300), Lum(painted, x - 150, foot - 300)); // mur autour
        Assert.Equal(Lum(img, x - 1200, foot - 300), Lum(painted, x - 1200, foot - 300));  // rien ailleurs
        Assert.Same(img, MapSupports.Paint(img, Spec(null, StopEvent.FlameThrowers)));
    }

    [Fact]
    public void Prison_gate_gets_a_painted_cell_behind_it()
    {
        var s = Spec(null, StopEvent.Gate, StopEvent.None);
        var img = MapImage.Generate(s.WidthPx, s.HeightPx, s.FloorBottomPx, s.FloorTopPx);
        int x = Assert.Single(MapEffects.GatesPx(s));
        Assert.InRange(x, 0, s.WidthPx);
        var painted = MapSupports.Paint(img, s);
        int foot = s.HeightPx - s.FloorTopPx + 40;
        int Lum(RgbaImage im, int px, int py) { int i = (py * im.Width + px) * 4; return im.Pixels[i] + im.Pixels[i + 1] + im.Pixels[i + 2]; }
        Assert.True(Lum(painted, x + 70, foot - 300) < 150);                 // intérieur sombre derrière les barreaux
        Assert.True(Lum(painted, x + 330, foot - 300) < 150);                // jusqu'au bord droit de la grille
        Assert.NotEqual(Lum(img, x - 300, foot - 300), Lum(painted, x - 300, foot - 300)); // mur autour
        Assert.Equal(Lum(img, x + 1500, foot - 300), Lum(painted, x + 1500, foot - 300));  // rien ailleurs
    }

    [Fact]
    public void Scene_picks_matching_effects_and_ai_answer_is_checked()
    {
        var rnd = new Random(1);
        Assert.Equal("pluie", MapEffects.SuggestAmbience("une ruelle sous la pluie", rnd));
        Assert.Equal("petales", MapEffects.SuggestAmbience("un jardin japonais", rnd));
        Assert.Equal("torche", MapEffects.SuggestLights("les égouts de la ville"));
        Assert.Equal("feu", MapEffects.SuggestLights("les docks la nuit"));
        Assert.Null(MapEffects.SuggestLights("un centre commercial moderne"));
        Assert.Null(MapEffects.SuggestLights("un passeport perdu")); // mot entier : « port » ne compte pas ici
        Assert.Equal(StopEvent.Gate, MapEffects.SuggestEvent("le commissariat et ses cellules", rnd));
        Assert.Equal(StopEvent.FlameThrowers, MapEffects.SuggestEvent("une usine désaffectée", rnd));
        var r = new StoryRequest { Levels = 2, Seed = 1 };
        var (_, ideas) = StoryGenerator.ParseDesign("{\"levels\":[{\"name\":\"A\",\"scene\":\"temple\",\"families\":[\"galsia\"],\"ambience\":\"neige\",\"flames\":\"Torche\",\"events\":[\"grille\",\"rocher\",\"porte\",\"lance-flammes\"]}," +
            "{\"name\":\"B\",\"scene\":\"les égouts\",\"families\":[\"galsia\"]}]}", r);
        Assert.Null(ideas[0].Ambience);                        // la neige n'existe pas dans le jeu
        Assert.Equal("torche", ideas[0].Lights);
        Assert.Equal(new[] { StopEvent.Gate, StopEvent.DoorBreak }, ideas[0].Events); // 2 au plus, inconnus ignorés
        Assert.Equal("torche", ideas[1].Lights);               // non précisé par l'IA : choisi d'après le lieu
    }

    [Fact]
    public void Events_never_land_on_the_first_or_the_boss_stop()
    {
        var s = Spec(null, StopEvent.None, StopEvent.None, StopEvent.None, StopEvent.None);
        for (int seed = 0; seed < 30; seed++)
        {
            MapEffects.AssignEvents(s, new[] { StopEvent.Gate, StopEvent.FlameThrowers, StopEvent.DoorBreak }, new Random(seed));
            Assert.Equal(StopEvent.None, s.Stops[0].Event);
            Assert.Equal(StopEvent.None, s.Stops[^1].Event);
            Assert.Equal(2, s.Stops.Count(st => st.Event != StopEvent.None));
        }
    }

    [Fact]
    public void Ready_made_background_flames_replace_automatic_supports()
    {
        var s = Spec(null, StopEvent.None, StopEvent.None);
        s.AutoLights = "torche";
        var map = new MapChoice("decor:x", "X", "temple", 21000) { Lights = new[] { new MapLight { Kind = "torche", XPx = 458, YPx = 800 } } };
        ExistingMaps.FitTo(s, map);
        Assert.Null(s.AutoLights);
        var l = Assert.Single(MapSupports.Effective(s));
        Assert.False(l.Support);
        var bg = StandardBackgrounds.Parse("[{\"id\":\"t\",\"label\":\"T\",\"scene\":\"s\",\"width\":1,\"size\":1,\"sha256\":\"" + new string('a', 64) + "\",\"lights\":[{\"kind\":\"feu\",\"xPx\":5,\"yPx\":6}]}]");
        Assert.Equal(6, Assert.Single(bg[0].Lights).YPx);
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
            // L'image vient après les effets : à profondeur égale, le jeu dessine le premier par-dessus (sinon flammes cachées).
            Assert.Equal("fond", Dcr(entries).GetAll(5).Last().AsMessage()!.Get(1)!.String);
            var deps = NewMapBuilder.DepsOf(bf, NewMapBuilder.DecorPath("essai_fx"), "DecorData").Select(d => d.Name).ToList();
            Assert.Contains(amb.Anim, deps);
            Assert.Contains("animatedsprites/sor4/decor/sprtorch01", deps);
            // La torche est posée au pixel demandé (100 px = 1 unité), à l'échelle de son support dessiné (11.3 = flottants).
            var torch = fx.Last().GetMessage(11)!;
            Assert.Equal((long)Math.Round((NewMapBuilder.Left + 9) * 100), (long)torch.GetMessage(2)!.Get(1)!.Varint);
            Assert.Equal(WireType.Fixed32, torch.GetMessage(3)!.Get(1)!.Wire);
            Assert.InRange(torch.GetMessage(3)!.Get(1)!.Float, 0.1f, 0.5f); // torche du jeu à 0,2, agrandie de 20 %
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
