using System.Globalization;
using System.Text;
using Sor4.Core.Levels;

namespace Sor4.Core.Story;

/// <summary>Une carte déjà créée (niveau enregistré ou décor prêt à l'emploi) qu'une histoire peut reprendre.</summary>
public sealed record MapChoice(string Key, string Label, string Scene, int Width, int FloorBottomPx = 30, int FloorTopPx = 420)
{
    /// <summary>Flammes déjà dessinées dans l'image (décors prêts à l'emploi).</summary>
    public IReadOnlyList<MapLight> Lights { get; init; } = Array.Empty<MapLight>();
}

/// <summary>Reprendre des cartes existantes : choix de la carte de chaque niveau et ajustement des étapes à sa largeur.</summary>
public static class ExistingMaps
{
    private static readonly HashSet<string> Ignored = new(StringComparer.Ordinal)
    {
        "une", "des", "les", "dans", "avec", "sur", "sous", "pour", "par", "aux", "the", "and", "with", "of", "a", "an", "in", "at",
        "nuit", "night", "jour", "lumiere", "light", "decor", "ville", "city",
    };

    /// <summary>Mots significatifs (minuscules, sans accents, 3 lettres et plus).</summary>
    public static HashSet<string> Words(string text)
    {
        var d = (text ?? "").ToLowerInvariant().Normalize(NormalizationForm.FormD);
        var sb = new StringBuilder();
        foreach (var ch in d)
            if (CharUnicodeInfo.GetUnicodeCategory(ch) != UnicodeCategory.NonSpacingMark) sb.Append(char.IsLetter(ch) ? ch : ' ');
        return sb.ToString().Split(' ', StringSplitOptions.RemoveEmptyEntries)
            .Where(w => w.Length >= 3 && !Ignored.Contains(w))
            .Select(w => w.Length > 4 && w.EndsWith('s') ? w[..^1] : w).ToHashSet();
    }

    /// <summary>
    /// Une carte par niveau, toutes différentes tant qu'il y en a assez : la plus proche du décor imaginé
    /// (mots en commun), sinon au hasard parmi les restantes.
    /// </summary>
    public static List<MapChoice> Assign(IReadOnlyList<string> scenes, IReadOnlyList<MapChoice> pool, Random rnd)
    {
        if (pool.Count == 0) throw new InvalidOperationException("Aucune carte déjà créée.");
        var left = pool.OrderBy(_ => rnd.Next()).ToList();
        var result = new List<MapChoice>();
        foreach (var scene in scenes)
        {
            if (left.Count == 0) left = pool.OrderBy(_ => rnd.Next()).ToList();
            var w = Words(scene);
            var best = left.OrderByDescending(m => Words(m.Label + " " + m.Scene).Intersect(w).Count()).First();
            result.Add(best);
            left.Remove(best);
        }
        return result;
    }

    /// <summary>Le plus grand nombre d'étapes que tient une carte de cette largeur.</summary>
    public static int MaxStops(int widthPx)
    {
        int n = 1;
        while (n < NewMapBuilder.MaxStops && NewMapBuilder.WidthFor(n + 1) <= widthPx) n++;
        return n;
    }

    /// <summary>
    /// Pose le niveau sur une carte existante : largeur et sol de la carte ; si elle est trop courte, des étapes
    /// du milieu sont retirées (la première et la dernière, avec son adversaire de fin, restent).
    /// </summary>
    public static void FitTo(NewMapSpec spec, MapChoice map)
    {
        spec.Source = NewMapSpec.SourceImage;
        spec.Prompt = map.Scene;
        spec.WidthPx = map.Width; spec.HeightPx = MapImage.StandardHeight;
        spec.FloorBottomPx = map.FloorBottomPx; spec.FloorTopPx = map.FloorTopPx;
        // Décor aux flammes déjà dessinées : on anime celles-là au lieu d'ajouter des supports.
        if (map.Lights.Count > 0) { spec.Lights = map.Lights.Select(l => l.Clone()).ToList(); spec.AutoLights = null; }
        int max = MaxStops(map.Width);
        while (spec.Stops.Count > max && spec.Stops.Count > 2) spec.Stops.RemoveAt(spec.Stops.Count / 2);
        NewMapBuilder.Spread(spec);
    }
}
