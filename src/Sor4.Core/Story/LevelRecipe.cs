using Sor4.Core.Levels;

namespace Sor4.Core.Story;

/// <summary>
/// Tous les choix de l'assistant de création pour un niveau complet : longueur, difficulté, ennemis rétro,
/// adversaire de fin, objets cassables, ambiance, flammes et événements. « auto » laisse le logiciel choisir
/// d'après la difficulté ou le lieu ; une chaîne vide veut dire « aucun ».
/// </summary>
public sealed class LevelRecipe
{
    public const string Auto = "auto";

    public int Stops { get; set; } = 5;
    /// <summary>0 facile, 1 normal, 2 difficile, 3 mania.</summary>
    public int Difficulty { get; set; } = 1;
    public bool Retro { get; set; }
    /// <summary>« auto », « » (aucun : portail de sortie) ou chemin d'un adversaire de <see cref="StoryGenerator.FinalOpponents"/>.</summary>
    public string Final { get; set; } = Auto;
    /// <summary>Contenu des objets cassables, null = varié selon l'étape.</summary>
    public CrateLoot? Loot { get; set; }
    /// <summary>« auto », « » ou clé de <see cref="MapEffects.Ambiences"/>.</summary>
    public string Ambience { get; set; } = Auto;
    /// <summary>« auto », « » ou clé de <see cref="MapEffects.LightKinds"/> (flammes automatiques avec supports dessinés).</summary>
    public string Lights { get; set; } = Auto;
    /// <summary>null = au hasard d'après le lieu et la difficulté ; liste vide = aucun ; sinon ces événements (2 au plus).</summary>
    public List<StopEvent>? Events { get; set; }

    /// <summary>Place d'une étape (0 à 1) corrigée par la difficulté : plus dur, on commence plus haut.</summary>
    public static double Strength(double place, int difficulty) => Math.Clamp(difficulty switch
    {
        0 => place * 0.6,
        2 => 0.25 + place * 0.75,
        3 => 0.45 + place * 0.55,
        _ => place,
    }, 0, 1);

    /// <summary>Étapes et ennemis (la carte n'a pas besoin d'être connue).</summary>
    public void ApplyEnemies(NewMapSpec spec, IReadOnlyList<EnemyKind> kinds, Random rnd)
    {
        int n = Math.Clamp(Stops, 1, NewMapBuilder.MaxStops);
        while (spec.Stops.Count > n) spec.Stops.RemoveAt(spec.Stops.Count - 1);
        while (spec.Stops.Count < n) spec.Stops.Add(new MapStop());
        int diff = Math.Clamp(Difficulty, 0, 3);
        var retro = kinds.Where(k => k.Group != "SOR4" && !LevelBuilder.IsBoss(k.Path)).Select(k => k.Path).ToList();
        for (int i = 0; i < n; i++)
        {
            var stop = spec.Stops[i];
            stop.Enemies.Clear();
            double place = n == 1 ? 1 : i / (double)(n - 1);
            StoryGenerator.RandomizeStop(stop, Strength(place, diff), kinds, rnd);
            if (diff == 3) foreach (var e in stop.Enemies) e.Count = Math.Min(30, (int)Math.Ceiling(e.Count * 1.3));
            if (Retro && retro.Count > 0 && place >= 0.5)
                stop.Enemies.Add(new StopEnemy { Character = retro[rnd.Next(retro.Count)], Count = 1 + rnd.Next(2) + (diff >= 2 ? 1 : 0) });
            if (Loot is CrateLoot l)
            {
                stop.Loot = l;
                if (l == CrateLoot.Specific && stop.LootItem == null) stop.LootItem = NewMapBuilder.LootItems[rnd.Next(NewMapBuilder.LootItems.Length)].Path;
                if (l != CrateLoot.Nothing && stop.Crates == 0) stop.Crates = 1 + rnd.Next(2);
            }
        }
        spec.FinalBoss = null;
        if (Final.Length == 0) return;
        var available = kinds.Select(k => k.Path).ToHashSet();
        string? final = Final == Auto ? StoryGenerator.PickFinal(0.25 + diff * 0.2, diff, null, new HashSet<string>(), rnd) : Final;
        if (final == null || !StoryGenerator.FinalOpponents.Any(f => f.Path == final)) return;
        if (!available.Contains(final))
        {
            if (Final != Auto) return;
            var finals = StoryGenerator.FinalOpponents.Where(f => available.Contains(f.Path)).ToList();
            if (finals.Count == 0) return;
            final = finals[rnd.Next(finals.Count)].Path;
        }
        spec.Stops[^1].Enemies.Add(new StopEnemy { Character = final, Count = 1 });
        spec.FinalBoss = final;
    }

    /// <summary>Ambiance, flammes et événements, une fois la carte choisie (son lieu et ses flammes déjà dessinées).</summary>
    public void ApplyEffects(NewMapSpec spec, string scene, Random rnd)
    {
        spec.Ambience = Ambience == Auto ? MapEffects.SuggestAmbience(scene, rnd)
            : MapEffects.Ambiences.Any(a => a.Key == Ambience) ? Ambience : null;
        if (Lights.Length == 0) { spec.Lights.Clear(); spec.AutoLights = null; }
        else if (spec.Lights.Count > 0) spec.AutoLights = null;   // décor aux flammes déjà dessinées : elles suffisent
        else spec.AutoLights = Lights == Auto ? MapEffects.SuggestLights(scene)
            : MapEffects.LightKinds.Any(k => k.Key == Lights) ? Lights : null;
        List<StopEvent> wanted;
        if (Events == null)
        {
            var idea = new LevelIdea { Scene = scene };
            StoryGenerator.FillEffects(idea, rnd, Math.Clamp(Difficulty, 0, 3) / 3.0, ambience: false, lights: false);
            wanted = idea.Events;
        }
        else wanted = Events.Where(e => e != StopEvent.None).Distinct().Take(2).ToList();
        MapEffects.AssignEvents(spec, wanted, rnd);
        MapEffects.AssignExtras(spec, rnd);   // objets au sol et pièges (0.2.3)
    }
}
