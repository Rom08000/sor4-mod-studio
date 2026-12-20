using System.Text.Json;
using Sor4.Core.Formats;

namespace Sor4.Core.Game;

public sealed class BackupFileRecord
{
    public string RelativePath { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Size { get; set; }
    public DateTime BackedUpUtc { get; set; }
}

public sealed class VanillaReference
{
    public string SourcePath { get; set; } = "";
    public string Sha256 { get; set; } = "";
    public long Size { get; set; }
    /// <summary>Vrai si l'empreinte correspond à un bigfile d'origine connu pour ce build.</summary>
    public bool Verified { get; set; }
    public DateTime ImportedUtc { get; set; }
}

public sealed class BackupManifest
{
    public string BuildId { get; set; } = "";
    public string GameRoot { get; set; } = "";
    public List<BackupFileRecord> Files { get; set; } = new();
    /// <summary>Fichiers absents à l'origine et ajoutés par SOR4 Mod Studio (supprimés à la restauration).</summary>
    public List<string> AddedFiles { get; set; } = new();
    public VanillaReference? Vanilla { get; set; }
    /// <summary>État d'origine des fichiers data/textures* avant le premier mod de textures (longueur + SHA-256).</summary>
    public List<TextureOrigin> TextureOrigins { get; set; } = new();
}

/// <summary>
/// Fichier data/textures* avant nos ajouts : les mods de textures sont AJOUTÉS à la fin, il suffit donc de tronquer
/// à <see cref="Length"/> pour revenir à l'origine (avec la table sauvegardée).
/// </summary>
public sealed class TextureOrigin
{
    /// <summary>Table, ex. « data/texture_table02 ».</summary>
    public string TableRelativePath { get; set; } = "";
    /// <summary>Fichier de données, ex. « data/textures02 ».</summary>
    public string TexturesRelativePath { get; set; } = "";
    public long Length { get; set; }
    public string Sha256 { get; set; } = "";
    /// <summary>Fin de la zone utilisée par la table d'origine (position + taille maximale).</summary>
    public long TableMaxEnd { get; set; }
    /// <summary>Vrai si le fichier était déjà plus long que ce qu'utilise la table : modifié par un autre outil avant nous.</summary>
    public bool ModifiedBeforeUs { get; set; }
    public DateTime RecordedUtc { get; set; }
}

public sealed record VanillaCandidate(string Path, long Size, string Sha256, bool Verified, bool Readable);

public sealed record RestoreReport(IReadOnlyList<string> Restored, IReadOnlyList<string> Deleted)
{
    /// <summary>Fichiers textures* ramenés à leur longueur d'origine.</summary>
    public IReadOnlyList<string> Truncated { get; init; } = Array.Empty<string>();
    public IReadOnlyList<string> Warnings { get; init; } = Array.Empty<string>();
}

/// <summary>
/// Sauvegarde des fichiers du jeu avant toute première modification, dans
/// %LOCALAPPDATA%\SOR4ModStudio\sauvegardes\&lt;build&gt;\ avec un manifeste JSON.
/// Ne touche jamais aux fichiers que SOR4 Mod Studio ne gère pas.
/// </summary>
public sealed class BackupManager
{
    public const string ManifestName = "manifeste.json";
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public BackupManager(string backupsRoot) => Root = backupsRoot;

    public string Root { get; }

    public string DirFor(GameInstall game) => Path.Combine(Root, game.BuildKey);
    private string FilesDir(GameInstall game) => Path.Combine(DirFor(game), "fichiers");
    private string VanillaPath(GameInstall game) => Path.Combine(DirFor(game), "origine", "bigfile");

    public BackupManifest LoadManifest(GameInstall game)
    {
        string p = Path.Combine(DirFor(game), ManifestName);
        if (File.Exists(p))
            return JsonSerializer.Deserialize<BackupManifest>(File.ReadAllText(p), Json) ?? new BackupManifest();
        return new BackupManifest { BuildId = game.BuildKey, GameRoot = game.RootPath };
    }

