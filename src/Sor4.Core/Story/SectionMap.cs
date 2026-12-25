using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.Core.Story;

/// <summary>
/// Image d'un niveau par tronçons (0.3.0) : chaque tronçon est une image entière peinte d'après le lieu, sans recopier le
/// précédent (l'ancienne méthode prolongeait la rue image après image : sur un long niveau, le décor dérivait, se répétait
/// et se délavait). Les tronçons sont posés bout à bout, puis chaque jonction est repeinte sur une bande étroite par un
/// modèle qui sait repeindre une zone, avec un élément de décor vertical qui fait la transition.
/// </summary>
public static class SectionMap
{
    /// <summary>Largeur de la fenêtre repeinte autour d'une jonction (px, à la taille de l'IA).</summary>
    public const int SeamWindow = 1024;
    /// <summary>Demi-largeur de la bande repeinte de chaque côté de la jonction, et largeur du fondu à ses bords.</summary>
    public const int SeamHalf = 176, SeamFeather = 64;
    /// <summary>Force de la repeinte des jonctions : la bande est entièrement redessinée.</summary>
    public const double SeamStrength = 1.0;

    /// <summary>
    /// Nombre de tronçons et largeur finale (px, à 1 400 de haut). <paramref name="wanted"/> = 0 : assez de tronçons pour la
    /// largeur voulue ; sinon ce nombre exact (la carte s'allonge s'il en faut plus, le début se répète s'il en faut moins).
    /// </summary>
    public static (int Sections, int Width) Plan(int width, int wanted, int w, int h, int min, int max, int height = MapImage.StandardHeight)
    {
        int section = SectionWidth(w, h, height);
        if (wanted <= 0) return (Math.Clamp((int)Math.Ceiling(width / (double)section), 1, 12), width);
        int n = Math.Clamp(wanted, 1, 12);
        return (n, Math.Clamp(Math.Max(width, n * section), min, max));
    }

    /// <summary>Largeur d'un tronçon une fois la carte mise à 1 400 px de haut (3 258 px pour une image de 2 048 x 880).</summary>
    public static int SectionWidth(int w, int h, int height = MapImage.StandardHeight) => (int)Math.Floor(w * height / (double)h);

    /// <summary>
    /// Ce qui distingue un tronçon des autres : chaque tronçon met en avant un autre élément du lieu, comme quand on avance
    /// dans un niveau du jeu. L'ordre dépend de <paramref name="seed"/> pour que deux niveaux ne se ressemblent pas.
    /// </summary>
    public static readonly string[] Focus =
    {
        "Au centre de ce tronçon : une grande entrée typique du lieu (porte, portail, rideau de fer ou sas), bien éclairée.",
        "Dans ce tronçon : des fenêtres, vitrines ou baies éclairées, avec le mobilier et les objets typiques du lieu derrière.",
        "Dans ce tronçon : un renfoncement du mur avec des caisses, des tonneaux ou des objets typiques du lieu posés contre le mur.",
        "Dans ce tronçon : une partie plus sombre et technique, avec canalisations, grilles, machines ou étagères typiques du lieu.",
        "Dans ce tronçon : une grande ouverture dans le mur du fond qui laisse voir plus loin, avec une lumière forte et colorée.",
        "Dans ce tronçon : un mur couvert de détails du lieu (affiches sans texte, tuyaux, câbles, lampes, plaques, décorations).",
    };

    /// <summary>Enseignes sans lettres : FLUX.3 écrit volontiers des mots lisibles sur les enseignes (essai : « SADISTAS »).</summary>
    public const string NoLetters = " Les enseignes, néons et panneaux ne portent aucune lettre ni aucun mot : seulement des formes, des pictogrammes ou des motifs lumineux.";

