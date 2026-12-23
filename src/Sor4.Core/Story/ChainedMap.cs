using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.Core.Story;

/// <summary>
/// Carte IA « en continu » : chaque image prolonge la précédente au lieu d'être dessinée à part.
/// - La 1re image part d'une esquisse (mur en haut, sol en bas) : la limite mur / sol tombe toujours à la même hauteur,
///   celle de la bande jouable du jeu, quel que soit le niveau.
/// - Les suivantes reprennent la fin de l'image précédente (bande gardée telle quelle) et l'IA dessine la suite
///   (inpainting) à partir de l'image précédente retournée et floutée : mêmes couleurs, même lumière, même sol.
/// - Les couleurs de chaque image sont recalées sur la précédente, puis les images sont fondues dans la bande commune.
/// </summary>
public static class ChainedMap
{
    /// <summary>Hauteur de la limite mur / sol, en part de la hauteur depuis le haut (le sol occupe les 30 % du bas,
    /// comme la bande jouable par défaut : 420 px sur 1 400).</summary>
    public static double FloorLine => 1 - new NewMapSpec().FloorTopPx / (double)MapImage.StandardHeight;

    /// <summary>Largeur reprise de l'image précédente (576 px pour une image de 1 792).</summary>
    public static int Keep(int w) => w * 9 / 28 / 16 * 16;

    /// <summary>Nombre d'images pour couvrir une carte de <paramref name="mapWidth"/> px (à 1 400 px de haut).</summary>
    public static int PartsFor(int mapWidth, int w, int h, int height = MapImage.StandardHeight)
    {
        double k = height / (double)h;
        double first = w * k, next = (w - Keep(w)) * k;
        return Math.Clamp(1 + (int)Math.Ceiling(Math.Max(0, mapWidth - first) / next), 1, 12);
    }

    /// <summary>
    /// Esquisse de la 1re image, vue strictement de face : façades plates (fenêtres et portes en rectangles) posées
    /// sur une bordure horizontale, sol uni en dessous, un peu de grain. Elle impose la vue de côté et la hauteur du sol.
    /// </summary>
    public static RgbaImage Guide(int w, int h, int seed)
    {
        int floor = (int)Math.Round(h * FloorLine);
        var rnd = new Random(seed);
        var px = new byte[w * h * 4];
        void Fill(int x0, int y0, int x1, int y1, (int r, int g, int b) c)
        {
            for (int y = Math.Max(0, y0); y < Math.Min(h, y1); y++)
                for (int x = Math.Max(0, x0); x < Math.Min(w, x1); x++)
                { int i = (y * w + x) * 4; px[i] = (byte)c.r; px[i + 1] = (byte)c.g; px[i + 2] = (byte)c.b; px[i + 3] = 255; }
        }
        Fill(0, 0, w, floor, (120, 110, 150));                       // ciel
        for (int x = 0; x < w;)                                        // façades de largeurs et hauteurs variées
        {
            int bw = rnd.Next(w / 6, w / 3), top = rnd.Next(0, h / 6);
            var wall = rnd.Next(3) switch { 0 => (150, 90, 95), 1 => (135, 100, 120), _ => (160, 120, 110) };
            Fill(x, top, x + bw, floor, wall);
            Fill(x, top, x + bw, top + 10, (70, 55, 70));               // corniche
            int cols = Math.Max(2, bw / 110), cw = bw / cols;
            for (int row = top + 50; row < floor - 200; row += 120)      // fenêtres
                for (int k = 0; k < cols; k++) Fill(x + k * cw + cw / 4, row, x + k * cw + cw * 3 / 4, row + 70, (60, 60, 90));
            int door = x + rnd.Next(cw / 4, Math.Max(cw / 4 + 1, bw - cw));
            Fill(door, floor - 150, door + 70, floor, (70, 50, 60));       // porte
            Fill(x + bw - 6, top, x + bw, floor, (80, 60, 75));          // séparation
            x += bw;
        }
        Fill(0, floor - 6, w, floor + 6, (90, 70, 90));                  // bordure du trottoir
        Fill(0, floor + 6, w, h, (165, 155, 170));                       // sol : dalles vues de face (joints droits)
        Fill(0, floor + 6, w, floor + 40, (135, 125, 140));             // bord du trottoir
        for (int y = floor + 40, row = 0; y < h; y += 34 + row * 8, row++)
        {
            Fill(0, y, w, y + 3, (110, 100, 115));
            for (int x = (row % 2) * 70; x < w; x += 140 + row * 20) Fill(x, y, x + 3, y + 34 + row * 8, (110, 100, 115));
        }
        for (int i = 0; i < px.Length; i += 4)
        {
            int n = (int)((rnd.NextDouble() + rnd.NextDouble() - 1) * 30);
            for (int c = 0; c < 3; c++) px[i + c] = Clamp(px[i + c] + n);
        }
        return new RgbaImage(w, h, px, false);
    }

