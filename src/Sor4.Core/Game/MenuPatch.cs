using System.Diagnostics;
using System.Reflection;
using System.Runtime.InteropServices;
using System.Text.Json;

namespace Sor4.Core.Game;

/// <summary>
/// Menu principal du jeu : ajoute « HISTOIRE PERSO » et « NIVEAUX PERSO » sous « CHOIX DU NIVEAU ».
/// Agit uniquement en mémoire, au lancement (aucun fichier du jeu modifié) : le jeu est lancé avec <c>-noonline</c>,
/// ce qui libère les entrées « Rejoindre en ligne » et « Quitter la session en ligne », réutilisées pour les deux entrées perso.
/// Elles jouent la campagne n° 2 (<see cref="Story.StoryCampaign.CustomCampaign"/>) ; l'histoire d'origine reste en n° 0.
/// Le code ajouté (menu-patch.json) a été relevé sur le jeu Steam v08-s r18163M ; sur une autre version, les octets
/// attendus ne correspondent pas et rien n'est modifié.
/// </summary>
public sealed class MenuPatch
{
    public sealed record Site(long Rva, byte[] Original, byte[] Replacement);

    public byte[] Stub { get; }
    /// <summary>Emplacements dans le code ajouté : (position, "G" = adresse dans le jeu / "S" = adresse dans le code ajouté, valeur).</summary>
    public IReadOnlyList<(int Offset, char Kind, long Value)> Fixups { get; }
    private readonly List<(long Rva, byte[] Orig, int Op, int StubOffset, int Length, byte[]? New)> _sites;

    public const string LaunchArgument = "-noonline";
    // Les trois points du menu, proches, sont écrits d'un coup (le menu peut être en construction).
    private const long MenuBlockStart = 0x32aaf8, MenuBlockEnd = 0x32ab61;

    private MenuPatch(byte[] stub, List<(int, char, long)> fix, List<(long, byte[], int, int, int, byte[]?)> sites)
    {
        Stub = stub; Fixups = fix; _sites = sites;
    }

    public static MenuPatch Load()
    {
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Sor4.Core.Game.menu-patch.json")
            ?? throw new InvalidOperationException("menu-patch.json absent de l'application.");
        using var doc = JsonDocument.Parse(s);
        var root = doc.RootElement;
        var fix = root.GetProperty("fix").EnumerateArray()
            .Select(f => (f[0].GetInt32(), f[1].GetString()![0], f[2].GetInt64())).ToList();
        var sites = root.GetProperty("patches").EnumerateArray().Select(p => (
            p.GetProperty("rva").GetInt64(),
            Convert.FromHexString(p.GetProperty("orig").GetString()!),
            p.GetProperty("op").GetInt32(),
            p.GetProperty("stub").GetInt32(),
            p.GetProperty("n").GetInt32(),
            p.TryGetProperty("new", out var n) ? Convert.FromHexString(n.GetString()!) : null)).ToList();
        return new MenuPatch(Convert.FromHexString(root.GetProperty("stub").GetString()!), fix, sites);
    }

    /// <summary>Octets attendus dans le jeu avant modification (adresse relative, octets).</summary>
    public IEnumerable<(long Rva, byte[] Bytes)> Expected => _sites.Select(s => (s.Rva, s.Orig));

    /// <summary>Le code ajouté, prêt à être écrit à <paramref name="stubAddress"/>.</summary>
    public byte[] BuildStub(long moduleBase, long stubAddress)
    {
        var b = Stub.ToArray();
        foreach (var (off, kind, v) in Fixups)
            BitConverter.GetBytes(kind == 'G' ? moduleBase + v : stubAddress + v).CopyTo(b, off);
        return b;
    }

