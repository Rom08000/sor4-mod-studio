using Sor4.Core.Survival;

namespace Sor4.Core.Tests;

public class SurvivalResumeTests
{
    private const long Base = 0x7FF700000000, Heap = 0x10000000, Gs = Heap + 0x100, Arr = Heap + 0x400, ArrType = Heap + 0x800, Fake = Heap + 0xA00;
    private const int Stride = 160;

    private sealed class FakeMemory : IGameMemory
    {
        public readonly byte[] Data = new byte[0x2000];
        public long ModuleBase => Base;
        public byte[]? Read(long a, int len)
        {
            if (a < Heap || a + len > Heap + Data.Length) return null;
            return Data.AsSpan((int)(a - Heap), len).ToArray();
        }
        public bool Write(long a, byte[] d) { d.CopyTo(Data, (int)(a - Heap)); return true; }
        public IEnumerable<(long, long)> WritableRegions() { yield return (Heap, Data.Length); }
        public void I64(long a, long v) => BitConverter.GetBytes(v).CopyTo(Data, (int)(a - Heap));
        public void I32(long a, int v) => BitConverter.GetBytes(v).CopyTo(Data, (int)(a - Heap));
        public int R32(long a) => BitConverter.ToInt32(Data, (int)(a - Heap));
    }

    private static FakeMemory Game(int continues, int stars, int frames = 500, int players = 1)
    {
        var m = new FakeMemory();
        m.I64(Gs, Base + SurvivalResumeEngine.GameStateTypeRva);
        m.I64(Gs + 24, Arr);
        m.I32(Gs + 64, frames);
        m.I64(Arr, ArrType);
        m.I32(Arr + 8, players);
        m.Data[ArrType - Heap] = Stride;
        for (int i = 0; i < players; i++) SetPlayer(m, i, continues, 100 << 16, stars);
        // Faux positif : même valeur de type mais contenu incohérent (ne doit jamais être modifié).
        m.I64(Fake, Base + SurvivalResumeEngine.GameStateTypeRva);
        m.Data[Fake + 157 - Heap] = 2;
        return m;
    }

    private static void SetPlayer(FakeMemory m, int i, int continues, int life, int stars)
    {
        long p = Arr + 16 + i * Stride;
        m.I32(p + 16, continues); m.I32(p + 20, life); m.I32(p + 32, stars);
    }

    private static int Continues(FakeMemory m, int i = 0) => m.R32(Arr + 16 + i * Stride + 16);
    private static int Stars(FakeMemory m, int i = 0) => m.R32(Arr + 16 + i * Stride + 32);

    private static SurvivalResumeEngine Engine(FakeMemory m, int lives = 3, int stars = 1, bool on = true) =>
        new(m, () => new SurvivalResumeSettings { Enabled = on, Lives = lives, Stars = stars });

    [Fact]
    public void Scan_Ignore_Les_Faux_Positifs()
    {
        var m = Game(0, 0);
        Assert.Equal(new[] { Gs }, Engine(m).Scan());
    }

    [Fact]
    public void Survie_Donne_Vies_Et_Etoiles_Une_Fois_Puis_Remet_Les_Etoiles_A_Chaque_Reprise()
    {
        var m = Game(0, 0, players: 2);
        var e = Engine(m, lives: 3, stars: 2);
        var ev = e.Tick();
        Assert.Single(ev);
        Assert.Equal(3, Continues(m, 0)); Assert.Equal(3, Continues(m, 1));
        Assert.Equal(2, Stars(m, 0)); Assert.Equal(2, Stars(m, 1));
        Assert.Equal(0, m.Data[Fake + 16 - Heap]);

        // Le joueur 2 utilise ses étoiles puis meurt : le jeu consomme une vie, on lui rend des étoiles.
        m.I32(Gs + 64, 900);
        SetPlayer(m, 1, 2, 100 << 16, 0);
        ev = e.Tick();
        Assert.Contains(ev, x => x.Contains("joueur 2"));
        Assert.Equal(2, Stars(m, 1));
        Assert.Equal(2, Continues(m, 1)); // pas de vie rendue : le nombre choisi est un total par partie

        // Le jeu remet 1 étoile pendant la réapparition : le minimum est rétabli.
        m.I32(Gs + 64, 950);
        SetPlayer(m, 1, 2, 100 << 16, 1);
        e.Tick();
        Assert.Equal(2, Stars(m, 1));

        // Pas de nouveau don tant que la partie continue.
        m.I32(Gs + 64, 1000);
        Assert.Empty(e.Tick());
    }

