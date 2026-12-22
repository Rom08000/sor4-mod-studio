using System.Diagnostics;
using System.Runtime.InteropServices;

namespace Sor4.Core.Survival;

/// <summary>Réglages de la reprise en Survie (gardés dans l'état de l'appli, sans toucher aux fichiers du jeu).</summary>
public sealed class SurvivalResumeSettings
{
    public bool Enabled { get; set; }
    /// <summary>Vies données au début d'une partie de Survie (chaque mort en consomme une, le joueur revient sur place).</summary>
    public int Lives { get; set; } = 3;
    /// <summary>Étoiles minimum au début et à chaque reprise.</summary>
    public int Stars { get; set; } = 1;

    public SurvivalResumeSettings Clone() => (SurvivalResumeSettings)MemberwiseClone();
}

/// <summary>Accès à la mémoire du processus du jeu (abstrait pour les tests).</summary>
public interface IGameMemory
{
    long ModuleBase { get; }
    byte[]? Read(long address, int length);
    bool Write(long address, byte[] data);
    /// <summary>Zones privées, réservées et accessibles en écriture (là où vivent les objets du jeu).</summary>
    IEnumerable<(long Start, long Size)> WritableRegions();
}

/// <summary>
/// Reprise en Survie : la Survie démarre avec 0 vie (l'Histoire avec au moins 1). Au début d'une partie à 0 vie,
/// on donne des vies et des étoiles ; le jeu fait alors revenir le joueur sur place à sa mort (vérifié en jeu).
/// Positions relevées sur le jeu (build Steam 10813006, mars 2023) et recoupées avec le journal de Rage Bots.
/// </summary>
public sealed class SurvivalResumeEngine
{
    // GameState (objet .NET Native) : type, tableau des joueurs, compteur d'images, partie perdue.
    public const long GameStateTypeRva = 0x1048388;
    public const int OffPlayerArray = 24, OffFrames = 64, OffGameOver = 157, GameStateReadLength = 160;
    // PlayerState_s (structure dans le tableau) : vies, vie (virgule fixe 16.16), étoiles.
    public const int OffContinues = 16, OffLife = 20, OffStars = 32, MinPlayerStride = 92;
    public const int MaxPlayers = 4;

    private readonly IGameMemory _mem;
    private readonly Func<SurvivalResumeSettings> _settings;
    private List<long> _candidates = new();
    private DateTime _lastScan = DateTime.MinValue;
    private readonly Func<DateTime> _now;
    private int _lastFrame = -1;
    private bool _granted;
    private bool? _survivalRun;
    private int[] _lastContinues = Array.Empty<int>();
    private int[] _lastLife = Array.Empty<int>();
    private DateTime[] _respawnUntil = Array.Empty<DateTime>();
    private long _mainAddress;
    /// <summary>Messages de diagnostic pour le journal de l'appli.</summary>
    public Action<string>? Diag { get; set; }

    public SurvivalResumeEngine(IGameMemory memory, Func<SurvivalResumeSettings> settings, Func<DateTime>? now = null)
    {
        _mem = memory;
        _settings = settings;
        _now = now ?? (() => DateTime.UtcNow);
    }

    public sealed record PlayerView(int Continues, int Life, int Stars);
    public sealed record GameView(long Address, int Frames, bool GameOver, long PlayersArray, int Stride, PlayerView[] Players);

    /// <summary>Lit et valide un GameState ; null si l'adresse ne contient pas un vrai GameState (pas d'écriture à l'aveugle).</summary>
    public GameView? ReadGame(long address)
    {
        var g = _mem.Read(address, GameStateReadLength);
        if (g == null || BitConverter.ToInt64(g, 0) != _mem.ModuleBase + GameStateTypeRva) return null;
        int frames = BitConverter.ToInt32(g, OffFrames);
        byte over = g[OffGameOver];
        long arr = BitConverter.ToInt64(g, OffPlayerArray);
        if (frames < 0 || frames > 100_000_000 || over > 1 || arr == 0) return null;
        var head = _mem.Read(arr, 16);
        if (head == null) return null;
        long arrType = BitConverter.ToInt64(head, 0);
        int n = BitConverter.ToInt32(head, 8);
        if (n < 1 || n > MaxPlayers) return null;
        // Taille d'un élément : premier champ (16 bits) du type du tableau.
        var t = _mem.Read(arrType, 2);
        int stride = t == null ? 0 : BitConverter.ToUInt16(t, 0);
        if (stride < MinPlayerStride || stride > 1024) { if (n != 1) return null; stride = MinPlayerStride; }
        var body = _mem.Read(arr + 16, stride * (n - 1) + MinPlayerStride);
        if (body == null) return null;
        var players = new PlayerView[n];
        for (int i = 0; i < n; i++)
        {
            int o = i * stride;
            int cont = BitConverter.ToInt32(body, o + OffContinues), life = BitConverter.ToInt32(body, o + OffLife), stars = BitConverter.ToInt32(body, o + OffStars);
            if (cont < 0 || cont > 99 || stars < 0 || stars > 99 || Math.Abs((long)life) > 1000L << 16) return null;
            players[i] = new PlayerView(cont, life, stars);
        }
        return new GameView(address, frames, over == 1, arr, stride, players);
    }

