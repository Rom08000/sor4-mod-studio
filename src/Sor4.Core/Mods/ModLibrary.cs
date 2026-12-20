using System.IO.Compression;
using System.Text.Json;
using System.Text.Json.Serialization;
using Sor4.Core.Formats;
using Sor4.Core.Textures;

namespace Sor4.Core.Mods;

public enum ModFileKind
{
    Bigfile,
    TextureTable,
    Textures,
    DataFile,
    /// <summary>Fichier du dossier x64 (à côté de SOR4.exe), ex. le mod Rage Bots.</summary>
    ExeDirFile,
}

public sealed class ModFile
{
    /// <summary>Chemin relatif au dossier du jeu, ex. « data/bigfile ».</summary>
    public string GameRelativePath { get; set; } = "";
    public ModFileKind Kind { get; set; }
    public long Size { get; set; }
    public string Sha256 { get; set; } = "";
}

public sealed class ModInfo
{
    public string Id { get; set; } = "";
    public string Name { get; set; } = "";
    public string Source { get; set; } = "zip";       // zip | gamebanana | nexus
    public string? SourceId { get; set; }
    public string? SourceUrl { get; set; }
    public string? Author { get; set; }
    public string? ArchiveName { get; set; }
    public DateTime ImportedUtc { get; set; }
    /// <summary>Build du jeu installé au moment de l'import (indicatif).</summary>
    public string? GameBuildAtImport { get; set; }
    public List<ModFile> Files { get; set; } = new();
    /// <summary>Fichiers de l'archive non installés (documentation, images, DLL…).</summary>
    public List<string> IgnoredFiles { get; set; } = new();

    /// <summary>Images (PNG) du mod qui remplacent des textures du jeu (mods prévus pour les explorateurs de textures).</summary>
    public List<ModTexture> Textures { get; set; } = new();
    /// <summary>Dossier du jeu choisi à la main pour les images (ex. « animatedsprites/sor2/playables/sprsor2shiva »), sinon automatique.</summary>
    public string? TextureTarget { get; set; }

    public bool HasBigfile => Files.Any(f => f.Kind == ModFileKind.Bigfile);
    [JsonIgnore] public bool IsTextureMod => Textures.Count > 0;
    [JsonIgnore] public int TexturesRecognized => Textures.Count(t => t.Status == TextureMatchStatus.Recognized && t.Entry != null);
    [JsonIgnore] public int TexturesAmbiguous => Textures.Count(t => t.Status == TextureMatchStatus.Ambiguous);
    [JsonIgnore] public int TexturesUnknown => Textures.Count(t => t.Status == TextureMatchStatus.Unknown);

    /// <summary>Résumé lisible : « 53 texture(s) reconnue(s) / 0 ambiguë(s) / 0 inconnue(s) • 1 fichier(s) ignoré(s) ».</summary>
    public string DescribeTextures() =>
        $"{TexturesRecognized} texture(s) reconnue(s) / {TexturesAmbiguous} ambiguë(s) / {TexturesUnknown} inconnue(s)" +
        (IgnoredFiles.Count > 0 ? $" • {IgnoredFiles.Count} fichier(s) ignoré(s)" : "");
}

/// <summary>Une image du mod et la texture du jeu qu'elle remplace.</summary>
public sealed class ModTexture
{
    /// <summary>Chemin dans l'archive, ex. « sprsor1blaze/sor1_blaze001.png ».</summary>
    public string ArchivePath { get; set; } = "";
    /// <summary>Copie dans le dossier du mod, relative à celui-ci (ex. « images/0001.png »).</summary>
    public string StoredFile { get; set; } = "";
    public long Size { get; set; }
    public string Sha256 { get; set; } = "";
    public TextureMatchStatus Status { get; set; }
    /// <summary>Texture du jeu remplacée (ex. « animatedsprites/sor1/playables/sprsor1blaze/sor1_blaze001 »).</summary>
    public string? Entry { get; set; }
    public List<string> Candidates { get; set; } = new();
    public string? How { get; set; }
}

public sealed record ModCompatibility(int MissingEntries, int ExtraEntries, bool Readable)
{
    public bool LooksCompatible => Readable && MissingEntries == 0;

    public string Describe() => !Readable
        ? "Le bigfile de ce mod est illisible."
        : LooksCompatible
            ? (ExtraEntries == 0 ? "Compatible avec votre version du jeu." : $"Compatible ({ExtraEntries} ressource(s) ajoutée(s) par le mod).")
            : $"⚠️ Ce mod semble prévu pour une autre version du jeu : {MissingEntries} ressource(s) de votre jeu y manquent.";
}

