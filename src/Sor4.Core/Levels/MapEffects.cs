using System.Text;
using Sor4.Core.Formats;

namespace Sor4.Core.Levels;

/// <summary>Événement d'une étape de carte neuve (animations du jeu déclenchées à l'arrivée de l'étape).</summary>
/// <summary>Pièges du jeu posables dans une étape (0.2.3). Chacun apporte sa base dessinée (vanne, bouche de lave) : rien à peindre.</summary>
public enum TrapKind
{
    None,
    /// <summary>Vannes au sol qui crachent de la vapeur par intervalles (niveau 5, le bateau).</summary>
    Steam,
    /// <summary>Bouches de lave au sol qui jaillissent par intervalles (Survie, arène du volcan).</summary>
    Lava,
}

public enum StopEvent
{
    None,
    /// <summary>Une grille de cellule (niveau 2-1) s'ouvre et une partie des ennemis en sort, puis elle se referme.</summary>
    Gate,
    /// <summary>Un Donovan défonce une porte (début du niveau 1-1), en plus des ennemis de l'étape.</summary>
    DoorBreak,
    /// <summary>Deux lance-flammes du mode Survie (arène 3), aux bords de la zone de combat.</summary>
    FlameThrowers,
}

/// <summary>Flamme posée sur la carte (torche, bougies, feu), à placer sur un support dessiné dans l'image.</summary>
public sealed class MapLight
{
    /// <summary>« torche », « bougie » ou « feu ».</summary>
    public string Kind { get; set; } = "torche";
    /// <summary>Position du pied de la flamme, en pixels depuis le bord gauche et depuis le bas de l'image.</summary>
    public int XPx { get; set; }
    public int YPx { get; set; }
    /// <summary>Vrai si le logiciel dessine aussi le support (applique, chandelier, tonneau) dans l'image.</summary>
    public bool Support { get; set; }
    /// <summary>Vrai pour une flamme du placement automatique (recalculée, jamais enregistrée).</summary>
    [System.Text.Json.Serialization.JsonIgnore] public bool Auto { get; set; }
    public MapLight Clone() => new() { Kind = Kind, XPx = XPx, YPx = YPx, Support = Support, Auto = Auto };
}

/// <summary>
/// Animations du jeu ajoutées aux cartes neuves : ambiances (pluie, feuilles…), flammes, et événements d'étape
/// (grille, porte défoncée, lance-flammes). Rien n'est dessiné : ce sont les objets du jeu, repris de ses décors
/// et de ses niveaux, puis placés sur la carte.
/// </summary>
public static class MapEffects
{
    public sealed record Ambience(string Key, string Label, string Anim, double StepUnits);

    /// <summary>Ambiances proposées : elles conviennent à n'importe quelle image.</summary>
    public static readonly Ambience[] Ambiences =
    {
        new("pluie", "🌧️ Pluie", "animatedsprites/sor4/fx/sprrain", 0),
        new("feuilles", "🍂 Feuilles au vent", "animatedsprites/sor4/fx/sprpetales_sombre", 9),
        new("petales", "🌸 Pétales au vent", "animatedsprites/sor4/fx/sprpetales", 9),
        new("poussiere", "✨ Poussière dans l'air", "animatedsprites/sor4/fx/sprgreydust", 14),
    };

    public sealed record LightKind(string Key, string Label, string Anim);

    public static readonly LightKind[] LightKinds =
    {
        new("torche", "🔥 Torche", "animatedsprites/sor4/decor/sprtorch01"),
        new("bougie", "🕯️ Bougies", "animatedsprites/sor4/decor/sprcandle01"),
        new("feu", "🛢️ Feu de tonneau", "animatedsprites/sor4/fx/sprbarrelfx_fireflames"),
    };

    public static readonly (StopEvent Value, string Label)[] Events =
    {
        (StopEvent.None, "— Aucun"),
        (StopEvent.Gate, "🚪 Une grille s'ouvre et des ennemis en sortent"),
        (StopEvent.DoorBreak, "💥 Un Donovan défonce une porte"),
        (StopEvent.FlameThrowers, "🔥 Lance-flammes aux bords"),
    };

    /// <summary>Pièges proposés : valeur, libellé, objet du jeu, niveau où prendre le modèle.</summary>
    public static readonly (TrapKind Value, string Label, string Hazard, string Level)[] TrapKinds =
    {
        (TrapKind.None, "— Aucun piège", "", ""),
        (TrapKind.Steam, "💨 Jets de vapeur (vannes au sol, niveau 5)", "objects/hazard_steam_jet_up", "levels/main_campaign/lvl_stage5_1"),
        (TrapKind.Lava, "🌋 Jets de lave (bouches au sol, Survie)", "objects/survival/hazard_fire_jet_up", "levels/survival/lvl_biome_2_a"),
    };

    /// <summary>Niveau d'où vient le modèle d'objet posé au sol (le couteau du niveau 1-2).</summary>
    public const string GroundLevel = "levels/main_campaign/lvl_stage1_2";
    public const int MaxGroundItems = 3, MaxTraps = 3;

