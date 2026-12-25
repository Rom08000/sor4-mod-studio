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
    /// <summary>
    /// Description du lieu pour l'IA d'images, d'après les arènes du jeu (thème, lumière, sol) : l'arène créée garde
    /// l'ambiance du lieu où elle est jouée.
    /// </summary>
    public static string ArenaScene(string? biome) => biome switch
    {
        "survival_dojo_0" => "intérieur d'un dojo japonais traditionnel : cloisons de papier shoji, poutres de bois sombre, tatamis roulés, râteliers d'armes de bois, " +
                             "bannières de tissu rouge unies, lanternes de papier, lumière chaude de fin de journée ; sol de parquet de bois ciré",
        "survival_retro_6" => "rue d'une grande ville la nuit, façon jeu d'arcade des années 90 : façades de briques, rideaux de fer, escaliers de secours, " +
                              "tubes de néon roses et bleus en motifs géométriques (flèches, étoiles, traits), sans aucune lettre, " +
                              "gratte-ciel éclairés et ciel violet au loin ; sol de trottoir et de bitume mouillé",
        "survival_factory_1" => "intérieur d'une usine industrielle : grosses machines, cuves, tuyaux, passerelles métalliques, presses hydrauliques, " +
                                "lumière orangée et néons froids, vapeur ; sol de tôle striée et de béton taché d'huile",
        "survival_volcano_2" => "repaire au cœur d'un volcan : parois de roche noire, fissures et coulées de lave incandescente, braises qui volent, " +
                                "structures de métal rouillé, lueur rouge et orange ; sol de roche volcanique sombre et craquelée",
        "survival_gladiator_3" => "arène de combat souterraine éclairée par des projecteurs : gradins dans l'ombre, grilles de fer, piliers de pierre, " +
                                  "chaînes, bannières de tissu unies ; sol de dalles de pierre couvertes de sable",
        "survival_carrier_4" => "pont d'un porte-avions en pleine mer la nuit, sous l'orage : tour de contrôle, avions de chasse garés, caisses, " +
                                "mer agitée et éclairs au loin ; sol de métal gris avec des marquages jaunes",
        "survival_temple_5" => "temple ancien au cœur de la jungle : pierres sculptées couvertes de mousse, statues, colonnes, lianes, torches, " +
                               "végétation dense, rayons de lumière ; sol de dalles de pierre usées",
        _ => "lieu de combat de rue la nuit, néons ; sol de bitume",
    };

    /// <summary>
    /// Variantes du lieu pour l'IA (même thème, autre coin du lieu) : la première est <see cref="ArenaScene"/>. Les
    /// arènes d'un même lieu ne se ressemblent pas toutes.
    /// </summary>
    public static IReadOnlyList<string> ArenaScenes(string? biome) => biome switch
    {
        "survival_dojo_0" => new[] { ArenaScene(biome),
            "salle d'entraînement d'arts martiaux moderne en ville : sacs de frappe suspendus, mannequins de bois, miroirs, grandes baies vitrées sur la ville la nuit ; sol de tatamis bleus",
            "cour intérieure d'un temple d'arts martiaux : murs de bois laqué rouge, toits de tuiles, lanternes allumées, cerisier, cloche de bronze ; sol de dalles de pierre claire" },
        "survival_retro_6" => new[] { ArenaScene(biome),
            "toit d'un immeuble la nuit au-dessus d'une ville illuminée : château d'eau, climatiseurs, cheminées, antennes, gratte-ciel éclairés ; sol de toit goudronné avec rebord de briques",
            "ruelle sombre la nuit : murs de briques couverts de graffitis colorés sans lettres lisibles, poubelles, escaliers de secours, lampadaire, vapeur des bouches d'égout ; sol pavé mouillé" },
        "survival_factory_1" => new[] { ArenaScene(biome),
            "chaîne de montage robotisée de nuit, éclairage sombre et contrasté : bras robotiques, machines massives, tuyaux, caisses empilées, gyrophares orange, écrans et voyants lumineux, néons bleus ; sol de béton peint avec bandes de sécurité jaunes et noires",
            "fonderie : creusets de métal en fusion, cuves rougeoyantes, chaînes et crochets, étincelles, fumée ; sol de plaques d'acier noircies" },
        "survival_volcano_2" => new[] { ArenaScene(biome),
            "base secrète au bord d'un cratère à ciel ouvert : parois de roche, coursives métalliques, réservoirs, néons rouges, rivière de lave en contrebas, ciel rougeoyant chargé de cendres ; sol de grilles et de plaques d'acier",
            "flanc d'un volcan en éruption : rochers noirs, coulées et cascades de lave, cristaux d'obsidienne, vapeur, ciel nocturne embrasé ; sol de basalte noir plat" },
        "survival_gladiator_3" => new[] { ArenaScene(biome),
            "ring de combat clandestin dans un entrepôt : grillage, projecteurs, gradins vides dans l'ombre, chaînes, fûts, néons rouges, ambiance sombre et enfumée ; sol de béton taché",
            "arène romaine antique la nuit, éclairée par des braseros : colonnes, statues, voûtes, gradins de pierre, étendards de tissu unis ; sol de sable damé" },
        "survival_carrier_4" => new[] { ArenaScene(biome),
            "pont d'un porte-avions la nuit sous une pluie battante : catapultes, avions de chasse garés, projecteurs, feux de piste, ciel noir zébré d'éclairs ; sol de métal gris mouillé avec marquages jaunes",
            "pont d'un porte-avions au coucher du soleil : grand îlot de commandement couvert d'antennes et de radars tout près, avions de chasse et hélicoptère garés, caisses, mer et ciel orangé ; sol de métal gris avec marquages blancs et jaunes" },
        "survival_temple_5" => new[] { ArenaScene(biome),
            "salle intérieure d'un temple maya : bas-reliefs, braseros, statues de pierre, trésors, lumière dorée ; sol de dalles sculptées",
            "ruines dans la jungle au bord d'une cascade : escaliers de pierre, statues effondrées, racines géantes, brume, rayons de soleil ; sol de dalles moussues" },
        _ => new[] { ArenaScene(biome) },
    };

    /// <summary>
    /// Consigne ajoutée à la demande d'image quand les pièges du lieu sont repris : le décor doit leur laisser la place
    /// et les expliquer (buses aux bords, ciel pour les éclairs et les météores, lianes pour les rochers…).
    /// </summary>
    public static string ArenaHazardHint(NewMapSpec s) => !KeepsPlaceHazards(s) ? "" : s.Arena switch
    {
        "survival_gladiator_3" => "Les deux extrémités gauche et droite du sol restent dégagées, sans objet ni mur avancé : des buses de lance-flammes y sont posées.",
        "survival_carrier_4" => "Scène en plein air, ciel bien visible en haut de l'image : des éclairs tombent sur le pont.",
        "survival_volcano_2" => "Ciel ou grande ouverture visible en haut de l'image (des météores en tombent), fissures rougeoyantes dans le sol (des jets de feu en sortent).",
        "survival_temple_5" => "Lianes et grosses branches qui pendent du haut de l'image (des rochers y sont suspendus), murs sculptés percés de trous (des flèches en sortent).",
        "survival_factory_1" => "Plafond industriel avec rails et poutres en haut de l'image (des presses en descendent), sol dégagé (tapis roulants et lasers y sont posés).",
        _ => "",
    };

    public static NewMapSpec NewArena(string biome) => new()
    {
        Arena = biome, Prompt = ArenaScene(biome), Source = NewMapSpec.SourceDrawn, WidthPx = ArenaDefaultWidthPx, HeightPx = MapImage.StandardHeight,
        FloorBottomPx = 30, FloorTopPx = 420,
        Stops = new() { new MapStop { Position = 0.5 } },   // pas d'ennemis : ce sont les vagues de la Survie
    };

    /// <summary>
    /// Arène tirée au hasard dans un lieu : une des scènes du lieu (description pour l'IA), l'ambiance qu'elle appelle,
    /// 0 à 3 objets au sol d'un genre tiré au hasard, et les pièges du lieu comme dans le jeu.
    /// </summary>
    public static NewMapSpec RandomArena(string biome, Random rnd)
    {
        var s = NewArena(biome);
        var scenes = ArenaScenes(biome);
        s.Prompt = scenes[rnd.Next(scenes.Count)];
        s.Ambience = MapEffects.AmbienceFor(s.Prompt);
        var st = s.Stops[0];
        st.GroundItems = rnd.Next(0, MapEffects.MaxGroundItems + 1);
        CrateLoot[] loots = { CrateLoot.Weapons, CrateLoot.Weapons, CrateLoot.Mix, CrateLoot.Everything, CrateLoot.Apple, CrateLoot.Chicken, CrateLoot.Money };
        st.GroundLoot = loots[rnd.Next(loots.Length)];
        return s;
    }

    static readonly HashSet<string> NameLinkWords = new(StringComparer.OrdinalIgnoreCase)
        { "au", "aux", "du", "de", "des", "d'un", "d'une", "un", "une", "le", "la", "les", "l'", "et", "en", "à", "sur", "sous", "dans", "par", "avec", "bord", "cœur", "pleine", "d'arts" };

    /// <summary>
    /// Nom d'arène tiré de sa scène : le début de la description (avant « : » ou la première virgule), en 40 caractères au plus,
    /// coupé avant un complément, jamais sur un mot de liaison (« pont d'un porte-avions au coucher du soleil » donne « Pont d'un porte-avions »).
    /// </summary>
    public static string ArenaName(string scene)
    {
        string t = scene.Split(':', ';', ',')[0].Trim();
        if (t.Length > 40)
        {
            var words = t.Split(' ', StringSplitOptions.RemoveEmptyEntries).ToList();
            while (words.Count > 1 && string.Join(' ', words).Length > 40) words.RemoveAt(words.Count - 1);
            // Coupé avant le premier complément (mot de liaison précédé d'un mot plein), en gardant au moins 3 mots :
            // « pont d'un porte-avions | au coucher du » ➜ « Pont d'un porte-avions ».
            int cut = -1;
            for (int i = 3; i < words.Count && cut < 0; i++)
                if (NameLinkWords.Contains(words[i]) && !NameLinkWords.Contains(words[i - 1])) cut = i;
            if (cut > 0) words = words.Take(cut).ToList();
            while (words.Count > 2 && NameLinkWords.Contains(words[^1])) words.RemoveAt(words.Count - 1);
            t = string.Join(' ', words);
        }
        return t.Length == 0 ? "Arène" : char.ToUpperInvariant(t[0]) + t[1..];
    }

    /// <summary>
    /// Nom d'arène après un changement de scène : s'il avait été donné d'après l'ancienne scène (tel quel ou suivi d'un numéro, « Dojo 2 »),
    /// il suit la nouvelle (numéroté si <paramref name="taken"/> dit qu'il est déjà pris) ; un nom choisi par l'utilisateur est gardé.
    /// </summary>
    public static string RenameForScene(string currentName, string? oldScene, string newScene, Func<string, bool> taken)
    {
        string cur = currentName.Trim();
        if (cur.Length > 0 && !string.IsNullOrWhiteSpace(oldScene))
        {
            string old = ArenaName(oldScene);
            bool auto = cur == old || (cur.StartsWith(old + " ", StringComparison.Ordinal) && int.TryParse(cur[(old.Length + 1)..], out _));
            if (!auto) return currentName;
        }
        else if (cur.Length > 0) return currentName;
        string baseName = ArenaName(newScene);
        if (!taken(baseName)) return baseName;
        for (int i = 2; ; i++) if (!taken($"{baseName} {i}")) return $"{baseName} {i}";
    }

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
        // Parmi les arènes du lieu, celle qui a le plus de groupes d'événements (pièges tirés au hasard) : c'est elle
        // qui donne le plus de variété (gladiateurs : 3_c ; rétro : h, la seule avec boule et bonus de fin).
        string? best = null; int bestCount = -1;
        foreach (var b in ProtoMessage.Parse(cfg.Payload).GetAll(Survival.SurvivalConfig.FBiome).Select(f => f.AsMessage()).OfType<ProtoMessage>())
        {
            if (b.Get(4)?.String != biome) continue;
            foreach (var e in b.GetAll(Survival.SurvivalConfig.FBiomeLevel).Select(f => f.AsMessage()).OfType<ProtoMessage>())
            {
                var path = e.GetMessage(1)?.Get(1)?.String;
                if (path == null || bf.Find("LevelData", path) is not { } lvl) continue;
                // Score : nœuds des groupes d'événements (hors départ).
                int n = ProtoMessage.Parse(lvl.Payload).GetAll(101).Skip(1)
                    .Sum(f => f.AsMessage()?.GetMessage(13)?.GetAll(6).Count() ?? 0);
                if (n > bestCount) { best = path; bestCount = n; }
            }
        }
        if (best != null) return best;
        throw new InvalidDataException("Lieu de Survie introuvable dans le jeu : " + biome);
    }

    /// <summary>Rectangle englobant du sol praticable d'un décor du jeu (unités).</summary>
    public static (double X0, double X1, double Y0, double Y1) WalkBounds(ProtoMessage decor)
    {
        double x0 = double.MaxValue, x1 = double.MinValue, y0 = double.MaxValue, y1 = double.MinValue;
        // Histoire : objet « walkable » en tête, zones en enfants. Survie : objet « zone » avec un enfant « walkable ».
        void Visit(ProtoMessage obj, bool inWalk)
        {
            // Défis repris en Survie (lieu « rétro ») : objet « Zones » avec des enfants « Zone_n ».
            string? name = obj.Get(1)?.String;
            bool walk = inWalk || string.Equals(name, "walkable", StringComparison.OrdinalIgnoreCase) || string.Equals(name, "Zones", StringComparison.OrdinalIgnoreCase);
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

    /// <summary>
    /// Pièges du lieu repris dans l'arène. Pas au lieu rétro : son seul piège (l'alien de SOR2) est en pixels d'époque,
    /// déplacé sur un décor peint il jure avec le reste.
    /// </summary>
    public static bool KeepsPlaceHazards(NewMapSpec s) => s.GameHazards && s.Arena is not (null or "survival_retro_6");

    /// <summary>Le lieu des gladiateurs a des lance-flammes : leurs buses sont dans le décor du jeu, absent de l'arène neuve.</summary>
    public static bool ArenaHasFlameThrowers(NewMapSpec s) => KeepsPlaceHazards(s) && s.Arena == "survival_gladiator_3";

    /// <summary>Décor du jeu qui porte les buses animées des lance-flammes (objets liés aux pièges par leur nom).</summary>
    public const string FlameThrowerDecor = "decors/survival/biome_3/dcr_biome_3_c", FlameThrowerBase = "animatedsprites/sor4/fx/dlc/flamethrower_base";

    /// <summary>Écart, dans le jeu, entre la buse (au bord) et le point d'où part le feu (unités).</summary>
    public const double NozzleToFire = 0.98;

    /// <summary>
    /// Buses des lance-flammes de l'arène : 3 couloirs (fond, milieu, devant) aux deux bords du sol, comme dans les arènes
    /// des gladiateurs du jeu. Les lance-flammes y sont placés (<see cref="BuildArenaLevel"/>) et les buses y sont
    /// dessinées dans la carte (<see cref="MapSupports.Paint"/>), pour que le feu sorte d'un objet visible.
    /// </summary>
    public static List<(double X, double Y, bool FacingLeft, int Lane)> FlameNozzles(NewMapSpec s)
    {
        var list = new List<(double, double, bool, int)>();
        if (!ArenaHasFlameThrowers(s)) return list;
        var w = ArenaWalk(s);
        double[] lanes = { 0.12, 0.5, 0.88 }; // devant, milieu, fond (part de la profondeur du sol)
        for (int lane = 0; lane < 3; lane++)
        {
            double y = w.Y0 + (w.Y1 - w.Y0) * lanes[lane];
            list.Add((w.X0 + NozzleInset, y, false, lane));
            list.Add((w.X1 - NozzleInset, y, true, lane));
        }
        return list;
    }

    /// <summary>Écart entre le bord du sol et le point d'où part le feu (la buse du jeu est <see cref="NozzleToFire"/> plus au bord).</summary>
    public const double NozzleInset = 1.35;

    /// <summary>Nom du lien entre un lance-flammes et sa buse animée, comme dans le jeu (« flame_thrower_left_front »).</summary>
    public static string NozzleLink(bool facingLeft, int lane) =>
        $"flame_thrower_{(facingLeft ? "right" : "left")}_{lane switch { 0 => "front", 1 => "mid", _ => "back" }}";

    /// <summary>Couloir d'un lance-flammes du jeu : d'après le nom de sa buse dans le décor d'origine, sinon sa hauteur.</summary>
    private static int FlameLane(ProtoMessage hazard, double y, (double X0, double X1, double Y0, double Y1) oldWalk)
    {
        string? link = null;
        try { link = hazard.GetMessage(7)?.GetMessage(110)?.Get(1)?.String; } catch { }
        if (link != null)
        {
            if (link.EndsWith("_front")) return 0;
            if (link.EndsWith("_mid")) return 1;
            if (link.EndsWith("_back")) return 2;
        }
        double t = (y - oldWalk.Y0) / (oldWalk.Y1 - oldWalk.Y0);
        return t < 0.33 ? 0 : t < 0.66 ? 1 : 2;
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
            // Le minuteur des vagues (champ 9) est au même endroit dans toutes les arènes du jeu, même hors du sol : pas recalé.
            if (n.GetMessage(2) is { } pos && n.Get(9) == null)
            {
                var (x, y) = Map(FixOf(pos.GetMessage(1)), FixOf(pos.GetMessage(2)));
                SetMessage(n, 2, Vec(x, y));
            }
            group.Fields.Add(ProtoField.CreateMessage(6, n));
        }
        foreach (var n in MapEffects.PlacedNodes(bf, s, s.Stops[0])) group.Fields.Add(ProtoField.CreateMessage(6, n));   // comme dans les niveaux
        SetMessage(initSec, 13, group);
        m.Fields.Add(ProtoField.CreateMessage(101, initSec));
        // Les pièges du lieu (boules, rochers sur lianes, lance-flammes, lasers, presses, météores…) : les autres groupes,
        // que le jeu tire au hasard pendant les vagues. Repris tels quels, recalés sur le nouveau sol comme le départ.
        var nozzles = FlameNozzles(s);
        if (KeepsPlaceHazards(s))
            foreach (var sec in tpl.GetAll(101).Select(f => f.AsMessage()).OfType<ProtoMessage>().Skip(1))
            {
                var copy = Copy(sec);
                if (copy.GetMessage(13) is { } g)
                {
                    var kept = g.GetAll(6).Select(f => f.AsMessage()).OfType<ProtoMessage>().ToList();
                    foreach (var n in kept)
                        if (n.GetMessage(2) is { } pos)
                        {
                            var (x, y) = Map(FixOf(pos.GetMessage(1)), FixOf(pos.GetMessage(2)));
                            // Lance-flammes : posé sur une buse dessinée de l'arène (celle du décor d'origine n'existe pas ici).
                            if (n.GetMessage(16) is { } hz && (hz.GetMessage(1)?.Get(1)?.String ?? "").Contains("hazard_flame_thrower") && nozzles.Count > 0)
                            {
                                bool left = hz.Get(6)?.Varint == 1;
                                int lane = FlameLane(hz, FixOf(pos.GetMessage(2)), oldWalk);
                                var nz = nozzles.First(z => z.FacingLeft == left && z.Lane == lane);
                                (x, y) = (nz.X, nz.Y);
                                // Sans lien vers une buse (16.7) : relié, le piège ne tire plus. La buse du jeu est posée au même endroit (DecorObjects).
                                foreach (var f in hz.GetAll(7).ToList()) hz.Remove(f);
                                SetMessage(n, 16, hz);
                            }
                            SetMessage(n, 2, Vec(x, y));
                        }
                    foreach (var f in g.GetAll(6).ToList()) g.Remove(f);
                    foreach (var n in kept) g.Fields.Add(ProtoField.CreateMessage(6, n));
                    SetMessage(copy, 13, g);
                }
                m.Fields.Add(ProtoField.CreateMessage(101, copy));
            }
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
