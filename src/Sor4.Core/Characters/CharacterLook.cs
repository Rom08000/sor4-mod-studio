using System.IO.Compression;
using Sor4.Core.Formats;
using Sor4.Core.Textures;

namespace Sor4.Core.Characters;

/// <summary>Une tenue d'un personnage jouable : dossier d'images du jeu (« animatedsprites/sor4/playables/sprsor4axel_b »).</summary>
public sealed record Outfit(string Folder, string Character, int Variant, int Images)
{
    /// <summary>
    /// Tenue « palette » des personnages rétro (SOR1-3) : une seule image 512×512 qui transforme les couleurs de la tenue d'origine.
    /// La recolorier change tout le personnage d'un coup.
    /// </summary>
    public bool IsPalette => Images == 1 && Variant > 0;

    /// <summary>« Axel (SOR4) – tenue 3 ». Variante 0 = tenue d'origine, 1 à 3 = couleurs _a, _b, _c.</summary>
    public string Label => $"{Character} – tenue {Variant + 1}{(Variant == 0 ? " (d'origine)" : "")}";
}

/// <summary>Règle de recoloriage : les pixels d'une teinte proche de <see cref="FromHue"/> prennent la teinte <see cref="ToHue"/>.</summary>
public sealed record RecolorRule(double FromHue, double ToHue, double Tolerance = 25, double Saturation = 1, double Brightness = 1);

/// <summary>
/// Assistant d'apparence : exporte en PNG les images d'une tenue, les recolorie, et prépare un mod d'images
/// installé par le circuit habituel des mods de textures (ajout en fin de textures*, retour exact à l'origine).
/// Les animations, les coups et les zones de frappe restent ceux du personnage : seules les images changent,
/// elles doivent donc garder leur taille.
/// </summary>
public static class CharacterLook
{
    private const string Root = "animatedsprites/";

    /// <summary>Tenues des personnages jouables présentes dans l'index des textures du jeu.</summary>
    public static IReadOnlyList<Outfit> ListOutfits(TextureIndex index)
    {
        var list = new List<Outfit>();
        foreach (var folder in index.SpriteFolders())
        {
            if (!folder.Contains("/playables/", StringComparison.Ordinal)) continue;
            string leaf = folder[(folder.LastIndexOf('/') + 1)..];          // sprsor4axel_b
            if (!leaf.StartsWith("spr", StringComparison.Ordinal)) continue;
            string body = leaf[3..];
            int variant = 0;
            if (body.Length > 2 && body[^2] == '_' && body[^1] is >= 'a' and <= 'c') { variant = body[^1] - 'a' + 1; body = body[..^2]; }
            if (body.EndsWith("_playable", StringComparison.Ordinal)) body = body[..^"_playable".Length];
            if (body.Contains("special") || body.Contains("ultra") || body.Contains('_')) continue;
            list.Add(new Outfit(folder, CharacterName(body), variant, index.NamesUnder(folder).Count));
        }
        return list.Where(o => o.Images > 0).OrderBy(o => o.Character, StringComparer.CurrentCulture).ThenBy(o => o.Variant).ToList();
    }

    /// <summary>« sor4axel » → « Axel (SOR4) » ; « sor4estel » → « Estel (SOR4) ».</summary>
    public static string CharacterName(string body)
    {
        if (body.Length > 4 && body.StartsWith("sor", StringComparison.Ordinal) && char.IsDigit(body[3]))
        {
            string n = body[4..];
            return char.ToUpperInvariant(n[0]) + n[1..] + $" (SOR{body[3]})";
        }
        return body;
    }

