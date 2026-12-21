using System.Text.RegularExpressions;
using Sor4.Core.Formats;

namespace Sor4.Core.Textures;

/// <summary>Index des noms de textures du jeu (toutes les tables data/texture_table*).</summary>
public sealed class TextureIndex
{
    private readonly Dictionary<string, List<string>> _tablesByName = new(StringComparer.Ordinal);
    private readonly Dictionary<string, List<string>> _namesByFile = new(StringComparer.Ordinal);

    public static readonly Regex TableFileName = new(@"^texture_table\d*$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant);

    /// <summary>Fichier « textures » associé à une table : texture_table02 → textures02.</summary>
    public static string TexturesFileFor(string tableFileName) => "textures" + tableFileName["texture_table".Length..];

    /// <summary>Lit les tables présentes dans le dossier data du jeu. Une table illisible est ignorée.</summary>
    public static TextureIndex Load(string dataDir)
    {
        var tables = new List<(string, IEnumerable<string>)>();
        if (Directory.Exists(dataDir))
        {
            foreach (var path in Directory.EnumerateFiles(dataDir).OrderBy(p => p, StringComparer.Ordinal))
            {
                string file = Path.GetFileName(path);
                if (!TableFileName.IsMatch(file)) continue;
                try { tables.Add((file.ToLowerInvariant(), TextureTable.Load(path).Entries.Select(e => e.Name).ToList())); }
                catch (Exception ex) when (ex is InvalidDataException or IOException) { /* table illisible : ignorée */ }
            }
        }
        return From(tables);
    }

    public static TextureIndex From(IEnumerable<(string Table, IEnumerable<string> Names)> tables)
    {
        var idx = new TextureIndex();
        foreach (var (table, names) in tables)
            foreach (var raw in names)
            {
                string n = TextureMatcher.Normalize(raw, stripExtension: false);
                if (!idx._tablesByName.TryGetValue(n, out var list))
                {
                    idx._tablesByName[n] = list = new List<string>();
                    string file = n[(n.LastIndexOf('/') + 1)..];
                    if (!idx._namesByFile.TryGetValue(file, out var names2)) idx._namesByFile[file] = names2 = new List<string>();
                    names2.Add(n);
                }
                if (!list.Contains(table)) list.Add(table);
            }
        return idx;
    }

    public int Count => _tablesByName.Count;
    public bool IsEmpty => Count == 0;

    public bool Contains(string name) => _tablesByName.ContainsKey(name);

    /// <summary>Tables qui contiennent ce nom (en pratique une seule).</summary>
    public IReadOnlyList<string> TablesOf(string name) =>
        _tablesByName.TryGetValue(name, out var l) ? l : Array.Empty<string>();

    /// <summary>Noms de textures situés sous un dossier (sous-dossiers compris).</summary>
    public IReadOnlyList<string> NamesUnder(string folder)
    {
        string prefix = TextureMatcher.Normalize(folder, stripExtension: false) + "/";
        return _tablesByName.Keys.Where(n => n.StartsWith(prefix, StringComparison.Ordinal)).ToList();
    }

    public IReadOnlyList<string> NamesWithFile(string fileName) =>
        _namesByFile.TryGetValue(fileName, out var l) ? l : Array.Empty<string>();

    /// <summary>
    /// Dossiers de sprites du jeu (« animatedsprites/…/spr… »), personnages jouables d'abord : choix manuel de la cible.
    /// </summary>
    public IReadOnlyList<string> SpriteFolders() => _tablesByName.Keys
        .Where(n => n.StartsWith("animatedsprites/", StringComparison.Ordinal))
        .Select(TextureMatcher.FolderOf)
        .Where(f => f.Length > 0 && f[(f.LastIndexOf('/') + 1)..].StartsWith("spr", StringComparison.Ordinal))
        .Distinct()
        .OrderBy(f => f.Contains("/playables/") ? 0 : 1)
        .ThenBy(f => f, StringComparer.Ordinal)
        .ToList();
}

public enum TextureMatchStatus
{
    /// <summary>Une seule texture du jeu correspond.</summary>
    Recognized,
    /// <summary>Plusieurs textures possibles : non installée tant qu'on ne choisit pas la cible.</summary>
    Ambiguous,
    /// <summary>Aucune texture du jeu ne porte ce nom.</summary>
    Unknown,
}

public sealed class TextureMatch
{
    public string ArchivePath { get; set; } = "";
    public TextureMatchStatus Status { get; set; }
    /// <summary>Nom de la texture remplacée (minuscules, sans extension), si reconnue.</summary>
    public string? Entry { get; set; }
    /// <summary>Textures possibles quand l'image est ambiguë.</summary>
    public List<string> Candidates { get; set; } = new();
    /// <summary>Comment la correspondance a été trouvée (chemin, nom de fichier unique, dossier apparenté, choix manuel).</summary>
    public string? How { get; set; }
}

public sealed class TextureMatchReport
{
    public List<TextureMatch> Items { get; } = new();
    public int Recognized => Items.Count(i => i.Status == TextureMatchStatus.Recognized);
    public int Ambiguous => Items.Count(i => i.Status == TextureMatchStatus.Ambiguous);
    public int Unknown => Items.Count(i => i.Status == TextureMatchStatus.Unknown);

