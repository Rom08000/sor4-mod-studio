using System.Text;
using System.Text.RegularExpressions;
using Sor4.Core.Formats;
using Sor4.Core.Tweaks;

namespace Sor4.Core.Levels;

/// <summary>
/// Un niveau créé par l'utilisateur : une suite d'étapes, chacune bâtie sur la carte et le scénario d'un niveau du jeu,
/// avec ses propres ennemis, leur nombre et un boss de fin.
/// </summary>
public sealed class CustomLevel
{
    /// <summary>Identifiant stable (ne change pas si le nom change : les histoires s'y réfèrent).</summary>
    public string Id { get; set; } = Guid.NewGuid().ToString("N")[..8];
    public string Name { get; set; } = "";
    /// <summary>Niveau du jeu servant de fond de carte à chaque étape (chemin LevelData).</summary>
    public List<string> Stages { get; set; } = new();
    /// <summary>Ennemis choisis (chemins CharacterData). Vide = ennemis d'origine.</summary>
    public List<string> Enemies { get; set; } = new();
    /// <summary>Nombre d'ennemis : 1 = comme à l'origine, 2 = deux fois plus…</summary>
    public double EnemyFactor { get; set; } = 1.0;
    /// <summary>Boss de fin (chemin CharacterData), null = aucun changement.</summary>
    public string? Boss { get; set; }
    /// <summary>Carte entièrement neuve (image, sol, étapes et ennemis) ; null = étapes copiées de cartes du jeu.</summary>
    public NewMapSpec? Map { get; set; }
    /// <summary>Nom du sous-dossier du niveau dans le dossier des niveaux (cartes neuves) ; null = pas encore rangé.</summary>
    public string? FolderName { get; set; }

    public CustomLevel Clone() => new()
    {
        Id = Id, Name = Name, Stages = Stages.ToList(), Enemies = Enemies.ToList(), EnemyFactor = EnemyFactor, Boss = Boss,
        Map = Map?.Clone(), FolderName = FolderName,
    };

    public const string Folder = "levels/mes_niveaux/";
    public string StagePath(int index) => $"{Folder}{Id}/etape{index + 1}";
    /// <summary>Vrai pour une arène de Survie (elle ne va pas dans les histoires).</summary>
    public bool IsArena => Map?.Arena != null;
    public IEnumerable<string> StagePaths() => Map != null ? new[] { StagePath(0) } : Stages.Select((_, i) => StagePath(i));
}

public sealed record LevelBase(string Path, string Label, bool HasBoss, int Spawns, int Placed)
{
    /// <summary>Nombre d'ennemis attendu avec ce multiplicateur (les ennemis déjà placés ne changent pas).</summary>
    public int Estimate(double factor) => Math.Max(Spawns == 0 ? 0 : 1, (int)Math.Round(Spawns * factor)) + Placed;
}
public sealed record EnemyKind(string Path, string Label, string Group);
public sealed record BossKind(string Path, string Label);

/// <summary>Lecture et fabrication des niveaux (format LevelData du build 10813006).</summary>
public static class LevelBuilder
{
    public const string LevelType = "LevelData", CharacterType = "CharacterData";
    public const double MinFactor = 0.5, MaxFactor = 3.0;
    public const int MaxStages = 8;
    // LevelData : 101 répété = sections ; section 13 { 1 nom, 6 répété = événements } ;
    // événement 9 = liste d'actions { 1 répété = action { 1 numéro, 2 { 44 = apparition { 1 { 1 personnage } } } } } ;
    // événement 4 = ennemi placé { 1 { 1 personnage } }.
    private const int FSection = 101, FSectionBody = 13, FEvent = 6, FActions = 9, FAction = 1, FActionId = 1, FActionBody = 2, FSpawn = 44, FPlaced = 4;

