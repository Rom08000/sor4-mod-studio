using Sor4.Core.Levels;
using Sor4.Core.Story;
using Xunit;

namespace Sor4.Core.Tests;

public class StandardBackgroundsTests
{
    [Fact]
    public void Catalogue_is_read_and_files_are_checked()
    {
        var bytes = new byte[] { 1, 2, 3 };
        string sha = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(bytes)).ToLowerInvariant();
        var list = StandardBackgrounds.Parse($"[{{\"id\":\"rue\",\"label\":\"Rue\",\"scene\":\"une rue\",\"width\":21000,\"size\":3,\"sha256\":\"{sha}\"}}]");
        var bg = Assert.Single(list);
        Assert.EndsWith("/releases/download/fonds-v1/rue.jpg", bg.Url);
        string f = Path.GetTempFileName();
        try
        {
            File.WriteAllBytes(f, bytes); Assert.True(StandardBackgrounds.IsValid(f, bg));
            File.WriteAllBytes(f, new byte[] { 1, 2, 4 }); Assert.False(StandardBackgrounds.IsValid(f, bg));
        }
        finally { File.Delete(f); }
        Assert.Throws<InvalidDataException>(() => StandardBackgrounds.Parse($"[{{\"id\":\"../x\",\"label\":\"x\",\"scene\":\"x\",\"width\":1,\"size\":3,\"sha256\":\"{sha}\"}}]"));
    }

    [Fact]
    public void Level_order_moves_up_and_down()
    {
        var l = new List<string> { "a", "b", "c", "d" };
        Assert.True(LevelOrder.Move(l, 0, 2)); Assert.Equal("bcad", string.Concat(l));
        Assert.True(LevelOrder.Move(l, 3, 0)); Assert.Equal("dbca", string.Concat(l));
        Assert.True(LevelOrder.Move(l, 1, 9)); Assert.Equal("dcab", string.Concat(l));
        Assert.False(LevelOrder.Move(l, 2, 2)); Assert.False(LevelOrder.Move(l, -1, 0));
    }

    [Fact]
    public void Level_numbers_are_the_game_chapters()
    {
        CustomLevel L(string id) => new() { Id = id, Map = new NewMapSpec() };
        var levels = new List<CustomLevel> { L("a"), L("b"), L("c"), L("d") };
        // L'histoire jouée met « c » au chapitre 1, « a » au chapitre 2 (avec « b ») ; « d » n'y est pas.
        var chapters = new List<IReadOnlyList<string>>
        {
            new[] { levels[2].StagePath(0) },
            new[] { levels[0].StagePath(0), levels[1].StagePath(0) },
            new[] { "levels/origine/stage3" },
        };
        var no = LevelOrder.ChapterNumbers(levels, chapters);
        Assert.Equal(2, no["a"]); Assert.Equal(2, no["b"]); Assert.Equal(1, no["c"]);
        Assert.False(no.ContainsKey("d"));
    }

    [Fact]
    public void Existing_maps_follow_the_scene_and_fit_the_stops()
    {
        var pool = new List<MapChoice>
        {
            new("a", "Discothèque", "une discothèque néon, piste de danse", 21000),
            new("b", "Égouts", "des égouts voûtés en briques", 21000),
            new("c", "Gare", "le hall d'une vieille gare", 10000),
        };
        var got = ExistingMaps.Assign(new[] { "les égouts sous la ville", "une boîte de nuit, piste de danse et néons", "un quai" }, pool, new Random(1));
        Assert.Equal(new[] { "b", "a", "c" }, got.Select(m => m.Key));
        Assert.Equal(4, ExistingMaps.Assign(new[] { "x", "y", "z", "w" }, pool, new Random(2)).Count);

        var spec = new NewMapSpec();
        for (int i = 0; i < 8; i++) spec.Stops.Add(new MapStop { Enemies = { new StopEnemy { Character = "e" + i, Count = 1 } } });
        ExistingMaps.FitTo(spec, pool[2]);
        Assert.Equal(2, spec.Stops.Count);
        NewMapBuilder.Validate(spec, _ => true);
        Assert.Equal("e0", spec.Stops[0].Enemies[0].Character);
        Assert.Equal("e7", spec.Stops[^1].Enemies[0].Character);
        Assert.Equal(NewMapSpec.SourceImage, spec.Source);
        Assert.Equal(10000, spec.WidthPx);
    }
}
