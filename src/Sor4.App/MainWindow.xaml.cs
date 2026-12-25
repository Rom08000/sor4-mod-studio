using Sor4.Core.Update;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media.Animation;
using Sor4.App.Pages;
using Sor4.Core;
using Sor4.Core.Mods;

namespace Sor4.App;

public partial class MainWindow : Window
{
    public static MainWindow Instance { get; private set; } = null!;

    private readonly Dictionary<string, Func<UserControl>> _factories;
    private readonly Dictionary<string, UserControl> _pages = new();

    public MainWindow()
    {
        Instance = this;
        InitializeComponent();
        _factories = new()
        {
            ["accueil"] = () => new HomePage(),
            ["demarrage"] = () => new SetupPage(),
            ["assistant"] = () => new AssistantPage(),
            ["mods"] = () => new ModsPage(),
            ["joueurs"] = () => new PlayersPage(),
            ["personnages"] = () => new CharactersPage(),
            ["histoires"] = () => new StoriesPage(),
            ["niveaux"] = () => new LevelsPage(),
            ["survie"] = () => new SurvivalPage(),
            ["reglages"] = () => new SettingsPage(),
            ["aide"] = () => new HelpPage(),
        };
        Services.DetectGame();
        SurvivalMonitor.Start();
        Services.GameChanged += () => { _pages.Clear(); Navigate(CurrentTag ?? "accueil"); };
        NavAccueil.IsChecked = true;
        Title = "SOR4 Mod Studio " + Services.Version;
        VersionText.Text = "version " + (Sor4.Core.Update.UpdateChecker.ParseVersion(Services.Version)?.ToString() ?? Services.Version);
        Services.Log("SOR4 Mod Studio " + Services.Version);
        if (ShotDir != null) PrepareShotMode();
        Loaded += async (_, _) =>
        {
            if (ShotDir != null) { await ShotTourAsync(); return; }
            await ReapplyIfOutdatedAsync();
            await CheckForUpdateAsync();
        };
    }

    private UpdateInfo? _update;

    /// <summary>
    /// Bouton « Vérifier les mises à jour » : même vérification qu'au démarrage, sans fermer l'appli.
    /// Le résultat s'affiche toujours (à jour, nouvelle version, ou pas de réseau) ; si une version existe,
    /// la question « Passer à la version… ? » est posée tout de suite.
    /// </summary>
    private async void OnCheckUpdateClick(object sender, RoutedEventArgs e)
    {
        CheckUpdateButton.IsEnabled = false;
        CheckUpdateButton.Content = "🔄  Recherche…";
        SetStatus("Recherche d'une nouvelle version…");
        try
        {
            var result = await CheckForUpdateAsync();
            if (result == UpdateCheck.Available) OnUpdateClick(sender, e);
            else if (result == UpdateCheck.UpToDate) SetStatus($"Vous avez la dernière version ({Services.Version}) ✅");
            else SetStatus("Impossible de vérifier les mises à jour (pas de connexion ?). Réessayez plus tard.");
        }
        finally
        {
            CheckUpdateButton.IsEnabled = true;
            CheckUpdateButton.Content = "🔄  Vérifier les mises à jour";
        }
    }

    private enum UpdateCheck { UpToDate, Available, Failed }

    /// <summary>Vérifie s'il existe une version plus récente ; sans réseau, rien ne s'affiche au démarrage.</summary>
    private async Task<UpdateCheck> CheckForUpdateAsync()
    {
        if (Environment.ProcessPath is { } exe) UpdateChecker.CleanupOld(exe);
        var current = UpdateChecker.ParseVersion(Services.Version);
        if (current == null) return UpdateCheck.Failed;
        try
        {
            _update = await new UpdateChecker(currentVersion: current.ToString()).CheckAsync(current);
        }
        catch (Exception ex)
        {
            Services.Log("Vérification des mises à jour impossible : " + ex.Message);
            return UpdateCheck.Failed;
        }
        if (_update == null) { Services.Log("Mises à jour : version à jour."); return UpdateCheck.UpToDate; }
        Services.Log($"Mise à jour disponible : {_update.Version}");
        ShowUpdateBubble(_update);
        SetStatus($"Une nouvelle version ({_update.Version}) est disponible 🎉");
        return UpdateCheck.Available;
    }