    /// <summary>Boss proposés : versions « Survie » du jeu, faites pour apparaître sans mise en scène.</summary>
    public static readonly (string Path, string Label)[] Bosses =
    {
        ("characters/sor4_enemies/diva/chrsor4diva_survival", "Diva"),
        ("characters/sor4_enemies/commisser/chrsor4commisser_survival", "Le Commissaire"),
        ("characters/sor4_enemies/nora/chrsor4norabosssurvival", "Nora"),
        ("characters/sor4_enemies/estel/chrsor4estel_survival", "Estel"),
        ("characters/sor4_enemies/barbon/chrsor4barbonsurvival", "Barbon"),
        ("characters/sor4_enemies/shiva/chrsor4shivasurvival", "Shiva"),
        ("characters/sor4_enemies/max/chrsor4maxsurvival", "Max"),
        ("characters/sor4_enemies/kwashi/chrsor4kwashi_survival", "DJ K-Washi"),
        ("characters/sor4_enemies/mry/chrsor4mrysurvival", "Mr. Y"),
        ("characters/sor4_enemies/msy/chrsor4msysurvival", "Ms. Y"),
        ("characters/sor4_enemies/bigben/chrsor4bigbenboss", "Big Ben"),
        ("characters/sor4_enemies/koobo/chrsor4koobo", "Koobo (robot)"),
        ("characters/sor4_enemies/diva/chrsor4kalaas_survival", "Kalaas"),
        ("characters/sor4_enemies/diva/chrsor4mariah_survival", "Mariah"),
        ("characters/sor4_enemies/doppelgangers/chrsor4axel_boss", "Axel (double)"),
        ("characters/sor4_enemies/doppelgangers/chrsor4blaze_boss", "Blaze (double)"),
        ("characters/sor4_enemies/doppelgangers/chrsor4adam_boss", "Adam (double)"),
        ("characters/sor4_enemies/doppelgangers/chrsor4floyd_boss", "Floyd (double)"),
        ("characters/sor4_enemies/doppelgangers/chrsor4cherry_boss", "Cherry (double)"),
    };

    /// <summary>Boss d'origine des niveaux du jeu (toutes leurs versions de mise en scène).</summary>
    private static readonly string[] BossFolders = { "/diva/", "/commisser/", "/nora/", "/estel/", "/barbon/", "/shiva/", "/max/", "/kwashi/", "/mry/", "/msy/", "/doppelgangers/" };
    /// <summary>Hommes de main rangés dans le dossier d'un boss, mais ennemis ordinaires (Tania, Electra, Stiletto, Queen, Wayne, Vulture, adjoint, lieutenant).</summary>
    private static readonly string[] Henchmen = { "chrsor4_l4_tania", "chrsor4electra", "chrsor4stiletto", "chrsor4queen", "chrsor4wayne", "chrsor4vulture", "chrsor4deputy", "chrsor4lieutenant" };
    public static bool IsHenchman(string path) => Henchmen.Any(h => path.EndsWith("/" + h, StringComparison.Ordinal));
    private static readonly string[] NotEnemyMarks = { "survival", "_ally", "challenge", "cursed", "turret", "lowstruggle", "reinforcement", "clone", "lesslife", "_bt_boss", "_7", "lvl7", "masox" };

    public static bool IsBoss(string path) =>
        path.StartsWith("characters/sor4_enemies/", StringComparison.Ordinal) && !IsHenchman(path)
        && (BossFolders.Any(path.Contains) || path.EndsWith("bigbenboss", StringComparison.Ordinal));
    public static bool IsEnemy(string path) => path.Contains("_enemies/", StringComparison.Ordinal) && !IsBoss(path);

    private static bool IsLevelName(string n) =>
        n.StartsWith("levels/main_campaign/lvl_stage", StringComparison.Ordinal) || n.StartsWith("levels/main_campaign/lvl_bonus", StringComparison.Ordinal);

    /// <summary>Niveaux du jeu utilisables comme fond de carte (Histoire et bonus).</summary>
    public static List<LevelBase> Bases(Bigfile bf, Func<string, string> label)
    {
        var list = new List<LevelBase>();
        foreach (var e in bf.OfType(LevelType).Where(e => IsLevelName(e.Name)))
        {
            var m = ProtoMessage.Parse(e.Payload);
            var chars = CharacterRefs(m);
            var (spawns, placed) = CountEnemies(m);
            list.Add(new(e.Name, label(e.Name), chars.Any(IsBoss), spawns, placed));
        }
        return list;
    }

    /// <summary>Ennemis ordinaires que l'on peut choisir (ceux des niveaux de l'Histoire).</summary>
    public static List<EnemyKind> EnemyKinds(Bigfile bf)
    {
        var known = bf.OfType(CharacterType).Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        var seen = new SortedSet<string>(StringComparer.Ordinal);
        foreach (var e in bf.OfType(LevelType).Where(e => IsLevelName(e.Name)))
            foreach (var c in CharacterRefs(ProtoMessage.Parse(e.Payload)))
                if (IsEnemy(c) && known.Contains(c) && !NotEnemyMarks.Any(c.Contains)) seen.Add(c);
        return seen.Select(p => new EnemyKind(p, EnemyLabel(p), p.Contains("/sor4_") ? "SOR4" : "Rétro")).OrderBy(k => k.Group == "SOR4" ? 0 : 1).ThenBy(k => k.Label).ToList();
    }

