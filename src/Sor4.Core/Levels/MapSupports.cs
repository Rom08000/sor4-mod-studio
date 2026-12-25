using Sor4.Core.Textures;

namespace Sor4.Core.Levels;

/// <summary>
/// Supports des flammes dessinés par le logiciel (applique de torche, chandelier, brasero en tonneau) et placement
/// automatique des flammes. Le support est peint dans l'image de la carte au moment de créer ses textures, au pixel
/// où le jeu pose la flamme : l'alignement est donc toujours exact, quelle que soit l'image (dessinée, IA, décor prêt).
/// </summary>
public static class MapSupports
{
    /// <summary>
    /// Facteur appliqué à l'échelle d'origine de la flamme du jeu (champ 11.3, deux flottants : torche 0,2 × 0,1,
    /// bougie 0,08, feu de tonneau 1 à 3 selon le tonneau), pour qu'elle corresponde au support dessiné.
    /// Le feu est ramené à l'échelle 1 (celle du tonneau ordinaire).
    /// </summary>
    public static float FlameFactor(string kind, float originalX) => kind switch
    {
        "feu" => originalX > 0 ? 1f / originalX : 1f,
        "torche" => 1.2f,
        _ => 1f,
    };

    /// <summary>Hauteur du pied de la flamme au-dessus du bord haut du sol, et écart entre deux supports (pixels).</summary>
    private static (int Above, int Step) Layout(string kind) => kind switch
    {
        "bougie" => (175, 1900),   // chandelier posé au fond du sol
        "feu" => (120, 2300),      // tonneau posé au fond du sol
        _ => (340, 1400),          // applique au mur du fond, à hauteur de tête
    };

    /// <summary>Flammes à poser : celles placées à la main, plus celles du placement automatique (avec support dessiné).</summary>
    public static List<MapLight> Effective(NewMapSpec s)
    {
        var all = new List<MapLight>();
        foreach (var l in s.Lights)
        {
            all.Add(l.Clone());
            // Chandelier dessiné : la flamme placée est celle du centre, les deux autres bougies sont plus bas.
            if (l.Support && l.Kind == "bougie")
                foreach (int dx in new[] { -34, 34 }) all.Add(new MapLight { Kind = "bougie", XPx = l.XPx + dx, YPx = l.YPx - 22, Auto = true });
        }
        if (string.IsNullOrEmpty(s.AutoLights) || !MapEffects.LightKinds.Any(k => k.Key == s.AutoLights)) return all;
        var (above, step) = Layout(s.AutoLights);
        int margin = 700, usable = s.WidthPx - 2 * margin;
        if (usable < 0) return all;
        int n = Math.Max(1, usable / step + 1);
        double gap = n == 1 ? 0 : usable / (double)(n - 1);
        int y = Math.Clamp(s.FloorTopPx + above, 0, s.HeightPx - 60);
        for (int i = 0; i < n && all.Count < 60; i++)
        {
            int x = (int)Math.Round(margin + i * gap);
            if (s.AutoLights == "bougie")
                foreach (int dx in new[] { -34, 0, 34 })
                    all.Add(new MapLight { Kind = "bougie", XPx = x + dx, YPx = y + (dx == 0 ? 22 : 0), Support = dx == 0, Auto = true });
            else all.Add(new MapLight { Kind = s.AutoLights, XPx = x, YPx = y, Support = true, Auto = true });
        }
        return all;
    }

