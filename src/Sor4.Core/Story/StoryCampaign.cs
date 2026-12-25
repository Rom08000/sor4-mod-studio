using System.Text;
using Sor4.Core.Formats;
using Sor4.Core.Tweaks;

namespace Sor4.Core.Story;

/// <summary>Une histoire personnalisée : un nom et, pour chaque chapitre, la suite des niveaux joués.</summary>
public sealed class CustomStory
{
    public string Name { get; set; } = "";
    public List<List<string>> Chapters { get; set; } = new();

    public CustomStory Clone() => new() { Name = Name, Chapters = Chapters.Select(c => c.ToList()).ToList() };
}

/// <summary>Un niveau proposé dans l'éditeur d'histoire.</summary>
/// <param name="EndsChapter">Le niveau termine un chapitre (🏁) : seul ce genre de niveau peut finir un chapitre.</param>
/// <param name="MustBeLast">Carte neuve : elle termine toujours son chapitre.</param>
public sealed record StoryLevel(string Path, string Label, string Group, bool Experimental, bool EndsChapter = false, bool MustBeLast = false);

/// <summary>
/// Liste des chapitres du mode Histoire : MetaGameConfigData, champ 14 (1re occurrence), champ 1 répété = chapitres.
/// Chaque chapitre : champ 1 répété { 1: chemin du LevelData } joué dans l'ordre, puis 5 et 6 (seuils de score), 7.
/// L'enchaînement des niveaux ne dépend que de cette liste (aucun LevelData ne cite le niveau suivant).
/// </summary>
public static class StoryCampaign
{
    public const string MetaType = "MetaGameConfigData";
    public const string LevelType = "LevelData";
    public const int FieldCampaigns = 14, FieldChapter = 1, FieldLevel = 1;
    public const int MaxChapters = 24, MaxLevelsPerChapter = 8;
    /// <summary>Campagne jouée par « HISTOIRE PERSO » / « NIVEAUX PERSO » (0 = histoire d'origine, 1 = campagne des boss).</summary>
    public const int CustomCampaign = 2;
    /// <summary>Chapitres choisis dans « Mes niveaux » (colonne « Histoire perso ») : autant que l'histoire d'origine.</summary>
    public const int MyLevelsSlots = 12;

    /// <summary>Noms des 12 chapitres de l'histoire d'origine.</summary>
    public static readonly string[] ChapterNames =
    {
        "Les rues", "Le commissariat", "Le cargo", "La vieille jetée", "Les égouts", "Le quartier chinois",
        "Le métro aérien", "La galerie d'art", "La tour Y", "En route pour le concert", "L'avion", "L'île Y",
    };

    public static string ChapterName(int index) => index < ChapterNames.Length ? ChapterNames[index] : $"Chapitre {index + 1}";

    private static ProtoMessage StoryBlock(ProtoMessage meta) =>
        meta.GetAll(FieldCampaigns).FirstOrDefault()?.AsMessage()
        ?? throw new InvalidDataException("Liste des chapitres introuvable dans MetaGameConfigData.");

    private static BigfileEntry MetaEntry(Bigfile bf) =>
        bf.OfType(MetaType).FirstOrDefault() ?? throw new InvalidDataException("MetaGameConfigData introuvable.");

    /// <summary>Chapitres de l'histoire d'origine dans ce bigfile.</summary>
    public static List<List<string>> ReadChapters(Bigfile bf) => ChaptersOf(StoryBlock(ProtoMessage.Parse(MetaEntry(bf).Payload)));

    /// <summary>Chapitres de l'histoire perso (campagne n° 2) ; vide si elle n'est pas en place.</summary>
    public static List<List<string>> ReadCustomChapters(Bigfile bf) =>
        ProtoMessage.Parse(MetaEntry(bf).Payload).GetAll(FieldCampaigns).ElementAtOrDefault(CustomCampaign)?.AsMessage() is { } c ? ChaptersOf(c) : new();