/// <summary>
/// Bibliothèque de mods : %LOCALAPPDATA%\SOR4ModStudio\mods\&lt;id&gt;\ (mod.json + fichiers\…).
/// </summary>
public sealed class ModLibrary
{
    public const string InfoName = "mod.json";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public ModLibrary(string root)
    {
        Root = root;
    }

    public string Root { get; }

    public string ModDir(string id) => Path.Combine(Root, id);
    public string FilePath(string id, string gameRelativePath) =>
        Path.Combine(new[] { ModDir(id), "fichiers" }.Concat(gameRelativePath.Split('/')).ToArray());

    public IReadOnlyList<ModInfo> List()
    {
        if (!Directory.Exists(Root)) return Array.Empty<ModInfo>();
        var list = new List<ModInfo>();
        foreach (var dir in Directory.EnumerateDirectories(Root))
        {
            string p = Path.Combine(dir, InfoName);
            if (!File.Exists(p)) continue;
            try
            {
                var m = JsonSerializer.Deserialize<ModInfo>(File.ReadAllText(p), Json);
                if (m != null) list.Add(m);
            }
            catch (JsonException) { /* mod abîmé : ignoré */ }
        }
        return list.OrderByDescending(m => m.ImportedUtc).ToList();
    }

    public ModInfo? Get(string id) => List().FirstOrDefault(m => m.Id == id);

    public void Delete(string id)
    {
        string d = ModDir(id);
        if (Directory.Exists(d)) Directory.Delete(d, recursive: true);
    }

    /// <summary>
    /// Classe une entrée d'archive : renvoie le chemin relatif au jeu (« data/… ») ou null si le fichier n'est pas installé.
    /// Règles : tout ce qui est sous un dossier « data/ » est copié tel quel sous data ;
    /// bigfile / texture_table* / textures* isolés vont dans data.
    /// </summary>
    public static (string? GamePath, ModFileKind Kind) Classify(string archivePath)
    {
        string p = archivePath.Replace('\\', '/').TrimStart('/');
        string file = p[(p.LastIndexOf('/') + 1)..];
        var kind = KindOf(file);
        var segs = p.Split('/');
        int dataIdx = Array.FindLastIndex(segs, s => s.Equals("data", StringComparison.OrdinalIgnoreCase));
        if (dataIdx >= 0 && dataIdx < segs.Length - 1)
        {
            string rel = "data/" + string.Join('/', segs.Skip(dataIdx + 1));
            if (segs.Skip(dataIdx + 1).Any(s => s == ".." || s.Length == 0)) return (null, kind);
            return (rel, kind);
        }
        if (kind != ModFileKind.DataFile) return ("data/" + file, kind);
        int x64Idx = Array.FindLastIndex(segs, s => s.Equals("x64", StringComparison.OrdinalIgnoreCase));
        if (x64Idx >= 0 && x64Idx < segs.Length - 1)
        {
            if (segs.Skip(x64Idx + 1).Any(s => s == ".." || s.Length == 0)) return (null, ModFileKind.ExeDirFile);
            return ("x64/" + string.Join('/', segs.Skip(x64Idx + 1)), ModFileKind.ExeDirFile);
        }
        // Mod « Rage Bots » : SDL2.dll, SDL2_real.dll et SoR4Bots.ini se copient à côté de SOR4.exe.
        if (RageBotsFiles.Contains(file, StringComparer.OrdinalIgnoreCase)) return ("x64/" + file, ModFileKind.ExeDirFile);
        return (null, kind);
    }

    public static readonly string[] RageBotsFiles = { "SDL2.dll", "SDL2_real.dll", "SoR4Bots.ini" };

    private static ModFileKind KindOf(string fileName)
    {
        string f = fileName.ToLowerInvariant();
        if (f == "bigfile") return ModFileKind.Bigfile;
        if (System.Text.RegularExpressions.Regex.IsMatch(f, @"^texture_table\d*$")) return ModFileKind.TextureTable;
        if (System.Text.RegularExpressions.Regex.IsMatch(f, @"^textures\d*$")) return ModFileKind.Textures;
        return ModFileKind.DataFile;
    }

    public static readonly string[] SupportedExtensions = { ".zip", ".7z", ".rar" };

    public static bool IsSupportedArchive(string path) =>
        SupportedExtensions.Contains(Path.GetExtension(path).ToLowerInvariant());

