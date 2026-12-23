using System.Reflection;
using System.Text.Json;
using Sor4.Core.Textures;

namespace Sor4.Core.Characters;

/// <summary>
/// Une partie nommée d'un personnage (« Cheveux », « Jupe », « Gants »…) décrite par des couleurs repères relevées sur
/// sa tenue d'origine : chaque couleur repère porte aussi sa hauteur relative dans la silhouette (0 = haut, 1 = bas),
/// qui départage deux parties de couleurs presque identiques (cheveux et pantalon noirs, par exemple).
/// </summary>
public sealed record PartDef(string Key, string Name, IReadOnlyList<PartSeed> Seeds);

public readonly record struct PartSeed(byte R, byte G, byte B, double Y);

/// <summary>
/// Carte des parties d'un personnage. Chaque image est découpée en aplats (pixels voisins de couleur presque identique,
/// séparés par les contours) et chaque aplat est rattaché à la partie dont une couleur repère est la plus proche.
/// Les zones sont donc respectées image par image : une ombre de la peau reste de la peau même si sa couleur ressemble
/// à celle de la jupe, tant qu'elle est dans un aplat de peau.
/// </summary>
public sealed class PartModel
{
    public string Character { get; }
    public IReadOnlyList<PartDef> Parts { get; }

    public PartModel(string character, IReadOnlyList<PartDef> parts) { Character = character; Parts = parts; }

    /// <summary>Icône d'une catégorie de partie (clé du catalogue).</summary>
    public static string Icon(string key) => key switch
    {
        "cheveux" => "💇", "peau" => "✋", "haut" => "👕", "veste" => "🧥", "bas" => "👖", "ceinture" => "🎗️",
        "gants" => "🧤", "chaussures" => "👟", "chemise" => "👔", "bandeau" => "🎀", "pelage" => "🦘", "accessoires" => "💍", "arme" => "🗡️", _ => "🎨",
    };

    private static Dictionary<string, PartModel>? _catalog;

    /// <summary>Catalogue intégré : dossier de sprites (sans suffixe de tenue) → carte des parties.</summary>
    public static IReadOnlyDictionary<string, PartModel> Catalog => _catalog ??= LoadCatalog();

    /// <summary>Carte des parties d'une tenue (« animatedsprites/…/sprsor4blaze_b » → celle de Blaze SOR4), ou null.</summary>
    public static PartModel? For(string outfitFolder)
    {
        string leaf = outfitFolder[(outfitFolder.LastIndexOf('/') + 1)..];
        if (leaf.Length > 2 && leaf[^2] == '_' && leaf[^1] is >= 'a' and <= 'c') leaf = leaf[..^2];
        return Catalog.TryGetValue(leaf, out var m) ? m : null;
    }

    private static Dictionary<string, PartModel> LoadCatalog()
    {
        var result = new Dictionary<string, PartModel>(StringComparer.Ordinal);
        using var s = Assembly.GetExecutingAssembly().GetManifestResourceStream("Sor4.Core.Characters.parts.json");
        if (s == null) return result;
        using var doc = JsonDocument.Parse(s);
        foreach (var ch in doc.RootElement.EnumerateObject())
        {
            var parts = new List<PartDef>();
            string name = ch.Value.GetProperty("name").GetString() ?? ch.Name;
            foreach (var p in ch.Value.GetProperty("parts").EnumerateArray())
            {
                var seeds = new List<PartSeed>();
                foreach (var sd in p.GetProperty("seeds").EnumerateArray())
                {
                    string hex = sd[0].GetString()!;
                    var c = Convert.FromHexString(hex.TrimStart('#'));
                    seeds.Add(new PartSeed(c[0], c[1], c[2], sd[1].GetDouble()));
                }
                parts.Add(new PartDef(p.GetProperty("key").GetString()!, p.GetProperty("name").GetString()!, seeds));
            }
            result[ch.Name] = new PartModel(name, parts);
        }
        return result;
    }

