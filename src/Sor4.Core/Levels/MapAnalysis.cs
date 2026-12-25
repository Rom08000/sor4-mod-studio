using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sor4.Core.Levels;

/// <summary>
/// Ce que l'analyse d'une carte importée propose : le lieu montré, puis l'ambiance, les flammes et les événements
/// seulement si l'image s'y prête. <see cref="ByAi"/> : vrai si l'IA a regardé l'image, faux si seul le nom du fichier a servi.
/// </summary>
public sealed record MapAnalysis(string Scene, string? Ambience, string? Lights, IReadOnlyList<StopEvent> Events, bool ByAi, string Why = "")
{
    /// <summary>Endroit de chaque événement le long de l'image (0 = gauche, 1 = droite), si l'IA l'a vu ; null sinon.</summary>
    public IReadOnlyList<double?> Spots { get; init; } = Array.Empty<double?>();

    /// <summary>Résumé lisible (« 🌧️ Pluie · 🔥 Torche · 🚪 grille »), ou « rien à ajouter ».</summary>
    public string Summary()
    {
        var parts = new List<string>();
        if (Ambience != null) parts.Add(MapEffects.Ambiences.First(a => a.Key == Ambience).Label);
        if (Lights != null) parts.Add(MapEffects.LightKinds.First(k => k.Key == Lights).Label);
        parts.AddRange(Events.Select(e => MapEffects.EventNames.First(n => n.Value == e).Name));
        return parts.Count == 0 ? "rien à ajouter" : string.Join(" · ", parts);
    }
}

/// <summary>
/// Analyse des cartes importées : par l'IA de conception si elle voit les images, sinon d'après le nom du fichier
/// (« 11_egouts.png » ➜ égouts ➜ torches). Ne propose que des animations et objets qui existent dans le jeu.
/// </summary>
public static class MapAnalyzer
{
    /// <summary>Lieu tiré du nom de fichier : numéro de tête retiré, « _ » et « - » remplacés par des espaces.</summary>
    public static string SceneFromFileName(string file)
    {
        string s = Path.GetFileNameWithoutExtension(file);
        s = Regex.Replace(s, @"^[\d\s._-]+", "");
        s = Regex.Replace(s, @"[_\-.]+", " ").Trim();
        return s;
    }

    /// <summary>Analyse sans IA : mots du lieu (nom du fichier ou description), comme pour les histoires générées.</summary>
    public static MapAnalysis FromScene(string scene, int stops)
    {
        // Sans IA, rien au hasard : seulement ce que le lieu appelle (égouts ➜ torches, prison ➜ grille…).
        var events = new List<StopEvent>();
        if (stops >= 3 && MapEffects.EventFor(scene) is var e && e != StopEvent.None) events.Add(e);
        return new MapAnalysis(scene, MapEffects.AmbienceFor(scene), MapEffects.SuggestLights(scene), events, false);
    }

    /// <summary>Consigne donnée à l'IA qui regarde l'image.</summary>
    public static (string System, string Prompt) VisionPrompt(string fileName) => (
        "Tu analyses une image de décor pour un niveau de beat'em up (Streets of Rage 4). Réponds par un seul objet JSON, sans commentaire.",
        $"Voici l'image de fond d'un niveau (fichier « {Path.GetFileName(fileName)} »), en largeur, que le joueur parcourt de gauche à droite. " +
        "Donne : \"scene\" (une phrase en français qui décrit le lieu), " +
        "\"ambience\" (animation sur toute la carte, SEULEMENT si l'image s'y prête : \"pluie\" si on voit de la pluie ou un temps d'orage, \"feuilles\" pour un parc ou une forêt en automne, " +
        "\"petales\" pour un jardin japonais ou des cerisiers, \"poussiere\" pour une usine, un entrepôt, un chantier ou un lieu abandonné ; sinon \"aucune\"), " +
        "\"flames\" (flammes à poser sur des supports dessinés par le logiciel, SEULEMENT si un tel objet serait naturel dans ce lieu : \"torche\" (applique murale) pour un égout, une cave, un temple, un château, " +
        "\"bougie\" (chandelier) pour une église, un manoir, un restaurant chic, \"feu\" (brasero en tonneau) pour un port, une ruelle mal famée, un chantier, un dessous de pont ; " +
        "\"aucune\" pour un lieu moderne et éclairé à l'électricité, une plage, un magasin…), " +
        "\"events\" (0 à 2 événements de combat SEULEMENT si le décor s'y prête : \"grille\" s'il y a des cellules ou des barreaux (prison, commissariat), " +
        "\"porte\" s'il y a des portes en façade ou un mur avec une porte, \"lance-flammes\" pour une usine, une forge, une chaufferie ; sinon []). " +
        "Chaque événement est un objet {\"kind\": \"porte\", \"x\": 0.4} où x est l'endroit de l'image où on voit la porte, les barreaux ou la machine, de 0 (bord gauche) à 1 (bord droit), " +
        "\"why\" (une phrase courte en français qui justifie ces choix). " +
        "Format : {\"scene\": \"...\", \"ambience\": \"aucune\", \"flames\": \"torche\", \"events\": [{\"kind\": \"porte\", \"x\": 0.45}], \"why\": \"...\"}");

