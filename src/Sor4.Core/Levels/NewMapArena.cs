using System.Text;
using Sor4.Core.Formats;
using Sor4.Core.Textures;

namespace Sor4.Core.Levels;

/// <summary>
/// Arènes de Survie créées : une carte neuve (image dessinée, IA, image de l'utilisateur ou décors du jeu assemblés),
/// ajoutée à un lieu de la Survie du jeu. Le jeu y lance ses vagues comme dans ses propres arènes.
///
/// Le niveau reprend la logique de l'arène d'origine du lieu (départ, points d'apparition des vagues, portail et bonus
/// de fin de niveau), recalée sur le sol de la nouvelle carte. Les pièges propres à la carte d'origine (tapis, presses,
/// jets…) ne sont pas repris : ils sont dessinés sur l'ancienne carte. Les pièges et objets choisis dans l'éditeur
/// (vapeur, lave, armes au sol) sont posés à la place.
/// </summary>
public static partial class NewMapBuilder
{
    /// <summary>Largeur d'une arène : l'écran (23,5 unités) et un peu de marge pour que la caméra bouge à peine.</summary>
    public const int ArenaMinWidthPx = 2900, ArenaMaxWidthPx = 3600, ArenaDefaultWidthPx = 3200;
    /// <summary>Marge entre le bord de l'image et le sol praticable : on reste dans ce que montre la caméra.</summary>
    public const double ArenaInset = 2.9;

    /// <summary>Centre de l'arène (unités).</summary>
    public static double ArenaCenter(NewMapSpec s) => (Left + Right(s)) / 2;

    /// <summary>Spécification d'une arène neuve : une seule « étape » qui porte les pièges, les objets au sol et la lumière.</summary>
    public static NewMapSpec NewArena(string biome) => new()
    {
        Arena = biome, Source = NewMapSpec.SourceDrawn, WidthPx = ArenaDefaultWidthPx, HeightPx = MapImage.StandardHeight,
        FloorBottomPx = 30, FloorTopPx = 420,
        Stops = new() { new MapStop { Position = 0.5 } },   // pas d'ennemis : ce sont les vagues de la Survie
    };

    /// <summary>
    /// Met une image à la taille d'une arène : hauteur standard, largeur entre <see cref="ArenaMinWidthPx"/> et
    /// <see cref="ArenaMaxWidthPx"/>. Trop large : on garde le milieu. Trop étroite : agrandie, le haut est coupé (le sol reste).
    /// </summary>
    public static RgbaImage FitArena(RgbaImage src) => FitArena(src, out _);

    /// <summary><paramref name="floorScale"/> : facteur appliqué aux hauteurs mesurées depuis le bas (sol) de l'image mise à la hauteur standard.</summary>
    public static RgbaImage FitArena(RgbaImage src, out double floorScale)
    {
        floorScale = 1;
        var img = MapImage.FitHeight(src, MapImage.StandardHeight, 1, 40000);
        if (img.Width < ArenaMinWidthPx)
        {
            int h = (int)Math.Ceiling(MapImage.StandardHeight * ArenaMinWidthPx / (double)img.Width);
            floorScale = h / (double)MapImage.StandardHeight;
            var big = MapImage.FitHeight(src, h, 1, 40000);
            return Crop(big, Math.Max(0, (big.Width - ArenaMinWidthPx) / 2), big.Height - MapImage.StandardHeight, ArenaMinWidthPx, MapImage.StandardHeight);
        }
        if (img.Width > ArenaMaxWidthPx) return Crop(img, (img.Width - ArenaMaxWidthPx) / 2, 0, ArenaMaxWidthPx, img.Height);
        return img;
    }

