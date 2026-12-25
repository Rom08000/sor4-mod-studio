using Sor4.Core.Formats;
using Sor4.Core.Textures;

namespace Sor4.Core.Levels;

/// <summary>Un morceau de décor du jeu : une portion d'un niveau où le sol est plat, prête à être mise bout à bout.</summary>
public sealed record DecorPiece(string Decor, string Label, int X0, int X1, int FloorTop, int Depth)
{
    /// <summary>Identifiant stable (décor et portion).</summary>
    public string Id => $"{Decor}@{X0}";
    public int Width => X1 - X0;
}

/// <summary>
/// « Assembler des décors du jeu » (0.2.3) : le logiciel lit les décors du jeu installé (fichiers du joueur, en lecture
/// seule), repère les portions où le sol est plat, les redessine à plat (arrière-plans compris, avec leur effet de
/// profondeur) et les met bout à bout en une nouvelle carte. Rien du jeu n'est distribué avec le logiciel.
/// </summary>
public static class GameDecors
{
    /// <summary>Distance de la caméra au plan du sol (en pixels du jeu) : règle l'effet de profondeur des arrière-plans.</summary>
    public const double CameraDistance = 6000;
    /// <summary>Largeur d'un morceau (pixels du jeu) et largeur minimale d'une portion de sol plat.</summary>
    public const int PieceWidth = 3600, MinPieceWidth = 2400;
    /// <summary>Hauteur visée de la bande du sol sur la carte (comme les cartes IA : du pixel 30 au pixel 420).</summary>
    public const int TargetFloorBottom = 30, TargetFloorTop = 420;
    public const int MaxPieces = 8, Blend = 220;

    private static readonly (string Stage, string Name)[] Stages =
    {
        ("stage_1/", "Rues de la ville"), ("stage_2/", "Commissariat"), ("stage_3/", "Cargo"), ("stage_4/", "Vieux port"),
        ("stage_5/", "Souterrains"), ("stage_6/", "Quartier chinois"), ("stage_7/", "Métro aérien"), ("stage_8/", "Galerie d'art"),
        ("stage_9/", "Tour Y"), ("stage_10/", "Vers le concert"), ("stage_11/", "Avion"), ("stage_12/", "Île Y"),
    };

    private sealed record Sprite(string Texture, double X, double Y, double Z, double Sx, double Sy, double Alpha);

    // ---------- Morceaux ----------

    /// <summary>Morceaux de sol plat de tous les décors de l'Histoire du jeu, dans l'ordre des niveaux.</summary>
    public static List<DecorPiece> Pieces(Bigfile bf)
    {
        var list = new List<DecorPiece>();
        foreach (var e in bf.OfType("DecorData").Where(e => e.Name.StartsWith("decors/main_campaign/stage_", StringComparison.Ordinal))
                     .OrderBy(e => StageNumber(e.Name)).ThenBy(e => e.Name, StringComparer.Ordinal))
        {
            ProtoMessage m;
            try { m = ProtoMessage.Parse(e.Payload); } catch { continue; }
            list.AddRange(PiecesOf(e.Name, m));
        }
        return list;
    }

    private static int StageNumber(string name)
    {
        int i = name.IndexOf("stage_", StringComparison.Ordinal) + 6, j = i;
        while (j < name.Length && char.IsDigit(name[j])) j++;
        return int.TryParse(name.AsSpan(i, j - i), out int n) ? n : 99;
    }

    private static string LabelOf(string decor, int index)
    {
        string stage = Stages.FirstOrDefault(s => decor.Contains("/" + s.Stage, StringComparison.Ordinal)).Name ?? "Décor du jeu";
        int n = StageNumber(decor);
        string lvl = decor.Contains("/lvl_", StringComparison.Ordinal) ? decor[(decor.IndexOf("/lvl_", StringComparison.Ordinal) + 5)..].Split('/')[0] : "1";
        return $"{stage} ({n}-{lvl}) · morceau {index + 1}";
    }