    /// <summary>Demande d'image d'un tronçon : le lieu, ce qui le distingue, le style du jeu, et la cohérence avec les autres.</summary>
    public static string SectionPrompt(string scene, int part, int parts, string? style, long seed)
    {
        string focus = Focus[(int)((part + (seed % Focus.Length) + Focus.Length) % Focus.Length)];
        return StoryGenerator.ImagePrompt(scene, 0, 1, style) + NoLetters +
               (parts > 1 ? $" Tronçon {part + 1} sur {parts} d'un même niveau : même lieu, même heure, même lumière, mêmes couleurs et même sol que les autres tronçons, " +
                            "le sol et le bas du mur exactement à la même hauteur. " + focus : "");
    }

    /// <summary>Demande d'image pour repeindre une jonction : le lieu, et un élément vertical qui fait la transition.</summary>
    public static string SeamPrompt(string scene, string? style) =>
        StoryGenerator.ImagePrompt(scene, 0, 1, style) + NoLetters +
        " Au milieu de l'image, un élément de décor vertical typique du lieu (pilier, poteau, gouttière, angle de mur, colonne ou cloison) " +
        "relie naturellement la partie gauche et la partie droite ; le sol continue sans rupture sous cet élément.";

    /// <summary>Pose les tronçons bout à bout (même taille), sans fondu : les jonctions sont repeintes ensuite.</summary>
    public static RgbaImage Stitch(IReadOnlyList<RgbaImage> sections)
    {
        if (sections.Count == 0) throw new ArgumentException("Aucun tronçon.");
        int w = sections[0].Width, h = sections[0].Height, total = w * sections.Count;
        var px = new byte[total * h * 4];
        for (int k = 0; k < sections.Count; k++)
        {
            var s = sections[k].Width == w && sections[k].Height == h ? sections[k] : ImageScale.Lanczos(sections[k], w, h);
            for (int y = 0; y < h; y++) Buffer.BlockCopy(s.Pixels, y * w * 4, px, (y * total + k * w) * 4, w * 4);
        }
        return new RgbaImage(total, h, px, false);
    }

    /// <summary>
    /// Accorde les tronçons entre eux avant l'assemblage : moyenne et contraste par canal recalés sur la moyenne de tous les
    /// tronçons, séparément pour le mur et pour le sol (essai : un tronçon au sol bleuté, le suivant rosé).
    /// </summary>
    public static void Harmonize(IList<RgbaImage> sections, double floorLine, double amount = 0.8)
    {
        if (sections.Count < 2) return;
        int h = sections[0].Height, floor = (int)Math.Round(h * floorLine);
        foreach (var (y0, y1) in new[] { (0, floor), (floor, h) })
        {
            var stats = sections.Select(s => Stats(s, y0, y1)).ToList();
            var mean = Enumerable.Range(0, 3).Select(c => stats.Average(s => s.M[c])).ToArray();
            var sd = Enumerable.Range(0, 3).Select(c => stats.Average(s => s.S[c])).ToArray();
            for (int k = 0; k < sections.Count; k++)
            {
                var s = sections[k]; var (m, d) = stats[k];
                for (int y = y0; y < y1; y++)
                    for (int i = y * s.Width * 4; i < (y + 1) * s.Width * 4; i += 4)
                        for (int c = 0; c < 3; c++)
                        {
                            double v = s.Pixels[i + c], to = (v - m[c]) * Math.Clamp(sd[c] / (d[c] + 1e-3), 0.7, 1.4) + mean[c];
                            s.Pixels[i + c] = (byte)Math.Clamp((int)Math.Round(v + (to - v) * amount), 0, 255);
                        }
            }
        }
    }

    static (double[] M, double[] S) Stats(RgbaImage im, int y0, int y1)
    {
        var sum = new double[3]; var sq = new double[3]; long n = 0;
        for (int y = y0; y < y1; y += 2)
            for (int x = 0; x < im.Width; x += 2)
            {
                int i = (y * im.Width + x) * 4;
                for (int c = 0; c < 3; c++) { double v = im.Pixels[i + c]; sum[c] += v; sq[c] += v * v; }
                n++;
            }
        var m = sum.Select(s => s / Math.Max(1, n)).ToArray();
        return (m, sq.Select((s, c) => Math.Sqrt(Math.Max(0, s / Math.Max(1, n) - m[c] * m[c]))).ToArray());
    }

