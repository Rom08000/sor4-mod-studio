using System.Text.RegularExpressions;
using Sor4.Core.Formats;

namespace Sor4.Core.Tweaks;

/// <summary>Personnage jouable et ses valeurs lues dans le bigfile.</summary>
public sealed record PlayableCharacter(
    string EntryName,
    string DisplayName,
    double MaxHealth,
    bool CanPickupWeapons,
    string WeaponReplacement);

/// <summary>Repérage des personnages jouables (CharacterData) et lecture de leurs champs connus.</summary>
public static partial class CharacterCatalog
{
    public const string CharacterType = "CharacterData";
    public const int FieldMaxHealth = 9;          // ScaledInt (9.1)
    public const int FieldCanPickupWeapons = 134; // varint booléen ; absent = faux
    public const int FieldWeaponReplacement = 135; // message { 1: référence PickupData }

    [GeneratedRegex(@"^characters/sor\d_playables/chrsor\d", RegexOptions.CultureInvariant)]
    private static partial Regex PlayableRegex();

    public static bool IsPlayable(BigfileEntry e) =>
        e.TypeName == CharacterType
        && PlayableRegex().IsMatch(e.Name)
        && !e.Name.Contains("special", StringComparison.OrdinalIgnoreCase)
        && !e.Name.Contains("ultra", StringComparison.OrdinalIgnoreCase);

    public static IEnumerable<BigfileEntry> Playables(Bigfile bf) => bf.Entries.Where(IsPlayable);

    public static IReadOnlyList<PlayableCharacter> Read(Bigfile bf) =>
        Playables(bf).Select(ReadOne).ToList();

    public static PlayableCharacter ReadOne(BigfileEntry e)
    {
        var msg = ProtoMessage.Parse(e.Payload);
        double hp = ScaledInt.ReadField(msg, FieldMaxHealth) ?? 0;
        bool pickup = msg.Get(FieldCanPickupWeapons) is { Wire: WireType.Varint } f && f.Varint != 0;
        var repl = msg.GetPath("135.1");
        string replacement = repl is { Wire: WireType.LengthDelimited } ? repl.String : "";
        return new PlayableCharacter(e.Name, DisplayName(e.Name), hp, pickup, replacement);
    }

    /// <summary>« characters/sor3_playables/chrsor3roo » → « Roo (SOR3) ».</summary>
    public static string DisplayName(string entryName)
    {
        string leaf = entryName[(entryName.LastIndexOf('/') + 1)..];
        var m = Regex.Match(leaf, @"^chrsor(\d)(.+)$");
        if (!m.Success) return leaf;
        string game = m.Groups[1].Value;
        string who = m.Groups[2].Value.Replace("_playable", "");
        who = who switch
        {
            "skate" => "Skate",
            "max" => "Max",
            _ => char.ToUpperInvariant(who[0]) + who[1..],
        };
        return $"{who} (SOR{game})";
    }
}
