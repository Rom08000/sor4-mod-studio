using System.Text.Json;
using System.Text.RegularExpressions;
using Sor4.Core.Textures;

namespace Sor4.Core.Levels;

/// <summary>Ce que l'actualisation du dossier des niveaux a trouvé.</summary>
public sealed class LevelScanReport
{
    /// <summary>Niveaux lus dans un sous-dossier (niveau.json), déjà connus ou non.</summary>
    public List<CustomLevel> Found { get; } = new();
    /// <summary>Niveaux créés depuis un sous-dossier qui ne contenait que des images.</summary>
    public List<CustomLevel> Imported { get; } = new();
    /// <summary>Sous-dossiers vides (en attente d'une image).</summary>
    public List<string> Waiting { get; } = new();
    /// <summary>Problèmes (fichier illisible…), en clair.</summary>
    public List<string> Problems { get; } = new();
}

/// <summary>
/// Dossier des niveaux : un sous-dossier par niveau, avec « niveau.json » (étapes, ennemis, objets) et « fond.png »
/// (l'image de la carte, 1 400 px de haut). Un sous-dossier qui ne contient que des images devient un nouveau niveau :
/// ses images, dans l'ordre de leur nom, sont mises bout à bout pour faire la carte.
/// Les dossiers dont le nom commence par « _ » sont ignorés (« _corbeille » reçoit les niveaux supprimés).
/// </summary>
public sealed class LevelLibrary
{
    public const string LevelFile = "niveau.json";
    public const string ImageFile = "fond.png";
    public const string Trash = "_corbeille";
    public static readonly string[] ImageExtensions = { ".png", ".jpg", ".jpeg", ".bmp" };
    private static readonly JsonSerializerOptions Json = new() { WriteIndented = true };

    public LevelLibrary(string root) => Root = root;

    public string Root { get; }

    public string FolderOf(CustomLevel lv) => Path.Combine(Root, lv.FolderName ?? SafeName(lv.Name));

    /// <summary>Nom de dossier Windows valide tiré du nom du niveau.</summary>
    public static string SafeName(string name)
    {
        var s = Regex.Replace(name ?? "", "[<>:\"/\\\\|?*\\x00-\\x1F]", " ");
        s = Regex.Replace(s, @"\s+", " ").Trim().TrimEnd('.', ' ').TrimStart('_');
        if (s.Length == 0) s = "Niveau";
        if (Regex.IsMatch(s, @"^(CON|PRN|AUX|NUL|COM\d|LPT\d)$", RegexOptions.IgnoreCase)) s += " niveau";
        return s.Length > 60 ? s[..60].TrimEnd() : s;
    }

    /// <summary>Sous-dossier libre pour un nouveau niveau (« Docks », « Docks 2 »…).</summary>
    public string FreeFolderName(string levelName, string? keep = null)
    {
        string b = SafeName(levelName);
        if (b == keep || !Directory.Exists(Path.Combine(Root, b))) return b;
        for (int i = 2; ; i++) if ($"{b} {i}" == keep || !Directory.Exists(Path.Combine(Root, $"{b} {i}"))) return $"{b} {i}";
    }

    /// <summary>Crée un sous-dossier vide à remplir d'images ; renvoie son chemin.</summary>
    public string CreateFolder(string name)
    {
        string dir = Path.Combine(Root, FreeFolderName(name));
        Directory.CreateDirectory(dir);
        return dir;
    }