    /// <summary>Abscisses des jonctions dans l'image assemblée.</summary>
    public static IReadOnlyList<int> Joins(int sections, int w) => Enumerable.Range(1, Math.Max(0, sections - 1)).Select(k => k * w).ToList();

    /// <summary>Bord gauche de la fenêtre repeinte autour d'une jonction (gardée dans l'image).</summary>
    public static int WindowX(int join, int total, int window = SeamWindow) => Math.Clamp(join - window / 2, 0, Math.Max(0, total - window));

    /// <summary>
    /// Opacité de la bande repeinte, colonne par colonne dans la fenêtre : 1 au centre (sur <see cref="SeamHalf"/> de chaque
    /// côté de la jonction), 0 au-delà, avec un fondu de <see cref="SeamFeather"/> px.
    /// </summary>
    public static double[] SeamAlpha(int window, int center, int half = SeamHalf, int feather = SeamFeather)
    {
        var a = new double[window];
        for (int x = 0; x < window; x++)
        {
            int d = Math.Abs(x - center);
            a[x] = d <= half ? 1 : d >= half + feather ? 0 : 1 - (d - half) / (double)feather;
        }
        return a;
    }

    /// <summary>Masque envoyé à l'IA (blanc = à repeindre) : la bande et son fondu, un peu élargis.</summary>
    public static RgbaImage SeamMask(int window, int h, int center)
    {
        var a = SeamAlpha(window, center, SeamHalf + 16, SeamFeather);
        var px = new byte[window * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < window; x++)
            {
                int i = (y * window + x) * 4; byte v = (byte)Math.Round(255 * a[x]);
                px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = 255;
            }
        return new RgbaImage(window, h, px, false);
    }