    /// <summary>Portions plates d'un décor, d'après la zone où l'on marche (calque « walkable »).</summary>
    public static IEnumerable<(double X, bool Ok, double Top, double Bottom)> Profile(ProtoMessage m, int step = 200)
    {
        var polys = WalkPolygons(m);
        if (polys.Count == 0) yield break;
        double minX = polys.SelectMany(p => p).Min(p => p.X), maxX = polys.SelectMany(p => p).Max(p => p.X);
        for (double x = minX + step; x <= maxX; x += step) { var s = Span(polys, x); yield return (x, s.Ok, s.Top, s.Bottom); }
    }

    internal static IEnumerable<DecorPiece> PiecesOf(string decor, ProtoMessage m)
    {
        var polys = WalkPolygons(m);
        if (polys.Count == 0) yield break;
        double minX = polys.SelectMany(p => p).Min(p => p.X), maxX = polys.SelectMany(p => p).Max(p => p.X);
        const int step = 40;
        bool inRun = false; double runStart = 0, t0 = 0, bLow = 0, bHigh = 0; int index = 0;
        var cuts = new List<(int A, int B, double Top, double Bottom)>();
        void Close(double end)
        {
            if (inRun && end - runStart >= MinPieceWidth) cuts.Add(((int)runStart, (int)end, t0, bHigh));
            inRun = false;
        }
        for (double x = minX + step; x <= maxX; x += step)
        {
            var (ok, top, bottom) = Span(polys, x);
            bool usable = ok && top - bottom is >= 250 and <= 900;
            // Plat : le haut du sol (pied du mur) ne bouge pas ; le bord avant peut varier un peu (on garde le plus étroit).
            if (usable && inRun && Math.Abs(top - t0) <= 20 && Math.Max(bHigh, bottom) - Math.Min(bLow, bottom) <= 120 && t0 - Math.Max(bHigh, bottom) >= 250)
            {
                bLow = Math.Min(bLow, bottom); bHigh = Math.Max(bHigh, bottom);
                continue;
            }
            Close(x - step);
            if (usable) { inRun = true; runStart = x; t0 = top; bLow = bHigh = bottom; }
        }
        Close(maxX);
        foreach (var (a, b, top, bottom) in cuts)
        {
            int n = Math.Max(1, (b - a) / PieceWidth);
            int w = (b - a) / n;
            for (int i = 0; i < n && index < 6; i++)
                yield return new DecorPiece(decor, LabelOf(decor, index++), a + i * w, a + (i + 1) * w, (int)Math.Round(top), (int)Math.Round(top - bottom));
        }
    }

    private static List<List<(double X, double Y)>> WalkPolygons(ProtoMessage m)
    {
        var res = new List<List<(double, double)>>();
        foreach (var layer in m.GetAll(8).Select(f => f.AsMessage()).OfType<ProtoMessage>())
        {
            foreach (var it in layer.GetAll(5).Select(f => f.AsMessage()).OfType<ProtoMessage>())
            {
                if (!string.Equals(it.Get(1)?.String, "Walkable", StringComparison.OrdinalIgnoreCase)) continue;
                var poly = it.GetMessage(14)?.GetMessage(2);
                if (poly == null) continue;
                var pts = poly.GetAll(1).Select(f => f.AsMessage()).OfType<ProtoMessage>()
                    .Select(p => (X: Fixed(p.GetMessage(1)?.Get(1)), Y: Fixed(p.GetMessage(2)?.Get(1)))).ToList();
                if (pts.Count >= 3) res.Add(pts);
            }
        }
        return res;
    }

    /// <summary>Coordonnées de la zone de marche : virgule fixe 16.16 en unités du jeu (1 unité = 100 pixels).</summary>
    private static double Fixed(ProtoField? f) => f == null ? 0 : (long)f.Varint / 65536.0 * 100;

