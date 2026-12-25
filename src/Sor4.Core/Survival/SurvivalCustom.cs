using Sor4.Core.Formats;
using Sor4.Core.Tweaks;

namespace Sor4.Core.Survival;

/// <summary>
/// Une Survie personnalisée : elle remplace les réglages du mode Survie du jeu (SurvivalConfigData), comme une histoire
/// remplace le mode Histoire. Les vagues, les ennemis et les arènes restent ceux du jeu : on règle leur dosage.
/// Valeurs en pour cent du jeu d'origine (100 = comme à l'origine).
/// </summary>
public sealed class CustomSurvival
{
    public string Name { get; set; } = "";
    /// <summary>Force des vagues au premier niveau (rang total des ennemis), en % de l'origine.</summary>
    public int StartPercent { get; set; } = 100;
    /// <summary>Vitesse à laquelle les vagues se renforcent d'un niveau à l'autre, en % de l'origine.</summary>
    public int GrowthPercent { get; set; } = 100;
    /// <summary>Force maximale d'un niveau, en % de l'origine.</summary>
    public int MaxPercent { get; set; } = 100;
    /// <summary>Niveaux de boss en plus (pour cent des niveaux) ; 0 = comme à l'origine.</summary>
    public int BossLevelPercent { get; set; }
    /// <summary>Étoiles posées à chaque niveau (0 à l'origine).</summary>
    public int StarsPerLevel { get; set; }
    /// <summary>Soin donné entre les niveaux (pomme à l'origine).</summary>
    public string HealingItem { get; set; } = SurvivalConfig.Apple;
    /// <summary>Pause entre deux vagues, en secondes (2 à l'origine).</summary>
    public double PauseSeconds { get; set; } = 2;
    /// <summary>Armes de l'arène posées au sol, en % (20 à l'origine).</summary>
    public int WeaponPercent { get; set; } = 20;
    /// <summary>Arènes créées (Id des niveaux-arènes) ajoutées aux lieux de la Survie.</summary>
    public List<string> Arenas { get; set; } = new();
    /// <summary>Vrai : dans les lieux qui ont une arène créée, on ne joue que les arènes créées.</summary>
    public bool ArenasOnly { get; set; }

    public CustomSurvival Clone() => new()
    {
        Arenas = Arenas.ToList(), ArenasOnly = ArenasOnly,
        Name = Name, StartPercent = StartPercent, GrowthPercent = GrowthPercent, MaxPercent = MaxPercent,
        BossLevelPercent = BossLevelPercent, StarsPerLevel = StarsPerLevel, HealingItem = HealingItem,
        PauseSeconds = PauseSeconds, WeaponPercent = WeaponPercent,
    };

    /// <summary>Modèles prêts à l'emploi.</summary>
    public static CustomSurvival Preset(string kind) => kind switch
    {
        "detente" => new() { Name = "Survie détente", StartPercent = 60, GrowthPercent = 60, MaxPercent = 70, StarsPerLevel = 1, HealingItem = SurvivalConfig.Chicken, PauseSeconds = 4, WeaponPercent = 50 },
        "marathon" => new() { Name = "Survie marathon", StartPercent = 100, GrowthPercent = 50, MaxPercent = 150, StarsPerLevel = 1, PauseSeconds = 2, WeaponPercent = 30 },
        "boss" => new() { Name = "Survie des boss", StartPercent = 120, GrowthPercent = 120, MaxPercent = 120, BossLevelPercent = 40, StarsPerLevel = 1, HealingItem = SurvivalConfig.Chicken },
        "brutale" => new() { Name = "Survie brutale", StartPercent = 200, GrowthPercent = 200, MaxPercent = 200, PauseSeconds = 1, WeaponPercent = 10 },
        _ => new() { Name = "Ma survie" },
    };
}

/// <summary>Une arène de la Survie du jeu.</summary>
public sealed record SurvivalBiome(string Key, string Label, bool IsStart, int Levels);

/// <summary>
/// Lecture et écriture de SurvivalConfigData (build 10813006). Champs racine : 3 répété = arènes (biomes),
/// 14 pas de progression, 19 rang total max par niveau, 23 rang du premier niveau, 26 % de niveaux de boss,
/// 28 % d'armes de l'arène, 34 pause entre vagues (images à 60 par seconde), 43 { 1 soin }, 44 étoiles par niveau (ScaledInt).
/// Les arènes (champ 3) ne sont pas touchées : le jeu les repère par leur rang.
/// </summary>
public static class SurvivalConfig
{
    public const string Type = "SurvivalConfigData", Name = "survivalconfig";
    public const string Apple = "objects/pickup_apple", Chicken = "objects/pickup_chicken", GoldenChicken = "objects/pickup_golden_chicken";
    public const int FBiome = 3, FStep = 14, FMaxRank = 19, FFirstRank = 23, FBossPercent = 26, FWeaponPercent = 28,
        FPause = 34, FHealing = 43, FStars = 44;
    public const int FBiomeLevel = 1, FBiomeAudio = 4;
    /// <summary>Entrée d'arène : champ 2 = nombre d'états successifs du décor (decorStateStepCount, 4 pour l'usine).</summary>
    public const int FDecorSteps = 2;
    /// <summary>Racine : niveaux joués de suite dans un même lieu (levelsByLayer) et niveaux avant le premier lieu (levelsBeforeLayers, le dojo).</summary>
    public const int FLevelsByLayer = 29, FLevelsBeforeLayers = 30;
    /// <summary>Arènes au plus dans un lieu : la plus longue liste du jeu (8, lieu « rétro »). Au-delà, rien n'a été vérifié.</summary>
    public const int MaxArenasPerBiome = 8;