    /// <summary>Esquisse d'une image suivante : l'image précédente retournée et floutée, avec la fin de la précédente à gauche.</summary>
    public static RgbaImage NextGuide(RgbaImage prev, int blur = 20)
    {
        int w = prev.Width, h = prev.Height, keep = Keep(w);
        var flipped = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
                Buffer.BlockCopy(prev.Pixels, (y * w + (w - 1 - x)) * 4, flipped, (y * w + x) * 4, 4);
        var px = BoxBlur(flipped, w, h, blur);
        // Le sol garde sa texture (dalles, planches) : sans elle, l'IA le laisse uni.
        int floor = (int)Math.Round(h * FloorLine) + 8;
        Buffer.BlockCopy(flipped, floor * w * 4, px, floor * w * 4, (h - floor) * w * 4);
        for (int y = 0; y < h; y++) Buffer.BlockCopy(prev.Pixels, (y * w + w - keep) * 4, px, y * w * 4, keep * 4);
        return new RgbaImage(w, h, px, false);
    }

    /// <summary>Masque d'inpainting : noir (garder) sur la bande reprise, blanc (dessiner) ailleurs, avec un dégradé.</summary>
    public static RgbaImage Mask(int w, int h)
    {
        int keep = Keep(w), a = keep - 112, b = keep - 16;
        var px = new byte[w * h * 4];
        for (int x = 0; x < w; x++)
        {
            byte v = Clamp(x <= a ? 0 : x >= b ? 255 : 255.0 * (x - a) / (b - a));
            for (int y = 0; y < h; y++) { int i = (y * w + x) * 4; px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = 255; }
        }
        return new RgbaImage(w, h, px, false);
    }

    /// <summary>Redimensionne (bilinéaire) à une taille exacte : l'IA renvoie parfois une image plus petite que demandé.</summary>
    public static RgbaImage Resize(RgbaImage src, int w, int h)
    {
        if (src.Width == w && src.Height == h) return src;
        var px = new byte[w * h * 4];
        double kx = src.Width / (double)w, ky = src.Height / (double)h;
        for (int y = 0; y < h; y++)
        {
            double sy = Math.Clamp((y + 0.5) * ky - 0.5, 0, src.Height - 1);
            int y0 = (int)sy, y1 = Math.Min(src.Height - 1, y0 + 1); double fy = sy - y0;
            for (int x = 0; x < w; x++)
            {
                double sx = Math.Clamp((x + 0.5) * kx - 0.5, 0, src.Width - 1);
                int x0 = (int)sx, x1 = Math.Min(src.Width - 1, x0 + 1); double fx = sx - x0;
                for (int c = 0; c < 4; c++)
                {
                    double top = src.Pixels[(y0 * src.Width + x0) * 4 + c] * (1 - fx) + src.Pixels[(y0 * src.Width + x1) * 4 + c] * fx;
                    double bot = src.Pixels[(y1 * src.Width + x0) * 4 + c] * (1 - fx) + src.Pixels[(y1 * src.Width + x1) * 4 + c] * fx;
                    px[(y * w + x) * 4 + c] = Clamp(top * (1 - fy) + bot * fy);
                }
            }
        }
        return new RgbaImage(w, h, px, src.Premultiplied);
    }

    /// <summary>Recale les couleurs (moyenne et contraste par canal) de <paramref name="im"/> sur <paramref name="prev"/>, mesurées dans la bande commune.</summary>
    public static RgbaImage MatchColors(RgbaImage im, RgbaImage prev)
    {
        // Recalage séparé pour le décor (au-dessus de la bordure) et pour le sol : leurs teintes dérivent différemment.
        int w = im.Width, h = im.Height, keep = Keep(w), span = keep - 64, floor = (int)Math.Round(h * FloorLine);
        var px = (byte[])im.Pixels.Clone();
        foreach (var (y0, y1) in new[] { (0, floor), (floor, h) })
        {
            var (ma, sa) = Stats(im, 0, span, y0, y1);
            var (mb, sb) = Stats(prev, w - keep, span, y0, y1);
            for (int y = y0; y < y1; y++)
                for (int i = y * w * 4; i < (y + 1) * w * 4; i += 4)
                    for (int c = 0; c < 3; c++)
                        px[i + c] = Clamp((px[i + c] - ma[c]) * Math.Clamp(sb[c] / (sa[c] + 1e-3), 0.6, 1.6) + mb[c]);
        }
        return new RgbaImage(w, h, px, im.Premultiplied);
    }

