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
public sealed record RecolorRule(double FromHue, double ToHue, double Tolerance = 25, double Saturation = 1, double Brightness = 1)
{
    /// <summary>Bornes de saturation de la zone (sépare par ex. la peau d'un vêtement orange de même teinte).</summary>
    public double MinS { get; init; } = CharacterLook.MinColorSaturation;
    public double MaxS { get; init; } = 1;
    /// <summary>
    /// Partie grise, noire ou blanche (cheveux noirs, pantalon gris, chemise blanche) : sans teinte, elle est repérée
    /// par sa luminosité (<see cref="MinV"/> à <see cref="MaxV"/>) parmi les pixels peu saturés.
    /// </summary>
    public bool Grey { get; init; }
    /// <summary>Couleurs (cases) de la partie cliquée, et les mêmes élargies de l'étendue choisie : seules ces couleurs changent.</summary>
    public IReadOnlySet<int>? RegionBins { get; init; }
    public IReadOnlySet<int>? Bins { get; init; }
    public double MinV { get; init; }
    public double MaxV { get; init; } = 1;
    /// <summary>
    /// Couleur moyenne de la zone et couleur choisie. Quand les deux sont connues, le recoloriage suit une courbe
    /// de tons : la couleur moyenne devient exactement la couleur choisie, le noir reste noir, le blanc reste blanc,
    /// et chaque ombre ou reflet garde sa place relative (aucun écrasement dans les clairs ni les foncés).
    /// </summary>
    public Hsv? Average { get; init; }
    public Hsv? Target { get; init; }
    /// <summary>Nom affiché de la partie (« Bleu, en bas »).</summary>
    public string? Name { get; init; }
    /// <summary>
    /// Partie nommée d'un personnage (raccourci « Jupe », « Bottes »…) : chaque image est découpée par la carte des parties
    /// et seuls les pixels de cette partie changent, même si la même couleur sert ailleurs. <see cref="Bins"/> sert alors
    /// seulement pour les palettes de couleurs (personnages rétro), qui n'ont pas de dessin à découper.
    /// </summary>
    public PartModel? Model { get; init; }
    public int Part { get; init; } = -1;
}

