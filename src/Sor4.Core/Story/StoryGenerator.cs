using System.Text.Json;
using System.Text.RegularExpressions;
using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.Core.Story;

/// <summary>Demande de création d'une histoire complète.</summary>
public sealed class StoryRequest
{
    public string Name { get; set; } = "Nouvelle histoire";
    /// <summary>Nombre de niveaux (un niveau = un chapitre, terminé par son boss).</summary>
    public int Levels { get; set; } = 6;
    /// <summary>0 = facile, 1 = normal, 2 = difficile, 3 = mania.</summary>
    public int Difficulty { get; set; } = 1;
    /// <summary>0 = court, 1 = normal, 2 = long (étapes par niveau et longueur des cartes).</summary>
    public int Volume { get; set; } = 1;
    /// <summary>Ajouter les ennemis rétro (SOR1-3) à partir du milieu de l'histoire.</summary>
    public bool Retro { get; set; }
    public int Seed { get; set; } = Environment.TickCount;
}

/// <summary>Idées d'un niveau (proposées par l'IA ou par le logiciel) : nom, décor, familles d'ennemis.</summary>
public sealed class LevelIdea
{
    public string Name { get; set; } = "";
    /// <summary>Description du décor, en anglais, pour l'IA d'images.</summary>
    public string Scene { get; set; } = "";
    public List<string> Families { get; set; } = new();
    public string? Boss { get; set; }
}

/// <summary>
/// Crée une histoire complète, de zéro et en crescendo, à la façon du jeu d'origine :
/// au début des Galsia et des Donovan, puis des familles plus coriaces (police, Diamond, Raven, Gold, karatékas,
/// Big Ben, Élite), des groupes plus gros qui arrivent des deux côtés, un boss à la fin de chaque niveau,
/// un « mini-boss » au milieu des niveaux avancés, et des objets cassables avec un ravitaillement varié.
/// </summary>
public static class StoryGenerator
{
    /// <summary>Familles du jeu dans l'ordre où le jeu d'origine les présente (rang = niveau d'apparition, 0 à 10).</summary>
    public static readonly (string Family, double Rank, string Label)[] Families =
    {
        ("galsia", 0, "Galsia"), ("donovan", 0.5, "Donovan"), ("signal", 1, "Signal"), ("dylan", 1.5, "Dylan"),
        ("cop", 2, "Police"), ("sugar", 3, "Sugar"), ("diamond", 3.5, "Diamond"), ("raven", 4.5, "Raven"),
        ("gold", 5, "Gold"), ("victoria", 5.5, "Victoria"), ("karate", 6, "Karaté"), ("bigben", 6.5, "Big Ben"),
        ("koobo", 8, "Koobo"), ("elite", 8.5, "Élite"),
    };

    /// <summary>Décors proposés quand aucune IA ne conçoit l'histoire (dans l'esprit des niveaux du jeu).</summary>
    public static readonly (string Name, string Scene, string Crate)[] Scenes =
    {
        ("Rue de Wood Oak", "a gritty downtown street at dusk with shops, graffiti and parked cars", "objects/object_garbage_can"),
        ("Commissariat", "a run-down police station hallway with lockers, desks and wanted posters", "objects/object_big_crate"),
        ("Égouts", "damp sewer tunnels lit by green neon, pipes and puddles", "objects/object_barrel_blue"),
        ("Marché de nuit", "a neon-lit Asian night market with food stalls and paper lanterns", "objects/object_vase"),
        ("Docks", "harbour docks at night with containers, cranes and wet concrete", "objects/object_barrel_explosion"),
        ("Toits", "city rooftops at sunset with water towers, antennas and billboards", "objects/object_garbage_standart"),
        ("Métro", "an abandoned subway station with tiled walls, benches and a train", "objects/object_garbage_can"),
        ("Club", "a nightclub dance floor with lasers, speakers and a DJ booth", "objects/object_big_crate"),
        ("Chantier", "a construction site with scaffolding, cement bags and floodlights", "objects/object_tactical_box"),
        ("Musée", "a grand art museum gallery with marble floor, statues and paintings", "objects/object_vase"),
        ("Pont", "a large suspension bridge at night with traffic lights and rain", "objects/object_barrel_blue"),
        ("Base militaire", "a military base hangar with crates, jeeps and searchlights", "objects/object_tactical_box"),
        ("Tour Y", "the luxurious top floor of a skyscraper, glass windows over the city at night", "objects/object_vase"),
    };

