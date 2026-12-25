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

    /// <summary>Expérimental : Shiva (SOR4) garde l'arme en main et frappe avec, au lieu de la lancer aussitôt.</summary>
    public bool ShivaHoldsWeapons { get; set; }

    /// <summary>Multiplicateur de vie des personnages jouables (0,5 à 3).</summary>
    public double HealthMultiplier { get; set; } = 1.0;

    /// <summary>Multiplicateur de vie propre à un personnage (page Joueurs) ; remplace le multiplicateur global pour lui.</summary>
    public Dictionary<string, double> HealthByCharacter { get; set; } = new();

    /// <summary>Multiplicateur du soin donné par la nourriture (pomme, poulet) : 1 à 3.</summary>
    public double FoodMultiplier { get; set; } = 1.0;

    /// <summary>Multiplicateur de solidité des armes (coups encaissés avant de casser) : 1 à 5.</summary>
    public double WeaponDurabilityMultiplier { get; set; } = 1.0;

    /// <summary>Multiplicateur des dégâts des coups des ennemis (0,25 à 2).</summary>
    public double EnemyDamageMultiplier { get; set; } = 1.0;

    /// <summary>Multiplicateur de la vie des ennemis (0,25 à 3).</summary>
    public double EnemyHealthMultiplier { get; set; } = 1.0;

    /// <summary>Histoire perso, jouée par « HISTOIRE PERSO » et « NIVEAUX PERSO » du menu principal (null = aucune ; l'histoire d'origine ne change jamais).</summary>
    public Sor4.Core.Story.CustomStory? Story { get; set; }

    /// <summary>Niveaux créés à écrire dans le jeu (ceux de l'histoire jouée).</summary>
    public List<Sor4.Core.Levels.CustomLevel> Levels { get; set; } = new();

    /// <summary>Survie jouée dans le mode Survie (null = Survie d'origine).</summary>
    public Sor4.Core.Survival.CustomSurvival? Survival { get; set; }

    public const double MinHealthMultiplier = 0.5;
    public const double MaxHealthMultiplier = 3.0;

    public bool IsNeutral => CanPickupWeapons.Count == 0 && !ZanKeepsRealWeapons && !ShivaHoldsWeapons && Math.Abs(HealthMultiplier - 1.0) < 1e-9
                             && HealthByCharacter.Values.All(v => Math.Abs(v - 1.0) < 1e-9)
                             && Math.Abs(FoodMultiplier - 1.0) < 1e-9 && Math.Abs(WeaponDurabilityMultiplier - 1.0) < 1e-9
                             && Math.Abs(EnemyDamageMultiplier - 1.0) < 1e-9 && Math.Abs(EnemyHealthMultiplier - 1.0) < 1e-9
                             && Story == null && Levels.Count == 0 && Survival == null;

    public TweakSettings Clone() => new()
    {
        CanPickupWeapons = new Dictionary<string, bool>(CanPickupWeapons),
        ZanKeepsRealWeapons = ZanKeepsRealWeapons,
        ShivaHoldsWeapons = ShivaHoldsWeapons,
        HealthMultiplier = HealthMultiplier,
        HealthByCharacter = new Dictionary<string, double>(HealthByCharacter),
        FoodMultiplier = FoodMultiplier,
        WeaponDurabilityMultiplier = WeaponDurabilityMultiplier,
        EnemyDamageMultiplier = EnemyDamageMultiplier,
        EnemyHealthMultiplier = EnemyHealthMultiplier,
        Story = Story?.Clone(),
        Levels = Levels.Select(l => l.Clone()).ToList(),
        Survival = Survival?.Clone(),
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

/// <summary>
/// Expérimental : Shiva (SOR4) garde l'arme ramassée au lieu de la lancer aussitôt.
/// Constat (build 10813006) : il a les coups de lancer (exigence d'arme 1, commande 3) mais aucun coup de frappe avec arme
/// (commande 1), ni animation dessinée avec une arme. Les champs 165 et 166 valent 1 chez lui seul, parmi tous les CharacterData.
/// On ajoute un coup de frappe avec arme qui réutilise son animation de base (« Claw »), on remet 165 et 166 à 0,
/// et on retire l'événement de lâcher d'arme de son animation « PickupWeapon » (essai 2 : le premier ne suffisait pas en partie).
/// L'arme peut flotter près de lui : ses images n'ont pas de point d'accroche pour une arme.
/// </summary>
public sealed class ShivaHoldsWeaponsTweak : ITweak
{
    public const string Shiva = "characters/sor4_playables/chrsor4shiva";
    public string Id => "shiva-armes";
    public string DisplayName => "Shiva (SOR4) garde les armes";

    public IReadOnlyList<string> Apply(Bigfile bigfile)
    {
        var e = bigfile.Find(CharacterCatalog.CharacterType, Shiva);
        if (e == null) return Array.Empty<string>();
        var msg = ProtoMessage.Parse(e.Payload);
        bool modified = false;
        foreach (int n in new[] { 165, 166 })
            if (msg.Get(n) is { Wire: WireType.Varint, Varint: not 0 }) { msg.SetVarint(n, 0); modified = true; }
        if (WeaponMoves.AddOwnWeaponAttack(msg) != null) modified = true;
        // 0.1.12 : sa frappe avec arme prend la poussée de paume (voir StrikeAnimation plus bas) au lieu de « Claw ».
        var sprite0 = bigfile.Find("AnimatedSpriteData", ShivaSprite);
        bool hasPick = sprite0 != null && FindAnim(ProtoMessage.Parse(sprite0.Payload), PickupAnimation) != null
                       || sprite0 != null && FindAnim(ProtoMessage.Parse(sprite0.Payload), StrikeAnimation) != null;
        if (hasPick)
            foreach (var mv in msg.GetAll(WeaponMoves.FieldMove).Select(f => f.AsMessage()))
                if (mv?.Get(1) is { Wire: WireType.LengthDelimited } mn && mn.String == WeaponMoves.OwnWeaponAttack
                    && mv.Get(WeaponMoves.MoveAnimationOverride) is { } ov && ov.String != StrikeAnimation)
                { ov.Bytes = System.Text.Encoding.UTF8.GetBytes(StrikeAnimation); modified = true; }
        // 0.1.13 : la frappe avec arme s'enchaîne sur elle-même (voir ChainStrikeToItself).
        if (hasPick)
            foreach (var mv in msg.GetAll(WeaponMoves.FieldMove).Select(f => f.AsMessage()))
                if (mv?.Get(1) is { Wire: WireType.LengthDelimited } mn && mn.String == WeaponMoves.OwnWeaponAttack && ChainStrikeToItself(mv))
                    modified = true;
        var changed = new List<string>();
        if (modified) { e.Payload = msg.ToBytes(); changed.Add(e.Name); }

        // Essai 2 (0.1.7) : en 0.1.6, avec ce qui précède, il lançait toujours l'arme. Comme Roo (SOR3), les autres
        // personnages ramassent avec l'animation « Pickup », sans événement. Shiva a en plus « PickupWeapon » (33 images,
        // à lui seul) dont l'image 20 porte l'événement de lâcher d'arme (champ 24), le même que dans son « WeaponThrow » :
        // c'est le lancer automatique. On retire seulement cet événement ; l'animation et l'effet visuel restent.
        // Essai 3 (0.1.8) : en 0.1.7, il fait toujours le geste et l'arme tombe à ses pieds. « PickupWeapon » n'est cité
        // nulle part dans les données : le jeu le cherche par son nom. On le renomme pour que le jeu prenne « Pickup »,
        // le ramassage ordinaire de Shiva (12 images, sans événement, comme Axel et Roo).
        // Essai 4 (0.1.9) : en 0.1.8, il ramasse en s'accroupissant puis l'arme retombe devant lui (vidéo du 22/12).
        // L'événement 24 est le « lâcher d'arme » : chez Axel il n'apparaît que dans les lancers et les coups spéciaux,
        // alors que chez Shiva il est aussi à la 1re image de Stand, Walk, Jump, Land, Catch et des coups reçus légers.
        // Il lâchait donc l'arme dès qu'il se remettait debout. On le retire de ces animations-là ; les lancers,
        // les coups spéciaux (Ultra) et les saisies le gardent, comme chez Axel.
        var sprite = bigfile.Find("AnimatedSpriteData", ShivaSprite);
        if (sprite != null)
        {
            var spr = ProtoMessage.Parse(sprite.Payload);
            int removed = 0;
            removed += BuildThrowAndStrike(spr);
            foreach (var anim in spr.GetAll(1).Select(f => f.AsMessage()).Where(a => a?.Get(1) is { Wire: WireType.LengthDelimited } n && ReleaseRemovedFrom.Contains(n.String)))
                foreach (var frame in anim!.GetAll(3).Select(f => f.AsMessage()))
                    if (frame?.Get(3) is { } evField && evField.AsMessage() is { } events)
                    {
                        int r = RemoveRelease(events);
                        if (r > 0 && events.Fields.Count == 0) frame.Remove(evField);   // même forme d'image que chez Axel
                        removed += r;
                    }
            // Essai 5 (0.1.11) : en 0.1.10 il garde l'arme, bien placée debout et en marchant, mais elle se dessine
            // à ses pieds pendant ses coups (Claw…) et en l'air pendant les coups sautés. Le champ 5 de chaque image
            // est le point où l'arme tenue est dessinée (position, angle) : Stand, Walk, Jump l'ont, ses coups non.
            // On donne aux images qui n'en ont pas celui de l'image précédente, à défaut celui de la 1re image de « Stand ».
            var standAnchor = spr.GetAll(1).Select(f => f.AsMessage()).FirstOrDefault(a => a?.Get(1) is { Wire: WireType.LengthDelimited } sn && sn.String == "Stand")
                ?.GetAll(3).Select(f => f.AsMessage()?.Get(AnchorField)).FirstOrDefault(a => a != null);
            if (standAnchor != null)
                foreach (var anim in spr.GetAll(1).Select(f => f.AsMessage()))
                {
                    var last = standAnchor;
                    foreach (var frame in anim?.GetAll(3).Select(f => f.AsMessage()) ?? Enumerable.Empty<ProtoMessage?>())
                    {
                        if (frame == null) continue;
                        if (frame.Get(AnchorField) is { } own) { last = own; continue; }
                        frame.Insert(ProtoField.CreateBytes(AnchorField, last.Bytes.ToArray()));
                        removed++;
                    }
                }
            foreach (var anim in spr.GetAll(1).Select(f => f.AsMessage()))
                if (anim?.Get(1) is { Wire: WireType.LengthDelimited } n && n.String == PickupAnimation)
                { n.Bytes = System.Text.Encoding.UTF8.GetBytes(DisabledPickupAnimation); removed++; }
            if (removed > 0) { sprite.Payload = spr.ToBytes(); changed.Add(sprite.Name); }
        }
        return changed;
    }

    public const string ShivaSprite = "animatedsprites/sor4/playables/sprsor4shiva_playable";
    public const string StrikeAnimation = "WeaponStrikeShiva";
    /// <summary>Image de « PickupWeapon » où commence la frappe (genou levé, bras croisés), et image de la poussée.</summary>
    public const int StrikeFirstFrame = 11, ThrustFrame = 19, ReleaseFrame = 20;

    /// <summary>Champ d'un coup : enchaînement {1 = coup suivant, 2 = touche (1 = frappe), 4 = {1 = image (Q16)}}.</summary>
    public const int MoveLink = 7;
    /// <summary>Image de la frappe à partir de laquelle un nouvel appui relance la frappe (après la poussée, image 8).</summary>
    public const int StrikeChainFrame = 12;

    /// <summary>
    /// Essai 7 (0.1.13) : en 0.1.12, seul le 1er coup de la série était la frappe avec arme ; le coup « WeaponAttack »
    /// étant une copie de « Claw », un 2e appui enchaînait sur « Claw2 », etc., arme figée à la hanche.
    /// Ses enchaînements à la touche de frappe sont remplacés par un seul, vers lui-même, comme le fait « Claw »
    /// d'origine ({1='Claw' 2=1 4={1=10}}) : chaque appui rejoue la frappe avec arme. Les autres enchaînements
    /// (ex. lancer) sont gardés. Idempotent.
    /// </summary>
    public static bool ChainStrikeToItself(ProtoMessage move)
    {
        var links = move.GetAll(MoveLink).Select(f => (Field: f, Msg: f.AsMessage())).Where(l => l.Msg != null).ToList();
        var strikeLinks = links.Where(l => l.Msg!.Get(2) is { Wire: WireType.Varint, Varint: 1 }).ToList();
        string Target(ProtoMessage l) => l.Get(1) is { Wire: WireType.LengthDelimited } t ? t.String : "";
        if (strikeLinks.Count == 1 && Target(strikeLinks[0].Msg!) == WeaponMoves.OwnWeaponAttack) return false;
        if (strikeLinks.Count == 0) return false;
        // Modèle : l'enchaînement de « Claw » vers lui-même (pas « Claw2 »), à défaut le premier.
        var model = strikeLinks.FirstOrDefault(l => !Target(l.Msg!).EndsWith("2")).Msg ?? strikeLinks[0].Msg!;
        var self = ProtoMessage.Parse(model.ToBytes());
        self.Get(1)!.Bytes = System.Text.Encoding.UTF8.GetBytes(WeaponMoves.OwnWeaponAttack);
        if (self.Get(4) is { } old) self.Remove(old);
        var at = new ProtoMessage(); at.SetVarint(1, (ulong)(StrikeChainFrame << 16));
        self.Insert(ProtoField.CreateMessage(4, at));
        foreach (var l in strikeLinks) move.Remove(l.Field);
        move.Insert(ProtoField.CreateMessage(MoveLink, self));
        return true;
    }

    private static ProtoMessage? FindAnim(ProtoMessage spr, string name) =>
        spr.GetAll(1).Select(f => f.AsMessage()).FirstOrDefault(a => a?.Get(1) is { Wire: WireType.LengthDelimited } n && n.String == name);

    /// <summary>Champ « angle » d'un point d'arme ({1 = angle en radians, Q16}) ; 0 = arme horizontale, pointe vers l'avant.</summary>
    public const int AnchorAngleField = 2;
    /// <summary>Position de la main tendue pendant la poussée (unités du jeu, origine aux pieds).</summary>
    public const double StrikeHandX = 1.4, StrikeHandY = 2.6;
    // 0.1.16 : mesuré sur la vidéo de la 0.1.15 (≈ 88 px par unité, le tuyau tenu debout sert d'étalon) :
    // tuyau 0,42 au-dessus de la paume et tenu par son extrémité ; descendu et reculé pour que la main le tienne.

    private static ProtoField? Horizontal(ProtoField? anchor)
    {
        if (anchor?.AsMessage() is not { } m) return anchor;
        var copy = ProtoMessage.Parse(m.ToBytes());
        if (copy.Get(AnchorAngleField) is { } old) copy.Remove(old);
        // 0.1.15 : le point d'arme est le centre de l'arme ; celui d'origine (arme verticale) était au-dessus de la main.
        // Mesuré sur les vidéos des 0.1.14 et 0.1.15 ; recalé sur la main tendue (voir StrikeHandX / StrikeHandY).
        if (copy.Get(1) is { } oldPos) copy.Remove(oldPos);
        ProtoMessage Coord(double v) { var c = new ProtoMessage(); c.SetVarint(1, (ulong)(uint)(int)Math.Round(v * 65536)); return c; }
        var pos = new ProtoMessage();
        pos.Insert(ProtoField.CreateMessage(1, Coord(StrikeHandX)));
        pos.Insert(ProtoField.CreateMessage(2, Coord(StrikeHandY)));
        copy.Insert(ProtoField.CreateMessage(1, pos));
        var angle = new ProtoMessage(); angle.SetVarint(1, 0);
        copy.Insert(ProtoField.CreateMessage(AnchorAngleField, angle));
        return ProtoField.CreateMessage(AnchorField, copy);
    }

    private static bool IsZeroAnchor(ProtoField? a) =>
        a?.AsMessage() is { } m && m.GetPath("1.1.1") is { Varint: 0 } && m.GetPath("1.2.1") is { Varint: 0 };

    /// <summary>
    /// Essai 6 (0.1.12), vidéo du 22/12 : il garde l'arme, mais (1) sa frappe « Claw » laisse l'arme à la hanche,
    /// et (2) en lançant, il ne fait plus de geste : son animation « WeaponThrow » n'a que 2 images immobiles.
    /// Le vrai geste de lancer d'origine est « PickupWeapon » (genou levé, poussée de paume, lâcher à l'image 20),
    /// avec des points d'arme dessinés par les auteurs du jeu pour chaque image.
    /// (1) « WeaponThrow » reçoit les 33 images d'origine de « PickupWeapon » (lâcher compris) : le geste revient.
    /// (2) Nouvelle animation de frappe : images 11 à 32 de « PickupWeapon », sans le lâcher ; l'arme suit la main
    ///     jusqu'à la poussée (image 19), y reste, puis revient à la hanche. Zones de coup reprises de « Claw »,
    ///     fenêtre de frappe calée sur la poussée.
    /// Idempotent : ne fait rien si l'animation de frappe existe déjà.
    /// </summary>
    private static int BuildThrowAndStrike(ProtoMessage spr)
    {
        if (FindAnim(spr, StrikeAnimation) != null) return 0;
        var pick = FindAnim(spr, PickupAnimation);
        var thr = FindAnim(spr, "WeaponThrow");
        var claw = FindAnim(spr, "Claw");
        var stand = FindAnim(spr, "Stand");
        var standAnchor = stand?.GetAll(3).Select(f => f.AsMessage()?.Get(AnchorField)).FirstOrDefault(a => a != null);
        if (pick == null || thr == null || claw == null || standAnchor == null) return 0;
        var frames = pick.GetAll(3).Select(f => f.Bytes.ToArray()).ToList();
        if (frames.Count <= ReleaseFrame + 1) return 0;

        ProtoField Frame(byte[] bytes, ProtoField? anchor, bool dropRelease)
        {
            var fr = ProtoMessage.Parse(bytes);
            if (anchor != null || IsZeroAnchor(fr.Get(AnchorField)))
            {
                if (fr.Get(AnchorField) is { } old) fr.Remove(old);
                fr.Insert(ProtoField.CreateBytes(AnchorField, (anchor ?? standAnchor).Bytes.ToArray()));
            }
            if (dropRelease && fr.Get(3) is { } evField && evField.AsMessage() is { } events
                && RemoveRelease(events) > 0 && events.Fields.Count == 0) fr.Remove(evField);
            return ProtoField.CreateMessage(3, fr);
        }

        // (1) Lancer : mêmes images que « PickupWeapon », point d'arme de « Stand » là où il valait 0 (au sol).
        foreach (var f in thr.GetAll(3).ToList()) thr.Remove(f);
        foreach (var b in frames) thr.Insert(Frame(b, null, dropRelease: false));

        // (2) Frappe.
        var strike = new ProtoMessage();
        strike.Insert(ProtoField.CreateBytes(1, System.Text.Encoding.UTF8.GetBytes(StrikeAnimation)));
        // 0.1.14 : arme horizontale pendant la poussée et tant que le bras est tendu, comme le coup de couteau d'Axel
        // (angle 0, pointe vers l'avant) ; position : la main tendue (point d'arme d'origine de l'image 19).
        var thrust = Horizontal(ProtoMessage.Parse(frames[ThrustFrame]).Get(AnchorField));
        for (int i = StrikeFirstFrame; i < frames.Count; i++)
        {
            // 0.1.17 : horizontale aussi pendant la préparation (genou levé) : l'arme reste à la hanche comme debout
            // (point d'arme de « Stand », angle 0), au lieu de l'angle d'origine en diagonale.
            ProtoField? anchor = i < ThrustFrame ? standAnchor : i < frames.Count - 1 ? thrust : standAnchor;
            strike.Insert(Frame(frames[i], anchor, dropRelease: true));
        }
        int count = frames.Count - StrikeFirstFrame;
        foreach (var box in claw.GetAll(4).Select(f => f.AsMessage()).Where(b => b != null))
        {
            var nb = ProtoMessage.Parse(box!.ToBytes());
            if (nb.Get(2) is { Varint: 0 }) nb.SetVarint(3, (ulong)(ThrustFrame - StrikeFirstFrame));   // fenêtre de frappe
            else { nb.SetVarint(3, 0); nb.SetVarint(4, (ulong)count); }                                // corps : toute l'animation
            strike.Insert(ProtoField.CreateMessage(4, nb));
        }
        if (pick.Get(5) is { Wire: WireType.Varint } five) strike.Insert(ProtoField.CreateVarint(5, five.Varint));
        spr.Insert(ProtoField.CreateMessage(1, strike));
        return 1;
    }
    public const string PickupAnimation = "PickupWeapon";
    public const string DisabledPickupAnimation = "PickupWeaponOff";
    public static readonly string[] ReleaseRemovedFrom =
        { PickupAnimation, "Stand", "Walk", "JumpStart", "Jump", "Land", "Catch", "StandHitMiddle", "StandHitHigh" };
    public const int ReleaseEvent = 24;
    /// <summary>Champ d'une image d'animation : point où l'arme tenue est dessinée.</summary>
    public const int AnchorField = 5;

    /// <summary>Retire, dans la liste d'événements d'une image, ceux qui lâchent l'arme (champ 24), à toute profondeur.</summary>
    private static int RemoveRelease(ProtoMessage events)
    {
        int n = 0;
        foreach (var f in events.Fields.ToList())
        {
            if (f.Number == ReleaseEvent) { if (events.Remove(f)) n++; continue; }
            if (f.Wire != WireType.LengthDelimited || f.AsMessage() is not { } sub || sub.Fields.Count == 0) continue;
            if (sub.Fields.Count == 1 && sub.Fields[0].Number == ReleaseEvent) { if (events.Remove(f)) n++; continue; }
            n += RemoveRelease(sub);
        }
        return n;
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

/// <summary>
/// Objets ramassables (PickupData) : soin de la nourriture (champ 2.1, entrées avec l'effet « fxpickuplife »)
/// et solidité des armes (champ 3.3.1). Les objets à usage unique (solidité 1) et le tuyau invincible ne changent pas.
/// </summary>
public sealed class PickupTweak : ITweak
{
    public const string PickupType = "PickupData";
    private readonly double _food, _durability;

    public PickupTweak(double food, double durability)
    {
        if (food < 1 - 1e-9 || food > 3 + 1e-9) throw new ArgumentOutOfRangeException(nameof(food), "Le soin doit être entre 100 % et 300 %.");
        if (durability < 1 - 1e-9 || durability > 5 + 1e-9) throw new ArgumentOutOfRangeException(nameof(durability), "La solidité doit être entre 100 % et 500 %.");
        _food = food; _durability = durability;
    }

    public string Id => "objets";
    public string DisplayName => "Nourriture et armes";

    public IReadOnlyList<string> Apply(Bigfile bigfile)
    {
        var changed = new List<string>();
        foreach (var e in bigfile.OfType(PickupType))
        {
            var msg = ProtoMessage.Parse(e.Payload);
            if (Math.Abs(_food - 1) > 1e-9 && msg.GetPath("4.1") is { Wire: WireType.LengthDelimited } fx
                && System.Text.Encoding.UTF8.GetString(fx.Bytes).EndsWith("fxpickuplife") && msg.GetMessage(2) is { } heal)
            {
                double v = ScaledInt.Read(heal);
                if (v > 0) ScaledInt.Write(heal, Math.Round(v * _food));
            }
            if (Math.Abs(_durability - 1) > 1e-9 && msg.GetMessage(3)?.GetMessage(3) is { } dur)
            {
                double v = ScaledInt.Read(dur);
                if (v >= 2 && v < 9999) ScaledInt.Write(dur, Math.Min(9998, Math.Round(v * _durability)));
            }
            if (!msg.IsModified) continue;
            e.Payload = msg.ToBytes();
            changed.Add(e.Name);
        }
        return changed;
    }
}

/// <summary>
/// Ennemis (CharacterData sous « _enemies/ ») : dégâts des coups (champ 6.1 de chaque coup 99, même forme que les armes)
/// et vie max (champ 9.1). Les projectiles (couteaux lancés, balles) ne changent pas.
/// </summary>
public sealed class EnemyTweak : ITweak
{
    public const int FieldMove = 99, FieldAttack = 6, FieldDamage = 1;
    private readonly double _damage, _health;

    public EnemyTweak(double damage, double health)
    {
        if (damage < 0.25 - 1e-9 || damage > 2 + 1e-9) throw new ArgumentOutOfRangeException(nameof(damage), "Les dégâts des ennemis doivent être entre 25 % et 200 %.");
        if (health < 0.25 - 1e-9 || health > 3 + 1e-9) throw new ArgumentOutOfRangeException(nameof(health), "La vie des ennemis doit être entre 25 % et 300 %.");
        _damage = damage; _health = health;
    }

    public static bool IsEnemy(BigfileEntry e) =>
        e.TypeName == CharacterCatalog.CharacterType && e.Name.Contains("_enemies/", StringComparison.Ordinal);

    public string Id => "ennemis";
    public string DisplayName => "Ennemis";

    public IReadOnlyList<string> Apply(Bigfile bigfile)
    {
        var changed = new List<string>();
        foreach (var e in bigfile.Entries.Where(IsEnemy))
        {
            var msg = ProtoMessage.Parse(e.Payload);
            if (Math.Abs(_damage - 1) > 1e-9)
                foreach (var move in msg.GetAll(FieldMove))
                {
                    if (move.Wire != WireType.LengthDelimited || move.AsMessage() is not { } m) continue;
                    foreach (var atk in m.GetAll(FieldAttack))
                    {
                        if (atk.Wire != WireType.LengthDelimited || atk.AsMessage()?.GetMessage(FieldDamage) is not { } dmg) continue;
                        double v = ScaledInt.Read(dmg);
                        if (v > 0) ScaledInt.Write(dmg, Math.Max(1, Math.Round(v * _damage)));
                    }
                }
            if (Math.Abs(_health - 1) > 1e-9 && msg.GetMessage(CharacterCatalog.FieldMaxHealth) is { } hp)
            {
                double v = ScaledInt.Read(hp);
                if (v > 0) ScaledInt.Write(hp, Math.Max(1, Math.Round(v * _health)));
            }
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
        if (s.ShivaHoldsWeapons) list.Add(new ShivaHoldsWeaponsTweak());
        if (Math.Abs(s.HealthMultiplier - 1.0) > 1e-9 || s.HealthByCharacter.Values.Any(v => Math.Abs(v - 1.0) > 1e-9))
            list.Add(new HealthTweak(s.HealthMultiplier, s.HealthByCharacter));
        if (Math.Abs(s.FoodMultiplier - 1.0) > 1e-9 || Math.Abs(s.WeaponDurabilityMultiplier - 1.0) > 1e-9)
            list.Add(new PickupTweak(s.FoodMultiplier, s.WeaponDurabilityMultiplier));
        if (Math.Abs(s.EnemyDamageMultiplier - 1.0) > 1e-9 || Math.Abs(s.EnemyHealthMultiplier - 1.0) > 1e-9)
            list.Add(new EnemyTweak(s.EnemyDamageMultiplier, s.EnemyHealthMultiplier));
        if (s.Levels.Count > 0) list.Add(new Sor4.Core.Levels.LevelsTweak(s.Levels)); // avant l'histoire, qui s'y réfère
        if (s.Story != null) list.Add(new Sor4.Core.Story.StoryTweak(s.Story.Chapters, s.Levels));
        if (s.Survival != null) list.Add(new Sor4.Core.Survival.SurvivalTweak(s.Survival, s.Levels));
        // Nombre d'ennemis : demande de modifier les vagues des niveaux (à venir). (emplacement des niveaux de difficulté non confirmé).
        return list;
    }

    public static TweakReport Apply(Bigfile bigfile, TweakSettings s)
    {
        var result = new Dictionary<string, IReadOnlyList<string>>();
        foreach (var t in Build(s)) result[t.Id] = t.Apply(bigfile);
        return new TweakReport(result);
    }
}
