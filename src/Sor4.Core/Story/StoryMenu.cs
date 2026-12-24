using System.Text;
using Sor4.Core.Formats;

namespace Sor4.Core.Story;

/// <summary>
/// Textes et mise en page du menu principal pour l'histoire perso (dans le bigfile ; les entrées elles-mêmes
/// sont ajoutées en mémoire au lancement, voir <see cref="Sor4.Core.Game.MenuPatch"/>).
/// <list type="bullet">
/// <item>« JOIN » et « QUIT_ONLINE_SESSION », inutilisés avec <c>-noonline</c>, deviennent « HISTOIRE PERSO » et « NIVEAUX PERSO ».</item>
/// <item>Les titres des chapitres perso : clés « DBG_STAGE{n} » (titre en jeu, le code ajouté remplace « STAGE_ » par « DBG_STAGE »)
/// et « CHALLENGE_NAME_2_{i} » (écran de choix des chapitres de la campagne n° 2).</item>
/// <item>Le bloc du menu est resserré pour loger les deux entrées de plus (positions relevées sur le jeu, appliquées
/// seulement si le fichier est celui attendu).</item>
/// </list>
/// </summary>
public static class StoryMenu
{
    public const string LocType = "LocalizationData", GuiType = "GuiNodeData", MainMenu = "gui/menus/gui_main_menu_screen";
    public const string StoryKey = "JOIN", LevelsKey = "QUIT_ONLINE_SESSION";

    private static readonly Dictionary<string, (string Story, string Levels)> Labels = new()
    {
        ["fr"] = ("HISTOIRE PERSO", "NIVEAUX PERSO"),
        ["de"] = ("EIGENE STORY", "EIGENE LEVELS"),
        ["es"] = ("HISTORIA PERSONAL", "NIVELES PERSONALES"),
        ["it"] = ("STORIA PERSONALE", "LIVELLI PERSONALI"),
        ["br"] = ("HISTÓRIA PERSONALIZADA", "FASES PERSONALIZADAS"),
    };
    private static readonly (string Story, string Levels) DefaultLabels = ("CUSTOM STORY", "CUSTOM LEVELS");

    // Mise en page du bloc du menu (gui_main_menu_screen, 1351 octets) : (position, octets d'origine, nouveaux octets).
    private static readonly (int At, string Orig, string New)[] Layout =
    {
        (40, "1F85BF42", "7C14CE41"), (117, "30DD16", "631034"), (172, "7D7F1B43", "FAFEAA42"), (252, "92EDB9", "F853F4"), (441, "33", "3D"),
    };

    public static string StoryLabel(string lang) => (Labels.TryGetValue(lang, out var l) ? l : DefaultLabels).Story;

    /// <summary>
    /// Écrit les libellés et les titres des chapitres (<paramref name="chapters"/> = chapitres de la campagne n° 2).
    /// <paramref name="levelNames"/> : nom des niveaux créés, par chemin d'étape. Renvoie les types d'entrées modifiés.
    /// </summary>
    public static IReadOnlyList<string> Apply(Bigfile bf, IReadOnlyList<IReadOnlyList<string>> chapters, IReadOnlyDictionary<string, string> levelNames)
    {
        var changed = new List<string>();
        var origin = StoryCampaign.ReadChapters(bf);
        var originIndex = new Dictionary<string, int>();
        for (int c = 0; c < origin.Count; c++) foreach (var p in origin[c]) originIndex.TryAdd(p, c);

        if (bf.OfType(LocType).FirstOrDefault() is { } loc)
        {
            var m = ProtoMessage.Parse(loc.Payload);
            foreach (var lf in m.GetAll(1))
            {
                var lang = lf.AsMessage()!;
                string code = lang.Get(1)?.String ?? "";
                var entries = lang.GetAll(2).Select(f => (Field: f, Msg: f.AsMessage()!)).Where(x => x.Msg?.Get(1) != null)
                    .GroupBy(x => x.Msg.Get(1)!.String).ToDictionary(g => g.Key, g => g.First());
                string Value(string key) => entries.TryGetValue(key, out var e) ? e.Msg.Get(2)?.String ?? "" : "";
                void Set(string key, string value)
                {
                    var bytes = Encoding.UTF8.GetBytes(value);
                    if (entries.TryGetValue(key, out var e))
                    {
                        var v = e.Msg.Get(2);
                        if (v != null && v.Bytes.AsSpan().SequenceEqual(bytes)) return;
                        var nv = ProtoField.CreateBytes(2, bytes);
                        if (v != null) e.Msg.Fields[e.Msg.Fields.IndexOf(v)] = nv; else e.Msg.Fields.Add(nv);
                    }
                    else
                    {
                        var kv = new ProtoMessage();
                        kv.Fields.Add(ProtoField.CreateBytes(1, Encoding.UTF8.GetBytes(key)));
                        kv.Fields.Add(ProtoField.CreateBytes(2, bytes));
                        var f = ProtoField.CreateMessage(2, kv);
                        lang.Fields.Add(f);
                        entries[key] = (f, kv);
                    }
                }
                var labels = Labels.TryGetValue(code, out var l) ? l : DefaultLabels;
                Set(StoryKey, labels.Story);
                Set(LevelsKey, labels.Levels);
                for (int i = 0; i < chapters.Count; i++)
                {
                    string title = ChapterTitle(chapters[i], levelNames, originIndex, Value);
                    Set($"DBG_STAGE{i + 1}", title);
                    Set($"CHALLENGE_NAME_2_{i}", title);
                }
            }
            if (m.IsModified)
            {
                var bytes = m.ToBytes();
                if (!bytes.AsSpan().SequenceEqual(loc.Payload)) { loc.Payload = bytes; changed.Add(LocType); }
            }
        }

        if (bf.Find(GuiType, MainMenu) is { } gui && gui.Payload.Length == 1351
            && Layout.All(x => gui.Payload.AsSpan(x.At, x.Orig.Length / 2).SequenceEqual(Convert.FromHexString(x.Orig))))
        {
            var p = gui.Payload.ToArray();
            foreach (var x in Layout) Convert.FromHexString(x.New).CopyTo(p, x.At);
            gui.Payload = p;
            changed.Add(GuiType);
        }
        return changed;
    }

    /// <summary>
    /// Titre d'un chapitre perso : le nom du niveau créé qu'il contient, sinon le nom du chapitre d'origine du niveau
    /// (dans la langue du jeu), sinon le nom du fichier du niveau.
    /// </summary>
    public static string ChapterTitle(IReadOnlyList<string> chapter, IReadOnlyDictionary<string, string> levelNames,
        IReadOnlyDictionary<string, int> originIndex, Func<string, string> loc)
    {
        foreach (var p in chapter) if (levelNames.TryGetValue(p, out var n) && n.Trim().Length > 0) return n.Trim().ToUpperInvariant();
        for (int i = chapter.Count - 1; i >= 0; i--)
            if (originIndex.TryGetValue(chapter[i], out int c) && loc($"STAGE_{c + 1}") is { Length: > 0 } s) return s;
        var last = chapter.Count > 0 ? chapter[^1] : "";
        if (last.Contains("/challenges/", StringComparison.Ordinal)) return "BOSS RUSH";
        return last[(last.LastIndexOf('/') + 1)..].Replace("lvl_", "").Replace('_', ' ').ToUpperInvariant();
    }
}
