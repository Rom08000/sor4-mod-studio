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
            ["mods"] = () => new ModsPage(),
            ["joueurs"] = () => new PlayersPage(),
            ["reglages"] = () => new SettingsPage(),
            ["aide"] = () => new HelpPage(),
        };
        Services.DetectGame();
        Services.GameChanged += () => { _pages.Clear(); Navigate(CurrentTag ?? "accueil"); };
        NavAccueil.IsChecked = true;
        Title = "SOR4 Mod Studio " + Services.Version;
        Services.Log("SOR4 Mod Studio " + Services.Version);
        Loaded += async (_, _) => await ReapplyIfOutdatedAsync();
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
            "mods" => NavMods, "joueurs" => NavJoueurs, "reglages" => NavReglages, "aide" => NavAide, _ => NavAccueil,
        };
        if (radio.IsChecked != true) radio.IsChecked = true;
    }

    public void SetStatus(string text) => StatusText.Text = text;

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
        Navigate("mods");
        if (_pages.TryGetValue("mods", out var p) && p is ModsPage mods)
            foreach (var a in archives) await mods.ImportArchiveAsync(a, null);
    }
}

/// <summary>Page qui se met à jour quand on l'affiche.</summary>
public interface IRefreshable
{
    void Refresh();
}