    /// <summary>Objets posés au sol d'une étape : à gauche et au centre de la zone de combat, au milieu du sol.</summary>
    public static List<(double X, double Y, string Item)> GroundPlaces(NewMapSpec s, MapStop stop)
    {
        var list = new List<(double, double, string)>();
        int n = Math.Clamp(stop.GroundItems, 0, MaxGroundItems);
        if (n == 0) return list;
        var items = NewMapBuilder.DrawGround(s, Math.Max(0, s.Stops.IndexOf(stop)), stop, n);
        double x0 = NewMapBuilder.StopX(s, stop), w = NewMapBuilder.ArenaWidth;
        double y = NewMapBuilder.Bottom + (s.FloorBottomPx + s.FloorTopPx) / 2.0 / NewMapBuilder.PxPerUnit;
        for (int i = 0; i < Math.Min(n, items.Count); i++) list.Add((x0 + w * (0.22 + 0.17 * i), y + (i % 2 == 0 ? 0.3 : -0.3), items[i]));
        return list;
    }

    /// <summary>Pièges d'une étape : répartis dans la zone de combat, en quinconce sur la profondeur du sol, loin des bords.</summary>
    public static List<(double X, double Y, int Index)> TrapPlaces(NewMapSpec s, MapStop stop)
    {
        var list = new List<(double, double, int)>();
        if (stop.Trap == TrapKind.None) return list;
        int n = Math.Clamp(stop.Traps, 1, MaxTraps);
        double x0 = NewMapBuilder.StopX(s, stop), w = NewMapBuilder.ArenaWidth;
        double low = NewMapBuilder.Bottom + s.FloorBottomPx / NewMapBuilder.PxPerUnit, high = NewMapBuilder.Bottom + s.FloorTopPx / NewMapBuilder.PxPerUnit;
        for (int i = 0; i < n; i++)
        {
            double t = n == 1 ? 0.35 : 0.3 + 0.45 * i / (n - 1);
            list.Add((x0 + w * t, low + (high - low) * (i % 2 == 0 ? 0.62 : 0.32), i));
        }
        return list;
    }

    /// <summary>Nœuds des objets au sol et des pièges de l'étape (modèles pris dans les niveaux du jeu).</summary>
    public static IEnumerable<ProtoMessage> PlacedNodes(Bigfile bf, NewMapSpec s, MapStop stop)
    {
        var ground = GroundPlaces(s, stop);
        if (ground.Count > 0)
        {
            var tpl = Groups(Level(bf, GroundLevel)).SelectMany(Nodes).First(n => n.GetMessage(10)?.GetMessage(1)?.Get(1)?.String?.StartsWith("objects/pickup_") == true);
            foreach (var (x, y, item) in ground)
            {
                var n = Node(tpl, 0, x, y);
                var p = n.GetMessage(10)!;
                Replace(p, 1, RefMsg(item));
                Replace(n, 10, p);
                yield return n;
            }
        }
        var traps = TrapPlaces(s, stop);
        if (traps.Count > 0)
        {
            var kind = TrapKinds.First(k => k.Value == stop.Trap);
            var tpl = Groups(Level(bf, kind.Level)).SelectMany(Nodes).First(n => RefOf(n, 16) == kind.Hazard);
            ulong period = tpl.GetMessage(16)!.Get(3)?.Varint ?? 160;
            foreach (var (x, y, i) in traps)
            {
                var n = Node(tpl, 0, x, y);
                var h = n.GetMessage(16)!;
                foreach (var f in h.GetAll(7).ToList()) h.Remove(f);
                h.SetVarint(4, period * (ulong)i / (ulong)traps.Count);   // décalés : ils ne jaillissent pas tous ensemble
                Replace(n, 16, h);
                yield return n;
            }
        }
    }

    /// <summary>Objets du jeu utilisés par les objets au sol et les pièges (pour la vérification et les dépendances).</summary>
    public static IEnumerable<(string Name, string Type)> PlacedDeps(NewMapSpec s) =>
        s.Stops.SelectMany(st => GroundPlaces(s, st).Select(g => (g.Item, "PickupData")))
            .Concat(s.Stops.Where(st => st.Trap != TrapKind.None).Select(st => (TrapKinds.First(k => k.Value == st.Trap).Hazard, "HazardData")))
            .Distinct();

    public const string GateHazard = "objects/hazard_door_prison";
    public const string Door = "objects/object_door_police_station";
    public const string DoorBreaker = "characters/sor4_enemies/donovan/chrsor4_l0_donovan";
    public const string FlameThrower = "objects/survival/hazard_flame_thrower";
    private const string GateLevel = "levels/main_campaign/lvl_stage2_1", DoorLevel = "levels/main_campaign/lvl_stage1_1",
        DoorObjectLevel = "levels/main_campaign/lvl_stage2_2", FlameLevel = "levels/survival/lvl_biome_3_a";

    // ---------- Choix automatique (sans IA, ou pour compléter l'IA) ----------