    private static RgbaImage Crop(RgbaImage src, int x0, int y0, int w, int h)
    {
        w = Math.Min(w, src.Width - x0); h = Math.Min(h, src.Height - y0);
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++) Buffer.BlockCopy(src.Pixels, ((y0 + y) * src.Width + x0) * 4, px, y * w * 4, w * 4);
        return new RgbaImage(w, h, px, src.Premultiplied);
    }

    /// <summary>
    /// Pièges utilisables dans une arène : ceux de la Survie du jeu (lave). Vérifié en jeu : les jets de vapeur du niveau 5
    /// de l'Histoire ne s'affichent pas en Survie.
    /// </summary>
    public static bool TrapWorksInArena(TrapKind t) =>
        t == TrapKind.None || MapEffects.TrapKinds.Any(k => k.Value == t && k.Level.StartsWith("levels/survival/", StringComparison.Ordinal));

    public static void ValidateArena(NewMapSpec s)
    {
        if (!TrapWorksInArena(s.Stops.FirstOrDefault()?.Trap ?? TrapKind.None))
            throw new InvalidDataException("Ce piège ne fonctionne pas en Survie : choisissez les jets de lave ou aucun piège.");
        if (string.IsNullOrEmpty(s.Arena)) throw new InvalidDataException("Choisissez le lieu de la Survie où ajouter l'arène.");
        if (s.WidthPx < ArenaMinWidthPx || s.WidthPx > ArenaMaxWidthPx)
            throw new InvalidDataException($"Une arène fait entre {ArenaMinWidthPx:N0} et {ArenaMaxWidthPx:N0} pixels de large.");
        if (s.HeightPx < 1320 || s.HeightPx > 4096) throw new InvalidDataException("La carte doit faire entre 1 320 et 4 096 pixels de haut.");
        if (s.FloorBottomPx < 0 || s.FloorTopPx - s.FloorBottomPx < 150 || s.FloorTopPx > s.HeightPx)
            throw new InvalidDataException("Le sol doit faire au moins 150 pixels de haut, à l'intérieur de l'image.");
        if (s.Stops.Count != 1) throw new InvalidDataException("Une arène a une seule zone de combat.");
    }

    /// <summary>Arène d'origine qui sert de modèle au lieu (la première listée dans la Survie du jeu).</summary>
    public static string ArenaTemplate(Bigfile bf, string biome)
    {
        var cfg = bf.Find(Survival.SurvivalConfig.Type, Survival.SurvivalConfig.Name) ?? throw new InvalidDataException("Réglages de la Survie introuvables dans le jeu.");
        foreach (var b in ProtoMessage.Parse(cfg.Payload).GetAll(Survival.SurvivalConfig.FBiome).Select(f => f.AsMessage()).OfType<ProtoMessage>())
        {
            if (b.Get(4)?.String != biome) continue;
            var path = b.GetMessage(1)?.GetMessage(1)?.Get(1)?.String;
            if (path != null && bf.Find("LevelData", path) != null) return path;
        }
        throw new InvalidDataException("Lieu de Survie introuvable dans le jeu : " + biome);
    }

    /// <summary>Rectangle englobant du sol praticable d'un décor du jeu (unités).</summary>
    public static (double X0, double X1, double Y0, double Y1) WalkBounds(ProtoMessage decor)
    {
        double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue;
        // Histoire : objet « walkable » en tête, zones en enfants. Survie : objet « zone » avec un enfant « walkable ».
        void Visit(ProtoMessage obj, bool inWalk)
        {
            bool walk = inWalk || string.Equals(obj.Get(1)?.String, "walkable", StringComparison.OrdinalIgnoreCase);
            if (walk && obj.GetMessage(14) is { } zone && (zone.Get(1)?.Varint ?? 0) == 0)   // 0 = sol ; trous et pentes ignorés
                foreach (var p in zone.GetMessage(2)?.GetAll(1).Select(f => f.AsMessage()).OfType<ProtoMessage>() ?? Enumerable.Empty<ProtoMessage>())
                {
                    double x = FixOf(p.GetMessage(1)), y = FixOf(p.GetMessage(2));
                    x0 = Math.Min(x0, x); x1 = Math.Max(x1, x); y0 = Math.Min(y0, y); y1 = Math.Max(y1, y);
                }
            foreach (var c in obj.GetAll(5).Select(f => f.AsMessage()).OfType<ProtoMessage>()) Visit(c, walk);
        }
        foreach (var top in decor.GetAll(8).Select(f => f.AsMessage()).OfType<ProtoMessage>()) Visit(top, false);
        if (x0 >= x1 || y0 >= y1) throw new InvalidDataException("Sol de l'arène d'origine illisible.");
        return (x0, x1, y0, y1);
    }

    private static double FixOf(ProtoMessage? m) => m?.Get(1) is { } f ? unchecked((long)f.Varint) / 65536.0 : 0;

    /// <summary>Sol praticable de l'arène neuve (unités) : le rectangle du décor écrit par <see cref="BuildDecor"/>.</summary>
    public static (double X0, double X1, double Y0, double Y1) ArenaWalk(NewMapSpec s) =>
        (Left + ArenaInset, Right(s) - ArenaInset, Bottom + s.FloorBottomPx / PxPerUnit, Bottom + s.FloorTopPx / PxPerUnit);

    /// <summary>
    /// LevelData de l'arène : le groupe de départ de l'arène d'origine (départ, apparitions, portail, bonus), recalé
    /// proportionnellement de l'ancien sol vers le nouveau, plus les pièges et objets au sol choisis.
    /// </summary>
    public static BigfileEntry BuildArenaLevel(Bigfile bf, string id, string levelPath, NewMapSpec s)
    {
        var tpl = ProtoMessage.Parse(bf.Find("LevelData", ArenaTemplate(bf, s.Arena!))!.Payload);
        string decorPath = tpl.GetMessage(1)?.Get(1)?.String ?? throw new InvalidDataException("Décor de l'arène d'origine introuvable.");
        var oldWalk = WalkBounds(ProtoMessage.Parse((bf.Find("DecorData", decorPath) ?? throw new InvalidDataException("Décor introuvable : " + decorPath)).Payload));
        var newWalk = ArenaWalk(s);
        double kx = (newWalk.X1 - newWalk.X0) / (oldWalk.X1 - oldWalk.X0), ky = (newWalk.Y1 - newWalk.Y0) / (oldWalk.Y1 - oldWalk.Y0);
        (double, double) Map(double x, double y) => (newWalk.X0 + (x - oldWalk.X0) * kx, newWalk.Y0 + (y - oldWalk.Y0) * ky);

        var m = new ProtoMessage();
        foreach (var f in tpl.Fields.Where(f => f.Number != 101)) m.Fields.Add(f);
        SetMessage(m, 1, Ref(DecorPath(id)));
        // Le groupe de départ (« Init ») : le premier. Les autres groupes sont les pièges de la carte d'origine.
        var initSec = Copy(tpl.GetAll(101).Select(f => f.AsMessage()).OfType<ProtoMessage>().First());
        var group = initSec.GetMessage(13)!;
        var nodes = group.GetAll(6).Select(f => f.AsMessage()).OfType<ProtoMessage>().ToList();
        foreach (var f in group.GetAll(6).ToList()) group.Remove(f);
        foreach (var n in nodes)
        {
            if (n.GetMessage(2) is { } pos)
            {
                var (x, y) = Map(FixOf(pos.GetMessage(1)), FixOf(pos.GetMessage(2)));
                SetMessage(n, 2, Vec(x, y));
            }
            group.Fields.Add(ProtoField.CreateMessage(6, n));
        }
        foreach (var n in MapEffects.PlacedNodes(bf, s, s.Stops[0])) group.Fields.Add(ProtoField.CreateMessage(6, n));   // comme dans les niveaux
        SetMessage(initSec, 13, group);
        m.Fields.Add(ProtoField.CreateMessage(101, initSec));
        var ordered = new ProtoMessage();
        foreach (var f in m.Fields.OrderBy(f => f.Number)) ordered.Fields.Add(f);
        LevelSubtypesFirst(ordered);
        return new BigfileEntry("LevelData", levelPath, ordered.ToBytes());
    }

    /// <summary>Écrit une arène de Survie (image, décor, niveau) et ses dépendances dans le cache du jeu.</summary>
    public static List<BigfileEntry> WriteArena(Bigfile bf, string id, string levelPath, NewMapSpec spec)
    {
        var s = spec.Clone();
        if (s.Seed == 0) s.Seed = StableHash(id);
        ValidateArena(s);
        foreach (var (name, type) in MapEffects.PlacedDeps(s))
            if (bf.Find(type, name) == null) throw new InvalidDataException(type == "HazardData"
                ? "Piège absent de votre jeu (il vient peut-être d'un contenu téléchargeable) : " + name
                : "Objet à ramasser absent du jeu : " + name);
        string tplPath = ArenaTemplate(bf, s.Arena!);
        var entries = new List<BigfileEntry> { BuildSprite(bf, id, s), BuildDecor(bf, id, s), BuildArenaLevel(bf, id, levelPath, s) };
        foreach (var entry in entries)
        {
            int i = bf.Entries.FindIndex(e => e.TypeName == entry.TypeName && e.Name == entry.Name);
            if (i >= 0) bf.Entries[i] = entry; else bf.Entries.Add(entry);
        }
        // Dépendances : celles de l'arène d'origine (objets, personnages), sauf son décor, remplacé par le neuf.
        var oldDecor = ProtoMessage.Parse(bf.Find("LevelData", tplPath)!.Payload).GetMessage(1)?.Get(1)?.String;
        var levelDeps = DepsOf(bf, tplPath, "LevelData").Where(d => d.Name != oldDecor)
            .Prepend((DecorPath(id), "DecorData"))
            .Concat(MapEffects.PlacedDeps(s))
            .Distinct().ToList();
        RegisterDependencies(bf, new (string, string, IEnumerable<(string, string)>)[]
        {
            (SpritePath(id), "SpriteData", Tiles(s.WidthPx, s.HeightPx).Select(t => (TextureName(id, t.Index), "TextureProxy"))),
            (DecorPath(id), "DecorData", MapEffects.DecorObjects(bf, s).Deps.Prepend((SpritePath(id), "SpriteData"))),
            (levelPath, "LevelData", levelDeps),
        });
        return entries;
    }
}