    /// <summary>Découpe la fenêtre d'une jonction dans l'image assemblée.</summary>
    public static RgbaImage Window(RgbaImage map, int x0, int window = SeamWindow)
    {
        int w = Math.Min(window, map.Width - x0), h = map.Height;
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++) Buffer.BlockCopy(map.Pixels, (y * map.Width + x0) * 4, px, y * w * 4, w * 4);
        return new RgbaImage(w, h, px, map.Premultiplied);
    }

    /// <summary>
    /// Esquisse envoyée pour une jonction : la fenêtre, avec la bande à repeindre fortement floutée. Sans ce flou, l'IA
    /// recopie la coupure telle quelle (essai : bande quasi inchangée) ; floutée, elle invente un élément de transition
    /// (angle de mur, gouttière) et prolonge le sol sans rupture.
    /// </summary>
    public static RgbaImage SeamInit(RgbaImage window, int center, int radius = 14, int passes = 3)
    {
        int w = window.Width, h = window.Height, x0 = Math.Max(0, center - SeamHalf - 16 - SeamFeather), x1 = Math.Min(w, center + SeamHalf + 16 + SeamFeather);
        var src = window.Pixels; var buf = (byte[])src.Clone();
        // Dans la bande : dégradé horizontal entre ses deux bords (plus aucune coupure verticale à recopier), mêlé au flou de l'original.
        int l = Math.Max(0, center - SeamHalf - 16), r = Math.Min(w - 1, center + SeamHalf + 16);
        for (int y = 0; y < h; y++)
            for (int x = l; x <= r; x++)
            {
                double t = (x - l) / (double)Math.Max(1, r - l); int i = (y * w + x) * 4, a0 = (y * w + l) * 4, a1 = (y * w + r) * 4;
                for (int c = 0; c < 3; c++) buf[i + c] = (byte)Math.Round(src[a0 + c] * (1 - t) + src[a1 + c] * t);
            }
        for (int p = 0; p < passes; p++) buf = Box(buf, w, h, radius);
        var px = (byte[])src.Clone();
        var a = SeamAlpha(w, center, SeamHalf + 16, SeamFeather);
        for (int y = 0; y < h; y++)
            for (int x = x0; x < x1; x++)
            {
                int i = (y * w + x) * 4;
                for (int c = 0; c < 3; c++) px[i + c] = (byte)Math.Round(src[i + c] * (1 - a[x]) + buf[i + c] * a[x]);
            }
        return new RgbaImage(w, h, px, window.Premultiplied);
    }

    static byte[] Box(byte[] s, int w, int h, int r)
    {
        var t = new byte[s.Length]; var d = new byte[s.Length];
        for (int y = 0; y < h; y++)
            for (int c = 0; c < 3; c++)
            {
                int acc = 0, n = 0;
                for (int x = -r; x < w; x++)
                {
                    if (x + r < w) { acc += s[(y * w + x + r) * 4 + c]; n++; }
                    if (x - r - 1 >= 0) { acc -= s[(y * w + x - r - 1) * 4 + c]; n--; }
                    if (x >= 0) t[(y * w + x) * 4 + c] = (byte)(acc / n);
                }
            }
        for (int x = 0; x < w; x++)
            for (int c = 0; c < 3; c++)
            {
                int acc = 0, n = 0;
                for (int y = -r; y < h; y++)
                {
                    if (y + r < h) { acc += t[((y + r) * w + x) * 4 + c]; n++; }
                    if (y - r - 1 >= 0) { acc -= t[((y - r - 1) * w + x) * 4 + c]; n--; }
                    if (y >= 0) { d[(y * w + x) * 4 + c] = (byte)(acc / n); d[(y * w + x) * 4 + 3] = 255; }
                }
            }
        return d;
    }

    /// <summary>Recolle dans l'image la bande repeinte d'une jonction (seulement la bande, avec son fondu).</summary>
    public static void PasteSeam(RgbaImage map, int x0, RgbaImage patch, int center)
    {
        var p = patch.Width == Math.Min(SeamWindow, map.Width - x0) && patch.Height == map.Height ? patch : ImageScale.Lanczos(patch, Math.Min(SeamWindow, map.Width - x0), map.Height);
        var a = SeamAlpha(p.Width, center);
        for (int y = 0; y < map.Height; y++)
            for (int x = 0; x < p.Width; x++)
            {
                if (a[x] <= 0) continue;
                int s = (y * p.Width + x) * 4, d = (y * map.Width + x0 + x) * 4;
                for (int c = 0; c < 3; c++) map.Pixels[d + c] = (byte)Math.Round(map.Pixels[d + c] * (1 - a[x]) + p.Pixels[s + c] * a[x]);
            }
    }

    /// <summary>Si une jonction n'a pas pu être repeinte : simple fondu enchaîné sur la bande, pour éviter la coupure nette.</summary>
    public static void CrossFade(RgbaImage map, int join, int half = 48)
    {
        int x0 = Math.Max(0, join - half), x1 = Math.Min(map.Width - 1, join + half);
        for (int y = 0; y < map.Height; y++)
        {
            int l = (y * map.Width + x0) * 4, r = (y * map.Width + x1) * 4;
            for (int x = x0; x <= x1; x++)
            {
                double t = (x - x0) / (double)Math.Max(1, x1 - x0); int d = (y * map.Width + x) * 4;
                double k = 0.5 - Math.Abs(t - 0.5);   // effet maximal au milieu de la bande
                for (int c = 0; c < 3; c++) map.Pixels[d + c] = (byte)Math.Round(map.Pixels[d + c] * (1 - k) + (map.Pixels[l + c] * (1 - t) + map.Pixels[r + c] * t) * k);
            }
        }
    }
}
