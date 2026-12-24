namespace Sor4.Core.Levels;

/// <summary>Ordre des niveaux dans la liste (glisser-déposer) : le N° affiché suit cet ordre.</summary>
public static class LevelOrder
{
    /// <summary>Déplace l'élément <paramref name="from"/> à la place <paramref name="to"/> ; false si rien ne change.</summary>
    public static bool Move<T>(IList<T> list, int from, int to)
    {
        if (from < 0 || from >= list.Count) return false;
        to = Math.Clamp(to, 0, list.Count - 1);
        if (from == to) return false;
        var item = list[from];
        list.RemoveAt(from);
        list.Insert(to, item);
        return true;
    }

    /// <summary>
    /// N° de chapitre (à partir de 1) de chaque niveau dans une histoire, tel que le jeu l'affiche ;
    /// un niveau absent de l'histoire n'a pas d'entrée. S'il y paraît plusieurs fois, c'est le premier chapitre.
    /// </summary>
    public static Dictionary<string, int> ChapterNumbers(IEnumerable<CustomLevel> levels, IReadOnlyList<IReadOnlyList<string>> chapters)
    {
        var byPath = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
        foreach (var lv in levels)
            foreach (var p in lv.StagePaths()) byPath.TryAdd(p, lv.Id);
        var result = new Dictionary<string, int>();
        for (int c = 0; c < chapters.Count; c++)
            foreach (var p in chapters[c])
                if (byPath.TryGetValue(p, out var id)) result.TryAdd(id, c + 1);
        return result;
    }
}