    /// <summary>Remplace « Vérifier les mises à jour » par la bulle, et prépare la fiche ⓘ des nouveautés (extrait du CHANGELOG).</summary>
    private void ShowUpdateBubble(UpdateInfo u)
    {
        UpdateBubbleText.Text = "Mise à jour disponible";
        UpdateButton.ToolTip = $"Installer la version {u.Version} (vous avez la {Services.Version})";
        UpdateNotesTitle.Text = $"✨ Nouveautés jusqu'à la version {u.Version}";
        UpdateNotesPanel.Children.Clear();
        var lines = UpdateChecker.ReadableNotes(u.Notes);
        if (lines.Count == 0) lines.Add(("Voir la page des versions : " + u.PageUrl, false));
        foreach (var (text, title) in lines)
            UpdateNotesPanel.Children.Add(new TextBlock
            {
                Text = text, TextWrapping = TextWrapping.Wrap,
                FontWeight = title ? FontWeights.Bold : FontWeights.Normal,
                FontSize = title ? 12.5 : 12,
                Foreground = (System.Windows.Media.Brush)FindResource(title ? "Orange" : "Texte"),
                Margin = title ? new Thickness(0, 6, 0, 2) : new Thickness(6, 1, 0, 1),
            });
        CheckUpdateButton.Visibility = Visibility.Collapsed;
        UpdateBubble.Visibility = Visibility.Visible;
    }

