using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shapes;
using Microsoft.Win32;
using Sor4.Core.Ai;
using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Textures;

namespace Sor4.App.Pages;

/// <summary>
/// Niveaux : créer ses propres niveaux sur une carte entièrement neuve (image dessinée par le logiciel ou la sienne),
/// avec, pour chaque étape, les ennemis (type et nombre), leur rythme d'arrivée et leur côté.
/// Les niveaux se jouent ensuite par l'histoire « Mes niveaux » : on glisse ses niveaux dans la colonne « Histoire perso »
/// (12 chapitres ; les emplacements libres gardent le chapitre d'origine du jeu), jouée par « HISTOIRE PERSO » dans le jeu.
/// </summary>
public sealed class LevelsPage : UserControl, IRefreshable, IShotStep
{
    public Task ShotAsync(string action)
    {
        var levels = Services.Studio!.State.Levels;
        if (int.TryParse(action, out int i) && i < levels.Count) { StartEdit(levels[i].Clone(), false); FillList(); }
        else if (action == "nouveau") StartEdit(NewLevel(), true);
        else if (action.StartsWith("assistant-"))   // essai de l'assistant : niveau complet sur un décor prêt à l'emploi, enregistré
        {
            Assistant.Open(new Assistant.LevelWish("Essai assistant", Assistant.MapDecor, action["assistant-".Length..], "",
                new LevelRecipe { Stops = 6, Difficulty = 2, Retro = true }, true));
            return WaitWishAsync();
        }
        return Task.CompletedTask;
    }

    private Task? _wishTask;
    private async Task WaitWishAsync()
    {
        for (int i = 0; i < 600 && _wishTask == null; i++) await Task.Delay(100);
        if (_wishTask != null) await _wishTask;
    }

    public const string MyStoryName = "🛠️ Mes niveaux";
    /// <summary>Histoire jouée après « Enregistrer et jouer » : ce seul niveau, en chapitre 1 (rapide à mettre en place).</summary>
    public const string TestStoryName = "🎮 Niveau à l'essai";

    private static CustomStory TestStory(CustomLevel lv) =>
        new() { Name = TestStoryName, Chapters = { lv.StagePaths().ToList() } };
    private readonly StackPanel _root = new();
    private List<EnemyKind> _kinds = new();
    private CustomLevel? _edit;
    private bool _isNew;
    private StackPanel? _editor;
    /// <summary>Image choisie par l'utilisateur pendant l'édition (déjà mise à la hauteur standard).</summary>
    private RgbaImage? _pickedImage;
    private RgbaImage? _previewImage;

    public LevelsPage() => Content = Ui.Scroll(_root);

    public void Refresh() => _ = BuildAsync();