    /// <summary>Écritures à faire dans le code du jeu, une fois le code ajouté en place : (adresse relative, octets).</summary>
    public List<(long Rva, byte[] Bytes)> BuildSites(long moduleBase, long stubAddress, Func<long, int, byte[]?> readRva)
    {
        byte[] SiteBytes((long Rva, byte[] Orig, int Op, int StubOffset, int Length, byte[]? New) s)
        {
            if (s.New != null) return s.New;
            long rel = stubAddress + s.StubOffset - (moduleBase + s.Rva + 5);
            if (rel is < int.MinValue or > int.MaxValue) throw new InvalidOperationException("Code ajouté trop loin du jeu.");
            var o = new byte[s.Length];
            o[0] = (byte)s.Op;
            BitConverter.GetBytes((int)rel).CopyTo(o, 1);
            for (int i = 5; i < o.Length; i++) o[i] = 0x90;
            return o;
        }
        var list = new List<(long, byte[])>();
        var block = readRva(MenuBlockStart, (int)(MenuBlockEnd - MenuBlockStart)) ?? throw new IOException("Lecture du menu impossible.");
        foreach (var s in _sites.Where(s => s.Rva >= MenuBlockStart && s.Rva < MenuBlockEnd))
            SiteBytes(s).CopyTo(block, (int)(s.Rva - MenuBlockStart));
        list.Add((MenuBlockStart, block));
        foreach (var s in _sites.Where(s => s.Rva < MenuBlockStart || s.Rva >= MenuBlockEnd)) list.Add((s.Rva, SiteBytes(s)));
        return list;
    }

    /// <summary>
    /// Contrôle sur le fichier SOR4.exe, sans lancer le jeu : vrai si son code est celui attendu (version prise en charge),
    /// faux sinon (jeu mis à jour), null si le fichier est illisible. Le fichier Steam protégé garde ce code en clair.
    /// </summary>
    public static bool? CheckFile(string exePath)
    {
        try
        {
            byte[] b = File.ReadAllBytes(exePath);
            var map = PeSections(b);
            if (map.Count == 0) return null;
            byte[]? Read(long rva, int n)
            {
                foreach (var (va, vsize, raw, rsize) in map)
                    if (rva >= va && rva + n <= va + Math.Min(vsize, rsize) && raw + (rva - va) + n <= b.Length)
                        return b.AsSpan((int)(raw + rva - va), n).ToArray();
                return null;
            }
            return Load().Matches(Read);
        }
        catch (Exception) { return null; }
    }

    /// <summary>Sections d'un exécutable PE : (adresse virtuelle, taille virtuelle, position dans le fichier, taille dans le fichier).</summary>
    internal static List<(long Va, long VSize, long Raw, long RSize)> PeSections(byte[] b)
    {
        var list = new List<(long, long, long, long)>();
        if (b.Length < 0x40 || b[0] != 'M' || b[1] != 'Z') return list;
        int pe = BitConverter.ToInt32(b, 0x3c);
        if (pe < 0 || pe + 24 > b.Length || BitConverter.ToUInt32(b, pe) != 0x4550) return list;
        int n = BitConverter.ToUInt16(b, pe + 6), opt = BitConverter.ToUInt16(b, pe + 20);
        int o = pe + 24 + opt;
        for (int i = 0; i < n && o + 40 <= b.Length; i++, o += 40)
            list.Add((BitConverter.ToUInt32(b, o + 12), BitConverter.ToUInt32(b, o + 8), BitConverter.ToUInt32(b, o + 20), BitConverter.ToUInt32(b, o + 16)));
        return list;
    }

    /// <summary>Message quand le jeu n'est pas la version prise en charge (en général après une mise à jour Steam).</summary>
    public const string UnsupportedVersion =
        "Votre jeu n'est pas la version prise en charge par le menu perso (Steam v08-s r18163M) : il a sans doute été mis à jour par Steam. " +
        "Les entrées « HISTOIRE PERSO » et « NIVEAUX PERSO » ne sont pas ajoutées et le jeu reste d'origine (rien n'est abîmé). " +
        "Vos niveaux et vos mods restent intacts. Que faire : vérifiez s'il existe une version plus récente de SOR4 Mod Studio (bouton « Mettre à jour »), " +
        "sinon envoyez le diagnostic (❓ Aide ➜ 📋 Copier le diagnostic) pour qu'elle soit adaptée.";