    /// <summary>Niveaux que l'on peut placer dans une histoire, avec un nom lisible.</summary>
    public static List<StoryLevel> AvailableLevels(Bigfile bf, IEnumerable<Sor4.Core.Levels.CustomLevel>? mine = null)
    {
        var origin = ReadChapters(bf);
        var where = new Dictionary<string, (int ch, int idx, int count)>();
        for (int c = 0; c < origin.Count; c++)
            for (int i = 0; i < origin[c].Count; i++) where[origin[c][i]] = (c, i, origin[c].Count);
        var list = new List<StoryLevel>();
        foreach (var e in bf.OfType(LevelType))
        {
            string p = e.Name;
            if (where.TryGetValue(p, out var w))
            {
                bool ends = EndsChapter(bf, p);
                list.Add(new(p, $"{w.ch + 1}-{w.idx + 1}  {ChapterName(w.ch)} ({w.idx + 1}/{w.count})" + (ends ? "  🏁" : ""), "Histoire", false, ends));
            }
            else if (p.StartsWith("levels/main_campaign/lvl_bonus", StringComparison.Ordinal))
                list.Add(new(p, "Niveau bonus " + p[^1], "Niveaux bonus (rétro)", false));
            else if (p.StartsWith("levels/challenges/", StringComparison.Ordinal))
                list.Add(new(p, "Boss Rush (tous les boss)  🏁", "Défis", true, EndsChapter(bf, p)));
            else if (p.StartsWith("levels/survival/", StringComparison.Ordinal))
                list.Add(new(p, "Arène de Survie : " + p["levels/survival/lvl_biome_".Length..].Replace('_', ' '), "Survie (essai)", true));
        }
        var sorted = list.OrderBy(l => l.Group switch { "Histoire" => 0, "Niveaux bonus (rétro)" => 1, "Défis" => 2, _ => 3 })
            .ThenBy(l => l.Group == "Histoire" ? where[l.Path].ch * 100 + where[l.Path].idx : 0).ThenBy(l => l.Path).ToList();
        foreach (var lv in (mine ?? Enumerable.Empty<Sor4.Core.Levels.CustomLevel>()).Where(l => !l.IsArena))   // arènes créées : Survie seulement
        {
            // Carte neuve : un seul niveau, qui contient toutes ses étapes.
            if (lv.Map != null)
            {
                sorted.Add(new(lv.StagePath(0), $"🛠️ {lv.Name} (carte neuve, {lv.Map.Stops.Count} étape(s))  🏁", "Mes niveaux", false, true, true));
                continue;
            }
            for (int i = 0; i < lv.Stages.Count; i++)
            {
                bool ends = EndsChapter(bf, lv.Stages[i]);
                sorted.Add(new(lv.StagePath(i), $"🛠️ {lv.Name} (étape {i + 1}/{lv.Stages.Count})" + (ends ? "  🏁" : ""), "Mes niveaux", false, ends));
            }
        }
        return sorted;
    }

    /// <summary>Contrôle une histoire : chapitres non vides, niveaux existants, limites raisonnables.</summary>
    public static IReadOnlyList<string> Validate(Bigfile bf, IReadOnlyList<IReadOnlyList<string>> chapters)
    {
        var errors = new List<string>();
        var levels = bf.OfType(LevelType).Select(e => e.Name).ToHashSet(StringComparer.Ordinal);
        if (chapters.Count == 0) errors.Add("L'histoire n'a aucun chapitre.");
        if (chapters.Count > MaxChapters) errors.Add($"Au plus {MaxChapters} chapitres.");
        for (int c = 0; c < chapters.Count; c++)
        {
            if (chapters[c].Count == 0) errors.Add($"Le chapitre {c + 1} n'a aucun niveau.");
            if (chapters[c].Count > MaxLevelsPerChapter) errors.Add($"Le chapitre {c + 1} a plus de {MaxLevelsPerChapter} niveaux.");
            foreach (var l in chapters[c])
                if (!levels.Contains(l)) errors.Add($"Niveau inconnu dans le chapitre {c + 1} : {l}");
            if (chapters[c].Count == 0 || chapters[c].Any(l => !levels.Contains(l))) continue;
            // Le jeu ne termine un chapitre que sur un niveau de fin (« Stage clear » puis fin de chapitre) ;
            // sinon, à la sortie, il cherche un niveau de plus dans le chapitre et plante.
            var last = chapters[c][^1];
            if (!EndsChapter(bf, last))
                errors.Add($"Le chapitre {c + 1} se termine par un niveau qui ne termine pas de chapitre dans le jeu ({Short(last)}) : le jeu planterait à la sortie. Terminez-le par un niveau de fin (1-3, 2-3, 3-2…) ou par une carte neuve.");
            for (int i = 0; i < chapters[c].Count - 1; i++)
                if (Sor4.Core.Levels.NewMapBuilder.IsNewMap(bf, chapters[c][i]))
                    errors.Add($"Chapitre {c + 1} : une carte neuve termine toujours son chapitre ; placez-la en dernier.");
        }
        return errors;
    }