    /// <summary>Mot entier présent dans la description (« abandonn* » : début de mot).</summary>
    // Sans accents des deux côtés : « egouts » (nom de fichier) trouve « égout ».
    private static bool Has(string scene, params string[] words) => words.Any(w => System.Text.RegularExpressions.Regex.IsMatch(Plain(scene),
        @"(?<![\p{L}])" + System.Text.RegularExpressions.Regex.Escape(Plain(w.TrimEnd('*'))) + (w.EndsWith('*') ? "" : @"s?(?![\p{L}])"),
        System.Text.RegularExpressions.RegexOptions.IgnoreCase | System.Text.RegularExpressions.RegexOptions.CultureInvariant));

    private static string Plain(string s) =>
        new string(s.Normalize(NormalizationForm.FormD).Where(c => System.Globalization.CharUnicodeInfo.GetUnicodeCategory(c) != System.Globalization.UnicodeCategory.NonSpacingMark).ToArray());

    /// <summary>Ambiance appelée par le lieu (sans tirage au hasard ; null : le lieu n'en appelle pas).</summary>
    public static string? AmbienceFor(string scene)
    {
        if (Has(scene, "pluie", "pluvieu*", "orage", "rain", "storm")) return "pluie";
        if (Has(scene, "jardin", "temple", "japon*", "cerisier", "garden", "cherry", "sakura", "pagode")) return "petales";
        if (Has(scene, "parc", "forêt*", "automne", "feuille*", "park", "forest", "autumn", "cimetière", "cemetery")) return "feuilles";
        if (Has(scene, "usine", "entrepôt", "chantier", "casse", "désert", "factory", "warehouse", "construction", "junkyard", "mine", "grenier", "abandonn*", "acierie", "steel"))
            return "poussiere";
        return null;
    }

    /// <summary>Événement appelé par le lieu (sans tirage au hasard ; None : le lieu n'en appelle pas).</summary>
    public static StopEvent EventFor(string scene)
    {
        if (Has(scene, "prison", "cellule", "cell", "commissariat", "police", "pénitenc*")) return StopEvent.Gate;
        if (Has(scene, "usine", "factory", "forge", "fonderie", "aciérie", "arène", "arena", "raffinerie", "chaufferie", "boiler")) return StopEvent.FlameThrowers;
        if (Has(scene, "rue", "street", "ruelle", "alley", "bar", "métro", "subway", "immeuble", "hôtel", "hotel", "club")) return StopEvent.DoorBreak;
        return StopEvent.None;
    }

    /// <summary>Ambiance qui va avec le lieu décrit (null : aucune).</summary>
    public static string? SuggestAmbience(string scene, Random rnd) => AmbienceFor(scene) ?? (rnd.NextDouble() < 0.2 ? "poussiere" : null);

    /// <summary>Flammes qui vont avec le lieu (null : aucune). Des lieux modernes et éclairés n'en ont pas.</summary>
    public static string? SuggestLights(string scene)
    {
        if (Has(scene, "égout", "sewer", "catacombe", "cave", "grotte", "château", "castle", "donjon", "dungeon", "crypte", "mine", "antique", "temple", "souterrain")) return "torche";
        if (Has(scene, "église", "church", "manoir", "mansion", "opéra", "opera", "bibliothèque", "library", "restaurant chinois", "salle de bal", "ballroom")) return "bougie";
        if (Has(scene, "docks", "dock", "le port", "du port", "harbour", "harbor", "quai", "ruelle", "alley", "casse", "junkyard", "chantier", "construction", "sous un pont", "under a bridge", "bidonville", "slum", "hangar")) return "feu";
        return null;
    }

    /// <summary>Événement qui va avec le lieu, pour une ou deux étapes du niveau.</summary>
    public static StopEvent SuggestEvent(string scene, Random rnd) => EventFor(scene) is var e && e != StopEvent.None ? e : (StopEvent)rnd.Next(1, 4);

    /// <summary>Étapes qui reçoivent un événement : une ou deux, jamais la première ni celle de l'adversaire de fin.</summary>
    public static void AssignEvents(NewMapSpec spec, IReadOnlyList<StopEvent> wanted, Random rnd)
    {
        foreach (var st in spec.Stops) st.Event = StopEvent.None;
        var candidates = Enumerable.Range(1, Math.Max(0, spec.Stops.Count - 2)).OrderBy(_ => rnd.Next()).ToList();
        for (int i = 0; i < wanted.Count && i < candidates.Count; i++)
            if (wanted[i] != StopEvent.None) spec.Stops[candidates[i]].Event = wanted[i];
    }

    /// <summary>Piège qui va avec le lieu décrit (None : aucun en particulier).</summary>
    public static TrapKind TrapFor(string? scene)
    {
        scene ??= "";
        if (Has(scene, "volcan", "volcano", "lave", "lava", "enfer", "hell", "magma", "forge", "fonderie", "aciérie", "foundry")) return TrapKind.Lava;
        if (Has(scene, "usine", "factory", "bateau", "ship", "navire", "cargo", "égout", "sewer", "chaufferie", "boiler", "raffinerie", "refinery", "entrepôt", "warehouse", "industri*", "chantier", "dock", "port", "sous-sol", "basement", "métro", "subway")) return TrapKind.Steam;
        return TrapKind.None;
    }