    /// <summary>Exporte toutes les images d'une tenue en PNG (sous-dossiers conservés). Renvoie le nombre d'images écrites.</summary>
    public static int Export(string dataDir, string outfitFolder, string destDir, IProgress<double>? progress = null)
    {
        string prefix = TextureMatcher.Normalize(outfitFolder, stripExtension: false) + "/";
        var jobs = new List<(string Name, string TexturesFile, long Offset, int Size)>();
        foreach (var tablePath in Directory.EnumerateFiles(dataDir).OrderBy(p => p, StringComparer.Ordinal))
        {
            string file = Path.GetFileName(tablePath);
            if (!TextureIndex.TableFileName.IsMatch(file)) continue;
            string textures = Path.Combine(dataDir, TextureIndex.TexturesFileFor(file.ToLowerInvariant()));
            // Dernière entrée d'un nom = celle que le jeu utilise.
            var last = new Dictionary<string, TextureEntry>();
            foreach (var e in TextureTable.Load(tablePath).Entries)
            {
                string n = TextureMatcher.Normalize(e.Name, stripExtension: false);
                if (n.StartsWith(prefix, StringComparison.Ordinal)) last[n] = e;
            }
            foreach (var (n, e) in last) jobs.Add((n, textures, e.Offset, e.Size));
        }
        if (jobs.Count == 0) throw new InvalidDataException($"Aucune image trouvée pour « {outfitFolder} ».");
        Directory.CreateDirectory(destDir);
        int done = 0;
        foreach (var group in jobs.GroupBy(j => j.TexturesFile))
        {
            using var fs = File.OpenRead(group.Key);
            foreach (var j in group.OrderBy(j => j.Offset))
            {
                var buf = new byte[j.Size];
                fs.Position = j.Offset;
                fs.ReadExactly(buf);
                string rel = j.Name[prefix.Length..];
                string dest = Path.Combine(new[] { destDir }.Concat(rel.Split('/')).ToArray()) + ".png";
                Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
                File.WriteAllBytes(dest, TextureCodec.GameTextureToPng(buf));
                done++; progress?.Report(done / (double)jobs.Count);
            }
        }
        return done;
    }

    /// <summary>Lit une image du jeu (non prémultipliée), ou null si absente. Sert à l'aperçu.</summary>
    public static RgbaImage? ReadImage(string dataDir, string name)
    {
        string n = TextureMatcher.Normalize(name, stripExtension: false);
        foreach (var tablePath in Directory.EnumerateFiles(dataDir).OrderByDescending(p => p, StringComparer.Ordinal))
        {
            string file = Path.GetFileName(tablePath);
            if (!TextureIndex.TableFileName.IsMatch(file)) continue;
            var e = TextureTable.Load(tablePath).Entries.LastOrDefault(x => TextureMatcher.Normalize(x.Name, stripExtension: false) == n);
            if (e.Name == null) continue;
            using var fs = File.OpenRead(Path.Combine(dataDir, TextureIndex.TexturesFileFor(file.ToLowerInvariant())));
            var buf = new byte[e.Size];
            fs.Position = e.Offset;
            fs.ReadExactly(buf);
            return TextureCodec.Unpremultiply(TextureCodec.GameTextureToImage(buf));
        }
        return null;
    }

    /// <summary>Image d'aperçu d'une tenue : la pose de repos (anim0000) si elle existe.</summary>
    public static string PreviewName(TextureIndex index, string outfitFolder)
    {
        var names = index.NamesUnder(outfitFolder).Where(n => n.Count(c => c == '/') == outfitFolder.Count(c => c == '/') + 1).OrderBy(n => n, StringComparer.Ordinal).ToList();
        return names.FirstOrDefault(n => n.EndsWith("anim0000", StringComparison.Ordinal)) ?? names.FirstOrDefault() ?? "";
    }

    // ---------- Recoloriage ----------