    /// <summary>Compatibilité : importe une archive (.zip, .7z ou .rar).</summary>
    public ModInfo ImportZip(string zipPath, string? displayName = null, string? gameBuild = null,
        string source = "zip", string? sourceId = null, string? sourceUrl = null, string? author = null) =>
        ImportArchive(zipPath, displayName, gameBuild, source, sourceId, sourceUrl, author);

    /// <summary>
    /// Importe une archive dans la bibliothèque : .zip (System.IO.Compression), .7z et .rar (SharpCompress, licence MIT).
    /// </summary>
    public ModInfo ImportArchive(string archivePath, string? displayName = null, string? gameBuild = null,
        string source = "zip", string? sourceId = null, string? sourceUrl = null, string? author = null,
        TextureIndex? textureIndex = null)
    {
        string ext = Path.GetExtension(archivePath).ToLowerInvariant();
        if (!SupportedExtensions.Contains(ext))
            throw new NotSupportedException($"Format d'archive non pris en charge ({ext}). Formats acceptés : .zip, .7z, .rar.");
        if (!File.Exists(archivePath)) throw new FileNotFoundException("Archive introuvable.", archivePath);

        string id = MakeId(displayName ?? Path.GetFileNameWithoutExtension(archivePath), sourceId);
        string dir = ModDir(id);
        if (Directory.Exists(dir)) Directory.Delete(dir, true);
        Directory.CreateDirectory(dir);
        var info = new ModInfo
        {
            Id = id,
            Name = displayName ?? Path.GetFileNameWithoutExtension(archivePath),
            Source = source, SourceId = sourceId, SourceUrl = sourceUrl, Author = author,
            ArchiveName = Path.GetFileName(archivePath),
            ImportedUtc = DateTime.UtcNow,
            GameBuildAtImport = gameBuild,
        };

        var images = new List<ModTexture>();
        void Extract(string key, Func<Stream> open)
        {
            var (gamePath, kind) = Classify(key);
            if (gamePath == null && TextureMatcher.IsImage(key))
            {
                string norm = TextureMatcher.Normalize(key, stripExtension: false);
                if (images.Any(i => TextureMatcher.Normalize(i.ArchivePath, stripExtension: false) == norm))
                {
                    info.IgnoredFiles.Add(key + " (doublon)");
                    return;
                }
                // Nom de stockage neutre : aucun chemin de l'archive n'est utilisé sur le disque.
                string stored = $"images/{images.Count + 1:D4}.png";
                string dstImg = Path.Combine(dir, "images", $"{images.Count + 1:D4}.png");
                Directory.CreateDirectory(Path.GetDirectoryName(dstImg)!);
                using (var src = open())
                using (var fs = File.Create(dstImg))
                    src.CopyTo(fs);
                images.Add(new ModTexture
                {
                    ArchivePath = key.Replace('\\', '/'), StoredFile = stored, Size = new FileInfo(dstImg).Length,
                    Sha256 = Game.FileHash.Sha256File(dstImg),
                });
                return;
            }
            if (gamePath == null) { info.IgnoredFiles.Add(key); return; }
            if (info.Files.Any(f => f.GameRelativePath.Equals(gamePath, StringComparison.OrdinalIgnoreCase)))
            {
                info.IgnoredFiles.Add(key + " (doublon)");
                return;
            }
            string dst = FilePath(id, gamePath);
            Directory.CreateDirectory(Path.GetDirectoryName(dst)!);
            using (var src = open())
            using (var fs = File.Create(dst))
                src.CopyTo(fs);
            info.Files.Add(new ModFile
            {
                GameRelativePath = gamePath, Kind = kind, Size = new FileInfo(dst).Length,
                Sha256 = Game.FileHash.Sha256File(dst),
            });
        }

        try
        {
            if (ext == ".zip")
            {
                using var zip = ZipFile.OpenRead(archivePath);
                foreach (var entry in zip.Entries)
                    if (!string.IsNullOrEmpty(entry.Name)) Extract(entry.FullName, entry.Open);
            }
            else
            {
                using var archive = SharpCompress.Archives.ArchiveFactory.Open(archivePath);
                foreach (var entry in archive.Entries)
                {
                    if (entry.IsDirectory || string.IsNullOrEmpty(entry.Key)) continue;
                    if (entry.IsEncrypted) throw new InvalidDataException("archive protégée par mot de passe");
                    Extract(entry.Key, entry.OpenEntryStream);
                }
            }
        }
        catch (Exception ex) when (ex is not NotSupportedException)
        {
            Directory.Delete(dir, true);
            throw new InvalidDataException("Archive illisible : " + ex.Message, ex);
        }
        if (info.Files.Count == 0 && images.Count == 0)
        {
            Directory.Delete(dir, true);
            throw new InvalidDataException("Cette archive ne contient aucun fichier du jeu à installer (bigfile, textures, dossier data ou images PNG).");
        }
        if (images.Count > 0)
        {
            info.Textures = images;
            ApplyMatch(info, textureIndex);
            if (info.Files.Count > 0)
            {
                // Mod « classique » : seules les images reconnues sont gardées ; les autres sont des aperçus.
                foreach (var t in info.Textures.Where(t => t.Status != TextureMatchStatus.Recognized).ToList())
                {
                    info.IgnoredFiles.Add(t.ArchivePath);
                    File.Delete(Path.Combine(dir, t.StoredFile));
                    info.Textures.Remove(t);
                }
            }
        }
        var bf = info.Files.FirstOrDefault(f => f.Kind == ModFileKind.Bigfile);
        if (bf != null)
        {
            try { Bigfile.Load(FilePath(id, bf.GameRelativePath)); }
            catch (Exception ex)
            {
                Directory.Delete(dir, true);
                throw new InvalidDataException("Le bigfile de ce mod est illisible : " + ex.Message, ex);
            }
        }
        File.WriteAllText(Path.Combine(dir, InfoName), JsonSerializer.Serialize(info, Json));
        return info;
    }