    /// <summary>Style commun des images : celui des décors du jeu, avec le sol en bas pour marcher.</summary>
    public const string StylePrompt =
        "Décor de jeu de baston à défilement horizontal, dessiné à la main dans le style bande dessinée de Streets of Rage 4, contours à l'encre, couleurs riches. " +
        "Vue strictement de côté : le décor est plat et parallèle à l'image, comme une toile de fond de théâtre ; " +
        "aucune rue ni ruelle qui s'enfonce au loin, aucun point de fuite, aucun angle de bâtiment. " +
        "Un large sol plat, où l'on peut marcher, occupe tout le tiers bas de l'image ; son bord est une ligne droite horizontale. " +
        "Aucun personnage, aucune personne, aucun texte, aucun logo, aucune interface.";

    public static double FamilyRank(string path)
    {
        string fam = Family(path);
        foreach (var f in Families) if (f.Family == fam) return f.Rank;
        return 4;
    }

    /// <summary>Famille d'un ennemi (dossier du jeu : « sor4_enemies/galsia/… » → galsia ; rétro → retro).</summary>
    public static string Family(string path)
    {
        var m = Regex.Match(path, @"sor4_enemies/([a-z]+)/");
        return m.Success ? m.Groups[1].Value : "retro";
    }

    /// <summary>Force d'un ennemi dans sa famille : le chiffre « _lN_ » du jeu (0 = le plus courant).</summary>
    public static int Variant(string path)
    {
        var m = Regex.Match(path, @"_l(\d+)_");
        return m.Success ? int.Parse(m.Groups[1].Value) : path.EndsWith("koobo", StringComparison.Ordinal) ? 3 : 1;
    }

    /// <summary>Idées par défaut (sans IA) : un décor par niveau, des familles de plus en plus coriaces.</summary>
    public static List<LevelIdea> DefaultIdeas(StoryRequest r)
    {
        var rnd = new Random(r.Seed);
        var scenes = Scenes.OrderBy(_ => rnd.Next()).ToList();
        var ideas = new List<LevelIdea>();
        for (int i = 0; i < r.Levels; i++)
        {
            double p = r.Levels == 1 ? 0 : i / (double)(r.Levels - 1);
            var sc = scenes[i % scenes.Count];
            double top = 1 + p * 9 + r.Difficulty * 0.7;
            var allowed = Families.Where(f => f.Rank <= top).ToList();
            // Une famille « vedette » nouvelle ou récente, plus une famille de base, comme dans le jeu.
            var star = allowed.OrderByDescending(f => f.Rank).Take(3).OrderBy(_ => rnd.Next()).First().Family;
            var basic = allowed.Where(f => f.Family != star).OrderBy(_ => rnd.Next()).Take(p < 0.3 ? 1 : 2).Select(f => f.Family);
            ideas.Add(new LevelIdea { Name = sc.Name, Scene = sc.Scene, Families = basic.Prepend(star).ToList() });
        }
        return ideas;
    }

    /// <summary>Consigne donnée à l'IA de conception : un objet JSON, des familles choisies dans la liste.</summary>
    public static (string System, string Prompt) DesignPrompt(StoryRequest r)
    {
        string fams = string.Join(", ", Families.Select(f => $"{f.Family} (rang {f.Rank.ToString(System.Globalization.CultureInfo.GetCultureInfo("fr-FR"))})"));
        string bosses = string.Join(", ", LevelBuilder.Bosses.Select(b => $"\"{b.Label}\""));
        string system = "Tu conçois les niveaux d'une campagne de fan pour Streets of Rage 4. Réponds par un seul objet JSON, sans commentaire.";
        string prompt =
            $"Crée une histoire de {r.Levels} niveaux, de plus en plus difficiles (difficulté : {new[] { "facile", "normale", "difficile", "mania" }[Math.Clamp(r.Difficulty, 0, 3)]}). " +
            "Pour chaque niveau, donne : \"name\" (court, en français, comme un titre de niveau du jeu), \"scene\" (une phrase en français qui décrit le décor de fond : " +
            "un lieu urbain comme dans le jeu d'origine, sans personnage), \"families\" (2 ou 3 familles d'ennemis prises UNIQUEMENT dans cette liste, les plus fortes arrivant plus tard : " +
            fams + "), \"boss\" (un parmi : " + bosses + "). " +
            "Format: {\"title\": \"...\", \"levels\": [{\"name\": \"...\", \"scene\": \"...\", \"families\": [\"galsia\", \"donovan\"], \"boss\": \"Diva\"}]}";
        return (system, prompt);
    }