    /// <summary>
    /// Carte des parties d'une autre tenue du même personnage (tenues 2, 3, 4 : mêmes dessins, autres couleurs).
    /// Les deux aperçus sont superposés pixel à pixel : chaque couleur de l'autre tenue est associée à la couleur
    /// d'origine qu'elle remplace. Chaque image de l'autre tenue est ensuite ramenée à ses couleurs d'origine avant
    /// d'être découpée, avec les repères relevés à la main : le découpage est donc le même que pour la tenue d'origine.
    /// </summary>
    public PartModel Derive(RgbaImage basePreview, RgbaImage variantPreview)
    {
        var b = basePreview.Premultiplied ? TextureCodec.Unpremultiply(basePreview) : basePreview;
        var v = variantPreview.Premultiplied ? TextureCodec.Unpremultiply(variantPreview) : variantPreview;
        if (b.Width != v.Width || b.Height != v.Height) return this;
        var votes = new Dictionary<int, Dictionary<int, int>>();
        for (int i = 0; i < v.Pixels.Length; i += 4)
        {
            if (v.Pixels[i + 3] < 200 || b.Pixels[i + 3] < 200) continue;
            int kv = Key(v.Pixels[i], v.Pixels[i + 1], v.Pixels[i + 2]);
            int kb = b.Pixels[i] << 16 | b.Pixels[i + 1] << 8 | b.Pixels[i + 2];
            if (!votes.TryGetValue(kv, out var d)) votes[kv] = d = new Dictionary<int, int>();
            d[kb] = d.GetValueOrDefault(kb) + 1;
        }
        if (votes.Count == 0) return this;
        var map = new System.Collections.Concurrent.ConcurrentDictionary<int, int>();
        foreach (var (kv, d) in votes) map[kv] = d.MaxBy(x => x.Value).Key;
        return new PartModel(Character, Parts) { _translate = map, _known = votes.Keys.ToArray() };
    }

    private System.Collections.Concurrent.ConcurrentDictionary<int, int>? _translate;
    private int[]? _known;
    private static int Key(byte r, byte g, byte b) => (r >> 2) << 12 | (g >> 2) << 6 | (b >> 2);

    /// <summary>Image d'une autre tenue ramenée aux couleurs de la tenue d'origine (couleur inconnue : la plus proche connue).</summary>
    private RgbaImage ToBaseColors(RgbaImage src)
    {
        var px = (byte[])src.Pixels.Clone();
        for (int i = 0; i < px.Length; i += 4)
        {
            if (px[i + 3] == 0) continue;
            int k = Key(px[i], px[i + 1], px[i + 2]);
            int c = _translate!.GetOrAdd(k, key =>
            {
                int r = key >> 12 & 63, g = key >> 6 & 63, bl = key & 63, best = 0, bd = int.MaxValue;
                foreach (int o in _known!)
                {
                    int dr = (o >> 12 & 63) - r, dg = (o >> 6 & 63) - g, db = (o & 63) - bl, dd = dr * dr + dg * dg + db * db;
                    if (dd < bd) { bd = dd; best = o; }
                }
                return _translate![best];
            });
            px[i] = (byte)(c >> 16); px[i + 1] = (byte)(c >> 8); px[i + 2] = (byte)c;
        }
        return new RgbaImage(src.Width, src.Height, px, premultiplied: false);
    }

    // ---------- Classement des pixels ----------

    /// <summary>Distance de couleur au-delà de laquelle un aplat n'appartient à aucune partie (reste inchangé).</summary>
    public const double MaxDistance = 32;
    private const double HeightWeight = 18;
    /// <summary>Deux parties à moins de cet écart de couleur l'une de l'autre pour un aplat : on départage par les voisins.</summary>
    private const double TieMargin = 6;