    /// <summary>
    /// Objets au sol et pièges choisis au hasard d'après le lieu : environ une étape sur trois a une arme ou de la vie
    /// posée par terre ; un piège assorti au lieu (vapeur dans les lieux industriels, lave dans les lieux brûlants)
    /// dans une étape sans événement, jamais la première ni celle de l'adversaire de fin.
    /// </summary>
    public static void AssignExtras(NewMapSpec spec, Random rnd)
    {
        int n = spec.Stops.Count;
        for (int i = 0; i < n; i++)
        {
            var st = spec.Stops[i];
            st.Trap = TrapKind.None;
            st.GroundItems = i < n - 1 && rnd.NextDouble() < 0.35 ? 1 + (rnd.NextDouble() < 0.25 ? 1 : 0) : 0;
            st.GroundLoot = rnd.NextDouble() < 0.7 ? CrateLoot.Weapons : CrateLoot.Mix;
        }
        var trap = TrapFor(spec.Prompt);
        if (trap == TrapKind.None && rnd.NextDouble() < 0.25) trap = rnd.NextDouble() < 0.75 ? TrapKind.Steam : TrapKind.Lava;
        if (trap == TrapKind.None) return;
        var free = Enumerable.Range(1, Math.Max(0, n - 2)).Where(i => spec.Stops[i].Event == StopEvent.None).OrderBy(_ => rnd.Next()).ToList();
        foreach (var i in free.Take(n >= 6 ? 2 : 1)) { spec.Stops[i].Trap = trap; spec.Stops[i].Traps = 1 + rnd.Next(MaxTraps); }
    }

    /// <summary>Noms utilisés avec l'IA de conception.</summary>
    public static readonly (string Name, StopEvent Value)[] EventNames =
        { ("grille", StopEvent.Gate), ("porte", StopEvent.DoorBreak), ("lance-flammes", StopEvent.FlameThrowers) };

    // ---------- Décor : ambiances et flammes ----------

    private static ProtoMessage Copy(ProtoMessage m) => ProtoMessage.Parse(m.ToBytes());

    private static string? AnimOf(ProtoMessage o) =>
        o.GetMessage(11)?.GetMessage(12)?.GetMessage(2)?.Get(1)?.String
        ?? o.GetMessage(16)?.GetMessage(5)?.GetMessage(101)?.GetMessage(1)?.Get(1)?.String;

    private static void Collect(ProtoMessage o, string anim, List<ProtoMessage> found)
    {
        if (AnimOf(o) == anim) found.Add(o);
        foreach (var c in o.GetAll(5)) if (c.AsMessage() is { } cm) Collect(cm, anim, found);
    }

    /// <summary>Objets du premier décor du jeu qui utilise cette animation (tous, avec leur place d'origine).</summary>
    public static (string Decor, List<ProtoMessage> Objects) FindInDecors(Bigfile bf, string anim)
    {
        var key = Encoding.UTF8.GetBytes(anim);
        foreach (var e in bf.OfType("DecorData").OrderBy(e => e.Name.StartsWith("decors/mes_niveaux/", StringComparison.Ordinal)).ThenBy(e => e.Name, StringComparer.Ordinal))
        {
            if (e.Payload.AsSpan().IndexOf(key) < 0) continue;
            var found = new List<ProtoMessage>();
            foreach (var top in ProtoMessage.Parse(e.Payload).GetAll(8).Select(f => f.AsMessage()).OfType<ProtoMessage>()) Collect(top, anim, found);
            if (found.Count > 0) return (e.Name, found);
        }
        throw new InvalidDataException("Animation absente des décors du jeu : " + anim);
    }

    /// <summary>Sans ses enfants (sauf la lumière d'une torche), pour être posé seul.</summary>
    private static ProtoMessage Leaf(ProtoMessage o, bool keepLights)
    {
        var c = Copy(o);
        foreach (var f in c.GetAll(5).ToList())
            if (!keepLights || f.AsMessage()?.Get(13) == null) c.Remove(f);
        return c;
    }

    private static ProtoMessage PxVec(long x, long y, long z)
    {
        var m = new ProtoMessage();
        m.Fields.Add(ProtoField.CreateVarint(1, unchecked((ulong)x)));
        m.Fields.Add(ProtoField.CreateVarint(2, unchecked((ulong)y)));
        m.Fields.Add(ProtoField.CreateVarint(3, unchecked((ulong)z)));
        return m;
    }

    private static ProtoMessage FloatVec(double x, double y, double z)
    {
        var m = new ProtoMessage();
        m.Fields.Add(ProtoField.CreateFloat(1, (float)x));
        m.Fields.Add(ProtoField.CreateFloat(2, (float)y));
        m.Fields.Add(ProtoField.CreateFloat(3, (float)z));
        return m;
    }

    private static void Replace(ProtoMessage parent, int number, ProtoMessage value)
    {
        int at = parent.Fields.FindIndex(f => f.Number == number);
        foreach (var f in parent.GetAll(number).ToList()) parent.Remove(f);
        var nf = ProtoField.CreateMessage(number, value);
        if (at < 0 || at > parent.Fields.Count) parent.Fields.Add(nf); else parent.Fields.Insert(at, nf);
    }