    /// <summary>Haut et bas de la zone de marche à l'abscisse x (pixels du jeu, y vers le haut).</summary>
    private static (bool Ok, double Top, double Bottom) Span(List<List<(double X, double Y)>> polys, double x)
    {
        double top = double.MinValue, bottom = double.MaxValue;
        foreach (var p in polys)
            for (int i = 0; i < p.Count; i++)
            {
                var (ax, ay) = p[i]; var (bx, by) = p[(i + 1) % p.Count];
                if ((ax <= x && x < bx) || (bx <= x && x < ax))
                {
                    double y = ay + (by - ay) * (x - ax) / (bx - ax);
                    top = Math.Max(top, y); bottom = Math.Min(bottom, y);
                }
            }
        return (top > bottom, top, bottom);
    }

    // ---------- Dessin ----------

    /// <summary>Sprites fixes du décor (calque « DCR »), dans l'ordre de dessin : du fond vers l'avant.</summary>
    private static List<Sprite> Sprites(ProtoMessage m)
    {
        var list = new List<Sprite>();
        foreach (var layer in m.GetAll(8).Select(f => f.AsMessage()).OfType<ProtoMessage>())
            if (layer.Get(2)?.Varint != 0) Walk(layer, 1, list);   // tous les calques visibles (noms variables : DCR, decor_def…)
        // Tri stable sur la profondeur : l'ordre du fichier départage.
        return list.Select((s, i) => (s, i)).OrderBy(t => t.s.Z).ThenBy(t => t.i).Select(t => t.s).ToList();
    }

    private static void Walk(ProtoMessage group, double alpha, List<Sprite> list)
    {
        foreach (var it in group.GetAll(5).Select(f => f.AsMessage()).OfType<ProtoMessage>())
        {
            if (it.Get(2)?.Varint == 0) continue;   // masqué
            double a = alpha * ((it.GetMessage(4)?.Get(4)?.Varint ?? 255) / 255.0);
            var s = it.GetMessage(11);
            if (s != null)
            {
                string? tex = s.GetMessage(1)?.Get(1)?.String;
                // Seulement les dessins fixes du décor ; ni lumières/ombres ajoutées (champ 5), ni premier plan (z > 1).
                if (tex != null && tex.StartsWith("decors/", StringComparison.Ordinal) && s.Get(5)?.Varint != 1)
                {
                    var p = s.GetMessage(2); var sc = s.GetMessage(3);
                    double z = (long)(p?.Get(3)?.Varint ?? 0);
                    if (z <= 1)
                        list.Add(new Sprite(tex, (long)(p?.Get(1)?.Varint ?? 0), (long)(p?.Get(2)?.Varint ?? 0), z,
                            Scale(sc?.Get(1)), Scale(sc?.Get(2)), a));
                }
            }
            Walk(it, a, list);
        }
    }

    private static double Scale(ProtoField? f) => f == null ? 1 : f.Wire == WireType.Fixed32 ? f.Float : 1;

    /// <summary>
    /// Redessine un morceau à plat, à la hauteur des cartes (1 400 pixels) et avec la bande du sol à sa place
    /// (du pixel 30 au pixel 420 en partant du bas). <paramref name="scale"/> &lt; 1 donne une vignette.
    /// Les arrière-plans gardent leur profondeur : vus d'en face, ils sont réduits en hauteur et rapprochés du centre de la caméra.
    /// </summary>
    public static RgbaImage Render(Bigfile bf, GameTextures textures, DecorPiece piece, double scale = 1) => Render(bf, textures, piece, scale, out _);

    /// <summary>Part de l'image vraiment couverte par le décor (0 à 1) en dessous de laquelle un morceau n'est pas proposé :
    /// certains décors du jeu sont faits d'éléments animés ou d'effets que le logiciel ne redessine pas et resteraient troués.</summary>
    public const double MinCoverage = 0.80;

