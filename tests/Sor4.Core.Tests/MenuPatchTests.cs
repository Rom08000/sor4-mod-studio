using Sor4.Core.Game;

namespace Sor4.Core.Tests;

public class MenuPatchTests
{
    private const long Base = 0x140000000, StubAt = 0x13FF00000;

    private static Func<long, int, byte[]?> FakeGame(MenuPatch p, bool known = true)
    {
        var mem = new byte[0x600000 + 0x100];
        if (known) foreach (var (rva, bytes) in p.Expected) bytes.CopyTo(mem, rva);
        return (rva, n) => rva + n <= mem.Length ? mem.AsSpan((int)rva, n).ToArray() : null;
    }

    [Fact]
    public void The_menu_patch_is_embedded_and_recognises_the_known_game()
    {
        var p = MenuPatch.Load();
        Assert.True(p.Stub.Length > 600);
        Assert.Equal(8, p.Expected.Count());
        Assert.True(p.Matches(FakeGame(p)));
        Assert.False(p.Matches(FakeGame(p, known: false)));   // autre version : rien n'est modifié
        Assert.Equal("-noonline", MenuPatch.LaunchArgument);
    }

    /// <summary>Petit exécutable PE factice : une section qui couvre tout le code, octets attendus ou non.</summary>
    private static string FakeExe(MenuPatch p, bool known)
    {
        const int raw = 0x400, size = 0x600000;
        var b = new byte[raw + size];
        b[0] = (byte)'M'; b[1] = (byte)'Z';
        BitConverter.GetBytes(0x80).CopyTo(b, 0x3c);
        BitConverter.GetBytes(0x4550u).CopyTo(b, 0x80);
        BitConverter.GetBytes((ushort)1).CopyTo(b, 0x86);        // 1 section
        BitConverter.GetBytes((ushort)0xF0).CopyTo(b, 0x94);     // taille de l'en-tête optionnel
        int s = 0x80 + 24 + 0xF0;
        BitConverter.GetBytes((uint)size).CopyTo(b, s + 8);      // taille virtuelle
        BitConverter.GetBytes(0x1000u).CopyTo(b, s + 12);        // adresse virtuelle
        BitConverter.GetBytes((uint)size).CopyTo(b, s + 16);     // taille dans le fichier
        BitConverter.GetBytes((uint)raw).CopyTo(b, s + 20);      // position dans le fichier
        if (known) foreach (var (rva, bytes) in p.Expected) bytes.CopyTo(b, raw + (int)rva - 0x1000);
        string f = Path.Combine(Path.GetTempPath(), $"sor4-{Guid.NewGuid():N}.exe");
        File.WriteAllBytes(f, b);
        return f;
    }

    [Fact]
    public void The_game_file_is_checked_before_launch()
    {
        var p = MenuPatch.Load();
        string ok = FakeExe(p, true), other = FakeExe(p, false);
        try
        {
            Assert.True(MenuPatch.CheckFile(ok));
            Assert.False(MenuPatch.CheckFile(other));             // jeu mis à jour : message clair, pas de -noonline
            Assert.Null(MenuPatch.CheckFile(ok + ".absent"));
        }
        finally { File.Delete(ok); File.Delete(other); }
    }

    /// <summary>Avec SOR4_REAL_EXE (chemin d'un vrai SOR4.exe pris en charge, Steam protégé ou non) : contrôle sur le vrai fichier.</summary>
    [Fact]
    public void The_real_game_file_is_recognised_when_available()
    {
        string? f = Environment.GetEnvironmentVariable("SOR4_REAL_EXE");
        if (string.IsNullOrEmpty(f) || !File.Exists(f)) return;
        Assert.True(MenuPatch.CheckFile(f));
    }

    [Fact]
    public void Jumps_and_addresses_point_to_the_added_code_and_the_game()
    {
        var p = MenuPatch.Load();
        var stub = p.BuildStub(Base, StubAt);
        foreach (var (off, kind, v) in p.Fixups)
            Assert.Equal(kind == 'G' ? Base + v : StubAt + v, BitConverter.ToInt64(stub, off));
        var sites = p.BuildSites(Base, StubAt, FakeGame(p));
        Assert.Equal(6, sites.Count);                          // bloc du menu (3 points) + 4 autres + 1 en place = 6 écritures
        var menu = sites[0];
        Assert.Equal(0x32aaf8, menu.Rva);
        Assert.Equal(0xE9, menu.Bytes[0]);
        long target = Base + menu.Rva + 5 + BitConverter.ToInt32(menu.Bytes, 1);
        Assert.Equal(StubAt + 0xc0, target);                   // libellé de l'entrée : code ajouté
        var flow = sites.Single(s => s.Rva == 0x5bf90d);
        Assert.Equal(Convert.FromHexString("837e08010f85a3000000"), flow.Bytes);
    }
}