    public static string EnemyLabel(string path)
    {
        foreach (var b in Bosses) if (b.Path == path) return b.Label;
        string n = path[(path.LastIndexOf('/') + 1)..];
        var game = Regex.Match(n, @"^chrsor(\d)").Groups[1].Value;
        n = Regex.Replace(n, @"^chrsor\d", "");
        n = Regex.Replace(n, @"^(cop|sugar|raven|victoria|karate|bigben)_", "");
        n = Regex.Replace(n, @"^_?l\d+_", "");
        n = n.Replace("_elite", " élite").Replace('_', ' ').Trim();
        n = n switch
        {
            "signal y" => "Signal jaune", "signal g" => "Signal vert", "signal r" => "Signal rouge", "signal d" => "Signal noir",
            "bt" => "B.T.", "elitegold" => "Élite or", "elitegoldhalberd" => "Élite or (hallebarde)", "elitedark2" => "Élite sombre",
            "elitelight" => "Élite clair", "eliteshadow" => "Élite ombre", "elite" => "Élite", "deputy" => "Adjoint", "lieutenant" => "Lieutenant", _ => n,
        };
        n = char.ToUpperInvariant(n[0]) + n[1..];
        return game == "4" ? n : $"{n} (SOR{game})";
    }

    public static IEnumerable<string> CharacterRefs(ProtoMessage m)
    {
        foreach (var s in Strings(m)) if (s.Value.StartsWith("characters/", StringComparison.Ordinal)) yield return s.Value;
    }

    private static bool Printable(byte[] b) => b.Length > 3 && b.All(c => c >= 32 && c < 127);

    private static IEnumerable<(ProtoField Field, string Value)> Strings(ProtoMessage m)
    {
        foreach (var f in m.Fields)
        {
            if (f.Wire != WireType.LengthDelimited) continue;
            var b = f.Bytes;
            if (Printable(b)) { yield return (f, Encoding.UTF8.GetString(b)); continue; }
            var sub = f.AsMessage();
            if (sub != null) foreach (var x in Strings(sub)) yield return x;
        }
    }

    private static IEnumerable<ProtoMessage> Events(ProtoMessage level) =>
        level.GetAll(FSection).Select(s => s.AsMessage()?.GetMessage(FSectionBody)).Where(s => s != null)
             .SelectMany(s => s!.GetAll(FEvent).Select(e => e.AsMessage()).Where(e => e != null))!;

    private static string? SpawnChar(ProtoMessage action) =>
        action.GetMessage(FActionBody)?.GetMessage(FSpawn)?.GetMessage(1)?.Get(1) is { } f && f.Wire == WireType.LengthDelimited ? f.String : null;

    /// <summary>Ennemis du niveau : apparitions et ennemis déjà placés.</summary>
    public static (int Spawns, int Placed) CountEnemies(ProtoMessage level)
    {
        int spawns = 0, placed = 0;
        foreach (var ev in Events(level))
        {
            if (ev.GetMessage(FActions) is { } acts)
                spawns += acts.GetAll(FAction).Count(a => a.AsMessage() is { } am && SpawnChar(am) is { } c && IsEnemy(c));
            if (ev.GetMessage(FPlaced)?.GetMessage(1)?.Get(1) is { } p && p.Wire == WireType.LengthDelimited && IsEnemy(p.String)) placed++;
        }
        return (spawns, placed);
    }

    /// <summary>Fabrique les étapes d'un niveau (une entrée LevelData par étape).</summary>
    public static List<BigfileEntry> Build(Bigfile bf, CustomLevel level)
    {
        if (level.Stages.Count == 0) throw new InvalidDataException($"Le niveau « {level.Name} » n'a aucune étape.");
        if (level.Stages.Count > MaxStages) throw new InvalidDataException($"Au plus {MaxStages} étapes.");
        var chars = bf.OfType(CharacterType).Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        foreach (var c in level.Enemies.Append(level.Boss).OfType<string>())
            if (!chars.Contains(c)) throw new InvalidDataException($"Personnage inconnu : {c}");
        double factor = Math.Clamp(level.EnemyFactor, MinFactor, MaxFactor);
        var result = new List<BigfileEntry>();
        for (int i = 0; i < level.Stages.Count; i++)
        {
            var src = bf.Find(LevelType, level.Stages[i]) ?? throw new InvalidDataException($"Niveau inconnu : {level.Stages[i]}");
            var m = ProtoMessage.Parse(src.Payload);
            bool last = i == level.Stages.Count - 1;

            // 1) Ennemis : chaque type d'origine devient l'un des ennemis choisis (toujours le même, pour garder la mise en scène cohérente).
            var map = new Dictionary<string, string>(StringComparer.Ordinal);
            if (level.Enemies.Count > 0)
            {
                var originals = CharacterRefs(m).Where(IsEnemy).Distinct().OrderBy(x => x, StringComparer.Ordinal).ToList();
                for (int k = 0; k < originals.Count; k++) map[originals[k]] = level.Enemies[(k + i) % level.Enemies.Count];
            }
            // 2) Boss de fin sur la dernière étape : il remplace le boss d'origine, ou s'ajoute à la dernière vague.
            bool bossReplaced = false;
            if (last && level.Boss != null)
                foreach (var b in CharacterRefs(m).Where(IsBoss).Distinct().ToList()) { map[b] = level.Boss; bossReplaced = true; }
            foreach (var (f, v) in Strings(m).ToList())
                if (map.TryGetValue(v, out var to)) f.String = to;

            // 3) Nombre d'ennemis : on double ou retire des apparitions, en gardant au moins une par liste.
            if (Math.Abs(factor - 1) > 1e-9) Scale(m, factor);
            if (last && level.Boss != null && !bossReplaced) AddBoss(m, level.Boss);

            result.Add(new BigfileEntry(LevelType, level.StagePath(i), m.ToBytes()));
        }
        return result;
    }

