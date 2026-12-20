using Sor4.Core.Formats;

namespace Sor4.Core.Tweaks;

/// <summary>
/// Un réglage maison appliqué au bigfile. Chaque réglage ne touche que les champs qu'il gère ;
/// les autres octets sont conservés (voir ProtoMessage).
/// </summary>
public interface ITweak
{
    string Id { get; }
    string DisplayName { get; }

    /// <summary>Applique le réglage ; renvoie les noms des entrées réellement modifiées.</summary>
    IReadOnlyList<string> Apply(Bigfile bigfile);
}

/// <summary>Réglages choisis par l'utilisateur (enregistrés en JSON).</summary>
public sealed class TweakSettings
{
    /// <summary>Nom d'entrée du personnage → peut ramasser les armes. Absent = valeur du jeu de base.</summary>
    public Dictionary<string, bool> CanPickupWeapons { get; set; } = new();

    /// <summary>Zan garde les vraies armes au lieu de les transformer en boule d'énergie.</summary>
    public bool ZanKeepsRealWeapons { get; set; }

    /// <summary>Multiplicateur de vie des personnages jouables (0,5 à 3).</summary>
    public double HealthMultiplier { get; set; } = 1.0;

    /// <summary>Multiplicateur de vie propre à un personnage (page Joueurs) ; remplace le multiplicateur global pour lui.</summary>
    public Dictionary<string, double> HealthByCharacter { get; set; } = new();

    public const double MinHealthMultiplier = 0.5;
    public const double MaxHealthMultiplier = 3.0;

    public bool IsNeutral => CanPickupWeapons.Count == 0 && !ZanKeepsRealWeapons && Math.Abs(HealthMultiplier - 1.0) < 1e-9
                             && HealthByCharacter.Values.All(v => Math.Abs(v - 1.0) < 1e-9);

    public TweakSettings Clone() => new()
    {
        CanPickupWeapons = new Dictionary<string, bool>(CanPickupWeapons),
        ZanKeepsRealWeapons = ZanKeepsRealWeapons,
        HealthMultiplier = HealthMultiplier,
        HealthByCharacter = new Dictionary<string, double>(HealthByCharacter),
    };

    /// <summary>Raccourci « Armes pour tous » : coche tous les jouables connus.</summary>
    public static TweakSettings WeaponsForAll(Bigfile bf, bool zanKeepsRealWeapons = false)
    {
        var s = new TweakSettings { ZanKeepsRealWeapons = zanKeepsRealWeapons };
        foreach (var e in CharacterCatalog.Playables(bf)) s.CanPickupWeapons[e.Name] = true;
        return s;
    }
}

/// <summary>Peut ramasser les armes (champ 134 des CharacterData jouables).</summary>
public sealed class WeaponPickupTweak : ITweak
{
    private readonly IReadOnlyDictionary<string, bool> _wanted;
    public WeaponPickupTweak(IReadOnlyDictionary<string, bool> wanted) => _wanted = wanted;

    public string Id => "armes";
    public string DisplayName => "Armes ramassables";

    public IReadOnlyList<string> Apply(Bigfile bigfile)
    {
        var changed = new List<string>();
        foreach (var e in CharacterCatalog.Playables(bigfile))
        {
            if (!_wanted.TryGetValue(e.Name, out bool want)) continue;
            var msg = ProtoMessage.Parse(e.Payload);
            var f = msg.Get(CharacterCatalog.FieldCanPickupWeapons);
            if (f != null && f.Wire != WireType.Varint) continue; // forme inattendue : on ne touche pas
            bool current = f != null && f.Varint != 0;
            bool modified = false;
            if (current != want)
            {
                msg.SetVarint(CharacterCatalog.FieldCanPickupWeapons, want ? 1UL : 0UL);
                modified = true;
            }
            // Ramasser ne suffit pas : sans coup d'arme, le personnage tient l'arme sans pouvoir frapper ni lancer.
            if (want)
            {
                var added = WeaponMoves.AddMissing(bigfile, msg);
                if (added.Count > 0) { modified = true; MovesAdded[e.Name] = added; }
                else if (!WeaponMoves.HasWeaponMoves(msg)) HoldOnly.Add(e.Name);
            }
            if (!modified) continue;
            e.Payload = msg.ToBytes();
            changed.Add(e.Name);
        }
        return changed;
    }