    private void SaveManifest(GameInstall game, BackupManifest m)
    {
        Directory.CreateDirectory(DirFor(game));
        string p = Path.Combine(DirFor(game), ManifestName);
        File.WriteAllText(p + AtomicFile.TempSuffix, JsonSerializer.Serialize(m, Json));
        File.Move(p + AtomicFile.TempSuffix, p, overwrite: true);
    }

    private static string Norm(string rel) => rel.Replace('\\', '/');

    private static string ToGamePath(GameInstall game, string rel) =>
        Path.Combine(new[] { game.RootPath }.Concat(Norm(rel).Split('/')).ToArray());

    /// <summary>Sauvegarde le fichier (chemin relatif au dossier du jeu, ex. « data/bigfile ») s'il ne l'est pas déjà.</summary>
    public BackupFileRecord? EnsureBackup(GameInstall game, string relativePath)
    {
        string rel = Norm(relativePath);
        var m = LoadManifest(game);
        var existing = m.Files.FirstOrDefault(f => f.RelativePath == rel);
        if (existing != null) return existing;
        if (m.AddedFiles.Contains(rel)) return null;

        string src = ToGamePath(game, rel);
        if (!File.Exists(src))
        {
            m.AddedFiles.Add(rel);
            SaveManifest(game, m);
            return null;
        }
        string dst = Path.Combine(new[] { FilesDir(game) }.Concat(rel.Split('/')).ToArray());
        string sha = FileHash.Sha256File(src);
        AtomicFile.Copy(src, dst, sha);
        var rec = new BackupFileRecord
        {
            RelativePath = rel, Sha256 = sha, Size = new FileInfo(src).Length, BackedUpUtc = DateTime.UtcNow,
        };
        m.Files.Add(rec);
        if (rel == "data/bigfile" && m.Vanilla == null && KnownBuilds.VanillaBigfile(game.BuildId)?.Sha256 == sha)
            m.Vanilla = new VanillaReference { SourcePath = src, Sha256 = sha, Size = rec.Size, Verified = true, ImportedUtc = DateTime.UtcNow };
        SaveManifest(game, m);
        return rec;
    }

    public string? GetBackupPath(GameInstall game, string relativePath)
    {
        string rel = Norm(relativePath);
        var m = LoadManifest(game);
        if (m.Files.All(f => f.RelativePath != rel)) return null;
        return Path.Combine(new[] { FilesDir(game) }.Concat(rel.Split('/')).ToArray());
    }

    public bool HasBackup(GameInstall game) => LoadManifest(game).Files.Count > 0;

    // ---------- Référence « jeu d'origine » ----------

    /// <summary>Cherche dans data\ des copies du bigfile laissées par d'autres outils (ex. bigfile_rep8_18163_backup). Lecture seule.</summary>
    public IReadOnlyList<VanillaCandidate> FindVanillaCandidates(GameInstall game)
    {
        var list = new List<VanillaCandidate>();
        if (!Directory.Exists(game.DataDir)) return list;
        var known = KnownBuilds.VanillaBigfile(game.BuildId);
        foreach (var path in Directory.EnumerateFiles(game.DataDir, "bigfile*"))
        {
            string name = Path.GetFileName(path);
            if (name.Equals("bigfile", StringComparison.OrdinalIgnoreCase) || name.EndsWith(AtomicFile.TempSuffix)) continue;
            var fi = new FileInfo(path);
            string sha = FileHash.Sha256File(path);
            bool verified = known != null ? known.Sha256 == sha && known.Size == fi.Length : false;
            bool readable;
            try { Bigfile.Load(path); readable = true; } catch { readable = false; }
            list.Add(new VanillaCandidate(path, fi.Length, sha, verified, readable));
        }
        return list;
    }

    /// <summary>Copie une référence « jeu d'origine » dans nos sauvegardes (la source n'est jamais modifiée).</summary>
    public VanillaReference ImportVanillaReference(GameInstall game, VanillaCandidate c)
    {
        if (!c.Readable) throw new InvalidDataException("Ce fichier n'est pas un bigfile lisible.");
        AtomicFile.Copy(c.Path, VanillaPath(game), c.Sha256);
        var m = LoadManifest(game);
        m.Vanilla = new VanillaReference
        {
            SourcePath = c.Path, Sha256 = c.Sha256, Size = c.Size, Verified = c.Verified, ImportedUtc = DateTime.UtcNow,
        };
        SaveManifest(game, m);
        return m.Vanilla;
    }