    public static RgbaImage Render(Bigfile bf, GameTextures textures, DecorPiece piece, double scale, out double coverage)
    {
        var m = ProtoMessage.Parse(bf.Find("DecorData", piece.Decor)?.Payload ?? throw new InvalidDataException("Décor absent du jeu : " + piece.Decor));
        double k0 = (double)(TargetFloorTop - TargetFloorBottom) / Math.Max(100, piece.Depth) * scale;   // pixels du jeu -> pixels de la carte
        int W = Math.Max(1, (int)Math.Round(piece.Width * k0)), H = Math.Max(1, (int)Math.Round(MapImage.StandardHeight * scale));
        var canvas = new float[W * H * 4];
        double floorTopY = H - TargetFloorTop * scale;            // ligne du haut du sol dans l'image
        double camY = piece.FloorTop + 300;                        // centre de la caméra au-dessus du sol (pixels du jeu)
        foreach (var s in Sprites(m))
        {
            double depth = s.Z < 0 ? CameraDistance / (CameraDistance - s.Z) : 1;
            double y = camY + (s.Y - camY) * depth;
            var size = textures.SpriteSize(bf, s.Texture);
            if (size.W <= 0) continue;
            double w = size.W * Math.Abs(s.Sx) * k0, h = size.H * Math.Abs(s.Sy) * depth * k0;
            double cx = (s.X - piece.X0) * k0, cy = floorTopY - (y - piece.FloorTop) * k0;
            if (cx + w / 2 < 0 || cx - w / 2 > W || cy + h / 2 < 0 || cy - h / 2 > H || w < 0.5 || h < 0.5) continue;
            var full = textures.Sprite(bf, s.Texture);
            if (full == null) continue;
            Draw(canvas, W, H, full, cx - w / 2, cy - h / 2, w, h, s.Sx < 0, s.Sy < 0, s.Alpha);
        }
        textures.ClearCache();
        // Fond opaque : ce qui n'est couvert par rien prend une teinte sombre.
        var px = new byte[W * H * 4];
        int covered = 0;
        for (int i = 0; i < W * H; i++)
        {
            float a = canvas[i * 4 + 3], bg = 1 - a;
            if (a > 0.85f) covered++;
            px[i * 4] = (byte)Math.Clamp(canvas[i * 4] * 255 + 18 * bg, 0, 255);
            px[i * 4 + 1] = (byte)Math.Clamp(canvas[i * 4 + 1] * 255 + 18 * bg, 0, 255);
            px[i * 4 + 2] = (byte)Math.Clamp(canvas[i * 4 + 2] * 255 + 24 * bg, 0, 255);
            px[i * 4 + 3] = 255;
        }
        coverage = (double)covered / (W * H);
        return new RgbaImage(W, H, px, premultiplied: false);
    }

