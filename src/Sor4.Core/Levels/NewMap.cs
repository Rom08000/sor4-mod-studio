using System.Text;
using Sor4.Core.Formats;
using Sor4.Core.Textures;

namespace Sor4.Core.Levels;

/// <summary>Comment les ennemis d'une étape arrivent.</summary>
public enum SpawnRhythm
{
    /// <summary>Tous en même temps.</summary>
    Together,
    /// <summary>Par groupes : le groupe suivant arrive quand le précédent est presque battu.</summary>
    Groups,
    /// <summary>En continu : un ennemi toutes les N secondes.</summary>
    Steady,
}

/// <summary>Côté d'arrivée des ennemis.</summary>
public enum SpawnSide { Both, Left, Right }

/// <summary>Ce que contiennent les objets cassables d'une étape.</summary>
public enum CrateLoot
{
    Mix, Apple, Chicken, Money, Nothing,
    // 0.1.29 (ajoutés à la fin : les niveaux déjà enregistrés gardent leur choix)
    Star, GoldenChicken, Weapons, Everything,
    /// <summary>Un objet précis du jeu, choisi dans <see cref="MapStop.LootItem"/>.</summary>
    Specific,
}

/// <summary>Un type d'ennemi et son nombre, dans une étape.</summary>
public sealed class StopEnemy
{
    public string Character { get; set; } = "";
    public int Count { get; set; } = 3;
    public StopEnemy Clone() => new() { Character = Character, Count = Count };
}

/// <summary>
/// Une étape d'une carte neuve : un arrêt de la caméra le long de la carte, où arrivent des ennemis.
/// La caméra reste bloquée jusqu'à ce qu'ils soient tous battus.
/// </summary>
public sealed class MapStop
{
    /// <summary>Position de l'arrêt le long de la carte, de 0 (début) à 1 (fin).</summary>
    public double Position { get; set; } = 0.5;
    public List<StopEnemy> Enemies { get; set; } = new();
    public SpawnRhythm Rhythm { get; set; } = SpawnRhythm.Groups;
    /// <summary>Taille d'un groupe (rythme « par groupes »).</summary>
    public int GroupSize { get; set; } = 3;
    /// <summary>Secondes entre deux arrivées (rythme « en continu ») ou deux groupes.</summary>
    public int DelaySeconds { get; set; } = 2;
    public SpawnSide Side { get; set; } = SpawnSide.Both;
    /// <summary>Objets cassables posés dans la zone de combat (tonneaux, caisses…).</summary>
    public int Crates { get; set; } = 2;
    /// <summary>Objet du jeu utilisé (voir <see cref="NewMapBuilder.CrateKinds"/>).</summary>
    public string CrateKind { get; set; } = "objects/object_barrel_blue";
    public CrateLoot Loot { get; set; } = CrateLoot.Mix;
    /// <summary>Objet précis (arme, vie…) quand <see cref="Loot"/> vaut <see cref="CrateLoot.Specific"/>.</summary>
    public string LootItem { get; set; } = "objects/pickup_knife";
    /// <summary>Étape de relais ajoutée par le logiciel pour éviter une longue marche sans ennemis.</summary>
    public bool Relay { get; set; }
    /// <summary>Animation du jeu déclenchée à l'arrivée de l'étape (grille, porte défoncée, lance-flammes).</summary>
    public StopEvent Event { get; set; }
    /// <summary>Objets posés au sol dès le début de l'étape, sans caisse à casser (0 à 3, 0.2.3).</summary>
    public int GroundItems { get; set; }
    /// <summary>Ce qui est posé au sol (mêmes choix que le contenu des objets cassables).</summary>
    public CrateLoot GroundLoot { get; set; } = CrateLoot.Weapons;
    /// <summary>Objet précis posé au sol quand <see cref="GroundLoot"/> vaut <see cref="CrateLoot.Specific"/>.</summary>
    public string GroundItem { get; set; } = "objects/pickup_lead_pipe";
    /// <summary>Piège du jeu posé dans la zone de combat (0.2.3).</summary>
    public TrapKind Trap { get; set; }
    /// <summary>Nombre de pièges (1 à 3) quand <see cref="Trap"/> n'est pas « aucun ».</summary>
    public int Traps { get; set; } = 2;

    public int Total => Enemies.Sum(e => Math.Max(0, e.Count));

    public MapStop Clone() => new()
    {
        Position = Position, Enemies = Enemies.Select(e => e.Clone()).ToList(), Rhythm = Rhythm,
        GroupSize = GroupSize, DelaySeconds = DelaySeconds, Side = Side,
        Crates = Crates, CrateKind = CrateKind, Loot = Loot, LootItem = LootItem, Relay = Relay, Event = Event,
        GroundItems = GroundItems, GroundLoot = GroundLoot, GroundItem = GroundItem, Trap = Trap, Traps = Traps,
    };
}

/// <summary>Une carte entièrement neuve : son image, son sol et ses étapes.</summary>
public sealed class NewMapSpec
{
    /// <summary>Origine de l'image : « dessinee » (par le logiciel) ou « image » (celle de l'utilisateur).</summary>
    public string Source { get; set; } = SourceDrawn;
    public const string SourceDrawn = "dessinee", SourceImage = "image", SourceAi = "ia";
    /// <summary>Taille de l'image de fond, en pixels (100 pixels = 1 unité du jeu).</summary>
    public int WidthPx { get; set; } = 6000;
    public int HeightPx { get; set; } = 1400;
    /// <summary>Bas et haut du sol praticable, en pixels comptés depuis le bas de l'image.</summary>
    public int FloorBottomPx { get; set; } = 30;
    public int FloorTopPx { get; set; } = 420;
    public List<MapStop> Stops { get; set; } = new();
    /// <summary>
    /// Adversaire de fin (dans la dernière étape) : sa mort termine le niveau (« Stage clear »), sans étape de sortie.
    /// Vide : un boss du jeu présent dans la dernière étape joue ce rôle ; sinon le niveau se termine par le portail.
    /// </summary>
    public string? FinalBoss { get; set; }
    /// <summary>Graine du tirage du butin (un même niveau donne toujours le même butin).</summary>
    public int Seed { get; set; }
    /// <summary>Description de l'image (carte créée par IA), pour la refaire.</summary>
    public string? Prompt { get; set; }
    /// <summary>Ambiance animée sur toute la carte (« pluie », « feuilles »…), vide pour aucune.</summary>
    public string? Ambience { get; set; }
    /// <summary>Flammes posées sur l'image (torches, bougies, feux).</summary>
    public List<MapLight> Lights { get; set; } = new();
    /// <summary>Flammes posées automatiquement sur toute la carte, avec leur support dessiné (« torche », « bougie », « feu »).</summary>
    public string? AutoLights { get; set; }
    /// <summary>
    /// Arène de Survie : lieu de la Survie du jeu qu'elle rejoint (clé de <see cref="Survival.SurvivalBiome"/>, qui donne
    /// la musique, les armes et les objets cassables) ; null = niveau ordinaire. Une arène n'a pas d'étapes : les vagues
    /// sont celles de la Survie.
    /// </summary>
    public string? Arena { get; set; }

    /// <summary>Arène : garder les pièges du lieu tirés au hasard par le jeu (boules, rochers, lance-flammes…).</summary>
    public bool GameHazards { get; set; } = true;

    public NewMapSpec Clone() => new()
    {
        Arena = Arena, GameHazards = GameHazards,
        Seed = Seed, Prompt = Prompt, FinalBoss = FinalBoss, Ambience = Ambience, Lights = Lights.Select(l => l.Clone()).ToList(), AutoLights = AutoLights,
        Source = Source, WidthPx = WidthPx, HeightPx = HeightPx, FloorBottomPx = FloorBottomPx, FloorTopPx = FloorTopPx,
        Stops = Stops.Select(s => s.Clone()).ToList(),
    };
}

/// <summary>
/// Fabrique une carte neuve : SpriteData (l'image découpée en textures de 1024 px), DecorData (image, caméra, sol)
/// et LevelData (départ, étapes avec leurs ennemis, sortie). Les structures sont reprises d'un niveau du jeu
/// servant de modèle, puis entièrement réécrites : rien de la carte ni des ennemis du modèle n'est gardé.
/// </summary>
public static partial class NewMapBuilder
{
    public const int Tile = 1024;
    public const double PxPerUnit = 100;
    public const string TexturesFolder = "decors/mes_niveaux/";
    public const string TemplateLevel = "levels/main_campaign/lvl_stage1_1";
    public const string TemplateExit = "levels/main_campaign/lvl_stage1_2";
    /// <summary>Fin de chapitre du jeu (« Boss Clear » du niveau 1-3) : « Stage clear », fin de chapitre, niveau suivant.</summary>
    public const string TemplateChapterEnd = "levels/main_campaign/lvl_stage1_3";
    /// <summary>Id de la timeline de fin dans la section de sortie (l'id 0 est la musique).</summary>
    private const string EndTimelineId = "5";
    /// <summary>Boss Rush du jeu : « attendre la mort d'un personnage » (fonction 48, vie 0) du combat d'Estel.</summary>
    public const string TemplateBossRun = "levels/challenges/lvl_challenge_01_bossrun_v3";

