using Sor4.Core.Game;

namespace Sor4.Core.Players;

/// <summary>Correspondance entre les noms du mod Rage Bots, les entrées CharacterData et un nom lisible.</summary>
public sealed record RosterCharacter(string BotName, string EntryName, string DisplayName);

public static class Roster
{
    // Ordre du menu de sélection (constaté dans le journal de Rage Bots : 21 personnages).
    public static readonly IReadOnlyList<RosterCharacter> All = new[]
    {
        R("Axel", "sor4", "chrsor4axel", "Axel"),
        R("Blaze", "sor4", "chrsor4blaze", "Blaze"),
        R("Cherry", "sor4", "chrsor4cherry", "Cherry"),
        R("Floyd", "sor4", "chrsor4floyd", "Floyd"),
        R("Adam", "sor4", "chrsor4adam", "Adam"),
        R("Blaze_SOR1", "sor1", "chrsor1blaze", "Blaze (SOR1)"),
        R("Adam_SOR1", "sor1", "chrsor1adam", "Adam (SOR1)"),
        R("Axel_SOR1", "sor1", "chrsor1axel", "Axel (SOR1)"),
        R("Skate_SOR2", "sor2", "chrsor2skate", "Skate (SOR2)"),
        R("Blaze_SOR2", "sor2", "chrsor2blaze", "Blaze (SOR2)"),
        R("Axel_SOR2", "sor2", "chrsor2axel", "Axel (SOR2)"),
        R("Max_SOR2", "sor2", "chrsor2max", "Max (SOR2)"),
        R("Axel_SOR3", "sor3", "chrsor3axel", "Axel (SOR3)"),
        R("Blaze_SOR3", "sor3", "chrsor3blaze", "Blaze (SOR3)"),
        R("Roo_SOR3", "sor3", "chrsor3roo", "Roo (SOR3)"),
        R("Skate_SOR3", "sor3", "chrsor3skate", "Skate (SOR3)"),
        R("DrZan_SOR3", "sor3", "chrsor3zan", "Dr Zan (SOR3)"),
        R("Shiva_SOR3", "sor3", "chrsor3shiva", "Shiva (SOR3)"),
        R("Estel", "sor4", "chrsor4estel_playable", "Estel"),
        R("Max", "sor4", "chrsor4max_playable", "Max"),
        R("Shiva", "sor4", "chrsor4shiva", "Shiva"),
    };

    private static RosterCharacter R(string bot, string game, string leaf, string display) =>
        new(bot, $"characters/{game}_playables/{leaf}", display);

    public static RosterCharacter? ByEntry(string entry) => All.FirstOrDefault(c => c.EntryName == entry);
    public static RosterCharacter? ByBotName(string? name) =>
        All.FirstOrDefault(c => c.BotName.Equals(name ?? "", StringComparison.OrdinalIgnoreCase));
}

public enum PlayerKind
{
    Human,
    Bot,
}

/// <summary>Réglages d'un joueur (J1 à J4).</summary>
public sealed class PlayerSetup
{
    public int Number { get; set; } = 1;
    public bool Enabled { get; set; } = true;
    public PlayerKind Kind { get; set; } = PlayerKind.Human;
    public string CharacterEntry { get; set; } = Roster.All[0].EntryName;
    /// <summary>Vie en multiplicateur (1 = 100 %).</summary>
    public double HealthMultiplier { get; set; } = 1.0;
    public bool CanPickupWeapons { get; set; } = true;
    /// <summary>Couleur de tenue (Rage Bots, bots uniquement) : 0 = par défaut, 1 = première couleur…</summary>
    public int Color { get; set; }
    /// <summary>Agressivité (Rage Bots) : Low, Normal ou High (valeurs documentées dans le README de Rage Bots).</summary>
    public string Aggression { get; set; } = "Normal";
}

public sealed record CharacterSettings(double HealthMultiplier, bool CanPickupWeapons, int DecidedBy);

public sealed record PlayerPlan(IReadOnlyDictionary<string, CharacterSettings> PerCharacter, IReadOnlyList<string> Warnings);

/// <summary>
/// La vie et le ramassage d'armes sont stockés PAR PERSONNAGE dans le bigfile, pas par joueur.
/// Si deux joueurs prennent le même personnage avec des réglages différents, le joueur au plus petit numéro l'emporte.
/// </summary>
public static class PlayerPlanner
{
    public static PlayerPlan Resolve(IEnumerable<PlayerSetup> players)
    {
        var per = new Dictionary<string, CharacterSettings>();
        var warnings = new List<string>();
        foreach (var p in players.Where(p => p.Enabled).OrderBy(p => p.Number))
        {
            if (per.TryGetValue(p.CharacterEntry, out var existing))
            {
                bool same = Math.Abs(existing.HealthMultiplier - p.HealthMultiplier) < 1e-9 && existing.CanPickupWeapons == p.CanPickupWeapons;
                if (!same)
                {
                    string who = Roster.ByEntry(p.CharacterEntry)?.DisplayName ?? p.CharacterEntry;
                    warnings.Add($"J{p.Number} et J{existing.DecidedBy} ont choisi {who} avec des réglages différents : " +
                                 $"les réglages de J{existing.DecidedBy} s'appliquent (vie et armes sont communs à un même personnage).");
                }
                continue;
            }
            per[p.CharacterEntry] = new CharacterSettings(p.HealthMultiplier, p.CanPickupWeapons, p.Number);
        }
        return new PlayerPlan(per, warnings);
    }
}