/// <summary>Une partie du personnage repérée par un clic : sa règle (sans couleur cible) et le nombre de pixels qu'elle couvre.</summary>
public sealed record Zone(RecolorRule Rule, int Pixels);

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
        var owner = PartOwners(src, rules);
        for (int i = 0; i < px.Length; i += 4)
        {
            if (px[i + 3] == 0) continue;
            RgbToHsv(px[i], px[i + 1], px[i + 2], out double h, out double s, out double v);
            if (v < 0.06) continue;                                            // noir et contours gardés
            foreach (var r in rules)
            {
                double w = owner != null && r.Model != null ? (owner[i / 4] == r.Part ? 1 : 0) : Weight(r, h, s, v);
                if (w <= 0) continue;
                double dh = ((h - r.FromHue) % 360 + 540) % 360 - 180;
                double nh = (r.ToHue + dh * 0.5 + 360) % 360;                    // garde un peu de la nuance d'origine (ombres plus froides, etc.)
                double ns, nv;
                if (r.Grey) { if (r.Average is not { } ga || r.Target is not { } gt) continue; nh = gt.H; ns = gt.S; nv = Tone(v, ga.V, gt.V); }
                else if (r.Average is { } a && r.Target is { } t) { ns = Tone(s, a.S, t.S); nv = Tone(v, a.V, t.V); }
                else { ns = Math.Clamp(s * r.Saturation, 0, 1); nv = Math.Clamp(v * r.Brightness, 0, 1); }
                HsvToRgb(nh, ns, nv, out byte nr, out byte ng, out byte nb);
                if (w >= 1) { px[i] = nr; px[i + 1] = ng; px[i + 2] = nb; }
                else
                {   // bord de zone : fondu progressif, pas de liseré
                    px[i] = (byte)Math.Round(px[i] + (nr - px[i]) * w);
                    px[i + 1] = (byte)Math.Round(px[i + 1] + (ng - px[i + 1]) * w);
                    px[i + 2] = (byte)Math.Round(px[i + 2] + (nb - px[i + 2]) * w);
                }
                break;
            }
        }
        return new RgbaImage(src.Width, src.Height, px, premultiplied: false);
    }

    /// <summary>Carte des parties de l'image si une règle porte sur une partie nommée (null pour une palette de couleurs).</summary>
    private static int[]? PartOwners(RgbaImage src, IEnumerable<RecolorRule> rules)
    {
        var model = rules.FirstOrDefault(r => r.Model != null)?.Model;
        return model == null || src.Height <= 16 ? null : model.Classify(src);
    }

    /// <summary>
    /// Parties nommées d'un personnage sur son aperçu (raccourcis) : nom, pixels, couleur moyenne, et les couleurs
    /// employées (pour les palettes rétro). Les parties absentes de l'aperçu sont gardées avec 0 pixel.
    /// </summary>
    public static IReadOnlyList<Zone> ModelParts(PartModel model, RgbaImage preview)
    {
        var src = preview.Premultiplied ? TextureCodec.Unpremultiply(preview) : preview;
        var owner = model.Classify(src); var p = src.Pixels;
        var result = new List<Zone>();
        for (int q = 0; q < model.Parts.Count; q++)
        {
            if (model.Parts[q].Key.StartsWith('_')) continue;
            double ss = 0, sv = 0, sx = 0, sy = 0, n = 0; var bins = new HashSet<int>();
            for (int k = 0; k < owner.Length; k++)
            {
                if (owner[k] != q) continue;
                int i = k * 4; RgbToHsv(p[i], p[i + 1], p[i + 2], out double h, out double s, out double v);
                if (v < 0.06 || p[i + 3] < 64) continue;
                double rad = h * Math.PI / 180; sx += Math.Cos(rad) * s; sy += Math.Sin(rad) * s; ss += s; sv += v; n++;
                bins.Add(Bin(h, s, v));
            }
            var avg = n == 0 ? new Hsv(0, 0, 0.5) : new Hsv((Math.Atan2(sy, sx) * 180 / Math.PI + 360) % 360, ss / n, sv / n);
            bool grey = avg.S < MinColorSaturation;
            var rule = new RecolorRule(avg.H, avg.H)
            {
                Model = model, Part = q, Grey = grey, Average = avg, Target = avg, Bins = bins, RegionBins = bins,
                Name = model.Parts[q].Name,
            };
            result.Add(new Zone(rule, (int)n));
        }
        return result;
    }

    /// <summary>En dessous : gris, blanc, noir (contours, yeux, métal) jamais changés.</summary>
    public const double MinColorSaturation = 0.12;
    private const double HueFeather = 8, SatFeather = 0.06;

    /// <summary>Appartenance d'un pixel à la zone d'une règle : 1 dedans, fondu sur les bords, 0 dehors.</summary>
    public static double Weight(RecolorRule r, double h, double s, double v)
    {
        if (r.Bins != null) return r.Bins.Contains(Bin(h, s, v)) ? 1 : 0;
        if (r.Grey)
        {
            double wg = s <= MinColorSaturation ? 1 : 1 - (s - MinColorSaturation) / SatFeather;
            double wv = v < r.MinV ? 1 - (r.MinV - v) / SatFeather : v > r.MaxV ? 1 - (v - r.MaxV) / SatFeather : 1;
            return Math.Clamp(Math.Min(wg, wv), 0, 1);
        }
        return Weight(r, h, s);
    }

    public static double Weight(RecolorRule r, double h, double s)
    {
        if (r.Grey) return 0;
        if (s < MinColorSaturation) return 0;
        double d = Math.Abs(((h - r.FromHue) % 360 + 540) % 360 - 180);
        double wh = d <= r.Tolerance ? 1 : 1 - (d - r.Tolerance) / HueFeather;
        double ws = s < r.MinS ? 1 - (r.MinS - s) / SatFeather : s > r.MaxS ? 1 - (s - r.MaxS) / SatFeather : 1;
        return Math.Clamp(Math.Min(wh, ws), 0, 1);
    }

    /// <summary>
    /// Courbe de tons : <paramref name="average"/> → <paramref name="target"/>, 0 → 0, 1 → 1, linéaire de part et d'autre.
    /// Les écarts entre ombres, tons moyens et reflets sont gardés dans le même ordre, sans saturer à 0 ou 1.
    /// </summary>
    public static double Tone(double x, double average, double target)
    {
        average = Math.Clamp(average, 0.02, 0.98); target = Math.Clamp(target, 0, 1);
        return Math.Clamp(x <= average ? x * target / average : target + (x - average) * (1 - target) / (1 - average), 0, 1);
    }

    /// <summary>
    /// Repère la partie du personnage sous le pixel (x, y) : la sélection s'étend aux pixels voisins tant que la couleur
    /// varie doucement (dégradé d'ombre) et s'arrête aux changements nets (contour, autre vêtement, peau).
    /// La partie est ensuite décrite par la liste des couleurs qu'elle contient : dans toutes les images de la tenue,
    /// seuls les pixels de ces couleurs (à une nuance près) changeront. Null si le pixel est transparent ou noir.
    /// </summary>
    public static Zone? ZoneAt(RgbaImage image, int x, int y)
    {
        var seg = new Segmentation(image);
        int seed = seg.SeedNear(x, y);
        return seed < 0 ? null : seg.Grow(seed).Zone;
    }

    private sealed record Grown(Zone Zone, HashSet<int> Comps, double MinY, double CenterY, double[] Rows);

    /// <summary>Découpage d'une image en aplats (pixels voisins de couleur presque identique) et leurs frontières.</summary>
    private sealed class Segmentation
    {
        public readonly RgbaImage Src; public readonly int W, H;
        public readonly int[] Label;
        public readonly List<(double Sx, double Sy, double S, double V, int N, double Y, bool Grey)> Comps = new();
        public readonly List<int> FirstPixel = new();
        public readonly Dictionary<int, List<(int Other, int Count)>> Adj = new();
        /// <summary>Longueur de frontière de chaque aplat avec ses voisins : tous, ou sans les tons presque noirs (contours épais).</summary>
        public readonly int[] BorderAll, BorderNoDark;
        public readonly int Opaque, Top, Bottom;

        public Segmentation(RgbaImage image)
        {
            Src = image.Premultiplied ? TextureCodec.Unpremultiply(image) : image;
            W = Src.Width; H = Src.Height;
            Label = new int[W * H]; Array.Fill(Label, -1);
            int top = H, bottom = -1;
            for (int k = 0; k < W * H; k++)
                if (Src.Pixels[k * 4 + 3] >= 64) { Opaque++; top = Math.Min(top, k / W); bottom = Math.Max(bottom, k / W); }
            Top = top; Bottom = bottom;
            var stack = new Stack<int>();
            for (int k0 = 0; k0 < W * H; k0++)
            {
                if (Label[k0] >= 0 || At(k0) is null) continue;
                int id = Comps.Count; double sx = 0, sy = 0, ss = 0, sv = 0, syy = 0; int n = 0;
                Label[k0] = id; stack.Push(k0); FirstPixel.Add(k0);
                bool g0 = At(k0)!.Value.S < MinColorSaturation;
                while (stack.Count > 0)
                {
                    int k = stack.Pop(); var c = At(k)!.Value;
                    sx += Math.Cos(c.H * Math.PI / 180) * c.S; sy += Math.Sin(c.H * Math.PI / 180) * c.S; ss += c.S; sv += c.V; syy += k / W; n++;
                    int kx = k % W, ky = k / W;
                    foreach (var (nx, ny) in new[] { (kx + 1, ky), (kx - 1, ky), (kx, ky + 1), (kx, ky - 1) })
                    {
                        if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                        int m = ny * W + nx;
                        if (Label[m] >= 0 || At(m) is not { } mc || !Step(c, mc)) continue;
                        Label[m] = id; stack.Push(m);
                    }
                }
                Comps.Add((sx, sy, ss / n, sv / n, n, syy, g0));
            }
            var touch = new Dictionary<(int, int), int>();
            BorderAll = new int[Comps.Count]; BorderNoDark = new int[Comps.Count];
            for (int k = 0; k < W * H; k++)
            {
                int a = Label[k]; if (a < 0) continue;
                int kx = k % W, ky = k / W;
                foreach (var (nx, ny) in new[] { (kx + 1, ky), (kx, ky + 1) })
                {
                    if (nx >= W || ny >= H) continue;
                    int b = Label[ny * W + nx];
                    if (b < 0 || b == a) continue;
                    var key = a < b ? (a, b) : (b, a);
                    touch[key] = touch.GetValueOrDefault(key) + 1;
                    BorderAll[a]++; BorderAll[b]++;
                    if (Comps[b].V >= 0.2) BorderNoDark[a]++;
                    if (Comps[a].V >= 0.2) BorderNoDark[b]++;
                }
            }
            foreach (var ((a, b), c) in touch)
            {
                (Adj.TryGetValue(a, out var la) ? la : Adj[a] = new()).Add((b, c));
                (Adj.TryGetValue(b, out var lb) ? lb : Adj[b] = new()).Add((a, c));
            }
        }

        public (double H, double S, double V)? At(int k)
        {
            var p = Src.Pixels; int i = k * 4; if (p[i + 3] < 64) return null;
            RgbToHsv(p[i], p[i + 1], p[i + 2], out var h, out var s, out var v);
            return v < 0.06 ? null : (h, s, v);
        }

        private static double HueGap(double a, double b) => Math.Abs(((a - b) % 360 + 540) % 360 - 180);

        private static bool Step((double H, double S, double V) a, (double H, double S, double V) b)
        {
            bool ga = a.S < MinColorSaturation, gb = b.S < MinColorSaturation;
            if (ga != gb) return false;
            if (ga) return Math.Abs(a.V - b.V) <= 0.12;
            double dark = 1 - Math.Min(1, Math.Max(a.S * a.V, b.S * b.V) / 0.3);    // tons très foncés : teinte peu fiable
            return HueGap(a.H, b.H) <= 7 + 30 * dark && Math.Abs(a.S - b.S) <= 0.12 + 0.3 * dark && Math.Abs(a.V - b.V) <= 0.12;
        }

        /// <summary>Clic de justesse sur un contour : pixel utilisable le plus proche (rayon 4), ou -1.</summary>
        public int SeedNear(int x, int y)
        {
            if (x < 0 || y < 0 || x >= W || y >= H) return -1;
            for (int r = 0; r <= 4; r++)
                for (int dy = -r; dy <= r; dy++)
                    for (int dx = -r; dx <= r; dx++)
                    {
                        int xx = x + dx, yy = y + dy;
                        if (xx >= 0 && yy >= 0 && xx < W && yy < H && Label[yy * W + xx] >= 0) return yy * W + xx;
                    }
            return -1;
        }

        private double Hue(int c) => (Math.Atan2(Comps[c].Sy, Comps[c].Sx) * 180 / Math.PI + 360) % 360;

        /// <summary>
        /// La partie : l'aplat de départ, puis les aplats voisins de la même famille (ombres et reflets d'une même pièce).
        /// Un voisin entre s'il est de teinte proche, d'un ton voisin de l'aplat qu'il touche, et surtout bordé par la partie
        /// (une autre pièce, elle, touche surtout autre chose).
        /// </summary>
        public Grown Grow(int seed)
        {
            int start = Label[seed];
            bool grey = Comps[start].Grey;
            // Partie claire : les tons presque noirs voisins (contours épais, vêtements noirs) comptent comme un contour.
            double darkCut = Comps[start].V >= 0.3 ? 0.2 : 0;
            var border = darkCut > 0 ? BorderNoDark : BorderAll;
            var inPart = new HashSet<int> { start };
            double baseHue = Hue(start), baseS = Comps[start].S;
            bool changed = true;
            for (int round = 0; changed && round < 40; round++)
            {
                changed = false;
                foreach (int c in inPart.ToList())
                    foreach (var (o, _) in Adj.GetValueOrDefault(c) ?? new())
                    {
                        if (inPart.Contains(o) || Comps[o].Grey != grey) continue;
                        if (Math.Abs(Comps[o].V - Comps[c].V) > 0.45) continue;                // rampe d'ombre : jusqu'à près d'un demi-ton d'écart (pixel art)
                        // Les ombres d'une rampe sont souvent plus saturées que le ton clair : plus de marge en saturation vers le foncé.
                        if (!grey && (HueGap(Hue(o), baseHue) > 22 || Math.Abs(Comps[o].S - baseS) > 0.4 + 0.4 * Math.Max(0, Comps[start].V - Comps[o].V))) continue;
                        if (grey && Math.Abs(Comps[o].V - Comps[start].V) > 0.4) continue;
                        int withPart = Adj[o].Where(t => inPart.Contains(t.Other) && Comps[t.Other].V >= darkCut).Sum(t => t.Count);
                        if (withPart == 0) continue;
                        if (withPart * 3 < border[o] && Comps[o].N > 6) continue;          // bordé surtout par autre chose : autre pièce
                        inPart.Add(o); changed = true;
                    }
            }
            var bins = new HashSet<int>(); int count = 0; double sumY = 0, sxh = 0, syh = 0; int minY = H;
            var rows = new double[20]; double span = Math.Max(1, Bottom - Top);
            for (int k = 0; k < W * H; k++)
            {
                if (Label[k] < 0 || !inPart.Contains(Label[k])) continue;
                var c = At(k)!.Value; count++; bins.Add(Bin(c.H, c.S, c.V)); sumY += k / W; minY = Math.Min(minY, k / W);
                rows[Math.Clamp((int)((k / W - Top) / span * 20), 0, 19)]++;
                sxh += Math.Cos(c.H * Math.PI / 180); syh += Math.Sin(c.H * Math.PI / 180);
            }
            double hue = grey ? 0 : (Math.Atan2(syh, sxh) * 180 / Math.PI + 360) % 360;      // teinte moyenne (moyenne circulaire)
            var rule = new RecolorRule(hue, hue, DefaultSpread) { Grey = grey, RegionBins = bins, Bins = Expand(bins, DefaultSpread) };
            var avg = AverageColor(Src, rule);
            string name = grey ? (avg.V < 0.3 ? "Noir" : avg.V > 0.8 ? "Blanc" : "Gris") : ColorName(avg);
            double cy = sumY / count;
            return new Grown(new Zone(rule with { Average = avg, Target = avg, Name = $"{name}, {Where(cy / H)}" }, count), inPart, minY, cy, rows);
        }
    }

    private static string Where(double cy) => cy < 0.3 ? "en haut" : cy < 0.55 ? "au milieu" : "en bas";

    // ---------- Couleurs d'une partie ----------
    // Une couleur est rangée dans une case : teinte par pas de 6°, saturation et luminosité par pas de 0,07.
    // Les gris (sans teinte) ont leur propre rangée de cases.
    private const int HueBins = 60, SvBins = 15, GreyRow = HueBins;
    /// <summary>Étendue par défaut d'une partie : nombre de nuances voisines ajoutées autour de ses couleurs.</summary>
    public const int DefaultSpread = 1;

    public static int Bin(double h, double s, double v)
    {
        int hb = s < MinColorSaturation ? GreyRow : (int)(((h % 360) + 360) % 360 / 6) % HueBins;
        return (hb * SvBins + Math.Min(SvBins - 1, (int)(s / 0.07))) * SvBins + Math.Min(SvBins - 1, (int)(v / 0.07));
    }

    /// <summary>Ajoute à un ensemble de cases leurs voisines jusqu'à <paramref name="spread"/> pas (teinte, saturation, luminosité).</summary>
    public static IReadOnlySet<int> Expand(IReadOnlySet<int> bins, int spread)
    {
        var all = new HashSet<int>();
        foreach (int b in bins)
        {
            int vb = b % SvBins, sb = b / SvBins % SvBins, hb = b / (SvBins * SvBins);
            int hs = Math.Max(0, spread - 1);                 // la teinte ne s'élargit qu'à partir de 2 : sinon une pièce voisine de teinte proche (cheveux roux / t-shirt orange) suivrait
            for (int dh = -hs; dh <= hs; dh++)
            {
                if (hb == GreyRow && dh != 0) continue;
                int h2 = hb == GreyRow ? GreyRow : ((hb + dh) % HueBins + HueBins) % HueBins;
                for (int ds = -spread; ds <= spread; ds++)
                    for (int dv = -2 * spread; dv <= 2 * spread; dv++)     // surtout en luminosité : ombres et reflets des autres poses
                    {
                        int s2 = sb + ds, v2 = vb + dv;
                        if (s2 < 0 || v2 < 0 || s2 >= SvBins || v2 >= SvBins) continue;
                        all.Add((h2 * SvBins + s2) * SvBins + v2);
                    }
            }
        }
        // Une partie colorée ne déborde pas sur les gris, et inversement.
        return all;
    }

    /// <summary>Change l'étendue d'une partie repérée par un clic (0 = ses couleurs exactes, 3 = très large).</summary>
    public static RecolorRule WithSpread(RecolorRule zone, int spread) =>
        zone.RegionBins == null ? zone with { Tolerance = 10 + spread * 10 } : zone with { Tolerance = spread, Bins = Expand(zone.RegionBins, spread) };

    /// <summary>Couleur moyenne des pixels d'une zone (pondérée par leur appartenance).</summary>
    public static Hsv AverageColor(RgbaImage image, RecolorRule rule)
    {
        var src = image.Premultiplied ? TextureCodec.Unpremultiply(image) : image;
        double ss = 0, sv = 0, n = 0;
        for (int i = 0; i < src.Pixels.Length; i += 4)
        {
            if (src.Pixels[i + 3] == 0) continue;
            RgbToHsv(src.Pixels[i], src.Pixels[i + 1], src.Pixels[i + 2], out double h, out double s, out double v);
            if (v < 0.06) continue;
            double w = Weight(rule, h, s, v);
            if (w <= 0) continue;
            ss += s * w; sv += v * w; n += w;
        }
        return n == 0 ? new Hsv(rule.FromHue, 0.75, 0.85) : new Hsv(rule.FromHue, ss / n, sv / n);
    }

    /// <summary>Aperçu « zone choisie » : la zone garde ses couleurs, le reste est pâli et grisé.</summary>
    public static RgbaImage Highlight(RgbaImage image, RecolorRule rule)
    {
        var src = image.Premultiplied ? TextureCodec.Unpremultiply(image) : image;
        var px = (byte[])src.Pixels.Clone();
        var owner = PartOwners(src, new[] { rule });
        for (int i = 0; i < px.Length; i += 4)
        {
            if (px[i + 3] == 0) continue;
            RgbToHsv(px[i], px[i + 1], px[i + 2], out double h, out double s, out double v);
            double w = owner != null ? (owner[i / 4] == rule.Part ? 1 : 0) : v < 0.06 ? 0 : Weight(rule, h, s, v);
            if (w >= 1) continue;
            byte g = (byte)((px[i] * 3 + px[i + 1] * 6 + px[i + 2]) / 10);
            byte faded = (byte)(g / 2 + 110);
            px[i] = (byte)(px[i] * w + faded * (1 - w)); px[i + 1] = (byte)(px[i + 1] * w + faded * (1 - w)); px[i + 2] = (byte)(px[i + 2] * w + faded * (1 - w));
            px[i + 3] = (byte)(px[i + 3] * (0.3 + 0.7 * w));       // le reste devient aussi transparent : une partie noire ou grise reste visible
        }
        return new RgbaImage(src.Width, src.Height, px, premultiplied: false);
    }

    /// <summary>Nom simple d'une couleur (« Bleu foncé »).</summary>
    public static string ColorName(Hsv c)
    {
        double h = c.H;
        string n = h < 12 || h >= 345 ? "Rouge" : h < 40 ? "Orange" : h < 68 ? "Jaune" : h < 160 ? "Vert" : h < 195 ? "Turquoise" : h < 255 ? "Bleu" : h < 290 ? "Violet" : "Rose";
        if (n == "Orange" && c.V < 0.6) n = "Marron";
        return c.V < 0.4 ? n + " foncé" : c.S < 0.35 && c.V > 0.7 ? n + " clair" : n;
    }

    /// <summary>Règle finale d'une zone : sa couleur moyenne devient <paramref name="chosen"/>.</summary>
    public static RecolorRule WithColor(RecolorRule zone, Hsv chosen) => zone with { ToHue = chosen.H, Target = chosen };

    /// <summary>Recolorie tous les PNG d'un dossier (sous-dossiers compris) vers un autre dossier.</summary>
    public static int RecolorFolder(string srcDir, string destDir, IReadOnlyList<RecolorRule> rules, IProgress<double>? progress = null)
    {
        var files = Directory.GetFiles(srcDir, "*.png", SearchOption.AllDirectories);
        int done = 0;
        // Les parties nommées découpent chaque image : travail réparti sur les cœurs du processeur.
        Parallel.ForEach(files, new ParallelOptions { MaxDegreeOfParallelism = Math.Max(1, Environment.ProcessorCount - 1) }, f =>
        {
            string dest = Path.Combine(destDir, Path.GetRelativePath(srcDir, f));
            Directory.CreateDirectory(Path.GetDirectoryName(dest)!);
            File.WriteAllBytes(dest, TextureCodec.EncodePng(Recolor(TextureCodec.DecodePng(File.ReadAllBytes(f)), rules)));
            int n = Interlocked.Increment(ref done); progress?.Report(n / (double)files.Length);
        });
        return done;
    }

    /// <summary>Teinte dominante (0-360) des pixels colorés d'une image, pour proposer la couleur à remplacer.</summary>
    /// <summary>
    /// Couleur moyenne (saturation, luminosité) des pixels que changerait une règle de teinte <paramref name="fromHue"/>.
    /// Sert à traduire la couleur choisie dans la palette en réglages relatifs : les ombres et reflets sont gardés.
    /// </summary>
    public static Hsv AverageColor(RgbaImage image, double fromHue, double tolerance) =>
        AverageColor(image, new RecolorRule(fromHue, fromHue, tolerance));

    /// <summary>Règle qui amène la zone de teinte <paramref name="fromHue"/> (couleur moyenne <paramref name="average"/>) vers la couleur choisie.</summary>
    public static RecolorRule RuleFor(double fromHue, Hsv average, Hsv chosen, double tolerance) =>
        new(fromHue, chosen.H, tolerance) { Average = average, Target = chosen };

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