    /// <summary>Vrai si le jeu contient exactement le code attendu (version connue, pas encore modifié).</summary>
    public bool Matches(Func<long, int, byte[]?> readRva) =>
        _sites.All(s => readRva(s.Rva, s.Orig.Length) is { } cur && cur.AsSpan().SequenceEqual(s.Orig));

    /// <summary>
    /// Lance SOR4.exe avec <c>-noonline</c> puis, en arrière-plan, ajoute les entrées perso au menu.
    /// <paramref name="done"/> reçoit un message lisible (réussite ou raison de l'échec).
    /// </summary>
    public static void LaunchPatched(GameInstall game, Action<bool, string> done)
    {
        if (!OperatingSystem.IsWindows()) throw new PlatformNotSupportedException("Windows uniquement.");
        var patch = Load();
        string exe = Path.GetFullPath(game.ExePath);
        var started = DateTime.Now;
        // Jeu Steam (sans steam_appid.txt) : lancé directement, SOR4.exe se relance aussitôt par Steam, qui demande alors
        // de confirmer « -noonline ». On le lance donc par Steam lui-même (-applaunch), sans cette fenêtre.
        string? steam = File.Exists(Path.Combine(Path.GetDirectoryName(exe)!, "steam_appid.txt")) ? null : SteamExe();
        if (steam != null)
            using (Process.Start(new ProcessStartInfo(steam, $"-applaunch {GameInstall.AppId} {LaunchArgument}") { UseShellExecute = false })) { }
        else
            using (Process.Start(new ProcessStartInfo(exe, LaunchArgument) { UseShellExecute = false, WorkingDirectory = Path.GetDirectoryName(exe)! })) { }
        var t = new Thread(() =>
        {
            try { done(true, patch.PatchRunningGame(exe, started) + (steam != null ? " (lancé par Steam)" : "")); }
            catch (Exception ex) { done(false, ex.Message); }
        }) { IsBackground = true, Name = "Menu perso" };
        t.Start();
    }

    private static string? SteamExe()
    {
        try
        {
            foreach (var root in new GameLocator().SteamRoots())
                if (Path.Combine(root, "steam.exe") is var f && File.Exists(f)) return f;
        }
        catch (Exception) { }
        return null;
    }

    /// <summary>
    /// Attend chaque SOR4.exe de ce dossier lancé après nous et le modifie. Si le jeu se relance (passage par Steam,
    /// fenêtre de confirmation laissée ouverte un moment), le nouveau processus est modifié à son tour.
    /// </summary>
    private string PatchRunningGame(string exe, DateTime started)
    {
        var done = new HashSet<int>();
        string? result = null;
        Exception? lastError = null;
        var limit = DateTime.Now.AddMinutes(3);
        DateTime? settledAt = null;   // après une réussite : on surveille encore 20 s un éventuel relancement
        Process? patched = null;
        while (DateTime.Now < limit)
        {
            if (settledAt is { } at && DateTime.Now > at)
            {
                bool gone = true;
                try { gone = patched?.HasExited ?? false; } catch (Exception) { }
                if (!gone) break;
                settledAt = null;   // le jeu modifié s'est fermé pour se relancer : on attend le nouveau
            }
            Process? game = null;
            foreach (var p in Process.GetProcessesByName("SOR4"))
            {
                try
                {
                    if (!done.Contains(p.Id) && !p.HasExited && p.StartTime >= started.AddSeconds(-2) &&
                        string.Equals(Path.GetFullPath(p.MainModule!.FileName), exe, StringComparison.OrdinalIgnoreCase))
                    { game = p; break; }
                }
                catch (Exception) { }
            }
            if (game == null) { Thread.Sleep(50); continue; }
            done.Add(game.Id);
            try
            {
                result = PatchProcess(game, started);
                patched = game;
                lastError = null;
                settledAt = DateTime.Now.AddSeconds(20);
            }
            catch (Exception ex) when (game.HasExited) { lastError = ex; settledAt = null; }   // relancé : on attend le suivant
            catch (Exception ex) { lastError = ex; if (result == null) settledAt = DateTime.Now.AddSeconds(20); }
        }
        if (result != null && lastError == null) return result;
        if (lastError != null) throw lastError;
        throw new TimeoutException("Le jeu n'a pas démarré : menu perso non ajouté.");
    }