    /// <summary>Copie de l'image avec les supports dessinés (rien à faire s'il n'y en a aucun).</summary>
    public static RgbaImage Paint(RgbaImage image, NewMapSpec s)
    {
        var lights = Effective(s).Where(l => l.Support).ToList();
        var doors = MapEffects.DoorwaysPx(s);
        var gates = MapEffects.GatesPx(s);
        if (lights.Count == 0 && doors.Count == 0 && gates.Count == 0) return image;
        var src = image.Premultiplied ? Unpremultiply(image) : image;
        var c = new Canvas(src.Width, src.Height, (byte[])src.Pixels.Clone());
        // Entrées d'abord : les supports des flammes, posés au bord du sol, restent devant le mur.
        int doorFoot = src.Height - (s.FloorTopPx - (int)Math.Round(MapEffects.DoorBackOffset * NewMapBuilder.PxPerUnit));
        foreach (int x in doors) Doorway(c, x, doorFoot);
        int gateFoot = src.Height - (s.FloorTopPx - (int)Math.Round(MapEffects.GateBackOffset * NewMapBuilder.PxPerUnit));
        foreach (int x in gates) Cell(c, x, gateFoot, c.Mean(x - 375, gateFoot - 820, 920, 820));
        foreach (var l in lights)
        {
            double x = l.XPx, y = src.Height - l.YPx; // pied de la flamme, origine en haut
            switch (l.Kind)
            {
                case "bougie": Candelabra(c, x, y + 22); break; // y = bougie centrale, plus haute
                case "feu": Barrel(c, x, y); break;
                default: Sconce(c, x, y); break;
            }
        }
        return new RgbaImage(src.Width, src.Height, c.Px, premultiplied: false);
    }

    private static RgbaImage Unpremultiply(RgbaImage img)
    {
        var p = (byte[])img.Pixels.Clone();
        for (int i = 0; i < p.Length; i += 4)
        {
            int a = p[i + 3];
            if (a is 0 or 255) continue;
            for (int k = 0; k < 3; k++) p[i + k] = (byte)Math.Min(255, p[i + k] * 255 / a);
        }
        return new RgbaImage(img.Width, img.Height, p, premultiplied: false);
    }

    // ---------- Dessins (style des décors : contour à l'encre, éclairage par la gauche, lueur chaude) ----------

    private static readonly (byte R, byte G, byte B) Ink = (24, 18, 22), Iron = (58, 56, 64), IronLight = (104, 100, 112),
        Wood = (92, 58, 34), WoodLight = (138, 92, 54), Brass = (150, 112, 46), BrassLight = (214, 172, 88),
        Wax = (226, 214, 186), Rust = (118, 64, 40), RustLight = (164, 96, 58), Ember = (255, 150, 50);

    /// <summary>Applique murale : platine, bras, coupe en fer, manche en bois dont le haut porte la flamme.</summary>
    private static void Sconce(Canvas c, double x, double y)
    {
        const double k = 1.35; // à l'échelle des personnages (environ 350 px de haut)
        double X(double d) => x + d * k;
        double Y(double d) => y + d * k;
        c.Glow(x, Y(-30), 210, Ember, 0.34);
        c.Shadow(Box(X(-15) + 7, Y(20) + 6, 30 * k, 104 * k, 8 * k), 0.30);    // ombre portée sur le mur
        c.Shape(Box(X(-15), Y(20), 30 * k, 104 * k, 8 * k), Iron, IronLight);    // platine fixée au mur, derrière la coupe
        c.Shape(Ellipse(x, Y(30), 3.5 * k, 3.5 * k), IronLight, IronLight, ink: false);
        c.Shape(Ellipse(x, Y(112), 3.5 * k, 3.5 * k), IronLight, IronLight, ink: false);
        c.Shape(Box(X(-5), Y(60), 10 * k, 36 * k, 3 * k), Iron, IronLight);      // bras
        c.Shape(Box(X(-7), Y(-4), 14 * k, 70 * k, 3 * k), Wood, WoodLight);      // manche de la torche (dans la coupe)
        c.Shape(Box(X(-9), Y(-6), 18 * k, 12 * k, 4 * k), (60, 40, 30), (90, 62, 44)); // tête enroulée (noircie)
        c.Shape(Bowl(x, Y(46), 26 * k, 26 * k), Iron, IronLight);                // coupe
        c.Shape(Box(X(-28), Y(42), 56 * k, 8 * k, 3 * k), Iron, IronLight);      // rebord
    }