    /// <summary>Lit la réponse de l'IA. Ce qui n'existe pas dans le jeu est écarté ; une réponse illisible renvoie null.</summary>
    public static MapAnalysis? Parse(string json, string fallbackScene, int stops)
    {
        try
        {
            int a = json.IndexOf('{'), b = json.LastIndexOf('}');
            if (a < 0 || b <= a) return null;
            using var doc = JsonDocument.Parse(json[a..(b + 1)]);
            var r = doc.RootElement;
            string Str(string k) => r.TryGetProperty(k, out var v) && v.ValueKind == JsonValueKind.String ? (v.GetString() ?? "").Trim() : "";
            string scene = Str("scene");
            if (scene.Length > 300) scene = scene[..300];
            string amb = Str("ambience").ToLowerInvariant(), fl = Str("flames").ToLowerInvariant();
            // Événements : « "porte" » ou « {"kind": "porte", "x": 0.4} » (endroit vu sur l'image).
            var found = new List<(StopEvent Ev, double? X)>();
            if (r.TryGetProperty("events", out var ev) && ev.ValueKind == JsonValueKind.Array)
                foreach (var x in ev.EnumerateArray())
                {
                    string? kind = x.ValueKind == JsonValueKind.String ? x.GetString()
                        : x.ValueKind == JsonValueKind.Object && x.TryGetProperty("kind", out var k) && k.ValueKind == JsonValueKind.String ? k.GetString() : null;
                    double? at = x.ValueKind == JsonValueKind.Object && x.TryGetProperty("x", out var px) && px.ValueKind == JsonValueKind.Number && px.GetDouble() is var d && d is >= 0 and <= 1 ? d : null;
                    var val = MapEffects.EventNames.FirstOrDefault(n => n.Name == (kind ?? "").Trim().ToLowerInvariant()).Value;
                    if (val != StopEvent.None && found.All(f => f.Ev != val)) found.Add((val, at));
                }
            found = found.Take(Math.Clamp(stops - 2, 0, 2)).ToList();
            var events = found.Select(f => f.Ev).ToList();
            string why = Str("why");
            return new MapAnalysis(scene.Length > 0 ? scene : fallbackScene,
                MapEffects.Ambiences.FirstOrDefault(x => x.Key == amb)?.Key,
                MapEffects.LightKinds.FirstOrDefault(x => x.Key == fl)?.Key,
                events, true, why.Length > 200 ? why[..200] : why) { Spots = found.Select(f => f.X).ToList() };
        }
        catch (JsonException) { return null; }
    }

    /// <summary>Applique l'analyse à la carte : lieu, ambiance, flammes automatiques (supports dessinés) et événements.</summary>
    public static void Apply(NewMapSpec spec, MapAnalysis a, Random rnd)
    {
        if (a.Scene.Length > 0) spec.Prompt = a.Scene;
        spec.Ambience = a.Ambience;
        spec.AutoLights = spec.Lights.Any(l => !l.Support) ? null : a.Lights;
        MapEffects.AssignEvents(spec, a.Events, rnd);
        MapEffects.AssignExtras(spec, rnd);   // objets au sol et pièges (0.2.3)
        PlaceAtSpots(spec, a, rnd);
    }

    /// <summary>
    /// Événements vus à un endroit précis de l'image : mis sur l'étape du milieu la plus proche (jamais la première ni la dernière),
    /// les autres gardent l'étape tirée au hasard.
    /// </summary>
    private static void PlaceAtSpots(NewMapSpec spec, MapAnalysis a, Random rnd)
    {
        if (a.Spots.All(s => s == null) || spec.Stops.Count < 3) return;
        var middle = Enumerable.Range(1, spec.Stops.Count - 2).ToList();
        var placed = new Dictionary<int, StopEvent>();
        var loose = new List<StopEvent>();
        for (int i = 0; i < a.Events.Count; i++)
        {
            double? x = i < a.Spots.Count ? a.Spots[i] : null;
            var free = middle.Where(m => !placed.ContainsKey(m)).ToList();
            if (x is { } at && free.Count > 0) placed[free.OrderBy(m => Math.Abs(spec.Stops[m].Position - at)).First()] = a.Events[i];
            else loose.Add(a.Events[i]);
        }
        foreach (var st in spec.Stops) st.Event = StopEvent.None;
        foreach (var (m, e) in placed) spec.Stops[m].Event = e;
        foreach (var e in loose) if (middle.Where(m => !placed.ContainsKey(m)).OrderBy(_ => rnd.Next()).FirstOrDefault(-1) is var m && m >= 0) { placed[m] = e; spec.Stops[m].Event = e; }
    }
}