    /// <summary>
    /// Adversaire dont la mort termine le niveau : celui choisi (<see cref="NewMapSpec.FinalBoss"/>) s'il est bien
    /// dans la dernière étape, sinon un boss du jeu présent dans la dernière étape ; null = fin par le portail.
    /// </summary>
    public static string? FinalBossOf(NewMapSpec s)
    {
        var last = s.Stops.OrderBy(st => st.Position).LastOrDefault();
        if (last == null) return null;
        var present = last.Enemies.Where(e => e.Count > 0).Select(e => e.Character).ToList();
        if (!string.IsNullOrEmpty(s.FinalBoss)) return present.Contains(s.FinalBoss) ? s.FinalBoss : null;
        return present.LastOrDefault(c => LevelBuilder.IsBoss(c) || LevelBuilder.Bosses.Any(b => b.Path == c));
    }
    public const string TemplateDecor = "decors/main_campaign/stage_1/lvl_1/dcr_stage1_1";
    public const string TemplateSprite = "decors/main_campaign/stage_1/lvl_1/png/ul1";
    public const string CacheType = "AssetDependencyCacheData", CacheName = "dependencies";
    public const int MaxEnemiesPerStop = 60, MaxStops = 12, MinWidthPx = 6000, MaxWidthPx = 40000, MaxCrates = 8;

    /// <summary>Objets cassables proposés : objets du jeu, utilisés tels quels.</summary>
    public static readonly (string Path, string Label)[] CrateKinds =
    {
        ("objects/object_barrel_blue", "🛢️ Tonneau"),
        ("objects/object_big_crate", "📦 Grosse caisse"),
        ("objects/object_tactical_box", "🧰 Caisse militaire"),
        ("objects/object_garbage_can", "🗑️ Poubelle"),
        ("objects/object_garbage_standart", "🗑️ Sac poubelle"),
        ("objects/object_vase", "🏺 Vase"),
        ("objects/object_barrel_explosion", "💥 Tonneau explosif"),
    };

    /// <summary>Objets possibles pour un ravitaillement (sans ordre ni poids : voir <see cref="LootWeights"/>).</summary>
    public static IReadOnlyList<string> LootFor(CrateLoot loot, string? item = null) => LootWeights(loot, item).Select(w => w.Item).ToList();

    /// <summary>
    /// Objets d'un ravitaillement et leur poids, proches du jeu d'origine : surtout de l'argent et des pommes,
    /// un poulet de temps en temps, plus rarement une arme ; l'étoile et le poulet doré restent rares.
    /// </summary>
    public static IReadOnlyList<(string Item, double Weight)> LootWeights(CrateLoot loot, string? item = null) => loot switch
    {
        CrateLoot.Apple => new[] { ("objects/pickup_apple", 1.0) },
        CrateLoot.Chicken => new[] { ("objects/pickup_chicken", 1.0) },
        CrateLoot.GoldenChicken => new[] { ("objects/pickup_golden_chicken", 1.0) },
        CrateLoot.Money => new[] { ("objects/pickup_money_small", 3.0), ("objects/pickup_money_big", 1.0) },
        CrateLoot.Star => new[] { ("objects/pickup_star", 1.0) },
        CrateLoot.Weapons => WeaponMix.Select(w => (w, 1.0)).ToArray(),
        CrateLoot.Everything => new[]
        {
            ("objects/pickup_apple", 4.0), ("objects/pickup_money_small", 3.0), ("objects/pickup_chicken", 1.5), ("objects/pickup_money_big", 1.0),
            ("objects/pickup_knife", 1.0), ("objects/pickup_lead_pipe", 1.0), ("objects/pickup_bat", 0.8), ("objects/pickup_tonfa", 0.6),
            ("objects/pickup_katana", 0.4), ("objects/pickup_grenade", 0.4), ("objects/pickup_star", 0.6), ("objects/pickup_golden_chicken", 0.15),
        },
        CrateLoot.Specific => string.IsNullOrEmpty(item) ? Array.Empty<(string, double)>() : new[] { (item, 1.0) },
        CrateLoot.Nothing => Array.Empty<(string, double)>(),
        _ => new[] { ("objects/pickup_apple", 4.0), ("objects/pickup_money_small", 3.0), ("objects/pickup_chicken", 1.5), ("objects/pickup_money_big", 1.0) },
    };

    /// <summary>
    /// Tirage du butin d'une étape : au hasard selon les poids, mais toujours le même pour un même niveau
    /// (graine de la carte + numéro d'étape), et jamais deux fois le même objet de suite quand c'est possible.
    /// </summary>
    public static List<string> DrawLoot(NewMapSpec s, int stopIndex, MapStop stop, int count) =>
        Draw(LootWeights(stop.Loot, stop.LootItem), unchecked(s.Seed * 7919 + (stopIndex + 1) * 104729 + (int)stop.Loot * 31), count);

    /// <summary>Tirage des objets posés au sol d'une étape (même principe que le butin des caisses, autre graine).</summary>
    public static List<string> DrawGround(NewMapSpec s, int stopIndex, MapStop stop, int count) =>
        Draw(LootWeights(stop.GroundLoot, stop.GroundItem), unchecked(s.Seed * 6007 + (stopIndex + 1) * 15485863 + (int)stop.GroundLoot * 37), count);

    private static List<string> Draw(IReadOnlyList<(string Item, double Weight)> weights, int seed, int count)
    {
        var result = new List<string>();
        if (weights.Count == 0 || count <= 0) return result;
        var rnd = new Random(seed);
        string? last = null;
        for (int i = 0; i < count; i++)
        {
            var pool = weights.Count > 1 ? weights.Where(w => w.Item != last).ToList() : weights.ToList();
            double total = pool.Sum(w => w.Weight), r = rnd.NextDouble() * total;
            string pick = pool[^1].Item;
            foreach (var (it, w) in pool) { if (r < w) { pick = it; break; } r -= w; }
            result.Add(pick);
            last = pick;
        }
        return result;
    }

    private static readonly string[] WeaponMix =
    {
        "objects/pickup_knife", "objects/pickup_lead_pipe", "objects/pickup_bat", "objects/pickup_katana",
        "objects/pickup_tonfa", "objects/pickup_hammer", "objects/pickup_shuriken", "objects/pickup_grenade",
    };

    /// <summary>Objets précis proposés (tous présents dans le jeu, utilisés tels quels).</summary>
    public static readonly (string Path, string Label)[] LootItems =
    {
        ("objects/pickup_apple", "🍎 Pomme"), ("objects/pickup_chicken", "🍗 Poulet"), ("objects/pickup_golden_chicken", "🍗✨ Poulet doré"),
        ("objects/pickup_star", "⭐ Étoile (coup spécial)"), ("objects/pickup_money_small", "💰 Petite somme"), ("objects/pickup_money_big", "💰 Grosse somme"),
        ("objects/pickup_knife", "🔪 Couteau"), ("objects/pickup_bigknife", "🔪 Grand couteau"), ("objects/pickup_butcherknife", "🔪 Hachoir"),
        ("objects/pickup_lead_pipe", "🔧 Tuyau"), ("objects/pickup_bat", "🏏 Batte"), ("objects/pickup_nailed_bat", "🏏 Batte à clous"),
        ("objects/pickup_tonfa", "🥢 Tonfa"), ("objects/pickup_hammer", "🔨 Marteau"), ("objects/pickup_axe", "🪓 Hache"),
        ("objects/pickup_katana", "🗡️ Katana"), ("objects/pickup_sword", "⚔️ Épée"), ("objects/pickup_fire_sword", "🔥 Épée de feu"),
        ("objects/pickup_thunder_sword", "⚡ Épée de foudre"), ("objects/pickup_sai", "🔱 Saï"), ("objects/pickup_trident", "🔱 Trident"),
        ("objects/pickup_halberd", "🪓 Hallebarde"), ("objects/pickup_fleau", "⛓️ Fléau"), ("objects/pickup_pool_queue", "🎱 Queue de billard"),
        ("objects/pickup_umbrella", "☂️ Parapluie"), ("objects/pickup_broom", "🧹 Balai"), ("objects/pickup_taser", "⚡ Taser"),
        ("objects/pickup_shuriken", "✴️ Shurikens"), ("objects/pickup_boomrang", "🪃 Boomerang"), ("objects/pickup_grenade", "💣 Grenade"),
        ("objects/pickup_bottle", "🍾 Bouteille"), ("objects/pickup_brick", "🧱 Brique"), ("objects/pickup_bowling_ball", "🎳 Boule de bowling"),
        ("objects/pickup_laser_sabre", "✨ Sabre laser"),
    };