    /// <summary>Cherche les objets GameState (le jeu en garde plusieurs copies : affichée, confirmée…).</summary>
    public List<long> Scan()
    {
        long needle = _mem.ModuleBase + GameStateTypeRva;
        var found = new List<long>();
        foreach (var (start, size) in _mem.WritableRegions())
        {
            const int chunk = 1 << 20;
            for (long off = 0; off < size; off += chunk)
            {
                var buf = _mem.Read(start + off, (int)Math.Min(chunk, size - off));
                if (buf == null) continue;
                for (int i = 0; i + 8 <= buf.Length; i += 8)
                    if (BitConverter.ToInt64(buf, i) == needle && ReadGame(start + off + i) != null) found.Add(start + off + i);
            }
        }
        return found;
    }

    /// <summary>Un passage de surveillance (appelé ~4 fois par seconde). Renvoie les messages à afficher.</summary>
    public List<string> Tick()
    {
        var events = new List<string>();
        var s = _settings();
        if (!s.Enabled) return events;

        var views = _candidates.Select(ReadGame).Where(v => v != null).Select(v => v!).ToList();
        if (views.Count == 0 || _now() - _lastScan > TimeSpan.FromSeconds(5))
        {
            _candidates = Scan();
            _lastScan = _now();
            views = _candidates.Select(ReadGame).Where(v => v != null).Select(v => v!).ToList();
        }
        if (views.Count == 0) return events;
        // Copie de référence : celle suivie depuis le début de la partie si elle est toujours valide, sinon celle qui a le plus d'images.
        var main = views.FirstOrDefault(v => v.Address == _mainAddress) ?? views.OrderByDescending(v => v.Frames).First();
        if (main.Address != _mainAddress) { Diag?.Invoke($"copie suivie 0x{main.Address:X} ({views.Count} copie(s), images {main.Frames})"); _mainAddress = main.Address; }

        // Nouvelle partie : le compteur d'images de la copie suivie repart en arrière.
        if (_lastFrame < 0 || main.Frames < _lastFrame - 300)
        {
            if (_lastFrame >= 0) Diag?.Invoke($"nouvelle partie (images {_lastFrame} -> {main.Frames})");
            _granted = false;
            _survivalRun = null;
            _lastContinues = Array.Empty<int>();
            _lastLife = Array.Empty<int>();
            _respawnUntil = Array.Empty<DateTime>();
            _lastFrame = main.Frames;   // sinon la même nouvelle partie serait redétectée à chaque passage
        }
        _lastFrame = Math.Max(_lastFrame, main.Frames);
        if (main.GameOver || main.Frames < 60) return events;

        // La Survie démarre à 0 vie pour tous ; l'Histoire avec au moins une vie.
        if (_survivalRun == null)
        {
            _survivalRun = main.Players.All(p => p.Continues == 0);
            Diag?.Invoke(_survivalRun == true ? "partie à 0 vie : Survie" : "partie avec des vies : pas de reprise (Histoire ou autre mode)");
        }
        if (_survivalRun != true) return events;

        if (!_granted && main.Frames > 120 && main.Players.All(p => p.Life > 0))
        {
            foreach (var v in views)
                for (int i = 0; i < v.Players.Length; i++)
                {
                    WriteInt(v, i, OffContinues, Math.Max(v.Players[i].Continues, s.Lives));
                    WriteInt(v, i, OffStars, Math.Max(v.Players[i].Stars, s.Stars));
                }
            _granted = true;
            int n = main.Players.Length;
            _lastContinues = main.Players.Select(p => Math.Max(p.Continues, s.Lives)).ToArray();
            _lastLife = main.Players.Select(p => p.Life).ToArray();
            _respawnUntil = new DateTime[n];
            events.Add($"Survie : {s.Lives} reprise(s) et {s.Stars} étoile(s) données à chaque joueur.");
            return events;
        }
        if (!_granted) return events;

        for (int i = 0; i < main.Players.Length && i < _lastContinues.Length; i++)
        {
            var p = main.Players[i];
            // Reprise : une vie consommée, ou la vie qui remonte après être passée à zéro.
            bool lostLife = p.Continues < _lastContinues[i];
            bool revived = _lastLife[i] <= 0 && p.Life > 0;
            if (lostLife || revived)
            {
                if (_now() > _respawnUntil[i])
                    events.Add($"Reprise : le joueur {i + 1} revient sur place (reprises restantes : {p.Continues}).");
                // Le jeu remet ses propres étoiles pendant la réapparition : on maintient le minimum quelques secondes.
                _respawnUntil[i] = _now().AddSeconds(4);
            }
            if (_now() <= _respawnUntil[i] && p.Life > 0)
                foreach (var v in views)
                    if (i < v.Players.Length && v.Players[i].Stars < s.Stars) WriteInt(v, i, OffStars, s.Stars);
            _lastContinues[i] = p.Continues;
            _lastLife[i] = p.Life;
        }
        return events;
    }

