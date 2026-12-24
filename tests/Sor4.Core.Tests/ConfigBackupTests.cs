using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class ConfigBackupTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sor4-cfg-" + Guid.NewGuid().ToString("N")[..8]);
    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private static CustomLevel Level(string name)
    {
        var s = new NewMapSpec { WidthPx = 8000, HeightPx = MapImage.StandardHeight };
        s.Stops.Add(new MapStop { Enemies = { new() { Character = "characters/sor4_enemies/galsia/chrsor4_l0_galsia", Count = 3 } } });
        NewMapBuilder.Spread(s);
        return new CustomLevel { Name = name, Map = s };
    }

    [Fact]
    public void Export_then_restore_on_another_pc_brings_back_levels_images_and_stories()
    {
        var libA = new LevelLibrary(Path.Combine(_dir, "a"));
        var a = new StudioState();
        var lv = Level("Docks");
        libA.Save(lv, new RgbaImage(10, 10, Enumerable.Repeat((byte)7, 400).ToArray(), false));
        a.Levels.Add(lv);
        a.Stories.Add(new CustomStory { Name = "Ma saga" });
        a.Ai.ImageProvider = Sor4.Core.Ai.AiSettings.Local;
        string file = Path.Combine(_dir, "conf" + ConfigBackup.Extension);
        Assert.Equal(1, ConfigBackup.Export(a, libA, file, withImages: true, "0.1.48"));

        // Autre PC : un niveau et une histoire à lui, qui doivent rester.
        var libB = new LevelLibrary(Path.Combine(_dir, "b"));
        var b = new StudioState();
        var mine = Level("Le mien");
        libB.Save(mine, null);
        b.Levels.Add(mine);
        b.Stories.Add(new CustomStory { Name = "Ma saga", Chapters = { new() { "x" } } });
        b.Stories.Add(new CustomStory { Name = "Autre" });
        var rep = ConfigBackup.Restore(b, libB, file, Path.Combine(_dir, "secours"), "0.1.48");

        Assert.Equal(1, rep.Images);
        Assert.True(File.Exists(rep.SafetyCopy));
        Assert.Equal(new[] { "Le mien", "Docks" }, b.Levels.Select(l => l.Name));
        Assert.True(File.Exists(Path.Combine(libB.FolderOf(b.Levels[1]), LevelLibrary.ImageFile)));
        Assert.Empty(b.Stories.Single(s => s.Name == "Ma saga").Chapters);   // remplacée par celle du fichier
        Assert.Contains(b.Stories, s => s.Name == "Autre");
        Assert.Equal(Sor4.Core.Ai.AiSettings.Local, b.Ai.ImageProvider);

        // Restaurer deux fois ne double rien.
        ConfigBackup.Restore(b, libB, file, Path.Combine(_dir, "secours"), "0.1.48");
        Assert.Equal(2, b.Levels.Count);
        string notConfig = Path.Combine(_dir, "autre.zip");
        System.IO.Compression.ZipFile.Open(notConfig, System.IO.Compression.ZipArchiveMode.Create).Dispose();
        Assert.Throws<InvalidDataException>(() => ConfigBackup.Read(notConfig));
    }
}