    /// <summary>Chandelier en laiton à trois branches posé au sol, bougies blanches.</summary>
    private static void Candelabra(Canvas c, double x, double y)
    {
        // y = pied des flammes des bougies latérales.
        c.Glow(x, y - 10, 130, Ember, 0.26);
        c.Shadow(Ellipse(x + 14, y + 180, 46, 9), 0.35);                   // ombre au sol
        c.Shape(Ellipse(x, y + 176, 34, 9), Brass, BrassLight);            // socle
        c.Shape(Box(x - 6, y + 66, 12, 112, 4), Brass, BrassLight);        // tige
        c.Shape(Ellipse(x, y + 112, 12, 7), Brass, BrassLight);            // nœud
        c.Shape(Box(x - 38, y + 60, 76, 9, 4), Brass, BrassLight);         // bras
        foreach (double dx in new[] { -34.0, 34.0 })
        {
            c.Shape(Box(x + dx - 4, y + 44, 8, 22, 3), Brass, BrassLight);
            c.Shape(Ellipse(x + dx, y + 42, 11, 4), Brass, BrassLight);   // coupelle
            c.Shape(Box(x + dx - 6, y, 12, 42, 3), Wax, (250, 244, 228));  // bougie
        }
        c.Shape(Box(x - 4, y + 22, 8, 42, 3), Brass, BrassLight);
        c.Shape(Ellipse(x, y + 20, 11, 4), Brass, BrassLight);
        c.Shape(Box(x - 6, y - 22, 12, 42, 3), Wax, (250, 244, 228));      // bougie centrale (plus haute)
    }

    /// <summary>Brasero : tonneau métallique rouillé, cerclé, braises au bord.</summary>
    private static void Barrel(Canvas c, double x, double y)
    {
        c.Glow(x, y - 40, 230, Ember, 0.34);
        c.Shadow(Ellipse(x + 22, y + 128, 70, 13), 0.4);                   // ombre au sol
        c.Shape(Box(x - 52, y + 2, 104, 128, 14), Rust, RustLight);        // fût
        foreach (double hy in new[] { 22.0, 64.0, 106.0 })
            c.Shape(Box(x - 55, y + hy, 110, 9, 4), Iron, IronLight);      // cerclages
        c.Shape(Ellipse(x, y + 4, 52, 10), (40, 22, 18), (70, 40, 30));    // ouverture
        c.Shape(Ellipse(x, y + 4, 40, 6), Ember, (255, 214, 120), ink: false); // braises
    }

    private static readonly (byte R, byte G, byte B) Wall = (66, 64, 74), WallLight = (132, 128, 138), Brick = (104, 52, 42), BrickLight = (156, 84, 62),
        Frame = (48, 44, 50), FrameLight = (96, 90, 98), Dark = (10, 9, 12), DarkLight = (34, 30, 38);

    /// <summary>
    /// Entrée de service pour la porte défoncée : pan de mur en briques avec corniche, encadrement et ouverture sombre,
    /// applique allumée au-dessus. La porte du jeu (vue de biais, gonds à gauche, ouverte vers le joueur) a été mesurée en jeu :
    /// gond à 42 px à gauche de son point d'ancrage, de 87 à 561 px au-dessus de lui (mesures en jeu, chantier, 0.2.1) ; l'ouverture part donc de là vers la droite.
    /// <paramref name="x"/>, <paramref name="foot"/> : point d'ancrage de la porte dans l'image (origine en haut).
    /// </summary>
    private static void Doorway(Canvas c, double x, double foot)
    {
        double hinge = x - 42, sill = foot - 87, openW = 240, openH = 480, top = sill - openH;
        double wl = hinge - 190, wr = hinge + openW + 190, wt = top - 230;
        c.Shadow(Box(wl + 14, sill - 6, wr - wl, 26, 10), 0.35);                         // ombre au pied du mur
        c.Shape(Box(wl, wt, wr - wl, sill - wt, 4), Brick, BrickLight);                   // pan de mur
        for (double by = wt + 46; by < sill - 30; by += 46)                               // joints des briques (encre légère)
        {
            c.Shade(Box(wl + 6, by, wr - wl - 12, 3, 1), 0.45);
            double off = ((int)((by - wt) / 46) % 2) * 45;
            for (double bx = wl + 20 + off; bx < wr - 20; bx += 90) c.Shade(Box(bx, by - 43, 3, 43, 1), 0.35);
        }
        c.Shape(Box(wl - 24, wt - 34, wr - wl + 48, 40, 4), Wall, WallLight);              // corniche
        c.Shape(Box(wl - 10, sill - 34, wr - wl + 20, 34, 3), Wall, WallLight);            // soubassement
        c.Shape(Box(hinge - 26, top - 30, openW + 52, openH + 30, 3), Frame, FrameLight);  // encadrement
        c.Shape(Box(hinge, top, openW, openH, 2), Dark, DarkLight, ink: false);            // ouverture sombre (couloir)
        c.Shape(Box(hinge - 40, sill - 14, openW + 80, 16, 3), Wall, WallLight);           // seuil
        double lx = hinge + openW / 2, ly = top - 120;                                     // applique au-dessus de l'entrée
        c.Glow(lx, ly + 30, 260, (255, 196, 110), 0.30);
        c.Shape(Box(lx - 34, ly - 16, 68, 14, 4), Frame, FrameLight);
        c.Shape(Bowl(lx, ly, 30, 30), (230, 190, 110), (255, 236, 180));
    }