    /// <summary>Largeur conseillée (pixels) pour un nombre d'étapes : chaque zone de combat a sa place.</summary>
    public static int WidthFor(int stops) => Math.Clamp((int)Math.Ceiling((58 + Math.Max(0, stops - 1) * (ArenaWidth + 2)) * PxPerUnit), MinWidthPx, MaxWidthPx);

    /// <summary>Réglages rapides d'une étape : 0 = calme, 1 = normal, 2 = intense.</summary>
    public static void ApplyPreset(MapStop stop, int level, IReadOnlyList<string> enemies)
    {
        int[] counts = level switch { 0 => new[] { 3 }, 1 => new[] { 4, 2 }, _ => new[] { 6, 3, 2 } };
        stop.Enemies = counts.Select((c, i) => new StopEnemy { Character = enemies[i % Math.Max(1, enemies.Count)], Count = c }).ToList();
        (stop.Rhythm, stop.GroupSize, stop.DelaySeconds, stop.Side) = level switch
        {
            0 => (SpawnRhythm.Steady, 1, 4, SpawnSide.Right),
            1 => (SpawnRhythm.Groups, 3, 2, SpawnSide.Both),
            _ => (SpawnRhythm.Groups, 5, 1, SpawnSide.Both),
        };
        (stop.Crates, stop.Loot) = level switch { 0 => (2, CrateLoot.Mix), 1 => (3, CrateLoot.Mix), _ => (4, CrateLoot.Everything) };
    }

    /// <summary>Répartit les étapes régulièrement le long de la carte.</summary>
    public static void Spread(NewMapSpec s)
    {
        int n = s.Stops.Count;
        for (int i = 0; i < n; i++) s.Stops[i].Position = n == 1 ? 0.5 : i / (double)(n - 1);
    }

    /// <summary>Au plus cette distance (unités du jeu, environ un écran) à marcher sans ennemis entre deux zones de combat.</summary>
    public const double MaxWalkGap = 18.0;
    /// <summary>Nombre minimal d'étapes d'une carte neuve (le jeu d'origine en compte souvent davantage).</summary>
    public const int MinStops = 4;

    /// <summary>Nombre d'étapes nécessaire pour qu'il n'y ait jamais plus de <see cref="MaxWalkGap"/> à marcher entre deux combats.</summary>
    public static int StopsNeeded(NewMapSpec s)
    {
        double min = Left + 12.0, max = Math.Max(min, Right(s) - ArenaWidth - 24.0);
        int n = 1 + (int)Math.Ceiling((max - min) / (ArenaWidth + MaxWalkGap) - 1e-9);
        // L'arrivée de la dernière étape à la sortie compte aussi, et la carte doit pouvoir les contenir.
        int fit = 1 + (int)Math.Floor((max - min) / (ArenaWidth + 2) + 1e-9);
        return Math.Clamp(Math.Max(MinStops, n), 1, Math.Min(MaxStops, Math.Max(1, fit)));
    }

    /// <summary>
    /// Ajoute des étapes de relais là où la marche sans ennemis serait trop longue, et au moins <see cref="MinStops"/> étapes.
    /// Un relais reprend les ennemis de l'étape qui le précède, en un peu moins nombreux ; les étapes restent régulièrement réparties.
    /// Renvoie le nombre d'étapes ajoutées.
    /// </summary>
    public static int Densify(NewMapSpec s)
    {
        int k = s.Stops.Count, n = StopsNeeded(s);
        if (k == 0 || n <= k) { Spread(s); return 0; }
        var slots = new MapStop?[n];
        for (int j = 0; j < k; j++) slots[k == 1 ? 0 : (int)Math.Round(j * (n - 1) / (double)(k - 1))] = s.Stops[j];
        MapStop prev = s.Stops[0];
        for (int i = 0; i < n; i++)
        {
            if (slots[i] != null) { prev = slots[i]!; continue; }
            var next = slots.Skip(i + 1).FirstOrDefault(x => x != null) ?? prev;
            slots[i] = Relay(prev, next, s.FinalBoss);
        }
        s.Stops = slots.Select(x => x!).ToList();
        Spread(s);
        return n - k;
    }

    /// <summary>Étape de relais entre deux étapes : les ennemis courants des deux, un peu moins nombreux, sans boss.</summary>
    public static MapStop Relay(MapStop prev, MapStop next, string? finalBoss = null)
    {
        var src = prev.Enemies.Concat(next.Enemies).Where(e => e.Count > 0 && e.Character != finalBoss && !LevelBuilder.Bosses.Any(b => b.Path == e.Character)).ToList();
        var enemies = src.GroupBy(e => e.Character).Select(g => new StopEnemy { Character = g.Key, Count = Math.Max(1, (int)Math.Round(g.Max(e => e.Count) * 0.6)) })
            .Take(3).ToList();
        if (enemies.Count == 0) enemies = prev.Enemies.Where(e => e.Count > 0).Take(1).Select(e => new StopEnemy { Character = e.Character, Count = 3 }).ToList();
        return new MapStop
        {
            Enemies = enemies, Rhythm = SpawnRhythm.Groups, GroupSize = 3, DelaySeconds = 2, Side = SpawnSide.Both,
            Crates = Math.Min(2, Math.Max(1, prev.Crates)), CrateKind = prev.CrateKind, Loot = CrateLoot.Mix, Relay = true,
        };
    }

    /// <summary>Empreinte stable d'un texte (identique d'une exécution à l'autre, contrairement à GetHashCode).</summary>
    public static int StableHash(string text)
    {
        unchecked
        {
            int h = (int)2166136261;
            foreach (char c in text) h = (h ^ c) * 16777619;
            return h == 0 ? 1 : h;
        }
    }

    // Repères de la carte (unités du jeu, y vers le haut) : comme au début du niveau 1-1 qui sert de modèle.
    public const double Left = -13.0, Bottom = -4.0;
    private const double CameraHeight = 13.2;
    public const double ArenaWidth = 22.0, ExitArenaWidth = 19.2;

    public static string SpritePath(string id) => $"{TexturesFolder}{id}/fond";
    public static string DecorPath(string id) => $"{TexturesFolder}{id}/dcr";
    public static string TextureName(string id, int index) => $"{TexturesFolder}{id}/fond_{index}";

    /// <summary>Découpage de l'image en carreaux de 1024 px (de gauche à droite, puis de haut en bas).</summary>
    public static List<(int Index, int X, int Y, int W, int H)> Tiles(int width, int height)
    {
        var list = new List<(int, int, int, int, int)>();
        int i = 0;
        for (int y = 0; y < height; y += Tile)
            for (int x = 0; x < width; x += Tile)
                list.Add((i++, x, y, Math.Min(Tile, width - x), Math.Min(Tile, height - y)));
        return list;
    }

    /// <summary>Textures du jeu (XNB compressé) pour chaque carreau de l'image.</summary>
    public static List<(string Name, byte[] Data)> BuildTextures(string id, RgbaImage image)
    {
        var src = image.Premultiplied ? image : TextureCodec.Premultiply(image);
        var result = new List<(string, byte[])>();
        foreach (var (index, x, y, w, h) in Tiles(src.Width, src.Height))
        {
            var px = new byte[w * h * 4];
            for (int row = 0; row < h; row++)
                Buffer.BlockCopy(src.Pixels, ((y + row) * src.Width + x) * 4, px, row * w * 4, w * 4);
            var tile = new RgbaImage(w, h, px, premultiplied: true);
            result.Add((TextureName(id, index), TextureCodec.Deflate(TextureCodec.BuildXnb(tile))));
        }
        return result;
    }

    public static double Right(NewMapSpec s) => Left + s.WidthPx / PxPerUnit;
    /// <summary>Bord gauche de la dernière zone de caméra, et position de la sortie dans cette zone.</summary>
    public static double ExitArenaX(NewMapSpec s) => Right(s) - 2.5 - ExitArenaWidth;
    /// <summary>
    /// Bord de la sortie : 6 unités après l'entrée de la dernière zone, pour ne pas marcher longtemps sans ennemis.
    /// La bande de déclenchement fait <see cref="ExitTriggerWidth"/> de large ; qu'elle soit ancrée à gauche ou au centre,
    /// elle couvre [X ; X + 3], là où est posé le portail.
    /// </summary>
    public static double ExitTriggerX(NewMapSpec s) => ExitArenaX(s) + 6.0;
    public const double ExitTriggerWidth = 6.0;
    /// <summary>Position du portail de sortie (dans la bande de déclenchement).</summary>
    public static double ExitMarkX(NewMapSpec s) => ExitTriggerX(s) + 1.5;

    /// <summary>Portail de sortie : celui du mode Survie, sans sa condition « mode Survie seulement ».</summary>
    public const string PortalPath = "objects/mes_niveaux/portail_sortie";
    public const string VanillaPortal = "objects/activable_portal";
    public const string PortalSprite = "animatedsprites/sor4/bonuses/sprportal";
    /// <summary>Niveau de Survie d'où vient le modèle du nœud « portail ».</summary>
    public const string TemplatePortalLevel = "levels/survival/lvl_biome_1_a";

