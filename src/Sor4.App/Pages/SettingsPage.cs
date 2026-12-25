using Sor4.Core.Ai;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Tweaks;

namespace Sor4.App.Pages;

public sealed partial class SettingsPage : UserControl, IRefreshable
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
        _root.Children.Add(Ui.Title("Réglages 🎛️"));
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
        var weaponsCard = Ui.Card(weaponsPanel, Ui.Res("Orange"));

        // Vie
        var label = Ui.Text("", 14, FontWeights.Black, Ui.Res("Orange"));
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
        var foodLabel = Ui.Text("", 14, FontWeights.Black, Ui.Res("Orange"));
        var durLabel = Ui.Text("", 14, FontWeights.Black, Ui.Res("Orange"));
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

        var healthCard = (Ui.Card(Ui.Stack(
            Ui.Sub("❤️ Vie des personnages jouables"),
            Ui.Muted("S'applique à tous les personnages jouables. La page Joueurs permet aussi un réglage par personnage."),
            label, _health), Ui.Res("Rouge")));

        // Ennemis
        var dmgLabel = Ui.Text("", 14, FontWeights.Black, Ui.Res("Rouge"));
        var ehpLabel = Ui.Text("", 14, FontWeights.Black, Ui.Res("Rouge"));
        _enemyDmg = new Slider { HorizontalAlignment = HorizontalAlignment.Left, Minimum = 25, Maximum = 200, TickFrequency = 25, IsSnapToTickEnabled = true, Value = Math.Round(s.EnemyDamageMultiplier * 100), Width = 520 };
        _enemyHp = new Slider { HorizontalAlignment = HorizontalAlignment.Left, Minimum = 25, Maximum = 300, TickFrequency = 25, IsSnapToTickEnabled = true, Value = Math.Round(s.EnemyHealthMultiplier * 100), Width = 520 };
        void UpdEn()
        {
            dmgLabel.Text = $"👊 Dégâts des ennemis : {_enemyDmg.Value:0} %";
            ehpLabel.Text = $"💪 Vie des ennemis : {_enemyHp.Value:0} %";
        }
        _enemyDmg.ValueChanged += (_, _) => UpdEn(); _enemyHp.ValueChanged += (_, _) => UpdEn();
        UpdEn();
        var enemiesCard = (Ui.Card(Ui.Stack(
            Ui.Sub("👊 Ennemis"),
            Ui.Muted("Coups au corps à corps des ennemis et des boss, et leur vie. Les projectiles (couteaux lancés, tirs) gardent leurs dégâts d'origine. Le nombre d'ennemis arrivera plus tard."),
            dmgLabel, _enemyDmg, ehpLabel, _enemyHp), Ui.Res("Rouge")));


        // Reprise en Survie
        var sr = studio.State.SurvivalResume;
        var srOn = new CheckBox { Content = "🔁 Activer la reprise en Survie", IsChecked = sr.Enabled, FontWeight = FontWeights.Bold };
        var livesLabel = Ui.Text("", 14, FontWeights.Black, Ui.Res("Violet"));
        var starsLabel = Ui.Text("", 14, FontWeights.Black, Ui.Res("Violet"));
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
        var resumeCard = (Ui.Card(Ui.Stack(
            Ui.Sub("🔁 Reprise en Survie"),
            Ui.Muted("Quand vous mourez en Survie, votre personnage revient sur place, au même niveau et avec les bonus déjà choisis, tant qu'il reste des reprises. Le jeu n'affiche pas ce compteur en Survie : la barre d'état du logiciel indique chaque reprise. Laissez le logiciel ouvert pendant la partie. Aucun fichier du jeu n'est modifié ; s'applique tout de suite, sans « Appliquer »."),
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
        var profilesCard = (Ui.Card(Ui.Stack(
            Ui.Sub("🎚️ Profils en un clic"),
            Ui.Muted("Remplit les réglages ci-dessous d'un coup. Vous pouvez ensuite les ajuster, puis cliquez sur « 💾 Appliquer »."),
            Ui.Row(
                Ui.Button("😌 Détente", (_, _) => Profile(true, 200, true, 5, 5, "Détente", 200, 300, 50, 75)),
                Ui.Button("👨‍👩‍👧 Famille", (_, _) => Profile(true, 150, true, 3, 3, "Famille", 150, 200, 75, 100)),
                Ui.Button("🔥 Difficile", (_, _) => Profile(false, 75, false, 1, 0, "Difficile", 100, 100, 150, 150)),
                Ui.Button("🎮 Jeu d'origine", (_, _) => Profile(false, 100, false, 3, 1, "Jeu d'origine")))), Ui.Res("Violet")));

        var applyRow = (Ui.Row(
            Ui.Button("💾 Appliquer", async (_, _) => await ApplyAsync(), big: true),
            Ui.Button("🔄 Tout remettre à 100 %", (_, _) =>
            {
                foreach (var c in chars) _weapons[c.EntryName].IsChecked = c.CanPickupWeapons;
                if (_zan != null) _zan.IsChecked = false;
                if (_shiva != null) _shiva.IsChecked = false;
                _health.Value = 100; _food.Value = 100; _durability.Value = 100; _enemyDmg.Value = 100; _enemyHp.Value = 100;
            })));

        // Sous-menu : un thème à la fois au lieu d'une très longue page.
        _root.Children.Add(Ui.Tabs("reglages",
            ("🎮 Jeu", Ui.Stack(Ui.Muted("Ces réglages sont écrits dans le jeu avec « 💾 Appliquer » (en bas)."), profilesCard, weaponsCard, healthCard, enemiesCard, objCard, applyRow)),
            ("🏟️ Survie", Ui.Stack(resumeCard)),
            ("🤖 Intelligence artificielle", Ui.Stack(BuildAiCard(studio))),
            ("📁 Dossiers et sauvegardes", Ui.Stack(BuildLevelsFolderCard(studio), BuildConfigCard(studio), BuildSavesCard()))));
    }

    /// <summary>Dossier des niveaux : un sous-dossier par niveau, avec ses images.</summary>
    private UIElement BuildLevelsFolderCard(Sor4.Core.ModStudio studio)
    {
        string current = studio.LevelsFolder;
        async Task Change(string folder)
        {
            int n = studio.State.Levels.Count(l => l.Map != null);
            if (n > 0 && !MainWindow.Confirm($"Utiliser « {folder} » comme dossier des niveaux ?\n\nVos {n} niveau(x) y seront copiés (l'ancien dossier n'est pas effacé). Les sous-dossiers déjà présents dans le nouveau dossier deviendront aussi des niveaux.")) return;
            int copied = 0;
            bool ok = await MainWindow.Instance.RunBusy("Copie des niveaux…", _ => Task.Run(() => copied = studio.ChangeLevelsFolder(folder)), "📁");
            if (ok) MainWindow.Instance.SetStatus($"📁 Dossier des niveaux : {folder} ({copied} niveau(x) copiés). Ouvrez la page Niveaux pour l'actualiser.");
            Refresh();
        }
        var pick = Ui.Button("📁 Changer…", async (_, _) =>
        {
            var dlg = new Microsoft.Win32.OpenFolderDialog { Title = "Dossier des niveaux (un sous-dossier par niveau)", InitialDirectory = Directory.Exists(current) ? current : "" };
            if (dlg.ShowDialog() != true) return;
            await Change(dlg.FolderName);
        });
        var open = Ui.Button("📂 Ouvrir", (_, _) => { Directory.CreateDirectory(current); LevelsPage.OpenFolder(current); });
        var reset = Ui.Button("↩️ Dossier par défaut", async (_, _) => await Change(studio.Paths.DefaultLevels));
        reset.IsEnabled = !string.Equals(current, studio.Paths.DefaultLevels, StringComparison.OrdinalIgnoreCase);
        AutomationProperties.SetName(pick, "Changer le dossier des niveaux");
        return Ui.Card(Ui.Stack(
            Ui.Sub("📁 Dossier des niveaux"),
            Ui.Muted("Vos niveaux créés y sont rangés, un sous-dossier par niveau (son image fond.png et ses réglages niveau.json). Les nouveaux niveaux y vont aussi. " +
                     "Dans la page Niveaux : « ➕ Nouveau sous-dossier » et « 🔄 Actualiser »."),
            Ui.Text("📍 " + current, 13, FontWeights.SemiBold),
            Ui.Row(pick, open, reset)), Ui.Res("J1"));
    }

    /// <summary>Intelligence artificielle : qui dessine les cartes, qui imagine les niveaux, et les clés (chiffrées sur ce PC).</summary>
    private UIElement BuildAiCard(Sor4.Core.ModStudio studio)
    {
        var ai = studio.State.Ai;
        PasswordBox? kLocRef = null;
        ComboBox Combo(string name, (string Tag, string Label)[] items, string current)
        {
            var c = new ComboBox { Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
            foreach (var (tag, label) in items) c.Items.Add(new ComboBoxItem { Content = label, Tag = tag });
            c.SelectedIndex = Math.Max(0, Array.FindIndex(items, i => i.Tag == current));
            AutomationProperties.SetName(c, name);
            return c;
        }
        var image = Combo("IA des cartes", new[]
        {
            (AiSettings.None, "🎨 Aucune : carte dessinée par le logiciel"),
            (AiSettings.Local, "🖥️ IA locale (FLUX, Stable Diffusion… compatible OpenAI)"),
            (AiSettings.OpenAi, "☁️ OpenAI (payant, clé nécessaire)"),
        }, ai.ImageProvider);
        var text = Combo("IA de conception", new[]
        {
            (AiSettings.None, "🎲 Le logiciel seul (gratuit, sans Internet)"),
            (AiSettings.Gemini, "🆓 Gemini de Google (gratuit avec limites, clé gratuite)"),
            (AiSettings.Groq, "🆓 Groq (gratuit avec limites, clé gratuite)"),
            (AiSettings.Anthropic, "🧠 Claude d'Anthropic (payant à l'usage, clé API — l'abonnement Claude Pro ne suffit pas)"),
            (AiSettings.OpenAi, "☁️ OpenAI (payant, clé nécessaire)"),
            (AiSettings.Local, "🖥️ IA locale (modèle de texte compatible OpenAI)"),
        }, ai.TextProvider);
        var url = new TextBox { Text = ai.LocalUrl, Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
        AutomationProperties.SetName(url, "Adresse de l'IA locale");
        // Modèles de l'IA locale : listes remplies en interrogeant l'adresse (on peut aussi taper un nom).
        ComboBox ModelBox(string name, string current)
        {
            var c = new ComboBox { IsEditable = true, Text = current, Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
            AutomationProperties.SetName(c, name);
            return c;
        }
        var imgModel = ModelBox("Modèle d'images local", ai.LocalImageModel);
        var model = ModelBox("Modèle de texte local", ai.LocalTextModel);
        var probeText = Ui.Text("🔌 IA locale : pas encore interrogée.", 13, FontWeights.SemiBold);
        probeText.TextWrapping = TextWrapping.Wrap; probeText.MaxWidth = 760;
        string ModelId(ComboBox c) => c.SelectedItem is ComboBoxItem { Tag: string id } && c.Text == (string)((ComboBoxItem)c.SelectedItem).Content ? id : c.Text.Trim();
        async Task Probe()
        {
            var tmp = ai.Clone(); tmp.LocalUrl = url.Text.Trim();
            var k = AiKeyStore.Load();
            if (kLocRef?.Password.Length > 0) k = k with { Local = kLocRef.Password };
            probeText.Text = "🔌 IA locale : interrogation en cours…";
            probeText.Foreground = Ui.Res("Texte2");
            var r = await new AiClient(Services.Http, tmp, k).ProbeLocalAsync();
            probeText.Text = AiStatus.Describe(r);
            probeText.Foreground = r.Error != null ? Ui.Res("Rouge") : r.LoadedImage == null ? Ui.Res("J4") : Ui.Res("J3");
            void Fill(ComboBox c, IEnumerable<LocalModel> list, string keep, bool images = false)
            {
                c.Items.Clear();
                foreach (var m in list)
                {
                    // Modèles connus (4B, 9B) : le studio les charge lui-même au moment de dessiner.
                    if (images && ImageModelPreset.Find(m.Id) is { } pre)
                        c.Items.Add(new ComboBoxItem { Content = (m.Loaded == true ? "✅ " : "🔄 ") + pre.Label + (m.Loaded == true ? " (chargé)" : " (chargé automatiquement)"), Tag = m.Id, ToolTip = pre.Hint });
                    else
                        c.Items.Add(new ComboBoxItem { Content = (m.Loaded == true ? "✅ " : m.Loaded == false ? "⏸️ " : "") + m.Name + (m.Loaded == true ? " (chargé)" : m.Loaded == false ? " (non chargé)" : ""), Tag = m.Id });
                }
                if (images)
                    foreach (var pre in ImageModelPreset.All.Where(p => !list.Any(m => string.Equals(m.Id, p.Repo, StringComparison.OrdinalIgnoreCase))))
                        c.Items.Add(new ComboBoxItem { Content = "📥 " + pre.Label + " (téléchargé à la première carte)", Tag = pre.Repo, ToolTip = pre.Hint });
                var hit = c.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == keep);
                if (hit != null) c.SelectedItem = hit; else c.Text = keep;
            }
            Fill(imgModel, r.Images, ModelId(imgModel), images: true);
            Fill(model, r.Texts, ModelId(model));
            if (imgModel.Text.Length == 0 && r.LoadedImage is { } li) imgModel.SelectedItem = imgModel.Items.Cast<ComboBoxItem>().First(i => (string)i.Tag == li.Id);
        }
        var test = Ui.Button("🔌 Tester et lister les modèles", async (_, _) => await Probe());
        AutomationProperties.SetName(test, "Tester l'IA locale");
        var size = new TextBox { Text = $"{ai.LocalWidth}x{ai.LocalHeight}", Width = 160, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
        AutomationProperties.SetName(size, "Taille des images locales");
        var perMap = new ComboBox { Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 2) };
        perMap.Items.Add(new ComboBoxItem { Content = "🤖 Automatique : selon la longueur de la carte (un tronçon d'environ 3 260 px, soit 7 pour 21 000 px)", Tag = 0 });
        for (int i = 2; i <= 12; i++) perMap.Items.Add(new ComboBoxItem { Content = $"{i} tronçons" + (i <= 3 ? " (rapide, la fin reprend le début)" : i >= 8 ? " (carte plus longue et plus variée)" : ""), Tag = i });
        perMap.SelectedItem = perMap.Items.Cast<ComboBoxItem>().FirstOrDefault(c => (int)c.Tag == ai.ImagesPerMap) ?? perMap.Items[0];
        AutomationProperties.SetName(perMap, "Nombre d'images par carte");
        var hd = new ComboBox { Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 2) };
        hd.Items.Add(new ComboBoxItem { Content = "✨ Qualité haute : arènes et niveaux (le plus proche du jeu, bien plus long)", Tag = AiSettings.HdAll });
        hd.Items.Add(new ComboBoxItem { Content = "🏟️ Arènes seulement (niveaux plus rapides)", Tag = AiSettings.HdArenas });
        hd.Items.Add(new ComboBoxItem { Content = "⚡ Jamais (le plus rapide, images moins fines)", Tag = AiSettings.HdNever });
        hd.SelectedItem = hd.Items.Cast<ComboBoxItem>().FirstOrDefault(c => (string)c.Tag == ai.HdFinish) ?? hd.Items[0];
        AutomationProperties.SetName(hd, "Finition haute définition");
        var keys = AiKeyStore.Load();
        PasswordBox Key(string name) { var p = new PasswordBox { Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) }; AutomationProperties.SetName(p, name); return p; }
        var kOpen = Key("Clé OpenAI"); var kAnt = Key("Clé Anthropic"); var kLoc = Key("Clé de l'IA locale");
        var kGroq = Key("Clé Groq"); var kGem = Key("Clé Gemini");
        ComboBox Suggest(string name, string current, params string[] ids)
        {
            var c = new ComboBox { IsEditable = true, Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
            foreach (var id in ids) c.Items.Add(id);
            c.Text = current; AutomationProperties.SetName(c, name); return c;
        }
        var gemModel = Suggest("Modèle Gemini", ai.GeminiModel, "gemini-2.5-flash", "gemini-flash-latest", "gemini-flash-lite-latest");
        var groqModel = Suggest("Modèle Groq", ai.GroqModel, "openai/gpt-oss-120b", "openai/gpt-oss-20b", "qwen/qwen3.8-27b");
        kLocRef = kLoc;
        string Known(string? k) => string.IsNullOrEmpty(k) ? "aucune clé enregistrée" : "clé enregistrée ✔️ (laisser vide pour la garder)";
        var save = Ui.Button("💾 Enregistrer", (_, _) =>
        {
            string Tag(ComboBox c) => (c.SelectedItem as ComboBoxItem)?.Tag as string ?? AiSettings.None;
            ai.ImageProvider = Tag(image); ai.TextProvider = Tag(text); ai.LocalUrl = url.Text.Trim(); ai.LocalTextModel = ModelId(model); ai.LocalImageModel = ModelId(imgModel);
            ai.GeminiModel = gemModel.Text.Trim(); ai.GroqModel = groqModel.Text.Trim();
            ai.ImagesPerMap = (perMap.SelectedItem as ComboBoxItem)?.Tag is int ipm ? ipm : 0;
            ai.HdFinish = (hd.SelectedItem as ComboBoxItem)?.Tag as string ?? AiSettings.HdAll;
            var m = System.Text.RegularExpressions.Regex.Match(size.Text, @"^\s*(\d+)\s*[xX×]\s*(\d+)\s*$");
            if (m.Success) { ai.LocalWidth = Math.Clamp(int.Parse(m.Groups[1].Value) / 16 * 16, 256, 2048); ai.LocalHeight = Math.Clamp(int.Parse(m.Groups[2].Value) / 16 * 16, 256, 2048); }
            if (ai.LocalUrl.Length > 0 && !Uri.TryCreate(ai.LocalUrl, UriKind.Absolute, out _)) { MainWindow.ShowWarning("Adresse de l'IA locale invalide : par exemple http://mon-pc:8888"); return; }
            try { AiKeyStore.Save(kOpen.Password.Length > 0 ? kOpen.Password : null, kAnt.Password.Length > 0 ? kAnt.Password : null, kLoc.Password.Length > 0 ? kLoc.Password : null,
                                     kGroq.Password.Length > 0 ? kGroq.Password : null, kGem.Password.Length > 0 ? kGem.Password : null); }
            catch (Exception ex) { MainWindow.ShowWarning("Clés non enregistrées : " + ex.Message); return; }
            kOpen.Clear(); kAnt.Clear(); kLoc.Clear(); kGroq.Clear(); kGem.Clear();
            studio.SaveState();
            MainWindow.ShowInfo("🤖 Réglages de l'IA enregistrés. Les clés restent chiffrées sur ce PC (elles ne quittent le PC que vers le service choisi).");
            Refresh();
        });
        var forget = Ui.Button("🗑️ Effacer les clés", (_, _) =>
        {
            if (!MainWindow.Confirm("Effacer toutes les clés d'IA enregistrées sur ce PC (OpenAI, Anthropic, Gemini, Groq, IA locale) ?")) return;
            try { AiKeyStore.Save("", "", "", "", ""); } catch (Exception ex) { MainWindow.ShowWarning(ex.Message); return; }
            Refresh();
        });
        AutomationProperties.SetName(save, "Enregistrer l'IA");
        if (ai.LocalUrl.Length > 0) _ = Probe();
        return Ui.Card(Ui.Stack(
            Ui.Sub("🤖 Intelligence artificielle (cartes et histoires)"),
            Ui.Muted("Facultatif. Sert aux pages Niveaux et Histoires : une IA d'images peut créer les décors des cartes neuves, une IA de texte peut imaginer les niveaux (noms, décors, familles d'ennemis, boss). Les ennemis, les étapes, les tonneaux et le butin restent ceux du jeu, réglés par le logiciel."),
            Ui.Text("🖼️ Qui crée l'image des cartes ?", 13, FontWeights.SemiBold), image,
            Ui.Text("🧠 Qui imagine les niveaux ?", 13, FontWeights.SemiBold), text,
            Ui.Text("🖥️ Adresse de l'IA locale (ex. http://mon-pc:8888)", 13, FontWeights.SemiBold), url,
            Ui.Row(test), probeText,
            Ui.Text("🖼️ Modèle d'images local (✅ = chargé, prêt à dessiner)", 13, FontWeights.SemiBold), imgModel,
            Ui.Muted("⚡ 4B : rapide (environ 1 min 30 pour une arène). ✨ 9B : décors plus beaux et plus propres, environ 2 fois plus lent, 12 Go de carte graphique. Choisissez l'un des deux : le studio le charge lui-même dans Unsloth Studio avant de dessiner (1 à 2 minutes, plus le téléchargement la première fois). Cliquez sur « Tester et lister les modèles » pour voir la liste."),
            Ui.Muted("Votre IA locale dessine avec le modèle qu'elle a chargé : chargez-le dans son interface (Unsloth Studio, par exemple), puis cliquez sur 🔌."),
            Ui.Text("🧾 Modèle de texte local (si l'IA locale imagine les niveaux)", 13, FontWeights.SemiBold), model,
            Ui.Text("📐 Taille d'une image locale (largeur x hauteur, multiples de 16)", 13, FontWeights.SemiBold), size,
            Ui.Muted("2048x880 conseillé : le plus grand format que l'IA locale peint d'un coup (2 048 px au plus par côté)."),
            Ui.Text("✨ Finition haute définition (IA locale)", 13, FontWeights.SemiBold), hd,
            Ui.Muted("L'IA peint en 880 px de haut au plus, la carte en fait 1 400 : sans finition, l'image est agrandie et paraît floue. La finition la repasse par morceaux à sa vraie taille pour ajouter les détails fins : environ 1 minute de plus pour une arène, et pour un long niveau (16 000 px) environ 5 minutes avec le 4B, 13 minutes avec le 9B."),
            Ui.Text("🖼️ Nombre de tronçons par carte (IA locale) ou d'images (OpenAI)", 13, FontWeights.SemiBold), perMap,
            Ui.Muted("Plus d'images : une carte plus longue et plus variée, mais plus de temps (ou de crédits). Moins d'images : plus rapide, la fin de la carte reprend le début. Vaut pour les niveaux et les histoires."),
            Ui.Text("🔑 Clé OpenAI — " + Known(keys.OpenAi), 13, FontWeights.SemiBold), kOpen,
            Ui.Text("🔑 Clé Anthropic — " + Known(keys.Anthropic), 13, FontWeights.SemiBold), kAnt,
            Ui.Muted("🆓 Gratuit pour imaginer les niveaux : Gemini (clé gratuite sur aistudio.google.com ➜ « Get API key ») ou Groq (clé gratuite sur console.groq.com ➜ « API Keys »). Une histoire ne demande qu'un seul appel, bien en dessous des limites gratuites."),
            Ui.Text("🔑 Clé Gemini — " + Known(keys.Gemini), 13, FontWeights.SemiBold), kGem,
            Ui.Text("🆓 Modèle Gemini", 13, FontWeights.SemiBold), gemModel,
            Ui.Text("🔑 Clé Groq — " + Known(keys.Groq), 13, FontWeights.SemiBold), kGroq,
            Ui.Text("🆓 Modèle Groq", 13, FontWeights.SemiBold), groqModel,
            Ui.Text("🔑 Clé de l'IA locale (si elle en demande une) — " + Known(keys.Local), 13, FontWeights.SemiBold), kLoc,
            Ui.Row(save, forget)), Ui.Res("J1"));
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
            MainWindow.ShowInfo("Réglages appliqués ✅\n\nLancez le jeu avec « ▶ JOUER » dans l'Accueil. Pour annuler : « ↩️ Revenir au jeu d'origine ».");
        }
    }
}

/// <summary>❓ Aide : le manuel (docs/MANUEL.md, intégré à l'exe) mis en forme, avec ses captures d'écran et un sommaire cliquable.</summary>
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
        var doc = new System.Windows.Documents.FlowDocument
        {
            FontFamily = new System.Windows.Media.FontFamily("Segoe UI, Segoe UI Emoji"), FontSize = 13, PagePadding = new Thickness(18, 12, 18, 18),
            Foreground = Ui.Res("Texte"), Background = Ui.Res("Panneau"), TextAlignment = TextAlignment.Left,
        };
        var toc = Ui.Stack();
        var viewer = new System.Windows.Controls.FlowDocumentScrollViewer { Document = doc, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, IsToolBarVisible = false };
        foreach (var block in Markdown.Render(manual, toc, viewer)) doc.Blocks.Add(block);
        var top = Ui.Stack(
            Ui.Title("Aide ❓"),
            Ui.Muted("Le manuel complet, illustré. Fichiers de SOR4 Mod Studio (sauvegardes, mods, journal) : " + Services.Paths.Root),
            Ui.Row(Ui.Button("📂 Ouvrir le dossier de SOR4 Mod Studio", (_, _) =>
            {
                Directory.CreateDirectory(Services.Paths.Root);
                try { Sor4.Core.Game.GameLauncher.OpenUrl(Services.Paths.Root); } catch (Exception ex) { MainWindow.ShowWarning(ex.Message); }
            }), DiagnosticButton()));
        top.Margin = new Thickness(0, 0, 0, 10);
        DockPanel.SetDock(top, Dock.Top);
        var side = new Border { Width = 220, Margin = new Thickness(0, 0, 10, 0), Background = Ui.Res("Panneau"), CornerRadius = new CornerRadius(10), Padding = new Thickness(8),
                                Child = new ScrollViewer { Content = toc, VerticalScrollBarVisibility = ScrollBarVisibility.Auto } };
        DockPanel.SetDock(side, Dock.Left);
        var page = new Border { Background = Ui.Res("Panneau"), CornerRadius = new CornerRadius(10), Child = viewer };
        Content = new DockPanel { Children = { top, side, page } };
    }

    /// <summary>Bouton « 📋 Copier le diagnostic » : texte à coller dans un message, sans photo d'écran.</summary>
    public static Button DiagnosticButton()
    {
        var b = Ui.Button("📋 Copier le diagnostic", (_, _) =>
        {
            try
            {
                Clipboard.SetText(BuildDiagnostic());
                MainWindow.Instance.SetStatus("📋 Diagnostic copié : collez-le dans votre message (Ctrl+V). Il ne contient ni clé ni mot de passe.");
            }
            catch (Exception ex) { MainWindow.ShowWarning("Copie impossible : " + ex.Message); }
        });
        b.ToolTip = "Copie les versions du logiciel et du jeu, l'état du menu perso et la fin du journal, à coller dans un message pour signaler un problème.";
        AutomationProperties.SetName(b, "Copier le diagnostic");
        return b;
    }

    public static string BuildDiagnostic()
    {
        var game = Services.Game;
        var studio = Services.Studio;
        bool? compatible = game != null && File.Exists(game.ExePath) ? Sor4.Core.Game.MenuPatch.CheckFile(game.ExePath) : null;
        bool? steamCopy = game != null && File.Exists(game.ExePath) ? !File.Exists(Path.Combine(Path.GetDirectoryName(game.ExePath)!, "steam_appid.txt")) : null;
        bool running = false;
        try { running = System.Diagnostics.Process.GetProcessesByName("SOR4").Length > 0; } catch (Exception) { }
        var st = studio?.State;
        var input = new Sor4.Core.Diagnostics.Input(
            Services.Version, game?.RootPath, game?.BuildKey, steamCopy, compatible, running,
            st?.Ai?.TextProvider ?? "aucune", st?.Levels.Count ?? 0, st?.MyStoryIds?.Count ?? 0,
            st?.Settings.Story?.Name == LevelsPage.MyStoryName, Sor4.Core.Diagnostics.Tail(Services.Paths.LogFile, 40));
        return Sor4.Core.Diagnostics.Build(input);
    }
}