    public static RgbaImage Recolor(RgbaImage image, IReadOnlyList<RecolorRule> rules)
    {
        var src = image.Premultiplied ? TextureCodec.Unpremultiply(image) : image;
        var px = (byte[])src.Pixels.Clone();
        for (int i = 0; i < px.Length; i += 4)
        {
            if (px[i + 3] == 0) continue;
            RgbToHsv(px[i], px[i + 1], px[i + 2], out double h, out double s, out double v);
            if (s < 0.12 || v < 0.06) continue;                                // gris, noir, blanc : peau et contours gardés
            foreach (var r in rules)
            {
                double d = Math.Abs(((h - r.FromHue) % 360 + 540) % 360 - 180);
                if (d > r.Tolerance) continue;
                double nh = (r.ToHue + (h - r.FromHue) * 0.5 + 360) % 360;      // garde un peu de la nuance d'origine
                HsvToRgb(nh, Math.Clamp(s * r.Saturation, 0, 1), Math.Clamp(v * r.Brightness, 0, 1), out px[i], out px[i + 1], out px[i + 2]);
                break;
            }
        }
        return new RgbaImage(src.Width, src.Height, px, premultiplied: false);
    }

    /// <summary>Recolorie tous les PNG d'un dossier (sous-dossiers compris) vers un autre dossier.</summary>
    public static int RecolorFolder(string srcDir, string destDir, IReadOnlyList<RecolorRule> rules, IProgress<double>? progress = null)
    {
        var files = Directory.GetFiles(srcDir, "*.png", SearchOption.AllDirectories);
        int done = 0;
        foreach (var f in files)
        {
            string dest = Path.Combine(destDir, Path.GetRelativePath(srcDir, f));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.WriteAllBytes(dest, TextureCodec.EncodePng(Recolor(TextureCodec.DecodePng(File.ReadAllBytes(f)), rules)));
            done++; progress?.Report(done / (double)files.Length);
        }
        return done;
    }

    /// <summary>Teinte dominante (0-360) des pixels colorés d'une image, pour proposer la couleur à remplacer.</summary>
    /// <summary>
    /// Couleur moyenne (saturation, luminosité) des pixels que changerait une règle de teinte <paramref name="fromHue"/>.
    /// Sert à traduire la couleur choisie dans la palette en réglages relatifs : les ombres et reflets sont gardés.
    /// </summary>
    public static Hsv AverageColor(RgbaImage image, double fromHue, double tolerance)
    {
        var src = image.Premultiplied ? TextureCodec.Unpremultiply(image) : image;
        double ss = 0, sv = 0; int n = 0;
        for (int i = 0; i < src.Pixels.Length; i += 4)
        {
            if (src.Pixels[i + 3] == 0) continue;
            RgbToHsv(src.Pixels[i], src.Pixels[i + 1], src.Pixels[i + 2], out double h, out double s, out double v);
            if (s < 0.12 || v < 0.06) continue;
            if (Math.Abs(((h - fromHue) % 360 + 540) % 360 - 180) > tolerance) continue;
            ss += s; sv += v; n++;
        }
        return n == 0 ? new Hsv(fromHue, 0.75, 0.85) : new Hsv(fromHue, ss / n, sv / n);
    }

    /// <summary>Règle qui amène la zone de teinte <paramref name="fromHue"/> (couleur moyenne <paramref name="average"/>) vers la couleur choisie.</summary>
    public static RecolorRule RuleFor(double fromHue, Hsv average, Hsv chosen, double tolerance) =>
        new(fromHue, chosen.H, tolerance,
            Math.Clamp(chosen.S / Math.Max(average.S, 0.05), 0, 4),
            Math.Clamp(chosen.V / Math.Max(average.V, 0.05), 0.05, 4));

    public static IReadOnlyList<(double Hue, int Pixels)> DominantHues(RgbaImage image, int buckets = 12)
    {
        var src = image.Premultiplied ? TextureCodec.Unpremultiply(image) : image;
        var count = new int[buckets];
        for (int i = 0; i < src.Pixels.Length; i += 4)
        {
            if (src.Pixels[i + 3] < 128) continue;
            RgbToHsv(src.Pixels[i], src.Pixels[i + 1], src.Pixels[i + 2], out double h, out double s, out double v);
            if (s < 0.25 || v < 0.15) continue;
            count[(int)(h / 360 * buckets) % buckets]++;
        }
        return count.Select((c, k) => ((k + 0.5) * 360.0 / buckets, c)).Where(x => x.c > 0).OrderByDescending(x => x.c).ToList();
    }

