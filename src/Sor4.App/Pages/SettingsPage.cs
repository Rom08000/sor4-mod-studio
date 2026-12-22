using System.IO;
using System.Windows;
using System.Windows.Controls;
using Sor4.Core.Tweaks;

namespace Sor4.App.Pages;

public sealed class SettingsPage : UserControl, IRefreshable
{
    private readonly StackPanel _root = new();
    private readonly Dictionary<string, CheckBox> _weapons = new();
    private CheckBox? _zan, _shiva;
    private Slider? _health, _food, _durability, _enemyDmg, _enemyHp;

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
            Ui.Muted("Cochez les personnages qui peuvent ramasser les armes. Les cases sont pré-remplies avec le jeu d'origine (ou le mod actif). Roo reçoit aussi ses coups avec arme ; Shiva (SOR3) ramasse mais ne peut pas s'en servir (aucune animation dans le jeu). Shiva (SOR4) lance l'arme dès qu'il la ramasse, comme à l'origine : voir l'essai ci-dessous."));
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
        if (chars.Any(c => c.EntryName == Sor4.Core.Tweaks.ShivaHoldsWeaponsTweak.Shiva))
        {
            _shiva = new CheckBox
            {
                Content = "🧪 Essai : Shiva (SOR4) garde l'arme en main et frappe avec (au lieu de la lancer aussitôt)",
                IsChecked = s.ShivaHoldsWeapons, Margin = new Thickness(0, 8, 0, 0),
            };
            weaponsPanel.Children.Add(_shiva);
            weaponsPanel.Children.Add(Ui.Muted("Essai 8 : il ramasse avec le geste ordinaire, garde l'arme, frappe avec (poussée de paume, arme à l'horizontale) et la lance avec son geste d'origine. Il peut toujours lancer l'arme avec la touche. Le jeu n'a aucune image de Shiva avec une arme : elle peut flotter près de lui."));
        }
        _root.Children.Add(Ui.Card(weaponsPanel, Ui.Res("Orange")));

        // Vie
        var label = Ui.Text("", 22, FontWeights.Black, Ui.Res("Orange"));
        _health = new Slider
        {
            HorizontalAlignment = HorizontalAlignment.Left,
            Minimum = 50, Maximum = 300, TickFrequency = 10, IsSnapToTickEnabled = true,
            Value = Math.Round(s.HealthMultiplier * 100), Width = 520, Margin = new Thickness(0, 8, 0, 0),
        };
        void Update() => label.Text = $"❤️ {_health.Value:0} %  (vie max {_health.Value:0} au lieu de 100)";
        _health.ValueChanged += (_, _) => Update();
        Update();
        // Nourriture et armes
        var foodLabel = Ui.Text("", 18, FontWeights.Black, Ui.Res("Orange"));
        var durLabel = Ui.Text("", 18, FontWeights.Black, Ui.Res("Orange"));
        _food = new Slider { HorizontalAlignment = HorizontalAlignment.Left, Minimum = 100, Maximum = 300, TickFrequency = 25, IsSnapToTickEnabled = true, Value = Math.Round(s.FoodMultiplier * 100), Width = 520 };
        _durability = new Slider { HorizontalAlignment = HorizontalAlignment.Left, Minimum = 100, Maximum = 500, TickFrequency = 50, IsSnapToTickEnabled = true, Value = Math.Round(s.WeaponDurabilityMultiplier * 100), Width = 520 };
        void UpdObj()
        {
            foodLabel.Text = $"🍗 Soin de la nourriture : {_food.Value:0} %  (pomme {30 * _food.Value / 100:0}, poulet {_food.Value:0})";
            durLabel.Text = $"🔨 Solidité des armes : {_durability.Value:0} %";
        }
        _food.ValueChanged += (_, _) => UpdObj(); _durability.ValueChanged += (_, _) => UpdObj();
        UpdObj();
        var objCard = Ui.Card(Ui.Stack(
            Ui.Sub("🍗 Nourriture et armes"),
            Ui.Muted("La nourriture soigne davantage ; les armes encaissent plus de coups avant de casser. Les objets à usage unique (shuriken, brique…) ne changent pas."),
            foodLabel, _food, durLabel, _durability), Ui.Res("Orange"));

        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("❤️ Vie des personnages jouables"),
            Ui.Muted("S'applique à tous les personnages jouables. La page Joueurs permet aussi un réglage par personnage."),
            label, _health), Ui.Res("Rouge")));

        // Ennemis
        var dmgLabel = Ui.Text("", 18, FontWeights.Black, Ui.Res("Rouge"));
        var ehpLabel = Ui.Text("", 18, FontWeights.Black, Ui.Res("Rouge"));
        _enemyDmg = new Slider { HorizontalAlignment = HorizontalAlignment.Left, Minimum = 25, Maximum = 200, TickFrequency = 25, IsSnapToTickEnabled = true, Value = Math.Round(s.EnemyDamageMultiplier * 100), Width = 520 };
        _enemyHp = new Slider { HorizontalAlignment = HorizontalAlignment.Left, Minimum = 25, Maximum = 300, TickFrequency = 25, IsSnapToTickEnabled = true, Value = Math.Round(s.EnemyHealthMultiplier * 100), Width = 520 };
        void UpdEn()
        {
            dmgLabel.Text = $"👊 Dégâts des ennemis : {_enemyDmg.Value:0} %";
            ehpLabel.Text = $"💪 Vie des ennemis : {_enemyHp.Value:0} %";
        }
        _enemyDmg.ValueChanged += (_, _) => UpdEn(); _enemyHp.ValueChanged += (_, _) => UpdEn();
        UpdEn();
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("👊 Ennemis"),
            Ui.Muted("Coups au corps à corps des ennemis et des boss, et leur vie. Les projectiles (couteaux lancés, tirs) gardent leurs dégâts d'origine. Le nombre d'ennemis arrivera plus tard."),
            dmgLabel, _enemyDmg, ehpLabel, _enemyHp), Ui.Res("Rouge")));

        _root.Children.Add(objCard);

        // Reprise en Survie
        var sr = studio.State.SurvivalResume;
        var srOn = new CheckBox { Content = "🔁 Activer la reprise en Survie", IsChecked = sr.Enabled, FontWeight = FontWeights.Bold };
        var livesLabel = Ui.Text("", 18, FontWeights.Black, Ui.Res("Violet"));
        var starsLabel = Ui.Text("", 18, FontWeights.Black, Ui.Res("Violet"));
        var lives = new Slider { HorizontalAlignment = HorizontalAlignment.Left, Minimum = 1, Maximum = 9, TickFrequency = 1, IsSnapToTickEnabled = true, Value = sr.Lives, Width = 360 };
        var stars = new Slider { HorizontalAlignment = HorizontalAlignment.Left, Minimum = 0, Maximum = 25, TickFrequency = 1, IsSnapToTickEnabled = true, Value = sr.Stars, Width = 360 };
        void UpdSr()
        {
            livesLabel.Text = $"💖 {lives.Value:0} reprise(s) par partie";
            starsLabel.Text = $"⭐ au moins {stars.Value:0} étoile(s) au départ et à chaque reprise";
        }
        void SaveSr()
        {
            sr.Enabled = srOn.IsChecked == true; sr.Lives = (int)lives.Value; sr.Stars = (int)stars.Value;
            studio.SaveState();
        }
        lives.ValueChanged += (_, _) => { UpdSr(); SaveSr(); };
        stars.ValueChanged += (_, _) => { UpdSr(); SaveSr(); };
        srOn.Checked += (_, _) => SaveSr(); srOn.Unchecked += (_, _) => SaveSr();
        UpdSr();
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("🔁 Reprise en Survie"),
            Ui.Muted("Quand vous mourez en Survie, votre personnage revient sur place, au même niveau et avec les bonus déjà choisis, tant qu'il reste des reprises. Le jeu n'affiche pas ce compteur en Survie : la barre d'état de l'appli indique chaque reprise. Laissez l'appli ouverte pendant la partie. Aucun fichier du jeu n'est modifié ; s'applique tout de suite, sans « Appliquer »."),
            srOn, livesLabel, lives, starsLabel, stars), Ui.Res("Violet")));

        // Profils en un clic : remplissent les cases et curseurs ; « Appliquer » écrit les réglages.
        void Profile(bool allWeapons, double health, bool resume, int rLives, int rStars, string name, double food = 100, double dur = 100, double eDmg = 100, double eHp = 100)
        {
            _enemyDmg!.Value = eDmg; _enemyHp!.Value = eHp;
            _food!.Value = food; _durability!.Value = dur;
            foreach (var c in chars) _weapons[c.EntryName].IsChecked = allWeapons || c.CanPickupWeapons;
            _health!.Value = health;
            srOn.IsChecked = resume; lives.Value = rLives; stars.Value = rStars;
            MainWindow.Instance.SetStatus($"Profil « {name} » prêt : cliquez sur « 💾 Appliquer » pour l'écrire dans le jeu.");
        }
        _root.Children.Insert(1, Ui.Card(Ui.Stack(
            Ui.Sub("🎚️ Profils en un clic"),
            Ui.Muted("Remplit les réglages ci-dessous d'un coup. Vous pouvez ensuite les ajuster, puis cliquez sur « 💾 Appliquer »."),
            Ui.Row(
                Ui.Button("😌 Détente", (_, _) => Profile(true, 200, true, 5, 5, "Détente", 200, 300, 50, 75)),
                Ui.Button("👨‍👩‍👧 Famille", (_, _) => Profile(true, 150, true, 3, 3, "Famille", 150, 200, 75, 100)),
                Ui.Button("🔥 Difficile", (_, _) => Profile(false, 75, false, 1, 0, "Difficile", 100, 100, 150, 150)),
                Ui.Button("🎮 Jeu d'origine", (_, _) => Profile(false, 100, false, 3, 1, "Jeu d'origine")))), Ui.Res("Violet")));

        // Copies de la sauvegarde du jeu
        _root.Children.Add(BuildSavesCard());

        _root.Children.Add(Ui.Row(
            Ui.Button("💾 Appliquer", async (_, _) => await ApplyAsync(), big: true),
            Ui.Button("🔄 Tout remettre à 100 %", (_, _) =>
            {
                foreach (var c in chars) _weapons[c.EntryName].IsChecked = c.CanPickupWeapons;
                if (_zan != null) _zan.IsChecked = false;
                if (_shiva != null) _shiva.IsChecked = false;
                _health.Value = 100; _food.Value = 100; _durability.Value = 100; _enemyDmg.Value = 100; _enemyHp.Value = 100;
            })));
    }

    private UIElement BuildSavesCard()
    {
        var saves = new Sor4.Core.Game.SaveGames(Path.Combine(Services.Paths.Root, "parties"));
        var list = new StackPanel();
        void Fill()
        {
            list.Children.Clear();
            var copies = saves.List();
            if (copies.Count == 0) { list.Children.Add(Ui.Muted("Aucune copie pour l'instant. 📭")); return; }
            foreach (var c in copies.Take(15))
            {
                var text = Ui.Text($"🗂️ {c.Date:dd/MM/yyyy HH:mm}  {c.Label}  ({Ui.Size(c.Size)})");
                text.VerticalAlignment = VerticalAlignment.Center; text.Width = 380;
                list.Children.Add(Ui.Row(text,
                    Ui.Button("↩️ Revenir à cette copie", (_, _) =>
                    {
                        if (!MainWindow.Confirm($"Remettre la sauvegarde du {c.Date:dd/MM/yyyy HH:mm} ?\n\nVotre sauvegarde actuelle sera d'abord copiée (« avant retour »), rien n'est perdu. Le jeu doit être fermé.")) return;
                        try { saves.Restore(c); Fill(); MainWindow.Instance.SetStatus("Sauvegarde remise ✅"); MainWindow.ShowInfo("Sauvegarde remise ✅\n\nSi Steam signale un conflit de sauvegarde au lancement, choisissez la version de cet ordinateur (« locale »)."); }
                        catch (Exception ex) { MainWindow.ShowWarning(ex.Message); }
                    }),
                    Ui.IconButton("\uE74D", "Supprimer cette copie", (_, _) =>
                    {
                        if (!MainWindow.Confirm("Supprimer cette copie ?")) return;
                        try { saves.Delete(c); Fill(); } catch (Exception ex) { MainWindow.ShowWarning(ex.Message); }
                    })));
            }
        }
        Fill();
        return Ui.Card(Ui.Stack(
            Ui.Sub("🗂️ Vos parties (sauvegarde du jeu)"),
            Ui.Muted(saves.HasSave
                ? "Copiez votre progression avant d'essayer un mod ou un réglage, et revenez-y à tout moment. Copies gardées dans le dossier de SOR4 Mod Studio."
                : "Sauvegarde du jeu introuvable : lancez le jeu une fois pour la créer."),
            Ui.Row(Ui.Button("📸 Copier ma sauvegarde maintenant", (_, _) =>
            {
                try { var c = saves.Backup(); Fill(); MainWindow.Instance.SetStatus($"Sauvegarde copiée ({c.Date:HH:mm}) 📸"); }
                catch (Exception ex) { MainWindow.ShowWarning(ex.Message); }
            })),
            list), Ui.Res("Orange"));
    }

    private async Task ApplyAsync()
    {
        var studio = Services.Studio!;
        var s = studio.State.Settings.Clone();
        s.CanPickupWeapons = _weapons.ToDictionary(k => k.Key, k => k.Value.IsChecked == true);
        s.ZanKeepsRealWeapons = _zan?.IsChecked == true;
        s.ShivaHoldsWeapons = _shiva?.IsChecked == true;
        s.HealthMultiplier = (_health?.Value ?? 100) / 100.0;
        s.FoodMultiplier = (_food?.Value ?? 100) / 100.0;
        s.WeaponDurabilityMultiplier = (_durability?.Value ?? 100) / 100.0;
        s.EnemyDamageMultiplier = (_enemyDmg?.Value ?? 100) / 100.0;
        s.EnemyHealthMultiplier = (_enemyHp?.Value ?? 100) / 100.0;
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
