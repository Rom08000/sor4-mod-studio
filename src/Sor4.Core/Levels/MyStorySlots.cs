namespace Sor4.Core.Levels;

/// <summary>
/// Colonne « Histoire perso » de la page Niveaux : 12 emplacements, un niveau par chapitre, dans l'ordre.
/// Les emplacements libres sont joués avec le chapitre d'origine du jeu de même rang (voir
/// <see cref="Story.StoryCampaign.PadWithOrigin"/>). La liste ne garde que les niveaux remplis, sans doublon, dans l'ordre.
/// </summary>
public static class MyStorySlots
{
    public static int Count => Story.StoryCampaign.MyLevelsSlots;

    /// <summary>
    /// Emplacements actuels : ceux choisis (niveaux encore existants, sans doublon, 12 au plus) ;
    /// la première fois (<paramref name="ids"/> null), les 12 premiers niveaux de la liste.
    /// </summary>
    public static List<string> Normalize(IReadOnlyList<string>? ids, IReadOnlyList<CustomLevel> levels)
    {
        var known = levels.Where(l => !l.IsArena).Select(l => l.Id).ToHashSet();   // les arènes de Survie ne sont pas des chapitres
        var src = ids ?? levels.Where(l => !l.IsArena).Select(l => l.Id).ToList();
        return src.Where(known.Contains).Distinct().Take(Count).ToList();
    }

    /// <summary>
    /// Pose <paramref name="id"/> à l'emplacement <paramref name="slot"/> (0 à 11).
    /// Venant d'un autre emplacement : les deux échangent leur place. Venant de la liste : il prend la place
    /// (l'ancien occupant revient dans la liste) ; un emplacement libre au-delà des remplis le met en dernier.
    /// Renvoie false si rien ne change ; le nombre d'emplacements remplis ne dépasse jamais 12.
    /// </summary>
    public static bool Place(List<string> slots, string id, int slot)
    {
        slot = Math.Clamp(slot, 0, Count - 1);
        int from = slots.IndexOf(id);
        if (slot >= slots.Count)
        {
            if (from >= 0) { if (from == slots.Count - 1) return false; slots.RemoveAt(from); slots.Add(id); return true; }
            if (slots.Count >= Count) return false;
            slots.Add(id);
            return true;
        }
        if (from == slot) return false;
        if (from >= 0) (slots[from], slots[slot]) = (slots[slot], slots[from]);
        else slots[slot] = id;
        return true;
    }

    /// <summary>
    /// Pose plusieurs niveaux d'un coup à partir de l'emplacement <paramref name="slot"/>, dans l'ordre donné : chacun prend
    /// la place suivante, comme <see cref="Place"/>. S'arrête au 12e chapitre ; renvoie le nombre de niveaux posés.
    /// </summary>
    public static int PlaceMany(List<string> slots, IReadOnlyList<string> ids, int slot)
    {
        int placed = 0;
        int s = Math.Clamp(slot, 0, Count - 1);
        foreach (var id in ids.Distinct())
        {
            if (s >= Count) break;
            if (s > slots.Count) s = slots.Count;   // pas de trou : un emplacement libre met le niveau en dernier
            if (slots.IndexOf(id) == s || Place(slots, id, s)) placed++;
            s = slots.IndexOf(id) + 1;
        }
        return placed;
    }

    /// <summary>Retire un niveau de la colonne (les suivants remontent d'un chapitre).</summary>
    public static bool Remove(List<string> slots, string id) => slots.Remove(id);

    /// <summary>Ajoute un nouveau niveau à la fin s'il reste un emplacement libre.</summary>
    public static bool AddIfRoom(List<string> slots, string id)
    {
        if (slots.Contains(id) || slots.Count >= Count) return false;
        slots.Add(id);
        return true;
    }

    /// <summary>Chapitres de l'histoire « Mes niveaux » : un par emplacement rempli (le jeu complète la suite).</summary>
    public static List<List<string>> Chapters(IReadOnlyList<string> slots, IReadOnlyList<CustomLevel> levels) =>
        slots.Select(id => levels.FirstOrDefault(l => l.Id == id)).Where(l => l != null).Select(l => l!.StagePaths().ToList()).ToList();
}