    private string PatchProcess(Process game, DateTime started)
    {
        var limit = DateTime.Now;
        long moduleBase = (long)game.MainModule!.BaseAddress;
        var h = OpenProcess(0x0438, false, game.Id);
        if (h == IntPtr.Zero) throw new UnauthorizedAccessException("Accès au jeu refusé : menu perso non ajouté.");
        try
        {
            byte[]? Read(long rva, int n)
            {
                var b = new byte[n];
                return ReadProcessMemory(h, (IntPtr)(moduleBase + rva), b, n, out var got) && (int)got == n ? b : null;
            }
            // Le code du jeu n'est lisible qu'une fois chargé : on attend les octets connus.
            limit = DateTime.Now.AddSeconds(60);
            while (!Matches(Read))
            {
                if (DateTime.Now > limit || game.HasExited)
                    throw new InvalidDataException(game.HasExited ? "Le jeu s'est fermé avant que le menu perso soit ajouté."
                        : CheckFile(game.MainModule!.FileName) == false ? UnsupportedVersion
                        : "Le code du menu n'a pas été trouvé dans le jeu lancé (déjà modifié par un autre outil ?) : menu perso non ajouté, le jeu reste d'origine.");
                Thread.Sleep(20);
            }
            // Mémoire pour le code ajouté, à moins de 2 Go du jeu (sauts relatifs).
            IntPtr stub = IntPtr.Zero;
            for (int i = 16; i < 30000 && stub == IntPtr.Zero; i++)
                stub = VirtualAllocEx(h, (IntPtr)(moduleBase - 0x10000L * i), (IntPtr)0x1000, 0x3000, 0x40);
            if (stub == IntPtr.Zero) throw new OutOfMemoryException("Pas de mémoire disponible près du jeu : menu perso non ajouté.");
            long s = (long)stub;
            if (!Write(h, s, BuildStub(moduleBase, s))) throw new IOException("Écriture du code ajouté impossible.");
            foreach (var (rva, bytes) in BuildSites(moduleBase, s, Read))
                if (!Write(h, moduleBase + rva, bytes)) throw new IOException($"Écriture impossible à 0x{rva:X}.");
            return $"Menu perso ajouté ({(DateTime.Now - started).TotalSeconds:0.0} s après le lancement).";
        }
        finally { CloseHandle(h); }
    }

    private static bool Write(IntPtr h, long address, byte[] data)
    {
        VirtualProtectEx(h, (IntPtr)address, (IntPtr)data.Length, 0x40, out uint old);
        bool ok = WriteProcessMemory(h, (IntPtr)address, data, data.Length, out _);
        VirtualProtectEx(h, (IntPtr)address, (IntPtr)data.Length, old, out _);
        FlushInstructionCache(h, (IntPtr)address, (IntPtr)data.Length);
        return ok;
    }

    [DllImport("kernel32")] private static extern IntPtr OpenProcess(int access, bool inherit, int pid);
    [DllImport("kernel32")] private static extern bool CloseHandle(IntPtr h);
    [DllImport("kernel32")] private static extern bool ReadProcessMemory(IntPtr h, IntPtr a, byte[] buf, int size, out IntPtr read);
    [DllImport("kernel32")] private static extern bool WriteProcessMemory(IntPtr h, IntPtr a, byte[] buf, int size, out IntPtr written);
    [DllImport("kernel32")] private static extern bool VirtualProtectEx(IntPtr h, IntPtr a, IntPtr size, uint prot, out uint old);
    [DllImport("kernel32")] private static extern IntPtr VirtualAllocEx(IntPtr h, IntPtr a, IntPtr size, uint type, uint prot);
    [DllImport("kernel32")] private static extern bool FlushInstructionCache(IntPtr h, IntPtr a, IntPtr size);
}