    /// <summary>Assemble les images : chacune recouvre la bande reprise de la précédente, avec un fondu dans cette bande.</summary>
    public static RgbaImage Stitch(IReadOnlyList<RgbaImage> parts)
    {
        if (parts.Count == 0) throw new ArgumentException("Aucune image.");
        int w = parts[0].Width, h = parts[0].Height, keep = Keep(w), step = w - keep;
        int f0 = keep - keep * 5 / 9, f1 = keep - keep / 6;
        int total = w + (parts.Count - 1) * step;
        var px = new byte[total * h * 4];
        for (int k = 0; k < parts.Count; k++)
        {
            var img = parts[k];
            int ox = k * step;
            for (int y = 0; y < h; y++)
                for (int x = 0; x < w; x++)
                {
                    double a = k == 0 || x >= f1 ? 1 : x <= f0 ? 0 : (x - f0) / (double)(f1 - f0);
                    if (a <= 0) continue;
                    int s = (y * w + x) * 4, d = (y * total + ox + x) * 4;
                    for (int c = 0; c < 3; c++) px[d + c] = Clamp(px[d + c] * (1 - a) + img.Pixels[s + c] * a);
                    px[d + 3] = 255;
                }
        }
        return new RgbaImage(total, h, px, false);
    }

    /// <summary>Met la carte assemblée à 1 400 px de haut et à la largeur voulue (coupée, ou complétée en répétant).</summary>
    public static RgbaImage ToMap(RgbaImage stitched, int width, int height = MapImage.StandardHeight)
    {
        var fitted = MapImage.FitHeight(stitched, height, minWidth: 1, maxWidth: 60000);
        if (fitted.Width < width) return StoryGenerator.Compose(new[] { fitted }, width, height);
        if (fitted.Width == width) return fitted;
        var px = new byte[width * height * 4];
        for (int y = 0; y < height; y++) Buffer.BlockCopy(fitted.Pixels, y * fitted.Width * 4, px, y * width * 4, width * 4);
        return new RgbaImage(width, height, px, fitted.Premultiplied);
    }

    private static (double[] Mean, double[] Std) Stats(RgbaImage im, int x0, int span, int y0, int y1)
    {
        var sum = new double[3]; var sq = new double[3]; long n = 0;
        for (int y = y0; y < y1; y += 2)
            for (int x = x0; x < x0 + span; x += 2)
            {
                int i = (y * im.Width + x) * 4;
                for (int c = 0; c < 3; c++) { double v = im.Pixels[i + c]; sum[c] += v; sq[c] += v * v; }
                n++;
            }
        var m = sum.Select(s => s / n).ToArray();
        var sd = sq.Select((s, c) => Math.Sqrt(Math.Max(0, s / n - m[c] * m[c]))).ToArray();
        return (m, sd);
    }

    private static byte[] BoxBlur(byte[] src, int w, int h, int r)
    {
        if (r <= 0) return (byte[])src.Clone();
        var tmp = new byte[src.Length]; var dst = new byte[src.Length];
        for (int y = 0; y < h; y++)
            for (int c = 0; c < 4; c++)
            {
                int acc = 0, cnt = 0;
                for (int x = -r; x < w; x++)
                {
                    int add = x + r, rem = x - r - 1;
                    if (add < w) { acc += src[(y * w + add) * 4 + c]; cnt++; }
                    if (rem >= 0) { acc -= src[(y * w + rem) * 4 + c]; cnt--; }
                    if (x >= 0) tmp[(y * w + x) * 4 + c] = (byte)(acc / cnt);
                }
            }
        for (int x = 0; x < w; x++)
            for (int c = 0; c < 4; c++)
            {
                int acc = 0, cnt = 0;
                for (int y = -r; y < h; y++)
                {
                    int add = y + r, rem = y - r - 1;
                    if (add < h) { acc += tmp[(add * w + x) * 4 + c]; cnt++; }
                    if (rem >= 0) { acc -= tmp[(rem * w + x) * 4 + c]; cnt--; }
                    if (y >= 0) dst[(y * w + x) * 4 + c] = (byte)(acc / cnt);
                }
            }
        return dst;
    }

    private static byte Clamp(double v) => (byte)Math.Clamp((int)Math.Round(v), 0, 255);
}