    /// <summary>Dessin d'une image (alpha prémultiplié) dans le rectangle donné, échantillonnage bilinéaire.</summary>
    private static void Draw(float[] dst, int W, int H, RgbaImage src, double x, double y, double w, double h, bool flipX, bool flipY, double alpha)
    {
        int x0 = Math.Max(0, (int)Math.Floor(x)), x1 = Math.Min(W, (int)Math.Ceiling(x + w));
        int y0 = Math.Max(0, (int)Math.Floor(y)), y1 = Math.Min(H, (int)Math.Ceiling(y + h));
        var p = src.Pixels; int sw = src.Width, sh = src.Height;
        bool pre = src.Premultiplied;
        for (int j = y0; j < y1; j++)
        {
            double v = (j + 0.5 - y) / h * sh - 0.5; if (flipY) v = sh - 1 - v;
            int vy = (int)Math.Floor(v); double fy = v - vy;
            for (int i = x0; i < x1; i++)
            {
                double u = (i + 0.5 - x) / w * sw - 0.5; if (flipX) u = sw - 1 - u;
                int ux = (int)Math.Floor(u); double fx = u - ux;
                double r = 0, g = 0, b = 0, a = 0;
                for (int q = 0; q < 4; q++)
                {
                    int sx = ux + (q & 1), sy = vy + (q >> 1);
                    if (sx < 0 || sy < 0 || sx >= sw || sy >= sh) continue;
                    double wt = ((q & 1) == 1 ? fx : 1 - fx) * ((q >> 1) == 1 ? fy : 1 - fy);
                    int o = (sy * sw + sx) * 4; double sa = p[o + 3] / 255.0, m = pre ? 1 : sa;
                    r += p[o] / 255.0 * m * wt; g += p[o + 1] / 255.0 * m * wt; b += p[o + 2] / 255.0 * m * wt; a += sa * wt;
                }
                if (a <= 0.002) continue;
                r *= alpha; g *= alpha; b *= alpha; a *= alpha;
                int d = (j * W + i) * 4; double inv = 1 - a;
                dst[d] = (float)(r + dst[d] * inv); dst[d + 1] = (float)(g + dst[d + 1] * inv);
                dst[d + 2] = (float)(b + dst[d + 2] * inv); dst[d + 3] = (float)(a + dst[d + 3] * inv);
            }
        }
    }

    /// <summary>Met les morceaux bout à bout, avec un fondu de <see cref="Blend"/> pixels entre deux morceaux.</summary>
    public static RgbaImage Assemble(IReadOnlyList<RgbaImage> parts, int blend = Blend)
    {
        if (parts.Count == 0) throw new ArgumentException("Aucun morceau à assembler.");
        int H = parts[0].Height;
        if (parts.Any(p => p.Height != H)) throw new ArgumentException("Morceaux de hauteurs différentes.");
        int W = parts.Sum(p => p.Width) - blend * (parts.Count - 1);
        var px = new byte[W * H * 4];
        int at = 0;
        for (int n = 0; n < parts.Count; n++)
        {
            var p = parts[n];
            int ov = n == 0 ? 0 : Math.Min(blend, Math.Min(p.Width, parts[n - 1].Width) / 3);
            int start = at - ov;
            for (int y = 0; y < H; y++)
                for (int x = 0; x < p.Width; x++)
                {
                    int dx = start + x; if (dx < 0 || dx >= W) continue;
                    int s = (y * p.Width + x) * 4, d = (y * W + dx) * 4;
                    double t = x < ov ? (x + 0.5) / ov : 1;
                    for (int c = 0; c < 4; c++) px[d + c] = (byte)Math.Round(px[d + c] * (1 - t) + p.Pixels[s + c] * t);
                }
            at = start + p.Width;
        }
        return new RgbaImage(Math.Min(W, at), H, Crop(px, W, H, Math.Min(W, at)), premultiplied: false);
    }

    private static byte[] Crop(byte[] px, int W, int H, int w)
    {
        if (w == W) return px;
        var r = new byte[w * H * 4];
        for (int y = 0; y < H; y++) Buffer.BlockCopy(px, y * W * 4, r, y * w * 4, w * 4);
        return r;
    }
}

/// <summary>
/// Lecture des images du jeu installé (fichiers textures*, en lecture seule, partagée avec le jeu s'il tourne),
/// et recomposition des grandes images découpées en tuiles (fiche SpriteData).
/// </summary>
public sealed class GameTextures : IDisposable
{
    private readonly Dictionary<string, (string File, TextureEntry Entry)> _index = new(StringComparer.Ordinal);
    private readonly Dictionary<string, FileStream> _open = new(StringComparer.OrdinalIgnoreCase);
    private readonly Dictionary<string, RgbaImage?> _cache = new(StringComparer.Ordinal);