    private static readonly (byte R, byte G, byte B) Inside = (16, 18, 24), InsideLight = (46, 50, 60);

    /// <summary>
    /// Cellule pour la grille qui s'ouvre : mur en parpaings, encadrement d'acier, intérieur sombre avec un sol et un néon.
    /// La grille du jeu (526 × 556 px, vue de face) a son point d'ancrage 72 px à gauche de son centre et à son pied
    /// (pivot du sprite 0,72 ; 2,745 unités, confirmé en jeu sur le chantier, 0.2.2) : elle va de x − 191 à x + 335.
    /// </summary>
    private static void Cell(Canvas c, double x, double foot, (double R, double G, double B) scene)
    {
        // Parpaings teintés par le décor environnant (moyenne assombrie), pour ne pas trancher sur une scène sombre ou colorée.
        static byte Mix(double grey, double sc, double k) => (byte)Math.Clamp(grey * (1 - k) + sc * k, 0, 255);
        var Block = (Mix(70, scene.R * 0.8, 0.45), Mix(74, scene.G * 0.8, 0.45), Mix(84, scene.B * 0.8, 0.45));
        var BlockLight = (Mix(120, scene.R * 1.1, 0.45), Mix(126, scene.G * 1.1, 0.45), Mix(138, scene.B * 1.1, 0.45));
        double ol = x - 205, or = x + 349, top = foot - 575, sill = foot + 4;
        double wl = ol - 170, wr = or + 170, wt = top - 210;
        c.Shadow(Box(wl + 14, sill - 6, wr - wl, 26, 10), 0.35);
        c.Shape(Box(wl, wt, wr - wl, sill - wt, 4), Block, BlockLight);                   // mur
        for (double by = wt + 60; by < sill - 30; by += 60)                               // joints des parpaings
        {
            c.Shade(Box(wl + 6, by, wr - wl - 12, 3, 1), 0.4);
            double off = ((int)((by - wt) / 60) % 2) * 80;
            for (double bx = wl + 30 + off; bx < wr - 20; bx += 160) c.Shade(Box(bx, by - 57, 3, 57, 1), 0.3);
        }
        c.Shape(Box(wl - 20, wt - 30, wr - wl + 40, 36, 4), Wall, WallLight);              // chaperon
        c.Shape(Box(ol - 30, top - 30, or - ol + 60, sill - top + 30, 3), Frame, FrameLight); // encadrement d'acier
        c.Shape(Box(ol, top, or - ol, sill - top, 2), Inside, InsideLight, ink: false);   // intérieur de la cellule
        c.Shape(Box(ol, sill - 70, or - ol, 70, 1), (40, 38, 42), (70, 66, 70), ink: false); // sol de la cellule
        c.Shade(Box(ol, top, or - ol, 40, 1), 0.5);                                       // ombre sous le linteau
        double nx = (ol + or) / 2;                                                        // néon au plafond de la cellule
        c.Glow(nx, top + 70, 240, (170, 210, 255), 0.22);
        c.Shape(Box(nx - 70, top + 52, 140, 10, 4), (190, 220, 240), (240, 250, 255));
        c.Shape(Box(ol - 40, sill - 14, or - ol + 80, 16, 3), Wall, WallLight);           // seuil
    }