    public static readonly (string Path, string Label)[] HealingItems =
    {
        (Apple, "🍎 Pomme (comme à l'origine)"), (Chicken, "🍗 Poulet"), (GoldenChicken, "🍗✨ Poulet doré"),
    };

    private static readonly Dictionary<string, string> BiomeNames = new()
    {
        ["dojo"] = "🥋 Dojo (départ)", ["retro"] = "🕹️ Arènes rétro", ["factory"] = "🏭 Usine", ["volcano"] = "🌋 Volcan",
        ["gladiator"] = "🏛️ Arène des gladiateurs", ["carrier"] = "🚢 Porte-avions", ["temple"] = "⛩️ Temple",
    };

    public static ProtoMessage? Read(Bigfile bf) =>
        bf.Find(Type, Name) is { } e && ProtoMessage.TryParse(e.Payload, out var m) ? m : null;

    public static List<SurvivalBiome> Biomes(Bigfile bf)
    {
        var m = Read(bf);
        if (m == null) return new();
        return m.GetAll(FBiome).Select(f => f.AsMessage()).OfType<ProtoMessage>().Select((b, i) =>
        {
            string key = b.Get(FBiomeAudio)?.String ?? $"arene_{i}";
            string word = key.Replace("survival_", "").Split('_')[0];
            string label = BiomeNames.TryGetValue(word, out var l) ? l : key;
            return new SurvivalBiome(key, label, i == 0, b.GetAll(FBiomeLevel).Count());
        }).ToList();
    }

    /// <summary>Niveaux avant le premier lieu (le dojo) et niveaux joués de suite dans un même lieu.</summary>
    public static (int BeforePlaces, int ByPlace) Rhythm(Bigfile bf)
    {
        var m = Read(bf) ?? throw new InvalidDataException("Réglages de la Survie introuvables dans le jeu.");
        return ((int)(m.Get(FLevelsBeforeLayers)?.Varint ?? 1), (int)(m.Get(FLevelsByLayer)?.Varint ?? 4));
    }

    /// <summary>Lieux où l'on peut ajouter une arène : tous, y compris le départ (le dojo, toujours joué en premier).</summary>
    public static List<SurvivalBiome> ArenaBiomes(Bigfile bf) => Biomes(bf);

    /// <summary>
    /// Ajoute des arènes créées aux lieux de la Survie : lieu = champ 3 { 1 répété = arène { 1 { 1 niveau } 2 }, 4 musique,
    /// 5 armes, 6 objets cassables }. Une arène ajoutée copie l'entrée de la première arène du lieu ; elle profite donc de la
    /// musique, des armes et des objets cassables du lieu. <paramref name="only"/> : les arènes du jeu de ces lieux sont
    /// retirées (seules les arènes créées y sont jouées). Renvoie le nombre d'arènes ajoutées.
    /// </summary>
    public static int AddArenas(ProtoMessage config, IEnumerable<(string Biome, string Level)> arenas, bool only)
    {
        var byBiome = arenas.GroupBy(a => a.Biome).ToDictionary(g => g.Key, g => g.Select(a => a.Level).Distinct().ToList());
        int added = 0;
        var fields = config.Fields.ToList();
        for (int i = 0; i < fields.Count; i++)
        {
            if (fields[i].Number != FBiome || fields[i].AsMessage() is not { } b) continue;
            if (b.Get(FBiomeAudio)?.String is not { } key || !byBiome.TryGetValue(key, out var levels)) continue;
            var entries = b.GetAll(FBiomeLevel).ToList();
            if (entries.Count == 0 || entries[0].AsMessage() is not { } model) continue;
            var nb = new ProtoMessage();
            bool placed = false;
            foreach (var f in b.Fields)
            {
                if (f.Number == FBiomeLevel && only) { if (!placed) { AddAll(); placed = true; } continue; }
                nb.Fields.Add(f);
                if (f == entries[^1] && !placed) { AddAll(); placed = true; }
            }
            void AddAll()
            {
                int total = (only ? 0 : entries.Count) + levels.Count;
                if (total > MaxArenasPerBiome)
                    throw new InvalidDataException($"Trop d'arènes dans le lieu « {key} » : {total}, le jeu en a au plus {MaxArenasPerBiome} dans un lieu.");
                foreach (var lv in levels)
                {
                    var e = ProtoMessage.Parse(model.ToBytes());
                    // Le décor créé n'a pas d'états successifs (l'usine du jeu en a 4) : un seul, comme les arènes « rétro ».
                    foreach (var old in e.GetAll(FDecorSteps).ToList()) e.Remove(old);
                    e.Insert(ProtoField.CreateVarint(FDecorSteps, 1));
                    var r = new ProtoMessage();
                    r.Insert(ProtoField.CreateBytes(1, System.Text.Encoding.UTF8.GetBytes(lv)));
                    foreach (var old in e.GetAll(1).ToList()) e.Remove(old);
                    e.Insert(ProtoField.CreateMessage(1, r));
                    nb.Fields.Add(ProtoField.CreateMessage(FBiomeLevel, e));
                    added++;
                }
            }
            int at = config.Fields.IndexOf(fields[i]);
            config.Fields[at] = ProtoField.CreateMessage(FBiome, nb);
        }
        return added;
    }