    private async void OnUpdateClick(object sender, RoutedEventArgs e)
    {
        if (_update is not { } u || Environment.ProcessPath is not { } exe) return;
        string notes = string.Join("\n", UpdateChecker.ReadableNotes(u.Notes).Select(l => l.Text));
        if (notes.Length > 600) notes = notes[..600] + "…\n(tout est dans la bulle ⓘ)";
        if (!Confirm($"Passer de la version {Services.Version} à la version {u.Version} ?\n\n{notes}\n\n" +
                     "L'appli va télécharger la nouvelle version, vérifier qu'elle est identique à celle publiée, puis redémarrer. " +
                     "Vos mods et réglages sont conservés."))
            return;
        string dl = exe + ".new";
        bool ok = await RunBusy($"Téléchargement de la version {u.Version}…",
            p => new UpdateChecker(currentVersion: Services.Version).DownloadAsync(u, dl, p), "⬆️");
        if (!ok) return;
        try
        {
            UpdateChecker.SwapExecutable(exe, dl);
        }
        catch (Exception ex)
        {
            Services.Log("Remplacement de l'exe impossible : " + ex);
            ShowWarning("La nouvelle version est téléchargée mais n'a pas pu remplacer l'ancienne 😕\n\n" + ex.Message +
                        "\n\nVous pouvez la récupérer sur " + UpdateChecker.ReleasesPage);
            return;
        }
        Services.Log($"Mise à jour installée : {u.Version}, redémarrage.");
        System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo(exe) { UseShellExecute = false });
        Application.Current.Shutdown();
    }

    /// <summary>
    /// Après une mise à jour de l'appli, les réglages déjà appliqués sont réécrits avec le nouveau moteur,
    /// sans que l'utilisateur ait à cliquer sur « Appliquer ».
    /// </summary>
    private async Task ReapplyIfOutdatedAsync()
    {
        var studio = Services.Studio;
        if (studio == null || !studio.SettingsOutdated) return;
        Services.Log("Réglages écrits par une version précédente : mise à jour automatique.");
        bool ok = await RunBusy("Mise à jour de vos réglages pour cette nouvelle version…",
            _ => Task.Run(() => studio.ApplySettings(studio.State.Settings)), "🛠️");
        if (ok)
        {
            Services.Log("Réglages mis à jour automatiquement.");
            SetStatus("Réglages mis à jour pour la version " + Services.Version + " ✅");
        }
    }

    private string? CurrentTag { get; set; }

    private void OnNav(object sender, RoutedEventArgs e)
    {
        if (sender is RadioButton { Tag: string tag }) Navigate(tag);
    }

    public void Navigate(string tag)
    {
        CurrentTag = tag;
        if (!_pages.TryGetValue(tag, out var page)) _pages[tag] = page = _factories[tag]();
        if (page is IRefreshable r) r.Refresh();
        PageHost.Content = page;
        // Micro-animation d'entrée
        page.Opacity = 0;
        page.BeginAnimation(OpacityProperty, new DoubleAnimation(0, 1, TimeSpan.FromMilliseconds(220)));
        var radio = tag switch
        {
            "demarrage" => NavDemarrage, "assistant" => NavAssistant, "mods" => NavMods, "joueurs" => NavJoueurs, "personnages" => NavPersos, "histoires" => NavHistoires, "niveaux" => NavNiveaux, "survie" => NavSurvie, "reglages" => NavReglages, "aide" => NavAide, _ => NavAccueil,
        };
        if (radio.IsChecked != true) radio.IsChecked = true;
    }

    public void SetStatus(string text) => StatusText.Text = text;

    /// <summary>Change le texte du voile « occupé » pendant une tâche longue (appelable depuis n'importe quel fil).</summary>
    public void SetBusyText(string text) => Dispatcher.Invoke(() => BusyText.Text = text);

    /// <summary>Exécute une tâche longue avec le voile « occupé » ; affiche les erreurs en français.</summary>
    public async Task<bool> RunBusy(string message, Func<IProgress<double>, Task> work, string emoji = "🥊")
    {
        BusyText.Text = message;
        BusyEmoji.Text = emoji;
        BusyProgress.IsIndeterminate = true;
        BusyProgress.Value = 0;
        BusyOverlay.Visibility = Visibility.Visible;
        var spin = new DoubleAnimation(-12, 12, TimeSpan.FromMilliseconds(380)) { AutoReverse = true, RepeatBehavior = RepeatBehavior.Forever };
        BusyRotate.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, spin);
        var progress = new Progress<double>(v =>
        {
            if (v < 0) { BusyProgress.IsIndeterminate = true; return; }
            BusyProgress.IsIndeterminate = false;
            BusyProgress.Value = v * 100;
        });
        try
        {
            await work(progress);
            return true;
        }
        catch (GameRunningException ex)
        {
            ShowWarning(ex.Message);
            return false;
        }
        catch (Exception ex)
        {
            Services.Log(message + " — échec : " + ex);
            ShowWarning("Ça n'a pas marché 😕\n\n" + ex.Message);
            return false;
        }
        finally
        {
            BusyRotate.BeginAnimation(System.Windows.Media.RotateTransform.AngleProperty, null);
            BusyOverlay.Visibility = Visibility.Collapsed;
        }
    }

    public static void ShowWarning(string text) => ThemedDialog.Show(text, DialogKind.Warning);

    public static void ShowInfo(string text) => ThemedDialog.Show(text, DialogKind.Info);

    public static bool Confirm(string text) => ThemedDialog.Ask(text);

    // ---------- Glisser-déposer d'archives ----------

    private void OnDragOver(object sender, DragEventArgs e)
    {
        e.Effects = e.Data.GetDataPresent(DataFormats.FileDrop) ? DragDropEffects.Copy : DragDropEffects.None;
        e.Handled = true;
    }

    private async void OnDrop(object sender, DragEventArgs e)
    {
        if (e.Data.GetData(DataFormats.FileDrop) is not string[] files) return;
        var archives = files.Where(ModLibrary.IsSupportedArchive).ToList();
        if (archives.Count == 0)
        {
            ShowWarning("Déposez une archive de mod (.zip, .7z ou .rar).");
            return;
        }
        if (Services.Studio == null) { ShowWarning("Choisissez d'abord le dossier du jeu dans l'Accueil, puis déposez à nouveau le mod."); return; }
        Navigate("mods");
        try
        {
            if (_pages.TryGetValue("mods", out var p) && p is ModsPage mods)
                foreach (var a in archives) await mods.ImportArchiveAsync(a, null);
        }
        catch (Exception ex)
        {
            Services.Log("Glisser-déposer : " + ex);
            ShowWarning("Import impossible 😕\n\n" + ex.Message);
        }
    }
}

/// <summary>Page qui se met à jour quand on l'affiche.</summary>
public interface IRefreshable
{
    void Refresh();
}
