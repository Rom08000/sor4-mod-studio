using System.Runtime.CompilerServices;
using Sor4.Core.Formats;

namespace Sor4.Core.Tests;

/// <summary>
/// Accès aux échantillons réels du jeu (jamais versionnés). Dossier donné par la variable SOR4_SAMPLES,
/// sinon recherche d'un dossier « game-samples » en remontant depuis les tests (ex. ../../game-samples).
/// </summary>
public static class Samples
{
    private static readonly Lazy<string?> DirLazy = new(FindDir);
    private static readonly Dictionary<string, object> Cache = new();

    public static string? Dir => DirLazy.Value;

    private static string? FindDir()
    {
        string? env = Environment.GetEnvironmentVariable("SOR4_SAMPLES");
        if (!string.IsNullOrWhiteSpace(env) && Directory.Exists(env)) return env;
        foreach (var start in new[] { AppContext.BaseDirectory, Directory.GetCurrentDirectory() })
        {
            var d = new DirectoryInfo(start);
            while (d != null)
            {
                string c = Path.Combine(d.FullName, "game-samples");
                if (Directory.Exists(c)) return c;
                d = d.Parent;
            }
        }
        return null;
    }

    public static string? PathOf(string name)
    {
        if (Dir == null) return null;
        string p = Path.Combine(Dir, name);
        return File.Exists(p) ? p : null;
    }

    public static string Require(string name) =>
        PathOf(name) ?? throw new InvalidOperationException($"Échantillon {name} absent.");

    /// <summary>Bigfile vanilla analysé une seule fois (copie fraîche à chaque appel pour éviter les effets de bord).</summary>
    public static byte[] VanillaRaw()
    {
        lock (Cache)
        {
            if (!Cache.TryGetValue("raw", out var o))
                Cache["raw"] = o = Bigfile.DecompressFile(Require("bigfile.vanilla"));
            return (byte[])o;
        }
    }

    public static Bigfile Vanilla() => Bigfile.ParseRaw(VanillaRaw());
}

/// <summary>Test ignoré proprement si l'échantillon du jeu est absent.</summary>
public sealed class SampleFactAttribute : FactAttribute
{
    public SampleFactAttribute(params string[] files)
    {
        foreach (var f in files.Length == 0 ? new[] { "bigfile.vanilla" } : files)
        {
            if (Samples.PathOf(f) == null)
            {
                Skip = $"Échantillon du jeu « {f} » absent (définir SOR4_SAMPLES).";
                break;
            }
        }
    }
}

public sealed class TempDir : IDisposable
{
    public TempDir([CallerMemberName] string name = "")
    {
        Path = System.IO.Path.Combine(System.IO.Path.GetTempPath(), "sor4ms-tests", name + "-" + Guid.NewGuid().ToString("N")[..8]);
        Directory.CreateDirectory(Path);
    }

    public string Path { get; }

    public string Sub(params string[] parts)
    {
        string p = System.IO.Path.Combine(new[] { Path }.Concat(parts).ToArray());
        Directory.CreateDirectory(p);
        return p;
    }

    public void Dispose()
    {
        try { Directory.Delete(Path, true); } catch { }
    }
}