/// <summary>
/// Configuration du mod tiers « Rage Bots » (x64\SoR4Bots.ini). On ne touche qu'à l'INI, jamais aux DLL.
/// </summary>
public sealed class RageBotsConfig
{
    public const string RelativePath = "x64/SoR4Bots.ini";
    public const string Bots = "Bots";
    public const string Brain = "Brain";

    public RageBotsConfig(IniDocument doc) => Doc = doc;

    public IniDocument Doc { get; }

    public static string PathFor(GameInstall game) => Path.Combine(game.RootPath, "x64", "SoR4Bots.ini");

    public static bool IsInstalled(GameInstall game) => File.Exists(PathFor(game));

    public static RageBotsConfig? Load(GameInstall game) =>
        IsInstalled(game) ? new RageBotsConfig(IniDocument.Load(PathFor(game))) : null;

    public bool IsBot(int n) => Doc.GetBool(Bots, $"P{n}Bot") ?? false;
    public string Character(int n) => Doc.Get(Bots, $"P{n}Character") ?? "Axel";
    public static readonly string[] AggressionValues = { "Low", "Normal", "High" };

    /// <summary>0 = « Default ».</summary>
    public int Color(int n) => Doc.GetInt(Bots, $"P{n}Color") ?? 0;
    public string Aggression(int n) => Doc.Get(Bots, $"P{n}Aggression") ?? "Normal";

    /// <summary>0 = Facile (défaut de Rage Bots), 1 = Normal.</summary>
    public int BotSkill { get => Doc.GetInt(Brain, "BotSkill") ?? 0; set => Doc.Set(Brain, "BotSkill", value); }
    public bool UsePickups { get => Doc.GetBool(Brain, "UsePickups") ?? true; set => Doc.Set(Brain, "UsePickups", value); }
    public bool WeaponThrows { get => Doc.GetBool(Brain, "WeaponThrows") ?? true; set => Doc.Set(Brain, "WeaponThrows", value); }
    public bool UseSpecials { get => Doc.GetBool(Brain, "UseSpecials") ?? true; set => Doc.Set(Brain, "UseSpecials", value); }
    public int FoodLifePercent { get => Doc.GetInt(Brain, "FoodLifePercent") ?? 75; set => Doc.Set(Brain, "FoodLifePercent", Math.Clamp(value, 0, 100)); }

    /// <summary>
    /// Écrit les joueurs 2 à 4 (le J1 est toujours humain pour Rage Bots).
    /// Rage Bots impose l'ordre : le bot J3 exige le bot J2, le bot J4 exige le bot J3.
    /// </summary>
    public IReadOnlyList<string> ApplyPlayers(IEnumerable<PlayerSetup> players)
    {
        var warnings = new List<string>();
        bool previousBot = true;
        foreach (var p in players.Where(p => p.Number is >= 2 and <= 4).OrderBy(p => p.Number))
        {
            bool bot = p.Enabled && p.Kind == PlayerKind.Bot;
            if (bot && !previousBot)
            {
                warnings.Add($"Rage Bots : le bot J{p.Number} ne démarrera que si J{p.Number - 1} est aussi un bot.");
            }
            previousBot = bot;
            Doc.Set(Bots, $"P{p.Number}Bot", bot);
            if (!bot) continue;
            var c = Roster.ByEntry(p.CharacterEntry);
            if (c != null) Doc.Set(Bots, $"P{p.Number}Character", c.BotName);
            Doc.Set(Bots, $"P{p.Number}Color", p.Color <= 0 ? "Default" : p.Color.ToString(System.Globalization.CultureInfo.InvariantCulture));
            if (!string.IsNullOrWhiteSpace(p.Aggression)) Doc.Set(Bots, $"P{p.Number}Aggression", p.Aggression.Trim());
        }
        return warnings;
    }

    /// <summary>Pré-remplit les cartes joueurs depuis l'INI existant.</summary>
    public void FillPlayers(IList<PlayerSetup> players)
    {
        foreach (var p in players.Where(p => p.Number is >= 2 and <= 4))
        {
            if (IsBot(p.Number)) { p.Kind = PlayerKind.Bot; p.Enabled = true; }
            if (Roster.ByBotName(Character(p.Number)) is { } c) p.CharacterEntry = c.EntryName;
            p.Color = Color(p.Number);
            p.Aggression = Aggression(p.Number);
        }
    }
}