    [Fact]
    public void Reapparition_Detectee_Par_La_Vie_Et_Etoiles_Jusqu_A_25()
    {
        var m = Game(0, 0);
        var e = Engine(m, lives: 3, stars: 25);
        e.Tick();
        Assert.Equal(25, Stars(m));
        m.I32(Gs + 64, 700); SetPlayer(m, 0, 3, -5 << 16, 0); e.Tick();   // mort, vie sous zéro
        Assert.Equal(0, Stars(m));                                          // pas d'écriture pendant la mort
        m.I32(Gs + 64, 800); SetPlayer(m, 0, 3, 100 << 16, 1);              // réapparition
        Assert.Contains(e.Tick(), x => x.Contains("joueur 1"));
        Assert.Equal(25, Stars(m));
    }

    [Fact]
    public void Histoire_Avec_Des_Vies_N_Est_Pas_Modifiee()
    {
        var m = Game(2, 1);
        Assert.Empty(Engine(m).Tick());
        Assert.Equal(2, Continues(m)); Assert.Equal(1, Stars(m));
    }

    [Fact]
    public void Desactive_Ou_Debut_De_Niveau_Ne_Touche_A_Rien()
    {
        var m = Game(0, 0);
        Assert.Empty(Engine(m, on: false).Tick());
        Assert.Equal(0, Continues(m));
        var m2 = Game(0, 0, frames: 30);
        Assert.Empty(Engine(m2).Tick());
        Assert.Equal(0, Continues(m2));
    }

    [Fact]
    public void Nouvelle_Partie_Detectee_Une_Seule_Fois_Puis_Reprise_Possible()
    {
        // Relevé du 22/12 : compteur 2614 -> 2168 sans repartir de zéro ; la partie était redétectée 3 fois par seconde.
        var m = Game(0, 0, frames: 2614);
        var e = Engine(m, lives: 2);
        int nouvelles = 0;
        e.Diag = d => { if (d.StartsWith("nouvelle partie")) nouvelles++; };
        e.Tick();
        m.I32(Gs + 64, 2168); SetPlayer(m, 0, 0, 100 << 16, 0);
        for (int i = 0; i < 5; i++) { m.I32(Gs + 64, 2168 + i * 10); e.Tick(); }
        Assert.Equal(1, nouvelles);
        Assert.Equal(2, Continues(m));
        // Mort dans cette nouvelle partie : la reprise doit toujours jouer.
        SetPlayer(m, 0, 1, -5 << 16, 0); m.I32(Gs + 64, 2400);
        var ev = e.Tick().ToList();
        SetPlayer(m, 0, 1, 100 << 16, 0); m.I32(Gs + 64, 2500);
        ev.AddRange(e.Tick());
        Assert.Contains(ev, x => x.Contains("joueur 1"));
    }

    [Fact]
    public void Nouvelle_Partie_Redonne_Des_Vies()
    {
        var m = Game(0, 0);
        var e = Engine(m, lives: 2);
        e.Tick();
        Assert.Equal(2, Continues(m));
        // Nouvelle partie de Survie : le compteur d'images repart de zéro et les vies sont remises à 0 par le jeu.
        m.I32(Gs + 64, 900);
        e.Tick();
        m.I32(Gs + 64, 10);
        SetPlayer(m, 0, 0, 100 << 16, 0);
        e.Tick();
        m.I32(Gs + 64, 200);
        e.Tick();
        Assert.Equal(2, Continues(m));
    }
}