    public GameTextures(string dataDir)
    {
        // Ordre croissant : texture_table, puis 02, 08… ; une entrée plus récente du même nom l'emporte.
        foreach (var table in Directory.EnumerateFiles(dataDir).Where(p => TextureIndex.TableFileName.IsMatch(Path.GetFileName(p))).OrderBy(p => p, StringComparer.Ordinal))
        {
            string data = Path.Combine(dataDir, TextureIndex.TexturesFileFor(Path.GetFileName(table).ToLowerInvariant()));
            if (!File.Exists(data)) continue;
            foreach (var e in TextureTable.Load(table).Entries) _index[e.Name] = (data, e);
        }
    }

    public bool Has(string name) => _index.ContainsKey(name);

    /// <summary>Oublie les images gardées en mémoire (appelé après chaque morceau : les grandes images pèsent lourd).</summary>
    public void ClearCache() => _cache.Clear();

    /// <summary>Taille du cadre d'un sprite (fiche SpriteData), sans lire l'image.</summary>
    public (int W, int H) SpriteSize(Bigfile bf, string name)
    {
        var sd = bf.Find("SpriteData", name);
        if (sd != null && ProtoMessage.TryParse(sd.Payload, out var m))
            return ((int)(m.GetMessage(1)?.Get(1)?.Varint ?? 0), (int)(m.GetMessage(1)?.Get(2)?.Varint ?? 0));
        var img = Sprite(bf, name);
        return img == null ? (0, 0) : (img.Width, img.Height);
    }

    /// <summary>Image d'une texture (alpha prémultiplié), ou null si absente.</summary>
    public RgbaImage? Texture(string name)
    {
        if (!_index.TryGetValue(name, out var t)) return null;
        if (!_open.TryGetValue(t.File, out var fs)) _open[t.File] = fs = new FileStream(t.File, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        var buf = new byte[t.Entry.Size];
        fs.Position = t.Entry.Offset;
        fs.ReadExactly(buf);
        return TextureCodec.GameTextureToImage(buf);
    }

    /// <summary>Image complète d'un sprite : tuiles recollées à leur place dans le cadre d'origine (SpriteData).</summary>
    public RgbaImage? Sprite(Bigfile bf, string name)
    {
        if (_cache.TryGetValue(name, out var c)) return c;
        RgbaImage? img = null;
        var sd = bf.Find("SpriteData", name);
        if (sd != null && ProtoMessage.TryParse(sd.Payload, out var m))
        {
            int w = (int)(m.GetMessage(1)?.Get(1)?.Varint ?? 0), h = (int)(m.GetMessage(1)?.Get(2)?.Varint ?? 0);
            if (w > 0 && h > 0 && (long)w * h <= 40_000_000)
            {
                var px = new byte[w * h * 4];
                foreach (var tile in m.GetAll(2).Select(f => f.AsMessage()).OfType<ProtoMessage>())
                {
                    string? tn = tile.GetMessage(1)?.Get(1)?.String;
                    var r = tile.GetMessage(3);
                    if (tn == null || r == null) continue;
                    RgbaImage? t;
                    try { t = Texture(tn); } catch (InvalidDataException) { t = null; }
                    if (t == null) continue;
                    int ox = (int)(r.Get(1)?.Varint ?? 0), oy = (int)(r.Get(2)?.Varint ?? 0);
                    for (int y = 0; y < t.Height && oy + y < h; y++)
                    {
                        int n = Math.Min(t.Width, w - ox);
                        if (n > 0) Buffer.BlockCopy(t.Pixels, y * t.Width * 4, px, ((oy + y) * w + ox) * 4, n * 4);
                    }
                }
                img = new RgbaImage(w, h, px, premultiplied: true);
            }
        }
        else if (Has(name))
        {
            try { img = Texture(name); } catch (InvalidDataException) { }
        }
        _cache[name] = img;
        return img;
    }

    public void Dispose()
    {
        foreach (var f in _open.Values) f.Dispose();
        _open.Clear();
    }
}