    /// <summary>
    /// Copie du portail du mode Survie (même image animée) sans sa fonction d'apparition 113 (« seulement en Survie ») :
    /// comme les boutons des niveaux de Survie qui n'en ont pas, il apparaît dans tous les modes.
    /// </summary>
    public static BigfileEntry BuildPortal(Bigfile bf)
    {
        var src = bf.Find("ActivableData", VanillaPortal) ?? throw new InvalidDataException("Portail du mode Survie introuvable dans le jeu.");
        var m = ProtoMessage.Parse(src.Payload);
        foreach (var f in m.GetAll(6).ToList()) m.Remove(f);
        return new BigfileEntry("ActivableData", PortalPath, m.ToBytes());
    }

    /// <summary>Vrai si ce niveau est une carte neuve (son décor est dans « mes_niveaux »).</summary>
    public static bool IsNewMap(Bigfile bf, string levelPath) =>
        bf.Find("LevelData", levelPath) is { } e && ProtoMessage.Parse(e.Payload).GetMessage(1)?.Get(1)?.String is { } d
        && d.StartsWith("decors/mes_niveaux/", StringComparison.Ordinal);
    public static double Top(NewMapSpec s) => Bottom + s.HeightPx / PxPerUnit;

    /// <summary>
    /// Bord gauche de la zone de combat d'une étape, en unités (la zone fait <see cref="ArenaWidth"/> de large,
    /// comme dans le jeu où la position d'une arène est son bord gauche). La zone reste entière dans la carte.
    /// </summary>
    public static double StopX(NewMapSpec s, MapStop stop)
    {
        // Sans adversaire de fin, la place de la sortie (portail) reste libre à droite ; avec, la dernière étape
        // va jusqu'au bout de la carte : sa mort termine le niveau, rien ne sert après.
        if (s.Arena != null) return ArenaCenter(s) - ArenaWidth / 2;   // arène de Survie : une seule zone, au milieu
        double min = Left + 12.0, max = Right(s) - ArenaWidth - (FinalBossOf(s) != null ? 3.0 : 24.0);
        if (max < min) max = min;
        return min + Math.Clamp(stop.Position, 0, 1) * (max - min);
    }

    public static void Validate(NewMapSpec s, Func<string, bool> characterExists)
    {
        if (s.WidthPx < MinWidthPx || s.WidthPx > MaxWidthPx) throw new InvalidDataException($"La carte doit faire entre {MinWidthPx:N0} et {MaxWidthPx:N0} pixels de large.");
        if (s.HeightPx < 1320 || s.HeightPx > 4096) throw new InvalidDataException("La carte doit faire entre 1 320 et 4 096 pixels de haut.");
        if (s.FloorBottomPx < 0 || s.FloorTopPx - s.FloorBottomPx < 150 || s.FloorTopPx > s.HeightPx)
            throw new InvalidDataException("Le sol doit faire au moins 150 pixels de haut, à l'intérieur de l'image.");
        if (s.Stops.Count == 0) throw new InvalidDataException("La carte n'a aucune étape.");
        if (s.Stops.Count > MaxStops) throw new InvalidDataException($"Au plus {MaxStops} étapes par carte.");
        var xs = s.Stops.Select(st => StopX(s, st)).OrderBy(x => x).ToList();
        for (int i = 1; i < xs.Count; i++)
            if (xs[i] - xs[i - 1] < ArenaWidth + 2)
                throw new InvalidDataException($"La carte est trop courte pour {s.Stops.Count} étapes : il faut au moins {WidthFor(s.Stops.Count):N0} pixels de large.");
        foreach (var st in s.Stops)
        {
            if (st.Total == 0) throw new InvalidDataException("Chaque étape doit avoir au moins un ennemi.");
            if (st.Total > MaxEnemiesPerStop) throw new InvalidDataException($"Au plus {MaxEnemiesPerStop} ennemis par étape.");
            if (st.Crates < 0 || st.Crates > MaxCrates) throw new InvalidDataException($"Au plus {MaxCrates} objets cassables par étape.");
            if (st.Crates > 0 && !CrateKinds.Any(k => k.Path == st.CrateKind)) throw new InvalidDataException("Objet cassable inconnu : " + st.CrateKind);
            foreach (var e in st.Enemies.Where(e => e.Count > 0))
                if (!characterExists(e.Character)) throw new InvalidDataException("Personnage inconnu : " + e.Character);
        }
    }

    // ---------- Encodage ----------

    private static ProtoMessage Fix(double v)
    {
        var m = new ProtoMessage();
        m.SetVarint(1, unchecked((ulong)(long)Math.Round(v * 65536)));
        return m;
    }

    private static ProtoMessage Vec(double x, double y)
    {
        var m = new ProtoMessage();
        m.Insert(ProtoField.CreateMessage(1, Fix(x)));
        m.Insert(ProtoField.CreateMessage(2, Fix(y)));
        return m;
    }

    private static ProtoMessage Ref(string path)
    {
        var m = new ProtoMessage();
        m.Insert(ProtoField.CreateBytes(1, Encoding.UTF8.GetBytes(path)));
        return m;
    }

    // Le jeu lit ses objets avec protobuf-net : le champ qui désigne le type précis d'un objet (sous-type)
    // doit venir AVANT les champs communs, sinon le jeu plante au démarrage
    // (« No parameterless constructor found for DecorObject »). Insert() trie par numéro : on remet donc
    // les sous-types en tête avant d'écrire.
    private static readonly HashSet<int> DecorObjectBase = new() { 1, 2, 3, 4, 5 };
    private static readonly HashSet<int> LevelObjectBase = new() { 1, 2, 20 };

    private static void DecorSubtypesFirst(ProtoMessage obj)
    {
        obj.MoveToFront(n => !DecorObjectBase.Contains(n));
        foreach (var c in obj.GetAll(5)) if (c.AsMessage() is { } child) DecorSubtypesFirst(child);
    }

    private static void LevelSubtypesFirst(ProtoMessage level)
    {
        foreach (var sec in level.GetAll(101).Select(f => f.AsMessage()).OfType<ProtoMessage>())
        {
            sec.MoveToFront(n => !LevelObjectBase.Contains(n));
            if (sec.GetMessage(13) is { } group)
                foreach (var node in group.GetAll(6).Select(f => f.AsMessage()).OfType<ProtoMessage>())
                    node.MoveToFront(n => !LevelObjectBase.Contains(n));
        }
    }

    private static void SetMessage(ProtoMessage parent, int number, ProtoMessage value)
    {
        foreach (var f in parent.GetAll(number).ToList()) parent.Remove(f);
        parent.Insert(ProtoField.CreateMessage(number, value));
    }

    private static void SetString(ProtoMessage parent, int number, string value)
    {
        foreach (var f in parent.GetAll(number).ToList()) parent.Remove(f);
        parent.Insert(ProtoField.CreateBytes(number, Encoding.UTF8.GetBytes(value)));
    }

    private static ProtoMessage Polygon(ProtoMessage zone, IEnumerable<(double X, double Y)> points)
    {
        // Zone (champ 14) : 1 type, 2 { 1 répété = point { 1 x, 2 y } }.
        var pts = new ProtoMessage();
        foreach (var (x, y) in points) pts.Insert(ProtoField.CreateMessage(1, Vec(x, y)));
        SetMessage(zone, 2, pts);
        return zone;
    }

    private static ProtoMessage Copy(ProtoMessage m) => ProtoMessage.Parse(m.ToBytes());

    // ---------- SpriteData ----------

    public static BigfileEntry BuildSprite(Bigfile bf, string id, NewMapSpec s)
    {
        var tpl = ProtoMessage.Parse((bf.Find("SpriteData", TemplateSprite) ?? throw new InvalidDataException("Modèle de sprite introuvable.")).Payload);
        var quadModel = tpl.GetAll(2).First().AsMessage()!;
        var m = new ProtoMessage();
        foreach (var f in tpl.Fields.Where(f => f.Number != 1 && f.Number != 2)) m.Fields.Add(f);
        var size = new ProtoMessage();
        size.SetVarint(1, (ulong)s.WidthPx); size.SetVarint(2, (ulong)s.HeightPx);
        m.Insert(ProtoField.CreateMessage(1, size));
        foreach (var (index, x, y, w, h) in Tiles(s.WidthPx, s.HeightPx))
        {
            var q = Copy(quadModel);
            SetMessage(q, 1, Ref(TextureName(id, index)));
            var bounds = new ProtoMessage();
            bounds.Insert(ProtoField.CreateVarint(1, 0)); bounds.Insert(ProtoField.CreateVarint(2, 0));
            bounds.SetVarint(3, (ulong)s.WidthPx); bounds.SetVarint(4, (ulong)s.HeightPx);
            SetMessage(q, 2, bounds);
            var rect = new ProtoMessage();
            rect.Insert(ProtoField.CreateVarint(1, (ulong)x)); rect.Insert(ProtoField.CreateVarint(2, (ulong)y));
            rect.SetVarint(3, (ulong)w); rect.SetVarint(4, (ulong)h);
            SetMessage(q, 3, rect);
            m.Fields.Add(ProtoField.CreateMessage(2, q));
        }
        // Remet les champs dans l'ordre : 1, puis les carreaux (2), puis le reste.
        var ordered = new ProtoMessage();
        foreach (var f in m.Fields.OrderBy(f => f.Number)) ordered.Fields.Add(f);
        return new BigfileEntry("SpriteData", SpritePath(id), ordered.ToBytes());
    }

