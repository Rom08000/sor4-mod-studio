using Sor4.Core.Levels;
using Xunit;

namespace Sor4.Core.Tests;

public class MapAnalysisTests
{
    [Theory]
    [InlineData("C:/cartes/11_egouts.png", "egouts")]
    [InlineData("07_station-balneaire.jpg", "station balneaire")]
    [InlineData("4_prison-en-revolte.png", "prison en revolte")]
    public void Scene_comes_from_the_file_name(string file, string scene) => Assert.Equal(scene, MapAnalyzer.SceneFromFileName(file));

    [Fact]
    public void Diagnostic_hides_the_user_folder_and_keys()
    {
        var text = Diagnostics.Build(new Diagnostics.Input("0.1.56", @"C:\Users\Bob\Games\SOR4", "123", true, false, false, "groq", 27, 12, true,
            new[] { "Jeu : C:\\Users\\Bob\\x", "clé sk-abcdefghijklmnop", "Authorization: Bearer abc.def" }), @"C:\Users\Bob");
        Assert.DoesNotContain("Bob", text);
        Assert.DoesNotContain("sk-abcdefghijklmnop", text);
        Assert.DoesNotContain("abc.def", text);
        Assert.Contains("NON prise en charge", text);
        Assert.Contains("0.1.56", text);
    }

    [Fact]
    public void Without_ai_only_what_the_place_calls_for_is_added()
    {
        var sewer = MapAnalyzer.FromScene(MapAnalyzer.SceneFromFileName("11_egouts.png"), 6);   // sans accent
        Assert.Equal("torche", sewer.Lights);
        Assert.False(sewer.ByAi);
        var prison = MapAnalyzer.FromScene("prison en revolte", 6);
        Assert.Equal(new[] { StopEvent.Gate }, prison.Events);
        var beach = MapAnalyzer.FromScene("station balneaire", 6);   // lieu moderne : rien au hasard
        Assert.Null(beach.Lights);
        Assert.Null(beach.Ambience);
        Assert.Empty(beach.Events);
        Assert.Empty(MapAnalyzer.FromScene("prison", 2).Events);    // pas d'étape du milieu
    }

    [Fact]
    public void Ai_answer_keeps_only_what_exists_in_the_game()
    {
        var a = MapAnalyzer.Parse("Voici : {\"scene\": \"Un égout sombre\", \"ambience\": \"neige\", \"flames\": \"torche\", \"events\": [\"grille\", \"rocher\", \"porte\", \"lance-flammes\"], \"why\": \"des murs de pierre\"}", "x", 6)!;
        Assert.Equal("Un égout sombre", a.Scene);
        Assert.Null(a.Ambience);                       // la neige n'existe pas dans le jeu
        Assert.Equal("torche", a.Lights);
        Assert.Equal(new[] { StopEvent.Gate, StopEvent.DoorBreak }, a.Events);   // 2 au plus
        Assert.True(a.ByAi);
        Assert.Single(MapAnalyzer.Parse("{\"events\": [\"grille\", \"porte\"]}", "x", 3)!.Events);   // 1 étape du milieu
        Assert.Null(MapAnalyzer.Parse("pas de JSON", "x", 6));
    }

    [Fact]
    public void Apply_sets_the_map_and_keeps_drawn_flames()
    {
        var spec = new NewMapSpec();
        for (int i = 0; i < 5; i++) spec.Stops.Add(new MapStop());
        MapAnalyzer.Apply(spec, new MapAnalysis("égout", "poussiere", "torche", new[] { StopEvent.Gate }, true), new Random(1));
        Assert.Equal("poussiere", spec.Ambience);
        Assert.Equal("torche", spec.AutoLights);
        Assert.Equal(1, spec.Stops.Count(s => s.Event == StopEvent.Gate));
        Assert.Equal(StopEvent.None, spec.Stops[0].Event);
        Assert.Equal(StopEvent.None, spec.Stops[^1].Event);
        spec.Lights.Add(new MapLight { Kind = "torche", XPx = 100, YPx = 300 });   // décor aux flammes dessinées
        MapAnalyzer.Apply(spec, new MapAnalysis("égout", null, "torche", Array.Empty<StopEvent>(), true), new Random(1));
        Assert.Null(spec.AutoLights);
    }

    [Fact]
    public void Events_seen_on_the_image_go_to_the_nearest_middle_stop()
    {
        var a = MapAnalyzer.Parse("{\"events\": [{\"kind\": \"porte\", \"x\": 0.62}, {\"kind\": \"grille\", \"x\": 0.05}]}", "rue", 6)!;
        Assert.Equal(new double?[] { 0.62, 0.05 }, a.Spots);
        var spec = new NewMapSpec();
        foreach (var pos in new[] { 0.05, 0.25, 0.45, 0.65, 0.85, 0.97 }) spec.Stops.Add(new MapStop { Position = pos });
        for (int seed = 0; seed < 5; seed++)
        {
            MapAnalyzer.Apply(spec, a, new Random(seed));
            Assert.Equal(StopEvent.DoorBreak, spec.Stops[3].Event);   // 0.62 ➜ étape à 0.65
            Assert.Equal(StopEvent.Gate, spec.Stops[1].Event);        // 0.05 ➜ jamais la 1re étape : la plus proche du milieu
            Assert.Equal(2, spec.Stops.Count(s => s.Event != StopEvent.None));
        }
    }

    [Fact]
    public void Several_levels_are_placed_from_the_chosen_chapter()
    {
        var slots = new List<string> { "a", "b", "c" };
        Assert.Equal(3, MyStorySlots.PlaceMany(slots, new[] { "x", "y", "z" }, 1));
        Assert.Equal(new[] { "a", "x", "y", "z" }, slots);   // b et c reviennent dans la liste, z en dernier
        var empty = new List<string>();
        Assert.Equal(2, MyStorySlots.PlaceMany(empty, new[] { "p", "q" }, 7));
        Assert.Equal(new[] { "p", "q" }, empty);             // pas de trou
        var full = Enumerable.Range(0, 12).Select(i => "n" + i).ToList();
        Assert.Equal(2, MyStorySlots.PlaceMany(full, new[] { "x", "y", "z" }, 10));
        Assert.Equal(12, full.Count);
        Assert.Equal(new[] { "x", "y" }, full.Skip(10));
    }
}
