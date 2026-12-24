using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Sor4.Core.Game;
using Sor4.Core.Players;

namespace Sor4.App.Pages;

public sealed class PlayersPage : UserControl, IRefreshable
{
    private readonly StackPanel _root = new();
    private readonly List<PlayerCard> _cards = new();
    private readonly TextBlock _warnings = new() { TextWrapping = TextWrapping.Wrap, Foreground = Brushes.Gold, Margin = new Thickness(0, 4, 0, 8) };
    private RageBotsConfig? _bots;
    private ComboBox? _skill;
    private CheckBox? _pickups, _throws, _specials;
    private Slider? _food;

    public PlayersPage() => Content = Ui.Scroll(_root);

    public void Refresh()
    {
        _root.Children.Clear();
        _cards.Clear();
        _root.Children.Add(Ui.Title("Joueurs 👥"));
        var studio = Services.Studio;
        if (studio == null)
        {
            _root.Children.Add(Ui.Empty("🔍", "Choisissez d'abord le dossier du jeu dans l'Accueil."));
            return;
        }
        _root.Children.Add(Ui.Muted("De 1 à 4 joueurs, humains ou bots. Dans le jeu, la vie et les armes sont des réglages du PERSONNAGE : " +
                                    "si deux joueurs prennent le même personnage, ils partagent les mêmes réglages (le plus petit numéro décide)."));

        try { _bots = RageBotsConfig.Load(studio.Game); }
        catch (Exception ex) { _bots = null; Services.Log("SoR4Bots.ini illisible : " + ex.Message); }

        var saved = studio.State.Players;
        var setups = Enumerable.Range(1, 4).Select(n => saved.FirstOrDefault(p => p.Number == n) ?? new PlayerSetup
        {
            Number = n, Enabled = n <= 2, Kind = PlayerKind.Human,
            CharacterEntry = Roster.All[(n - 1) * 1 % Roster.All.Count].EntryName,
        }).ToList();
        if (saved.Count == 0) _bots?.FillPlayers(setups);

        var wrap = new WrapPanel();
        foreach (var s in setups)
        {
            var card = new PlayerCard(s, _bots != null, Validate);
            _cards.Add(card);
            wrap.Children.Add(card.Root);
        }
        _root.Children.Add(wrap);
        _root.Children.Add(_warnings);
        _root.Children.Add(BotsPanel());
        _root.Children.Add(Ui.Row(
            Ui.Button("▶  Appliquer et jouer", async (_, _) => await ApplyAsync(play: true), big: true),
            Ui.Button("💾 Appliquer seulement", async (_, _) => await ApplyAsync(play: false))));
        Validate();
    }

    private UIElement BotsPanel()
    {
        if (_bots == null)
        {
            return Ui.Card(Ui.Stack(
                Ui.Sub("🤖 Bots (mod « Rage Bots »)"),
                Ui.Muted("Le mod « Rage Bots » n'est pas installé : les bots ne sont pas disponibles. " +
                         "Installez le mod Rage Bots depuis l'onglet Mods (catalogue GameBanana, recherchez « Rage Bots »), puis revenez ici."),
                Ui.Row(Ui.Button("🧩 Aller aux Mods", (_, _) => MainWindow.Instance.Navigate("mods")))));
        }
        _skill = new ComboBox();
        _skill.Items.Add(new ComboBoxItem { Content = "😊 Facile", Tag = 0 });
        _skill.Items.Add(new ComboBoxItem { Content = "💪 Normal", Tag = 1 });
        _skill.SelectedIndex = _bots.BotSkill <= 0 ? 0 : 1;
        _pickups = new CheckBox { Content = "🍗 Les bots ramassent les objets (nourriture, armes)", IsChecked = _bots.UsePickups };
        _throws = new CheckBox { Content = "🎯 Les bots lancent leurs armes", IsChecked = _bots.WeaponThrows };
        _specials = new CheckBox { Content = "✨ Les bots utilisent leurs attaques spéciales", IsChecked = _bots.UseSpecials };
        var foodLabel = Ui.Muted("");
        _food = new Slider { HorizontalAlignment = HorizontalAlignment.Left, Minimum = 0, Maximum = 100, TickFrequency = 5, IsSnapToTickEnabled = true, Value = _bots.FoodLifePercent, Width = 300 };
        void Upd() => foodLabel.Text = $"Ils mangent quand leur vie descend sous {_food.Value:0} %";
        _food.ValueChanged += (_, _) => Upd();
        Upd();
        return Ui.Card(Ui.Stack(
            Ui.Sub("🤖 Bots (mod « Rage Bots » détecté)"),
            Ui.Muted("Ces réglages sont écrits dans x64\\SoR4Bots.ini (une copie de sauvegarde est faite avant la première modification). " +
                     "Rappel : le bot J3 a besoin du bot J2, le bot J4 du bot J3. En jeu, appuyez sur F7 pour faire venir les bots."),
            Ui.Row(Ui.Text("Niveau des bots : "), _skill), _pickups, _throws, _specials, foodLabel, _food), Ui.Res("Violet"));
    }

