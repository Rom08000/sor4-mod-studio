using System.Diagnostics;
using System.Security.Cryptography;

namespace Sor4.Core.Game;

public static class FileHash
{
    public static string Sha256File(string path)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 16);
        return Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
    }

    public static string Sha256(byte[] data) => Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

    /// <summary>SHA-256 d'un gros fichier (ou de ses <paramref name="length"/> premiers octets), avec progression de 0 à 1.</summary>
    public static string Sha256File(string path, IProgress<double>? progress, long? length = null, CancellationToken ct = default)
    {
        using var fs = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.Read, 1 << 20, FileOptions.SequentialScan);
        long total = Math.Min(length ?? fs.Length, fs.Length);
        using var h = IncrementalHash.CreateHash(HashAlgorithmName.SHA256);
        var buf = new byte[4 << 20];
        long done = 0;
        int lastPct = -1;
        while (done < total)
        {
            ct.ThrowIfCancellationRequested();
            int n = fs.Read(buf, 0, (int)Math.Min(buf.Length, total - done));
            if (n <= 0) break;
            h.AppendData(buf, 0, n);
            done += n;
            int pct = total == 0 ? 100 : (int)(done * 100 / total);
            if (pct != lastPct) { lastPct = pct; progress?.Report(pct / 100.0); }
        }
        return Convert.ToHexString(h.GetHashAndReset()).ToLowerInvariant();
    }
}

/// <summary>Écritures sûres : fichier temporaire dans le même dossier puis remplacement atomique, puis vérification.</summary>
public static class AtomicFile
{
    public const string TempSuffix = ".sor4ms.tmp";

    public static void WriteAllBytes(string target, byte[] data)
    {
        string tmp = target + TempSuffix;
        using (var fs = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            fs.Write(data, 0, data.Length);
            fs.Flush(true);
        }
        File.Move(tmp, target, overwrite: true);
        string expected = FileHash.Sha256(data);
        if (FileHash.Sha256File(target) != expected)
            throw new IOException($"Vérification échouée après écriture de {target}.");
    }

    /// <summary>Copie source → cible de façon atomique et vérifie le SHA-256 attendu.</summary>
    public static void Copy(string source, string target, string? expectedSha = null)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(target)!);
        string tmp = target + TempSuffix;
        File.Copy(source, tmp, overwrite: true);
        expectedSha ??= FileHash.Sha256File(source);
        if (FileHash.Sha256File(tmp) != expectedSha)
        {
            File.Delete(tmp);
            throw new IOException($"La copie de {source} est corrompue (SHA-256 différent).");
        }
        File.Move(tmp, target, overwrite: true);
    }
}

/// <summary>Empreintes connues des fichiers d'origine, par build Steam.</summary>
public static class KnownBuilds
{
    public sealed record KnownFile(string Sha256, long Size);

    private static readonly Dictionary<string, KnownFile> VanillaBigfiles = new()
    {
        // Build Steam 10813006 : data/bigfile d'origine (vérifié sur une installation réelle).
        ["10813006"] = new("8c082a7d6e655c9881da498505706c466e54e94dcacc373e05a1d4f5b28680c3", 3769715),
    };

    public static KnownFile? VanillaBigfile(string? buildId) =>
        buildId != null && VanillaBigfiles.TryGetValue(buildId, out var k) ? k : null;

    public static bool IsKnownVanillaBigfile(string sha256) =>
        VanillaBigfiles.Values.Any(v => v.Sha256 == sha256);
}

/// <summary>Détection du jeu en cours d'exécution (on refuse d'écrire pendant une partie).</summary>
public static class GameProcess
{
    public static bool IsRunning()
    {
        try
        {
            var procs = Process.GetProcessesByName("SOR4");
            foreach (var p in procs) p.Dispose();
            return procs.Length > 0;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>Dossiers de l'application (%LOCALAPPDATA%\SOR4ModStudio par défaut).</summary>
public sealed class AppPaths
{
    public AppPaths(string? root = null)
    {
        Root = root ?? Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "SOR4ModStudio");
        DefaultLevels = root != null ? Path.Combine(root, "mes-niveaux")
            : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments), "SOR4 Mod Studio", "Niveaux");
    }

    /// <summary>Dossier des niveaux par défaut (Documents\SOR4 Mod Studio\Niveaux), un sous-dossier par niveau.</summary>
    public string DefaultLevels { get; }

    public string Root { get; }
    public string Backups => Path.Combine(Root, "sauvegardes");
    public string Mods => Path.Combine(Root, "mods");
    public string Downloads => Path.Combine(Root, "telechargements");
    public string StateFile => Path.Combine(Root, "etat.json");
    public string LogFile => Path.Combine(Root, "journal.txt");
}