    // ---------- Mod ----------

    /// <summary>
    /// Vérifie que chaque PNG correspond à une image de la tenue et garde sa taille ; renvoie les problèmes (vide = tout va bien).
    /// </summary>
    public static IReadOnlyList<string> Check(string pngDir, string referenceDir)
    {
        var problems = new List<string>();
        foreach (var f in Directory.GetFiles(pngDir, "*.png", SearchOption.AllDirectories))
        {
            string rel = Path.GetRelativePath(pngDir, f);
            string refPath = Path.Combine(referenceDir, rel);
            if (!File.Exists(refPath)) { problems.Add($"{rel} : ne correspond à aucune image de la tenue."); continue; }
            var a = PngSize(File.ReadAllBytes(f)); var b = PngSize(File.ReadAllBytes(refPath));
            if (a != b) problems.Add($"{rel} : {a.W}×{a.H} au lieu de {b.W}×{b.H}.");
        }
        return problems;
    }

    /// <summary>
    /// Crée une archive de mod d'images : chaque PNG porte le chemin complet de la texture qu'il remplace.
    /// Avec <paramref name="index"/>, seules les images qui existent dans cette tenue sont gardées (jamais dans une autre tenue).
    /// À installer avec la tenue comme dossier cible.
    /// </summary>
    public static int BuildModArchive(string pngDir, string outfitFolder, string zipPath, TextureIndex? index = null)
    {
        string prefix = TextureMatcher.Normalize(outfitFolder, stripExtension: false);
        if (File.Exists(zipPath)) File.Delete(zipPath);
        Directory.CreateDirectory(Path.GetDirectoryName(Path.GetFullPath(zipPath))!);
        int n = 0;
        using var zip = ZipFile.Open(zipPath, ZipArchiveMode.Create);
        foreach (var f in Directory.GetFiles(pngDir, "*.png", SearchOption.AllDirectories).OrderBy(x => x, StringComparer.Ordinal))
        {
            string rel = Path.GetRelativePath(pngDir, f).Replace('\\', '/');
            string entry = prefix + "/" + rel.ToLowerInvariant();
            if (index != null && !index.Contains(entry[..^4])) continue;
            zip.CreateEntryFromFile(f, entry, CompressionLevel.Optimal);
            n++;
        }
        return n;
    }

    private static (int W, int H) PngSize(byte[] png) =>
        png.Length >= 24 ? (System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(16)), System.Buffers.Binary.BinaryPrimitives.ReadInt32BigEndian(png.AsSpan(20))) : (0, 0);

    private static void RgbToHsv(byte r8, byte g8, byte b8, out double h, out double s, out double v)
    {
        double r = r8 / 255.0, g = g8 / 255.0, b = b8 / 255.0;
        double max = Math.Max(r, Math.Max(g, b)), min = Math.Min(r, Math.Min(g, b)), d = max - min;
        v = max; s = max == 0 ? 0 : d / max;
        if (d == 0) h = 0;
        else if (max == r) h = 60 * (((g - b) / d) % 6);
        else if (max == g) h = 60 * ((b - r) / d + 2);
        else h = 60 * ((r - g) / d + 4);
        if (h < 0) h += 360;
    }

    private static void HsvToRgb(double h, double s, double v, out byte r, out byte g, out byte b)
    {
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        (double r1, double g1, double b1) = (h % 360) switch
        {
            < 60 => (c, x, 0.0), < 120 => (x, c, 0.0), < 180 => (0.0, c, x),
            < 240 => (0.0, x, c), < 300 => (x, 0.0, c), _ => (c, 0.0, x),
        };
        r = (byte)Math.Round((r1 + m) * 255); g = (byte)Math.Round((g1 + m) * 255); b = (byte)Math.Round((b1 + m) * 255);
    }
}