    private void Validate()
    {
        var setups = _cards.Select(c => c.Read()).ToList();
        var plan = PlayerPlanner.Resolve(setups);
        var msgs = plan.Warnings.ToList();
        if (_bots != null)
        {
            bool prev = true;
            foreach (var p in setups.Where(p => p.Number >= 2))
            {
                bool bot = p.Enabled && p.Kind == PlayerKind.Bot;
                if (bot && !prev) msgs.Add($"Rage Bots : le bot J{p.Number} ne démarrera que si J{p.Number - 1} est aussi un bot.");
                prev = bot;
            }
        }
        _warnings.Text = msgs.Count == 0 ? "" : "⚠️ " + string.Join("\n⚠️ ", msgs);
    }

    private async Task ApplyAsync(bool play)
    {
        var studio = Services.Studio!;
        var setups = _cards.Select(c => c.Read()).ToList();
        PlayerPlan? plan = null;
        int skill = (_skill?.SelectedItem as ComboBoxItem)?.Tag is int k ? k : 1;
        bool ok = await MainWindow.Instance.RunBusy("Préparation des joueurs…", _ => Task.Run(() =>
        {
            plan = studio.ApplyPlayers(setups, editBrain: b =>
            {
                if (_skill == null) return;
                b.BotSkill = skill;
                b.UsePickups = Dispatch(() => _pickups!.IsChecked == true);
                b.WeaponThrows = Dispatch(() => _throws!.IsChecked == true);
                b.UseSpecials = Dispatch(() => _specials!.IsChecked == true);
                b.FoodLifePercent = (int)Dispatch(() => _food!.Value);
            });
        }), "👥");
        if (!ok || plan == null) return;
        if (plan.Warnings.Count > 0) MainWindow.ShowInfo("Appliqué, avec ces remarques :\n\n• " + string.Join("\n• ", plan.Warnings));
        MainWindow.Instance.SetStatus("Joueurs prêts ✅");
        if (play)
        {
            try { GameLauncher.Play(studio.Game); MainWindow.Instance.SetStatus("Lancement du jeu… Bonne baston ! 🥊"); }
            catch (Exception ex) { MainWindow.ShowWarning(ex.Message); }
        }
    }

    private static T Dispatch<T>(Func<T> f) => Application.Current.Dispatcher.Invoke(f);

    /// <summary>Carte d'un joueur (J1 bleu, J2 rouge, J3 vert, J4 jaune).</summary>
    private sealed class PlayerCard
    {
        private readonly PlayerSetup _s;
        private readonly CheckBox _enabled;
        private readonly RadioButton _human, _bot;
        private readonly ComboBox _char = new() { Width = 220 };
        private readonly Slider _health;
        private readonly TextBlock _healthLabel = Ui.Muted("");
        private readonly CheckBox _weapons;
        private readonly ComboBox _color = new() { Width = 120 };
        private readonly ComboBox _aggr = new() { Width = 140 };
        private readonly Panel _botRow;

        public Border Root { get; }

