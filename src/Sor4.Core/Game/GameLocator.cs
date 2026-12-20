using System.Text.RegularExpressions;

namespace Sor4.Core.Game;

/// <summary>Accès minimal au système de fichiers, remplaçable dans les tests.</summary>
public interface IFileSystemProbe
{
    bool FileExists(string path);
    bool DirectoryExists(string path);
    string ReadAllText(string path);
}

public sealed class PhysicalFileSystem : IFileSystemProbe
{
    public bool FileExists(string path) => File.Exists(path);
    public bool DirectoryExists(string path) => Directory.Exists(path);
    public string ReadAllText(string path) => File.ReadAllText(path);
}

/// <summary>Où chercher Steam : registre Windows et emplacements par défaut. Remplaçable dans les tests.</summary>
public interface ISteamEnvironment
{
    /// <summary>HKCU\Software\Valve\Steam\SteamPath, ou null.</summary>
    string? SteamPathFromRegistry();
    IEnumerable<string> DefaultSteamPaths();
}

public sealed class WindowsSteamEnvironment : ISteamEnvironment
{
    public string? SteamPathFromRegistry()
    {
        if (!OperatingSystem.IsWindows()) return null;
        try
        {
            using var key = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(@"Software\Valve\Steam");
            return key?.GetValue("SteamPath") as string;
        }
        catch
        {
            return null;
        }
    }

    public IEnumerable<string> DefaultSteamPaths()
    {
        yield return @"C:\Program Files (x86)\Steam";
        yield return @"C:\Program Files\Steam";
    }
}

/// <summary>Installation du jeu trouvée.</summary>
public sealed record GameInstall(string RootPath, string? BuildId, string? ManifestPath)
{
    public const string AppId = "985890";
    public const string FolderName = "Streets of Rage 4";

    public string DataDir => Path.Combine(RootPath, "data");
    public string BigfilePath => Path.Combine(DataDir, "bigfile");
    public string ExePath => Path.Combine(RootPath, "x64", "SOR4.exe");

    /// <summary>Clé de dossier de sauvegarde : build Steam, ou « inconnu ».</summary>
    public string BuildKey => string.IsNullOrWhiteSpace(BuildId) ? "inconnu" : BuildId!;
}

/// <summary>Trouve Streets of Rage 4 dans les bibliothèques Steam.</summary>
public sealed class GameLocator
{
    private readonly IFileSystemProbe _fs;
    private readonly ISteamEnvironment _steam;

    public GameLocator(IFileSystemProbe? fs = null, ISteamEnvironment? steam = null)
    {
        _fs = fs ?? new PhysicalFileSystem();
        _steam = steam ?? new WindowsSteamEnvironment();
    }

    public IEnumerable<string> SteamRoots()
    {
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var reg = _steam.SteamPathFromRegistry();
        var candidates = new List<string>();
        if (!string.IsNullOrWhiteSpace(reg)) candidates.Add(NormalizeSeparators(reg!));
        candidates.AddRange(_steam.DefaultSteamPaths());
        foreach (var c in candidates)
            if (_fs.DirectoryExists(c) && seen.Add(c)) yield return c;
    }

    /// <summary>Toutes les bibliothèques Steam (racine Steam + chemins de libraryfolders.vdf).</summary>
    public IReadOnlyList<string> Libraries()
    {
        var libs = new List<string>();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        void Add(string p) { if (seen.Add(p.TrimEnd('\\', '/'))) libs.Add(p.TrimEnd('\\', '/')); }
        foreach (var root in SteamRoots())
        {
            Add(root);
            string vdf = Path.Combine(root, "steamapps", "libraryfolders.vdf");
            if (!_fs.FileExists(vdf)) continue;
            foreach (var p in ParseLibraryFolders(_fs.ReadAllText(vdf)))
                if (_fs.DirectoryExists(p)) Add(p);
        }
        return libs;
    }

    public GameInstall? Locate()
    {
        foreach (var lib in Libraries())
        {
            string root = Path.Combine(lib, "steamapps", "common", GameInstall.FolderName);
            if (!_fs.FileExists(Path.Combine(root, "data", "bigfile"))) continue;
            string manifest = Path.Combine(lib, "steamapps", $"appmanifest_{GameInstall.AppId}.acf");
            string? build = _fs.FileExists(manifest) ? ParseBuildId(_fs.ReadAllText(manifest)) : null;
            return new GameInstall(root, build, _fs.FileExists(manifest) ? manifest : null);
        }
        return null;
    }

    /// <summary>Dossier choisi à la main par l'utilisateur (doit contenir data\bigfile).</summary>
    public GameInstall? FromFolder(string folder)
    {
        if (!_fs.FileExists(Path.Combine(folder, "data", "bigfile"))) return null;
        string? manifest = null, build = null;
        var common = Directory.GetParent(folder.TrimEnd('\\', '/'));
        var steamapps = common?.Parent;
        if (steamapps != null)
        {
            string m = Path.Combine(steamapps.FullName, $"appmanifest_{GameInstall.AppId}.acf");
            if (_fs.FileExists(m)) { manifest = m; build = ParseBuildId(_fs.ReadAllText(m)); }
        }
        return new GameInstall(folder, build, manifest);
    }

    private static readonly Regex PathRegex = new("\"path\"\\s+\"((?:[^\"\\\\]|\\\\.)*)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);
    private static readonly Regex BuildRegex = new("\"buildid\"\\s+\"(\\d+)\"", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    public static IEnumerable<string> ParseLibraryFolders(string vdf) =>
        PathRegex.Matches(vdf).Select(m => Unescape(m.Groups[1].Value));

    public static string? ParseBuildId(string acf)
    {
        var m = BuildRegex.Match(acf);
        return m.Success ? m.Groups[1].Value : null;
    }

    private static string Unescape(string s) => s.Replace("\\\\", "\\").Replace("\\\"", "\"");

    private static string NormalizeSeparators(string p) =>
        OperatingSystem.IsWindows() ? p.Replace('/', '\\') : p;
}