    /// <summary>Contrôle rapide pour l'éditeur (sans le jeu) : chaque chapitre finit sur un niveau 🏁, les cartes neuves en dernier.</summary>
    public static List<string> CheckEndings(IReadOnlyList<IReadOnlyList<string>> chapters, IEnumerable<StoryLevel> levels)
    {
        var info = levels.GroupBy(l => l.Path).ToDictionary(g => g.Key, g => g.First());
        var errors = new List<string>();
        for (int c = 0; c < chapters.Count; c++)
        {
            if (chapters[c].Count == 0) continue;
            if (info.TryGetValue(chapters[c][^1], out var last) && !last.EndsChapter)
                errors.Add($"Le chapitre {c + 1} doit se terminer par un niveau marqué 🏁 (fin de chapitre du jeu, Boss Rush ou carte neuve) : sinon le jeu plante à la sortie.");
            for (int i = 0; i < chapters[c].Count - 1; i++)
                if (info.TryGetValue(chapters[c][i], out var l) && l.MustBeLast)
                    errors.Add($"Chapitre {c + 1} : une carte neuve termine toujours son chapitre ; placez-la en dernier.");
        }
        return errors;
    }

    private static string Short(string path) => path[(path.LastIndexOf('/') + 1)..];

    /// <summary>Vrai si le niveau termine un chapitre comme le jeu (une timeline contient la fonction 84 « fin de chapitre »).</summary>
    public static bool EndsChapter(Bigfile bf, string levelPath)
    {
        if (bf.Find(LevelType, levelPath) is not { } e) return false;
        var lvl = ProtoMessage.Parse(e.Payload);
        return lvl.GetAll(101).Any(sec => sec.AsMessage()?.GetMessage(13) is { } g && GroupEnds(g, 0));
    }

    // Les sections peuvent contenir des sous-groupes (nœud 13), eux-mêmes porteurs de timelines.
    private static bool GroupEnds(ProtoMessage group, int depth)
    {
        foreach (var f in group.GetAll(6))
        {
            var node = f.AsMessage();
            if (node == null) continue;
            if (node.GetMessage(9) is { } tl && tl.GetAll(1).Any(k => k.AsMessage()?.GetMessage(2)?.Get(84) != null)) return true;
            if (depth < 6 && node.GetMessage(13) is { } sub && GroupEnds(sub, depth + 1)) return true;
        }
        return false;
    }

    /// <summary>
    /// Écrit l'histoire perso dans la campagne n° 2 (jouée par « HISTOIRE PERSO » et « NIVEAUX PERSO » du menu principal) ;
    /// l'histoire d'origine (campagne n° 0) et la campagne des boss (n° 1) ne changent pas.
    /// Chaque chapitre reprend les seuils de score du chapitre d'origine de même rang (le 12e au-delà).
    /// </summary>
    public static bool Write(Bigfile bf, IReadOnlyList<IReadOnlyList<string>> chapters)
    {
        var errors = Validate(bf, chapters);
        if (errors.Count > 0) throw new InvalidDataException(string.Join("\n", errors));
        var entry = MetaEntry(bf);
        var meta = ProtoMessage.Parse(entry.Payload);
        var camps = meta.GetAll(FieldCampaigns).ToList();
        if (camps.Count < CustomCampaign) throw new InvalidDataException("Campagnes du jeu incomplètes dans MetaGameConfigData.");
        var originFields = camps[0].AsMessage()!.GetAll(FieldChapter).ToList();
        var origin = originFields.Select(c => (IReadOnlyList<string>)c.AsMessage()!.GetAll(FieldLevel).Select(l => l.AsMessage()!.Get(1)!.String).ToList()).ToList();
        chapters = PadWithOrigin(chapters, origin);
        if (camps.Count > CustomCampaign && ChaptersOf(camps[CustomCampaign].AsMessage()!).SequenceEqual(chapters.Select(c => c.ToList()), new ListComparer()))
            return false;
        var campaign = new ProtoMessage();
        for (int c = 0; c < chapters.Count; c++)
        {
            var template = originFields[Math.Min(c, originFields.Count - 1)].AsMessage()!;
            var ch = new ProtoMessage();
            foreach (var path in chapters[c])
            {
                var lv = new ProtoMessage();
                lv.Fields.Add(ProtoField.CreateBytes(1, Encoding.UTF8.GetBytes(path)));
                ch.Fields.Add(ProtoField.CreateMessage(FieldLevel, lv));
            }
            foreach (var f in template.Fields.Where(f => f.Number != FieldLevel))
                ch.Fields.Add(f.Wire == WireType.Varint ? ProtoField.CreateVarint(f.Number, f.Varint) : ProtoField.CreateBytes(f.Number, f.Bytes));
            campaign.Fields.Add(ProtoField.CreateMessage(FieldChapter, ch));
        }
        var field = ProtoField.CreateMessage(FieldCampaigns, campaign);
        if (camps.Count > CustomCampaign) meta.Fields[meta.Fields.IndexOf(camps[CustomCampaign])] = field;
        else meta.Fields.Insert(meta.Fields.IndexOf(camps[^1]) + 1, field);
        entry.Payload = meta.ToBytes();
        return true;
    }