    /// <summary>Applique une Survie personnalisée ; renvoie les entrées modifiées.</summary>
    public static IReadOnlyList<string> Apply(Bigfile bf, CustomSurvival c, IReadOnlyList<Sor4.Core.Levels.CustomLevel>? levels = null)
    {
        var e = bf.Find(Type, Name) ?? throw new InvalidDataException("Réglages de la Survie introuvables dans le jeu.");
        var m = ProtoMessage.Parse(e.Payload);

        void Scale(int field, int percent, ulong min = 1)
        {
            var f = m.Get(field);
            if (f == null || f.Wire != WireType.Varint || percent == 100) return;
            ulong v = (ulong)Math.Max((double)min, Math.Round((double)f.Varint * percent / 100.0));
            m.SetVarint(field, v);
        }
        Scale(FFirstRank, Math.Clamp(c.StartPercent, 25, 400));
        Scale(FStep, Math.Clamp(c.GrowthPercent, 25, 400));
        Scale(FMaxRank, Math.Clamp(Math.Max(c.MaxPercent, c.StartPercent), 25, 400));
        if (m.Get(FBossPercent) is { Wire: WireType.Varint } && c.BossLevelPercent > 0) m.SetVarint(FBossPercent, (ulong)Math.Clamp(c.BossLevelPercent, 0, 100));
        if (m.Get(FWeaponPercent) is { Wire: WireType.Varint } && c.WeaponPercent != 20) m.SetVarint(FWeaponPercent, (ulong)Math.Clamp(c.WeaponPercent, 0, 100));
        if (m.Get(FPause) is { Wire: WireType.Varint } && Math.Abs(c.PauseSeconds - 2) > 1e-9)
            m.SetVarint(FPause, (ulong)Math.Round(Math.Clamp(c.PauseSeconds, 0.5, 10) * 60));
        if (c.StarsPerLevel > 0 && m.GetMessage(FStars) is { } stars) ScaledInt.Write(stars, Math.Clamp(c.StarsPerLevel, 0, 5));
        if (c.HealingItem != Apple && m.GetMessage(FHealing) is { } heal)
        {
            if (bf.Find("PickupData", c.HealingItem) == null) throw new InvalidDataException("Soin absent du jeu : " + c.HealingItem);
            foreach (var f in heal.GetAll(1).ToList()) heal.Remove(f);
            heal.Insert(ProtoField.CreateBytes(1, System.Text.Encoding.UTF8.GetBytes(c.HealingItem)));
        }

        var arenas = (levels ?? Array.Empty<Sor4.Core.Levels.CustomLevel>())
            .Where(l => l.IsArena && c.Arenas.Contains(l.Id)).Select(l => (l.Map!.Arena!, l.StagePath(0))).ToList();
        if (arenas.Count > 0) AddArenas(m, arenas, c.ArenasOnly);

        if (!m.IsModified) return Array.Empty<string>();
        int i = bf.Entries.IndexOf(e);
        bf.Entries[i] = new BigfileEntry(e.TypeName, e.Name, m.ToBytes());
        return new[] { e.Name };
    }
}

public sealed class SurvivalTweak : ITweak
{
    private readonly CustomSurvival _survival;
    private readonly IReadOnlyList<Sor4.Core.Levels.CustomLevel> _levels;
    public SurvivalTweak(CustomSurvival survival, IReadOnlyList<Sor4.Core.Levels.CustomLevel>? levels = null)
    { _survival = survival; _levels = levels ?? Array.Empty<Sor4.Core.Levels.CustomLevel>(); }
    public string Id => "survie";
    public string DisplayName => "Survie personnalisée";
    public IReadOnlyList<string> Apply(Bigfile bigfile) => SurvivalConfig.Apply(bigfile, _survival, _levels);
}