    private async Task BuildAsync()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title("Niveaux 🛠️"));
        var studio = Services.Studio;
        if (studio == null) { _root.Children.Add(Ui.Empty("🔍", "Choisissez d'abord le dossier du jeu dans l'Accueil.")); return; }
        _root.Children.Add(Ui.Muted("Lecture des ennemis du jeu… ⏳"));
        try { (_, _kinds) = await Task.Run(studio.ReadLevelCatalog); }
        catch (Exception ex)
        {
            _root.Children.Clear();
            _root.Children.Add(Ui.Empty("😵", "Impossible de lire les niveaux du jeu : " + ex.Message));
            return;
        }
        _root.Children.RemoveAt(1);

        // Dossier des niveaux : relu à chaque ouverture de la page (et avec « 🔄 Actualiser »).
        var folderInfo = Ui.Stack();
        await SyncFolderAsync(studio, folderInfo, quiet: !_verbose);
        _verbose = false;

        // Liste à gauche, niveau choisi à droite : choisir un niveau ne change que la partie droite.
        _list = Ui.Stack();
        var listCard = Ui.Card(Ui.Stack(
            Ui.Sub("🗺️ Mes niveaux"),
            _list,
            Ui.Row(Ui.Button("➕ Créer un niveau", (_, _) => StartEdit(NewLevel(), true))),
            Ui.Row(Ui.Button("📥 Importer des cartes", async (_, _) => await ImportManyAsync()))), Ui.Res("Orange"));
        _editor = new StackPanel();
        _slots = Ui.Stack();
        var slotsCard = Ui.Card(Ui.Stack(
            Ui.Sub("🎮 Histoire perso"),
            Ui.Muted("Glissez ici jusqu'à 12 niveaux : un par chapitre, dans l'ordre. Les places libres gardent le chapitre d'origine du jeu."),
            _slots,
            Ui.Row(Ui.Button("🎮 Mettre dans le jeu", async (_, _) => await PutMyStoryInGameAsync()))), Ui.Res("Violet"));
        slotsCard.Margin = new Thickness(10, 0, 0, 0);
        var grid = new Grid();
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(230) });
        grid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        _editor.Margin = new Thickness(12, 0, 0, 0);
        Grid.SetColumn(slotsCard, 1);
        Grid.SetColumn(_editor, 2);
        grid.Children.Add(listCard);
        grid.Children.Add(slotsCard);
        grid.Children.Add(_editor);
        // Lâcher un chapitre sur la liste des niveaux : il sort de l'histoire perso.
        listCard.AllowDrop = true;
        listCard.DragOver += (_, e) => { e.Effects = e.Data.GetDataPresent(SlotDragFormat) ? DragDropEffects.Move : DragDropEffects.None; e.Handled = true; };
        listCard.Drop += async (_, e) =>
        {
            if (e.Data.GetData(SlotDragFormat) is not string id) return;
            e.Handled = true;
            await ChangeSlotsAsync(slots => MyStorySlots.Remove(slots, id), $"« {LevelName(id)} » retiré de l'histoire perso.");
        };
        Assistant.LevelWish? wish = Assistant.TakeLevel();
        if (wish != null)
        {
            var lv = NewLevel();
            if (wish.Name.Length > 0) lv.Name = wish.Name;
            for (int i = 2; studio.State.Levels.Any(l => l.Name == lv.Name); i++) lv.Name = $"{wish.Name} {i}";
            wish.Recipe.ApplyEnemies(lv.Map!, _kinds, new Random());
            ResizeStops(lv.Map!, lv.Map!.Stops.Count);
            if (wish.Scene.Length > 0) lv.Map!.Prompt = wish.Scene;
            _edit = lv; _isNew = true;
            _editSnapshot = null; _imageAtStart = null;
        }

        _root.Children.Add(Ui.Muted("Un niveau se joue sur une carte entièrement neuve : son image, son sol et ses étapes. À chaque étape, la caméra s'arrête et les ennemis " +
                                    "de votre choix arrivent ; quand ils sont tous battus, « GO » et on avance. Glissez vos niveaux dans la colonne « 🎮 Histoire perso » (12 chapitres) : dans le jeu, « HISTOIRE PERSO » les enchaîne et « NIVEAUX PERSO » permet d'en choisir un. " +
                                    "« ▶ Enregistrer et jouer » essaie un seul niveau (chapitre 1 de « HISTOIRE PERSO »). « 📥 Importer des cartes » crée d'un coup un niveau par image."));
        _root.Children.Add(Ui.Tabs("niveaux",
            ("🗺️ Mes niveaux", grid),
            ("📁 Dossier des niveaux", FolderCard(studio, folderInfo))));
        if (folderInfo.Children.Count > 0 && rootInfoVisible(folderInfo)) _root.Children.Insert(2, Ui.Card(Ui.Stack(Ui.Sub("📁 Dossier des niveaux"), Ui.Stack(CopyInfo(folderInfo))), Ui.Res("J1")));
        FillList();
        if (_edit != null) DrawEditor(); else ShowNothing();
        if (wish != null) Dispatcher.BeginInvoke(() => _wishTask = FinishWishAsync(wish), System.Windows.Threading.DispatcherPriority.Background);
    }

    private static bool rootInfoVisible(StackPanel info) => info.Children.OfType<TextBlock>().Any(t => !t.Text.StartsWith("✅"));
    private static UIElement[] CopyInfo(StackPanel info) =>
        info.Children.OfType<TextBlock>().Select(t => (UIElement)Ui.Text(t.Text, 12.5, t.FontWeight, t.Foreground)).ToArray();

    private StackPanel? _list, _slots;
    private const string SlotDragFormat = "Sor4.MyStorySlot";

    private static void ResizeStops(NewMapSpec spec, int count)
    {
        count = Math.Clamp(count, 1, NewMapBuilder.MaxStops);
        while (spec.Stops.Count > count) spec.Stops.RemoveAt(spec.Stops.Count - 1);
        while (spec.Stops.Count < count) spec.Stops.Add(spec.Stops[^1].Clone());
        spec.WidthPx = NewMapBuilder.WidthFor(spec.Stops.Count);
        NewMapBuilder.Spread(spec);
    }

    /// <summary>Liste des niveaux (à gauche). Le niveau ouvert est surligné.</summary>
    private void FillList()
    {
        if (_list == null) return;
        _list.Children.Clear();
        var studio = Services.Studio!;
        if (studio.State.Levels.Count == 0)
            _list.Children.Add(Ui.Muted("Aucun niveau pour l'instant. Cliquez sur « ➕ Créer un niveau » !"));
        string group = "lv" + _list.GetHashCode();
        var active = studio.State.Settings.Story;
        var slots = MyStorySlots.Normalize(studio.State.MyStoryIds, studio.State.Levels);
        // N° = chapitre de l'histoire perso (colonne « 🎮 Histoire perso »).
        var mineNo = slots.Select((id, i) => (id, i)).ToDictionary(x => x.id, x => x.i + 1);
        var activeNo = active != null ? LevelOrder.ChapterNumbers(studio.State.Levels, active.Chapters) : new();
        for (int n = 0; n < studio.State.Levels.Count; n++)
        {
            var lv = studio.State.Levels[n];
            string sub = lv.Map != null ? $"{lv.Map.Stops.Count} étape(s) · {lv.Map.Stops.Sum(s => s.Total)} ennemis" : "ancien format";
            if (lv.Map != null && _missing.Contains(lv.Id)) sub += " · 📁❓";
            bool inMine = mineNo.TryGetValue(lv.Id, out int chapter);
            if (active != null && activeNo.TryGetValue(lv.Id, out int playing) && (active.Name != MyStoryName))
                sub += $" · 🎮 dans le jeu : chapitre {playing}" + (active.Name == TestStoryName ? "" : $" de « {active.Name} »");
            else if (active?.Name == MyStoryName && inMine)
                sub += " · 🎮 dans le jeu";
            string no = inMine ? $"🎮 Chapitre {chapter}" : $"N° {n + 1}";
            var row = new RadioButton
            {
                Style = Ui.Style("Ligne"), GroupName = group,
                Content = Ui.Stack(Ui.Text($"{no} · 🗺️ {lv.Name}", 13, FontWeights.SemiBold), Ui.Text(sub, 11.5, FontWeights.Normal, Ui.Res("Texte2"))),
                IsChecked = _edit != null && !_isNew && _edit.Id == lv.Id,
            };
            AutomationProperties.SetName(row, $"{no} {lv.Name}");
            var level = lv;
            int index = n;
            row.ToolTip = "Cliquez pour ouvrir ce niveau. Glissez-le dans la colonne « 🎮 Histoire perso » pour en faire un chapitre, ou plus haut / plus bas pour ranger la liste.";
            // Glisser-déposer : on attrape une ligne et on la lâche sur une autre ; les N° se recalculent.
            row.AllowDrop = true;
            row.PreviewMouseLeftButtonDown += (_, e) => _dragStart = e.GetPosition(_list);
            row.PreviewMouseMove += (_, e) =>
            {
                if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed || _dragStart == null) return;
                var d = e.GetPosition(_list) - _dragStart.Value;
                if (Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance && Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance) return;
                _dragStart = null;
                row.Opacity = 0.5;
                // Ligne cochée parmi d'autres : on emporte tous les niveaux cochés, dans l'ordre de la liste.
                var data = new DataObject(LevelDragFormat, level.Id);
                if (_selected.Contains(level.Id) && _selected.Count > 1)
                    data.SetData(LevelsDragFormat, string.Join("\n", studio.State.Levels.Where(l => _selected.Contains(l.Id)).Select(l => l.Id)));
                DragDrop.DoDragDrop(row, data, DragDropEffects.Move);
                row.Opacity = 1;
            };
            row.PreviewMouseLeftButtonUp += (_, _) => _dragStart = null;
            row.DragOver += (_, e) =>
            {
                if (e.Data.GetDataPresent(SlotDragFormat)) return;   // chapitre lâché sur la liste : géré par la carte
                if (e.Data.GetDataPresent(LevelsDragFormat)) { e.Effects = DragDropEffects.None; e.Handled = true; return; }   // plusieurs : seulement vers l'histoire perso
                e.Effects = e.Data.GetDataPresent(LevelDragFormat) ? DragDropEffects.Move : DragDropEffects.None;
                if (e.Effects != DragDropEffects.None)
                    row.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0x9B, 0x59, 0xF6), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.9 };
                e.Handled = true;
            };
            row.DragLeave += (_, _) => row.Effect = null;
            row.Drop += (_, e) =>
            {
                row.Effect = null;
                if (e.Data.GetDataPresent(SlotDragFormat) || e.Data.GetDataPresent(LevelsDragFormat)) return;
                e.Handled = true;
                if (e.Data.GetData(LevelDragFormat) is not string id) return;
                var levels = studio.State.Levels;
                int from = levels.FindIndex(l => l.Id == id);
                if (!LevelOrder.Move(levels, from, index)) return;
                studio.SaveState();
                FillList();
                MainWindow.Instance.SetStatus($"↕️ « {levels[index].Name} » rangé en N° {index + 1} de la liste (les chapitres de l'histoire perso ne changent pas).");
            };
            row.Checked += (_, _) =>
            {
                if (_edit?.Id == level.Id) return;
                // Changements en cours gardés si l'on renonce : la liste revient sur le niveau ouvert.
                if (!MayLeaveEdit()) { Dispatcher.BeginInvoke(new Action(FillList)); return; }
                StartEdit(level.Clone(), false);
            };
            // Case à cocher à gauche de la ligne : pour supprimer plusieurs niveaux d'un coup.
            var pick = new CheckBox
            {
                IsChecked = _selected.Contains(level.Id), VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 4, 0),
                ToolTip = "Cocher pour agir sur plusieurs niveaux : les glisser ensemble dans « 🎮 Histoire perso », les analyser ou les supprimer (boutons sous la liste).",
            };
            AutomationProperties.SetName(pick, $"Cocher le niveau {n + 1} {lv.Name}");
            pick.Checked += (_, _) => { _selected.Add(level.Id); UpdateBulkBar(); };
            pick.Unchecked += (_, _) => { _selected.Remove(level.Id); UpdateBulkBar(); };
            var line = new DockPanel();
            DockPanel.SetDock(pick, Dock.Left);
            line.Children.Add(pick);
            line.Children.Add(row);
            _list.Children.Add(line);
        }
        _selected.IntersectWith(studio.State.Levels.Select(l => l.Id));
        if (studio.State.Levels.Count > 0)
        {
            _bulkAll = Ui.Button("☑️ Tout cocher", (_, _) =>
            {
                var all = studio.State.Levels.Select(l => l.Id).ToList();
                if (all.All(_selected.Contains)) _selected.Clear(); else _selected.UnionWith(all);
                FillList();
            });
            _bulkDelete = Ui.Button("🗑️ Supprimer les cochés", async (_, _) => await DeleteManyAsync());
            _bulkStory = Ui.Button("🎮 Cochés ➜ histoire perso", async (_, _) => await AddCheckedToStoryAsync());
            _bulkAnalyze = Ui.Button("🔍 Analyser les cochés", async (_, _) => await AnalyzeCheckedAsync());
            _bulkStory.ToolTip = "Ajoute les niveaux cochés aux places libres de « 🎮 Histoire perso », dans l'ordre de la liste. Vous pouvez aussi glisser une ligne cochée : tous les cochés suivent.";
            _bulkAnalyze.ToolTip = "Regarde le décor de chaque niveau coché et ajoute ambiance, flammes (supports dessinés) et événements seulement s'il s'y prête.";
            AutomationProperties.SetName(_bulkAll, "Tout cocher ou tout décocher");
            AutomationProperties.SetName(_bulkDelete, "Supprimer les niveaux cochés");
            AutomationProperties.SetName(_bulkStory, "Mettre les niveaux cochés dans l'histoire perso");
            AutomationProperties.SetName(_bulkAnalyze, "Analyser les niveaux cochés");
            // Un bouton par ligne : la colonne est étroite (les textes coupés gênaient).
            _list.Children.Add(Ui.Row(_bulkAll));
            _list.Children.Add(Ui.Row(_bulkStory));
            _list.Children.Add(Ui.Row(_bulkAnalyze));
            _list.Children.Add(Ui.Row(_bulkDelete));
            UpdateBulkBar();
        }
        FillSlots();
    }

    private static string LevelName(string id) => Services.Studio!.State.Levels.FirstOrDefault(l => l.Id == id)?.Name ?? "?";

    /// <summary>Colonne « 🎮 Histoire perso » : 12 emplacements ; on y glisse des niveaux, on les échange, on les retire.</summary>
    private void FillSlots()
    {
        if (_slots == null) return;
        _slots.Children.Clear();
        var studio = Services.Studio!;
        var slots = MyStorySlots.Normalize(studio.State.MyStoryIds, studio.State.Levels);
        bool inGame = studio.State.Settings.Story?.Name == MyStoryName;
        _slots.Children.Add(Ui.Text(inGame ? "✅ C'est l'histoire perso du jeu." : $"{slots.Count} / {MyStorySlots.Count} niveaux choisis",
            12, FontWeights.SemiBold, Ui.Res(inGame ? "J3" : "Texte2")));
        string[] colors = { "J1", "J2", "J3", "J4" };
        for (int i = 0; i < MyStorySlots.Count; i++)
        {
            int slot = i;
            string? id = i < slots.Count ? slots[i] : null;
            var lv = id != null ? studio.State.Levels.FirstOrDefault(l => l.Id == id) : null;
            string origin = StoryCampaign.ChapterName(i);
            var badge = new Border
            {
                Width = 26, Height = 26, CornerRadius = new CornerRadius(13), Margin = new Thickness(0, 0, 8, 0),
                Background = lv != null ? Ui.Res(colors[i % 4]) : Ui.Res("Texte2"), Opacity = lv != null ? 1 : 0.45,
                Child = new TextBlock { Text = (i + 1).ToString(), FontWeight = FontWeights.Bold, Foreground = Brushes.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
            };
            var label = lv != null
                ? Ui.Stack(Ui.Text("🗺️ " + lv.Name, 12.5, FontWeights.SemiBold), Ui.Text("glisser pour déplacer · ✖ pour retirer", 10.5, FontWeights.Normal, Ui.Res("Texte2")))
                : Ui.Stack(Ui.Text("➕ Déposez un niveau", 12, FontWeights.Normal, Ui.Res("Texte2")), Ui.Text("sinon : 📕 " + origin + " (jeu d'origine)", 10.5, FontWeights.Normal, Ui.Res("Texte2")));
            var line = new DockPanel { LastChildFill = true };
            DockPanel.SetDock(badge, Dock.Left);
            line.Children.Add(badge);
            if (lv != null)
            {
                var remove = new Button { Content = "✖", Style = Ui.Style("Bouton"), Padding = new Thickness(6, 0, 6, 0), Margin = new Thickness(4, 0, 0, 0), ToolTip = "Retirer de l'histoire perso" };
                AutomationProperties.SetName(remove, $"Retirer le chapitre {i + 1} {lv.Name}");
                remove.Click += async (_, _) => await ChangeSlotsAsync(s => MyStorySlots.Remove(s, id!), $"« {lv.Name} » retiré de l'histoire perso.");
                DockPanel.SetDock(remove, Dock.Right);
                line.Children.Add(remove);
            }
            line.Children.Add(label);
            var cell = new Border
            {
                Child = line, Padding = new Thickness(6, 4, 6, 4), Margin = new Thickness(0, 3, 0, 0), CornerRadius = new CornerRadius(8),
                BorderThickness = new Thickness(1.5), BorderBrush = lv != null ? Ui.Res(colors[i % 4]) : Ui.Res("Texte2"),
                Background = Brushes.Transparent, AllowDrop = true, Cursor = lv != null ? System.Windows.Input.Cursors.SizeAll : null,
            };
            if (lv == null) cell.BorderBrush = new SolidColorBrush(Color.FromArgb(0x60, 0x9B, 0x9B, 0xB0));
            AutomationProperties.SetName(cell, lv != null ? $"Chapitre {i + 1} : {lv.Name}" : $"Chapitre {i + 1} libre : {origin} d'origine");
            Point? start = null;
            if (lv != null)
            {
                cell.PreviewMouseLeftButtonDown += (_, e) => { if (e.OriginalSource is not DependencyObject d || FindButton(d) == null) start = e.GetPosition(_slots); };
                cell.PreviewMouseLeftButtonUp += (_, _) => start = null;
                cell.PreviewMouseMove += (_, e) =>
                {
                    if (e.LeftButton != System.Windows.Input.MouseButtonState.Pressed || start == null) return;
                    var d = e.GetPosition(_slots) - start.Value;
                    if (Math.Abs(d.Y) < SystemParameters.MinimumVerticalDragDistance && Math.Abs(d.X) < SystemParameters.MinimumHorizontalDragDistance) return;
                    start = null;
                    cell.Opacity = 0.5;
                    DragDrop.DoDragDrop(cell, new DataObject(SlotDragFormat, id!), DragDropEffects.Move);
                    cell.Opacity = 1;
                };
            }
            cell.DragOver += (_, e) =>
            {
                bool ok = e.Data.GetDataPresent(LevelDragFormat) || e.Data.GetDataPresent(SlotDragFormat) || e.Data.GetDataPresent(LevelsDragFormat);
                e.Effects = ok ? DragDropEffects.Move : DragDropEffects.None;
                if (ok) cell.Effect = new System.Windows.Media.Effects.DropShadowEffect { Color = Color.FromRgb(0x9B, 0x59, 0xF6), BlurRadius = 14, ShadowDepth = 0, Opacity = 0.9 };
                e.Handled = true;
            };
            cell.DragLeave += (_, _) => cell.Effect = null;
            cell.Drop += async (_, e) =>
            {
                cell.Effect = null;
                e.Handled = true;
                if (e.Data.GetData(LevelsDragFormat) is string many)
                {
                    var ids = many.Split('\n', StringSplitOptions.RemoveEmptyEntries);
                    int placed = 0;
                    await ChangeSlotsAsync(s => (placed = MyStorySlots.PlaceMany(s, ids, slot)) > 0, null);
                    MainWindow.Instance.SetStatus(placed == ids.Length ? $"🎮 {placed} niveaux placés à partir du chapitre {slot + 1}."
                        : $"🎮 {placed} niveau(x) placé(s) sur {ids.Length} : l'histoire perso s'arrête au chapitre {MyStorySlots.Count}.");
                    return;
                }
                string? dropped = e.Data.GetData(SlotDragFormat) as string ?? e.Data.GetData(LevelDragFormat) as string;
                if (dropped == null) return;
                var cur = MyStorySlots.Normalize(studio.State.MyStoryIds, studio.State.Levels);
                if (!cur.Contains(dropped) && slot >= cur.Count && cur.Count >= MyStorySlots.Count) return;
                await ChangeSlotsAsync(s => MyStorySlots.Place(s, dropped, slot), null, dropped);
            };
            _slots.Children.Add(cell);
        }
    }

    private static Button? FindButton(DependencyObject d)
    {
        for (var x = d; x != null; x = VisualTreeHelper.GetParent(x) ?? LogicalTreeHelper.GetParent(x)) if (x is Button b) return b;
        return null;
    }

    /// <summary>Modifie la colonne « Histoire perso », enregistre, et met à jour le jeu si c'est son histoire perso.</summary>
    private async Task ChangeSlotsAsync(Func<List<string>, bool> change, string? status, string? movedId = null)
    {
        var studio = Services.Studio!;
        var slots = MyStorySlots.Normalize(studio.State.MyStoryIds, studio.State.Levels);
        if (!change(slots)) return;
        studio.State.MyStoryIds = slots;
        var mine = SyncMyStory(studio);
        studio.SaveState();
        FillList();
        if (movedId != null)
        {
            int ch = slots.IndexOf(movedId) + 1;
            status = ch > 0 ? $"🎮 « {LevelName(movedId)} » est maintenant le chapitre {ch} de l'histoire perso." : status;
        }
        if (status != null) MainWindow.Instance.SetStatus(status);
        if (studio.State.Settings.Story?.Name == MyStoryName && mine.Chapters.Count > 0) { await StoriesPage.UseStoryAsync(mine); FillSlots(); }
    }

    /// <summary>Met « Mes niveaux » (colonne « Histoire perso ») dans le jeu, complétée par les chapitres d'origine.</summary>
    private async Task PutMyStoryInGameAsync()
    {
        var studio = Services.Studio!;
        var mine = SyncMyStory(studio);
        studio.SaveState();
        if (mine.Chapters.Count == 0) { MainWindow.ShowInfo("Glissez d'abord au moins un niveau dans la colonne « 🎮 Histoire perso »."); return; }
        if (!await StoriesPage.UseStoryAsync(mine)) return;
        Refresh();
        if (MainWindow.Confirm($"Histoire perso prête ✅ : {mine.Chapters.Count} chapitre(s) à vous" + (mine.Chapters.Count < 12 ? $", puis les chapitres d'origine {mine.Chapters.Count + 1} à 12" : "") +
                               ".\n\nDans le jeu : « HISTOIRE PERSO » pour tout enchaîner, « NIVEAUX PERSO » pour choisir un chapitre.\n\nLancer le jeu maintenant ?"))
            HomePage.Play();
    }

    /// <summary>Niveaux cochés dans la liste (par identifiant), gardés quand la liste est redessinée.</summary>
    private readonly HashSet<string> _selected = new();
    private Button? _bulkAll, _bulkDelete, _bulkStory, _bulkAnalyze;
    private const string LevelsDragFormat = "Sor4.Levels";

    private void UpdateBulkBar()
    {
        var levels = Services.Studio?.State.Levels;
        if (levels == null || _bulkDelete == null || _bulkAll == null) return;
        int n = _selected.Count;
        _bulkDelete.IsEnabled = n > 0;
        _bulkDelete.Content = n > 0 ? $"🗑️ Supprimer les cochés ({n})" : "🗑️ Supprimer les cochés";
        if (_bulkStory != null) { _bulkStory.IsEnabled = n > 0; _bulkStory.Content = n > 0 ? $"🎮 Cochés ➜ histoire perso ({n})" : "🎮 Cochés ➜ histoire perso"; }
        if (_bulkAnalyze != null) { _bulkAnalyze.IsEnabled = n > 0; _bulkAnalyze.Content = n > 0 ? $"🔍 Analyser les cochés ({n})" : "🔍 Analyser les cochés"; }
        _bulkAll.Content = levels.Count > 0 && levels.All(l => _selected.Contains(l.Id)) ? "⬜ Tout décocher" : "☑️ Tout cocher";
    }

    /// <summary>Niveaux cochés (dans l'ordre de la liste) ajoutés aux places libres de l'histoire perso.</summary>
    private async Task AddCheckedToStoryAsync()
    {
        var studio = Services.Studio!;
        var ids = studio.State.Levels.Where(l => _selected.Contains(l.Id)).Select(l => l.Id).ToList();
        var cur = MyStorySlots.Normalize(studio.State.MyStoryIds, studio.State.Levels);
        var toAdd = ids.Where(id => !cur.Contains(id)).ToList();
        if (toAdd.Count == 0) { MainWindow.ShowInfo("Les niveaux cochés sont déjà dans « 🎮 Histoire perso »."); return; }
        int room = MyStorySlots.Count - cur.Count;
        if (room == 0)
        {
            MainWindow.ShowInfo($"« 🎮 Histoire perso » est pleine (12 chapitres). Retirez des chapitres (✖), ou glissez une ligne cochée sur un chapitre : " +
                                "les niveaux cochés prennent alors la place des chapitres à partir de celui-ci.");
            return;
        }
        int added = 0;
        await ChangeSlotsAsync(s => { foreach (var id in toAdd) if (MyStorySlots.AddIfRoom(s, id)) added++; return added > 0; }, null);
        MainWindow.Instance.SetStatus($"🎮 {added} niveau(x) ajouté(s) à l'histoire perso" + (added < toAdd.Count ? $" ; {toAdd.Count - added} n'ont pas trouvé de place (12 chapitres au plus)." : "."));
    }

    /// <summary>
    /// Analyse des décors : l'IA de conception regarde l'image si elle le peut, sinon le nom du lieu sert.
    /// Après une erreur de l'IA, les images suivantes sont analysées sans elle (un seul message).
    /// </summary>
    private sealed class DecorAnalyzer
    {
        private AiClient? _ai;
        public string? AiError { get; private set; }
        public int ByAi, ByName;
        public DecorAnalyzer() { try { var c = AiKeyStore.Client(); if (c.CanSee) _ai = c; } catch (Exception) { } }
        public bool UsesAi => _ai != null;

        public async Task<MapAnalysis> AnalyzeAsync(RgbaImage img, string file, string scene, int stops)
        {
            if (_ai != null)
            {
                try
                {
                    int h = Math.Clamp((int)(2400.0 * img.Height / Math.Max(1, img.Width)), 120, 320);
                    var small = await Task.Run(() => TextureCodec.EncodePng(MapImage.FitHeight(img, h, 1, 2400)));
                    var (sys, prompt) = MapAnalyzer.VisionPrompt(file);
                    var a = MapAnalyzer.Parse(await _ai.SeeAsync(sys, prompt, small), scene, stops);
                    if (a != null) { ByAi++; return a; }
                }
                catch (AiException ex) { AiError = ex.Message; _ai = null; }
            }
            ByName++;
            return MapAnalyzer.FromScene(scene, stops);
        }

        public string Explain() => (ByAi > 0 ? $"🧠 {ByAi} décor(s) regardé(s) par l'IA. " : "") +
                                   (ByName > 0 ? $"🏷️ {ByName} analysé(s) d'après le nom du lieu (sans IA qui regarde les images, rien n'est ajouté au hasard). " : "") +
                                   (AiError != null ? $"\n😕 L'IA n'a pas pu regarder les images : {AiError}" : "");
    }

    private static string AnalyzerIntro(DecorAnalyzer an) => an.UsesAi
        ? "🧠 L'IA de conception regarde chaque image et choisit ce qui va avec le décor."
        : "🏷️ Aucune IA réglée ne regarde les images : l'analyse se fait d'après le nom du lieu (« egouts » ➜ torches, « prison » ➜ grille…). " +
          "Pour une vraie analyse de l'image : Réglages ➜ Intelligence artificielle (Claude, OpenAI, Gemini ou IA locale qui voit les images).";

    /// <summary>Analyse les niveaux cochés et leur ajoute ambiance, flammes et événements si le décor s'y prête.</summary>
    private async Task AnalyzeCheckedAsync()
    {
        var studio = Services.Studio!;
        if (!MayLeaveEdit()) return;
        var levels = studio.State.Levels.Where(l => _selected.Contains(l.Id) && l.Map != null).ToList();
        if (levels.Count == 0) return;
        var an = new DecorAnalyzer();
        if (!MainWindow.Confirm($"🔍 Analyser {levels.Count} niveau(x) ?\n\n{AnalyzerIntro(an)}\n\nAmbiance, flammes (avec supports dessinés par le logiciel) et événements sont " +
                                "ajoutés seulement si le décor s'y prête ; ces choix remplacent ceux déjà faits pour ces niveaux. Les ennemis ne changent pas.")) return;
        var lib = studio.LevelLibrary;
        var lines = new List<string>();
        var rnd = new Random();
        await MainWindow.Instance.RunBusy($"🔍 Analyse de {levels.Count} niveau(x)…", async prog =>
        {
            for (int k = 0; k < levels.Count; k++)
            {
                var lv = levels[k];
                MainWindow.Instance.SetBusyText($"🔍 Niveau {k + 1} sur {levels.Count} : {lv.Name}…");
                prog.Report(k / (double)levels.Count);
                try
                {
                    string file = System.IO.Path.Combine(lib.FolderOf(lv), LevelLibrary.ImageFile);
                    string scene = string.IsNullOrWhiteSpace(lv.Map!.Prompt) || lv.Map.Prompt == lv.Name ? MapAnalyzer.SceneFromFileName(lv.Name) : lv.Map.Prompt;
                    MapAnalysis a;
                    if (lv.Map.Source == NewMapSpec.SourceImage && System.IO.File.Exists(file))
                        a = await an.AnalyzeAsync(await Task.Run(() => ReadImage(file)), file, scene, lv.Map.Stops.Count);
                    else { an.ByName++; a = MapAnalyzer.FromScene(scene, lv.Map.Stops.Count); }
                    MapAnalyzer.Apply(lv.Map, a, rnd);
                    await Task.Run(() => lib.Save(lv, null));
                    lines.Add($"• {lv.Name} : {a.Summary()}" + (a.Why.Length > 0 ? $" — {a.Why}" : ""));
                }
                catch (Exception ex) { lines.Add($"• {lv.Name} : 😕 {ex.Message}"); }
            }
        }, "🔍");
        studio.SaveState();
        if (_edit != null && levels.FirstOrDefault(l => l.Id == _edit.Id) is { } open) StartEdit(open.Clone(), false);
        FillList();
        var mine = SyncMyStory(studio);
        if (studio.State.Settings.Story?.Name == MyStoryName && mine.Chapters.Count > 0 && levels.Any(l => studio.State.MyStoryIds?.Contains(l.Id) == true))
        { studio.SaveState(); await StoriesPage.UseStoryAsync(mine); FillSlots(); }
        MainWindow.ShowInfo($"🔍 Analyse terminée.\n{an.Explain()}\n\n" + string.Join("\n", lines.Take(15)) + (lines.Count > 15 ? $"\n… et {lines.Count - 15} autre(s)." : "") +
                            "\n\nTout reste modifiable dans l'éditeur du niveau (partie « Animations »).");
    }

    private async Task DeleteManyAsync()
    {
        var studio = Services.Studio!;
        var doomed = studio.State.Levels.Where(l => _selected.Contains(l.Id)).ToList();
        if (doomed.Count == 0) return;
        string names = string.Join("\n", doomed.Take(12).Select(l => "• " + l.Name)) + (doomed.Count > 12 ? $"\n… et {doomed.Count - 12} autre(s)" : "");
        if (!MainWindow.Confirm($"Supprimer {doomed.Count} niveau(x) ?\n\n{names}\n\nIls sont retirés des histoires qui les utilisent ; leurs dossiers vont dans « _corbeille », d'où on peut encore les récupérer."))
            return;
        await DeleteLevelsAsync(doomed);
        MainWindow.Instance.SetStatus($"🗑️ {doomed.Count} niveau(x) supprimé(s).");
    }

    private const string LevelDragFormat = "Sor4ModStudio.Niveau";
    private Point? _dragStart;

    private void ShowNothing()
    {
        _editor?.Children.Clear();
        _editor?.Children.Add(Ui.Card(Ui.Empty("👈", "Choisissez un niveau dans la liste pour voir et régler ses étapes, ou créez-en un nouveau."), Ui.Res("Violet")));
    }

    private HashSet<string> _missing = new();

    /// <summary>Relit le dossier des niveaux et affiche ce qui a changé dans <paramref name="info"/>.</summary>
    private async Task SyncFolderAsync(Sor4.Core.ModStudio studio, StackPanel info, bool quiet)
    {
        info.Children.Clear();
        try
        {
            var taken = studio.State.Levels.Select(l => l.Name).ToHashSet();
            var (rep, missing) = await Task.Run(() => studio.SyncLevelsFolder(ReadImage, (name, width) =>
            {
                var lv = NewLevel();
                string n = name;
                for (int i = 2; taken.Contains(n); i++) n = $"{name} {i}";
                taken.Add(n);
                lv.Name = n;
                lv.Map!.WidthPx = width;
                NewMapBuilder.Spread(lv.Map);
                return lv;
            }));
            _missing = missing.Select(l => l.Id).ToHashSet();
            if (rep.Imported.Count > 0)
            {
                SyncMyStory(studio); studio.SaveState();
                info.Children.Add(Ui.Text("🆕 Nouveaux niveaux créés depuis vos images : " + string.Join(", ", rep.Imported.Select(l => "« " + l.Name + " »")) +
                                          ". Ils ont 5 étapes de base : cliquez sur leur nom dans la liste « 🗺️ Mes niveaux » pour régler les ennemis et le sol.", 13, FontWeights.SemiBold, Ui.Res("J3")));
            }
            foreach (var w in rep.Waiting) info.Children.Add(Ui.Muted($"⏳ « {w} » : sous-dossier vide. Déposez-y une ou plusieurs images (PNG, JPEG), puis 🔄 Actualiser."));
            foreach (var p in rep.Problems) info.Children.Add(Ui.Text("⚠️ " + p, 13, FontWeights.Normal, Ui.Res("Rouge")));
            foreach (var m in missing) info.Children.Add(Ui.Text($"📁❓ « {m.Name} » : son dossier n'est plus dans le dossier des niveaux. Remettez-le, ou supprimez le niveau.", 13, FontWeights.Normal, Ui.Res("J4")));
            if (!quiet && info.Children.Count == 0) info.Children.Add(Ui.Muted($"✅ Dossier relu : {rep.Found.Count} niveau(x), rien de nouveau."));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            info.Children.Add(Ui.Text("⚠️ Dossier des niveaux illisible : " + ex.Message, 13, FontWeights.Normal, Ui.Res("Rouge")));
        }
    }

    private UIElement FolderCard(Sor4.Core.ModStudio studio, StackPanel info)
    {
        string root = studio.LevelsFolder;
        var name = new TextBox { Width = 260, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        AutomationProperties.SetName(name, "Nom du nouveau sous-dossier");
        var add = Ui.Button("➕ Nouveau sous-dossier", (_, _) =>
        {
            string n = name.Text.Trim();
            if (n.Length == 0) { MainWindow.ShowWarning("Donnez un nom au sous-dossier (ce sera le nom du niveau)."); return; }
            try
            {
                string dir = studio.LevelLibrary.CreateFolder(n);
                OpenFolder(dir);
                MainWindow.ShowInfo($"📁 Sous-dossier « {System.IO.Path.GetFileName(dir)} » créé.\n\nDéposez-y une ou plusieurs images de décor (elles seront mises bout à bout, dans l'ordre de leur nom), puis cliquez sur « 🔄 Actualiser ».");
                Refresh();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { MainWindow.ShowWarning(ex.Message); }
        });
        var refresh = Ui.Button("🔄 Actualiser", (_, _) => { _verbose = true; Refresh(); });
        var open = Ui.Button("📂 Ouvrir le dossier", (_, _) => { System.IO.Directory.CreateDirectory(root); OpenFolder(root); });
        AutomationProperties.SetName(refresh, "Actualiser le dossier des niveaux");
        AutomationProperties.SetName(add, "Nouveau sous-dossier");
        return Ui.Card(Ui.Stack(
            Ui.Sub("📁 Dossier des niveaux"),
            Ui.Muted("Chaque niveau a son sous-dossier, avec son image (fond.png) et ses réglages (niveau.json). Un sous-dossier qui ne contient que des images devient un nouveau niveau : " +
                     "ses images sont mises bout à bout, dans l'ordre de leur nom. Les niveaux supprimés vont dans « _corbeille ». Dossier modifiable dans Réglages ➜ 📁 Dossiers et sauvegardes."),
            Ui.Text("📍 " + root, 13, FontWeights.SemiBold),
            Ui.Row(open, refresh),
            Ui.Row(name, add),
            info), Ui.Res("J1"));
    }

    private bool _verbose;

    internal static void OpenFolder(string dir)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { MainWindow.ShowWarning(ex.Message); }
    }

    private IReadOnlyList<string> DefaultEnemies()
    {
        var wanted = new[] { "/chrsor4_l0_galsia", "/chrsor4_l0_donovan", "/chrsor4_l0_signal" };
        var found = wanted.Select(w => _kinds.FirstOrDefault(k => k.Path.EndsWith(w, StringComparison.Ordinal))?.Path).OfType<string>().ToList();
        if (found.Count == 0) found = _kinds.Take(3).Select(k => k.Path).ToList();
        return found;
    }

    private CustomLevel NewLevel()
    {
        var spec = new NewMapSpec();
        int[] presets = { 0, 1, 1, 2, 2 };   // 5 étapes, de plus en plus dures (comme un niveau du jeu)
        for (int i = 0; i < presets.Length; i++)
        {
            var stop = new MapStop();
            NewMapBuilder.ApplyPreset(stop, presets[i], DefaultEnemies());
            spec.Stops.Add(stop);
        }
        spec.WidthPx = NewMapBuilder.WidthFor(spec.Stops.Count);
        spec.HeightPx = MapImage.StandardHeight;
        NewMapBuilder.Spread(spec);
        return new CustomLevel { Name = NewName(), Map = spec };
    }

    /// <summary>
    /// Import en masse : chaque image choisie devient un niveau (nom du fichier, étapes tirées au hasard, de plus
    /// en plus dures, adversaire de fin) ; on peut ensuite en faire une histoire d'un clic.
    /// </summary>
    private async Task ImportManyAsync()
    {
        var studio = Services.Studio!;
        var dlg = new OpenFileDialog
        {
            Title = "Choisir les images des cartes (plusieurs à la fois : Ctrl ou Maj + clic)",
            Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp", Multiselect = true,
        };
        if (dlg.ShowDialog() != true || dlg.FileNames.Length == 0) return;
        var files = dlg.FileNames.OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToList();
        var an = new DecorAnalyzer();
        bool analyze = MainWindow.Confirm($"🔍 Analyser les {files.Count} carte(s) pendant l'import ?\n\n{AnalyzerIntro(an)}\n\n" +
            "Oui : ambiance (pluie, feuilles…), flammes (torches, bougies, braseros, avec leurs supports dessinés par le logiciel) et événements (grille, porte, lance-flammes) " +
            "sont ajoutés seulement si le décor s'y prête.\nNon : import sans animation (vous pourrez analyser plus tard avec « 🔍 Analyser les cochés »).");
        var found = new List<string>();
        var made = new List<CustomLevel>();
        var errors = new List<string>();
        var names = studio.State.Levels.Select(l => l.Name).ToHashSet();
        var lib = studio.LevelLibrary;
        var rnd = new Random();
        await MainWindow.Instance.RunBusy($"📥 Import de {files.Count} carte(s)…", async p =>
        {
            for (int k = 0; k < files.Count; k++)
            {
                string f = files[k];
                MainWindow.Instance.SetBusyText($"📥 Carte {k + 1} sur {files.Count} : {System.IO.Path.GetFileName(f)}…");
                p.Report(k / (double)files.Count);
                try
                {
                    var img = MapImage.FitHeight(ReadImage(f));
                    string baseName = LevelLibrary.SafeName(System.IO.Path.GetFileNameWithoutExtension(f));
                    string name = baseName;
                    for (int i = 2; names.Contains(name); i++) name = $"{baseName} {i}";
                    names.Add(name);
                    var spec = new NewMapSpec();
                    int n = Math.Clamp(ExistingMaps.MaxStops(img.Width), 2, 6);
                    for (int i = 0; i < n; i++) spec.Stops.Add(new MapStop());
                    ExistingMaps.FitTo(spec, new MapChoice("", name, name, img.Width, spec.FloorBottomPx, spec.FloorTopPx));
                    StoryGenerator.RandomizeLevel(spec, _kinds, rnd);
                    if (analyze)
                    {
                        var a = await an.AnalyzeAsync(img, f, MapAnalyzer.SceneFromFileName(f), spec.Stops.Count);
                        MapAnalyzer.Apply(spec, a, rnd);
                        found.Add($"• {name} : {a.Summary()}" + (a.Why.Length > 0 ? $" — {a.Why}" : ""));
                    }
                    var lv = new CustomLevel { Name = name, Map = spec };
                    await Task.Run(() => lib.Save(lv, img));
                    made.Add(lv);
                }
                catch (Exception ex) { errors.Add($"{System.IO.Path.GetFileName(f)} : {ex.Message}"); }
            }
        }, "📥");
        if (made.Count > 0)
        {
            studio.State.Levels.AddRange(made.Select(l => l.Clone()));
            SyncMyStory(studio);
            studio.SaveState();
            FillList();
        }
        string report = $"📥 {made.Count} niveau(x) créé(s) sur {files.Count} image(s), avec des étapes tirées au hasard (à retoucher dans l'éditeur).";
        if (analyze) report += $"\n\n🔍 {an.Explain()}\n" + string.Join("\n", found.Take(12)) + (found.Count > 12 ? $"\n… et {found.Count - 12} autre(s)." : "");
        if (errors.Count > 0) report += "\n\n😕 Images non importées :\n" + string.Join("\n", errors.Take(10)) + (errors.Count > 10 ? $"\n… et {errors.Count - 10} autre(s)." : "");
        if (made.Count < 2) { if (made.Count == 0) MainWindow.ShowWarning(report); else MainWindow.ShowInfo(report); return; }
        int chapters = Math.Min(made.Count, StoryCampaign.MaxChapters);
        if (!MainWindow.Confirm(report + $"\n\nEn faire une histoire ({chapters} chapitres, dans l'ordre des fichiers) ?" +
                                (chapters > 12 ? "\n🧪 Au-delà de 12 chapitres, c'est à l'essai : l'écran du jeu n'en montre peut-être que 12." : "") +
                                (chapters < 12 ? $"\nLes chapitres {chapters + 1} à 12 seront ceux du jeu d'origine." : ""))) return;
        string storyName = "📥 " + LevelLibrary.SafeName(System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(files[0])) ?? "Import");
        string baseStory = storyName;
        for (int i = 2; studio.State.Stories.Any(s => s.Name == storyName); i++) storyName = $"{baseStory} {i}";
        studio.State.Stories.Add(new CustomStory { Name = storyName, Chapters = StoryGenerator.Chapters(made.Take(chapters)) });
        studio.SaveState();
        MainWindow.ShowInfo($"🎉 Histoire « {storyName} » créée. Choisissez-la dans la page Histoires (« 🎬 Histoire perso »).");
    }

    private string NewName()
    {
        var names = Services.Studio!.State.Levels.Select(l => l.Name).ToHashSet();
        for (int i = 1; ; i++) if (!names.Contains($"Mon niveau {i}")) return $"Mon niveau {i}";
    }

    private string? _editSnapshot;
    private object? _imageAtStart;

    /// <summary>Le niveau ouvert a des changements non enregistrés (réglages ou image).</summary>
    private bool EditIsDirty() =>
        _edit != null && (_isNew || System.Text.Json.JsonSerializer.Serialize(_edit) != _editSnapshot || !ReferenceEquals(_pickedImage, _imageAtStart));

    /// <summary>Demande avant de perdre des changements ; true = on peut quitter le niveau ouvert.</summary>
    private bool MayLeaveEdit() =>
        !EditIsDirty() || MainWindow.Confirm($"Fermer sans enregistrer ? Vos changements sur « {_edit!.Name} » seront perdus.");

    private void StartEdit(CustomLevel lv, bool isNew)
    {
        _edit = lv; _isNew = isNew;
        _pickedImage = null;
        _previewImage = null;
        if (!isNew && lv.Map?.Source is NewMapSpec.SourceImage or NewMapSpec.SourceAi)
        {
            string file = Services.Studio!.LevelImagePath(lv.Id);
            if (File.Exists(file)) { try { _pickedImage = TextureCodec.DecodePng(File.ReadAllBytes(file)); } catch (InvalidDataException) { } }
        }
        _editSnapshot = System.Text.Json.JsonSerializer.Serialize(lv);
        _imageAtStart = _pickedImage;
        DrawEditor();
        if (lv.Map == null) DrawOldFormat(lv);
    }

    /// <summary>Niveau à l'ancien format : on ne peut que le jouer ou le supprimer.</summary>
    private void DrawOldFormat(CustomLevel lv)
    {
        if (_editor == null) return;
        _editor.Children.Clear();
        _editor.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub($"🗺️ {lv.Name}"),
            Ui.Muted("Ancien format (copie de cartes du jeu) : il ne se modifie plus. Vous pouvez le jouer ou le supprimer."),
            Ui.Row(Ui.Button("▶ Jouer", async (_, _) => await PlayAsync(lv.Id)), Ui.Button("🗑️ Supprimer", async (_, _) => await DeleteAsync()))), Ui.Res("Violet")));
    }

    // ---------- Images ----------

    /// <summary>Lit une image (PNG, JPG, BMP…) avec le décodeur de Windows.</summary>
    private static IReadOnlyList<StandardBackground>? _standard;
    internal static IReadOnlyList<StandardBackground> Standard()
    {
        if (_standard != null) return _standard;
        using var s = typeof(LevelsPage).Assembly.GetManifestResourceStream("fonds/catalogue.json");
        _standard = s == null ? Array.Empty<StandardBackground>() : StandardBackgrounds.Parse(new StreamReader(s).ReadToEnd());
        return _standard;
    }

    internal static BitmapImage? Thumb(string id)
    {
        using var s = typeof(LevelsPage).Assembly.GetManifestResourceStream($"fonds/{id}.jpg");
        if (s == null) return null;
        var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze();
        return b;
    }

    /// <summary>Décors prêts à l'emploi : vignettes cliquables ; l'image complète est téléchargée au clic.</summary>
    private UIElement StandardPicker(NewMapSpec spec)
    {
        var list = Standard();
        var exp = new Expander
        {
            Header = $"🏙️ Décor prêt à l'emploi ({list.Count} décors créés par l'IA, téléchargés au besoin)",
            IsExpanded = false, Margin = new Thickness(0, 2, 0, 2),
        };
        AutomationProperties.SetName(exp, "Décors prêts à l'emploi");
        if (list.Count == 0) { exp.Content = Ui.Muted("Aucun décor dans cette version."); return exp; }
        // Vignettes créées seulement à l'ouverture (38 images).
        exp.Expanded += (_, _) =>
        {
            if (exp.Content != null) return;
            var wrap = new WrapPanel { Margin = new Thickness(24, 4, 0, 4) };
            foreach (var bg in list)
            {
                var b = bg;
                var tile = new Button
                {
                    Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(4), Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = b.Scene + $"\n{b.Width:N0} pixels de large · {b.Size / 1048576.0:0.0} Mo à télécharger la 1re fois",
                    Content = Ui.Stack(new Image { Source = Thumb(b.Id), Width = 210, Height = 70, Stretch = Stretch.UniformToFill },
                                       new TextBlock { Text = b.Label, FontSize = 12, Width = 210, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) }),
                };
                AutomationProperties.SetName(tile, "Décor " + b.Label);
                tile.Click += async (_, _) =>
                {
                    if (!await UseStandardAsync(spec, b)) return;
                    if (NewMapBuilder.WidthFor(spec.Stops.Count) > spec.WidthPx)
                        MainWindow.ShowWarning($"Ce décor accueille au plus {ExistingMaps.MaxStops(spec.WidthPx)} étapes ; retirez des étapes avant d'enregistrer.");
                    DrawEditor();
                    MainWindow.Instance.SetStatus($"🏙️ Décor « {b.Label} » choisi.");
                };
                wrap.Children.Add(tile);
            }
            exp.Content = wrap;
        };
        return exp;
    }

    /// <summary>Télécharge (la 1re fois) un décor prêt à l'emploi et le pose sur la carte, avec ses flammes dessinées.</summary>
    private async Task<bool> UseStandardAsync(NewMapSpec spec, StandardBackground b)
    {
        string? file = null;
        string folder = System.IO.Path.Combine(Services.Paths.Downloads, "decors");
        bool ok = await MainWindow.Instance.RunBusy($"Téléchargement du décor « {b.Label} »…",
            async p => file = await StandardBackgrounds.GetAsync(Services.Http, b, folder, p), "🏙️");
        if (!ok || file == null) return false;
        try
        {
            var img = MapImage.FitHeight(ReadImage(file));
            _pickedImage = img;
            spec.Source = NewMapSpec.SourceImage;
            spec.Prompt = b.Scene;
            spec.WidthPx = img.Width; spec.HeightPx = img.Height;
            spec.FloorBottomPx = 30; spec.FloorTopPx = 420;   // même ligne du sol que les cartes IA
            // Flammes déjà dessinées dans ce décor : le jeu les anime, sans supports en plus.
            spec.Lights = b.Lights.Select(l => l.Clone()).ToList();
            if (b.Lights.Count > 0) spec.AutoLights = null;
            return true;
        }
        catch (Exception ex) { MainWindow.ShowWarning("Décor illisible 😕\n\n" + ex.Message); return false; }
    }

    /// <summary>Fait créer l'image de la carte par l'IA d'après la description <see cref="NewMapSpec.Prompt"/>.</summary>
    private async Task<bool> DrawAiAsync(NewMapSpec spec)
    {
        int width = Math.Max(spec.Source == NewMapSpec.SourceDrawn ? 0 : spec.WidthPx, NewMapBuilder.WidthFor(Math.Max(spec.Stops.Count, NewMapBuilder.MinStops)) + 3000);
        if (await AiStatus.CheckLocalAsync(true, false) is { } problem) { MainWindow.ShowWarning(problem); return false; }
        RgbaImage? made = null;
        bool done = await MainWindow.Instance.RunBusy("✨ Création de l'image de la carte…", async p => made = await AiMaps.DrawAsync(spec.Prompt!, width, p), "✨");
        if (!done || made == null) return false;
        _pickedImage = made;
        spec.Source = NewMapSpec.SourceAi; spec.WidthPx = made.Width; spec.HeightPx = made.Height;
        spec.FloorBottomPx = 30; spec.FloorTopPx = 420;
        spec.Lights.RemoveAll(l => !l.Support);   // flammes d'un ancien décor : leurs supports n'existent plus
        return true;
    }

    /// <summary>
    /// Fin de l'assistant de création : la carte choisie (décor, image, IA ou dessinée), puis les animations
    /// d'après le lieu, et l'enregistrement si demandé. En cas d'échec de la carte, le niveau reste ouvert.
    /// </summary>
    private async Task FinishWishAsync(Assistant.LevelWish wish)
    {
        var lv = _edit; var spec = lv?.Map;
        if (lv == null || spec == null) return;
        var rnd = new Random();
        bool mapOk = true;
        string scene = wish.Scene;
        switch (wish.Map)
        {
            case Assistant.MapDecor:
                var b = Standard().FirstOrDefault(x => x.Id == wish.Value);
                mapOk = b != null && await UseStandardAsync(spec, b);
                if (b != null) scene = b.Label + " " + b.Scene;
                break;
            case Assistant.MapImage:
                try
                {
                    var img = MapImage.FitHeight(ReadImage(wish.Value));
                    _pickedImage = img;
                    spec.Source = NewMapSpec.SourceImage; spec.WidthPx = img.Width; spec.HeightPx = img.Height;
                    if (scene.Length > 0) spec.Prompt = scene;
                }
                catch (Exception ex) { MainWindow.ShowWarning("Image illisible 😕\n\n" + ex.Message); mapOk = false; }
                break;
            case Assistant.MapAi:
                spec.Prompt = scene;
                mapOk = scene.Length >= 5 && await DrawAiAsync(spec);
                break;
            default:
                spec.Source = NewMapSpec.SourceDrawn; spec.Prompt = scene.Length > 0 ? scene : spec.Prompt;
                spec.WidthPx = NewMapBuilder.WidthFor(spec.Stops.Count); spec.HeightPx = MapImage.StandardHeight;
                break;
        }
        if (!mapOk)
        {
            spec.Source = NewMapSpec.SourceDrawn; _pickedImage = null;
            spec.WidthPx = NewMapBuilder.WidthFor(spec.Stops.Count); spec.HeightPx = MapImage.StandardHeight;
        }
        // Carte plus courte que le niveau demandé : des étapes du milieu sont retirées (la dernière et son adversaire restent).
        int before = spec.Stops.Count;
        if (spec.Source is NewMapSpec.SourceImage or NewMapSpec.SourceAi)
            while (spec.Stops.Count > ExistingMaps.MaxStops(spec.WidthPx) && spec.Stops.Count > 2) spec.Stops.RemoveAt(spec.Stops.Count / 2);
        NewMapBuilder.Spread(spec);
        wish.Recipe.ApplyEffects(spec, scene, rnd);
        DrawEditor();
        string note = (before > spec.Stops.Count ? $" Cette carte tient {spec.Stops.Count} étapes : {before - spec.Stops.Count} retirée(s)." : "") +
                      (mapOk ? "" : " ⚠️ La carte choisie n'a pas pu être préparée : carte dessinée par le logiciel à la place, à changer ci-dessous.");
        if (wish.Save && mapOk)
        {
            await SaveAsync(false);
            var studio = Services.Studio!;
            if (studio.State.Levels.FirstOrDefault(l => l.Id == lv.Id) is { } saved)
            {
                StartEdit(saved.Clone(), false); FillList();   // rouvert : on voit le résultat et on peut le retoucher
                bool inStory = studio.State.MyStoryIds.Contains(lv.Id);
                MainWindow.Instance.SetStatus($"🧙 Niveau « {lv.Name} » créé et enregistré" + (inStory ? ", ajouté à « 🎮 Histoire perso »." : " (glissez-le dans « 🎮 Histoire perso » pour le jouer).") + note);
            }
        }
        else MainWindow.Instance.SetStatus("🧙 Niveau préparé par l'assistant : vérifiez-le puis « 💾 Enregistrer »." + note);
        if (!mapOk) MainWindow.ShowWarning("La carte choisie n'a pas pu être préparée 😕\nLe niveau est ouvert avec la carte dessinée par le logiciel : choisissez-en une autre, puis « 💾 Enregistrer ».");
    }

    internal static RgbaImage ReadImage(string file)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(file);
        bmp.EndInit();
        var conv = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth, h = conv.PixelHeight;
        var px = new byte[w * h * 4];
        conv.CopyPixels(px, w * 4, 0);
        for (int i = 0; i < px.Length; i += 4) (px[i], px[i + 2]) = (px[i + 2], px[i]);
        return new RgbaImage(w, h, px, premultiplied: false);
    }

    private static BitmapSource ToBitmap(RgbaImage img, int maxWidth)
    {
        int step = Math.Max(1, (int)Math.Ceiling(img.Width / (double)maxWidth));
        int w = img.Width / step, h = img.Height / step;
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int s = ((y * step) * img.Width + x * step) * 4, d = (y * w + x) * 4;
                px[d] = img.Pixels[s + 2]; px[d + 1] = img.Pixels[s + 1]; px[d + 2] = img.Pixels[s]; px[d + 3] = 255;
            }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        bmp.Freeze();
        return bmp;
    }

    private RgbaImage CurrentImage(NewMapSpec spec)
    {
        if (spec.Source is NewMapSpec.SourceImage or NewMapSpec.SourceAi && _pickedImage != null) return _pickedImage;
        if (_previewImage == null || _previewImage.Width != spec.WidthPx)
            _previewImage = MapImage.Generate(spec.WidthPx, spec.HeightPx, spec.FloorBottomPx, spec.FloorTopPx);
        return _previewImage;
    }

    // ---------- Éditeur ----------

    private Canvas? _crateLayer;
    private NewMapSpec? _crateSpec;
    private double _crateScale;

    /// <summary>Icône de l'aperçu pour le contenu d'un objet cassable.</summary>
    private static string LootIcon(string? pickup) => pickup switch
    {
        null => "📦",
        var p when p.Contains("apple") => "🍎",
        var p when p.Contains("golden_chicken") => "🌟",
        var p when p.Contains("chicken") => "🍗",
        var p when p.Contains("star") => "⭐",
        var p when p.Contains("money") => "💰",
        _ => "🔪",
    };

    /// <summary>Redessine les objets cassables sur l'aperçu de la carte.</summary>
    private void DrawPreview()
    {
        if (_crateLayer == null || _crateSpec == null) return;
        _crateLayer.Children.Clear();
        double k = _crateScale;
        foreach (var stop in _crateSpec.Stops)
            foreach (var c in NewMapBuilder.CratePlaces(_crateSpec, stop))
            {
                var mark = new TextBlock { Text = LootIcon(c.Pickup), FontSize = 13, ToolTip = c.Pickup?.Replace("objects/pickup_", "") };
                Canvas.SetLeft(mark, (c.X - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit * k - 7);
                Canvas.SetTop(mark, (NewMapBuilder.Top(_crateSpec) - c.Y) * NewMapBuilder.PxPerUnit * k - 16);
                _crateLayer.Children.Add(mark);
            }
        foreach (var l in MapSupports.Effective(_crateSpec))
        {
            var kind = MapEffects.LightKinds.FirstOrDefault(x => x.Key == l.Kind) ?? MapEffects.LightKinds[0];
            var mark = new TextBlock { Text = kind.Label[..kind.Label.IndexOf(' ')], FontSize = 15, Opacity = l.Auto ? 0.75 : 1,
                ToolTip = kind.Label + (l.Auto ? " (posée automatiquement)" : l.Support ? " (support dessiné par le logiciel)" : "") };
            Canvas.SetLeft(mark, l.XPx * k - 8);
            Canvas.SetTop(mark, (_crateSpec.HeightPx - l.YPx) * k - 18);
            _crateLayer.Children.Add(mark);
        }
    }

    private void DrawEditor()
    {
        if (_editor == null || _edit?.Map == null) return;
        _editor.Children.Clear();
        var lv = _edit;
        var spec = lv.Map;
        var panel = Ui.Stack(Ui.Sub(_isNew ? "✨ Nouveau niveau" : $"✏️ Modifier « {lv.Name} »"));

        var name = new TextBox { Name = "NomNiveau", Text = lv.Name, Width = 320, FontSize = 14, Padding = new Thickness(6, 4, 6, 4) };
        AutomationProperties.SetName(name, "Nom du niveau");
        name.TextChanged += (_, _) => lv.Name = name.Text.Trim();
        panel.Children.Add(Ui.Row(new TextBlock { Text = "Nom : ", FontSize = 14, VerticalAlignment = VerticalAlignment.Center }, name));

        panel.Children.Add(Ui.Card(MapCard(spec), Ui.Res("Orange")));
        panel.Children.Add(Ui.Card(StopsCard(spec), Ui.Res("Violet")));

        panel.Children.Add(Ui.Row(
            Ui.Button("💾 Enregistrer", async (_, _) => await SaveAsync(false), big: true),
            Ui.Button("▶ Enregistrer et jouer", async (_, _) => await SaveAsync(true), big: true),
            Ui.Button("✖ Fermer sans enregistrer", (_, _) => { if (!MayLeaveEdit()) return; _edit = null; FillList(); ShowNothing(); })));
        if (!_isNew) panel.Children.Add(Ui.Row(Ui.Button("🗑️ Supprimer ce niveau", async (_, _) => await DeleteAsync())));
        panel.Children.Add(Ui.Muted("🧪 À l'essai : les cartes neuves sont encore peu testées en jeu. Si quelque chose cloche, une courte vidéo du début et d'une étape aide beaucoup à corriger."));
        _editor.Children.Add(Ui.Card(panel, Ui.Res("Violet")));
    }

    private UIElement MapCard(NewMapSpec spec)
    {
        var card = Ui.Stack(Ui.Text("🖼️ La carte", 14, FontWeights.Bold),
            Ui.Muted("Une seule grande image qui défile de gauche à droite. Le logiciel la met à 1 400 pixels de haut ; la bande du sol (en vert) est l'endroit où l'on marche."));

        var drawn = new RadioButton { Content = "🎨 Carte dessinée par le logiciel (ville au coucher du soleil)", GroupName = "source", IsChecked = spec.Source is not (NewMapSpec.SourceImage or NewMapSpec.SourceAi), Margin = new Thickness(0, 2, 0, 2) };
        var mine = new RadioButton { Content = "📁 Mon image (PNG ou JPG, en largeur : un long décor)", GroupName = "source", IsChecked = spec.Source == NewMapSpec.SourceImage, Margin = new Thickness(0, 2, 0, 2) };
        var assemble = new RadioButton { Content = "🧱 Assembler des décors du jeu — prochaine version", GroupName = "source", IsEnabled = false, Margin = new Thickness(0, 2, 0, 2) };
        var ai = new RadioButton { Content = "✨ Image créée par l'IA à partir d'une description (à régler dans 🚀 Configuration initiale, étape 4, ou Réglages ➜ 🤖 Intelligence artificielle)", GroupName = "source", IsChecked = spec.Source == NewMapSpec.SourceAi, Margin = new Thickness(0, 2, 0, 2) };
        AutomationProperties.SetName(ai, "Image créée par l'IA");
        var prompt = new TextBox { Text = spec.Prompt ?? StoryGenerator.Scenes[0].Scene, Width = 620, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(24, 2, 0, 2) };
        AutomationProperties.SetName(prompt, "Description du décor");
        var draw = Ui.Button("✨ Créer l'image", async (_, _) =>
        {
            spec.Prompt = prompt.Text.Trim();
            if (spec.Prompt.Length < 5) { MainWindow.ShowWarning("Décrivez le décor en quelques mots (en anglais de préférence), par exemple : harbour docks at night with containers."); return; }
            if (!await DrawAiAsync(spec)) return;
            // Animations assorties à la description, si rien n'est encore choisi (modifiables ensuite).
            var rnd = new Random();
            if (spec.Ambience == null && spec.AutoLights == null && spec.Lights.Count == 0)
            {
                spec.Ambience = MapEffects.SuggestAmbience(spec.Prompt, rnd);
                spec.AutoLights = MapEffects.SuggestLights(spec.Prompt);
            }
            if (spec.Stops.All(st => st.Event == StopEvent.None) && spec.Stops.Count >= 3)
                MapEffects.AssignEvents(spec, new[] { MapEffects.SuggestEvent(spec.Prompt, rnd) }, rnd);
            DrawEditor();
        });
        AutomationProperties.SetName(draw, "Créer l'image");
        AutomationProperties.SetName(drawn, "Carte dessinée");
        AutomationProperties.SetName(mine, "Mon image");
        var pick = Ui.Button("📂 Choisir une image…", (_, _) =>
        {
            var dlg = new OpenFileDialog { Title = "Choisir l'image de la carte", Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" };
            if (dlg.ShowDialog() != true) return;
            try
            {
                var img = MapImage.FitHeight(ReadImage(dlg.FileName));
                _pickedImage = img;
                spec.Source = NewMapSpec.SourceImage;
                spec.WidthPx = img.Width; spec.HeightPx = img.Height;
                DrawEditor();
            }
            catch (Exception ex) { MainWindow.ShowWarning("Image illisible 😕\n\n" + ex.Message); }
        });
        AutomationProperties.SetName(pick, "Choisir une image");
        drawn.Checked += (_, _) =>
        {
            if (spec.Source == NewMapSpec.SourceDrawn) return;
            spec.Source = NewMapSpec.SourceDrawn;
            spec.WidthPx = NewMapBuilder.WidthFor(spec.Stops.Count); spec.HeightPx = MapImage.StandardHeight;
            DrawEditor();
        };
        ai.Checked += (_, _) =>
        {
            if (spec.Source == NewMapSpec.SourceAi) return;
            // Cocher ne lance rien : la création ne part qu'avec « ✨ Créer l'image » (elle peut durer longtemps).
            if (spec.Source == NewMapSpec.SourceImage) _pickedImage = null;   // l'image choisie n'est pas celle de l'IA
            spec.Source = NewMapSpec.SourceAi;   // sans image créée, l'enregistrement demandera de cliquer sur « Créer l'image »
            prompt.Focus();
            prompt.SelectAll();
        };
        mine.Checked += (_, _) =>
        {
            if (spec.Source == NewMapSpec.SourceImage) return;
            if (_pickedImage == null || spec.Source == NewMapSpec.SourceAi) { pick.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); if (_pickedImage == null) drawn.IsChecked = true; return; }
            spec.Source = NewMapSpec.SourceImage; spec.WidthPx = _pickedImage.Width; spec.HeightPx = _pickedImage.Height;
            DrawEditor();
        };
        card.Children.Add(drawn);
        card.Children.Add(StandardPicker(spec));
        card.Children.Add(Ui.Row(mine, pick));
        card.Children.Add(assemble);
        card.Children.Add(ai);
        card.Children.Add(Ui.Row(prompt, draw));
        var studio = Services.Studio!;
        var aiSet = studio.State.Ai;
        var style = PromptEditor.Build("Style demandé à l'IA des images",
            "Envoyé à l'IA avant votre description du décor, pour chaque morceau de la carte. Gardez « Aucun personnage, aucun texte » pour éviter des personnages ou du texte dans le décor.",
            () => StoryGenerator.StylePrompt, () => aiSet.CustomImageStyle, v => { aiSet.CustomImageStyle = v; studio.SaveState(); });
        style.Margin = new Thickness(24, 4, 0, 4);
        style.IsEnabled = ai.IsChecked == true;
        ai.Checked += (_, _) => style.IsEnabled = true; ai.Unchecked += (_, _) => style.IsEnabled = false;
        card.Children.Add(style);
        card.Children.Add(Ui.Muted("💡 Décrivez un lieu, sans personnage : le style des décors de SOR4 et le sol en bas sont ajoutés tout seuls. L'image est faite de plusieurs morceaux mis bout à bout. Ajustez ensuite la bande verte du sol si besoin."));

        // Aperçu : image réduite, bande du sol et zones de combat des étapes.
        const int previewWidth = 900;
        var img = CurrentImage(spec);
        var bmp = ToBitmap(img, previewWidth);
        double k = bmp.PixelWidth / (double)img.Width;
        var canvas = new Canvas { Width = bmp.PixelWidth, Height = bmp.PixelHeight, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 4), ClipToBounds = true };
        AutomationProperties.SetName(canvas, "Aperçu de la carte");
        canvas.Children.Add(new Image { Source = bmp, Width = bmp.PixelWidth, Height = bmp.PixelHeight });
        var floor = new Rectangle { Fill = new SolidColorBrush(Color.FromArgb(70, 60, 220, 120)), Stroke = new SolidColorBrush(Color.FromRgb(60, 220, 120)), StrokeThickness = 1.5, Width = bmp.PixelWidth };
        canvas.Children.Add(floor);
        void PlaceFloor()
        {
            floor.Height = Math.Max(1, (spec.FloorTopPx - spec.FloorBottomPx) * k);
            Canvas.SetTop(floor, (spec.HeightPx - spec.FloorTopPx) * k);
        }
        PlaceFloor();
        for (int i = 0; i < spec.Stops.Count; i++)
        {
            double left = (NewMapBuilder.StopX(spec, spec.Stops[i]) - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit * k;
            double w = NewMapBuilder.ArenaWidth * NewMapBuilder.PxPerUnit * k;
            var zone = new Border { Width = w, Height = bmp.PixelHeight, BorderBrush = new SolidColorBrush(Color.FromRgb(255, 200, 60)), BorderThickness = new Thickness(2, 0, 2, 0), Background = new SolidColorBrush(Color.FromArgb(30, 255, 200, 60)) };
            zone.Child = new TextBlock { Text = $" ⚔️ {i + 1}", Foreground = Brushes.White, FontWeight = FontWeights.Bold, Margin = new Thickness(4, 4, 0, 0) };
            Canvas.SetLeft(zone, left);
            canvas.Children.Add(zone);
        }
        // Objets cassables (emplacements réels), redessinés à chaque changement d'objets.
        _crateLayer = new Canvas { Width = bmp.PixelWidth, Height = bmp.PixelHeight, IsHitTestVisible = false };
        _crateSpec = spec; _crateScale = k;
        canvas.Children.Add(_crateLayer);
        DrawPreview();
        var exit = new Border { Background = new SolidColorBrush(Color.FromArgb(200, 30, 160, 90)), CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 1, 4, 1),
            Child = new TextBlock { Text = "🌀 SORTIE", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 11 } };
        Canvas.SetLeft(exit, Math.Min(bmp.PixelWidth - 70, (NewMapBuilder.ExitTriggerX(spec) - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit * k - 10)); Canvas.SetTop(exit, 4);
        bool bossEnd = NewMapBuilder.FinalBossOf(spec) != null;
        if (!bossEnd) canvas.Children.Add(exit);

        // Flammes : un clic sur l'aperçu pose la flamme choisie (sur un support dessiné), un clic dessus la retire.
        var lightKind = new ComboBox { Width = 190 };
        AutomationProperties.SetName(lightKind, "Flamme à poser");
        lightKind.Items.Add(new ComboBoxItem { Content = "— Pas de flamme", Tag = "" });
        foreach (var lk in MapEffects.LightKinds) lightKind.Items.Add(new ComboBoxItem { Content = lk.Label, Tag = lk.Key });
        lightKind.SelectedIndex = 0;
        var drawSupport = new CheckBox { Content = "🖌️ Dessiner aussi le support", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0),
            ToolTip = "Le logiciel dessine l'applique, le chandelier ou le tonneau sous la flamme (pour une image qui n'en a pas à cet endroit)." };
        canvas.Cursor = System.Windows.Input.Cursors.Arrow;
        lightKind.SelectionChanged += (_, _) => canvas.Cursor = (lightKind.SelectedItem as ComboBoxItem)?.Tag is string { Length: > 0 }
            ? System.Windows.Input.Cursors.Cross : System.Windows.Input.Cursors.Arrow;
        canvas.MouseLeftButtonDown += (_, e) =>
        {
            var pos = e.GetPosition(canvas);
            int x = (int)Math.Round(pos.X / k), y = (int)Math.Round(spec.HeightPx - pos.Y / k);
            var near = spec.Lights.FirstOrDefault(l => Math.Abs(l.XPx - x) * k < 10 && Math.Abs(l.YPx - y) * k < 12);
            if (near != null) spec.Lights.Remove(near);
            else if ((lightKind.SelectedItem as ComboBoxItem)?.Tag is string { Length: > 0 } key)
            {
                if (spec.Lights.Count >= 40) { MainWindow.ShowWarning("Au plus 40 flammes par carte."); return; }
                spec.Lights.Add(new MapLight { Kind = key, XPx = x, YPx = y, Support = drawSupport.IsChecked == true });
            }
            else return;
            DrawPreview();
        };
        card.Children.Add(canvas);
        card.Children.Add(Ui.Muted($"Taille : {spec.WidthPx:N0} × {spec.HeightPx:N0} pixels  ·  ⚔️ = zone de combat d'une étape  ·  🍎🍗⭐💰🔪📦 = objets cassables et leur contenu" + (bossEnd ? "  ·  👑 le niveau se termine à la mort du boss de la dernière étape" : "  ·  🌀 SORTIE = portail de fin du niveau")));

        // Sol : deux curseurs.
        Slider FloorSlider(string label, int value, int min, int max, Action<int> set, out TextBlock text)
        {
            var t = Ui.Text("", 13, FontWeights.SemiBold);
            var sl = new Slider { Minimum = min, Maximum = max, Value = value, Width = 420, HorizontalAlignment = HorizontalAlignment.Left, TickFrequency = 10, IsSnapToTickEnabled = true };
            AutomationProperties.SetName(sl, label);
            void Upd() => t.Text = $"{label} : {(int)sl.Value} pixels depuis le bas";
            sl.ValueChanged += (_, _) => { set((int)sl.Value); Upd(); PlaceFloor(); };
            Upd();
            text = t;
            return sl;
        }
        var bottom = FloorSlider("Bas du sol", spec.FloorBottomPx, 0, 400, v => spec.FloorBottomPx = Math.Min(v, spec.FloorTopPx - 150), out var bottomText);
        var top = FloorSlider("Haut du sol", spec.FloorTopPx, 200, 900, v => spec.FloorTopPx = Math.Max(v, spec.FloorBottomPx + 150), out var topText);
        card.Children.Add(bottomText); card.Children.Add(bottom);
        card.Children.Add(topText); card.Children.Add(top);

        // Animations du jeu : ambiance sur toute la carte et flammes posées sur l'image.
        var amb = new ComboBox { Width = 230 };
        AutomationProperties.SetName(amb, "Ambiance animée");
        amb.Items.Add(new ComboBoxItem { Content = "— Aucune", Tag = "" });
        foreach (var a in MapEffects.Ambiences) amb.Items.Add(new ComboBoxItem { Content = a.Label, Tag = a.Key });
        amb.SelectedItem = amb.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == (spec.Ambience ?? "")) ?? amb.Items[0];
        amb.SelectionChanged += (_, _) => { if ((amb.SelectedItem as ComboBoxItem)?.Tag is string a) spec.Ambience = a.Length == 0 ? null : a; };
        card.Children.Add(Ui.Text("🎞️ Animations", 13, FontWeights.SemiBold));
        card.Children.Add(Ui.Row(new TextBlock { Text = "Ambiance :", VerticalAlignment = VerticalAlignment.Center }, amb));
        var auto = new ComboBox { Width = 260 };
        AutomationProperties.SetName(auto, "Flammes automatiques");
        auto.Items.Add(new ComboBoxItem { Content = "— Pas de flammes automatiques", Tag = "" });
        foreach (var lk in MapEffects.LightKinds) auto.Items.Add(new ComboBoxItem { Content = lk.Label + " le long de la carte", Tag = lk.Key });
        auto.SelectedItem = auto.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == (spec.AutoLights ?? "")) ?? auto.Items[0];
        auto.SelectionChanged += (_, _) => { if ((auto.SelectedItem as ComboBoxItem)?.Tag is string a) { spec.AutoLights = a.Length == 0 ? null : a; DrawPreview(); } };
        var drawnDecor = spec.Source == NewMapSpec.SourceImage && spec.Lights.Any(l => !l.Support)
            ? Standard().FirstOrDefault(b => b.Lights.Count > 0 && b.Scene == spec.Prompt) : null;
        if (drawnDecor != null) { auto.IsEnabled = false; auto.SelectedIndex = 0; spec.AutoLights = null; }
        card.Children.Add(Ui.Row(new TextBlock { Text = "Automatiques :", VerticalAlignment = VerticalAlignment.Center }, auto));
        if (drawnDecor != null) card.Children.Add(Ui.Muted($"🔥 « {drawnDecor.Label} » a déjà ses flammes dessinées : le jeu les allume, pas de flammes automatiques en plus."));
        card.Children.Add(Ui.Row(new TextBlock { Text = "À la main :", VerticalAlignment = VerticalAlignment.Center }, lightKind, drawSupport,
            Ui.Button("🧹 Retirer", (_, _) => { spec.Lights.Clear(); spec.AutoLights = null; auto.SelectedIndex = 0; DrawPreview(); })));
        card.Children.Add(Ui.Muted("Ce sont les animations du jeu (pluie du niveau 3, feuilles et pétales du niveau 6, poussière, torche du bar de Diva, bougies, feu de tonneau). " +
            "Automatiques : le logiciel dessine les appliques, chandeliers ou tonneaux le long du mur du fond et y allume les flammes. " +
            "À la main : choisissez une flamme puis cliquez sur l'aperçu (cochez « Dessiner aussi le support » si l'image n'en a pas à cet endroit) ; un clic sur une flamme la retire. " +
            "Les décors prêts à l'emploi qui ont des torches ou des foyers dessinés les allument tout seuls."));
        return card;
    }

    private static readonly (SpawnRhythm Value, string Label)[] Rhythms =
    {
        (SpawnRhythm.Groups, "👥 Par groupes"),
        (SpawnRhythm.Steady, "⏱️ Un par un"),
        (SpawnRhythm.Together, "💥 Tous d'un coup"),
    };

    private static readonly (CrateLoot Value, string Label)[] Loots =
    {
        (CrateLoot.Mix, "🎲 Vie et argent"),
        (CrateLoot.Everything, "🎁 De tout (vie, armes, étoile)"),
        (CrateLoot.Weapons, "🔪 Armes variées"),
        (CrateLoot.Apple, "🍎 Pommes"),
        (CrateLoot.Chicken, "🍗 Poulets"),
        (CrateLoot.GoldenChicken, "🍗✨ Poulets dorés"),
        (CrateLoot.Star, "⭐ Étoiles"),
        (CrateLoot.Money, "💰 Argent"),
        (CrateLoot.Specific, "🎯 Un objet précis…"),
        (CrateLoot.Nothing, "∅ Rien"),
    };

    private static readonly (SpawnSide Value, string Label)[] Sides =
    {
        (SpawnSide.Both, "↔️ Des deux côtés"),
        (SpawnSide.Left, "⬅️ Par la gauche"),
        (SpawnSide.Right, "➡️ Par la droite"),
    };

    private ComboBox EnemyCombo(string selected, string name)
    {
        var combo = new ComboBox { Width = 230, Name = name };
        void Group(string title) => combo.Items.Add(new ComboBoxItem { Content = "— " + title + " —", IsEnabled = false, FontWeight = FontWeights.Bold });
        Group("Ennemis de SOR4");
        foreach (var k in _kinds.Where(k => k.Group == "SOR4")) combo.Items.Add(new ComboBoxItem { Content = k.Label, Tag = k.Path });
        Group("👑 Boss");
        foreach (var b in LevelBuilder.Bosses) combo.Items.Add(new ComboBoxItem { Content = "👑 " + b.Label, Tag = b.Path });
        Group("Ennemis rétro (SOR1 à SOR3)");
        foreach (var k in _kinds.Where(k => k.Group != "SOR4")) combo.Items.Add(new ComboBoxItem { Content = k.Label, Tag = k.Path });
        combo.SelectedItem = combo.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string?)x.Tag == selected);
        return combo;
    }

    private static UIElement Stepper(string name, int value, int min, int max, Action<int> set)
    {
        var text = new TextBlock { Text = value.ToString(), Width = 34, TextAlignment = TextAlignment.Center, FontSize = 14, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        int v = value;
        void Change(int d) { v = Math.Clamp(v + d, min, max); text.Text = v.ToString(); set(v); }
        var minus = Ui.IconButton("\uE738", "Moins " + name, (_, _) => Change(-1));
        var plus = Ui.IconButton("\uE710", "Plus " + name, (_, _) => Change(+1));
        AutomationProperties.SetName(text, name);
        return Ui.Row(minus, text, plus);
    }

    private UIElement StopsCard(NewMapSpec spec)
    {
        var card = Ui.Stack(Ui.Text("⚔️ Étapes et ennemis", 14, FontWeights.Bold),
            Ui.Muted("Pour chaque étape : les ennemis (une ligne par type, avec leur nombre), comment ils arrivent et de quel côté. " +
                     "Les boutons 🙂 😠 🔥 remplissent l'étape d'un coup, 🎲 la remplit au hasard (ennemis, arrivée, objets) ; tout reste à retoucher ensuite."));
        card.Children.Add(Ui.Row(Ui.Button("🎲 Tout le niveau au hasard", (_, _) =>
        {
            StoryGenerator.RandomizeLevel(spec, _kinds, new Random());
            DrawEditor();
            MainWindow.Instance.SetStatus("🎲 Étapes tirées au hasard, de plus en plus dures, avec un adversaire de fin dans la dernière étape. Recliquez pour un autre tirage.");
        }), Ui.Muted("de plus en plus dur d'une étape à l'autre, avec un boss ou un ennemi coriace à la fin")));
        int relays = NewMapBuilder.StopsNeeded(spec) - spec.Stops.Count;
        if (relays > 0)
            card.Children.Add(Ui.Text($"🔗 Carte longue : le logiciel ajoutera {relays} étape(s) de relais entre vos étapes (mêmes ennemis, un peu moins nombreux), pour ne jamais marcher plus d'un écran sans combattre.", 13, FontWeights.SemiBold, Ui.Res("Violet")));
        var totalText = Ui.Text("", 15, FontWeights.SemiBold, Ui.Res("Violet"));
        void UpdTotal() => totalText.Text = $"👥 {spec.Stops.Sum(s => s.Total)} ennemis au total, sur {spec.Stops.Count} étape(s)";

        for (int i = 0; i < spec.Stops.Count; i++)
        {
            int si = i;
            var stop = spec.Stops[i];
            var box = Ui.Stack();
            var stopTotal = Ui.Text("", 13, FontWeights.SemiBold);
            void UpdStop() { stopTotal.Text = $"  ·  {stop.Total} ennemi(s)   "; UpdTotal(); }

            var head = Ui.Row(Ui.Text($"Étape {i + 1}", 16, FontWeights.Bold), stopTotal,
                Ui.Button("🙂 Calme", (_, _) => { NewMapBuilder.ApplyPreset(stop, 0, DefaultEnemies()); DrawEditor(); }),
                Ui.Button("😠 Normal", (_, _) => { NewMapBuilder.ApplyPreset(stop, 1, DefaultEnemies()); DrawEditor(); }),
                Ui.Button("🔥 Intense", (_, _) => { NewMapBuilder.ApplyPreset(stop, 2, DefaultEnemies()); DrawEditor(); }),
                Ui.Button("🎲 Aléatoire", (_, _) =>
                {
                    StoryGenerator.RandomizeStop(stop, spec.Stops.Count == 1 ? 0.5 : si / (double)(spec.Stops.Count - 1), _kinds, new Random());
                    DrawEditor();
                }),
                Ui.IconButton("\uE8C8", $"Dupliquer l'étape {i + 1}", (_, _) =>
                {
                    if (spec.Stops.Count >= NewMapBuilder.MaxStops) { MainWindow.ShowWarning($"Au plus {NewMapBuilder.MaxStops} étapes."); return; }
                    spec.Stops.Insert(si + 1, stop.Clone()); Resize(spec); DrawEditor();
                }),
                Ui.IconButton("\uE74D", $"Retirer l'étape {i + 1}", (_, _) =>
                {
                    if (spec.Stops.Count == 1) { MainWindow.ShowWarning("Un niveau garde au moins une étape."); return; }
                    spec.Stops.RemoveAt(si); Resize(spec); DrawEditor();
                }));
            box.Children.Add(head);

            for (int j = 0; j < stop.Enemies.Count; j++)
            {
                int ej = j;
                var e = stop.Enemies[j];
                var combo = EnemyCombo(e.Character, $"Etape{i + 1}_Ennemi{j + 1}");
                AutomationProperties.SetName(combo, $"Étape {i + 1}, ennemi {j + 1}");
                combo.SelectionChanged += (_, _) =>
                {
                    if ((combo.SelectedItem as ComboBoxItem)?.Tag is not string p) return;
                    bool wasEnd = NewMapBuilder.FinalBossOf(spec) != null;
                    e.Character = p;
                    if (spec.FinalBoss != null && NewMapBuilder.FinalBossOf(spec) == null) spec.FinalBoss = null;
                    // Un boss vient seul (avec son escorte sur d'autres lignes) : 1 par défaut.
                    if (LevelBuilder.IsBoss(p) && e.Count > 1) { e.Count = 1; DrawEditor(); }
                    // Boss ajouté ou retiré de la dernière étape : la carte change (sortie ou fin à la mort du boss).
                    else if (wasEnd != (NewMapBuilder.FinalBossOf(spec) != null)) DrawEditor();
                };
                var del = Ui.IconButton("\uE711", $"Retirer l'ennemi {j + 1} de l'étape {i + 1}", (_, _) =>
                {
                    if (stop.Enemies.Count == 1) { MainWindow.ShowWarning("Une étape garde au moins un type d'ennemi."); return; }
                    stop.Enemies.RemoveAt(ej);
                    if (spec.FinalBoss != null && NewMapBuilder.FinalBossOf(spec) == null) spec.FinalBoss = null;
                    DrawEditor();
                });
                box.Children.Add(Ui.Row(new TextBlock { Text = "×", FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Width = 14 },
                    Stepper($"Nombre étape {i + 1} ennemi {j + 1}", e.Count, 1, 30, v => { e.Count = v; UpdStop(); }), combo, del));
            }
            box.Children.Add(Ui.Row(Ui.Button("➕ Ajouter un type d'ennemi", (_, _) =>
            {
                stop.Enemies.Add(new StopEnemy { Character = DefaultEnemies()[stop.Enemies.Count % DefaultEnemies().Count], Count = 2 });
                DrawEditor();
            })));

            // Rythme et côté.
            var rhythm = new ComboBox { Width = 170 };
            AutomationProperties.SetName(rhythm, $"Rythme de l'étape {i + 1}");
            foreach (var r in Rhythms) rhythm.Items.Add(new ComboBoxItem { Content = r.Label, Tag = r.Value });
            rhythm.SelectedItem = rhythm.Items.Cast<ComboBoxItem>().First(x => (SpawnRhythm)x.Tag == stop.Rhythm);
            var detail = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            void DrawDetail()
            {
                detail.Children.Clear();
                if (stop.Rhythm == SpawnRhythm.Groups)
                {
                    detail.Children.Add(new TextBlock { Text = "de", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
                    detail.Children.Add(Stepper($"Taille des groupes étape {si + 1}", stop.GroupSize, 1, 10, v => stop.GroupSize = v));
                    detail.Children.Add(new TextBlock { Text = "— le groupe suivant arrive quand il ne reste qu'un ennemi, après", VerticalAlignment = VerticalAlignment.Center });
                    detail.Children.Add(Stepper($"Pause étape {si + 1}", stop.DelaySeconds, 1, 15, v => stop.DelaySeconds = v));
                    detail.Children.Add(new TextBlock { Text = "s", VerticalAlignment = VerticalAlignment.Center });
                }
                else if (stop.Rhythm == SpawnRhythm.Steady)
                {
                    detail.Children.Add(new TextBlock { Text = "toutes les", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
                    detail.Children.Add(Stepper($"Délai étape {si + 1}", stop.DelaySeconds, 1, 15, v => stop.DelaySeconds = v));
                    detail.Children.Add(new TextBlock { Text = "secondes", VerticalAlignment = VerticalAlignment.Center });
                }
            }
            rhythm.SelectionChanged += (_, _) => { if ((rhythm.SelectedItem as ComboBoxItem)?.Tag is SpawnRhythm r) { stop.Rhythm = r; DrawDetail(); } };
            DrawDetail();
            var side = new ComboBox { Width = 170 };
            AutomationProperties.SetName(side, $"Côté d'arrivée de l'étape {i + 1}");
            foreach (var s in Sides) side.Items.Add(new ComboBoxItem { Content = s.Label, Tag = s.Value });
            side.SelectedItem = side.Items.Cast<ComboBoxItem>().First(x => (SpawnSide)x.Tag == stop.Side);
            side.SelectionChanged += (_, _) => { if ((side.SelectedItem as ComboBoxItem)?.Tag is SpawnSide s) stop.Side = s; };
            box.Children.Add(Ui.Row(new TextBlock { Text = "Arrivée :", VerticalAlignment = VerticalAlignment.Center }, rhythm, detail));
            box.Children.Add(Ui.Row(new TextBlock { Text = "Côté :", VerticalAlignment = VerticalAlignment.Center }, side));

            // Objets cassables et ravitaillement.
            var crateKind = new ComboBox { Width = 190 };
            AutomationProperties.SetName(crateKind, $"Objet cassable de l'étape {i + 1}");
            foreach (var k in NewMapBuilder.CrateKinds) crateKind.Items.Add(new ComboBoxItem { Content = k.Label, Tag = k.Path });
            crateKind.SelectedItem = crateKind.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == stop.CrateKind) ?? crateKind.Items[0];
            crateKind.SelectionChanged += (_, _) => { if ((crateKind.SelectedItem as ComboBoxItem)?.Tag is string k) { stop.CrateKind = k; UpdStop(); DrawPreview(); } };
            var loot = new ComboBox { Width = 170 };
            AutomationProperties.SetName(loot, $"Contenu des objets de l'étape {i + 1}");
            foreach (var l in Loots) loot.Items.Add(new ComboBoxItem { Content = l.Label, Tag = l.Value });
            loot.SelectedItem = loot.Items.Cast<ComboBoxItem>().First(x => (CrateLoot)x.Tag == stop.Loot);
            var item = new ComboBox { Width = 200 };
            AutomationProperties.SetName(item, $"Objet précis de l'étape {i + 1}");
            foreach (var it in NewMapBuilder.LootItems) item.Items.Add(new ComboBoxItem { Content = it.Label, Tag = it.Path });
            item.SelectedItem = item.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == stop.LootItem) ?? item.Items[0];
            item.Visibility = stop.Loot == CrateLoot.Specific ? Visibility.Visible : Visibility.Collapsed;
            item.SelectionChanged += (_, _) => { if ((item.SelectedItem as ComboBoxItem)?.Tag is string it) { stop.LootItem = it; DrawPreview(); } };
            loot.SelectionChanged += (_, _) =>
            {
                if ((loot.SelectedItem as ComboBoxItem)?.Tag is not CrateLoot l) return;
                stop.Loot = l;
                item.Visibility = l == CrateLoot.Specific ? Visibility.Visible : Visibility.Collapsed;
                if (l == CrateLoot.Specific && (item.SelectedItem as ComboBoxItem)?.Tag is string it) stop.LootItem = it;
                UpdStop(); DrawPreview();
            };
            box.Children.Add(Ui.Row(new TextBlock { Text = "Objets :", VerticalAlignment = VerticalAlignment.Center },
                Stepper($"Objets cassables étape {i + 1}", stop.Crates, 0, NewMapBuilder.MaxCrates, v => { stop.Crates = v; UpdStop(); DrawPreview(); }),
                crateKind, new TextBlock { Text = "contenant", VerticalAlignment = VerticalAlignment.Center }, loot, item));
            // Animation du jeu au début de l'étape.
            var evt = new ComboBox { Width = 330 };
            AutomationProperties.SetName(evt, $"Événement de l'étape {i + 1}");
            foreach (var ev in MapEffects.Events) evt.Items.Add(new ComboBoxItem { Content = ev.Label, Tag = ev.Value });
            evt.SelectedItem = evt.Items.Cast<ComboBoxItem>().First(x => (StopEvent)x.Tag == stop.Event);
            evt.SelectionChanged += (_, _) => { if ((evt.SelectedItem as ComboBoxItem)?.Tag is StopEvent v) stop.Event = v; };
            box.Children.Add(Ui.Row(new TextBlock { Text = "Événement 🧪 :", VerticalAlignment = VerticalAlignment.Center }, evt));
            UpdStop();
            card.Children.Add(Ui.Card(box, i % 2 == 0 ? Ui.Res("Orange") : Ui.Res("Violet")));
        }
        card.Children.Add(Ui.Row(Ui.Button("➕ Ajouter une étape", (_, _) =>
        {
            if (spec.Stops.Count >= NewMapBuilder.MaxStops) { MainWindow.ShowWarning($"Au plus {NewMapBuilder.MaxStops} étapes."); return; }
            var stop = new MapStop();
            NewMapBuilder.ApplyPreset(stop, 1, DefaultEnemies());
            spec.Stops.Add(stop); Resize(spec); DrawEditor();
        })));
        card.Children.Add(Ui.Muted("La difficulté choisie dans le jeu ajoute encore des ennemis, comme dans les niveaux d'origine."));
        card.Children.Add(Ui.Muted("🧪 Événements (à l'essai) : la grille de cellule du niveau 2 (la moitié des ennemis de l'étape en sort, 4 au plus), la porte qu'un Donovan défonce (début du niveau 1), ou deux lance-flammes de la Survie aux bords de la zone de combat. Ces objets apportent leur propre image : pas besoin de les dessiner."));
        card.Children.Add(totalText);
        UpdTotal();
        return card;
    }

    /// <summary>Après un ajout ou un retrait d'étape : la carte dessinée s'allonge ou raccourcit, les étapes restent régulièrement réparties.</summary>
    private void Resize(NewMapSpec spec)
    {
        if (spec.Source == NewMapSpec.SourceDrawn) spec.WidthPx = NewMapBuilder.WidthFor(spec.Stops.Count);
        NewMapBuilder.Spread(spec);
    }

    // ---------- Enregistrement ----------

    private async Task SaveAsync(bool play)
    {
        var studio = Services.Studio!;
        var lv = _edit!;
        var spec = lv.Map!;
        if (string.IsNullOrWhiteSpace(lv.Name)) { MainWindow.ShowWarning("Donnez un nom au niveau."); return; }
        if (studio.State.Levels.Any(l => l.Name == lv.Name && l.Id != lv.Id)) { MainWindow.ShowWarning($"Un niveau s'appelle déjà « {lv.Name} »."); return; }
        if (spec.Source is NewMapSpec.SourceImage or NewMapSpec.SourceAi && _pickedImage == null) { MainWindow.ShowWarning(spec.Source == NewMapSpec.SourceAi ? "Cliquez sur « ✨ Créer l'image » pour que l'IA crée la carte, ou prenez la carte dessinée par le logiciel." : "Choisissez l'image de la carte, ou prenez la carte dessinée par le logiciel."); return; }
        NewMapBuilder.Spread(spec);
        var known = _kinds.Select(k => k.Path).Concat(LevelBuilder.Bosses.Select(b => b.Path)).ToHashSet();
        try { NewMapBuilder.Validate(spec, known.Contains); }
        catch (InvalidDataException ex) { MainWindow.ShowWarning(ex.Message); return; }

        // L'image de la carte, rangée avec les données du logiciel (elle est ajoutée aux textures du jeu à l'application).
        var image = CurrentImage(spec);
        var lib = studio.LevelLibrary;
        bool ok = await MainWindow.Instance.RunBusy("Préparation de l'image de la carte…", _ => Task.Run(() => lib.Save(lv, image)), "🖼️");
        if (!ok) return;

        int idx = studio.State.Levels.FindIndex(l => l.Id == lv.Id);
        if (idx >= 0) studio.State.Levels[idx] = lv.Clone();
        else studio.State.Levels.Add(lv.Clone());
        if (idx < 0)
        {
            var slots = MyStorySlots.Normalize(studio.State.MyStoryIds, studio.State.Levels.Where(l => l.Id != lv.Id).ToList());
            if (MyStorySlots.AddIfRoom(slots, lv.Id)) studio.State.MyStoryIds = slots;
        }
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
            {
                if (active.Name == TestStoryName) await StoriesPage.UseStoryAsync(TestStory(lv));
                // « Mes niveaux » (jusqu'à 12 cartes) est longue à réécrire : pas à chaque enregistrement.
                else if (active.Name == MyStoryName)
                    MainWindow.Instance.SetStatus($"Niveau « {lv.Name} » enregistré 💾 — pour le mettre dans le jeu : « 🎮 Mettre dans le jeu » (colonne Histoire perso).");
                else await StoriesPage.UseStoryAsync(studio.State.Stories.FirstOrDefault(s => s.Name == active.Name));
            }
            Refresh();
        }
    }

    /// <summary>
    /// L'histoire « Mes niveaux » : un chapitre par niveau placé dans la colonne « 🎮 Histoire perso » (12 au plus),
    /// complétée dans le jeu par les chapitres d'origine. Mise à jour à chaque changement.
    /// </summary>
    private static CustomStory SyncMyStory(Sor4.Core.ModStudio studio)
    {
        var slots = MyStorySlots.Normalize(studio.State.MyStoryIds, studio.State.Levels);
        studio.State.MyStoryIds = slots;
        var story = studio.State.Stories.FirstOrDefault(s => s.Name == MyStoryName);
        if (story == null) { story = new CustomStory { Name = MyStoryName }; studio.State.Stories.Add(story); }
        story.Chapters = MyStorySlots.Chapters(slots, studio.State.Levels);
        if (story.Chapters.Count == 0) studio.State.Stories.Remove(story);
        return story;
    }

    /// <summary>Met ce seul niveau dans le jeu, en chapitre 1 : quelques secondes, toujours au même endroit.</summary>
    private async Task PlayAsync(string id)
    {
        var studio = Services.Studio!;
        var lv = studio.State.Levels.FirstOrDefault(l => l.Id == id);
        if (lv == null) return;
        SyncMyStory(studio);
        studio.SaveState();
        const int chapter = 1;
        if (await StoriesPage.UseStoryAsync(TestStory(lv)))
        {
            MainWindow.Instance.SetStatus($"Prêt ✅ : dans le jeu, « HISTOIRE PERSO » (ou « NIVEAUX PERSO », chapitre {chapter}).");
            if (MainWindow.Confirm($"Niveau « {lv.Name} » prêt ✅\n\nDans le jeu : « HISTOIRE PERSO » (chapitre 1), ou « NIVEAUX PERSO » puis le chapitre 1.\n\nLancer le jeu maintenant ?"))
                HomePage.Play();
        }
        Refresh();
    }

    private async Task DeleteAsync()
    {
        var studio = Services.Studio!;
        var lv = _edit!;
        if (!MainWindow.Confirm($"Supprimer le niveau « {lv.Name} » ?")) return;
        var stored = studio.State.Levels.FirstOrDefault(l => l.Id == lv.Id) ?? lv;
        await DeleteLevelsAsync(new[] { stored });
    }

    /// <summary>Supprime des niveaux : retirés des histoires, dossiers mis à la corbeille, histoire du jeu remise à jour.</summary>
    private async Task DeleteLevelsAsync(IReadOnlyList<CustomLevel> levels)
    {
        var studio = Services.Studio!;
        var ids = levels.Select(l => l.Id).ToHashSet();
        var paths = levels.SelectMany(l => l.StagePaths()).ToHashSet();
        studio.State.Levels.RemoveAll(l => ids.Contains(l.Id));
        foreach (var st in studio.State.Stories) foreach (var ch in st.Chapters) ch.RemoveAll(paths.Contains);
        foreach (var st in studio.State.Stories) st.Chapters.RemoveAll(c => c.Count == 0);
        studio.State.Stories.RemoveAll(s => s.Chapters.Count == 0);
        SyncMyStory(studio);
        studio.SaveState();
        var failed = new List<string>();
        foreach (var lv in levels)
        {
            try { studio.LevelLibrary.MoveToTrash(lv); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failed.Add($"« {lv.Name} » : {ex.Message}"); }
        }
        if (failed.Count > 0)
            MainWindow.ShowWarning("Ces dossiers de niveau n'ont pas pu aller dans « _corbeille » (ouverts dans l'Explorateur ?) :\n\n" + string.Join("\n", failed));
        var active = studio.State.Settings.Story;
        if (active?.Name == TestStoryName && !active.Chapters.Any(c => c.Any(paths.Contains))) { /* autre niveau à l'essai : rien à changer */ }
        else if (active != null)
            await StoriesPage.UseStoryAsync(studio.State.Stories.FirstOrDefault(s => s.Name == active.Name));
        _selected.ExceptWith(ids);
        if (_edit != null && ids.Contains(_edit.Id)) _edit = null;
        Refresh();
    }
}
