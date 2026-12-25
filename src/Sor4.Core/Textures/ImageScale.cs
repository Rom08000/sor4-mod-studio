namespace Sor4.Core.Textures;

/// <summary>
/// Agrandissement et finition des images de carte : Lanczos (contours nets, sans le flou du bilinéaire),
/// accentuation légère, et découpage en morceaux pour la finition haute définition par l'IA.
/// </summary>
public static class ImageScale
{
    /// <summary>Redimensionne à une taille exacte par Lanczos 3 (en deux passes, horizontale puis verticale).</summary>
    public static RgbaImage Lanczos(RgbaImage src, int w, int h)
    {
        if (src.Width == w && src.Height == h) return src;
        var tmp = Pass(src.Pixels, src.Width, src.Height, w, horizontal: true);
        var px = Pass(tmp, w, src.Height, h, horizontal: false);
        return new RgbaImage(w, h, px, src.Premultiplied);
    }

    static byte[] Pass(byte[] s, int sw, int sh, int dst, bool horizontal)
    {
        int srcLen = horizontal ? sw : sh, other = horizontal ? sh : sw;
        double scale = dst / (double)srcLen, support = 3 * Math.Max(1, 1 / scale), fs = Math.Min(1, scale);
        // Poids pré-calculés pour chaque position de sortie.
        var first = new int[dst]; var weights = new double[dst][];
        for (int i = 0; i < dst; i++)
        {
            double center = (i + 0.5) / scale - 0.5;
            int a = (int)Math.Floor(center - support) + 1, b = (int)Math.Floor(center + support);
            var wt = new double[b - a + 1]; double sum = 0;
            for (int k = a; k <= b; k++) { double v = Kernel((k - center) * fs); wt[k - a] = v; sum += v; }
            for (int k = 0; k < wt.Length; k++) wt[k] /= sum;
            first[i] = a; weights[i] = wt;
        }
        int ow = horizontal ? dst : sw, oh = horizontal ? sh : dst;
        var o = new byte[ow * oh * 4];
        Parallel.For(0, other, line =>
        {
            Span<double> acc = stackalloc double[4];
            for (int i = 0; i < dst; i++)
            {
                acc.Clear();
                var wt = weights[i]; int a = first[i];
                for (int k = 0; k < wt.Length; k++)
                {
                    int p = Math.Clamp(a + k, 0, srcLen - 1);
                    int si = horizontal ? (line * sw + p) * 4 : (p * sw + line) * 4;
                    double v = wt[k];
                    acc[0] += s[si] * v; acc[1] += s[si + 1] * v; acc[2] += s[si + 2] * v; acc[3] += s[si + 3] * v;
                }
                int di = horizontal ? (line * ow + i) * 4 : (i * ow + line) * 4;
                for (int c = 0; c < 4; c++) o[di + c] = (byte)Math.Clamp(Math.Round(acc[c]), 0, 255);
            }
        });
        return o;
    }

    static double Kernel(double x)
    {
        x = Math.Abs(x);
        if (x < 1e-9) return 1;
        if (x >= 3) return 0;
        double px = Math.PI * x;
        return 3 * Math.Sin(px) * Math.Sin(px / 3) / (px * px);
    }

    /// <summary>Accentuation légère (masque flou 3 x 3) : rend leur netteté aux traits après un agrandissement.</summary>
    public static RgbaImage Sharpen(RgbaImage src, double amount = 0.5)
    {
        int w = src.Width, h = src.Height; var s = src.Pixels; var o = (byte[])s.Clone();
        Parallel.For(1, h - 1, y =>
        {
            for (int x = 1; x < w - 1; x++)
                for (int c = 0; c < 3; c++)
                {
                    int i = (y * w + x) * 4 + c;
                    int blur = (s[i - 4] + s[i + 4] + s[i - w * 4] + s[i + w * 4]) * 2 + (s[i - w * 4 - 4] + s[i - w * 4 + 4] + s[i + w * 4 - 4] + s[i + w * 4 + 4]) + s[i] * 4;
                    double v = s[i] + amount * (s[i] - blur / 16.0);
                    o[i] = (byte)Math.Clamp(Math.Round(v), 0, 255);
                }
        });
        return new RgbaImage(w, h, o, src.Premultiplied);
    }

    /// <summary>Morceaux carrés de <paramref name="tile"/> px qui couvrent toute l'image, avec un recouvrement d'au moins <paramref name="overlap"/> px.</summary>
    public static IReadOnlyList<(int X, int Y, int Size)> Tiles(int width, int height, int tile = 1024, int overlap = 128)
    {
        static List<int> Starts(int len, int t, int ov)
        {
            if (len <= t) return new() { 0 };
            int n = (int)Math.Ceiling((len - ov) / (double)(t - ov));
            var r = new List<int>();
            for (int i = 0; i < n; i++) r.Add((int)Math.Round(i * (len - t) / (double)(n - 1)));
            return r;
        }
        int t = Math.Min(tile, Math.Min(width, height));
        return Starts(height, t, overlap).SelectMany(y => Starts(width, t, overlap).Select(x => (x, y, t))).ToList();
    }

    /// <summary>Assemble les morceaux repeints avec un fondu sur les recouvrements (aucun raccord visible).</summary>
    public static RgbaImage Blend(RgbaImage baseImage, IReadOnlyList<((int X, int Y, int Size) Tile, RgbaImage Image)> parts, int feather = 96)
    {
        int w = baseImage.Width, h = baseImage.Height;
        var acc = new double[w * h * 3]; var wsum = new double[w * h];
        foreach (var ((x0, y0, t), im) in parts)
        {
            var src = im.Width == t && im.Height == t ? im : Lanczos(im, t, t);
            for (int y = 0; y < t; y++)
            {
                double wy = Ramp(y, t, feather, y0 == 0, y0 + t >= h);
                for (int x = 0; x < t; x++)
                {
                    double wt = wy * Ramp(x, t, feather, x0 == 0, x0 + t >= w);
                    int d = (y0 + y) * w + x0 + x, si = (y * t + x) * 4;
                    acc[d * 3] += src.Pixels[si] * wt; acc[d * 3 + 1] += src.Pixels[si + 1] * wt; acc[d * 3 + 2] += src.Pixels[si + 2] * wt; wsum[d] += wt;
                }
            }
        }
        var px = (byte[])baseImage.Pixels.Clone();
        for (int d = 0; d < w * h; d++)
        {
            if (wsum[d] <= 0) continue;
            for (int c = 0; c < 3; c++) px[d * 4 + c] = (byte)Math.Clamp(Math.Round(acc[d * 3 + c] / wsum[d]), 0, 255);
            px[d * 4 + 3] = 255;
        }
        return new RgbaImage(w, h, px, baseImage.Premultiplied);
    }

    // Poids de fondu : plein au centre, rampe sur les bords (sauf au bord de l'image, où il n'y a pas de voisin).
    static double Ramp(int i, int t, int f, bool startEdge, bool endEdge)
    {
        double a = startEdge ? 1 : Math.Min(1, (i + 1) / (double)f), b = endEdge ? 1 : Math.Min(1, (t - i) / (double)f);
        return Math.Max(1e-3, Math.Min(a, b));
    }
}