    /// <summary>Chemin du bigfile « jeu d'origine » (référence importée, ou sauvegarde si elle est elle-même d'origine).</summary>
    public string? GetVanillaBigfilePath(GameInstall game)
    {
        var m = LoadManifest(game);
        if (m.Vanilla == null) return null;
        if (File.Exists(VanillaPath(game)) && FileHash.Sha256File(VanillaPath(game)) == m.Vanilla.Sha256) return VanillaPath(game);
        var b = GetBackupPath(game, "data/bigfile");
        var rec = m.Files.FirstOrDefault(f => f.RelativePath == "data/bigfile");
        if (b != null && rec != null && rec.Sha256 == m.Vanilla.Sha256) return b;
        return null;
    }

    // ---------- Textures (ajout en fin de fichier + troncature) ----------

    public TextureOrigin? GetTextureOrigin(GameInstall game, string tableRelativePath) =>
        LoadManifest(game).TextureOrigins.FirstOrDefault(o => o.TableRelativePath == Norm(tableRelativePath));

    /// <summary>
    /// Avant le premier ajout dans data/textures* : sauvegarde la table (petite) et note la longueur + le SHA-256 du gros fichier
    /// (calcul avec progression). Si le fichier est déjà plus long que ce qu'utilise la table, il a été modifié par un autre
    /// outil : cet état est pris comme « origine » et signalé.
    /// </summary>
    public TextureOrigin EnsureTextureOrigin(GameInstall game, string tableRelativePath, IProgress<double>? progress = null)
    {
        string tableRel = Norm(tableRelativePath);
        if (GetTextureOrigin(game, tableRel) is { } existing) return existing;
        string tableName = tableRel[(tableRel.LastIndexOf('/') + 1)..];
        string texturesRel = tableRel[..(tableRel.LastIndexOf('/') + 1)] + Textures.TextureIndex.TexturesFileFor(tableName);
        string texturesPath = ToGamePath(game, texturesRel);
        if (!File.Exists(texturesPath)) throw new FileNotFoundException($"Fichier {texturesRel} introuvable dans le dossier du jeu.", texturesPath);
        EnsureBackup(game, tableRel);
        var table = TextureTable.Load(GetBackupPath(game, tableRel) ?? ToGamePath(game, tableRel));
        long length = new FileInfo(texturesPath).Length;
        long maxEnd = table.MaxEnd;
        if (length < maxEnd)
            throw new InvalidDataException($"{texturesRel} est plus court que ce qu'indique {tableName} : fichiers du jeu incohérents. Vérifiez l'intégrité des fichiers dans Steam.");
        string sha = FileHash.Sha256File(texturesPath, progress);
        var origin = new TextureOrigin
        {
            TableRelativePath = tableRel, TexturesRelativePath = texturesRel, Length = length, Sha256 = sha,
            TableMaxEnd = maxEnd, ModifiedBeforeUs = length > maxEnd, RecordedUtc = DateTime.UtcNow,
        };
        var m = LoadManifest(game);
        m.TextureOrigins.RemoveAll(o => o.TableRelativePath == tableRel);
        m.TextureOrigins.Add(origin);
        SaveManifest(game, m);
        return origin;
    }

