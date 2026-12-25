using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sor4.Core.Levels;

/// <summary>
/// Ce que l'analyse d'une carte importée propose : le lieu montré, puis l'ambiance, les flammes et les événements
/// seulement si l'image s'y prête. <see cref="ByAi"/> : vrai si l'IA a regardé l'image, faux si seul le nom du fichier a servi.
/// </summary>
public sealed record MapAnalysis(string Scene, string? Ambience, string? Lights, IReadOnlyList<StopEvent> Events, bool ByAi, string Why = "")
{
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
        "\"porte\" s'il y a des portes en façade ou un mur avec une porte, \"lance-flammes\" pour une usine, une forge, une chaufferie ; sinon []), " +
        "\"why\" (une phrase courte en français qui justifie ces choix). " +
        "Format : {\"scene\": \"...\", \"ambience\": \"aucune\", \"flames\": \"torche\", \"events\": [\"porte\"], \"why\": \"...\"}");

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
            var events = new List<StopEvent>();
            if (r.TryGetProperty("events", out var ev) && ev.ValueKind == JsonValueKind.Array)
                events = ev.EnumerateArray().Where(x => x.ValueKind == JsonValueKind.String)
                    .Select(x => MapEffects.EventNames.FirstOrDefault(n => n.Name == x.GetString()!.Trim().ToLowerInvariant()).Value)
                    .Where(v => v != StopEvent.None).Distinct().Take(Math.Clamp(stops - 2, 0, 2)).ToList();
            string why = Str("why");
            return new MapAnalysis(scene.Length > 0 ? scene : fallbackScene,
                MapEffects.Ambiences.FirstOrDefault(x => x.Key == amb)?.Key,
                MapEffects.LightKinds.FirstOrDefault(x => x.Key == fl)?.Key,
                events, true, why.Length > 200 ? why[..200] : why);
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
    }
}