    /// <summary>Numéro de partie de chaque pixel (-1 : fond, contour noir, ou couleur sans partie).</summary>
    public int[] Classify(RgbaImage image)
    {
        var src = image.Premultiplied ? TextureCodec.Unpremultiply(image) : image;
        if (_translate != null) src = ToBaseColors(src);
        int W = src.Width, H = src.Height; var p = src.Pixels;
        var owner = new int[W * H]; Array.Fill(owner, -1);
        int top = H, bottom = -1;
        for (int k = 0; k < W * H; k++) if (p[k * 4 + 3] >= 64) { top = Math.Min(top, k / W); bottom = Math.Max(bottom, k / W); }
        if (bottom < 0) return owner;
        double span = Math.Max(1, bottom - top);
        var seeds = new List<(double L, double A, double B, double Y, int Part)>();
        for (int i = 0; i < Parts.Count; i++)
            foreach (var sd in Parts[i].Seeds) { var (l, a, b) = Lab(sd.R, sd.G, sd.B); seeds.Add((l, a, b, sd.Y, i)); }

        // Aplats : pixels voisins de couleur presque identique (même découpage que le clic).
        var label = new int[W * H]; Array.Fill(label, -1);
        var sums = new List<(double R, double G, double B, double Y, int N)>();
        var stack = new Stack<int>();
        bool Usable(int k) { int i = k * 4; return p[i + 3] >= 64 && Math.Max(p[i], Math.Max(p[i + 1], p[i + 2])) >= 16; }
        for (int k0 = 0; k0 < W * H; k0++)
        {
            if (label[k0] >= 0 || !Usable(k0)) continue;
            int id = sums.Count; double sr = 0, sg = 0, sb = 0, sy = 0; int n = 0;
            label[k0] = id; stack.Push(k0);
            while (stack.Count > 0)
            {
                int k = stack.Pop(); int i = k * 4;
                sr += p[i]; sg += p[i + 1]; sb += p[i + 2]; sy += k / W; n++;
                int kx = k % W, ky = k / W;
                for (int d = 0; d < 4; d++)
                {
                    int nx = kx + (d == 0 ? 1 : d == 1 ? -1 : 0), ny = ky + (d == 2 ? 1 : d == 3 ? -1 : 0);
                    if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int m = ny * W + nx;
                    if (label[m] >= 0 || !Usable(m) || !Near(p, i, m * 4)) continue;
                    // Pas de dérive le long d'un dégradé : le pixel doit rester proche de la couleur moyenne de l'aplat
                    // (sinon une peau et un pantalon sans trait entre eux finissent dans le même aplat).
                    double mr = p[m * 4] - sr / n, mg = p[m * 4 + 1] - sg / n, mb = p[m * 4 + 2] - sb / n;
                    if (mr * mr + mg * mg + mb * mb > 40 * 40) continue;
                    label[m] = id; stack.Push(m);
                }
            }
            sums.Add((sr / n, sg / n, sb / n, (sy / n - top) / span, n));
        }
        // Grands aplats (cheveux, pantalon et bottes noirs, veste et jupe du même rouge, qui se touchent sans trait) :
        // découpés en bandes horizontales, chacune décidée à part par sa couleur, sa hauteur et ses voisines.
        {
            var minY = new int[sums.Count]; var maxY = new int[sums.Count]; Array.Fill(minY, H); Array.Fill(maxY, -1);
            for (int k = 0; k < W * H; k++) { int c = label[k]; if (c < 0) continue; int ky = k / W; if (ky < minY[c]) minY[c] = ky; if (ky > maxY[c]) maxY[c] = ky; }
            int band = Math.Max(2, (int)(span * 0.04));
            var remap = new Dictionary<(int C, int B), int>();
            var acc = new Dictionary<int, (double R, double G, double B, double Y, int N)>();
            int before = sums.Count;
            for (int c = 0; c < before; c++)
            {
                if (maxY[c] - minY[c] < span * 0.12) continue;
                minY[c] = -minY[c] - 1;      // repère « à découper »
            }
            for (int k = 0; k < W * H; k++)
            {
                int c = label[k]; if (c < 0 || minY[c] >= 0) continue;
                int b0 = (k / W - (-minY[c] - 1)) / band;
                if (b0 > 0)
                {
                    if (!remap.TryGetValue((c, b0), out int id)) { id = sums.Count; sums.Add(default); remap[(c, b0)] = id; }
                    label[k] = id; c = id;
                }
                int i = k * 4; var a0 = acc.GetValueOrDefault(c);
                acc[c] = (a0.R + p[i], a0.G + p[i + 1], a0.B + p[i + 2], a0.Y + k / W, a0.N + 1);
            }
            foreach (var (c, a0) in acc) sums[c] = (a0.R / a0.N, a0.G / a0.N, a0.B / a0.N, (a0.Y / a0.N - top) / span, a0.N);
        }
        // 1) Couleur : chaque aplat reçoit les parties dont une couleur repère est proche. Une seule : c'est elle.
        //    Plusieurs presque à égalité (même noir sur cheveux et pantalon) : on regarde les aplats voisins.
        var part = new int[sums.Count]; Array.Fill(part, -1);
        var cands = new List<int>?[sums.Count];
        var dist = new double[sums.Count, Parts.Count];
        for (int c = 0; c < sums.Count; c++)
        {
            var (l, a, b) = Lab(sums[c].R, sums[c].G, sums[c].B);
            for (int q = 0; q < Parts.Count; q++) dist[c, q] = double.MaxValue;
            foreach (var sd in seeds)
            {
                // Dans les ombres, l'écart de teinte compte plus (pantalon violet sombre ≠ ombre de peau brune).
                double k = 1 + 1.5 * Math.Max(0, 35 - Math.Min(l, sd.L)) / 35;
                double de = Math.Sqrt((l - sd.L) * (l - sd.L) + k * k * ((a - sd.A) * (a - sd.A) + (b - sd.B) * (b - sd.B)));
                dist[c, sd.Part] = Math.Min(dist[c, sd.Part], de);
            }
            double best = double.MaxValue;
            for (int q = 0; q < Parts.Count; q++) best = Math.Min(best, dist[c, q]);
            if (best > MaxDistance) continue;
            var cs = new List<int>();
            // Tons très foncés (ombres, traits) : leur couleur dit peu de chose, ce sont les pièces voisines qui décident.
            double margin = l < 30 ? TieMargin * 1.7 : TieMargin;
            for (int q = 0; q < Parts.Count; q++)
                if (dist[c, q] <= best + margin && (!Parts[q].Key.StartsWith('_') || dist[c, q] == best)) cs.Add(q);
            if (cs.Count > 1 && Parts[cs.FirstOrDefault(q => dist[c, q] == best)].Key.StartsWith('_')) cs.RemoveAll(q => !Parts[q].Key.StartsWith('_'));
            if (cs.Count == 1) part[c] = cs[0]; else cands[c] = cs;
        }
        // Position le long du corps, quelle que soit la pose : distance depuis la tête en suivant la silhouette.
        // Debout, elle vaut à peu près la hauteur ; jambe levée (coup de pied), la botte reste au bout de la jambe,
        // loin de la tête, alors que sa hauteur la placerait au niveau de la jupe.
        var G = ChainPosition(p, W, H, top, span, label, part, sums);
        // 2) Voisinage : longueur de frontière partagée avec chaque aplat voisin.
        var border = new Dictionary<long, int>();
        for (int k = 0; k < W * H; k++)
        {
            int c = label[k]; if (c < 0) continue;
            int kx = k % W, ky = k / W;
            for (int dy = -2; dy <= 2; dy++)          // distance 2 : on franchit le trait de contour entre deux pièces
                for (int dx = -2; dx <= 2; dx++)
                {
                    int nx = kx + dx, ny = ky + dy;
                    if ((dx | dy) == 0 || nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int o = label[ny * W + nx]; if (o < 0 || o == c) continue;
                    long key = (long)c * sums.Count + o; border[key] = border.GetValueOrDefault(key) + 1;
                }
        }
        var nb = new List<(int O, int Len)>[sums.Count];
        foreach (var (key, len) in border) { int c = (int)(key / sums.Count), o = (int)(key % sums.Count); (nb[c] ??= new()).Add((o, len)); }
        // Vote local, par vagues, en partant des aplats décidés. Score d'une partie candidate : écart de couleur,
        // plus écart de hauteur avec ses couleurs repères, moins la part de la frontière déjà attribuée à cette partie.
        double[] seedY(int c, int q) => seeds.Where(sd => sd.Part == q).Select(sd => Math.Abs(G[c] - sd.Y)).DefaultIfEmpty(1).ToArray();
        for (int pass = 0; pass < 12; pass++)
        {
            var decided = new List<(int C, int P)>();
            for (int c = 0; c < sums.Count; c++)
            {
                if (cands[c] == null || part[c] >= 0 || nb[c] == null) continue;
                var vote = new double[Parts.Count]; double all = 0;
                foreach (var (o, len) in nb[c]) if (part[o] >= 0 && !Parts[part[o]].Key.StartsWith('_')) { all += len; vote[part[o]] += len; }
                if (all == 0 || !cands[c]!.Any(q => vote[q] > 0)) continue;
                int bi = -1; double bs = double.MaxValue;
                foreach (int q in cands[c]!)
                {
                    double sc = dist[c, q] + HeightWeight * 3 * seedY(c, q).Min() - 12 * vote[q] / all;
                    if (sc < bs) { bs = sc; bi = q; }
                }
                decided.Add((c, bi));
            }
            if (decided.Count == 0) break;
            foreach (var (c, q) in decided) part[c] = q;
        }
        // 3) Toujours indécis : îlots d'aplats indécis qui se touchent (une jupe rouge entière, une botte rouge entière).
        //    Chaque îlot va à la partie dont les couleurs repères sont à la hauteur la plus proche dans la silhouette :
        //    jupe et bottes de même rouge ne se touchent pas, l'une est au milieu, l'autre en bas.
        var island = new int[sums.Count]; Array.Fill(island, -1);
        var st = new Stack<int>();
        for (int c0 = 0; c0 < sums.Count; c0++)
        {
            if (cands[c0] == null || part[c0] >= 0 || island[c0] >= 0) continue;
            var members = new List<int>(); island[c0] = c0; st.Push(c0);
            while (st.Count > 0)
            {
                int c = st.Pop(); members.Add(c);
                if (nb[c] != null) foreach (var (o, _) in nb[c]) if (cands[o] != null && part[o] < 0 && island[o] < 0) { island[o] = c0; st.Push(o); }
            }
            double y = 0, n = 0; foreach (int c in members) { y += G[c] * sums[c].N; n += sums[c].N; }
            y /= n;
            // Frontière de l'îlot avec des aplats déjà décidés : une pièce qui touche la botte décidée est la botte.
            var touch = new double[Parts.Count]; double touchAll = 0;
            foreach (int c in members) if (nb[c] != null) foreach (var (o, len) in nb[c]) if (part[o] >= 0 && island[o] != c0) { touch[part[o]] += len; touchAll += len; }
            double bonus(int q) => touchAll > 0 ? 20 * touch[q] / touchAll : 0;
            foreach (int c in members)
            {
                double yc = sums[c].N >= 40 ? 0.5 * (G[c] + y) : y;      // grande pièce : sa propre hauteur compte aussi
                double best = double.MaxValue;
                foreach (var sd in seeds)
                {
                    if (!cands[c]!.Contains(sd.Part)) continue;
                    double d = dist[c, sd.Part] + HeightWeight * 3 * Math.Abs(yc - sd.Y) - bonus(sd.Part);
                    if (d < best) { best = d; part[c] = sd.Part; }
                }
            }
        }
        // Petits aplats (pixels de bord, reflets isolés) : la partie majoritaire autour d'eux.
        var votes = new Dictionary<int, Dictionary<int, int>>();
        for (int k = 0; k < W * H; k++)
        {
            int c = label[k]; if (c < 0 || sums[c].N > 3) continue;
            int kx = k % W, ky = k / W;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = kx + dx, ny = ky + dy;
                    if (nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int o = label[ny * W + nx]; if (o < 0 || o == c || sums[o].N <= 3 || part[o] < 0) continue;
                    if (!votes.TryGetValue(c, out var v)) votes[c] = v = new();
                    v[part[o]] = v.GetValueOrDefault(part[o]) + 1;
                }
        }
        foreach (var (c, v) in votes) part[c] = v.MaxBy(x => x.Value).Key;
        for (int c = 0; c < part.Length; c++) if (part[c] >= 0 && Parts[part[c]].Key.StartsWith('_')) part[c] = -1;   // couleurs à ignorer (contours, yeux…)
        for (int k = 0; k < W * H; k++) if (label[k] >= 0) owner[k] = part[label[k]];
        // Pixels de bord semi-transparents : ceux de leur voisin.
        for (int k = 0; k < W * H; k++)
        {
            if (owner[k] >= 0 || label[k] >= 0 || p[k * 4 + 3] == 0) continue;
            int kx = k % W, ky = k / W;
            if (kx + 1 < W && label[k + 1] >= 0) owner[k] = owner[k + 1];
            else if (kx > 0 && label[k - 1] >= 0) owner[k] = owner[k - 1];
            else if (ky + 1 < H && label[k + W] >= 0) owner[k] = owner[k + W];
            else if (ky > 0 && label[k - W] >= 0) owner[k] = owner[k - W];
        }
        // Effets (flammes, étincelles, poussière) rangés avec le personnage : une image où moins de 3 parties
        // couvrent chacune au moins 2 % de la silhouette n'est pas le personnage, elle n'est pas découpée.
        var count = new int[Parts.Count]; int opaque = 0;
        for (int k = 0; k < W * H; k++) { if (p[k * 4 + 3] >= 64) opaque++; if (owner[k] >= 0) count[owner[k]]++; }
        if (count.Count(n => n >= 0.02 * opaque) < 3) Array.Fill(owner, -1);
        return owner;
    }

    /// <summary>
    /// Pour chaque aplat : distance moyenne à la tête en restant dans la silhouette, ramenée à l'échelle 0 (haut) – 1 (pieds).
    /// Départ : les aplats déjà attribués aux parties du haut (cheveux, bandeau…), sinon le haut de la silhouette.
    /// </summary>
    private double[] ChainPosition(byte[] p, int W, int H, int top, double span, int[] label, int[] part,
                                   List<(double R, double G, double B, double Y, int N)> sums)
    {
        var headParts = new HashSet<int>();
        double headY = 0; int hn = 0;
        for (int q = 0; q < Parts.Count; q++)
        {
            if (Parts[q].Key.StartsWith('_') || Parts[q].Seeds.Count == 0) continue;
            double my = Parts[q].Seeds.Average(sd => sd.Y);
            if (my < 0.2) { headParts.Add(q); headY += my; hn++; }
        }
        headY = hn > 0 ? headY / hn : 0.05;
        var dist = new int[W * H]; Array.Fill(dist, -1);
        var queue = new Queue<int>();
        if (headParts.Count > 0)
            for (int k = 0; k < W * H; k++) { int c = label[k]; if (c >= 0 && part[c] >= 0 && headParts.Contains(part[c]) && sums[c].Y < headY + 0.2) { dist[k] = 0; queue.Enqueue(k); } }
        if (queue.Count > 0)
        {   // Seulement le sommet de la tête : des cheveux longs descendent jusqu'aux épaules.
            int minRow = queue.Min(k => k / W), cut = minRow + Math.Max(2, (int)(span * 0.08));
            var keep = queue.Where(k => k / W <= cut).ToList();
            foreach (int k in queue) if (k / W > cut) dist[k] = -1;
            queue = new Queue<int>(keep);
        }
        if (queue.Count < 20)
        {
            queue.Clear(); Array.Fill(dist, -1);
            int limit = top + Math.Max(1, (int)(span * 0.04));
            for (int k = 0; k < W * H; k++) if (k / W <= limit && p[k * 4 + 3] >= 64) { dist[k] = 0; queue.Enqueue(k); }
        }
        int far = 0;
        while (queue.Count > 0)
        {
            int k = queue.Dequeue(); int kx = k % W, ky = k / W;
            for (int dy = -1; dy <= 1; dy++)
                for (int dx = -1; dx <= 1; dx++)
                {
                    int nx = kx + dx, ny = ky + dy;
                    if ((dx | dy) == 0 || nx < 0 || ny < 0 || nx >= W || ny >= H) continue;
                    int m = ny * W + nx;
                    if (dist[m] >= 0 || p[m * 4 + 3] < 64) continue;
                    dist[m] = dist[k] + 1; if (dist[m] > far) far = dist[m]; queue.Enqueue(m);
                }
        }
        // Échelle : la distance tête-pieds de cette image (98e centile, pour ignorer une pointe de cheveux ou d'arme).
        var all = new List<int>(); for (int k = 0; k < W * H; k++) if (dist[k] > 0) all.Add(dist[k]);
        double scale = all.Count > 0 ? Math.Max(1, all.OrderBy(d => d).ElementAt((int)(all.Count * 0.98))) : 1;
        var acc = new double[sums.Count]; var cnt = new int[sums.Count];
        for (int k = 0; k < W * H; k++)
        {
            int c = label[k]; if (c < 0 || dist[k] < 0) continue;
            acc[c] += headY + Math.Min(1, dist[k] / scale) * (0.97 - headY); cnt[c]++;
        }
        var g = new double[sums.Count];
        for (int c = 0; c < sums.Count; c++) g[c] = cnt[c] > 0 ? acc[c] / cnt[c] : sums[c].Y;
        return g;
    }

    /// <summary>Deux pixels voisins du même aplat : écart de couleur faible (les contours et changements de pièce coupent).</summary>
    private static bool Near(byte[] p, int i, int j)
    {
        int dr = p[i] - p[j], dg = p[i + 1] - p[j + 1], db = p[i + 2] - p[j + 2];
        return dr * dr + dg * dg + db * db <= 22 * 22;
    }

    /// <summary>sRGB → CIE Lab (D65).</summary>
    public static (double L, double A, double B) Lab(double r, double g, double b)
    {
        static double Lin(double c) { c /= 255; return c <= 0.04045 ? c / 12.92 : Math.Pow((c + 0.055) / 1.055, 2.4); }
        double R = Lin(r), G = Lin(g), B = Lin(b);
        double x = (0.4124 * R + 0.3576 * G + 0.1805 * B) / 0.95047, y = 0.2126 * R + 0.7152 * G + 0.0722 * B, z = (0.0193 * R + 0.1192 * G + 0.9505 * B) / 1.08883;
        static double F(double t) => t > 0.008856 ? Math.Cbrt(t) : 7.787 * t + 16.0 / 116;
        double fx = F(x), fy = F(y), fz = F(z);
        return (116 * fy - 16, 500 * (fx - fy), 200 * (fy - fz));
    }
}