    private static (double X, double Y, double Z) Float3(ProtoMessage? v) =>
        (v?.Get(1)?.Float ?? 0, v?.Get(2)?.Float ?? 0, v?.Get(3)?.Float ?? 0);

    private static (long X, long Y, long Z) Int3(ProtoMessage? v) =>
        (unchecked((long)(v?.Get(1)?.Varint ?? 0)), unchecked((long)(v?.Get(2)?.Varint ?? 0)), unchecked((long)(v?.Get(3)?.Varint ?? 0)));

    /// <summary>Pose une copie de l'objet : sprite (pixels) ou émetteur de particules (unités).</summary>
    private static ProtoMessage PlaceAt(ProtoMessage proto, double xUnits, double yUnits, bool keepZ = true, string? flame = null)
    {
        var o = Leaf(proto, keepLights: true);
        if (o.GetMessage(11) is { } sp)
        {
            var (_, _, z) = Int3(sp.GetMessage(2));
            Replace(sp, 2, PxVec((long)Math.Round(xUnits * 100), (long)Math.Round(yUnits * 100), keepZ ? z : 0));
            // Échelle (11.3, deux flottants) : celle du jeu, ajustée à la taille du support dessiné.
            if (flame != null && sp.GetMessage(3) is { } old && old.Get(1)?.Wire == WireType.Fixed32)
            {
                float sx = old.Get(1)!.Float, sy = old.Get(2)?.Wire == WireType.Fixed32 ? old.Get(2)!.Float : sx;
                float k = MapSupports.FlameFactor(flame, sx);
                var sc = new ProtoMessage();
                sc.Fields.Add(ProtoField.CreateFloat(1, sx * k)); sc.Fields.Add(ProtoField.CreateFloat(2, sy * k));
                Replace(sp, 3, sc);
            }
            Replace(o, 11, sp);
            // Lumière d'une torche : posée au même endroit.
            foreach (var lf in o.GetAll(5).ToList())
                if (lf.AsMessage() is { } light && light.GetMessage(13) is { } l13)
                {
                    var (_, _, lz) = Float3(l13.GetMessage(4));
                    Replace(l13, 4, FloatVec(xUnits, yUnits, lz));
                    Replace(light, 13, l13);
                    o.Remove(lf);
                    o.Fields.Add(ProtoField.CreateMessage(5, light));
                }
        }
        else if (o.GetMessage(16) is { } em)
        {
            var (_, _, z) = Float3(em.GetMessage(1));
            Replace(em, 1, FloatVec(xUnits, yUnits, z));
            Replace(o, 16, em);
        }
        return o;
    }

