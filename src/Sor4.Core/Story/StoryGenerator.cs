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
    /// <summary>Description du décor, en français, pour l'IA d'images.</summary>
    public string Scene { get; set; } = "";
    public List<string> Families { get; set; } = new();
    /// <summary>Personnages précis demandés par l'IA (chemins du jeu), gardés s'ils ne sont pas trop forts pour le niveau.</summary>
    public List<string> Characters { get; set; } = new();
    /// <summary>Adversaire de fin demandé (boss ou ennemi coriace), gardé s'il convient à la place du niveau dans l'histoire.</summary>
    public string? Boss { get; set; }
    /// <summary>Ambiance animée (clé de <see cref="MapEffects.Ambiences"/>), null pour aucune.</summary>
    public string? Ambience { get; set; }
    /// <summary>Flammes avec supports dessinés (« torche », « bougie », « feu »), null pour aucune.</summary>
    public string? Lights { get; set; }
    /// <summary>Événements d'étape du niveau (0 à 2).</summary>
    public List<StopEvent> Events { get; set; } = new();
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
        // Hommes de main des boss (dossier du boss dans le jeu) : rang selon leur arrivée dans l'histoire d'origine.
        ("commisser", 2.5, "Police du Commissaire"), ("nora", 3.5, "Dominatrices de Nora"), ("diva", 4, "Garde de Diva"), ("barbon", 5, "Videurs de Barbon"),
    };

    /// <summary>Les 71 ennemis SOR4 du jeu et leur vie (données du jeu), du plus faible au plus fort dans chaque famille.</summary>
    public static readonly (string Path, int Life)[] Members = new (string, int)[]
    {
        ("commisser/chrsor4lieutenant", 200), ("commisser/chrsor4deputy", 220), ("diva/chrsor4_l4_tania", 240),
        ("nora/chrsor4electra", 160), ("nora/chrsor4stiletto", 160), ("nora/chrsor4queen", 220), ("barbon/chrsor4vulture", 200), ("barbon/chrsor4wayne", 200),
        ("bigben/chrsor4bigben_l2_anry", 134), ("bigben/chrsor4bigben_l0_bigben", 134), ("bigben/chrsor4bigben_l3_bongo", 134), ("bigben/chrsor4bigben_l4_heart", 180),
        ("cop/chrsor4cop_l0_cop", 54), ("cop/chrsor4cop_l6_grab", 60), ("cop/chrsor4cop_l8_badgrab", 80), ("cop/chrsor4cop_l3_chief", 140),
        ("cop/chrsor4cop_l8_rookie", 200), ("diamond/chrsor4_l0_diamond", 44), ("diamond/chrsor4_l1_ruby", 62), ("diamond/chrsor4_l4_pyrop", 80),
        ("diamond/chrsor4_l2_garnet", 100), ("diamond/chrsor4_l5_saphyr", 110), ("donovan/chrsor4_l0_donovan", 50), ("donovan/chrsor4_l1_altet", 80),
        ("donovan/chrsor4_l2_gudden", 94), ("donovan/chrsor4_l3_z", 114), ("dylan/chrsor4_l0_dylan", 44), ("dylan/chrsor4_l3_kevin", 60),
        ("dylan/chrsor4_l4_francis", 72), ("dylan/chrsor4_l5_brandon", 128), ("elite/chrsor4_l5_eliteshadow", 46), ("elite/chrsor4_l0_elite", 60),
        ("elite/chrsor4_l6_elitelight", 80), ("elite/chrsor4_l3_elitegoldhalberd", 80), ("elite/chrsor4_l4_elitedark2", 80), ("elite/chrsor4_l3_elitegold", 100),
        ("galsia/chrsor4_l0_galsia", 30), ("galsia/chrsor4_l0_galsiamaso", 30), ("galsia/chrsor4_l0_joseph", 30), ("galsia/chrsor4_l3_bt", 54),
        ("galsia/chrsor4_l4_brash", 70), ("galsia/chrsor4_l6_garam", 74), ("galsia/chrsor4_l7_jonathan", 100), ("gold/chrsor4_l0_gold", 54),
        ("gold/chrsor4_l3_bronze", 100), ("gold/chrsor4_l1_silver", 100), ("gold/chrsor4_l2_tin", 100), ("karate/chrsor4karate_l0_masa", 100),
        ("karate/chrsor4karate_l6_tetsu", 140), ("karate/chrsor4karate_l7_tiger", 140), ("karate/chrsor4karate_l3_goro", 150), ("koobo/chrsor4fuubo", 200),
        ("koobo/chrsor4zeebo", 200), ("koobo/chrsor4baabo", 260), ("koobo/chrsor4koobo", 420), ("raven/chrsor4raven_l0_raven", 60),
        ("raven/chrsor4raven_l1_condor", 80), ("raven/chrsor4raven_l4_pheasant", 120), ("raven/chrsor4raven_l2_sparrow", 140), ("signal/chrsor4_l0_signal_y", 60),
        ("signal/chrsor4_l1_signal_g", 74), ("signal/chrsor4_l3_signal_r", 100), ("signal/chrsor4_l4_signal_d", 110), ("sugar/chrsor4sugar_l0_sugar", 64),
        ("sugar/chrsor4sugar_l1_honey", 108), ("sugar/chrsor4sugar_l3_georgia", 160), ("sugar/chrsor4sugar_l2_janet", 230), ("victoria/chrsor4victoria_l3_steffie", 60),
        ("victoria/chrsor4victoria_l1_victoria", 60), ("victoria/chrsor4victoria_l4_anne", 90), ("victoria/chrsor4victoria_l2_toxyne", 90)
    }.Select(m => ("characters/sor4_enemies/" + m.Item1, m.Item2)).ToArray();

    /// <summary>
    /// Adversaires de fin possibles, du plus facile au plus dur : des ennemis coriaces du jeu (vie 130 à 260)
    /// puis les boss dans l'ordre de l'histoire d'origine. Force = vie pour les ennemis, place dans l'histoire pour les boss.
    /// </summary>
    public static readonly (string Path, string Label, int Strength)[] FinalOpponents = BuildFinals();

    private static (string, string, int)[] BuildFinals()
    {
        string[] tough = { "karate/chrsor4karate_l6_tetsu", "karate/chrsor4karate_l7_tiger", "cop/chrsor4cop_l3_chief", "raven/chrsor4raven_l2_sparrow",
            "karate/chrsor4karate_l3_goro", "sugar/chrsor4sugar_l3_georgia", "bigben/chrsor4bigben_l4_heart", "cop/chrsor4cop_l8_rookie",
            "koobo/chrsor4fuubo", "koobo/chrsor4zeebo", "sugar/chrsor4sugar_l2_janet", "koobo/chrsor4baabo",
            "nora/chrsor4queen", "commisser/chrsor4deputy", "diva/chrsor4_l4_tania", "barbon/chrsor4wayne" };
        var list = tough.Select(t => "characters/sor4_enemies/" + t)
            .Select(p => (p, LevelBuilder.EnemyLabel(p), Members.First(m => m.Path == p).Life)).ToList();
        // Boss (versions Survie, 400 à 650 de vie) : force selon leur place dans l'histoire d'origine.
        int[] bossStrength = { 290, 330, 370, 410, 450, 490, 530, 570, 610, 650, 170, 420, 510, 510, 550, 550, 550, 560, 560 };
        for (int i = 0; i < LevelBuilder.Bosses.Length; i++) list.Add((LevelBuilder.Bosses[i].Path, LevelBuilder.Bosses[i].Label, bossStrength[i]));
        return list.OrderBy(f => f.Item3).ToArray();
    }

    /// <summary>Force visée pour l'adversaire de fin, selon la place du niveau (0 à 1) et la difficulté.</summary>
    public static int FinalTarget(double progress, int difficulty) => (int)Math.Round(140 + progress * 510 + (Math.Clamp(difficulty, 0, 3) - 1) * 40);

    /// <summary>
    /// Adversaire de fin d'un niveau : celui demandé s'il convient (ni trop fort ni beaucoup trop faible), sinon un
    /// adversaire proche de la force visée ; jamais deux fois le même dans une histoire.
    /// </summary>
    public static string PickFinal(double progress, int difficulty, string? wanted, ISet<string> used, Random rnd)
    {
        int target = FinalTarget(progress, difficulty);
        var w = FinalOpponents.FirstOrDefault(f => f.Path == wanted);
        if (w.Path != null && !used.Contains(w.Path) && w.Strength <= target + 80 && w.Strength >= target - 160) return w.Path;
        var free = FinalOpponents.Where(f => !used.Contains(f.Path)).ToList();
        if (free.Count == 0) free = FinalOpponents.ToList();
        int best = free.Min(f => Math.Abs(f.Strength - target));
        var near = free.Where(f => Math.Abs(f.Strength - target) <= best + 45).ToList();
        return near[rnd.Next(near.Count)].Path;
    }

    /// <summary>
    /// Remplit une étape au hasard : ennemis, nombre, rythme, côté et objets cassables. <paramref name="q"/> (0 à 1) est
    /// la place de l'étape dans le niveau : au début des familles faibles et peu d'ennemis, à la fin des plus forts.
    /// Un boss déjà présent dans l'étape (adversaire de fin) est gardé.
    /// </summary>
    public static void RandomizeStop(MapStop stop, double q, IReadOnlyList<EnemyKind> kinds, Random rnd)
    {
        q = Math.Clamp(q, 0, 1);
        var pool = kinds.Where(k => k.Group == "SOR4" && !LevelBuilder.IsBoss(k.Path)).Select(k => k.Path).ToList();
        if (pool.Count == 0) pool = kinds.Where(k => !LevelBuilder.IsBoss(k.Path)).Select(k => k.Path).ToList();
        if (pool.Count == 0) return;
        double maxRank = 1.5 + q * 7;
        int maxVariant = (int)Math.Round(1 + q * 6);
        var ok = pool.Where(p => FamilyRank(p) <= maxRank && Variant(p) <= maxVariant).ToList();
        if (ok.Count < 3) ok = pool.OrderBy(p => FamilyRank(p) + Variant(p) * 0.3).Take(Math.Min(pool.Count, 6)).ToList();
        int types = Math.Min(ok.Count, 1 + rnd.Next(2) + (q >= 0.4 ? 1 : 0) + (q >= 0.8 && rnd.Next(2) == 0 ? 1 : 0));
        var picked = ok.OrderBy(_ => rnd.Next()).Take(types).OrderBy(p => FamilyRank(p) + Variant(p) * 0.3).ToList();
        int total = Math.Clamp((int)Math.Round(3 + q * 8) + rnd.Next(-1, 3), 2, 30);
        var bosses = stop.Enemies.Where(e => LevelBuilder.IsBoss(e.Character) || Bosses().Contains(e.Character)).ToList();
        var list = new List<StopEnemy>();
        // Comme dans le jeu : surtout les plus faibles, quelques forts.
        double[] w = picked.Select((_, i) => 1.0 / (i + 1)).ToArray();
        int left = total;
        for (int i = 0; i < picked.Count; i++)
        {
            int c = i == picked.Count - 1 ? left : Math.Max(1, (int)Math.Round(total * w[i] / w.Sum()));
            c = Math.Max(1, Math.Min(c, left - (picked.Count - 1 - i)));
            left -= c;
            list.Add(new StopEnemy { Character = picked[i], Count = c });
        }
        stop.Enemies = list.Concat(bosses).ToList();
        stop.Rhythm = rnd.Next(5) switch { 0 => SpawnRhythm.Steady, 1 when q > 0.5 => SpawnRhythm.Together, _ => SpawnRhythm.Groups };
        stop.GroupSize = Math.Clamp(2 + rnd.Next(2) + (int)Math.Round(q * 3), 2, 6);
        stop.DelaySeconds = stop.Rhythm == SpawnRhythm.Steady ? 2 + rnd.Next(3) : 1 + rnd.Next(q > 0.6 ? 2 : 3);
        stop.Side = q < 0.15 || rnd.Next(4) == 0 ? (rnd.Next(3) == 0 ? SpawnSide.Left : SpawnSide.Right) : SpawnSide.Both;
        stop.Crates = rnd.Next(0, 4) + (q >= 0.9 ? 1 : 0);
        stop.CrateKind = NewMapBuilder.CrateKinds[rnd.Next(NewMapBuilder.CrateKinds.Length)].Path;
        var loots = new[] { CrateLoot.Mix, CrateLoot.Mix, CrateLoot.Apple, CrateLoot.Chicken, CrateLoot.Money, CrateLoot.Weapons, CrateLoot.Everything, CrateLoot.Specific };
        stop.Loot = loots[rnd.Next(loots.Length)];
        if (stop.Loot == CrateLoot.Specific) stop.LootItem = NewMapBuilder.LootItems[rnd.Next(NewMapBuilder.LootItems.Length)].Path;
        static HashSet<string> Bosses() => LevelBuilder.Bosses.Select(b => b.Path).ToHashSet();
    }

    /// <summary>
    /// Tout le niveau au hasard, de plus en plus dur d'une étape à l'autre, avec un adversaire de fin (boss ou ennemi
    /// coriace) dans la dernière étape : sa mort termine le niveau.
    /// </summary>
    public static void RandomizeLevel(NewMapSpec spec, IReadOnlyList<EnemyKind> kinds, Random rnd)
    {
        int n = spec.Stops.Count;
        for (int i = 0; i < n; i++)
        {
            spec.Stops[i].Enemies.RemoveAll(e => e.Character == spec.FinalBoss);
            RandomizeStop(spec.Stops[i], n == 1 ? 1 : i / (double)(n - 1), kinds, rnd);
        }
        if (n == 0) return;
        var available = kinds.Select(k => k.Path).ToHashSet();
        var finals = FinalOpponents.Where(f => available.Contains(f.Path)).ToList();
        if (finals.Count == 0) { spec.FinalBoss = null; return; }
        string final = PickFinal(rnd.NextDouble() * 0.7, 1, null, new HashSet<string>(), rnd);
        if (!available.Contains(final)) final = finals[rnd.Next(finals.Count)].Path;
        spec.Stops[^1].Enemies.RemoveAll(e => LevelBuilder.IsBoss(e.Character) || LevelBuilder.Bosses.Any(b => b.Path == e.Character));
        spec.Stops[^1].Enemies.Add(new StopEnemy { Character = final, Count = 1 });
        spec.FinalBoss = final;
        // Animations au hasard, d'après le lieu s'il est décrit.
        var idea = new LevelIdea { Scene = spec.Prompt ?? "" };
        FillEffects(idea, rnd, rnd.NextDouble());
        spec.Ambience = idea.Ambience ?? (rnd.NextDouble() < 0.3 ? MapEffects.Ambiences[rnd.Next(MapEffects.Ambiences.Length)].Key : null);
        // Décor prêt à l'emploi : ses propres flammes (repérées dans l'image) suffisent.
        spec.AutoLights = spec.Lights.Count > 0 ? null : idea.Lights;
        MapEffects.AssignEvents(spec, idea.Events, rnd);
        MapEffects.AssignExtras(spec, rnd);   // objets au sol et pièges (0.2.3)
    }

    /// <summary>Décors proposés quand aucune IA ne conçoit l'histoire (dans l'esprit des niveaux du jeu).</summary>
    public static readonly (string Name, string Scene, string Crate)[] Scenes =
    {
        ("Rue de Wood Oak", "rue sale du centre-ville au crépuscule : boutiques, graffitis sans lettres lisibles, voitures garées", "objects/object_garbage_can"),
        ("Commissariat", "couloir d'un commissariat délabré : casiers, bureaux, avis de recherche sans texte lisible", "objects/object_big_crate"),
        ("Égouts", "égouts humides éclairés de néons verts : tuyaux, flaques", "objects/object_barrel_blue"),
        ("Marché de nuit", "marché de nuit asiatique éclairé de néons : étals de nourriture, lanternes de papier", "objects/object_vase"),
        ("Docks", "docks du port la nuit : conteneurs, grues, béton mouillé", "objects/object_barrel_explosion"),
        ("Toits", "toits de la ville au coucher du soleil : châteaux d'eau, antennes, panneaux publicitaires sans texte", "objects/object_garbage_standart"),
        ("Métro", "station de métro abandonnée : murs carrelés, bancs, rame à quai", "objects/object_garbage_can"),
        ("Club", "piste de danse d'une boîte de nuit : lasers, enceintes, cabine de DJ", "objects/object_big_crate"),
        ("Chantier", "chantier : échafaudages, sacs de ciment, projecteurs", "objects/object_tactical_box"),
        ("Musée", "grande galerie d'un musée d'art : sol de marbre, statues, tableaux", "objects/object_vase"),
        ("Pont", "grand pont suspendu la nuit sous la pluie : feux de circulation, câbles, lampadaires", "objects/object_barrel_blue"),
        ("Base militaire", "hangar d'une base militaire : caisses, jeeps, projecteurs", "objects/object_tactical_box"),
        ("Tour Y", "dernier étage luxueux d'un gratte-ciel : baies vitrées sur la ville la nuit", "objects/object_vase"),
    };

    /// <summary>Style commun des images : celui des décors du jeu, avec le sol en bas pour marcher.</summary>
    public const string StylePrompt =
        "Décor de jeu de baston à défilement horizontal, peint à la main comme les décors de Streets of Rage 4 : contours à l'encre, couleurs riches. " +
        "Une seule illustration pleine, d'un bord à l'autre de l'image. " +
        "Vue de face et à plat, comme une toile de fond de théâtre : le mur du fond (façades, vitrines, portes, cloisons, rayonnages) est parallèle à l'image, " +
        "à la même distance sur toute la largeur, et ferme le décor juste derrière le sol. " +
        "On se tient au milieu du lieu et l'on regarde droit vers le mur d'en face : seul ce mur est visible, de face, d'un bord à l'autre. " +
        "Un large sol plat, où l'on peut marcher, occupe tout le tiers bas de l'image ; son bord est une ligne droite horizontale. " +
        "Ce sol correspond au lieu (bitume, dalles, parquet, carrelage, moquette, métal, planches…) et il est riche en détails, comme dans le jeu : " +
        "usure, taches, reflets, joints, petits débris ; jamais un aplat uni. " +
        "Le sol est régulier et continu d'un bord à l'autre de l'image : même matière, même couleur, même motif, même taille de dalles ou de lames et même lumière partout, " +
        "joints alignés, sans changement de revêtement ni rupture, pour se raccorder sans couture à l'image voisine. " +
        "Aucun personnage, aucune personne, aucun texte, aucun logo, aucune interface.";

    /// <summary>
    /// Qualité du rendu, ajoutée à chaque demande d'image (même avec un style personnalisé) : un décor fini de jeu commercial,
    /// jamais l'aspect d'un croquis à main levée.
    /// </summary>
    public const string QualityPrompt =
        "Rendu fini de peinture numérique professionnelle, comme un décor de jeu vidéo commercial : volumes modelés par des dégradés lisses, " +
        "couleurs vives et saturées, forts contrastes de lumière dans les couleurs du lieu, ombres franches, matières nettes et détaillées, " +
        "perspective juste, lignes droites et propres, contours nets et peu nombreux, décor riche et détaillé sur toute la largeur, sans grandes surfaces vides ni couleurs délavées. " +
        "Pas un croquis, pas un crayonné, pas d'esquisse, pas de hachures, pas de trait à main levée ni de lignes tremblées, pas de dessin d'enfant, pas de gribouillis, " +
        "pas de bande dessinée en noir et blanc, pas de couleurs ternes ou délavées.";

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
        // Hommes de main des boss : force d'après leur vie (160 à 240), comme les variantes « _l4_ » à « _l6_ ».
        foreach (var (h, v) in new[] { ("electra", 4), ("stiletto", 4), ("lieutenant", 5), ("deputy", 5), ("wayne", 5), ("vulture", 5), ("queen", 6), ("tania", 6) })
            if (path.EndsWith(h, StringComparison.Ordinal)) return v;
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
            var idea = new LevelIdea { Name = sc.Name, Scene = sc.Scene, Families = basic.Prepend(star).ToList() };
            FillEffects(idea, rnd, p);
            ideas.Add(idea);
        }
        return ideas;
    }

    /// <summary>Ambiance, flammes et événements choisis d'après le lieu (plus d'événements en fin d'histoire).</summary>
    public static void FillEffects(LevelIdea idea, Random rnd, double progress, bool ambience = true, bool lights = true, bool events = true)
    {
        if (ambience) idea.Ambience = MapEffects.SuggestAmbience(idea.Scene, rnd);
        if (lights) idea.Lights = MapEffects.SuggestLights(idea.Scene);
        if (!events) return;
        idea.Events.Clear();
        int count = rnd.NextDouble() < 0.35 + 0.4 * progress ? (rnd.NextDouble() < 0.3 * progress ? 2 : 1) : 0;
        for (int i = 0; i < count; i++) idea.Events.Add(i == 0 ? MapEffects.SuggestEvent(idea.Scene, rnd) : (StopEvent)rnd.Next(1, 4));
    }

    /// <summary>Consigne donnée à l'IA de conception : un objet JSON, des familles choisies dans la liste.</summary>
    public static (string System, string Prompt) DesignPrompt(StoryRequest r)
    {
        var fr = System.Globalization.CultureInfo.GetCultureInfo("fr-FR");
        string fams = string.Join(" ; ", Families.OrderBy(f => f.Rank).Select(f => $"{f.Family} (rang {f.Rank.ToString(fr)}) : " +
            string.Join(", ", Members.Where(m => Family(m.Path) == f.Family).OrderBy(m => m.Life).Select(m => $"{LevelBuilder.EnemyLabel(m.Path)} {m.Life}"))));
        string bosses = string.Join(", ", FinalOpponents.Select(b => $"\"{b.Label}\""));
        string system = "Tu conçois les niveaux d'une campagne de fan pour Streets of Rage 4. Réponds par un seul objet JSON, sans commentaire.";
        string prompt =
            $"Crée une histoire de {r.Levels} niveaux, de plus en plus difficiles (difficulté : {new[] { "facile", "normale", "difficile", "mania" }[Math.Clamp(r.Difficulty, 0, 3)]}). " +
            "Pour chaque niveau, donne : \"name\" (court, en français, comme un titre de niveau du jeu), \"scene\" (une phrase en français qui décrit le décor de fond : " +
            "un lieu urbain comme dans le jeu d'origine, sans personnage), \"families\" (2 ou 3 familles d'ennemis prises UNIQUEMENT dans cette liste, les plus fortes arrivant plus tard : " +
            fams + "), \"characters\" (facultatif : quelques personnages précis de ces familles, à leur nom ; le nombre après chaque nom est sa vie dans le jeu, " +
            "garde les plus forts pour les derniers niveaux), \"boss\" (l'adversaire de fin, dont la mort termine le niveau : un boss ou un ennemi coriace, " +
            "du plus facile au plus dur dans cette liste, à choisir de plus en plus dur au fil de l'histoire et jamais deux fois : " + bosses + "), " +
            "\"ambience\" (animation sur toute la carte, qui va avec le lieu : " + string.Join(", ", MapEffects.Ambiences.Select(a => $"\"{a.Key}\"")) + " ou \"aucune\"), " +
            "\"flames\" (flammes posées dans le décor, seulement si le lieu en a vraiment : \"torche\" pour un égout, un temple ou un château, \"bougie\" pour une église ou un manoir, " +
            "\"feu\" pour des braseros en tonneau dans un port, une ruelle ou un chantier, sinon \"aucune\"), " +
            "\"events\" (0 à 2 événements de combat qui vont avec le lieu, plutôt dans les derniers niveaux : \"grille\" (des ennemis sortent d'une cellule qui s'ouvre), " +
            "\"porte\" (un ennemi défonce une porte), \"lance-flammes\" (deux lance-flammes au bord du combat)). " +
            "Format: {\"title\": \"...\", \"levels\": [{\"name\": \"...\", \"scene\": \"...\", \"families\": [\"galsia\", \"donovan\"], \"characters\": [\"Galsia\"], \"boss\": \"Goro\", " +
            "\"ambience\": \"aucune\", \"flames\": \"feu\", \"events\": [\"porte\"]}]}";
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
                    if (e.TryGetProperty("characters", out var ch) && ch.ValueKind == JsonValueKind.Array)
                        idea.Characters = ch.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String)
                            .Select(x => Members.FirstOrDefault(m => string.Equals(LevelBuilder.EnemyLabel(m.Path), x.GetString()?.Trim(), StringComparison.OrdinalIgnoreCase)).Path)
                            .OfType<string>().Distinct().Take(6).ToList();
                    if (e.TryGetProperty("boss", out var b) && b.ValueKind == JsonValueKind.String)
                        idea.Boss = FinalOpponents.FirstOrDefault(k => string.Equals(k.Label, b.GetString()?.Trim(), StringComparison.OrdinalIgnoreCase)).Path;
                    // Animations : seulement celles qui existent ; ce qui manque est choisi d'après le lieu.
                    bool hasAmb = e.TryGetProperty("ambience", out var am) && am.ValueKind == JsonValueKind.String;
                    if (hasAmb) idea.Ambience = MapEffects.Ambiences.FirstOrDefault(a => a.Key == am.GetString()!.Trim().ToLowerInvariant())?.Key;
                    bool hasFl = e.TryGetProperty("flames", out var fl) && fl.ValueKind == JsonValueKind.String;
                    if (hasFl) idea.Lights = MapEffects.LightKinds.FirstOrDefault(k => k.Key == fl.GetString()!.Trim().ToLowerInvariant())?.Key;
                    bool hasEv = e.TryGetProperty("events", out var ev) && ev.ValueKind == JsonValueKind.Array;
                    if (hasEv)
                        idea.Events = ev.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String)
                            .Select(x => MapEffects.EventNames.FirstOrDefault(n => n.Name == x.GetString()!.Trim().ToLowerInvariant()).Value)
                            .Where(v => v != StopEvent.None).Take(2).ToList();
                    if (!hasAmb || !hasFl || !hasEv)
                        FillEffects(idea, new Random(r.Seed + ideas.Count), r.Levels == 1 ? 0.5 : ideas.Count / (double)(r.Levels - 1), !hasAmb, !hasFl, !hasEv);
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
                cast.AddRange(ok.OrderBy(_ => rnd.Next()).Take(p < 0.4 ? 3 : 4));
            }
            // Personnages demandés par l'IA : gardés s'ils ne sont pas trop forts pour ce niveau, sinon remplacés
            // par le plus fort autorisé de leur famille (le crescendo reste garanti par le logiciel).
            foreach (var c in idea.Characters)
            {
                var m = Members(Family(c));
                if (m.Count == 0) continue;
                cast.Add(m.Contains(c) && Variant(c) <= maxVariant ? c : m.Where(x => Variant(x) <= maxVariant).DefaultIfEmpty(m[0]).Last());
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
            // Adversaire de fin (sa mort termine le niveau) ; jamais aussi parmi les ennemis ordinaires du niveau.
            string final = PickFinal(p, r.Difficulty, idea.Boss, usedBosses, rnd);
            usedBosses.Add(final);
            spec.FinalBoss = final;
            cast.Remove(final);
            weak.Remove(final);
            strong.Remove(final);
            if (weak.Count == 0) weak.Add(strong.Count > 0 ? strong[0] : pool.Select(e => e.Path).First(x => x != final));
            if (strong.Count == 0) strong.Add(weak[^1]);
            // Variété : chaque étape privilégie les ennemis absents des étapes précédentes (les moins récents d'abord).
            var lastSeen = new Dictionary<string, int>();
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
                    // Crescendo dans le niveau : les variantes les plus fortes n'arrivent que dans les dernières étapes.
                    var allowed = list.Where(c => Variant(c) <= maxVariant - 2 + (int)Math.Round(2 * q)).ToList();
                    if (allowed.Count == 0) allowed = list.OrderBy(Variant).Take(1).ToList();
                    int kinds = Math.Min(allowed.Count, count >= 7 ? 3 : count >= 3 ? 2 : 1);
                    var pick = allowed.OrderBy(c => lastSeen.TryGetValue(c, out int at) ? at : -1).ThenBy(_ => rnd.Next()).Take(kinds).ToList();
                    foreach (var c in pick) lastSeen[c] = s;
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
                    var mini = pool.Where(e => Family(e.Path) is "bigben" or "raven" or "elite" or "karate" && Variant(e.Path) <= maxVariant + 1 && e.Path != final)
                        .OrderBy(_ => rnd.Next()).Select(e => e.Path).FirstOrDefault();
                    if (mini != null) stop.Enemies.Add(new StopEnemy { Character = mini, Count = 1 });
                }
                if (s == stops - 1)
                {
                    stop.Enemies.Add(new StopEnemy { Character = final, Count = 1 });
                }
                spec.Stops.Add(stop);
            }
            // Carte assez longue pour marcher un peu entre deux combats (sans longue marche à vide).
            spec.WidthPx = LevelWidth(stops);
            spec.HeightPx = MapImage.StandardHeight;
            NewMapBuilder.Spread(spec);
            spec.Ambience = idea.Ambience;
            spec.AutoLights = idea.Lights;
            MapEffects.AssignEvents(spec, idea.Events, rnd);
            MapEffects.AssignExtras(spec, rnd);   // objets au sol et pièges (0.2.3)

            string name = string.IsNullOrWhiteSpace(idea.Name) ? $"Niveau {i + 1}" : idea.Name;
            string unique = name;
            for (int k = 2; taken.Contains(unique); k++) unique = $"{name} {k}";
            taken.Add(unique);
            levels.Add(new CustomLevel { Name = unique, Map = spec });
        }
        return levels;
    }

    /// <summary>Chapitres de l'histoire : un niveau par chapitre (une carte neuve termine toujours son chapitre).</summary>
    public static List<List<string>> Chapters(IEnumerable<CustomLevel> levels) => levels.Select(l => new List<string> { l.StagePath(0) }).ToList();

    // ---------- Images (IA) ----------

    /// <summary>Largeur de la carte d'un niveau d'histoire de <paramref name="stops"/> étapes (assez pour marcher un peu entre deux combats).</summary>
    public static int LevelWidth(int stops) =>
        Math.Clamp((int)Math.Ceiling((58 + (stops - 1) * (NewMapBuilder.ArenaWidth + 9)) * NewMapBuilder.PxPerUnit), NewMapBuilder.MinWidthPx, NewMapBuilder.MaxWidthPx);

    /// <summary>Largeurs des cartes d'une histoire : étapes selon le volume (4, 5 ou 6 au départ, jusqu'à 2 de plus vers la fin).</summary>
    public static IReadOnlyList<int> StoryWidths(int levels, int volume) =>
        Enumerable.Range(0, Math.Max(1, levels)).Select(i =>
        {
            double p = levels == 1 ? 0.5 : i / (double)(levels - 1);
            return LevelWidth(Math.Clamp(new[] { 4, 5, 6 }[Math.Clamp(volume, 0, 2)] + (int)Math.Round(p * 2), NewMapBuilder.MinStops, 8));
        }).ToList();

    /// <summary>Description complète envoyée à l'IA d'images pour une partie de la carte.</summary>
    public static string ImagePrompt(string scene, int part, int parts, string? style = null) =>
        // Le lieu d'abord : placé après le style, il était noyé et l'IA peignait toujours la même rue de vitrines.
        $"Lieu à peindre : {scene}. Tout le décor montre ce lieu et ses détails typiques, alignés le long du mur du fond vu de face. " +
        "Vue de côté d'un jeu de baston en 2D : un seul mur du fond, plat et parallèle à l'image, sans murs sur les côtés, sans couloir ni point de fuite ; " +
        "les joints du sol sont horizontaux ou légèrement obliques, jamais en éventail. " +
        $"{(string.IsNullOrWhiteSpace(style) ? StylePrompt : style.Trim())} {QualityPrompt} " + (parts > 1 ? $"Partie {part + 1} sur {parts} d'un même décor continu, même lumière et mêmes couleurs" +
                         (part > 0 ? " ; le long du mur, d'autres bâtiments, d'autres portes et d'autres détails que dans la partie précédente, comme quand on avance dans le lieu." : ".") : "");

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
