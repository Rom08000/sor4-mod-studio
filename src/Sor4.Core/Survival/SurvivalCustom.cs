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

    public CustomSurvival Clone() => new()
    {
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
    private const int FBiomeLevel = 1, FBiomeAudio = 4;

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

    /// <summary>Applique une Survie personnalisée ; renvoie les entrées modifiées.</summary>
    public static IReadOnlyList<string> Apply(Bigfile bf, CustomSurvival c)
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

        if (!m.IsModified) return Array.Empty<string>();
        int i = bf.Entries.IndexOf(e);
        bf.Entries[i] = new BigfileEntry(e.TypeName, e.Name, m.ToBytes());
        return new[] { e.Name };
    }
}

public sealed class SurvivalTweak : ITweak
{
    private readonly CustomSurvival _survival;
    public SurvivalTweak(CustomSurvival survival) => _survival = survival;
    public string Id => "survie";
    public string DisplayName => "Survie personnalisée";
    public IReadOnlyList<string> Apply(Bigfile bigfile) => SurvivalConfig.Apply(bigfile, _survival);
}