    // ---------- Petit moteur de dessin anticrénelé ----------

    /// <summary>Forme : test « dedans » avec une marge (pour le contour à l'encre) et rectangle englobant.</summary>
    private sealed record Form(Func<double, double, double, bool> Inside, double X0, double Y0, double X1, double Y1);

    private static Form Box(double x, double y, double w, double h, double r) => new((px, py, m) =>
    {
        double x0 = x - m, y0 = y - m, x1 = x + w + m, y1 = y + h + m, rr = r + m;
        if (px < x0 || px > x1 || py < y0 || py > y1) return false;
        double cx = Math.Clamp(px, x0 + rr, x1 - rr), cy = Math.Clamp(py, y0 + rr, y1 - rr);
        return (px - cx) * (px - cx) + (py - cy) * (py - cy) <= rr * rr;
    }, x, y, x + w, y + h);

    private static Form Ellipse(double cx, double cy, double rx, double ry) => new((px, py, m) =>
    {
        double a = rx + m, b = ry + m, dx = (px - cx) / a, dy = (py - cy) / b;
        return dx * dx + dy * dy <= 1;
    }, cx - rx, cy - ry, cx + rx, cy + ry);

    /// <summary>Coupe : demi-ellipse vers le bas, ouverte en haut.</summary>
    private static Form Bowl(double cx, double topY, double rx, double depth) => new((px, py, m) =>
    {
        if (py < topY - m) return false;
        double a = rx + m, b = depth + m, dx = (px - cx) / a, dy = (py - topY) / b;
        return dx * dx + dy * dy <= 1;
    }, cx - rx, topY, cx + rx, topY + depth);

    private sealed class Canvas(int w, int h, byte[] px)
    {
        public byte[] Px { get; } = px;
        private const double Outline = 2.6;

        public void Shape(Form f, (byte R, byte G, byte B) dark, (byte R, byte G, byte B) light, bool ink = true)
        {
            double m = ink ? Outline : 0;
            if (ink) Fill(f, m, (_, _, _, _) => Ink);
            Fill(f, 0, (u, v, x, y) =>
            {
                // Éclairage par la gauche et le haut, comme les décors du jeu, grain léger et hachures à l'encre côté ombre.
                double t = Math.Clamp(1 - u * 0.85 - v * 0.25, 0, 1);
                double grain = (Hash(x, y) - 0.5) * 14;
                if (t < 0.35 && (x + y) % 6 == 0) t = Math.Max(0, t - 0.45);
                return (Clip(dark.R + (light.R - dark.R) * t + grain), Clip(dark.G + (light.G - dark.G) * t + grain), Clip(dark.B + (light.B - dark.B) * t + grain));
            });
        }

        /// <summary>Couleur moyenne d'une zone (bornée à l'image).</summary>
        public (double R, double G, double B) Mean(double x, double y, double ww, double hh)
        {
            int x0 = Math.Max(0, (int)x), x1 = Math.Min(w, (int)(x + ww)), y0 = Math.Max(0, (int)y), y1 = Math.Min(h, (int)(y + hh));
            double r = 0, g = 0, b = 0; long n = 0;
            for (int yy = y0; yy < y1; yy += 4)
                for (int xx = x0; xx < x1; xx += 4) { int i = (yy * w + xx) * 4; r += Px[i]; g += Px[i + 1]; b += Px[i + 2]; n++; }
            return n == 0 ? (90, 90, 100) : (r / n, g / n, b / n);
        }

