using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Sor4.Core.Levels;
using Sor4.Core.Story;

namespace Sor4.App.Pages;

/// <summary>
/// Niveaux : créer ses propres niveaux. Chaque étape reprend la carte d'un niveau du jeu ; on choisit les ennemis,
/// leur nombre et le boss de fin. Les niveaux se jouent ensuite par l'histoire « Mes niveaux » (ou toute autre histoire).
/// </summary>
public sealed class LevelsPage : UserControl, IRefreshable
{
    public const string MyStoryName = "🛠️ Mes niveaux";
    private readonly StackPanel _root = new();
    private List<LevelBase> _bases = new();
    private List<EnemyKind> _kinds = new();
    private CustomLevel? _edit;
    private bool _isNew;
    private StackPanel? _editor;

    public LevelsPage() => Content = Ui.Scroll(_root);

    public void Refresh() => _ = BuildAsync();

    private LevelBase? Base(string path) => _bases.FirstOrDefault(b => b.Path == path);

    private async Task BuildAsync()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title("Niveaux 🛠️"));
        var studio = Services.Studio;
        if (studio == null) { _root.Children.Add(Ui.Empty("🔍", "Choisissez d'abord le dossier du jeu dans l'Accueil.")); return; }
        _root.Children.Add(Ui.Muted("Lecture des cartes et des ennemis… ⏳"));
        try { (_bases, _kinds) = await Task.Run(studio.ReadLevelCatalog); }
        catch (Exception ex)
        {
            _root.Children.Clear();
            _root.Children.Add(Ui.Empty("😵", "Impossible de lire les niveaux du jeu : " + ex.Message));
            return;
        }
        _root.Children.RemoveAt(1);

        var list = Ui.Stack();
        if (studio.State.Levels.Count == 0)
            list.Children.Add(Ui.Empty("🗺️", "Aucun niveau créé pour l'instant. Cliquez sur « ➕ Créer un niveau » !"));
        foreach (var lv in studio.State.Levels)
        {
            var t = Ui.Text($"🗺️ {lv.Name}  ·  {lv.Stages.Count} étape(s)  ·  ≈ {Estimate(lv)} ennemis" + (lv.Boss != null ? $"  ·  👑 {BossLabel(lv.Boss)}" : ""));
            t.VerticalAlignment = VerticalAlignment.Center; t.Width = 520; t.TextWrapping = TextWrapping.Wrap;
            var edit = Ui.Button("✏️ Modifier", (_, _) => StartEdit(lv.Clone(), false));
            AutomationProperties.SetName(edit, "Modifier " + lv.Name);
            var play = Ui.Button("▶ Jouer", async (_, _) => await PlayAsync(lv.Id));
            AutomationProperties.SetName(play, "Jouer " + lv.Name);
            list.Children.Add(Ui.Row(t, edit, play));
        }
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("🗺️ Mes niveaux"),
            Ui.Muted("Un niveau est une suite d'étapes. Chaque étape reprend la carte d'un niveau du jeu (décor, sol, caméra, vagues), " +
                     "avec les ennemis et le nombre d'ennemis de votre choix, et un boss de fin. " +
                     "« ▶ Jouer » prépare l'histoire « Mes niveaux » : dans le jeu, mode Histoire, chapitre 1 = votre 1er niveau, chapitre 2 = le 2e…"),
            list,
            Ui.Row(Ui.Button("➕ Créer un niveau", (_, _) => StartEdit(new CustomLevel
            {
                Name = NewName(),
                Stages = { _bases.First().Path },
            }, true), big: true))), Ui.Res("Orange")));

        _editor = new StackPanel();
        _root.Children.Add(_editor);
        if (_edit != null) DrawEditor();
    }

    private static string BossLabel(string path) => LevelBuilder.Bosses.FirstOrDefault(b => b.Path == path).Label ?? path;

    private int Estimate(CustomLevel lv) => lv.Stages.Sum(p => Base(p)?.Estimate(lv.EnemyFactor) ?? 0);

    private string NewName()
    {
        var names = Services.Studio!.State.Levels.Select(l => l.Name).ToHashSet();
        for (int i = 1; ; i++) if (!names.Contains($"Mon niveau {i}")) return $"Mon niveau {i}";
    }

    private void StartEdit(CustomLevel lv, bool isNew)
    {
        _edit = lv; _isNew = isNew;
        DrawEditor();
        _editor?.BringIntoView();
    }

    private ComboBox BaseCombo(string name, string selected)
    {
        var combo = new ComboBox { Width = 460, Name = name };
        foreach (var g in _bases.GroupBy(b => b.Path.Contains("lvl_bonus") ? "Niveaux bonus (rétro)" : "Cartes de l'Histoire"))
        {
            combo.Items.Add(new ComboBoxItem { Content = "— " + g.Key + " —", IsEnabled = false, FontWeight = FontWeights.Bold });
            foreach (var b in g)
                combo.Items.Add(new ComboBoxItem { Content = $"{b.Label}  ·  {b.Spawns + b.Placed} ennemis" + (b.HasBoss ? "  ·  👑 boss" : ""), Tag = b.Path });
        }
        combo.SelectedItem = combo.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string?)x.Tag == selected);
        return combo;
    }

    private void DrawEditor()
    {
        if (_editor == null || _edit == null) return;
        _editor.Children.Clear();
        var lv = _edit;
        var panel = Ui.Stack(Ui.Sub(_isNew ? "✨ Nouveau niveau" : $"✏️ Modifier « {lv.Name} »"));

        // Nom
        var name = new TextBox { Name = "NomNiveau", Text = lv.Name, Width = 320, FontSize = 15, Padding = new Thickness(6, 4, 6, 4) };
        name.TextChanged += (_, _) => lv.Name = name.Text.Trim();
        panel.Children.Add(Ui.Row(new TextBlock { Text = "Nom : ", FontSize = 15, VerticalAlignment = VerticalAlignment.Center }, name));

        var estimate = Ui.Text("", 15, FontWeights.SemiBold, Ui.Res("Violet"));
        void UpdateEstimate() => estimate.Text = $"👥 Environ {Estimate(lv)} ennemis au total (à l'origine : {lv.Stages.Sum(p => Base(p)?.Estimate(1) ?? 0)})";

        // 1) Étapes et fonds de carte
        var stages = Ui.Stack(Ui.Text("🗺️ Étapes et fonds de carte", 16, FontWeights.Bold),
            Ui.Muted("Chaque étape reprend la carte d'un niveau du jeu, avec son décor, son sol praticable et ses vagues. Les étapes s'enchaînent dans l'ordre."));
        for (int i = 0; i < lv.Stages.Count; i++)
        {
            int si = i;
            var combo = BaseCombo($"Etape_{i + 1}", lv.Stages[i]);
            AutomationProperties.SetName(combo, $"Fond de l'étape {i + 1}");
            combo.SelectionChanged += (_, _) => { if ((combo.SelectedItem as ComboBoxItem)?.Tag is string p) { lv.Stages[si] = p; UpdateEstimate(); } };
            var up = Ui.IconButton("\uE74A", $"Monter l'étape {i + 1}", (_, _) => { if (si > 0) { (lv.Stages[si - 1], lv.Stages[si]) = (lv.Stages[si], lv.Stages[si - 1]); DrawEditor(); } });
            var del = Ui.IconButton("\uE74D", $"Retirer l'étape {i + 1}", (_, _) =>
            {
                if (lv.Stages.Count == 1) { MainWindow.ShowWarning("Un niveau garde au moins une étape."); return; }
                lv.Stages.RemoveAt(si); DrawEditor();
            });
            stages.Children.Add(Ui.Row(new TextBlock { Text = $"Étape {i + 1}", Width = 64, VerticalAlignment = VerticalAlignment.Center, FontSize = 15 }, combo, up, del));
        }
        stages.Children.Add(Ui.Row(Ui.Button("➕ Ajouter une étape", (_, _) =>
        {
            if (lv.Stages.Count >= LevelBuilder.MaxStages) { MainWindow.ShowWarning($"Au plus {LevelBuilder.MaxStages} étapes."); return; }
            int next = _bases.FindIndex(b => b.Path == lv.Stages[^1]) + 1;
            lv.Stages.Add(_bases[Math.Min(next, _bases.Count - 1)].Path); DrawEditor();
        })));
        panel.Children.Add(Ui.Card(stages, Ui.Res("Orange")));

        // 2) Ennemis
        var original = new RadioButton { Content = "Comme à l'origine (les ennemis prévus sur chaque carte)", GroupName = "ennemis", IsChecked = lv.Enemies.Count == 0, FontSize = 14, Margin = new Thickness(0, 2, 0, 2) };
        var chosen = new RadioButton { Content = "Mes ennemis : chaque type d'ennemi de la carte devient l'un de ceux cochés", GroupName = "ennemis", IsChecked = lv.Enemies.Count > 0, FontSize = 14, Margin = new Thickness(0, 2, 0, 6) };
        AutomationProperties.SetName(original, "Ennemis d'origine");
        AutomationProperties.SetName(chosen, "Mes ennemis");
        var wrap = new StackPanel { Margin = new Thickness(6, 0, 0, 0) };
        var boxes = new List<CheckBox>();
        foreach (var g in _kinds.GroupBy(k => k.Group))
        {
            wrap.Children.Add(new TextBlock { Text = g.Key == "SOR4" ? "Ennemis de SOR4" : "Ennemis rétro (SOR1 à SOR3)", FontWeight = FontWeights.Bold, Margin = new Thickness(0, 6, 0, 2) });
            var line = new WrapPanel();
            wrap.Children.Add(line);
            foreach (var k in g)
            {
                var cb = new CheckBox { Content = k.Label, IsChecked = lv.Enemies.Contains(k.Path), Width = 170, Margin = new Thickness(0, 3, 0, 3), Tag = k.Path };
                AutomationProperties.SetName(cb, "Ennemi " + k.Label);
                cb.Checked += (_, _) => { if (!lv.Enemies.Contains(k.Path)) lv.Enemies.Add(k.Path); chosen.IsChecked = true; };
                cb.Unchecked += (_, _) => lv.Enemies.Remove(k.Path);
                line.Children.Add(cb);
                boxes.Add(cb);
            }
        }
        original.Checked += (_, _) =>
        {
            lv.Enemies.Clear();
            foreach (var cb in boxes) cb.IsChecked = false;
        };

        var factor = new Slider { Minimum = LevelBuilder.MinFactor * 100, Maximum = LevelBuilder.MaxFactor * 100, TickFrequency = 25, IsSnapToTickEnabled = true, Value = Math.Round(lv.EnemyFactor * 100), Width = 420, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(factor, "Nombre d'ennemis");
        var factorText = Ui.Text("", 15, FontWeights.SemiBold);
        void UpdateFactor() { factorText.Text = $"Nombre d'ennemis : × {lv.EnemyFactor:0.##}"; UpdateEstimate(); }
        factor.ValueChanged += (_, _) => { lv.EnemyFactor = factor.Value / 100.0; UpdateFactor(); };
        UpdateFactor();

        panel.Children.Add(Ui.Card(Ui.Stack(
            Ui.Text("👊 Ennemis", 16, FontWeights.Bold),
            original, chosen, wrap,
            factorText, factor,
            Ui.Muted("Les vagues gardent leur rythme : à × 2, chaque apparition d'ennemi est doublée ; à × 0,5, une sur deux est retirée (au moins un ennemi par vague). " +
                     "Les ennemis déjà présents sur la carte au début ne changent pas de nombre."),
            estimate), Ui.Res("Violet")));

        // 3) Boss de fin
        var boss = new ComboBox { Width = 420, Name = "BossFin", HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(boss, "Boss de fin");
        boss.Items.Add(new ComboBoxItem { Content = "Aucun changement (boss prévu sur la carte, s'il y en a un)", Tag = null });
        foreach (var b in LevelBuilder.Bosses) boss.Items.Add(new ComboBoxItem { Content = "👑 " + b.Label, Tag = b.Path });
        boss.SelectedItem = boss.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string?)x.Tag == lv.Boss) ?? boss.Items[0];
        boss.SelectionChanged += (_, _) => lv.Boss = (boss.SelectedItem as ComboBoxItem)?.Tag as string;
        panel.Children.Add(Ui.Card(Ui.Stack(
            Ui.Text("👑 Boss de fin", 16, FontWeights.Bold),
            Ui.Muted("Sur la dernière étape : si sa carte a un boss, il est remplacé par celui-ci ; sinon, le boss arrive avec la dernière vague. " +
                     "Les boss proposés sont leurs versions « Survie », faites pour combattre sur n'importe quelle carte."),
            boss), Ui.Res("Orange")));

        panel.Children.Add(Ui.Row(
            Ui.Button("💾 Enregistrer", async (_, _) => await SaveAsync(false), big: true),
            Ui.Button("▶ Enregistrer et jouer", async (_, _) => await SaveAsync(true), big: true),
            Ui.Button("✖ Fermer sans enregistrer", (_, _) => { _edit = null; _editor!.Children.Clear(); })));
        if (!_isNew) panel.Children.Add(Ui.Row(Ui.Button("🗑️ Supprimer ce niveau", async (_, _) => await DeleteAsync())));
        panel.Children.Add(Ui.Muted("🧪 À l'essai : ennemis d'un autre chapitre, nombre d'ennemis et boss ajouté n'ont pas encore été essayés en jeu."));
        _editor.Children.Add(Ui.Card(panel, Ui.Res("Violet")));
        UpdateEstimate();
    }

    private async Task SaveAsync(bool play)
    {
        var studio = Services.Studio!;
        var lv = _edit!;
        if (string.IsNullOrWhiteSpace(lv.Name)) { MainWindow.ShowWarning("Donnez un nom au niveau."); return; }
        if (studio.State.Levels.Any(l => l.Name == lv.Name && l.Id != lv.Id)) { MainWindow.ShowWarning($"Un niveau s'appelle déjà « {lv.Name} »."); return; }
        if (lv.Enemies.Count == 0 && lv.Stages.Count == 0) return;
        int idx = studio.State.Levels.FindIndex(l => l.Id == lv.Id);
        if (idx >= 0)
        {
            // Une étape retirée disparaît aussi des histoires.
            var removed = studio.State.Levels[idx].StagePaths().Except(lv.StagePaths()).ToHashSet();
            foreach (var st in studio.State.Stories) foreach (var ch in st.Chapters) ch.RemoveAll(removed.Contains);
            studio.State.Levels[idx] = lv.Clone();
        }
        else studio.State.Levels.Add(lv.Clone());
        SyncMyStory(studio);
        studio.SaveState();
        _edit = null;
        MainWindow.Instance.SetStatus($"Niveau « {lv.Name} » enregistré 💾");
        if (play) await PlayAsync(lv.Id);
        else
        {
            // Si l'histoire jouée contient ce niveau, on la remet à jour dans le jeu.
            var active = studio.State.Settings.Story;
            if (active != null && active.Chapters.Any(c => c.Any(p => lv.StagePaths().Contains(p))))
                await StoriesPage.UseStoryAsync(studio.State.Stories.FirstOrDefault(s => s.Name == active.Name));
            Refresh();
        }
    }

    /// <summary>L'histoire « Mes niveaux » : un chapitre par niveau créé, mise à jour à chaque enregistrement.</summary>
    private static CustomStory SyncMyStory(Sor4.Core.ModStudio studio)
    {
        var story = studio.State.Stories.FirstOrDefault(s => s.Name == MyStoryName);
        if (story == null) { story = new CustomStory { Name = MyStoryName }; studio.State.Stories.Add(story); }
        story.Chapters = studio.State.Levels.Select(l => l.StagePaths().ToList()).ToList();
        if (story.Chapters.Count == 0) studio.State.Stories.Remove(story);
        return story;
    }

    private async Task PlayAsync(string id)
    {
        var studio = Services.Studio!;
        var story = SyncMyStory(studio);
        studio.SaveState();
        int chapter = studio.State.Levels.FindIndex(l => l.Id == id) + 1;
        if (await StoriesPage.UseStoryAsync(story))
        {
            MainWindow.Instance.SetStatus($"Prêt ✅ : dans le jeu, mode Histoire, chapitre {chapter}.");
            if (MainWindow.Confirm($"Niveau prêt ✅\n\nDans le jeu : Histoire, puis chapitre {chapter}.\n\nLancer le jeu maintenant ?"))
                HomePage.Play();
        }
        Refresh();
    }

    private async Task DeleteAsync()
    {
        var studio = Services.Studio!;
        var lv = _edit!;
        if (!MainWindow.Confirm($"Supprimer le niveau « {lv.Name} » ?")) return;
        var paths = lv.StagePaths().ToHashSet();
        studio.State.Levels.RemoveAll(l => l.Id == lv.Id);
        foreach (var st in studio.State.Stories) foreach (var ch in st.Chapters) ch.RemoveAll(paths.Contains);
        foreach (var st in studio.State.Stories) st.Chapters.RemoveAll(c => c.Count == 0);
        studio.State.Stories.RemoveAll(s => s.Chapters.Count == 0);
        SyncMyStory(studio);
        studio.SaveState();
        var active = studio.State.Settings.Story;
        if (active != null)
            await StoriesPage.UseStoryAsync(studio.State.Stories.FirstOrDefault(s => s.Name == active.Name));
        _edit = null;
        Refresh();
    }
}