    // ---------- DecorData ----------

    private static ProtoMessage? FindObject(ProtoMessage obj, string name, bool withSprite)
    {
        if (obj.Get(1) is { Wire: WireType.LengthDelimited } n && n.String == name && (!withSprite || obj.Get(11) != null)) return obj;
        foreach (var c in obj.GetAll(5))
            if (c.AsMessage() is { } cm && FindObject(cm, name, withSprite) is { } r) return r;
        return null;
    }

    public static BigfileEntry BuildDecor(Bigfile bf, string id, NewMapSpec s)
    {
        var tpl = ProtoMessage.Parse((bf.Find("DecorData", TemplateDecor) ?? throw new InvalidDataException("Modèle de décor introuvable.")).Payload);
        var objects = tpl.GetAll(8).Select(f => f.AsMessage()!).ToList();
        ProtoMessage Top(string name) => objects.First(o => o.Get(1)?.String == name);
        double l = Left, r = Right(s), b = Bottom, t = Top_(s);

        // Caméra : la vue reste dans l'image.
        var camera = Copy(Top("camera"));
        var camChild = camera.GetAll(5).First().AsMessage()!;
        Polygon(camChild.GetMessage(14)!, new[] { (l + 2.5, b), (l + 2.5, b + CameraHeight), (r - 2.5, b + CameraHeight), (r - 2.5, b) });

        // Sol praticable : une seule zone « Walkable », sans trou ni pente.
        var walk = Copy(Top("walkable"));
        var keep = walk.GetAll(5).First(c => c.AsMessage()?.GetMessage(14)?.Get(1)?.Varint == 0);
        foreach (var c in walk.GetAll(5).ToList()) if (c != keep) walk.Remove(c);
        double fb = b + s.FloorBottomPx / PxPerUnit, ft = b + s.FloorTopPx / PxPerUnit;
        // Arène de Survie : on marche dans ce que montre la caméra (on ne sort pas de l'écran).
        double wl = s.Arena != null ? ArenaInset : 0.7, wr = s.Arena != null ? ArenaInset : 0.3;
        Polygon(keep.AsMessage()!.GetMessage(14)!, new[] { (l + wl, fb), (l + wl, ft), (r - wr, ft), (r - wr, fb) });

        // Image : un seul objet décor qui porte le sprite neuf, centré sur la carte.
        var dcr = Copy(Top("DCR"));
        var spriteObj = Copy(FindObject(Top("DCR"), "ul1", withSprite: true) ?? throw new InvalidDataException("Modèle d'image de décor introuvable."));
        foreach (var c in dcr.GetAll(5).ToList()) dcr.Remove(c);
        foreach (var c in spriteObj.GetAll(5).ToList()) spriteObj.Remove(c);
        foreach (var sp in spriteObj.GetAll(11).Skip(1).ToList()) spriteObj.Remove(sp);
        var sprite = spriteObj.GetMessage(11)!;
        SetString(spriteObj, 1, "fond");
        SetMessage(sprite, 1, Ref(SpritePath(id)));
        var pos = new ProtoMessage();
        pos.SetVarint(1, unchecked((ulong)(long)Math.Round((l + r) / 2 * PxPerUnit)));
        pos.SetVarint(2, unchecked((ulong)(long)Math.Round((b + t) / 2 * PxPerUnit)));
        SetMessage(sprite, 2, pos);
        // Ambiance et flammes : objets animés du jeu. Ils passent AVANT l'image dans la liste : à profondeur égale (z = 0),
        // le jeu dessine le premier objet par-dessus les suivants ; placés après, les flammes restaient cachées derrière l'image
        // (vérifié en jeu, 0.1.57).
        foreach (var fx in MapEffects.DecorObjects(bf, s).Objects) dcr.Insert(ProtoField.CreateMessage(5, fx));
        dcr.Insert(ProtoField.CreateMessage(5, spriteObj));

        var m = new ProtoMessage();
        foreach (var f in tpl.Fields.Where(f => f.Number != 8)) m.Fields.Add(f);
        int at = m.Fields.FindIndex(f => f.Number > 8);
        var objs = new[] { camera, walk, dcr }.Select(o => ProtoField.CreateMessage(8, o)).ToList();
        if (at < 0) m.Fields.AddRange(objs); else m.Fields.InsertRange(at, objs);
        foreach (var o in new[] { camera, walk, dcr }) DecorSubtypesFirst(o);
        return new BigfileEntry("DecorData", DecorPath(id), m.ToBytes());
    }

    private static double Top_(NewMapSpec s) => Top(s);

    // ---------- LevelData ----------

    private sealed class Models
    {
        public required ProtoMessage Init, CameraTrigger, Arena, SpawnTimeline, Transition, Exit;
        public required ProtoMessage Spawn, Count, Activate, Crate, ChapterEnd, Portal, WaitDeath, BossBar;
    }

    private static IEnumerable<ProtoMessage> Groups(ProtoMessage level) =>
        level.GetAll(101).Select(f => f.AsMessage()?.GetMessage(13)).OfType<ProtoMessage>();

    private static IEnumerable<ProtoMessage> Nodes(ProtoMessage group) => group.GetAll(6).Select(f => f.AsMessage()).OfType<ProtoMessage>();

    private static IEnumerable<ProtoMessage> Functions(ProtoMessage timeline) =>
        timeline.GetAll(1).Select(k => k.AsMessage()?.GetMessage(2)).OfType<ProtoMessage>();

    private static Models LoadModels(Bigfile bf)
    {
        var lvl = ProtoMessage.Parse((bf.Find("LevelData", TemplateLevel) ?? throw new InvalidDataException("Niveau modèle introuvable.")).Payload);
        var exitLvl = ProtoMessage.Parse((bf.Find("LevelData", TemplateExit) ?? throw new InvalidDataException("Niveau modèle introuvable.")).Payload);
        var sections = lvl.GetAll(101).Select(f => f.AsMessage()!).ToList();
        ProtoMessage Section(ProtoMessage l, string name) =>
            l.GetAll(101).Select(f => f.AsMessage()!).First(s => s.GetMessage(13)?.Get(1)?.String == name);
        var init = Section(lvl, "Init");
        var endLvl = ProtoMessage.Parse((bf.Find("LevelData", TemplateChapterEnd) ?? throw new InvalidDataException("Niveau modèle introuvable.")).Payload);
        var bossClear = Groups(endLvl).SelectMany(Nodes).First(n => n.Get(20)?.String == "Boss Clear" && n.GetMessage(9) is { } t
            && Functions(t).Any(f => f.Get(84) != null) && Functions(t).Any(f => f.Get(11) != null));
        var wave = Section(lvl, "Wave1").GetMessage(13)!;
        var nodes = Nodes(wave).ToList();
        var spawnTl = nodes.First(n => n.GetMessage(9) is { } t && Functions(t).Any(f => f.Get(44) != null) && Functions(t).Any(f => f.Get(19) != null));
        var fns = Functions(spawnTl.GetMessage(9)!).ToList();
        return new Models
        {
            Init = init,
            CameraTrigger = nodes.First(n => n.Get(3) != null),
            Arena = nodes.First(n => n.Get(6) != null),
            SpawnTimeline = spawnTl,
            Transition = nodes.First(n => n.Get(20)?.String == "fast transition"),
            Exit = Section(exitLvl, "NextLevel"),
            Spawn = fns.First(f => f.Get(44) != null),
            Count = Nodes(wave).Select(n => n.GetMessage(9)).OfType<ProtoMessage>().SelectMany(Functions).First(f => f.GetMessage(23) is { } c && c.Get(4) == null && c.Get(2)?.Varint == 1),
            Activate = fns.First(f => f.Get(19) != null),
            // Objet cassable le plus courant du jeu : un objet, un contenu (champs 4, 5, 7 = 0, 1, 0).
            Crate = Groups(lvl).SelectMany(Nodes).First(n => n.GetMessage(11) is { } d && d.GetAll(2).Count() == 1
                && d.Get(4)?.Varint == 0 && d.Get(5)?.Varint == 1 && d.Get(7)?.Varint == 0),
            ChapterEnd = bossClear,
            // Fonction 54 des introductions de boss du jeu (1-3 : juste après l'arrivée de Diva) : barre de vie du boss en bas.
            BossBar = Groups(endLvl).SelectMany(Nodes).Select(n => n.GetMessage(9)).OfType<ProtoMessage>().SelectMany(Functions).First(f => f.Get(54) != null),
            Portal = Groups(ProtoMessage.Parse((bf.Find("LevelData", TemplatePortalLevel) ?? throw new InvalidDataException("Niveau de Survie modèle introuvable.")).Payload))
                .SelectMany(Nodes).First(n => n.GetMessage(21)?.GetMessage(1)?.Get(1)?.String == VanillaPortal),
            WaitDeath = Groups(ProtoMessage.Parse((bf.Find("LevelData", TemplateBossRun) ?? throw new InvalidDataException("Boss Rush modèle introuvable.")).Payload))
                .SelectMany(Nodes).Where(n => n.Get(20)?.String == "Kill enemies").Select(n => n.GetMessage(9)).OfType<ProtoMessage>()
                .SelectMany(Functions).First(f => f.GetMessage(48) is { } w && w.Get(3)?.Varint == 1),
        };
    }