        /// <summary>Trait d'ombre anticrénelé (joints, rainures) : assombrit sans contour.</summary>
        public void Shade(Form f, double strength) => Fill(f, 0, (_, _, x, y) =>
        {
            int i = (y * w + x) * 4;
            return ((byte)(Px[i] * (1 - strength)), (byte)(Px[i + 1] * (1 - strength)), (byte)(Px[i + 2] * (1 - strength)));
        });

        /// <summary>Ombre douce (assombrissement) posée sous ou derrière un objet.</summary>
        public void Shadow(Form f, double strength)
        {
            int x0 = Math.Max(0, (int)f.X0 - 2), x1 = Math.Min(w - 1, (int)f.X1 + 2), y0 = Math.Max(0, (int)f.Y0 - 2), y1 = Math.Min(h - 1, (int)f.Y1 + 2);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                    if (f.Inside(x + 0.5, y + 0.5, 0))
                    {
                        int i = (y * w + x) * 4;
                        for (int c = 0; c < 3; c++) Px[i + c] = (byte)(Px[i + c] * (1 - strength));
                    }
        }

        private static byte Clip(double v) => (byte)Math.Clamp(Math.Round(v), 0, 255);
        private static double Hash(int x, int y) { uint n = (uint)(x * 374761393 + y * 668265263); n = (n ^ (n >> 13)) * 1274126177; return (n & 0xFFFF) / 65535.0; }

        private void Fill(Form f, double m, Func<double, double, int, int, (byte R, byte G, byte B)> color)
        {
            int x0 = Math.Max(0, (int)Math.Floor(f.X0 - m - 1)), x1 = Math.Min(w - 1, (int)Math.Ceiling(f.X1 + m + 1));
            int y0 = Math.Max(0, (int)Math.Floor(f.Y0 - m - 1)), y1 = Math.Min(h - 1, (int)Math.Ceiling(f.Y1 + m + 1));
            double bw = Math.Max(1, f.X1 - f.X0), bh = Math.Max(1, f.Y1 - f.Y0);
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    int hit = 0;
                    for (int sy = 0; sy < 3; sy++)
                        for (int sx = 0; sx < 3; sx++)
                            if (f.Inside(x + (sx + 0.5) / 3, y + (sy + 0.5) / 3, m)) hit++;
                    if (hit == 0) continue;
                    var (r, g, b) = color((x - f.X0) / bw, (y - f.Y0) / bh, x, y);
                    Blend(x, y, r, g, b, hit / 9.0);
                }
        }

        /// <summary>Lueur chaude autour de la flamme (éclaircissement additif qui décroît avec la distance).</summary>
        public void Glow(double cx, double cy, double radius, (byte R, byte G, byte B) col, double strength)
        {
            int x0 = Math.Max(0, (int)(cx - radius)), x1 = Math.Min(w - 1, (int)(cx + radius));
            int y0 = Math.Max(0, (int)(cy - radius)), y1 = Math.Min(h - 1, (int)(cy + radius));
            for (int y = y0; y <= y1; y++)
                for (int x = x0; x <= x1; x++)
                {
                    double d = Math.Sqrt((x - cx) * (x - cx) + (y - cy) * (y - cy)) / radius;
                    if (d >= 1) continue;
                    double a = strength * (1 - d) * (1 - d);
                    int i = (y * w + x) * 4;
                    Px[i] = (byte)Math.Min(255, Px[i] + col.R * a);
                    Px[i + 1] = (byte)Math.Min(255, Px[i + 1] + col.G * a);
                    Px[i + 2] = (byte)Math.Min(255, Px[i + 2] + col.B * a);
                }
        }

        private void Blend(int x, int y, byte r, byte g, byte b, double a)
        {
            int i = (y * w + x) * 4;
            Px[i] = (byte)Math.Round(Px[i] + (r - Px[i]) * a);
            Px[i + 1] = (byte)Math.Round(Px[i + 1] + (g - Px[i + 1]) * a);
            Px[i + 2] = (byte)Math.Round(Px[i + 2] + (b - Px[i + 2]) * a);
            Px[i + 3] = (byte)Math.Max(Px[i + 3], (int)Math.Round(255 * a));
        }
    }
}