    /// <summary>
    /// Ramène data/textures* à sa longueur d'origine (supprime nos ajouts). Vérifie ensuite la longueur, et le SHA-256 si demandé.
    /// Renvoie vrai si le fichier a été raccourci.
    /// </summary>
    public bool TruncateTextures(GameInstall game, TextureOrigin origin, bool verifySha, IProgress<double>? progress = null)
    {
        string path = ToGamePath(game, origin.TexturesRelativePath);
        if (!File.Exists(path)) throw new FileNotFoundException($"{origin.TexturesRelativePath} introuvable.", path);
        bool truncated = false;
        long len = new FileInfo(path).Length;
        if (len < origin.Length)
            throw new IOException($"{origin.TexturesRelativePath} est plus court qu'à l'origine ({len} octets au lieu de {origin.Length}) : " +
                                  "il a été modifié par un autre programme (mise à jour Steam ?). Vérifiez l'intégrité des fichiers dans Steam.");
        if (len > origin.Length)
        {
            using var fs = new FileStream(path, FileMode.Open, FileAccess.Write, FileShare.None);
            fs.SetLength(origin.Length);
            fs.Flush(true);
            truncated = true;
        }
        if (new FileInfo(path).Length != origin.Length) throw new IOException($"Échec de la remise à longueur de {origin.TexturesRelativePath}.");
        if (verifySha && FileHash.Sha256File(path, progress) != origin.Sha256)
            throw new IOException($"{origin.TexturesRelativePath} ne correspond plus à l'origine notée (SHA-256 différent). Vérifiez l'intégrité des fichiers dans Steam.");
        return truncated;
    }

    // ---------- Restauration ----------

    /// <summary>
    /// Remet les fichiers sauvegardés (vérification SHA-256), supprime les fichiers ajoutés par nous,
    /// ramène data/textures* à leur longueur d'origine (puis vérifie leur SHA-256 si <paramref name="verifyTextures"/>).
    /// Si <paramref name="useVanillaBigfile"/> et qu'une référence d'origine existe, data/bigfile est restauré depuis celle-ci.
    /// </summary>
    public RestoreReport RestoreAll(GameInstall game, bool useVanillaBigfile, IProgress<double>? progress = null, bool verifyTextures = true)
    {
        var m = LoadManifest(game);
        var restored = new List<string>();
        var deleted = new List<string>();
        var truncated = new List<string>();
        var warnings = new List<string>();
        foreach (var origin in m.TextureOrigins)
        {
            try
            {
                if (TruncateTextures(game, origin, verifyTextures, progress)) truncated.Add(origin.TexturesRelativePath);
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException)
            {
                warnings.Add(ex.Message);
            }
        }
        string? vanilla = useVanillaBigfile ? GetVanillaBigfilePath(game) : null;
        foreach (var rec in m.Files)
        {
            string target = ToGamePath(game, rec.RelativePath);
            if (rec.RelativePath == "data/bigfile" && vanilla != null)
            {
                AtomicFile.Copy(vanilla, target, m.Vanilla!.Sha256);
            }
            else
            {
                string src = Path.Combine(new[] { FilesDir(game) }.Concat(rec.RelativePath.Split('/')).ToArray());
                if (!File.Exists(src)) throw new FileNotFoundException("Sauvegarde introuvable : " + src);
                AtomicFile.Copy(src, target, rec.Sha256);
            }
            restored.Add(rec.RelativePath);
        }
        foreach (var rel in m.AddedFiles)
        {
            string target = ToGamePath(game, rel);
            if (File.Exists(target)) { File.Delete(target); deleted.Add(rel); }
        }
        m.AddedFiles.Clear();
        // Les origines des textures sont relevées à nouveau au prochain mod de textures (le jeu a pu être mis à jour d'ici là).
        if (warnings.Count == 0) m.TextureOrigins.Clear();
        SaveManifest(game, m);
        return new RestoreReport(restored, deleted) { Truncated = truncated, Warnings = warnings };
    }

    /// <summary>Restaure un seul fichier (ou le supprime s'il avait été ajouté par nous).</summary>
    public void RestoreOne(GameInstall game, string relativePath)
    {
        string rel = Norm(relativePath);
        var m = LoadManifest(game);
        string target = ToGamePath(game, rel);
        var rec = m.Files.FirstOrDefault(f => f.RelativePath == rel);
        if (rec != null)
        {
            string src = Path.Combine(new[] { FilesDir(game) }.Concat(rel.Split('/')).ToArray());
            AtomicFile.Copy(src, target, rec.Sha256);
        }
        else if (m.AddedFiles.Remove(rel))
        {
            if (File.Exists(target)) File.Delete(target);
            SaveManifest(game, m);
        }
    }
}