    private void WriteInt(GameView v, int player, int offset, int value) =>
        _mem.Write(v.PlayersArray + 16 + (long)player * v.Stride + offset, BitConverter.GetBytes(value));
}

/// <summary>Mémoire du processus SOR4 sous Windows (lecture et écriture ciblée, aucun fichier modifié).</summary>
public sealed class WindowsGameMemory : IGameMemory, IDisposable
{
    private readonly IntPtr _h;
    public long ModuleBase { get; }
    public int ProcessId { get; }

    private WindowsGameMemory(IntPtr h, long moduleBase, int pid) { _h = h; ModuleBase = moduleBase; ProcessId = pid; }

    /// <summary>Ouvre le processus SOR4 en cours ; null si le jeu n'est pas lancé.</summary>
    public static WindowsGameMemory? TryOpen()
    {
        if (!OperatingSystem.IsWindows()) return null;
        foreach (var p in Process.GetProcessesByName("SOR4"))
        {
            try
            {
                var h = OpenProcess(0x0438, false, p.Id); // QUERY_INFORMATION | VM_READ | VM_WRITE | VM_OPERATION
                if (h == IntPtr.Zero) continue;
                return new WindowsGameMemory(h, (long)p.MainModule!.BaseAddress, p.Id);
            }
            catch (Exception) { }
        }
        return null;
    }

    public bool IsAlive
    {
        get { try { return !Process.GetProcessById(ProcessId).HasExited; } catch (ArgumentException) { return false; } }
    }

    public byte[]? Read(long address, int length)
    {
        var b = new byte[length];
        return ReadProcessMemory(_h, (IntPtr)address, b, length, out var got) && (int)got == length ? b : null;
    }

    public bool Write(long address, byte[] data) => WriteProcessMemory(_h, (IntPtr)address, data, data.Length, out _);

    public IEnumerable<(long, long)> WritableRegions()
    {
        long addr = 0;
        while (VirtualQueryEx(_h, (IntPtr)addr, out var m, (uint)Marshal.SizeOf<Mbi>()) != 0)
        {
            long b = (long)m.BaseAddress, size = (long)m.RegionSize;
            if (size <= 0) yield break;
            if (m.State == 0x1000 && m.Type == 0x20000 && (m.Protect & 0x04) != 0) yield return (b, size); // COMMIT, PRIVATE, READWRITE
            addr = b + size;
        }
    }

    public void Dispose() => CloseHandle(_h);

    [StructLayout(LayoutKind.Sequential)]
    private struct Mbi { public IntPtr BaseAddress, AllocationBase; public uint AllocationProtect; public ushort PartitionId; public IntPtr RegionSize; public uint State, Protect, Type; }
    [DllImport("kernel32")] private static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32")] private static extern bool ReadProcessMemory(IntPtr h, IntPtr a, byte[] buf, int size, out IntPtr read);
    [DllImport("kernel32")] private static extern bool WriteProcessMemory(IntPtr h, IntPtr a, byte[] buf, int size, out IntPtr written);
    [DllImport("kernel32")] private static extern int VirtualQueryEx(IntPtr h, IntPtr a, out Mbi m, uint len);
}
