using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Story;

namespace Sor4.App.Pages;

/// <summary>
/// Histoires : choisir l'histoire jouée par le mode Histoire du jeu, et créer ses propres histoires
/// en enchaînant des niveaux existants (chapitres remplacés ou ajoutés après le 12e).
/// </summary>
public sealed class StoriesPage : UserControl, IRefreshable
{
    public const string OriginLabel = "📕 Histoire d'origine";
    private readonly StackPanel _root = new();
    private List<List<string>> _origin = new();
    private List<StoryLevel> _levels = new();
    private CustomStory? _edit;      // copie de travail
    private string? _editOriginalName;
    private StackPanel? _editor;

    public StoriesPage() => Content = Ui.Scroll(_root);

    public void Refresh() => _ = BuildAsync();

    /// <summary>Écrit l'histoire choisie dans le jeu (null = histoire d'origine), avec les autres réglages inchangés.</summary>
    public static async Task<bool> UseStoryAsync(CustomStory? story)
    {
        var studio = Services.Studio!;
        var s = studio.State.Settings.Clone();
        s.Story = story?.Clone();
        // Les niveaux créés utilisés par cette histoire sont écrits avec elle.
        var used = story?.Chapters.SelectMany(c => c).ToHashSet() ?? new HashSet<string>();
        s.Levels = studio.State.Levels.Where(l => l.StagePaths().Any(used.Contains)).Select(l => l.Clone()).ToList();
        bool ok = await MainWindow.Instance.RunBusy(story == null ? "Retour à l'histoire d'origine…" : $"Mise en place de « {story.Name} »…",
            _ => Task.Run(() => studio.ApplySettings(s)), "📖");
        if (ok) MainWindow.Instance.SetStatus(story == null ? "Histoire d'origine remise ✅" : $"Histoire « {story.Name} » prête ✅ : jouez en mode Histoire.");
        return ok;
    }

