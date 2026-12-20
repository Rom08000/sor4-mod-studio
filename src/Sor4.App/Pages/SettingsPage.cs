using System.IO;
using System.Windows;
using System.Windows.Controls;
using Sor4.Core.Tweaks;

namespace Sor4.App.Pages;

public sealed class SettingsPage : UserControl, IRefreshable
{
    private readonly StackPanel _root = new();
    private readonly Dictionary<string, CheckBox> _weapons = new();
    private CheckBox? _zan;
    private Slider? _health;

    public SettingsPage() => Content = Ui.Scroll(_root);

    public void Refresh() => _ = BuildAsync();

    private async Task BuildAsync()
    {
        _root.Children.Clear();
        _weapons.Clear();
        _root.Children.Add(Ui.Title("Réglages maison 🎛️"));
        var studio = Services.Studio;
        if (studio == null)
        {
            _root.Children.Add(Ui.Empty("🔍", "Choisissez d'abord le dossier du jeu dans l'Accueil."));
            return;
        }
        _root.Children.Add(Ui.Muted("Lecture des personnages… ⏳"));
        IReadOnlyList<PlayableCharacter> chars;
        try { chars = await Task.Run(studio.ReadPlayables); }
        catch (Exception ex)
        {
            _root.Children.RemoveAt(1);
            _root.Children.Add(Ui.Empty("😵", "Impossible de lire les données du jeu : " + ex.Message));
            return;
        }
        _root.Children.RemoveAt(1);
        var s = studio.State.Settings;

        // Armes
        var weaponsPanel = Ui.Stack(
            Ui.Sub("🗡️ Ramasser les armes"),
            Ui.Muted("Cochez les personnages qui peuvent ramasser les armes. Les cases sont pré-remplies avec le jeu d'origine (ou le mod actif). Roo reçoit aussi ses coups avec arme ; Shiva (SOR3) ramasse mais ne peut pas s'en servir (aucune animation dans le jeu)."));
        var grid = new WrapPanel();
        foreach (var c in chars)
        {
            bool value = s.CanPickupWeapons.TryGetValue(c.EntryName, out var v) ? v : c.CanPickupWeapons;
            var cb = new CheckBox { Content = c.DisplayName + (c.CanPickupWeapons ? "" : "  (non, d'origine)"), IsChecked = value, Width = 260 };
            _weapons[c.EntryName] = cb;
            grid.Children.Add(cb);
        }
        weaponsPanel.Children.Add(grid);
        weaponsPanel.Children.Add(Ui.Row(
            Ui.Button("✅ Armes pour tous", (_, _) => { foreach (var cb in _weapons.Values) cb.IsChecked = true; }),
            Ui.Button("↩️ Comme à l'origine", (_, _) => { foreach (var c in chars) _weapons[c.EntryName].IsChecked = c.CanPickupWeapons; })));
        var zan = chars.FirstOrDefault(c => c.EntryName.EndsWith("chrsor3zan"));
        if (zan != null)
        {
            _zan = new CheckBox
            {
                Content = "🔵 Dr Zan garde les vraies armes (sinon il les transforme en boule d'énergie)",
                IsChecked = s.ZanKeepsRealWeapons, Margin = new Thickness(0, 12, 0, 0),
            };
            weaponsPanel.Children.Add(_zan);
        }
        _root.Children.Add(Ui.Card(weaponsPanel, Ui.Res("Orange")));

        // Vie
        var label = Ui.Text("", 22, FontWeights.Black, Ui.Res("Orange"));
        _health = new Slider
        {
            Minimum = 50, Maximum = 300, TickFrequency = 10, IsSnapToTickEnabled = true,
            Value = Math.Round(s.HealthMultiplier * 100), Width = 520, Margin = new Thickness(0, 8, 0, 0),
        };
        void Update() => label.Text = $"❤️ {_health.Value:0} %  (vie max {_health.Value:0} au lieu de 100)";
        _health.ValueChanged += (_, _) => Update();
        Update();
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("❤️ Vie des personnages jouables"),
            Ui.Muted("S'applique à tous les personnages jouables. La page Joueurs permet aussi un réglage par personnage."),
            label, _health,
            Ui.Muted("⚔️ Dégâts des ennemis : prévu dans une prochaine version.")), Ui.Res("Rouge")));

        _root.Children.Add(Ui.Row(
            Ui.Button("💾 Appliquer", async (_, _) => await ApplyAsync(), big: true),
            Ui.Button("🔄 Tout remettre à 100 %", (_, _) =>
            {
                foreach (var c in chars) _weapons[c.EntryName].IsChecked = c.CanPickupWeapons;
                if (_zan != null) _zan.IsChecked = false;
                _health.Value = 100;
            })));
    }

    private async Task ApplyAsync()
    {
        var studio = Services.Studio!;
        var s = studio.State.Settings.Clone();
        s.CanPickupWeapons = _weapons.ToDictionary(k => k.Key, k => k.Value.IsChecked == true);
        s.ZanKeepsRealWeapons = _zan?.IsChecked == true;
        s.HealthMultiplier = (_health?.Value ?? 100) / 100.0;
        bool ok = await MainWindow.Instance.RunBusy("Application des réglages…", _ => Task.Run(() => studio.ApplySettings(s)), "🛠️");
        if (ok)
        {
            MainWindow.Instance.SetStatus("Réglages appliqués et vérifiés ✅");
            MainWindow.ShowInfo("Réglages appliqués ✅\n\nLancez le jeu avec « Jouer » dans l'Accueil. Pour annuler : « Revenir au jeu d'origine ».");
        }
    }
}

public sealed class HelpPage : UserControl
{
    public HelpPage()
    {
        string manual;
        try
        {
            using var s = typeof(HelpPage).Assembly.GetManifestResourceStream("MANUEL.md")!;
            manual = new StreamReader(s).ReadToEnd();
        }
        catch { manual = "Manuel introuvable."; }
        var text = new TextBox
        {
            Text = manual, IsReadOnly = true, TextWrapping = TextWrapping.Wrap, BorderThickness = new Thickness(0),
            Background = Ui.Res("Panneau"), FontFamily = new System.Windows.Media.FontFamily("Segoe UI, Segoe UI Emoji"),
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, Padding = new Thickness(16),
        };
        var top = Ui.Stack(
            Ui.Title("Aide ❓"),
            Ui.Muted("Le manuel complet est ci-dessous. Fichiers de SOR4 Mod Studio (sauvegardes, mods, journal) : " + Services.Paths.Root),
            Ui.Row(Ui.Button("📂 Ouvrir le dossier de SOR4 Mod Studio", (_, _) =>
            {
                Directory.CreateDirectory(Services.Paths.Root);
                try { Sor4.Core.Game.GameLauncher.OpenUrl(Services.Paths.Root); } catch (Exception ex) { MainWindow.ShowWarning(ex.Message); }
            })));
        top.Margin = new Thickness(0, 0, 0, 12);
        DockPanel.SetDock(top, Dock.Top);
        Content = new DockPanel { Children = { top, text } };
    }
}
