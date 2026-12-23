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
public sealed record StoryLevel(string Path, string Label, string Group, bool Experimental);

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

    /// <summary>Chapitres tels qu'ils sont dans ce bigfile.</summary>
    public static List<List<string>> ReadChapters(Bigfile bf)
    {
        var story = StoryBlock(ProtoMessage.Parse(MetaEntry(bf).Payload));
        return story.GetAll(FieldChapter).Select(c => c.AsMessage()!.GetAll(FieldLevel)
            .Select(l => l.AsMessage()!.Get(1)!.String).ToList()).ToList();
    }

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
                list.Add(new(p, $"{w.ch + 1}-{w.idx + 1}  {ChapterName(w.ch)} ({w.idx + 1}/{w.count})", "Histoire", false));
            else if (p.StartsWith("levels/main_campaign/lvl_bonus", StringComparison.Ordinal))
                list.Add(new(p, "Niveau bonus " + p[^1], "Niveaux bonus (rétro)", false));
            else if (p.StartsWith("levels/challenges/", StringComparison.Ordinal))
                list.Add(new(p, "Boss Rush (tous les boss)", "Défis", true));
            else if (p.StartsWith("levels/survival/", StringComparison.Ordinal))
                list.Add(new(p, "Arène de Survie : " + p["levels/survival/lvl_biome_".Length..].Replace('_', ' '), "Survie (essai)", true));
        }
        var sorted = list.OrderBy(l => l.Group switch { "Histoire" => 0, "Niveaux bonus (rétro)" => 1, "Défis" => 2, _ => 3 })
            .ThenBy(l => l.Group == "Histoire" ? where[l.Path].ch * 100 + where[l.Path].idx : 0).ThenBy(l => l.Path).ToList();
        foreach (var lv in mine ?? Enumerable.Empty<Sor4.Core.Levels.CustomLevel>())
        {
            // Carte neuve : un seul niveau, qui contient toutes ses étapes.
            if (lv.Map != null)
            {
                sorted.Add(new(lv.StagePath(0), $"🛠️ {lv.Name} (carte neuve, {lv.Map.Stops.Count} étape(s))", "Mes niveaux", false));
                continue;
            }
            for (int i = 0; i < lv.Stages.Count; i++)
                sorted.Add(new(lv.StagePath(i), $"🛠️ {lv.Name} (étape {i + 1}/{lv.Stages.Count})", "Mes niveaux", false));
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
        }
        return errors;
    }

    /// <summary>Écrit les chapitres dans le bigfile. Un chapitre ajouté reprend les seuils de score du dernier chapitre d'origine.</summary>
    public static bool Write(Bigfile bf, IReadOnlyList<IReadOnlyList<string>> chapters)
    {
        var errors = Validate(bf, chapters);
        if (errors.Count > 0) throw new InvalidDataException(string.Join("\n", errors));
        var entry = MetaEntry(bf);
        var meta = ProtoMessage.Parse(entry.Payload);
        var story = StoryBlock(meta);
        var old = story.GetAll(FieldChapter).ToList();
        if (old.Select(f => f.AsMessage()!.GetAll(FieldLevel).Select(l => l.AsMessage()!.Get(1)!.String))
               .Select(x => x.ToList()).SequenceEqual(chapters.Select(c => c.ToList()), new ListComparer()))
            return false;
        int insertAt = story.Fields.IndexOf(old[0]);
        foreach (var f in old) story.Remove(f);
        for (int c = 0; c < chapters.Count; c++)
        {
            var template = old[Math.Min(c, old.Count - 1)].AsMessage()!;
            var ch = new ProtoMessage();
            foreach (var path in chapters[c])
            {
                var lv = new ProtoMessage();
                lv.Fields.Add(ProtoField.CreateBytes(1, Encoding.UTF8.GetBytes(path)));
                ch.Fields.Add(ProtoField.CreateMessage(FieldLevel, lv));
            }
            foreach (var f in template.Fields.Where(f => f.Number != FieldLevel))
                ch.Fields.Add(f.Wire == WireType.Varint ? ProtoField.CreateVarint(f.Number, f.Varint) : ProtoField.CreateBytes(f.Number, f.Bytes));
            story.Fields.Insert(insertAt + c, ProtoField.CreateMessage(FieldChapter, ch));
        }
        entry.Payload = meta.ToBytes();
        return true;
    }

    private sealed class ListComparer : IEqualityComparer<List<string>>
    {
        public bool Equals(List<string>? a, List<string>? b) => a!.SequenceEqual(b!);
        public int GetHashCode(List<string> o) => o.Count;
    }
}

/// <summary>Réglage « Histoire » : remplace la liste des chapitres du mode Histoire.</summary>
public sealed class StoryTweak : ITweak
{
    private readonly IReadOnlyList<IReadOnlyList<string>> _chapters;
    public StoryTweak(IReadOnlyList<IReadOnlyList<string>> chapters) => _chapters = chapters;
    public string Id => "histoire";
    public string DisplayName => "Histoire personnalisée";

    public IReadOnlyList<string> Apply(Bigfile bigfile) =>
        StoryCampaign.Write(bigfile, _chapters) ? new[] { StoryCampaign.MetaType } : Array.Empty<string>();
}
