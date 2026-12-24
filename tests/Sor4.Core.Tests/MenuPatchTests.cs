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