        public PlayerCard(PlayerSetup s, bool botsAvailable, Action changed)
        {
            _s = s;
            var brush = Ui.Res("J" + s.Number);
            _enabled = new CheckBox { Content = $"Joueur {s.Number}", IsChecked = s.Enabled || s.Number == 1, IsEnabled = s.Number != 1, FontSize = 20, FontWeight = FontWeights.Black, Foreground = brush };
            string group = "type" + s.Number;
            _human = new RadioButton { Content = "🧑 Humain", GroupName = group, IsChecked = s.Kind == PlayerKind.Human || s.Number == 1 };
            _bot = new RadioButton { Content = "🤖 Bot", GroupName = group, IsChecked = s.Kind == PlayerKind.Bot && s.Number != 1, IsEnabled = botsAvailable && s.Number != 1 };
            if (!botsAvailable || s.Number == 1) _bot.ToolTip = s.Number == 1 ? "Le joueur 1 est toujours humain." : "Nécessite le mod Rage Bots.";
            foreach (var c in Roster.All) _char.Items.Add(new ComboBoxItem { Content = c.DisplayName, Tag = c.EntryName });
            _char.SelectedItem = _char.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == s.CharacterEntry) ?? _char.Items[0];
            _health = new Slider { HorizontalAlignment = HorizontalAlignment.Left, Minimum = 50, Maximum = 300, TickFrequency = 10, IsSnapToTickEnabled = true, Value = Math.Round(s.HealthMultiplier * 100), Width = 220 };
            _weapons = new CheckBox { Content = "🗡️ Peut ramasser les armes", IsChecked = s.CanPickupWeapons };
            _color.Items.Add(new ComboBoxItem { Content = "Par défaut", Tag = 0 });
            for (int i = 1; i <= 6; i++) _color.Items.Add(new ComboBoxItem { Content = "Couleur " + i, Tag = i });
            _color.SelectedIndex = Math.Clamp(s.Color, 0, 6);
            var aggrLabels = new Dictionary<string, string> { ["Low"] = "🙂 Faible", ["Normal"] = "😠 Normale", ["High"] = "🔥 Forte" };
            string cur = string.IsNullOrWhiteSpace(s.Aggression) ? "Normal" : s.Aggression.Trim();
            foreach (var a in RageBotsConfig.AggressionValues) _aggr.Items.Add(new ComboBoxItem { Content = aggrLabels.GetValueOrDefault(a, a), Tag = a });
            // Valeur inconnue écrite à la main dans SoR4Bots.ini : gardée telle quelle.
            if (!RageBotsConfig.AggressionValues.Contains(cur, StringComparer.OrdinalIgnoreCase)) _aggr.Items.Add(new ComboBoxItem { Content = cur, Tag = cur });
            _aggr.SelectedItem = _aggr.Items.Cast<ComboBoxItem>().First(i => string.Equals((string)i.Tag, cur, StringComparison.OrdinalIgnoreCase));
            AutomationProperties.SetName(_aggr, "Agressivité du bot");
            _botRow = Ui.Row(Ui.Muted("Tenue "), _color, Ui.Muted("  Agressivité "), _aggr);

            void Upd()
            {
                _healthLabel.Text = $"❤️ Vie : {_health.Value:0} %";
                _botRow.Visibility = _bot.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
                Root!.Opacity = _enabled.IsChecked == true ? 1 : 0.5;
                changed();
            }
            var body = Ui.Stack(
                _enabled,
                Ui.Row(_human, _bot),
                Ui.Row(Ui.Muted("Personnage "), _char),
                _healthLabel, _health, _weapons, _botRow);
            Root = new Border { Style = Ui.Style("Carte"), Width = 330, Margin = new Thickness(0, 0, 14, 14), BorderBrush = brush, BorderThickness = new Thickness(0, 5, 0, 0), Child = body };
            _enabled.Checked += (_, _) => Upd(); _enabled.Unchecked += (_, _) => Upd();
            _human.Checked += (_, _) => Upd(); _bot.Checked += (_, _) => Upd();
            _char.SelectionChanged += (_, _) => Upd();
            _health.ValueChanged += (_, _) => Upd();
            _weapons.Checked += (_, _) => Upd(); _weapons.Unchecked += (_, _) => Upd();
            Root.Loaded += (_, _) => Upd();
        }

        public PlayerSetup Read() => new()
        {
            Number = _s.Number,
            Enabled = _enabled.IsChecked == true,
            Kind = _bot.IsChecked == true ? PlayerKind.Bot : PlayerKind.Human,
            CharacterEntry = (string)((ComboBoxItem)_char.SelectedItem).Tag,
            HealthMultiplier = _health.Value / 100.0,
            CanPickupWeapons = _weapons.IsChecked == true,
            Color = (int)((ComboBoxItem)_color.SelectedItem).Tag,
            Aggression = (string?)(_aggr.SelectedItem as ComboBoxItem)?.Tag ?? "Normal",
        };
    }
}
