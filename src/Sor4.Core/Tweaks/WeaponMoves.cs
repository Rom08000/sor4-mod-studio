using Sor4.Core.Formats;

namespace Sor4.Core.Tweaks;

/// <summary>
/// Coups avec arme pour un personnage qui ne pouvait pas ramasser d'arme (ex. Roo de SOR3).
///
/// Constat (build 10813006) : ramasser une arme ne suffit pas, il faut aussi des « coups » (CharacterData,
/// champ 99 répété) dont l'exigence d'arme (champ 22) n'est pas « aucune ». Roo n'en a aucun, alors que
/// ses animations (AnimatedSpriteData) contiennent déjà WeaponAttack, WeaponThrow… dessinées avec ses
/// propres sprites. On recopie donc les coups d'arme d'un personnage donneur (Axel de SOR3), uniquement
/// quand le personnage possède l'animation du même nom : sans animation, le coup n'est pas ajouté.
/// </summary>
public static class WeaponMoves
{
    public const int FieldAnimations = 1;      // 1.1 = référence AnimatedSpriteData
    public const int FieldMove = 99;           // coup (message)
    public const int MoveName = 1;             // nom du coup
    public const int MoveAnimationOverride = 5; // animation à utiliser (sinon : nom du coup)
    public const int MoveWeaponRequirement = 22; // 0 = aucune, 12 = « Ignore »
    public const string Donor = "characters/sor3_playables/chrsor3axel";

    /// <summary>Exigence d'arme réelle (1 à 11 : tuyau, batte, katana, couteau…).</summary>
    public static bool IsWeaponMove(ProtoMessage move) =>
        move.Get(MoveWeaponRequirement) is { Wire: WireType.Varint } f && f.Varint is >= 1 and <= 11;

    /// <summary>
    /// A au moins un coup pour l'arme de base (1 = tuyau). Le jeu se rabat sur ces coups pour les armes sans coup dédié ;
    /// le lancer de fiole (5, « PuckThrow » de Roo et Shiva SOR3) ne compte pas.
    /// </summary>
    public static bool HasWeaponMoves(ProtoMessage character) =>
        Moves(character).Any(m => m.Message?.Get(MoveWeaponRequirement) is { Wire: WireType.Varint, Varint: 1 });

    private static IEnumerable<(ProtoField Field, ProtoMessage? Message)> Moves(ProtoMessage character) =>
        character.GetAll(FieldMove).Select(f => (f, f.AsMessage()));

    private static string Name(ProtoMessage move) =>
        move.Get(MoveName) is { Wire: WireType.LengthDelimited } f ? f.String : "";

    private static string AnimationOf(ProtoMessage move)
    {
        var o = move.Get(MoveAnimationOverride);
        if (o is { Wire: WireType.LengthDelimited })
        {
            // Selon les entrées, 5 est une chaîne ou un message { 1: chaîne }.
            var sub = o.AsMessage();
            var inner = sub?.Get(1);
            if (inner is { Wire: WireType.LengthDelimited } && sub!.Fields.Count == 1) return inner.String;
            if (o.Bytes.Length > 0) return o.String;
        }
        return Name(move);
    }

    /// <summary>Noms des animations d'un personnage (AnimatedSpriteData référencé par 1.1).</summary>
    public static HashSet<string> AnimationNames(Bigfile bf, ProtoMessage character)
    {
        var names = new HashSet<string>(StringComparer.Ordinal);
        var refField = character.GetPath("1.1");
        if (refField is not { Wire: WireType.LengthDelimited }) return names;
        var sprite = bf.Find("AnimatedSpriteData", refField.String);
        if (sprite == null) return names;
        foreach (var f in ProtoMessage.Parse(sprite.Payload).GetAll(1))
        {
            var anim = f.AsMessage();
            if (anim?.Get(1) is { Wire: WireType.LengthDelimited } n) names.Add(n.String);
        }
        return names;
    }

    public const int MoveInput = 2;    // 1 = attaque, 3 = lancer
    public const int MoveAirborne = 3; // 0 = au sol
    public const string OwnWeaponAttack = "WeaponAttack";

    /// <summary>A un coup de frappe au sol avec une vraie arme (pas seulement des lancers).</summary>
    public static bool HasWeaponAttack(ProtoMessage character) =>
        Moves(character).Any(m => m.Message != null && IsWeaponMove(m.Message) && V(m.Message, MoveInput) == 1 && V(m.Message, MoveAirborne) == 0);

    private static ulong V(ProtoMessage m, int n) => m.Get(n) is { Wire: WireType.Varint } f ? f.Varint : 0;

    /// <summary>
    /// Ajoute un coup de frappe avec arme qui copie le premier coup d'attaque au sol sans arme du personnage
    /// (même animation, mêmes zones de coup), avec l'exigence « tuyau » (1), sur laquelle le jeu se rabat pour les autres armes.
    /// Renvoie le nom de l'animation réutilisée, ou null si rien à faire.
    /// </summary>
    public static string? AddOwnWeaponAttack(ProtoMessage character)
    {
        if (HasWeaponAttack(character)) return null;
        var basic = Moves(character).Select(m => m.Message).FirstOrDefault(m => m != null && V(m, MoveInput) == 1 && V(m, MoveAirborne) == 0
                                                                       && V(m, 4) == 0 && V(m, MoveWeaponRequirement) == 0 && m.Get(MoveAnimationOverride) == null);
        if (basic == null) return null;
        string anim = Name(basic);
        var clone = ProtoMessage.Parse(basic.ToBytes());
        clone.Get(MoveName)!.Bytes = System.Text.Encoding.UTF8.GetBytes(OwnWeaponAttack);
        clone.Insert(ProtoField.CreateBytes(MoveAnimationOverride, System.Text.Encoding.UTF8.GetBytes(anim)));
        clone.SetVarint(MoveWeaponRequirement, 1);
        character.Insert(ProtoField.CreateMessage(FieldMove, clone));
        return anim;
    }

    /// <summary>
    /// Ajoute au personnage les coups d'arme du donneur dont l'animation existe chez lui.
    /// Renvoie les noms des coups ajoutés (vide si rien à faire ou impossible).
    /// </summary>
    public static IReadOnlyList<string> AddMissing(Bigfile bf, ProtoMessage character)
    {
        if (HasWeaponMoves(character)) return Array.Empty<string>();
        var donorEntry = bf.Find(CharacterCatalog.CharacterType, Donor);
        if (donorEntry == null) return Array.Empty<string>();
        var anims = AnimationNames(bf, character);
        var existing = new HashSet<string>(Moves(character).Where(m => m.Message != null).Select(m => Name(m.Message!)));
        var added = new List<string>();
        foreach (var (field, move) in Moves(ProtoMessage.Parse(donorEntry.Payload)))
        {
            if (move == null || !IsWeaponMove(move)) continue;
            string name = Name(move);
            if (name.Length == 0 || existing.Contains(name) || !anims.Contains(AnimationOf(move))) continue;
            // Copie à l'octet du coup du donneur, insérée après les coups existants.
            character.Insert(ProtoField.CreateBytes(FieldMove, field.Bytes.ToArray()));
            existing.Add(name);
            added.Add(name);
        }
        return added;
    }
}
