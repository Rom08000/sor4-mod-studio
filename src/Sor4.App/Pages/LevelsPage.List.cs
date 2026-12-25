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

// Page « Niveaux » : liste « Mes niveaux », colonne « Histoire perso », actions sur les cochés.
public sealed partial class LevelsPage
{
    /// <summary>Liste des niveaux (à gauche). Le niveau ouvert est surligné.</summary>
    private void FillList()
    {
        if (_list == null) return;
        _list.Children.Clear();
        var studio = Services.Studio!;
        if (studio.State.Levels.All(l => l.IsArena))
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
            if (lv.IsArena) continue;   // arènes de Survie : page Survie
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
        if (studio.State.Levels.Any(l => !l.IsArena))
        {
            _bulkAll = Ui.Button("☑️ Tout cocher", (_, _) =>
            {
                var all = studio.State.Levels.Where(l => !l.IsArena).Select(l => l.Id).ToList();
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
}