    private static List<ProtoMessage> SpawnLists(ProtoMessage level) =>
        Events(level).Select(e => e.GetMessage(FActions)).Where(a => a != null && a.GetAll(FAction).Any(x => x.AsMessage() is { } am && SpawnChar(am) is { } c && IsEnemy(c))).ToList()!;

    private static void Scale(ProtoMessage level, double factor)
    {
        double carry = 0;
        foreach (var list in SpawnLists(level))
        {
            var spawns = list.GetAll(FAction).Where(x => x.AsMessage() is { } am && SpawnChar(am) is { } c && IsEnemy(c)).ToList();
            ulong nextId = list.GetAll(FAction).Select(x => x.AsMessage()?.Get(FActionId)?.Varint ?? 0).DefaultIfEmpty(0UL).Max() + 1;
            int keep = 0;
            foreach (var sp in spawns)
            {
                carry += factor;
                int copies = (int)Math.Floor(carry + 1e-9);
                carry -= copies;
                if (copies == 0 && keep == 0 && sp == spawns[^1]) { copies = 1; carry -= 1; } // jamais de liste vide
                if (copies == 0) { list.Remove(sp); continue; }
                keep++;
                int at = list.Fields.IndexOf(sp);
                for (int c = 1; c < copies; c++)
                {
                    var clone = ProtoMessage.Parse(sp.Bytes);
                    clone.SetVarint(FActionId, nextId++);
                    list.Fields.Insert(++at, ProtoField.CreateMessage(FAction, clone));
                }
            }
        }
    }

    private static void AddBoss(ProtoMessage level, string boss)
    {
        var lists = SpawnLists(level);
        if (lists.Count == 0) throw new InvalidDataException("Cette carte n'a aucune vague d'ennemis où placer un boss.");
        var list = lists[^1];
        var model = list.GetAll(FAction).Last(x => x.AsMessage() is { } am && SpawnChar(am) is { } c && IsEnemy(c));
        var clone = ProtoMessage.Parse(model.Bytes);
        clone.GetMessage(FActionBody)!.GetMessage(FSpawn)!.GetMessage(1)!.Get(1)!.String = boss;
        ulong id = list.GetAll(FAction).Select(x => x.AsMessage()?.Get(FActionId)?.Varint ?? 0).Max() + 1;
        clone.SetVarint(FActionId, id);
        list.Fields.Insert(list.Fields.IndexOf(model) + 1, ProtoField.CreateMessage(FAction, clone));
    }

    /// <summary>Ajoute (ou remplace) les étapes des niveaux dans le bigfile.</summary>
    public static IReadOnlyList<string> Write(Bigfile bf, IEnumerable<CustomLevel> levels)
    {
        var names = new List<string>();
        foreach (var lv in levels.Where(l => l.Map != null))
            names.AddRange((lv.Map!.Arena != null ? NewMapBuilder.WriteArena(bf, lv.Id, lv.StagePath(0), lv.Map)
                                                  : NewMapBuilder.Write(bf, lv.Id, lv.StagePath(0), lv.Map)).Select(e => e.Name));
        foreach (var lv in levels.Where(l => l.Map == null))
            foreach (var entry in Build(bf, lv))
            {
                int idx = bf.Entries.FindIndex(e => e.TypeName == LevelType && e.Name == entry.Name);
                if (idx >= 0) bf.Entries[idx] = entry; else bf.Entries.Add(entry);
                names.Add(entry.Name);
            }
        return names;
    }
}

/// <summary>Réglage « Mes niveaux » : ajoute les niveaux créés au bigfile (ils se jouent ensuite par une histoire).</summary>
public sealed class LevelsTweak : ITweak
{
    private readonly IReadOnlyList<CustomLevel> _levels;
    public LevelsTweak(IReadOnlyList<CustomLevel> levels) => _levels = levels;
    public string Id => "niveaux";
    public string DisplayName => "Mes niveaux";
    public IReadOnlyList<string> Apply(Bigfile bigfile) => LevelBuilder.Write(bigfile, _levels);
}