    private static void SetPosition(ProtoMessage node, double x, double y) => SetMessage(node, 2, Vec(x, y));

    private static ProtoMessage ActivateFn(Models md, string timelineId)
    {
        var fn = Copy(md.Activate);
        SetMessage(fn.GetMessage(19)!, 1, Ref(timelineId));
        return fn;
    }

    private static ProtoMessage SpawnFn(Models md, string character, int location)
    {
        var fn = Copy(md.Spawn);
        var sp = fn.GetMessage(44)!;
        SetMessage(sp, 1, Ref(character));
        var flags = sp.GetAll(15).ToList();
        for (int i = 0; i < flags.Count; i++) flags[i].Varint = i == location ? 1UL : 0UL;
        return fn;
    }

    private static ProtoMessage CountFn(Models md, int remaining)
    {
        var fn = Copy(md.Count);
        fn.GetMessage(23)!.SetVarint(2, (ulong)remaining);
        return fn;
    }

    private static ProtoMessage Keyframe(int time, ProtoMessage fn)
    {
        var k = new ProtoMessage();
        k.Insert(ProtoField.CreateVarint(1, (ulong)time));
        k.Insert(ProtoField.CreateMessage(2, fn));
        return k;
    }

    // Emplacements d'apparition (ordre du jeu) : 1 = gauche, 4 = droite.
    private const int LocLeft = 1, LocRight = 4;

    /// <summary>Ordre d'arrivée des ennemis d'une étape : les types sont mêlés (A, B, A, B…).</summary>
    public static List<string> Order(MapStop stop, string? last = null)
    {
        var queues = stop.Enemies.Where(e => e.Count > 0).Select(e => (e.Character, Left: e.Count)).ToList();
        var order = new List<string>();
        while (queues.Any(q => q.Left > 0))
            for (int i = 0; i < queues.Count; i++)
                if (queues[i].Left > 0) { order.Add(queues[i].Character); queues[i] = (queues[i].Character, queues[i].Left - 1); }
        // L'adversaire de fin arrive en dernier, comme les boss du jeu.
        if (last != null && order.Remove(last)) order.Add(last);
        return order;
    }

    /// <summary>Unités de temps de la vague : 1 unité = 10 images = 1/6 s (comme 1-2, 2-1, 6-1 du jeu).</summary>
    private const int WaveStep = 10, UnitsPerSecond = 6, SpawnGap = 2, EndSlack = 60;

    /// <summary>
    /// Images clés de la vague : (instant en unités, fonction). Comme dans les niveaux du jeu, les ennemis
    /// d'un même groupe arrivent l'un après l'autre (jamais plus d'un par instant) et la vague dure
    /// encore 10 s après sa dernière action.
    /// </summary>
    private static List<(int T, ProtoMessage Fn)> WaveKeys(Models md, MapStop stop, string? last = null)
    {
        var order = Order(stop, last);
        var keys = new List<(int, ProtoMessage)>();
        int Loc(int i) => stop.Side switch { SpawnSide.Left => LocLeft, SpawnSide.Right => LocRight, _ => i % 2 == 0 ? LocRight : LocLeft };
        int delay = Math.Clamp(stop.DelaySeconds, 1, 30) * UnitsPerSecond;
        int t = 0;
        switch (stop.Rhythm)
        {
            case SpawnRhythm.Together:
                for (int i = 0; i < order.Count; i++) { keys.Add((t, SpawnFn(md, order[i], Loc(i)))); t += SpawnGap; }
                break;
            case SpawnRhythm.Steady:
                for (int i = 0; i < order.Count; i++) { keys.Add((t, SpawnFn(md, order[i], Loc(i)))); t += delay; }
                break;
            default:
                int size = Math.Clamp(stop.GroupSize, 1, 20);
                for (int i = 0; i < order.Count; i += size)
                {
                    if (i > 0) { keys.Add((t, CountFn(md, 1))); t += delay; }
                    for (int j = i; j < Math.Min(order.Count, i + size); j++) { keys.Add((t, SpawnFn(md, order[j], Loc(j)))); t += SpawnGap; }
                }
                break;
        }
        keys.Add((t + UnitsPerSecond, ActivateFn(md, "1")));
        return keys;
    }

    private static ProtoMessage StopSection(Models md, NewMapSpec s, MapStop stop, int index, string? finalBoss = null, MapEffects.Templates? fx = null, Bigfile? bf = null)
    {
        // Objets posés au sol et pièges (0.2.3).
        var placed = bf == null ? new List<ProtoMessage>() : MapEffects.PlacedNodes(bf, s, stop).ToList();
        double x = StopX(s, stop), y = Bottom + (s.FloorBottomPx + s.FloorTopPx) / 2.0 / PxPerUnit;
        // Événement d'étape : les ennemis qui sortent de la grille ne sont plus amenés par la vague.
        var gateEnemies = Order(stop, finalBoss).Where(c => c != finalBoss).Take(MapEffects.GateCount(stop)).ToList();
        var waveStop = stop;
        if (gateEnemies.Count > 0)
        {
            waveStop = stop.Clone();
            foreach (var c in gateEnemies) waveStop.Enemies.First(e => e.Character == c && e.Count > 0).Count--;
        }
        var evt = fx != null && stop.Event != StopEvent.None
            ? MapEffects.StopEventNodes(fx, stop, x, Bottom + s.FloorBottomPx / PxPerUnit, Bottom + s.FloorTopPx / PxPerUnit, gateEnemies)
            : (Nodes: new List<ProtoMessage>(), Keys: new List<(int T, ProtoMessage Fn)>());
        var group = new ProtoMessage();
        SetString(group, 1, $"Etape{index + 1}");

        var cam = Copy(md.CameraTrigger);
        SetId(cam, 0);
        SetPosition(cam, x + 6.2, y);
        SetMessage(cam.GetMessage(3)!, 1, ActivateFn(md, "0"));

        var tl = Copy(md.SpawnTimeline);
        SetId(tl, 0);
        SetPosition(tl, x + 2, y + 5);
        var timeline = tl.GetMessage(9)!;
        foreach (var k in timeline.GetAll(1).ToList()) timeline.Remove(k);
        var keys = waveStop.Total > 0 ? WaveKeys(md, waveStop, finalBoss) : new List<(int T, ProtoMessage Fn)> { (6, ActivateFn(md, "1")) };
        if (finalBoss != null)
        {
            // Dernière étape avec un adversaire de fin : pas de flèche « GO » ; dès qu'il arrive, la fin du niveau
            // attend sa mort (comme les combats de boss du jeu), puis « Stage clear ».
            keys.RemoveAt(keys.Count - 1);
            int at = keys.FindIndex(k => k.Fn.GetMessage(44)?.GetMessage(1)?.Get(1)?.String == finalBoss);
            keys.Insert(at + 1, (keys[at].T + 1, Copy(md.BossBar)));
            keys.Insert(at + 2, (keys[at].T + 2, ActivateFn(md, EndTimelineId)));
        }
        keys = keys.Concat(evt.Keys).OrderBy(k => k.T).ToList();
        foreach (var (t, fn) in keys) timeline.Fields.Add(ProtoField.CreateMessage(1, Keyframe(t, fn)));
        timeline.SetVarint(2, (ulong)(keys.Max(k => k.T) + EndSlack));
        timeline.SetVarint(4, WaveStep);
        var ordered = new ProtoMessage();
        foreach (var f in timeline.Fields.OrderBy(f => f.Number)) ordered.Fields.Add(f);
        SetMessage(tl, 9, ordered);

        var arena = Copy(md.Arena);
        SetId(arena, 0);
        SetPosition(arena, x, y);
        SetMessage(arena.GetMessage(6)!, 1, Fix(ArenaWidth));

        var tr = Copy(md.Transition);
        SetId(tr, 1);
        SetPosition(tr, x - 12, y + 2);
        // « Attendre la fin des vagues 0 » au lieu de « 0, 1, 2 » du modèle.
        foreach (var fn in Functions(tr.GetMessage(9)!))
            if (fn.GetMessage(25) is { } w) SetMessage(w, 1, Ref("0"));

        var main = finalBoss == null ? new[] { cam, tl, arena, tr } : new[] { cam, tl, arena, BossEnd(md, finalBoss, x, y) };
        foreach (var n in main.Concat(CrateNodes(md, s, stop, x)).Concat(evt.Nodes).Concat(placed))
            group.Fields.Add(ProtoField.CreateMessage(6, n));
        group.SetVarint(7, 0);
        group.SetVarint(17, unchecked((ulong)-1L));
        group.SetVarint(20, unchecked((ulong)-1L));

        var section = new ProtoMessage();
        section.Insert(ProtoField.CreateMessage(13, group));
        SetId(section, -1);
        SetPosition(section, x, y);
        return section;
    }

