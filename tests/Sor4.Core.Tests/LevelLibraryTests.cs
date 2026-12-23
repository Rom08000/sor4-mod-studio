using Sor4.Core.Game;
using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class LevelLibraryTests : IDisposable
{
    private readonly string _dir = Path.Combine(Path.GetTempPath(), "sor4-lib-" + Guid.NewGuid().ToString("N")[..8]);

    public void Dispose() { try { Directory.Delete(_dir, true); } catch (IOException) { } }

    private static RgbaImage Img(int w, int h, byte v) => new(w, h, Enumerable.Repeat(v, w * h * 4).ToArray(), false);

    private static CustomLevel Level(string name)
    {
        var s = new NewMapSpec { WidthPx = 8000, HeightPx = MapImage.StandardHeight };
        s.Stops.Add(new MapStop { Enemies = { new() { Character = "characters/sor4_enemies/galsia/chrsor4_l0_galsia", Count = 3 } } });
        NewMapBuilder.Spread(s);
        return new CustomLevel { Name = name, Map = s };
    }

    private static CustomLevel Fresh(string name, int width) { var l = Level(name); l.Map!.WidthPx = width; return l; }

    private static RgbaImage Decode(string f) => TextureCodec.DecodePng(File.ReadAllBytes(f));

    [Fact]
    public void Each_level_gets_its_own_folder_and_is_read_back()
    {
        var lib = new LevelLibrary(_dir);
        var a = Level("Quai: 9?");
        lib.Save(a, Img(100, 1400, 9));
        Assert.Equal("Quai 9", a.FolderName);
        Assert.True(File.Exists(Path.Combine(_dir, "Quai 9", "fond.png")));
        var b = Level("Quai 9");
        lib.Save(b, Img(100, 1400, 9));
        Assert.Equal("Quai 9 2", b.FolderName);
        // Renommer le niveau renomme son dossier.
        a.Name = "Port";
        lib.Save(a, null);
        Assert.Equal("Port", a.FolderName);
        Assert.False(Directory.Exists(Path.Combine(_dir, "Quai 9")));
        var rep = lib.Scan(Decode, Fresh);
        Assert.Equal(new[] { a.Id, b.Id }.OrderBy(x => x), rep.Found.Select(l => l.Id).OrderBy(x => x));
        Assert.Empty(rep.Imported);
    }

    [Fact]
    public void A_folder_of_images_becomes_a_new_level_and_a_copied_folder_gets_a_new_id()
    {
        var lib = new LevelLibrary(_dir);
        var a = Level("Docks");
        lib.Save(a, Img(100, 1400, 9));
        // Copie du dossier dans l'Explorateur.
        Directory.CreateDirectory(Path.Combine(_dir, "Docks copie"));
        foreach (var f in Directory.GetFiles(Path.Combine(_dir, "Docks"))) File.Copy(f, Path.Combine(_dir, "Docks copie", Path.GetFileName(f)));
        // Un sous-dossier avec deux images, un vide, un ignoré.
        string forest = lib.CreateFolder("Forêt");
        File.WriteAllBytes(Path.Combine(forest, "2.png"), TextureCodec.EncodePng(Img(3000, 1400, 50)));
        File.WriteAllBytes(Path.Combine(forest, "1.png"), TextureCodec.EncodePng(Img(700, 350, 200)));
        lib.CreateFolder("Vide");
        Directory.CreateDirectory(Path.Combine(_dir, "_corbeille", "Vieux"));
        File.WriteAllBytes(Path.Combine(_dir, "_corbeille", "Vieux", "x.png"), TextureCodec.EncodePng(Img(10, 10, 1)));

        var rep = lib.Scan(Decode, Fresh);
        Assert.Equal(2, rep.Found.Count);
        Assert.Equal(2, rep.Found.Select(l => l.Id).Distinct().Count());
        Assert.Equal("Docks copie", rep.Found.Single(l => l.Id != a.Id).FolderName);
        var f2 = Assert.Single(rep.Imported);
        Assert.Equal("Forêt", f2.Name);
        Assert.Equal(NewMapSpec.SourceImage, f2.Map!.Source);
        var map = Decode(Path.Combine(forest, "fond.png"));
        Assert.Equal(1400, map.Height);
        Assert.Equal(Math.Max(NewMapBuilder.MinWidthPx, 2800 + 3000 - 160), map.Width);   // 1.png agrandie à 1 400 px de haut, puis 2.png
        Assert.Equal(200, map.Pixels[0]);
        Assert.Equal(new[] { "Vide" }, rep.Waiting);
        // Actualiser une 2e fois : le niveau importé est relu, pas recréé.
        var again = lib.Scan(Decode, Fresh);
        Assert.Empty(again.Imported);
        Assert.Contains(again.Found, l => l.Id == f2.Id);
        // Supprimer : le dossier part dans la corbeille.
        lib.MoveToTrash(f2);
        Assert.False(Directory.Exists(forest));
        Assert.DoesNotContain(lib.Scan(Decode, Fresh).Found, l => l.Id == f2.Id);
    }

    [Fact]
    public void Old_levels_are_moved_into_the_folder_and_follow_a_folder_change()
    {
        string app = Path.Combine(_dir, "app");
        using var tmp = new TempDir();
        var fake = new FakeGame(tmp, "123");
        var studio = new ModStudio(fake.Locate(), new AppPaths(app), () => false);
        var old = Level("Ancien");
        studio.State.Levels.Add(old);
        Directory.CreateDirectory(Path.GetDirectoryName(studio.OldLevelImagePath(old.Id))!);
        File.WriteAllBytes(studio.OldLevelImagePath(old.Id), TextureCodec.EncodePng(Img(50, 1400, 7)));

        var (rep, missing) = studio.SyncLevelsFolder(Decode, Fresh);
        Assert.Empty(missing);
        Assert.Equal("Ancien", studio.State.Levels.Single().FolderName);
        Assert.Equal(Path.Combine(studio.Paths.DefaultLevels, "Ancien", "fond.png"), studio.LevelImagePath(old.Id));
        Assert.True(File.Exists(studio.LevelImagePath(old.Id)));

        string other = Path.Combine(_dir, "autre");
        File.WriteAllText(Path.Combine(studio.Paths.DefaultLevels, "Ancien", "notes.txt"), "à moi");
        Assert.Equal(1, studio.ChangeLevelsFolder(other));
        Assert.Equal(Path.GetFullPath(other), studio.LevelsFolder);
        Assert.True(File.Exists(Path.Combine(other, "Ancien", "fond.png")));
        Assert.True(File.Exists(Path.Combine(other, "Ancien", "notes.txt")));
        Assert.True(File.Exists(Path.Combine(studio.Paths.DefaultLevels, "Ancien", "fond.png")));   // rien d'effacé
        Directory.Delete(Path.Combine(other, "Ancien"), true);
        var (_, gone) = studio.SyncLevelsFolder(Decode, Fresh);
        Assert.Equal(old.Id, Assert.Single(gone).Id);
    }
}
