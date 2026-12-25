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
public sealed partial class LevelsPage : UserControl, IRefreshable, IShotStep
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

}