    /// <summary>
    /// Fin du niveau à la mort de l'adversaire de fin : « Boss Clear » du niveau 1-3 (son du coup final, ennemis restants
    /// retirés, « Stage clear », fin de chapitre, niveau suivant), précédé de « attendre sa mort » du Boss Rush.
    /// </summary>
    private static ProtoMessage BossEnd(Models md, string boss, double x, double y)
    {
        var end = Copy(md.ChapterEnd);
        SetId(end, long.Parse(EndTimelineId));
        SetPosition(end, x + 4, y + 4);
        var tl = end.GetMessage(9)!;
        var keep = new List<(int T, ProtoMessage Fn)>();
        foreach (var k in tl.GetAll(1).ToList())
        {
            var km = k.AsMessage()!;
            var fn = km.GetMessage(2);
            tl.Remove(k);
            // Comme la sortie : seulement « Stage clear », fin de chapitre et niveau suivant (rien d'autre du niveau 1-3).
            if (fn == null || (fn.Get(83) == null && fn.Get(84) == null && fn.Get(11) == null)) continue;
            keep.Add(((int)(km.Get(1)?.Varint ?? 0), fn));
        }
        var wait = Copy(md.WaitDeath);
        SetMessage(wait.GetMessage(48)!, 2, Ref(boss));
        var keys = keep.Select(k => (T: k.T + 1, k.Fn)).Prepend((T: 0, Fn: wait)).ToList();
        var ordered = new ProtoMessage();
        foreach (var (t, fn) in keys) ordered.Fields.Add(ProtoField.CreateMessage(1, Keyframe(t, fn)));
        foreach (var f in tl.Fields.Where(f => f.Number != 1)) ordered.Fields.Add(f);
        ordered.SetVarint(2, (ulong)(keys.Max(k => k.T) + 4));
        ordered.SetVarint(3, 0); // inactive : c'est l'arrivée de l'adversaire qui la lance
        var sorted = new ProtoMessage();
        foreach (var f in ordered.Fields.OrderBy(f => f.Number)) sorted.Fields.Add(f);
        SetMessage(end, 9, sorted);
        return end;
    }

    private static void SetId(ProtoMessage node, long id)
    {
        foreach (var f in node.GetAll(1).ToList()) node.Remove(f);
        node.Insert(ProtoField.CreateVarint(1, unchecked((ulong)id)));
    }

    /// <summary>
    /// Objets cassables de l'étape, répartis dans la zone de combat, en quinconce sur la profondeur du sol.
    /// Le contenu alterne selon le ravitaillement choisi (vide si « rien »).
    /// </summary>
    public static List<(double X, double Y, string Object, string? Pickup)> CratePlaces(NewMapSpec s, MapStop stop)
    {
        var list = new List<(double, double, string, string?)>();
        int n = Math.Clamp(stop.Crates, 0, MaxCrates);
        if (n == 0) return list;
        var loot = DrawLoot(s, Math.Max(0, s.Stops.IndexOf(stop)), stop, n);
        double x0 = StopX(s, stop) + 3, span = ArenaWidth - 6;
        double yLow = Bottom + s.FloorBottomPx / PxPerUnit + 0.6, yHigh = Bottom + s.FloorTopPx / PxPerUnit - 0.6;
        for (int i = 0; i < n; i++)
        {
            double x = x0 + (n == 1 ? span / 2 : span * i / (n - 1));
            double y = i % 2 == 0 ? yHigh : yLow;
            list.Add((x, y, stop.CrateKind, loot.Count == 0 ? null : loot[i]));
        }
        return list;
    }

    private static IEnumerable<ProtoMessage> CrateNodes(Models md, NewMapSpec s, MapStop stop, double arenaX)
    {
        int id = 10;
        foreach (var (x, y, obj, pickup) in CratePlaces(s, stop))
        {
            var node = Copy(md.Crate);
            SetId(node, id++);
            SetPosition(node, x, y);
            var d = node.GetMessage(11)!;
            SetMessage(d, 1, Ref(obj));
            foreach (var f in d.GetAll(2).ToList()) d.Remove(f);
            d.Insert(ProtoField.CreateMessage(2, Ref(pickup ?? "")));
            yield return node;
        }
    }

    private static ProtoMessage ExitSection(Models md, NewMapSpec s)
    {
        // Section de sortie du niveau 1-2 : la musique, la dernière zone de caméra et la sortie à droite.
        var sec = Copy(md.Exit);
        var group = sec.GetMessage(13)!;
        double r = Right(s), y = Bottom + (s.FloorBottomPx + s.FloorTopPx) / 2.0 / PxPerUnit;
        foreach (var n in Nodes(group))
        {
            if (n.Get(8) != null)
            {
                // Comme la sortie du niveau 1-2 : une bande haute, à l'intérieur de la dernière zone
                // (6 unités après son bord gauche, sous le portail), qui couvre tout le sol quelle que soit la façon dont le jeu
                // l'ancre (bas ou centre), et qui se déclenche dès qu'on y entre.
                double floorLow = Bottom + s.FloorBottomPx / PxPerUnit, floorH = (s.FloorTopPx - s.FloorBottomPx) / PxPerUnit;
                SetPosition(n, ExitTriggerX(s), floorLow - 1);
                var trig = n.GetMessage(8)!;
                SetMessage(trig, 1, Vec(ExitTriggerWidth, floorH + 20));
                var walk = new ProtoMessage();
                walk.SetVarint(1, 0); walk.SetVarint(2, 0);
                SetMessage(trig, 5, walk);
            }
            else if (n.Get(6) != null) SetPosition(n, ExitArenaX(s), y);
        }
        // Comme toutes les fins de chapitre du jeu (1-3, 2-3… 12-3, Boss Rush) : la sortie lance « Stage clear »,
        // la fin de chapitre (fonction 84), puis le niveau suivant. Un simple « niveau suivant » fait chercher au jeu
        // un 2e niveau dans le chapitre, et il plante quand il n'y en a pas (IndexOutOfRange dans on_next).
        var trigNode = Nodes(group).First(n => n.Get(8) != null);
        var holder = trigNode.GetMessage(8)!.GetMessage(3)!.GetMessage(3)!;
        SetMessage(holder, 1, ActivateFn(md, EndTimelineId));
        var end = Copy(md.ChapterEnd);
        SetId(end, long.Parse(EndTimelineId));
        SetPosition(end, ExitTriggerX(s), y + 4);
        var tl = end.GetMessage(9)!;
        foreach (var k in tl.GetAll(1).ToList())
        {
            var fn = k.AsMessage()?.GetMessage(2);
            if (fn == null || (fn.Get(83) == null && fn.Get(84) == null && fn.Get(11) == null)) tl.Remove(k);
        }
        tl.SetVarint(3, 0); // inactive : c'est la sortie qui la lance
        SetMessage(end, 9, tl);
        int last = group.Fields.FindLastIndex(f => f.Number == 6);
        group.Fields.Insert(last + 1, ProtoField.CreateMessage(6, end));
        // Le portail du mode Survie, posé sur la bande de sortie : c'est lui qu'on voit, la bande fait le reste.
        var portal = Copy(md.Portal);
        var act = portal.GetMessage(21)!;
        SetMessage(act, 1, Ref(PortalPath));
        SetMessage(portal, 21, act);
        SetId(portal, 7);
        SetPosition(portal, ExitMarkX(s), y);
        group.Fields.Insert(group.Fields.FindLastIndex(f => f.Number == 6) + 1, ProtoField.CreateMessage(6, portal));
        return sec;
    }

    /// <summary>Le niveau joué sur la carte neuve.</summary>
    public static BigfileEntry BuildLevel(Bigfile bf, string id, string levelPath, NewMapSpec s)
    {
        var md = LoadModels(bf);
        var tpl = ProtoMessage.Parse(bf.Find("LevelData", TemplateLevel)!.Payload);
        var m = new ProtoMessage();
        foreach (var f in tpl.Fields.Where(f => f.Number != 101)) m.Fields.Add(f);
        SetMessage(m, 1, Ref(DecorPath(id)));
        var sections = new List<ProtoMessage> { Copy(md.Init) };
        var stops = s.Stops.OrderBy(st => st.Position).ToList();
        string? boss = FinalBossOf(s);
        var fx = stops.Any(st => st.Event != StopEvent.None) ? MapEffects.LoadTemplates(bf) : null;
        for (int i = 0; i < stops.Count; i++) sections.Add(StopSection(md, s, stops[i], i, i == stops.Count - 1 ? boss : null, fx, bf));
        // Sans adversaire de fin : étape de sortie avec le portail. Avec : le niveau se termine à sa mort.
        if (boss == null) sections.Add(ExitSection(md, s));
        foreach (var sec in sections) m.Fields.Add(ProtoField.CreateMessage(101, sec));
        var ordered = new ProtoMessage();
        foreach (var f in m.Fields.OrderBy(f => f.Number)) ordered.Fields.Add(f);
        LevelSubtypesFirst(ordered);
        return new BigfileEntry("LevelData", levelPath, ordered.ToBytes());
    }