    /// <summary>Coups d'arme ajoutés par personnage lors du dernier Apply.</summary>
    public Dictionary<string, IReadOnlyList<string>> MovesAdded { get; } = new();

    /// <summary>Personnages qui peuvent ramasser mais ne peuvent ni frapper ni lancer (aucune animation d'arme dans le jeu).</summary>
    public List<string> HoldOnly { get; } = new();
}

/// <summary>Zan garde les vraies armes : vide la référence de remplacement (champ 135.1).</summary>
public sealed class ZanRealWeaponsTweak : ITweak
{
    public string Id => "zan-armes";
    public string DisplayName => "Zan garde les vraies armes";

    public IReadOnlyList<string> Apply(Bigfile bigfile)
    {
        var changed = new List<string>();
        foreach (var e in CharacterCatalog.Playables(bigfile))
        {
            var msg = ProtoMessage.Parse(e.Payload);
            var repl = msg.GetPath("135.1");
            if (repl is not { Wire: WireType.LengthDelimited } || repl.Bytes.Length == 0) continue;
            repl.Bytes = Array.Empty<byte>();
            e.Payload = msg.ToBytes();
            changed.Add(e.Name);
        }
        return changed;
    }
}

/// <summary>Multiplie la vie max (champ 9.1, ScaledInt) des personnages jouables (global ou par personnage).</summary>
public sealed class HealthTweak : ITweak
{
    private readonly double _multiplier;
    private readonly IReadOnlyDictionary<string, double> _perCharacter;

    public HealthTweak(double multiplier, IReadOnlyDictionary<string, double>? perCharacter = null)
    {
        Check(multiplier);
        _perCharacter = perCharacter ?? new Dictionary<string, double>();
        foreach (var v in _perCharacter.Values) Check(v);
        _multiplier = multiplier;
    }

    private static void Check(double m)
    {
        if (m < TweakSettings.MinHealthMultiplier - 1e-9 || m > TweakSettings.MaxHealthMultiplier + 1e-9)
            throw new ArgumentOutOfRangeException(nameof(m), "Le multiplicateur de vie doit être entre 50 % et 300 %.");
    }

    public string Id => "vie";
    public string DisplayName => "Vie des personnages jouables";

    public IReadOnlyList<string> Apply(Bigfile bigfile)
    {
        var changed = new List<string>();
        foreach (var e in CharacterCatalog.Playables(bigfile))
        {
            double mult = _perCharacter.TryGetValue(e.Name, out var pc) ? pc : _multiplier;
            if (Math.Abs(mult - 1.0) < 1e-9) continue;
            var msg = ProtoMessage.Parse(e.Payload);
            var hp = msg.GetMessage(CharacterCatalog.FieldMaxHealth);
            if (hp == null) continue;
            double before = ScaledInt.Read(hp);
            if (before <= 0) continue;
            ScaledInt.Write(hp, Math.Round(before * mult));
            if (!msg.IsModified) continue;
            e.Payload = msg.ToBytes();
            changed.Add(e.Name);
        }
        return changed;
    }
}

public sealed record TweakReport(IReadOnlyDictionary<string, IReadOnlyList<string>> ChangedByTweak)
{
    public int TotalChanges => ChangedByTweak.Values.Sum(v => v.Count);
}

/// <summary>Applique l'ensemble des réglages dans un ordre fixe.</summary>
public static class TweakEngine
{
    public static IReadOnlyList<ITweak> Build(TweakSettings s)
    {
        var list = new List<ITweak>();
        if (s.CanPickupWeapons.Count > 0) list.Add(new WeaponPickupTweak(s.CanPickupWeapons));
        if (s.ZanKeepsRealWeapons) list.Add(new ZanRealWeaponsTweak());
        if (Math.Abs(s.HealthMultiplier - 1.0) > 1e-9 || s.HealthByCharacter.Values.Any(v => Math.Abs(v - 1.0) > 1e-9))
            list.Add(new HealthTweak(s.HealthMultiplier, s.HealthByCharacter));
        // Dégâts, Survie : phase 4 (emplacement des niveaux de difficulté non confirmé).
        return list;
    }

    public static TweakReport Apply(Bigfile bigfile, TweakSettings s)
    {
        var result = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var t in Build(s)) result[t.Id] = t.Apply(bigfile);
        return new TweakReport(result);
    }
}