    /// <summary>Dossiers du jeu évoqués par les images ambiguës : suggestions pour le choix manuel.</summary>
    public IReadOnlyList<string> SuggestedFolders() => Items
        .Where(i => i.Status == TextureMatchStatus.Ambiguous)
        .SelectMany(i => i.Candidates)
        .GroupBy(TextureMatcher.FolderOf)
        .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
        .Select(g => g.Key)
        .ToList();
}

/// <summary>
/// Retrouve la texture du jeu remplacée par chaque image d'un mod (archives de PNG prévues pour les explorateurs de textures).
/// Règles, de la plus sûre à la moins sûre :
/// 1. chemin relatif de l'image (en retirant un à un les dossiers de tête de l'archive) = fin du nom d'une texture ;
/// 2. nom de fichier unique dans le jeu ;
/// 3. nom de fichier présent plusieurs fois : on garde les textures dont un dossier est « apparenté » au dossier de l'image
///    (portrait ↔ portraits, icon ↔ retro_icons) ;
/// 4. sinon, on prend le dossier du jeu déjà trouvé pour les autres images du même dossier de l'archive.
/// Une image encore ambiguë n'est pas installée : on le signale et on propose le choix manuel du dossier cible.
/// </summary>
public static class TextureMatcher
{
    public static readonly string[] ImageExtensions = { ".png" };

    public static bool IsImage(string archivePath) =>
        ImageExtensions.Contains(Path.GetExtension(archivePath).ToLowerInvariant());

    /// <summary>Minuscules, séparateur « / », sans « / » de tête ni de fin, extension retirée si demandé.</summary>
    public static string Normalize(string path, bool stripExtension = true)
    {
        string p = path.Replace('\\', '/').Trim().Trim('/').ToLowerInvariant();
        while (p.Contains("//")) p = p.Replace("//", "/");
        if (stripExtension)
        {
            int slash = p.LastIndexOf('/');
            int dot = p.LastIndexOf('.');
            if (dot > slash + 0 && dot > 0) p = p[..dot];
        }
        return p;
    }

    public static string FolderOf(string name)
    {
        int i = name.LastIndexOf('/');
        return i < 0 ? "" : name[..i];
    }

    public static TextureMatchReport Match(IEnumerable<string> archivePaths, TextureIndex index, string? targetFolder = null)
    {
        var report = new TextureMatchReport();
        string? target = string.IsNullOrWhiteSpace(targetFolder) ? null : Normalize(targetFolder, stripExtension: false);
        foreach (var path in archivePaths)
        {
            var m = target != null ? MatchInFolder(path, index, target) : MatchAuto(path, index);
            report.Items.Add(m);
        }
        if (target == null) ResolveByNeighbours(report);
        return report;
    }

    private static TextureMatch MatchInFolder(string path, TextureIndex index, string target)
    {
        var segs = Normalize(path).Split('/');
        for (int k = 0; k < segs.Length; k++)
        {
            string candidate = target + "/" + string.Join('/', segs.Skip(k));
            if (index.Contains(candidate))
                return new TextureMatch { ArchivePath = path, Status = TextureMatchStatus.Recognized, Entry = candidate, How = "choix manuel" };
        }
        return new TextureMatch { ArchivePath = path, Status = TextureMatchStatus.Unknown, How = "absente du dossier choisi" };
    }