    // ---------- Cache des dépendances ----------

    /// <summary>Ajoute (ou remplace) les dépendances directes des nouvelles ressources dans le cache du jeu.</summary>
    public static void RegisterDependencies(Bigfile bf, IEnumerable<(string Name, string Type, IEnumerable<(string Name, string Type)> Deps)> assets)
    {
        int idx = bf.Entries.FindIndex(e => e.TypeName == CacheType && e.Name == CacheName);
        if (idx < 0) return;
        var cache = ProtoMessage.Parse(bf.Entries[idx].Payload);
        var list = assets.ToList();
        var keys = list.Select(a => (a.Name, a.Type)).ToHashSet();
        foreach (var f in cache.Fields.ToList())
        {
            if (f.Number is not (1 or 2)) continue;
            // Lecture rapide de la clé sans décoder tout le cache.
            var key = f.AsMessage()?.GetMessage(1);
            if (key == null) continue;
            if (key.Get(1)?.String is { } n && key.Get(2)?.String is { } t && keys.Contains((n, t))) cache.Remove(f);
        }
        foreach (int field in new[] { 1, 2 })
            foreach (var a in list)
            {
                var e = new ProtoMessage();
                e.Insert(ProtoField.CreateMessage(1, Key(a.Name, a.Type)));
                foreach (var d in a.Deps.Distinct()) e.Fields.Add(ProtoField.CreateMessage(2, Key(d.Name, d.Type)));
                int at = cache.Fields.FindLastIndex(x => x.Number == field);
                cache.Fields.Insert(at + 1, ProtoField.CreateMessage(field, e));
            }
        cache.Insert(ProtoField.CreateVarint(999999, 0)); // marque le message comme modifié
        cache.Remove(cache.Get(999999)!);
        bf.Entries[idx] = new BigfileEntry(CacheType, CacheName, cache.ToBytes());
    }

    private static ProtoMessage Key(string name, string type)
    {
        var k = new ProtoMessage();
        k.Insert(ProtoField.CreateBytes(1, Encoding.UTF8.GetBytes(name)));
        k.Insert(ProtoField.CreateBytes(2, Encoding.UTF8.GetBytes(type)));
        return k;
    }

    /// <summary>Toutes les entrées d'une carte neuve (sprite, décor, niveau) et la mise à jour du cache.</summary>
    public static List<BigfileEntry> Write(Bigfile bf, string id, string levelPath, NewMapSpec spec)
    {
        // Copie de travail : relais contre les longues marches sans ennemis, graine du butin propre au niveau.
        var s = spec.Clone();
        Densify(s);
        if (s.Seed == 0) s.Seed = StableHash(id);
        var chars = bf.OfType("CharacterData").Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        Validate(s, chars.Contains);
        // Adversaire de fin qui n'est pas un boss du jeu : une copie marquée « boss », pour avoir sa barre de vie en bas.
        var bossCopy = FinalBossOf(s) is { } fb ? BossCopy(bf, fb) : null;
        if (bossCopy != null)
        {
            foreach (var e in s.Stops[^1].Enemies.Where(e => e.Character == bossCopy.Value.Original)) e.Character = bossCopy.Value.Entry.Name;
            s.FinalBoss = bossCopy.Value.Entry.Name;
        }
        foreach (var c in s.Stops.SelectMany(st => CratePlaces(s, st)))
        {
            if (bf.Find("DestroyableObjectData", c.Object) == null) throw new InvalidDataException("Objet cassable absent du jeu : " + c.Object);
            if (c.Pickup != null && bf.Find("PickupData", c.Pickup) == null) throw new InvalidDataException("Ravitaillement absent du jeu : " + c.Pickup);
        }
        foreach (var (name, type) in MapEffects.PlacedDeps(s))
            if (bf.Find(type, name) == null) throw new InvalidDataException(type == "HazardData"
                ? "Piège absent de votre jeu (il vient peut-être d'un contenu téléchargeable) : " + name
                : "Objet à ramasser absent du jeu : " + name);
        var entries = new List<BigfileEntry> { BuildSprite(bf, id, s), BuildDecor(bf, id, s), BuildLevel(bf, id, levelPath, s), BuildPortal(bf) };
        if (bossCopy != null) entries.Add(bossCopy.Value.Entry);
        foreach (var entry in entries)
        {
            int i = bf.Entries.FindIndex(e => e.TypeName == entry.TypeName && e.Name == entry.Name);
            if (i >= 0) bf.Entries[i] = entry; else bf.Entries.Add(entry);
        }
        var characters = s.Stops.SelectMany(st => st.Enemies).Where(e => e.Count > 0).Select(e => (e.Character, "CharacterData"))
            .Concat(s.Stops.SelectMany(st => CratePlaces(s, st)).SelectMany(c =>
                c.Pickup == null ? new[] { (c.Object, "DestroyableObjectData") } : new[] { (c.Object, "DestroyableObjectData"), (c.Pickup, "PickupData") }))
            .Append(("gui/gui_stage_clear", "GuiNodeData")) // « Stage clear » de la fin de chapitre (comme 1-3)
            .Append((PortalPath, "ActivableData"))           // portail de sortie
            .Concat(MapEffects.EventDeps(s))                 // grille, porte, lance-flammes
            .Concat(MapEffects.PlacedDeps(s))                // objets au sol, pièges
            .Distinct();
        // Dépendances du modèle de départ (Init) et de la sortie : le décor, les personnages, les objets et l'écran de fin.
        RegisterDependencies(bf, new (string, string, IEnumerable<(string, string)>)[]
        {
            (SpritePath(id), "SpriteData", Tiles(s.WidthPx, s.HeightPx).Select(t => (TextureName(id, t.Index), "TextureProxy"))),
            (DecorPath(id), "DecorData", MapEffects.DecorObjects(bf, s).Deps.Prepend((SpritePath(id), "SpriteData"))),
            (PortalPath, "ActivableData", new[] { (PortalSprite, "AnimatedSpriteData") }),
            (levelPath, "LevelData", characters.Prepend((DecorPath(id), "DecorData"))),
        }.Concat(bossCopy is { } bc ? new[] { (bc.Entry.Name, "CharacterData", (IEnumerable<(string, string)>)DepsOf(bf, bc.Original, "CharacterData")) } : Array.Empty<(string, string, IEnumerable<(string, string)>)>()));
        return entries;
    }

    /// <summary>Dossier des copies « boss » des adversaires de fin ordinaires.</summary>
    public const string BossCopyFolder = "characters/mes_niveaux/fin/";
    /// <summary>Champ 25 des personnages du jeu : 1 pour tous les boss (Diva, Commissaire… doubles), 0 pour les autres.</summary>
    private const int FBossFlag = 25;

    /// <summary>
    /// Copie d'un personnage ordinaire marquée « boss » (champ 25), pour l'adversaire de fin ; null si c'est déjà un boss du jeu.
    /// </summary>
    public static (BigfileEntry Entry, string Original)? BossCopy(Bigfile bf, string character)
    {
        if (character.StartsWith(BossCopyFolder, StringComparison.Ordinal)) return null;
        var e = bf.Find("CharacterData", character) ?? throw new InvalidDataException("Personnage absent du jeu : " + character);
        var m = ProtoMessage.Parse(e.Payload);
        if (m.Get(FBossFlag)?.Varint == 1) return null;
        m.SetVarint(FBossFlag, 1);
        return (new BigfileEntry("CharacterData", BossCopyFolder + character[(character.LastIndexOf('/') + 1)..], m.ToBytes()), character);
    }

    /// <summary>Dépendances d'un élément du jeu, lues dans le cache des dépendances.</summary>
    public static List<(string Name, string Type)> DepsOf(Bigfile bf, string name, string type)
    {
        var list = new List<(string, string)>();
        if (bf.Find(CacheType, CacheName) is not { } c) return list;
        foreach (var f in ProtoMessage.Parse(c.Payload).GetAll(1))
        {
            var entry = f.AsMessage();
            var key = entry?.GetMessage(1);
            if (key?.Get(1)?.String != name || key.Get(2)?.String != type) continue;
            foreach (var d in entry!.GetAll(2).Select(x => x.AsMessage()).OfType<ProtoMessage>())
                if (d.Get(1)?.String is { } dn && d.Get(2)?.String is { } dt) list.Add((dn, dt));
            break;
        }
        return list;
    }
}