    /// <summary>
    /// Objets d'ambiance et de flammes à ajouter dans l'objet « DCR » de la carte, et les éléments du jeu dont ils dépendent.
    /// </summary>
    public static (List<ProtoMessage> Objects, List<(string Name, string Type)> Deps) DecorObjects(Bigfile bf, NewMapSpec s)
    {
        var objects = new List<ProtoMessage>();
        var anims = new List<string>();
        double left = NewMapBuilder.Left, right = NewMapBuilder.Right(s), bottom = NewMapBuilder.Bottom;
        if (Ambiences.FirstOrDefault(a => a.Key == s.Ambience) is { } amb)
        {
            var (_, protos) = FindInDecors(bf, amb.Anim);
            anims.Add(amb.Anim);
            if (protos[0].Get(11) != null)
            {
                // Rideau de sprites (pluie) : le motif du jeu, répété sur toute la largeur.
                var pos = protos.Select(p => Int3(p.GetMessage(11)!.GetMessage(2))).ToList();
                long minX = pos.Min(p => p.X), maxX = pos.Max(p => p.X), tile = Math.Max(800, maxX - minX + 250);
                for (long x0 = (long)(left * 100) - 300; x0 < right * 100 + 300; x0 += tile)
                    for (int i = 0; i < protos.Count; i++)
                    {
                        var o = Leaf(protos[i], keepLights: false);
                        var sp = o.GetMessage(11)!;
                        Replace(sp, 2, PxVec(x0 + pos[i].X - minX, pos[i].Y, pos[i].Z));
                        Replace(o, 11, sp);
                        objects.Add(o);
                    }
            }
            else
            {
                // Émetteurs de particules : un tous les StepUnits, en haut de l'écran pour ce qui tombe.
                var proto = protos[0];
                var (_, py, _) = Float3(proto.GetMessage(16)!.GetMessage(1));
                double y = amb.Key == "poussiere" ? py : bottom + 12.0;
                for (double x = left + 4; x < right; x += amb.StepUnits) objects.Add(PlaceAt(proto, x, y));
            }
        }
        foreach (var light in MapSupports.Effective(s))
        {
            var kind = LightKinds.FirstOrDefault(k => k.Key == light.Kind) ?? LightKinds[0];
            var (_, protos) = FindInDecors(bf, kind.Anim);
            if (!anims.Contains(kind.Anim)) anims.Add(kind.Anim);
            objects.Add(PlaceAt(protos[0], left + light.XPx / NewMapBuilder.PxPerUnit, bottom + light.YPx / NewMapBuilder.PxPerUnit, keepZ: false,
                flame: kind.Key));
        }
        int n = 0;
        foreach (var o in objects)
        {
            foreach (var f in o.GetAll(1).ToList()) o.Remove(f);
            o.Fields.Insert(0, ProtoField.CreateBytes(1, Encoding.UTF8.GetBytes($"effet_{n++}")));
        }
        // Buses animées des lance-flammes, reprises du décor du jeu (dessin et animation d'origine) : arène des gladiateurs
        // (6 buses, 3 couloirs) et étapes « lance-flammes » des niveaux. Le piège allume sa buse par le nom du lien (11.20.2).
        var flames = NewMapBuilder.FlameNozzles(s).Select(z => (z.X, z.Y, z.FacingLeft, Model: NewMapBuilder.NozzleLink(z.FacingLeft, z.Lane), Link: NewMapBuilder.NozzleLink(z.FacingLeft, z.Lane)))
            .Concat(StopFlames(s).Select(f => (f.X, f.Y, f.FacingLeft, Model: NewMapBuilder.NozzleLink(f.FacingLeft, 1), f.Link))).ToList();
        if (flames.Count > 0)
        {
            var decor = ProtoMessage.Parse((bf.Find("DecorData", NewMapBuilder.FlameThrowerDecor)
                ?? throw new InvalidDataException("Décor des lance-flammes absent du jeu (contenu téléchargeable ?).")).Payload);
            var protos = new List<ProtoMessage>();
            void Bases(ProtoMessage o)
            {
                if (o.GetMessage(11)?.GetMessage(1)?.Get(1)?.String == NewMapBuilder.FlameThrowerBase) protos.Add(o);
                foreach (var c in o.GetAll(5)) if (c.AsMessage() is { } cm) Bases(cm);
            }
            foreach (var top in decor.GetAll(8).Select(f => f.AsMessage()).OfType<ProtoMessage>()) Bases(top);
            foreach (var z in flames)
            {
                var proto = protos.FirstOrDefault(p => p.GetMessage(11)?.GetMessage(20)?.Get(2)?.String == z.Model)
                    ?? throw new InvalidDataException("Buse de lance-flammes absente du décor du jeu : " + z.Model);
                var o = PlaceAt(proto, z.X + (z.FacingLeft ? 1 : -1) * NewMapBuilder.NozzleToFire, z.Y - 0.08);
                // Simple décor : sans le lien vers un piège (11.20), qui empêchait le lance-flammes de tirer.
                if (o.GetMessage(11) is { } sp) { foreach (var f in sp.GetAll(20).ToList()) sp.Remove(f); Replace(o, 11, sp); }
                objects.Add(o);
            }
            if (!anims.Contains(NewMapBuilder.FlameThrowerBase)) anims.Add(NewMapBuilder.FlameThrowerBase);
        }
        var deps = new List<(string, string)>();
        foreach (var a in anims)
        {
            deps.Add((a, "AnimatedSpriteData"));
            var first = NewMapBuilder.DepsOf(bf, a, "AnimatedSpriteData").FirstOrDefault(d => d.Type == "SpriteData");
            if (first.Name != null) deps.Add(first);
        }
        return (objects, deps);
    }

    // ---------- Niveau : événements d'étape ----------

    public sealed class Templates
    {
        public required ProtoMessage GateNode, Prisoner, Opening, Closing, Release;
        public required ProtoMessage DoorNode, Breaker, ActivatePlaced;
        public required ProtoMessage FlameNode;
    }

    private static IEnumerable<ProtoMessage> Groups(ProtoMessage level) =>
        level.GetAll(101).Select(f => f.AsMessage()?.GetMessage(13)).OfType<ProtoMessage>();
    private static IEnumerable<ProtoMessage> Nodes(ProtoMessage group) => group.GetAll(6).Select(f => f.AsMessage()).OfType<ProtoMessage>();
    private static IEnumerable<ProtoMessage> Functions(ProtoMessage node) =>
        node.GetMessage(9) is { } t ? t.GetAll(1).Select(k => k.AsMessage()?.GetMessage(2)).OfType<ProtoMessage>() : Enumerable.Empty<ProtoMessage>();

    private static ProtoMessage Level(Bigfile bf, string path) =>
        ProtoMessage.Parse((bf.Find("LevelData", path) ?? throw new InvalidDataException("Niveau modèle introuvable : " + path)).Payload);

    private static string? RefOf(ProtoMessage node, int kind) => node.GetMessage(kind)?.GetMessage(1)?.Get(1)?.String;