    /// <summary>Recalcule la correspondance images → textures du jeu (automatique, ou dans le dossier <see cref="ModInfo.TextureTarget"/>).</summary>
    public static TextureMatchReport ApplyMatch(ModInfo info, TextureIndex? index)
    {
        bool noIndex = index == null || index.IsEmpty;
        var report = TextureMatcher.Match(info.Textures.Select(t => t.ArchivePath),
            index ?? TextureIndex.From(Array.Empty<(string, IEnumerable<string>)>()), info.TextureTarget);
        for (int i = 0; i < info.Textures.Count; i++)
        {
            var t = info.Textures[i];
            var m = report.Items[i];
            t.Status = m.Status;
            t.Entry = m.Entry;
            t.Candidates = m.Candidates;
            t.How = noIndex ? "tables de textures du jeu introuvables" : m.How;
        }
        return report;
    }

    /// <summary>Dossiers du jeu suggérés pour les images ambiguës d'un mod.</summary>
    public static IReadOnlyList<string> SuggestedTargets(ModInfo info) => info.Textures
        .Where(t => t.Status == TextureMatchStatus.Ambiguous)
        .SelectMany(t => t.Candidates)
        .GroupBy(TextureMatcher.FolderOf)
        .OrderByDescending(g => g.Count()).ThenBy(g => g.Key, StringComparer.Ordinal)
        .Select(g => g.Key)
        .ToList();

    /// <summary>Enregistre mod.json.</summary>
    public void Save(ModInfo info) =>
        File.WriteAllText(Path.Combine(ModDir(info.Id), InfoName), JsonSerializer.Serialize(info, Json));

    /// <summary>Chemin de l'image enregistrée d'un mod de textures.</summary>
    public string TexturePath(ModInfo info, ModTexture t) =>
        Path.Combine(new[] { ModDir(info.Id) }.Concat(t.StoredFile.Split('/')).ToArray());

    /// <summary>Compare les noms de ressources du bigfile du mod avec ceux du jeu de référence.</summary>
    public static ModCompatibility CheckCompatibility(string modBigfilePath, Bigfile reference)
    {
        Bigfile mod;
        try { mod = Bigfile.Load(modBigfilePath); }
        catch { return new ModCompatibility(0, 0, false); }
        var refKeys = new HashSet<string>(reference.Entries.Select(e => e.TypeName + "|" + e.Name));
        var modKeys = new HashSet<string>(mod.Entries.Select(e => e.TypeName + "|" + e.Name));
        int missing = refKeys.Count(k => !modKeys.Contains(k));
        int extra = modKeys.Count(k => !refKeys.Contains(k));
        return new ModCompatibility(missing, extra, true);
    }

    private static string MakeId(string name, string? sourceId)
    {
        var chars = name.ToLowerInvariant().Select(c => char.IsLetterOrDigit(c) && c < 128 ? c : '-').ToArray();
        string slug = string.Join('-', new string(chars).Split('-', StringSplitOptions.RemoveEmptyEntries));
        if (slug.Length > 40) slug = slug[..40].TrimEnd('-');
        if (slug.Length == 0) slug = "mod";
        return sourceId != null ? $"{slug}-{sourceId}" : $"{slug}-{DateTime.UtcNow:yyyyMMddHHmmss}";
    }
}