    private static TextureMatch MatchAuto(string path, TextureIndex index)
    {
        var m = new TextureMatch { ArchivePath = path };
        var segs = Normalize(path).Split('/');
        string file = segs[^1];
        var sameFile = index.NamesWithFile(file);
        if (sameFile.Count == 0)
        {
            m.Status = TextureMatchStatus.Unknown;
            return m;
        }

        // 1. Chemin relatif (au moins un dossier), en retirant les dossiers de tête de l'archive.
        for (int k = 0; k < segs.Length - 1; k++)
        {
            string suffix = string.Join('/', segs.Skip(k));
            var hits = sameFile.Where(n => n == suffix || n.EndsWith("/" + suffix, StringComparison.Ordinal)).ToList();
            if (hits.Count == 1) return Recognized(m, hits[0], "chemin");
            if (hits.Count > 1) return Ambiguous(m, hits);
        }

        // 2. Nom de fichier unique dans le jeu.
        if (sameFile.Count == 1) return Recognized(m, sameFile[0], "nom de fichier unique");

        // 3. Dossier apparenté, du plus proche de l'image au plus éloigné.
        for (int k = segs.Length - 2; k >= 0; k--)
        {
            var related = sameFile.Where(n => FolderOf(n).Split('/').Any(s => Related(s, segs[k]))).ToList();
            if (related.Count == 1) return Recognized(m, related[0], "dossier apparenté « " + segs[k] + " »");
            if (related.Count > 1) return Ambiguous(m, related);
        }
        return Ambiguous(m, sameFile.ToList());
    }

    private static TextureMatch Recognized(TextureMatch m, string entry, string how)
    {
        m.Status = TextureMatchStatus.Recognized;
        m.Entry = entry;
        m.How = how;
        return m;
    }

    private static TextureMatch Ambiguous(TextureMatch m, List<string> candidates)
    {
        m.Status = TextureMatchStatus.Ambiguous;
        m.Candidates = candidates.OrderBy(c => c, StringComparer.Ordinal).ToList();
        return m;
    }

    private static readonly Regex NonAlnum = new("[^a-z0-9]+", RegexOptions.CultureInvariant);
    private static readonly Regex VersionToken = new(@"^(v|ver|version)?\d+$", RegexOptions.CultureInvariant);

    /// <summary>Un dossier du jeu est « apparenté » à un dossier de l'archive s'il contient son nom (ou un de ses mots significatifs), ou l'inverse.</summary>
    internal static bool Related(string gameSegment, string archiveSegment)
    {
        string g = NonAlnum.Replace(gameSegment, "");
        string a = NonAlnum.Replace(archiveSegment, "");
        if (g.Length < 3 || a.Length < 3) return false;
        if (g.Contains(a) || a.Contains(g)) return true;
        foreach (var token in NonAlnum.Split(archiveSegment))
        {
            if (token.Length < 3 || VersionToken.IsMatch(token)) continue;
            if (g.Contains(token)) return true;
        }
        return false;
    }

    /// <summary>Images ambiguës : on retient le dossier du jeu déjà trouvé pour les autres images du même dossier de l'archive.</summary>
    private static void ResolveByNeighbours(TextureMatchReport report)
    {
        var byArchiveFolder = report.Items
            .Where(i => i.Status == TextureMatchStatus.Recognized)
            .GroupBy(i => FolderOf(Normalize(i.ArchivePath)))
            .ToDictionary(g => g.Key, g => g.Select(i => FolderOf(i.Entry!)).ToHashSet());
        foreach (var item in report.Items.Where(i => i.Status == TextureMatchStatus.Ambiguous))
        {
            if (!byArchiveFolder.TryGetValue(FolderOf(Normalize(item.ArchivePath)), out var folders)) continue;
            var hits = item.Candidates.Where(c => folders.Contains(FolderOf(c))).ToList();
            if (hits.Count == 1) Recognized(item, hits[0], "même dossier que les autres images");
        }
    }
}
