using Sor4.Core.Textures;

namespace Sor4.Core.Levels;

/// <summary>
/// Image de carte dessinée par le logiciel (aucune image du jeu) : ciel, immeubles, trottoir et sol pavé.
/// Sert de carte d'essai, ou de point de départ quand on n'a pas encore sa propre image.
/// </summary>
public static class MapImage
{
    /// <summary>Hauteur standard d'une carte (le logiciel met les images de l'utilisateur à cette hauteur).</summary>
    public const int StandardHeight = 1400;

    /// <summary>
    /// Met une image à la hauteur standard en gardant ses proportions (bilinéaire), avec une largeur bornée.
    /// Une image trop courte est répétée jusqu'à la largeur minimale.
    /// </summary>
    public static RgbaImage FitHeight(RgbaImage src, int height = StandardHeight, int minWidth = NewMapBuilder.MinWidthPx, int maxWidth = 40000)
    {
        double k = height / (double)src.Height;
        int scaledW = Math.Max(1, (int)Math.Round(src.Width * k));
        int w = Math.Clamp(scaledW, minWidth, maxWidth);
        var px = new byte[w * height * 4];
        for (int y = 0; y < height; y++)
        {
            double sy = Math.Clamp((y + 0.5) / k - 0.5, 0, src.Height - 1);
            int y0 = (int)sy, y1 = Math.Min(src.Height - 1, y0 + 1);
            double fy = sy - y0;
            for (int x = 0; x < w; x++)
            {
                double sx = Math.Clamp(((x % scaledW) + 0.5) / k - 0.5, 0, src.Width - 1);
                int x0 = (int)sx, x1 = Math.Min(src.Width - 1, x0 + 1);
                double fx = sx - x0;
                int o = (y * w + x) * 4;
                for (int c = 0; c < 4; c++)
                {
                    double a = src.Pixels[(y0 * src.Width + x0) * 4 + c] * (1 - fx) + src.Pixels[(y0 * src.Width + x1) * 4 + c] * fx;
                    double b = src.Pixels[(y1 * src.Width + x0) * 4 + c] * (1 - fx) + src.Pixels[(y1 * src.Width + x1) * 4 + c] * fx;
                    px[o + c] = (byte)Math.Round(a * (1 - fy) + b * fy);
                }
                px[o + 3] = 255; // une carte n'a pas de transparence
            }
        }
        return new RgbaImage(w, height, px, src.Premultiplied);
    }

    public static RgbaImage Generate(int width, int height, int floorBottomPx, int floorTopPx, int seed = 4)
    {
        var px = new byte[width * height * 4];
        var rnd = new Random(seed);
        int floorTopRow = height - floorTopPx;       // ligne (depuis le haut) où commence le sol
        int floorBottomRow = height - floorBottomPx;

        void Put(int x, int y, (int R, int G, int B) c)
        {
            if ((uint)x >= (uint)width || (uint)y >= (uint)height) return;
            int i = (y * width + x) * 4;
            px[i] = (byte)c.R; px[i + 1] = (byte)c.G; px[i + 2] = (byte)c.B; px[i + 3] = 255;
        }
        static (int, int, int) Mix((int R, int G, int B) a, (int R, int G, int B) b, double t) =>
            ((int)(a.R + (b.R - a.R) * t), (int)(a.G + (b.G - a.G) * t), (int)(a.B + (b.B - a.B) * t));

        // Ciel du soir : violet en haut, orange vers l'horizon.
        var skyTop = (64, 40, 120); var skyLow = (255, 150, 90);
        for (int y = 0; y < floorTopRow; y++)
        {
            var c = Mix(skyTop, skyLow, Math.Pow(y / (double)Math.Max(1, floorTopRow), 1.4));
            for (int x = 0; x < width; x++) Put(x, y, c);
        }
        // Soleil couchant (un par écran de 1920 px).
        for (int sx = 700; sx < width; sx += 3800)
        {
            int sy = floorTopRow - 380, rad = 150;
            for (int y = sy - rad; y <= sy + rad; y++)
                for (int x = sx - rad; x <= sx + rad; x++)
                    if ((x - sx) * (x - sx) + (y - sy) * (y - sy) <= rad * rad) Put(x, y, (255, 214, 120));
        }
        // Deux rangées d'immeubles : lointaine (violette) puis proche (bleu nuit), fenêtres allumées.
        foreach (var (shade, minH, maxH, win) in new[] { ((110, 70, 140), 200, 420, (255, 200, 140)), ((40, 34, 80), 260, 620, (255, 230, 120)) })
        {
            int x = -rnd.Next(0, 120);
            while (x < width)
            {
                int w = rnd.Next(160, 340), h = rnd.Next(minH, Math.Min(maxH, Math.Max(minH + 1, floorTopRow - 60)));
                int top = floorTopRow - h;
                for (int y = top; y < floorTopRow; y++) for (int xx = x; xx < x + w; xx++) Put(xx, y, shade);
                for (int wy = top + 30; wy < floorTopRow - 40; wy += 54)
                    for (int wx = x + 22; wx < x + w - 30; wx += 46)
                        if (rnd.NextDouble() < 0.55)
                            for (int y = wy; y < wy + 26; y++) for (int xx = wx; xx < wx + 20; xx++) Put(xx, y, win);
                x += w + rnd.Next(10, 60);
            }
        }
        // Trottoir (bande claire) puis bordure.
        int curb = Math.Min(40, Math.Max(10, (floorBottomRow - floorTopRow) / 8));
        for (int y = floorTopRow - curb; y < floorTopRow; y++) for (int x = 0; x < width; x++) Put(x, y, (190, 180, 200));
        for (int y = floorTopRow - 6; y < floorTopRow; y++) for (int x = 0; x < width; x++) Put(x, y, (120, 110, 140));
        // Sol pavé : dalles plus grandes vers le bas (effet de profondeur), joints sombres.
        for (int y = floorTopRow; y < height; y++)
        {
            double depth = (y - floorTopRow) / (double)Math.Max(1, height - floorTopRow);
            int tile = (int)(70 + depth * 90);
            int row = (int)((y - floorTopRow) / (double)tile);
            for (int x = 0; x < width; x++)
            {
                int off = row % 2 == 0 ? 0 : tile / 2;
                bool joint = ((y - floorTopRow) % tile) < 3 || ((x + off) % (tile * 2)) < 3;
                var baseC = Mix((150, 120, 150), (95, 80, 110), depth);
                Put(x, y, joint ? (60, 50, 70) : baseC);
            }
        }
        return new RgbaImage(width, height, px, premultiplied: false);
    }
}