    private static List<List<string>> ChaptersOf(ProtoMessage campaign) =>
        campaign.GetAll(FieldChapter).Select(c => c.AsMessage()!.GetAll(FieldLevel).Select(l => l.AsMessage()!.Get(1)!.String).ToList()).ToList();

    /// <summary>
    /// Le jeu compte toujours au moins 12 chapitres (écran des chapitres, « Stage 12 clear », seuils de score) :
    /// une liste plus courte le fait planter en fin de chapitre. Une histoire plus courte est donc complétée
    /// par les chapitres d'origine du jeu de même rang : 3 chapitres perso, puis les chapitres d'origine 4 à 12.
    /// </summary>
    public static IReadOnlyList<IReadOnlyList<string>> PadWithOrigin(IReadOnlyList<IReadOnlyList<string>> chapters, IReadOnlyList<IReadOnlyList<string>> origin)
    {
        int target = Math.Max(origin.Count, ChapterNames.Length);
        if (chapters.Count >= target) return chapters;
        return chapters.Concat(Enumerable.Range(chapters.Count, target - chapters.Count).Select(i => origin[Math.Min(i, origin.Count - 1)])).ToList();
    }

    private sealed class ListComparer : IEqualityComparer<List<string>>
    {
        public bool Equals(List<string>? a, List<string>? b) => a!.SequenceEqual(b!);
        public int GetHashCode(List<string> o) => o.Count;
    }
}

/// <summary>
/// Réglage « Histoire perso » : écrit l'histoire dans la campagne n° 2 et prépare le menu principal du jeu
/// (libellés « HISTOIRE PERSO » / « NIVEAUX PERSO », vrais noms des chapitres, mise en page à 4 entrées).
/// </summary>
public sealed class StoryTweak : ITweak
{
    private readonly IReadOnlyList<IReadOnlyList<string>> _chapters;
    private readonly IReadOnlyList<Sor4.Core.Levels.CustomLevel> _levels;
    public StoryTweak(IReadOnlyList<IReadOnlyList<string>> chapters, IReadOnlyList<Sor4.Core.Levels.CustomLevel>? levels = null)
    {
        _chapters = chapters; _levels = levels ?? Array.Empty<Sor4.Core.Levels.CustomLevel>();
    }
    public string Id => "histoire";
    public string DisplayName => "Histoire perso";

    public IReadOnlyList<string> Apply(Bigfile bigfile)
    {
        var changed = new List<string>();
        if (StoryCampaign.Write(bigfile, _chapters)) changed.Add(StoryCampaign.MetaType);
        var names = _levels.SelectMany(l => l.StagePaths().Select(p => (p, l.Name))).GroupBy(x => x.p).ToDictionary(g => g.Key, g => g.First().Name);
        changed.AddRange(StoryMenu.Apply(bigfile, StoryCampaign.ReadCustomChapters(bigfile), names));
        return changed;
    }
}
