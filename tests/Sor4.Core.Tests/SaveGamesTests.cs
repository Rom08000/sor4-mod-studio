using Sor4.Core.Game;

namespace Sor4.Core.Tests;

public class SaveGamesTests
{
    [Fact]
    public void Copie_Puis_Retour_Garde_La_Sauvegarde_Remplacee()
    {
        using var tmp = new TempDir();
        string saveDir = Path.Combine(tmp.Path, "jeu"), copies = Path.Combine(tmp.Path, "copies");
        Directory.CreateDirectory(saveDir);
        File.WriteAllText(Path.Combine(saveDir, "Save.bin"), "v1");
        File.WriteAllText(Path.Combine(saveDir, "Save.temp.bin"), "v1");
        var t = new DateTime(2026, 12, 21, 10, 0, 0);
        var sg = new SaveGames(copies, saveDir, () => false, () => t);

        var c1 = sg.Backup("avant boss!");
        Assert.EndsWith("2026-12-21_10-00-00_avantboss.bin", c1.Path);
        Assert.Equal("avantboss", c1.Label);

        File.WriteAllText(sg.SavePath, "v2");
        t = t.AddMinutes(5);
        var before = sg.Restore(c1);
        Assert.Equal("v1", File.ReadAllText(sg.SavePath));
        Assert.Equal("v1", File.ReadAllText(Path.Combine(saveDir, "Save.temp.bin")));
        Assert.Equal("v2", File.ReadAllText(before!.Path));
        Assert.Equal("avant retour", before.Label);
        Assert.Equal(2, sg.List().Count);
        Assert.Equal(before.Path, sg.List()[0].Path);

        sg.Delete(c1);
        Assert.Single(sg.List());
    }

    [Fact]
    public void Retour_Refuse_Si_Le_Jeu_Tourne_Et_Copie_Sans_Sauvegarde_Expliquee()
    {
        using var tmp = new TempDir();
        string saveDir = Path.Combine(tmp.Path, "jeu"), copies = Path.Combine(tmp.Path, "copies");
        var sg = new SaveGames(copies, saveDir, () => true);
        Assert.Throws<FileNotFoundException>(() => sg.Backup());
        Directory.CreateDirectory(saveDir);
        File.WriteAllText(sg.SavePath, "v1");
        var c = sg.Backup();
        Assert.Throws<GameRunningException>(() => sg.Restore(c));
        Assert.Throws<InvalidOperationException>(() => sg.Delete(new SaveCopy(sg.SavePath, DateTime.Now, 2, "")));
    }
}