    /// <summary>
    /// Range un niveau (carte neuve) dans son sous-dossier : niveau.json, plus fond.png si l'image est donnée.
    /// Si le niveau a changé de nom et que son dossier n'a que nos fichiers, le dossier est renommé.
    /// </summary>
    public void Save(CustomLevel lv, RgbaImage? image)
    {
        if (lv.Map == null) throw new ArgumentException("Seules les cartes neuves ont un dossier.");
        Directory.CreateDirectory(Root);
        if (lv.FolderName == null || !Directory.Exists(Path.Combine(Root, lv.FolderName)))
            lv.FolderName = FreeFolderName(lv.Name);
        else if (SafeName(lv.Name) != lv.FolderName && !Directory.Exists(Path.Combine(Root, SafeName(lv.Name))))
        {
            try { Directory.Move(Path.Combine(Root, lv.FolderName), Path.Combine(Root, SafeName(lv.Name))); lv.FolderName = SafeName(lv.Name); }
            catch (IOException) { }   // dossier ouvert dans l'Explorateur : on garde l'ancien nom
        }
        string dir = Path.Combine(Root, lv.FolderName);
        Directory.CreateDirectory(dir);
        if (image != null) AtomicWrite(Path.Combine(dir, ImageFile), TextureCodec.EncodePng(image));
        AtomicWrite(Path.Combine(dir, LevelFile), JsonSerializer.SerializeToUtf8Bytes(lv, Json));
    }

    private static void AtomicWrite(string file, byte[] data)
    {
        File.WriteAllBytes(file + ".tmp", data);
        File.Move(file + ".tmp", file, overwrite: true);
    }

    /// <summary>Met le sous-dossier d'un niveau supprimé dans « _corbeille » (rien n'est effacé).</summary>
    public string? MoveToTrash(CustomLevel lv)
    {
        if (lv.FolderName == null) return null;
        string dir = Path.Combine(Root, lv.FolderName);
        if (!Directory.Exists(dir)) return null;
        string trash = Path.Combine(Root, Trash);
        Directory.CreateDirectory(trash);
        string target = Path.Combine(trash, lv.FolderName);
        for (int i = 2; Directory.Exists(target); i++) target = Path.Combine(trash, $"{lv.FolderName} {i}");
        Directory.Move(dir, target);
        return target;
    }

    /// <summary>
    /// Parcourt le dossier. <paramref name="decode"/> lit une image (PNG, JPEG, BMP) ; <paramref name="newLevel"/>
    /// fabrique les étapes d'un niveau créé depuis des images (largeur de carte en pixels → niveau).
    /// <paramref name="knownIds"/> : identifiants déjà pris par d'autres niveaux (un dossier copié reçoit un nouvel identifiant).
    /// </summary>
    public LevelScanReport Scan(Func<string, RgbaImage> decode, Func<string, int, CustomLevel> newLevel)
    {
        var rep = new LevelScanReport();
        if (!Directory.Exists(Root)) return rep;
        var seenIds = new HashSet<string>();
        foreach (var dir in Directory.EnumerateDirectories(Root).OrderBy(d => d, StringComparer.OrdinalIgnoreCase))
        {
            string name = Path.GetFileName(dir);
            if (name.StartsWith('_') || name.StartsWith('.')) continue;
            string json = Path.Combine(dir, LevelFile);
            try
            {
                if (File.Exists(json))
                {
                    var lv = JsonSerializer.Deserialize<CustomLevel>(File.ReadAllBytes(json), Json);
                    if (lv?.Map == null) { rep.Problems.Add($"« {name} » : {LevelFile} ne décrit pas une carte neuve."); continue; }
                    bool changed = false;
                    if (string.IsNullOrWhiteSpace(lv.Id) || !seenIds.Add(lv.Id)) { lv.Id = Guid.NewGuid().ToString("N")[..8]; seenIds.Add(lv.Id); changed = true; }
                    if (lv.FolderName != name) { lv.FolderName = name; changed = true; }
                    if (string.IsNullOrWhiteSpace(lv.Name)) { lv.Name = name; changed = true; }
                    if (!File.Exists(Path.Combine(dir, ImageFile)))
                    {
                        var imgs = Images(dir);
                        if (imgs.Count == 0) { rep.Problems.Add($"« {name} » : image de la carte ({ImageFile}) introuvable."); }
                        else
                        {
                            var map = Assemble(imgs.Select(decode).ToList());
                            AtomicWrite(Path.Combine(dir, ImageFile), TextureCodec.EncodePng(map));
                            lv.Map.WidthPx = map.Width; lv.Map.HeightPx = map.Height;
                            changed = true;
                        }
                    }
                    if (changed) AtomicWrite(json, JsonSerializer.SerializeToUtf8Bytes(lv, Json));
                    rep.Found.Add(lv);
                    continue;
                }
                var images = Images(dir);
                if (images.Count == 0) { rep.Waiting.Add(name); continue; }
                var full = Assemble(images.Select(decode).ToList());
                var created = newLevel(name, full.Width);
                if (created.Map == null) continue;
                created.FolderName = name;
                created.Map.Source = NewMapSpec.SourceImage;
                created.Map.WidthPx = full.Width; created.Map.HeightPx = full.Height;
                while (!seenIds.Add(created.Id)) created.Id = Guid.NewGuid().ToString("N")[..8];
                AtomicWrite(Path.Combine(dir, ImageFile), TextureCodec.EncodePng(full));
                AtomicWrite(json, JsonSerializer.SerializeToUtf8Bytes(created, Json));
                rep.Imported.Add(created);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or InvalidDataException or ArgumentException or NotSupportedException or InvalidOperationException)
            {
                rep.Problems.Add($"« {name} » : {ex.Message}");
            }
        }
        return rep;
    }