    public static Templates LoadTemplates(Bigfile bf)
    {
        var gate = Level(bf, GateLevel);
        var gateGroup = Groups(gate).First(g => Nodes(g).Any(n => RefOf(n, 16) == GateHazard));
        var gateFns = Nodes(gateGroup).SelectMany(Functions).ToList();
        var door = Level(bf, DoorLevel);
        var doorNodes = Groups(door).SelectMany(Nodes).ToList();
        var breaker = doorNodes.First(n => n.GetMessage(4)?.GetMessage(7)?.GetMessage(2)?.GetMessage(18)?.Get(1)?.String == "DoorBreak");
        var activate = doorNodes.Where(n => n.GetMessage(8) is not null)
            .Select(n => n.GetMessage(8)!.GetMessage(3)?.GetMessage(3)?.GetMessage(1)).OfType<ProtoMessage>()
            .First(f => f.GetMessage(4)?.GetMessage(1)?.Get(1)?.String is not null);
        return new Templates
        {
            GateNode = Nodes(gateGroup).First(n => RefOf(n, 16) == GateHazard),
            // Prisonnier de la cellule du niveau 2-1 : il attend, puis sort quand on le libère.
            Prisoner = Nodes(gateGroup).Where(n => n.Get(4) != null).Last(),
            Opening = gateFns.First(f => f.GetMessage(58)?.Get(2)?.String == "Opening"),
            Closing = gateFns.First(f => f.GetMessage(58)?.Get(2)?.String == "Closing"),
            Release = gateFns.First(f => f.GetMessage(2) is { } c && c.GetMessage(6)?.Get(1)?.String == "0"),
            DoorNode = Groups(Level(bf, DoorObjectLevel)).SelectMany(Nodes).First(n => RefOf(n, 11) == Door),
            Breaker = breaker,
            ActivatePlaced = activate,
            FlameNode = Groups(Level(bf, FlameLevel)).SelectMany(Nodes).First(n => RefOf(n, 16) == FlameThrower),
        };
    }

    private static ProtoMessage Fix(double v) { var m = new ProtoMessage(); m.SetVarint(1, unchecked((ulong)(long)Math.Round(v * 65536))); return m; }
    private static ProtoMessage Vec(double x, double y) { var m = new ProtoMessage(); m.Insert(ProtoField.CreateMessage(1, Fix(x))); m.Insert(ProtoField.CreateMessage(2, Fix(y))); return m; }
    private static ProtoMessage RefMsg(string s) { var m = new ProtoMessage(); m.Insert(ProtoField.CreateBytes(1, Encoding.UTF8.GetBytes(s))); return m; }

    private static ProtoMessage Node(ProtoMessage tpl, long id, double x, double y)
    {
        var n = Copy(tpl);
        foreach (var f in n.GetAll(1).ToList()) n.Remove(f);
        n.Insert(ProtoField.CreateVarint(1, unchecked((ulong)id)));
        foreach (var f in n.GetAll(2).ToList()) n.Remove(f);
        n.Insert(ProtoField.CreateMessage(2, Vec(x, y)));
        return n;
    }

    private static ProtoMessage PlacedCharacter(ProtoMessage tpl, string character, long id, double x, double y)
    {
        var n = Node(tpl, id, x, y);
        var c = n.GetMessage(4)!;
        Replace(c, 1, RefMsg(character));
        Replace(n, 4, c);
        return n;
    }

    /// <summary>Position de la grille de cellule dans la zone de combat (unités), partagée avec la cellule peinte.</summary>
    public static double GateX(double arenaX) => arenaX + NewMapBuilder.ArenaWidth / 2;

    /// <summary>Écart entre le bord haut du sol et le pied de la grille (unités).</summary>
    public const double GateBackOffset = 0.4;

