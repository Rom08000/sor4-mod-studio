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
    /// <summary>Force de la 2e passe de la 1re image : garde le décor libre, assez pour redessiner le sol imposé.</summary>
    public const double FirstStrength = 0.9;
    public static int Keep(int w) => w * 9 / 28 / 16 * 16;

    /// <summary>Nombre d'images pour couvrir une carte de <paramref name="mapWidth"/> px (à 1 400 px de haut).</summary>
    public static int PartsFor(int mapWidth, int w, int h, int height = MapImage.StandardHeight)
    {
        double k = height / (double)h;
        double first = w * k, next = (w - Keep(w)) * k;
        return Math.Clamp(1 + (int)Math.Ceiling(Math.Max(0, mapWidth - first) / next), 1, 12);
    }

    /// <summary>Largeur de carte (px, à 1 400 de haut) couverte par <paramref name="parts"/> images enchaînées.</summary>
    public static int WidthOf(int parts, int w, int h, int height = MapImage.StandardHeight)
    {
        double k = height / (double)h;
        return (int)Math.Floor(w * k + Math.Max(0, parts - 1) * (w - Keep(w)) * k);
    }

    /// <summary>
    /// Images à demander et largeur finale de la carte. <paramref name="wanted"/> = 0 : automatique (assez d'images pour la
    /// largeur voulue). Sinon ce nombre exact : avec plus d'images la carte s'allonge (étapes de relais en plus),
    /// avec moins elle est complétée en répétant le début (plus rapide, moins varié).
    /// </summary>
    public static (int Parts, int Width) Plan(int width, int wanted, int w, int h, int min, int max)
    {
        if (wanted <= 0) return (PartsFor(width, w, h), width);
        int n = Math.Clamp(wanted, 1, 12);
        return (n, Math.Clamp(Math.Max(width, WidthOf(n, w, h)), min, max));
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
        // Sol détaillé, comme dans le jeu : trottoir en dalles de teintes inégales, bordure, puis chaussée usée
        // (taches, fissures, plaques d'égout, marquage effacé). Un sol uni dans l'esquisse donne un sol uni dans l'image.
        int walk = floor + 6, curb = walk + (h - walk) * 2 / 5;
        Fill(0, walk, w, curb, (160, 150, 165));
        for (int y = walk, row = 0; y < curb; row++)
        {
            int rh = 22 + row * 7;
            for (int x = -rnd.Next(0, 90); x < w; )
            {
                int sw = rnd.Next(80, 170), t = rnd.Next(-22, 18);
                Fill(x + 2, y + 2, x + sw, Math.Min(curb, y + rh), (160 + t, 150 + t, 165 + t));
                if (rnd.Next(5) == 0) Crack(x + rnd.Next(sw), y + 2, rh, (100, 90, 105));
                x += sw;
            }
            y += rh;
        }
        Fill(0, curb, w, curb + 10, (185, 175, 185));                   // bordure du trottoir (face)
        Fill(0, curb + 10, w, curb + 16, (85, 75, 90));                 // caniveau
        Fill(0, curb + 16, w, h, (105, 98, 115));                       // chaussée
        for (int i = 0; i < w / 40; i++)                                 // taches et reprises du bitume
            Ellipse(rnd.Next(w), rnd.Next(curb + 16, h), rnd.Next(20, 120), rnd.Next(6, 26), rnd.Next(2) == 0 ? (88, 82, 98) : (122, 114, 130));
        for (int i = 0; i < w / 150; i++) Crack(rnd.Next(w), rnd.Next(curb + 16, h - 20), rnd.Next(30, 90), (70, 64, 80));
        for (int x = rnd.Next(100, 300); x < w; x += rnd.Next(500, 800))  // plaques d'égout
        { int cy = rnd.Next(curb + 40, h - 25); Ellipse(x, cy, 46, 14, (70, 66, 78)); Ellipse(x, cy, 38, 10, (95, 90, 102)); }
        int mark = (curb + 16 + h) / 2;
        for (int x = rnd.Next(0, 120); x < w; x += 260)                 // marquage au sol effacé
            if (rnd.Next(4) != 0) Fill(x, mark, x + 130, mark + 7, (150, 145, 140));
        for (int i = 0; i < px.Length; i += 4)
        {
            int n = (int)((rnd.NextDouble() + rnd.NextDouble() - 1) * 30);
            for (int c = 0; c < 3; c++) px[i + c] = Clamp(px[i + c] + n);
        }
        return new RgbaImage(w, h, px, false);

        void Ellipse(int cx, int cy, int rx, int ry, (int r, int g, int b) c)
        {
            for (int y = cy - ry; y <= cy + ry; y++)
                for (int x = cx - rx; x <= cx + rx; x++)
                {
                    double dx = (x - cx) / (double)rx, dy = (y - cy) / (double)ry;
                    if (dx * dx + dy * dy <= 1) Fill(x, y, x + 1, y + 1, c);
                }
        }
        void Crack(int x, int y, int len, (int r, int g, int b) c)
        {
            for (int i = 0; i < len; i++) { Fill(x, y, x + 2, y + 2, c); x += rnd.Next(-2, 3); y += rnd.Next(0, 2); }
        }
    }

    /// <summary>
    /// Esquisse d'une image suivante : la fin de la précédente à gauche (gardée), puis
    /// - au-dessus du sol, la précédente retournée et très floutée (couleurs et lumière, sans recopier ses bâtiments) ;
    /// - pour le sol, un sol neuf et détaillé (mêmes rangées de dalles que l'esquisse de la 1re image), pas un reflet.
    /// Juste après le raccord, l'esquisse passe en douceur du prolongement en miroir à ce contenu : sans cassure
    /// dans l'esquisse, l'IA n'en dessine pas, et sans reflet plus loin, elle ne dessine pas un décor symétrique.
    /// </summary>
    /// <summary>
    /// Esquisse de la 1re image : une image dessinée librement par l'IA d'après le lieu (couleurs, ambiance, décor
    /// propres au thème), dont on n'impose que le sol : sous la ligne du sol, un sol détaillé aux couleurs du sol
    /// de cette image, mêlé à celle-ci. L'IA la redessine ensuite (force moyenne) pour tout harmoniser.
    /// Sans cela, la 1re image partait toujours de la même rue de façades roses, et toute la carte en héritait.
    /// </summary>
    public static RgbaImage FirstGuide(RgbaImage free, int seed)
    {
        int w = free.Width, h = free.Height, floor = (int)Math.Round(h * FloorLine);
        var ground = TintedGround(w, h, seed, free);
        // Au-dessus du sol : seulement les couleurs et l'ambiance de l'image libre (très floutée et mêlée à la
        // moyenne de chaque ligne). Sa géométrie disparaît : une rue en perspective n'est pas recopiée, l'IA
        // redessine un décor de côté d'après le texte.
        var blurred = BoxBlur(free.Pixels, w, h, Math.Max(8, w / 45));
        var rowMean = new double[h * 3];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++) for (int c = 0; c < 3; c++) rowMean[y * 3 + c] += free.Pixels[(y * w + x) * 4 + c] / (double)w;
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                for (int c = 0; c < 3; c++)
                {
                    // Surtout la moyenne de la ligne : une ruelle ou un couloir laissait une tache claire au centre
                    // (le fond de la rue), que l'IA reprenait en point de fuite.
                    double top = blurred[i + c] * 0.15 + rowMean[y * 3 + c] * 0.85;
                    double v = y < floor ? top : top * 0.4 + ground[i + c] * 0.6;
                    px[i + c] = Clamp(v);
                }
                px[i + 3] = 255;
            }
        for (int y = Math.Max(0, floor - 4); y < Math.Min(h, floor + 4); y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                for (int c = 0; c < 3; c++) px[i + c] = Clamp(px[i + c] * 0.45);
            }
        return new RgbaImage(w, h, px, false);
    }

    /// <summary>
    /// Sol neutre (valable pour une rue comme pour un intérieur) : variations douces, taches et quelques joints
    /// horizontaux, sans trottoir ni plaques d'égout ; l'IA en fait le sol qui convient au lieu.
    /// </summary>
    private static byte[] PlainGround(int w, int h, int seed)
    {
        var rnd = new Random(seed);
        int floor = (int)Math.Round(h * FloorLine);
        var lum = new double[w * h];
        for (int i = 0; i < lum.Length; i++) lum[i] = 150;
        void Add(int cx, int cy, int rx, int ry, double d)
        {
            for (int y = Math.Max(floor, cy - ry); y <= Math.Min(h - 1, cy + ry); y++)
                for (int x = Math.Max(0, cx - rx); x <= Math.Min(w - 1, cx + rx); x++)
                {
                    double dx = (x - cx) / (double)rx, dy = (y - cy) / (double)ry, r = dx * dx + dy * dy;
                    if (r <= 1) lum[y * w + x] += d * (1 - r);
                }
        }
        // Variations douces seulement : des taches sombres ou des joints marqués deviennent des flaques et une grille.
        for (int k = 0; k < w / 25; k++) Add(rnd.Next(w), rnd.Next(floor, h), rnd.Next(40, 200), rnd.Next(10, 40), rnd.Next(-14, 15));
        var px = new byte[w * h * 4];
        for (int i = 0; i < lum.Length; i++)
        {
            double v = lum[i] + rnd.Next(-6, 7);
            px[i * 4] = px[i * 4 + 1] = px[i * 4 + 2] = Clamp(v); px[i * 4 + 3] = 255;
        }
        return px;
    }

    /// <summary>Sol détaillé de l'esquisse, recoloré avec la couleur moyenne du bas de <paramref name="reference"/>.</summary>
    private static byte[] TintedGround(int w, int h, int seed, RgbaImage reference)
    {
        var g = PlainGround(w, h, seed);
        int floor = (int)Math.Round(h * FloorLine);
        int rw = reference.Width, rh = reference.Height;
        double[] refMean = new double[3], gMean = new double[3]; long n = 0, m = 0;
        for (int y = (int)(rh * (FloorLine + (1 - FloorLine) * 0.3)); y < rh; y++)
            for (int x = 0; x < rw; x += 2) { int i = (y * rw + x) * 4; for (int c = 0; c < 3; c++) refMean[c] += reference.Pixels[i + c]; n++; }
        for (int y = floor; y < h; y++)
            for (int x = 0; x < w; x += 2) { int i = (y * w + x) * 4; for (int c = 0; c < 3; c++) gMean[c] += g[i + c]; m++; }
        for (int c = 0; c < 3; c++) { refMean[c] /= Math.Max(1, n); gMean[c] /= Math.Max(1, m); }
        var px = (byte[])g.Clone();
        for (int y = floor; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                for (int c = 0; c < 3; c++) px[i + c] = Clamp(g[i + c] / Math.Max(1, gMean[c]) * refMean[c]);
            }
        return px;
    }

    public static RgbaImage NextGuide(RgbaImage prev, int blur = 40, int seed = 1)
    {
        int w = prev.Width, h = prev.Height, keep = Keep(w), fade = 200;
        int floor = (int)Math.Round(h * FloorLine) + 8;
        var mirror = new byte[w * h * 4];
        var flipped = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int mx = x < keep ? w - keep + x : Math.Max(0, w - 1 - (x - keep));
                Buffer.BlockCopy(prev.Pixels, (y * w + mx) * 4, mirror, (y * w + x) * 4, 4);
                Buffer.BlockCopy(prev.Pixels, (y * w + (w - 1 - x)) * 4, flipped, (y * w + x) * 4, 4);
            }
        var bm = BoxBlur(mirror, w, h, blur);
        var bf = BoxBlur(flipped, w, h, blur);
        var ground = TintedGround(w, h, seed, prev);
        // Sol de la suite : le VRAI sol de l'image précédente, recopié tel quel en décalé (ni reflet ni sol
        // générique), à peine flouté. L'IA garde ainsi la même matière, le même motif, la même couleur et la même
        // lumière : sans cela, chaque image inventait son propre sol et la carte montrait une cassure à chaque raccord.
        var shifted = new byte[w * h * 4];
        for (int y = floor; y < h; y++)
            for (int x = 0; x < w; x++)
                Buffer.BlockCopy(prev.Pixels, (y * w + (x - keep + w) % w) * 4, shifted, (y * w + x) * 4, 4);
        var prevGround = BoxBlur(shifted, w, h, Math.Max(2, blur / 8));
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int i = (y * w + x) * 4;
                if (x < keep) { Buffer.BlockCopy(prev.Pixels, (y * w + w - keep + x) * 4, px, i, 4); continue; }
                double a = Math.Clamp((x - keep) / (double)fade, 0, 1);   // 0 au raccord, 1 après le fondu
                bool low = y >= floor;
                for (int c = 0; c < 3; c++)
                {
                    // Au sol : prolongement de la dernière colonne gardée (continu, sans motif à refléter).
                    double near = low ? prev.Pixels[(y * w + w - 1) * 4 + c] : bm[i + c];
                    double far = low ? prevGround[i + c] * 0.85 + ground[i + c] * 0.15 : bf[i + c];
                    px[i + c] = Clamp(near * (1 - a) + far * a);
                }
                px[i + 3] = 255;
            }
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