    /// <summary>Images d'un sous-dossier, dans l'ordre de leur nom (sans « fond.png », qui est la carte déjà faite).</summary>
    public static List<string> Images(string dir) => Directory.EnumerateFiles(dir)
        .Where(f => ImageExtensions.Contains(Path.GetExtension(f).ToLowerInvariant()) && !Path.GetFileName(f).Equals(ImageFile, StringComparison.OrdinalIgnoreCase))
        .OrderBy(f => f, StringComparer.OrdinalIgnoreCase).ToList();

    /// <summary>Une image : remise à 1 400 px de haut. Plusieurs : mises bout à bout avec un fondu.</summary>
    public static RgbaImage Assemble(IReadOnlyList<RgbaImage> images)
    {
        if (images.Count == 1) return MapImage.FitHeight(images[0]);
        var fitted = images.Select(i => MapImage.FitHeight(i, MapImage.StandardHeight, minWidth: 1, maxWidth: 40000)).ToList();
        int blend = 160;
        int width = Math.Clamp(fitted.Sum(i => i.Width) - blend * (fitted.Count - 1), NewMapBuilder.MinWidthPx, NewMapBuilder.MaxWidthPx);
        return Sor4.Core.Story.StoryGenerator.Compose(fitted, width, MapImage.StandardHeight, blend);
    }

    /// <summary>
    /// Range dans le dossier les niveaux qui n'y sont pas encore (niveaux d'avant 0.1.36, ou dossier changé) :
    /// recopie leur image depuis <paramref name="imageOf"/> et écrit niveau.json. Renvoie le nombre de niveaux rangés.
    /// </summary>
    public int Adopt(IEnumerable<CustomLevel> levels, Func<CustomLevel, string?> imageOf)
    {
        int n = 0;
        foreach (var lv in levels.Where(l => l.Map != null))
        {
            if (lv.FolderName != null && File.Exists(Path.Combine(Root, lv.FolderName, LevelFile))) continue;
            string? src = imageOf(lv);
            string? keepName = lv.FolderName;
            lv.FolderName = keepName != null && !Directory.Exists(Path.Combine(Root, keepName)) ? keepName : FreeFolderName(lv.Name);
            string dir = Path.Combine(Root, lv.FolderName);
            Directory.CreateDirectory(dir);
            if (src != null && File.Exists(src) && Path.GetFullPath(src) != Path.GetFullPath(Path.Combine(dir, ImageFile)))
                File.Copy(src, Path.Combine(dir, ImageFile), overwrite: true);
            AtomicWrite(Path.Combine(dir, LevelFile), JsonSerializer.SerializeToUtf8Bytes(lv, Json));
            n++;
        }
        return n;
    }
}