    /// <summary>Pied des grilles de cellule dans l'image de la carte (pixels depuis la gauche), une par étape concernée.</summary>
    public static List<int> GatesPx(NewMapSpec s) => s.Stops.Where(st => st.Event == StopEvent.Gate)
        .Select(st => (int)Math.Round((GateX(NewMapBuilder.StopX(s, st)) - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit)).ToList();

    /// <summary>Position de la porte défoncée dans la zone de combat (unités), partagée avec l'entrée peinte.</summary>
    public static double DoorX(double arenaX) => arenaX + NewMapBuilder.ArenaWidth * 0.62;

    /// <summary>Écart entre le bord haut du sol et le pied de la porte (unités).</summary>
    public const double DoorBackOffset = 0.2;

    /// <summary>Pied des portes défoncées dans l'image de la carte (pixels depuis la gauche), une par étape concernée.</summary>
    public static List<int> DoorwaysPx(NewMapSpec s) => s.Stops.Where(st => st.Event == StopEvent.DoorBreak)
        .Select(st => (int)Math.Round((DoorX(NewMapBuilder.StopX(s, st)) - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit)).ToList();

    /// <summary>Nombre d'ennemis de l'étape qui sortent de la grille (la moitié, au moins 1, au plus 4).</summary>
    public static int GateCount(MapStop stop) => stop.Event == StopEvent.Gate ? Math.Clamp(stop.Total / 2, 1, 4) : 0;

    /// <summary>
    /// Nœuds ajoutés à l'étape et images clés ajoutées à sa vague (instant en unités de 1/6 s).
    /// <paramref name="gateEnemies"/> : ennemis retirés de la vague, qui sortent de la grille.
    /// </summary>
    public static (List<ProtoMessage> Nodes, List<(int T, ProtoMessage Fn)> Keys) StopEventNodes(
        Templates t, MapStop stop, double arenaX, double floorLow, double floorHigh, IReadOnlyList<string> gateEnemies)
    {
        var nodes = new List<ProtoMessage>();
        var keys = new List<(int, ProtoMessage)>();
        double back = floorHigh - 0.4, mid = (floorLow + floorHigh) / 2;
        switch (stop.Event)
        {
            case StopEvent.Gate:
            {
                // Comme la cellule du niveau 2-1 : la grille (id 0), les prisonniers derrière (id 0), puis ouverture,
                // libération et fermeture.
                // La cellule (mur, encadrement, intérieur sombre) est peinte dans la carte derrière la grille (MapSupports.Paint).
                double gx = GateX(arenaX);
                nodes.Add(Node(t.GateNode, 0, gx, floorHigh - GateBackOffset));
                for (int i = 0; i < gateEnemies.Count; i++)
                    nodes.Add(PlacedCharacter(t.Prisoner, gateEnemies[i], 0, gx - 1.2 + i * 0.8, back + 0.4));
                keys.Add((6, Copy(t.Opening)));
                keys.Add((7, Copy(t.Release)));
                keys.Add((18, Copy(t.Closing)));
                break;
            }
            case StopEvent.DoorBreak:
            {
                // Comme le début du niveau 1-1 : la porte, et un Donovan derrière qui la défonce dès l'arrivée.
                // L'entrée (mur et ouverture sombre) est peinte dans la carte au même endroit (MapSupports.Paint).
                double dx = DoorX(arenaX);
                nodes.Add(Node(t.DoorNode, 40, dx, floorHigh - DoorBackOffset));
                nodes.Add(Node(t.Breaker, 41, dx + 2.0, back - 0.2));
                var act = Copy(t.ActivatePlaced);
                var a4 = act.GetMessage(4)!;
                Replace(a4, 1, RefMsg("41"));
                Replace(act, 4, a4);
                keys.Add((3, act));
                break;
            }
            case StopEvent.FlameThrowers:
            {
                // Lance-flammes de l'arène 3 du mode Survie, reliés par leur nom à une buse animée du jeu posée dans le décor
                // (DecorObjects) : sans elle, le feu sortait de nulle part (vu en jeu, 0.2.5).
                ProtoMessage Flame(double x, bool facingLeft, int phase)
                {
                    var n = Node(t.FlameNode, 0, x, mid);
                    var h = n.GetMessage(16)!;
                    // Sans lien (16.7) : relié à une buse, le piège ne tirait plus (vu en jeu). La buse du jeu est posée
                    // au même endroit comme simple décor (DecorObjects).
                    foreach (var f in h.GetAll(7).ToList()) h.Remove(f);
                    h.SetVarint(6, facingLeft ? 1UL : 0UL);
                    h.SetVarint(4, (ulong)phase);
                    Replace(n, 16, h);
                    return n;
                }
                // Départ du feu à NozzleInset du bord : la buse (NozzleToFire plus au bord) reste dans l'écran.
                nodes.Add(Flame(arenaX + NewMapBuilder.NozzleInset, false, 120));
                nodes.Add(Flame(arenaX + NewMapBuilder.ArenaWidth - NewMapBuilder.NozzleInset, true, 460));
                break;
            }
        }
        return (nodes, keys);
    }

    /// <summary>Nom du lien entre un lance-flammes d'étape et sa buse (unique par étape : d'après la place de l'étape).</summary>
    public static string StopFlameLink(double arenaX, bool facingLeft) =>
        $"flame_thrower_{(facingLeft ? "right" : "left")}_mid_e{(long)Math.Round(arenaX * 10)}";

    /// <summary>Lance-flammes des étapes d'un niveau : point d'où part le feu, sens, et nom du lien vers la buse.</summary>
    public static List<(double X, double Y, bool FacingLeft, string Link)> StopFlames(NewMapSpec s)
    {
        var list = new List<(double, double, bool, string)>();
        double mid = NewMapBuilder.Bottom + (s.FloorBottomPx + s.FloorTopPx) / 2.0 / NewMapBuilder.PxPerUnit;
        foreach (var st in s.Stops.Where(st => st.Event == StopEvent.FlameThrowers))
        {
            double ax = NewMapBuilder.StopX(s, st);
            list.Add((ax + NewMapBuilder.NozzleInset, mid, false, StopFlameLink(ax, false)));
            list.Add((ax + NewMapBuilder.ArenaWidth - NewMapBuilder.NozzleInset, mid, true, StopFlameLink(ax, true)));
        }
        return list;
    }

    /// <summary>Éléments du jeu utilisés par les événements des étapes (pour le cache des dépendances du niveau).</summary>
    public static IEnumerable<(string Name, string Type)> EventDeps(NewMapSpec s)
    {
        foreach (var e in s.Stops.Select(st => st.Event).Distinct())
            switch (e)
            {
                case StopEvent.Gate: yield return (GateHazard, "HazardData"); break;
                case StopEvent.DoorBreak: yield return (Door, "DestroyableObjectData"); yield return (DoorBreaker, "CharacterData"); break;
                case StopEvent.FlameThrowers: yield return (FlameThrower, "HazardData"); break;
            }
    }
}