    /// <summary>Lit la réponse de l'IA ; ce qui manque ou n'existe pas dans le jeu est complété par les idées par défaut.</summary>
    public static (string? Title, List<LevelIdea> Ideas) ParseDesign(string json, StoryRequest r)
    {
        var fallback = DefaultIdeas(r);
        string? title = null;
        var ideas = new List<LevelIdea>();
        try
        {
            int j0 = json.IndexOf('{'), j1 = json.LastIndexOf('}');
            if (j0 >= 0 && j1 > j0) json = json[j0..(j1 + 1)];
            using var doc = JsonDocument.Parse(json);
            if (doc.RootElement.TryGetProperty("title", out var t) && t.ValueKind == JsonValueKind.String) title = Clean(t.GetString(), 40);
            if (doc.RootElement.TryGetProperty("levels", out var lv) && lv.ValueKind == JsonValueKind.Array)
                foreach (var e in lv.EnumerateArray())
                {
                    var idea = new LevelIdea
                    {
                        Name = e.TryGetProperty("name", out var n) && n.ValueKind == JsonValueKind.String ? Clean(n.GetString(), 30) : "",
                        Scene = e.TryGetProperty("scene", out var s) && s.ValueKind == JsonValueKind.String ? Clean(s.GetString(), 300) : "",
                    };
                    if (e.TryGetProperty("families", out var f) && f.ValueKind == JsonValueKind.Array)
                        idea.Families = f.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String).Select(x => x.GetString()!.Trim().ToLowerInvariant())
                            .Where(x => Families.Any(k => k.Family == x)).Distinct().Take(3).ToList();
                    if (e.TryGetProperty("boss", out var b) && b.ValueKind == JsonValueKind.String)
                        idea.Boss = LevelBuilder.Bosses.FirstOrDefault(k => string.Equals(k.Label, b.GetString()?.Trim(), StringComparison.OrdinalIgnoreCase)).Path;
                    ideas.Add(idea);
                }
        }
        catch (JsonException) { }
        for (int i = 0; i < r.Levels; i++)
        {
            if (i >= ideas.Count) { ideas.Add(fallback[i]); continue; }
            if (string.IsNullOrWhiteSpace(ideas[i].Name)) ideas[i].Name = fallback[i].Name;
            if (string.IsNullOrWhiteSpace(ideas[i].Scene)) ideas[i].Scene = fallback[i].Scene;
            if (ideas[i].Families.Count == 0) ideas[i].Families = fallback[i].Families;
        }
        return (title, ideas.Take(r.Levels).ToList());
    }

    private static string Clean(string? s, int max)
    {
        s = Regex.Replace(s ?? "", @"[\r\n\t]+", " ").Trim();
        return s.Length > max ? s[..max].Trim() : s;
    }

    /// <summary>
    /// Crée les niveaux (cartes neuves) de l'histoire, en crescendo. <paramref name="enemies"/> = ennemis du jeu
    /// (page Niveaux). Les noms déjà pris sont évités. Les cartes sont « dessinées par le logiciel » :
    /// l'appelant peut ensuite remplacer leur image (IA).
    /// </summary>
    public static List<CustomLevel> Generate(StoryRequest r, IReadOnlyList<EnemyKind> enemies, IReadOnlyList<LevelIdea> ideas, ISet<string>? takenNames = null)
    {
        if (r.Levels < 1 || r.Levels > 12) throw new ArgumentOutOfRangeException(nameof(r), "De 1 à 12 niveaux.");
        var rnd = new Random(r.Seed);
        var pool = enemies.Where(e => e.Group == "SOR4" || r.Retro).ToList();
        if (pool.Count == 0) throw new InvalidDataException("Aucun ennemi du jeu trouvé.");
        var taken = new HashSet<string>(takenNames ?? new HashSet<string>(), StringComparer.Ordinal);
        var usedBosses = new HashSet<string>();
        var levels = new List<CustomLevel>();
        double diffMul = new[] { 0.7, 1.0, 1.3, 1.7 }[Math.Clamp(r.Difficulty, 0, 3)];

        for (int i = 0; i < r.Levels; i++)
        {
            double p = r.Levels == 1 ? 0.5 : i / (double)(r.Levels - 1);
            var idea = i < ideas.Count ? ideas[i] : new LevelIdea { Name = $"Niveau {i + 1}" };
            // Plus loin dans l'histoire : des variantes plus fortes de chaque famille (« _lN_ » du jeu).
            int maxVariant = (int)Math.Round(1 + p * 6 + r.Difficulty);
            List<string> Members(string fam) => pool.Where(e => Family(e.Path) == fam).OrderBy(e => Variant(e.Path)).Select(e => e.Path).ToList();
            var cast = new List<string>();
            foreach (var fam in idea.Families.Append("galsia"))
            {
                var m = Members(fam);
                if (m.Count == 0) continue;
                var ok = m.Where(x => Variant(x) <= maxVariant).ToList();
                if (ok.Count == 0) ok = m.Take(1).ToList();
                cast.AddRange(ok.OrderBy(_ => rnd.Next()).Take(p < 0.4 ? 2 : 3));
            }
            if (r.Retro && p >= 0.5) cast.AddRange(pool.Where(e => e.Group != "SOR4").OrderBy(_ => rnd.Next()).Take(1).Select(e => e.Path));
            cast = cast.Distinct().ToList();
            if (cast.Count == 0) cast.Add(pool[0].Path);
            // Ennemis « de base » (faibles) et « forts » de ce niveau.
            var weak = cast.OrderBy(c => FamilyRank(c) + Variant(c) * 0.3).Take(Math.Max(1, cast.Count / 2)).ToList();
            var strong = cast.Except(weak).DefaultIfEmpty(weak[^1]).ToList();

            int baseStops = new[] { 4, 5, 6 }[Math.Clamp(r.Volume, 0, 2)];
            int stops = Math.Clamp(baseStops + (int)Math.Round(p * 2), NewMapBuilder.MinStops, 8);
            var spec = new NewMapSpec { Source = NewMapSpec.SourceDrawn, Seed = rnd.Next(1, int.MaxValue), Prompt = idea.Scene };
            string crate = Scenes.FirstOrDefault(s => s.Scene == idea.Scene).Crate ?? NewMapBuilder.CrateKinds[rnd.Next(NewMapBuilder.CrateKinds.Length - 1)].Path;

            for (int s = 0; s < stops; s++)
            {
                double q = stops == 1 ? 1 : s / (double)(stops - 1);       // progression dans le niveau
                double heat = Math.Clamp(0.35 * p + 0.65 * (0.25 + 0.75 * q) * (0.6 + 0.4 * p), 0, 1);
                int total = (int)Math.Round((3 + heat * 9) * diffMul * (r.Volume == 2 ? 1.15 : r.Volume == 0 ? 0.85 : 1));
                total = Math.Clamp(total, 2, 30);
                var stop = new MapStop
                {
                    Rhythm = q < 0.3 && p < 0.3 ? SpawnRhythm.Steady : SpawnRhythm.Groups,
                    GroupSize = Math.Clamp(2 + (int)Math.Round(heat * 4), 2, 6),
                    DelaySeconds = heat > 0.6 ? 1 : 2,
                    Side = q < 0.15 ? SpawnSide.Right : SpawnSide.Both,
                    CrateKind = rnd.NextDouble() < 0.75 ? crate : NewMapBuilder.CrateKinds[rnd.Next(NewMapBuilder.CrateKinds.Length)].Path,
                    Crates = s == stops - 1 ? 2 : 1 + rnd.Next(3),
                    Loot = s == stops - 1 ? CrateLoot.Everything : CrateLoot.Mix,
                };
                // Comme dans le jeu : surtout des ennemis de base, de plus en plus de forts vers la fin.
                int nStrong = (int)Math.Round(total * (0.15 + 0.45 * heat));
                int nWeak = total - nStrong;
                void Add(IReadOnlyList<string> list, int count)
                {
                    if (count <= 0) return;
                    var pick = list.OrderBy(_ => rnd.Next()).Take(Math.Min(list.Count, count >= 4 ? 2 : 1)).ToList();
                    for (int k = 0; k < pick.Count; k++)
                    {
                        int c = count / pick.Count + (k < count % pick.Count ? 1 : 0);
                        var have = stop.Enemies.FirstOrDefault(e => e.Character == pick[k]);
                        if (have != null) have.Count += c; else stop.Enemies.Add(new StopEnemy { Character = pick[k], Count = c });
                    }
                }
                Add(weak, nWeak);
                Add(strong, nStrong);
                // Mini-boss au milieu des niveaux avancés (comme les Big Ben ou Raven isolés du jeu).
                if (p >= 0.35 && s == stops / 2 && stops >= 5)
                {
                    var mini = pool.Where(e => Family(e.Path) is "bigben" or "raven" or "elite" or "karate" && Variant(e.Path) <= maxVariant + 1)
                        .OrderBy(_ => rnd.Next()).Select(e => e.Path).FirstOrDefault();
                    if (mini != null) stop.Enemies.Add(new StopEnemy { Character = mini, Count = 1 });
                }
                if (s == stops - 1)
                {
                    string boss = idea.Boss is { } b && !usedBosses.Contains(b) ? b : PickBoss(p, usedBosses, rnd);
                    usedBosses.Add(boss);
                    stop.Enemies.Add(new StopEnemy { Character = boss, Count = 1 });
                }
                spec.Stops.Add(stop);
            }
            // Carte assez longue pour marcher un peu entre deux combats (sans longue marche à vide).
            spec.WidthPx = Math.Clamp((int)Math.Ceiling((58 + (stops - 1) * (NewMapBuilder.ArenaWidth + 9)) * NewMapBuilder.PxPerUnit), NewMapBuilder.MinWidthPx, NewMapBuilder.MaxWidthPx);
            spec.HeightPx = MapImage.StandardHeight;
            NewMapBuilder.Spread(spec);

            string name = string.IsNullOrWhiteSpace(idea.Name) ? $"Niveau {i + 1}" : idea.Name;
            string unique = name;
            for (int k = 2; taken.Contains(unique); k++) unique = $"{name} {k}";
            taken.Add(unique);
            levels.Add(new CustomLevel { Name = unique, Map = spec });
        }
        return levels;
    }

    /// <summary>Boss de fin : ceux du début de l'histoire d'origine au début, les derniers à la fin ; jamais deux fois le même.</summary>
    public static string PickBoss(double progress, ISet<string> used, Random rnd)
    {
        var list = LevelBuilder.Bosses.Where(b => !b.Path.EndsWith("koobo", StringComparison.Ordinal)).Select(b => b.Path).ToList();
        int target = (int)Math.Round(progress * (list.Count - 1));
        var free = list.Select((b, i) => (b, i)).Where(x => !used.Contains(x.b)).ToList();
        if (free.Count == 0) return list[Math.Clamp(target, 0, list.Count - 1)];
        int best = free.Min(x => Math.Abs(x.i - target));
        var near = free.Where(x => Math.Abs(x.i - target) <= best + 1).ToList();
        return near[rnd.Next(near.Count)].b;
    }

    /// <summary>Chapitres de l'histoire : un niveau par chapitre (une carte neuve termine toujours son chapitre).</summary>
    public static List<List<string>> Chapters(IEnumerable<CustomLevel> levels) => levels.Select(l => new List<string> { l.StagePath(0) }).ToList();

    // ---------- Images (IA) ----------

    /// <summary>Description complète envoyée à l'IA d'images pour une partie de la carte.</summary>
    public static string ImagePrompt(string scene, int part, int parts, string? style = null) =>
        $"{(string.IsNullOrWhiteSpace(style) ? StylePrompt : style.Trim())} Décor : {scene}. " + (parts > 1 ? $"Partie {part + 1} sur {parts} d'un même décor continu, même lumière et mêmes couleurs." : "");

    /// <summary>
    /// Assemble des images côte à côte en une longue carte (1 400 px de haut), avec un fondu entre deux images,
    /// jusqu'à la largeur voulue (les images sont répétées si besoin).
    /// </summary>
    public static RgbaImage Compose(IReadOnlyList<RgbaImage> parts, int width, int height = MapImage.StandardHeight, int blend = 240)
    {
        if (parts.Count == 0) throw new ArgumentException("Aucune image.");
        var fitted = parts.Select(p => MapImage.FitHeight(p, height, minWidth: 1, maxWidth: 40000)).ToList();
        var px = new byte[width * height * 4];
        int x = 0, k = 0;
        while (x < width)
        {
            var img = fitted[k % fitted.Count];
            int start = k == 0 ? 0 : Math.Max(0, x - blend);
            for (int dx = 0; dx < img.Width && start + dx < width; dx++)
            {
                int tx = start + dx;
                double a = k == 0 || dx >= blend ? 1 : dx / (double)blend;
                for (int y = 0; y < height; y++)
                {
                    int s = (y * img.Width + dx) * 4, d = (y * width + tx) * 4;
                    for (int c = 0; c < 3; c++) px[d + c] = (byte)Math.Round(px[d + c] * (1 - a) + img.Pixels[s + c] * a);
                    px[d + 3] = 255;
                }
            }
            x = start + img.Width;
            k++;
            if (k > 400) break;
        }
        return new RgbaImage(width, height, px, premultiplied: false);
    }

    /// <summary>Nombre d'images à demander pour une carte (une image IA couvre environ 1,6 écran).</summary>
    public static int PartsFor(int mapWidth, int imageW, int imageH, int height = MapImage.StandardHeight, int blend = 240)
    {
        int w = Math.Max(1, (int)Math.Round(imageW * height / (double)imageH) - blend);
        return Math.Clamp((int)Math.Ceiling(mapWidth / (double)w), 1, 12);
    }
}