    public static ComboBox StoryPicker(string name, double width = 300)
    {
        var studio = Services.Studio!;
        var box = new ComboBox { Name = name, Width = width };
        box.Items.Add(new ComboBoxItem { Content = OriginLabel, Tag = null });
        foreach (var st in studio.State.Stories) box.Items.Add(new ComboBoxItem { Content = "📗 " + st.Name, Tag = st.Name });
        string? active = studio.State.Settings.Story?.Name;
        box.SelectedItem = box.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string?)i.Tag == active) ?? box.Items[0];
        return box;
    }

    public static CustomStory? Selected(ComboBox box) =>
        (box.SelectedItem as ComboBoxItem)?.Tag is string n ? Services.Studio!.State.Stories.FirstOrDefault(s => s.Name == n) : null;

    private async Task BuildAsync()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title("Histoires 📖"));
        var studio = Services.Studio;
        if (studio == null) { _root.Children.Add(Ui.Empty("🔍", "Choisissez d'abord le dossier du jeu dans l'Accueil.")); return; }
        _root.Children.Add(Ui.Muted("Lecture des niveaux… ⏳"));
        try { (_origin, _levels) = await Task.Run(studio.ReadStory); }
        catch (Exception ex)
        {
            _root.Children.Clear();
            _root.Children.Add(Ui.Empty("😵", "Impossible de lire les niveaux du jeu : " + ex.Message));
            return;
        }
        _root.Children.RemoveAt(1);

        // 1) Histoire jouée
        var picker = StoryPicker("Histoire");
        var current = studio.State.Settings.Story;
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("🎬 Histoire jouée"),
            Ui.Muted("Choisissez l'histoire que le jeu jouera, puis lancez le jeu. Dans le jeu : mode Histoire, puis choisissez le chapitre. " +
                     "Le menu du jeu reste le même : c'est le contenu des chapitres qui change. Vous revenez à l'histoire d'origine quand vous voulez."),
            Ui.Text("💡 Pour jouer votre histoire depuis le début, prenez un emplacement de sauvegarde vide (nouvelle partie). " +
                    "Un emplacement déjà avancé reprend à son chapitre : par exemple « Niveau 12 » lance le 12e chapitre.", 14, FontWeights.SemiBold, Ui.Res("Violet")),
            Ui.Text(current == null ? "En ce moment : 📕 histoire d'origine" : $"En ce moment : 📗 {current.Name} ({current.Chapters.Count} chapitres)", 16, FontWeights.SemiBold, Ui.Res("Violet")),
            Ui.Row(picker, Ui.Button("✅ Utiliser cette histoire", async (_, _) =>
            {
                if (await UseStoryAsync(Selected(picker))) Refresh();
            }))), Ui.Res("Violet")));

        // 2) Mes histoires
        var list = Ui.Stack();
        if (studio.State.Stories.Count == 0)
            list.Children.Add(Ui.Muted("Aucune histoire créée pour l'instant. 📭"));
        foreach (var st in studio.State.Stories)
        {
            var t = Ui.Text($"📗 {st.Name}  ({st.Chapters.Count} chapitres, {st.Chapters.Sum(c => c.Count)} niveaux)");
            t.VerticalAlignment = VerticalAlignment.Center; t.Width = 380;
            var b = Ui.Button("✏️ Modifier", (_, _) => StartEdit(st.Clone(), st.Name));
            AutomationProperties.SetName(b, "Modifier " + st.Name);
            list.Children.Add(Ui.Row(t, b));
        }
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("📚 Mes histoires"),
            Ui.Muted("Une histoire enchaîne des niveaux du jeu dans l'ordre de votre choix : niveaux de l'histoire, niveaux bonus rétro, Boss Rush, arènes de Survie (essai). " +
                     "« Seconde histoire » : partez de l'histoire d'origine et ajoutez vos chapitres après le 12e, ou créez une histoire entièrement nouvelle."),
            list,
            Ui.Row(
                Ui.Button("➕ Seconde histoire (origine + chapitres en plus)", (_, _) => StartEdit(new CustomStory
                {
                    Name = NewName("Seconde histoire"),
                    Chapters = _origin.Select(c => c.ToList()).Append(new List<string> { (_levels.FirstOrDefault(l => l.EndsChapter) ?? _levels[0]).Path }).ToList(),
                }, null)),
                Ui.Button("➕ Histoire entièrement nouvelle", (_, _) => StartEdit(new CustomStory
                {
                    Name = NewName("Nouvelle histoire"),
                    Chapters = new() { new() { (_levels.FirstOrDefault(l => l.EndsChapter) ?? _levels[0]).Path } },
                }, null)))), Ui.Res("Orange")));

        _editor = new StackPanel();
        _root.Children.Add(_editor);
        if (_edit != null) DrawEditor();
    }

    private string NewName(string baseName)
    {
        var names = Services.Studio!.State.Stories.Select(s => s.Name).ToHashSet();
        if (!names.Contains(baseName)) return baseName;
        for (int i = 2; ; i++) if (!names.Contains($"{baseName} {i}")) return $"{baseName} {i}";
    }

    private void StartEdit(CustomStory story, string? originalName)
    {
        _edit = story; _editOriginalName = originalName;
        DrawEditor();
        _editor?.BringIntoView();
    }

    private void DrawEditor()
    {
        if (_editor == null || _edit == null) return;
        _editor.Children.Clear();
        var st = _edit;
        var name = new TextBox { Name = "NomHistoire", Text = st.Name, Width = 320, FontSize = 15, Padding = new Thickness(6, 4, 6, 4) };
        name.TextChanged += (_, _) => st.Name = name.Text.Trim();
        var panel = Ui.Stack(
            Ui.Sub(_editOriginalName == null ? "✏️ Nouvelle histoire" : $"✏️ Modifier « {_editOriginalName} »"),
            Ui.Row(new TextBlock { Text = "Nom : ", FontSize = 15, VerticalAlignment = VerticalAlignment.Center }, name),
            Ui.Muted("Chaque chapitre joue ses niveaux l'un après l'autre. Les chapitres après le 12e sont un essai : le jeu ne les affiche peut-être pas."));

        for (int c = 0; c < st.Chapters.Count; c++)
        {
            int ci = c;
            var chapter = st.Chapters[c];
            bool extra = c >= _origin.Count;
            var box = Ui.Stack(Ui.Text($"{(extra ? "🧪" : "📘")} Chapitre {c + 1}" + (c < 12 ? $"  (case « {StoryCampaign.ChapterName(c)} » du jeu)" : "  (en plus des 12 du jeu)"),
                16, FontWeights.Bold));
            for (int i = 0; i < chapter.Count; i++)
            {
                int li = i;
                var combo = new ComboBox { Width = 420, Name = $"Niveau_{c + 1}_{i + 1}" };
                AutomationProperties.SetName(combo, $"Niveau {c + 1}-{i + 1}");
                foreach (var g in _levels.GroupBy(l => l.Group))
                {
                    combo.Items.Add(new ComboBoxItem { Content = "— " + g.Key + " —", IsEnabled = false, FontWeight = FontWeights.Bold });
                    foreach (var l in g) combo.Items.Add(new ComboBoxItem { Content = (l.Experimental ? "🧪 " : "") + l.Label, Tag = l.Path });
                }
                combo.SelectedItem = combo.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string?)x.Tag == chapter[i]);
                combo.SelectionChanged += (_, _) => { if ((combo.SelectedItem as ComboBoxItem)?.Tag is string p) chapter[li] = p; };
                var up = Ui.IconButton("\uE74A", $"Monter le niveau {c + 1}-{i + 1}", (_, _) => { if (li > 0) { (chapter[li - 1], chapter[li]) = (chapter[li], chapter[li - 1]); DrawEditor(); } });
                var del = Ui.IconButton("\uE74D", $"Retirer le niveau {c + 1}-{i + 1}", (_, _) =>
                {
                    if (chapter.Count == 1) { MainWindow.ShowWarning("Un chapitre garde au moins un niveau. Retirez plutôt le chapitre."); return; }
                    chapter.RemoveAt(li); DrawEditor();
                });
                box.Children.Add(Ui.Row(new TextBlock { Text = $"{i + 1}.", Width = 26, VerticalAlignment = VerticalAlignment.Center, FontSize = 15 }, combo, up, del));
            }
            var addLevel = Ui.Button("➕ Ajouter un niveau", (_, _) =>
            {
                if (chapter.Count >= StoryCampaign.MaxLevelsPerChapter) { MainWindow.ShowWarning($"Au plus {StoryCampaign.MaxLevelsPerChapter} niveaux par chapitre."); return; }
                chapter.Add(chapter[^1]); DrawEditor();
            });
            AutomationProperties.SetName(addLevel, $"Ajouter un niveau au chapitre {c + 1}");
            var row = Ui.Row(addLevel);
            if (c < _origin.Count)
                row.Children.Add(Ui.Button("↩️ Comme à l'origine", (_, _) => { st.Chapters[ci] = _origin[ci].ToList(); DrawEditor(); }));
            var delCh = Ui.Button("🗑️ Retirer ce chapitre", (_, _) =>
            {
                if (st.Chapters.Count == 1) { MainWindow.ShowWarning("Une histoire garde au moins un chapitre."); return; }
                st.Chapters.RemoveAt(ci); DrawEditor();
            });
            AutomationProperties.SetName(delCh, $"Retirer le chapitre {c + 1}");
            row.Children.Add(delCh);
            box.Children.Add(row);
            panel.Children.Add(Ui.Card(box, Ui.Res(extra ? "Violet" : "Orange")));
        }

        panel.Children.Add(Ui.Row(Ui.Button("➕ Ajouter un chapitre", (_, _) =>
        {
            if (st.Chapters.Count >= StoryCampaign.MaxChapters) { MainWindow.ShowWarning($"Au plus {StoryCampaign.MaxChapters} chapitres."); return; }
            st.Chapters.Add(new() { _levels[0].Path }); DrawEditor();
        })));
        panel.Children.Add(Ui.Row(
            Ui.Button("💾 Enregistrer", async (_, _) => await SaveAsync(false), big: true),
            Ui.Button("💾 Enregistrer et utiliser", async (_, _) => await SaveAsync(true), big: true),
            Ui.Button("✖ Fermer sans enregistrer", (_, _) => { _edit = null; _editor!.Children.Clear(); })));
        if (_editOriginalName != null)
            panel.Children.Add(Ui.Row(Ui.Button("🗑️ Supprimer cette histoire", async (_, _) => await DeleteAsync())));
        _editor.Children.Add(Ui.Card(panel, Ui.Res("Violet")));
    }

    private async Task SaveAsync(bool use)
    {
        var studio = Services.Studio!;
        var st = _edit!;
        if (string.IsNullOrWhiteSpace(st.Name)) { MainWindow.ShowWarning("Donnez un nom à l'histoire."); return; }
        if (studio.State.Stories.Any(s => s.Name == st.Name && s.Name != _editOriginalName))
        { MainWindow.ShowWarning($"Une histoire s'appelle déjà « {st.Name} »."); return; }
        var endings = StoryCampaign.CheckEndings(st.Chapters.Select(c => (IReadOnlyList<string>)c).ToList(), _levels);
        if (endings.Count > 0) { MainWindow.ShowWarning(string.Join("\n\n", endings.Distinct())); return; }
        var stories = studio.State.Stories;
        int idx = stories.FindIndex(s => s.Name == _editOriginalName);
        if (idx >= 0) stories[idx] = st.Clone(); else stories.Add(st.Clone());
        bool wasActive = _editOriginalName != null && studio.State.Settings.Story?.Name == _editOriginalName;
        studio.SaveState();
        MainWindow.Instance.SetStatus($"Histoire « {st.Name} » enregistrée 💾");
        _editOriginalName = st.Name;
        if (use || wasActive)
        {
            if (wasActive && !use) MainWindow.Instance.SetStatus("Cette histoire est celle du jeu : mise à jour…");
            if (!await UseStoryAsync(st)) return;
        }
        _edit = null;
        Refresh();
    }

    private async Task DeleteAsync()
    {
        var studio = Services.Studio!;
        string name = _editOriginalName!;
        if (!MainWindow.Confirm($"Supprimer l'histoire « {name} » ?")) return;
        bool active = studio.State.Settings.Story?.Name == name;
        if (active && !await UseStoryAsync(null)) return;
        studio.State.Stories.RemoveAll(s => s.Name == name);
        studio.SaveState();
        _edit = null;
        Refresh();
    }
}
