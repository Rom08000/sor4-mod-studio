using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Story;

namespace Sor4.App.Pages;

/// <summary>
/// 🧙 Assistant de création : quelques questions simples, puis la bonne page s'ouvre, déjà remplie.
/// Rien n'est créé ni écrit dans le jeu sans un clic sur « Créer » ou « Enregistrer » dans cette page.
/// </summary>
public sealed class AssistantPage : UserControl, IRefreshable, IShotStep
{
    public Task ShotAsync(string action)
    {
        // « niveau-<décor> » : l'assistant de niveau avec ce décor déjà choisi (captures, essais).
        if (action.StartsWith("niveau-")) { _decor = action["niveau-".Length..]; _map = Assistant.MapDecor; action = "niveau"; }
        _kind = action; Build(); return Task.CompletedTask;
    }

    private readonly StackPanel _root = new();
    private string _kind = "";

    public AssistantPage()
    {
        Content = Ui.Scroll(_root);
        Build();
    }

    public void Refresh() => Build();

    private void Build()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title("Assistant de création 🧙"));
        if (Services.Studio == null) { _root.Children.Add(Ui.Empty("🔍", "Choisissez d'abord le dossier du jeu (🚀 Configuration initiale, étape 1).")); return; }
        _root.Children.Add(Ui.Muted("Répondez à quelques questions : la page de création s'ouvre ensuite, déjà remplie. Vous pourrez encore tout modifier avant d'enregistrer."));

        _root.Children.Add(Ui.Sub("① Que voulez-vous créer ?"));
        var choices = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        choices.Children.Add(Choice("niveau", "🛠️", "Un niveau", "Une carte neuve, ses étapes et ses ennemis."));
        choices.Children.Add(Choice("histoire", "📖", "Une histoire", "Plusieurs niveaux qui s'enchaînent, avec des boss."));
        choices.Children.Add(Choice("survie", "🏟️", "Une survie", "Des vagues d'ennemis sans fin, de plus en plus dures."));
        _root.Children.Add(choices);

        switch (_kind)
        {
            case "niveau": _root.Children.Add(LevelForm()); break;
            case "histoire": _root.Children.Add(StoryForm()); break;
            case "survie": _root.Children.Add(SurvivalForm()); break;
        }
    }

    private UIElement Choice(string kind, string emoji, string title, string text)
    {
        var b = new RadioButton
        {
            Style = Ui.Style("Ligne"), GroupName = "kind", Width = 200, Margin = new Thickness(0), IsChecked = _kind == kind,
            Content = Ui.Stack(Ui.Text(emoji, 26), Ui.Text(title, 14, FontWeights.Bold), Ui.Text(text, 12, FontWeights.Normal, Ui.Res("Texte2"))),
        };
        AutomationProperties.SetName(b, "Créer " + title);
        b.Checked += (_, _) => { if (_kind != kind) { _kind = kind; Build(); } };
        var card = Ui.Card(b, _kind == kind ? Ui.Res("Orange") : null);
        card.Margin = new Thickness(0, 0, 10, 10); card.Padding = new Thickness(6);
        return card;
    }

    private static string AiState(bool images)
    {
        var c = AiKeyStore.Client();
        return images
            ? (c.CanDraw ? "✅ L'IA des images est prête." : "➖ Pas d'IA des images : le logiciel dessinera la carte (réglable dans 🚀 Configuration initiale, étape 4).")
            : (c.CanDesign ? "✅ L'IA qui imagine les niveaux est prête." : "➖ Pas d'IA de texte : le logiciel imaginera les niveaux seul (gratuit avec Groq ou Gemini : 🚀 Configuration initiale, étape 3).");
    }

    private static ComboBox Combo(string label, int selected, params string[] items)
    {
        var c = new ComboBox { Width = 360 };
        foreach (var i in items) c.Items.Add(i);
        c.SelectedIndex = selected;
        AutomationProperties.SetName(c, label);
        return c;
    }

    private static (Slider, TextBlock) Count(string label, int min, int max, int value, Func<int, string> text)
    {
        var t = Ui.Text("", 13, FontWeights.Bold, Ui.Res("Violet"));
        var s = new Slider { Minimum = min, Maximum = max, Value = value, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 360 };
        AutomationProperties.SetName(s, label);
        void Upd() => t.Text = text((int)s.Value);
        s.ValueChanged += (_, _) => Upd(); Upd();
        return (s, t);
    }

    private string _map = Assistant.MapDecor;
    private string _decor = "";
    private string _imageFile = "";

    private static UIElement Section(string title, string? hint = null) =>
        hint == null ? Ui.Sub(title) : Ui.Stack(Ui.Sub(title), Ui.Muted(hint));

    private static ComboBox Tagged(string label, int width, IEnumerable<(string Text, object Tag)> items, object selected)
    {
        var c = new ComboBox { Width = width };
        foreach (var (t, tag) in items) c.Items.Add(new ComboBoxItem { Content = t, Tag = tag });
        c.SelectedItem = c.Items.Cast<ComboBoxItem>().FirstOrDefault(x => Equals(x.Tag, selected)) ?? c.Items[0];
        AutomationProperties.SetName(c, label);
        return c;
    }

    private static T TagOf<T>(ComboBox c) => (T)((ComboBoxItem)c.SelectedItem).Tag;

    /// <summary>Niveau complet : tous les choix de l'éditeur, en six questions ; le niveau est créé et enregistré à la fin.</summary>
    private UIElement LevelForm()
    {
        var studio = Services.Studio!;
        var all = Ui.Stack();

        // ② Nom et longueur
        var name = new TextBox { Width = 360, Text = "Mon niveau" };
        AutomationProperties.SetName(name, "Nom du niveau");
        var (stops, stopsText) = Count("Nombre d'étapes", 2, Sor4.Core.Levels.NewMapBuilder.MaxStops, 5, n => $"🚩 {n} étapes (à chaque étape, la caméra s'arrête et une vague arrive)");
        // Règles : ce qui ne s'applique pas à la carte choisie est grisé (remplie plus bas, une fois tout créé).
        Action applyRules = () => { };
        var stopsLimit = Ui.Muted("");
        all.Children.Add(Ui.Card(Ui.Stack(Section("② Le nom et la longueur"),
            Ui.Text("📝 Nom", 12.5, FontWeights.SemiBold), name, stopsText, stops, stopsLimit), Ui.Res("Orange")));

        // ③ La carte
        var decors = LevelsPage.Standard();
        if (_decor.Length == 0 && decors.Count > 0) _decor = decors[0].Id;
        bool canDraw = AiKeyStore.Client().CanDraw;
        if (_map == Assistant.MapAi && !canDraw) _map = Assistant.MapDecor;
        var mapBox = Ui.Stack();
        var mapDetail = Ui.Stack();
        var scenes = Combo("Lieu", 0, StoryGenerator.Scenes.Select(s => "🏙️ " + s.Name).Append("✏️ Ma propre description").ToArray());
        var own = new TextBox { Width = 520, Height = 54, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Visibility = Visibility.Collapsed };
        AutomationProperties.SetName(own, "Description du lieu");
        scenes.SelectionChanged += (_, _) => own.Visibility = scenes.SelectedIndex == StoryGenerator.Scenes.Length ? Visibility.Visible : Visibility.Collapsed;
        string Scene() => scenes.SelectedIndex < StoryGenerator.Scenes.Length ? StoryGenerator.Scenes[scenes.SelectedIndex].Scene : own.Text.Trim();
        var maxInfo = Ui.Muted("");

        void DrawMapDetail()
        {
            mapDetail.Children.Clear();
            maxInfo.Text = "";
            switch (_map)
            {
                case Assistant.MapDecor:
                    mapDetail.Children.Add(Ui.Muted("Cliquez sur un décor. 🔥 = flammes déjà dessinées, que le jeu allume. L'image complète (environ 6 Mo) est téléchargée à la création du niveau, la première fois."));
                    var wrap = new WrapPanel();
                    foreach (var bg in decors)
                    {
                        var b = bg;
                        bool sel = b.Id == _decor;
                        var tile = new RadioButton
                        {
                            Style = Ui.Style("Ligne"), GroupName = "decor", IsChecked = sel, Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(4),
                            ToolTip = b.Scene + $"\n{b.Width:N0} pixels de large · jusqu'à {Sor4.Core.Story.ExistingMaps.MaxStops(b.Width)} étapes",
                            Content = Ui.Stack(new Image { Source = LevelsPage.Thumb(b.Id), Width = 170, Height = 57, Stretch = System.Windows.Media.Stretch.UniformToFill },
                                Ui.Text((b.Lights.Count > 0 ? "🔥 " : "") + b.Label, 12, sel ? FontWeights.Bold : FontWeights.Normal)),
                        };
                        AutomationProperties.SetName(tile, "Décor " + b.Label);
                        tile.Checked += (_, _) => { _decor = b.Id; DrawMapDetail(); };
                        wrap.Children.Add(tile);
                    }
                    mapDetail.Children.Add(wrap);
                    if (decors.FirstOrDefault(x => x.Id == _decor) is { } chosen)
                    {
                        maxInfo.Text = $"✅ Choisi : {chosen.Label}" + (chosen.Lights.Count > 0 ? $" ({chosen.Lights.Count} flammes dessinées)" : "") +
                                       $" · jusqu'à {Sor4.Core.Story.ExistingMaps.MaxStops(chosen.Width)} étapes";
                    }
                    break;
                case Assistant.MapAi:
                    mapDetail.Children.Add(Ui.Text("📍 Le lieu à dessiner", 12.5, FontWeights.SemiBold));
                    mapDetail.Children.Add(scenes); mapDetail.Children.Add(own);
                    mapDetail.Children.Add(Ui.Muted("L'IA dessine la carte à la création du niveau (quelques minutes). " + AiState(true)));
                    break;
                case Assistant.MapImage:
                    var file = Ui.Muted(_imageFile.Length > 0 ? "✅ " + System.IO.Path.GetFileName(_imageFile) : "Aucune image choisie.");
                    mapDetail.Children.Add(Ui.Row(Ui.Button("📂 Choisir une image…", (_, _) =>
                    {
                        var dlg = new Microsoft.Win32.OpenFileDialog { Title = "Choisir l'image de la carte", Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" };
                        if (dlg.ShowDialog() == true) { _imageFile = dlg.FileName; DrawMapDetail(); }
                    }), file));
                    mapDetail.Children.Add(Ui.Text("📍 Le lieu (pour choisir les animations)", 12.5, FontWeights.SemiBold));
                    mapDetail.Children.Add(scenes); mapDetail.Children.Add(own);
                    mapDetail.Children.Add(Ui.Muted("Une image en largeur (un long décor). Le logiciel la met à 1 400 pixels de haut ; le sol se règle ensuite dans 🛠️ Niveaux si besoin."));
                    break;
                default:
                    mapDetail.Children.Add(Ui.Muted("Une ville au coucher du soleil, dessinée par le logiciel, à la longueur du niveau."));
                    break;
            }
            mapDetail.Children.Add(maxInfo);
            applyRules();
        }

        UIElement MapChoice(string key, string emoji, string title, string text, bool enabled = true)
        {
            var b = new RadioButton
            {
                Style = Ui.Style("Ligne"), GroupName = "map", Width = 210, Margin = new Thickness(0), IsChecked = _map == key, IsEnabled = enabled,
                Content = Ui.Stack(Ui.Text(emoji, 22), Ui.Text(title, 13, FontWeights.Bold), Ui.Text(text, 11.5, FontWeights.Normal, Ui.Res("Texte2"))),
            };
            AutomationProperties.SetName(b, "Carte : " + title);
            b.Checked += (_, _) => { _map = key; DrawMapDetail(); };
            var card = Ui.Card(b, _map == key ? Ui.Res("Violet") : null);
            card.Margin = new Thickness(0, 0, 8, 8); card.Padding = new Thickness(4);
            return card;
        }
        var mapChoices = new WrapPanel();
        mapChoices.Children.Add(MapChoice(Assistant.MapDecor, "🏙️", "Un décor prêt à l'emploi", $"{decors.Count} décors déjà dessinés (rue, métro, temple, usine…)."));
        mapChoices.Children.Add(MapChoice(Assistant.MapAi, "✨", "Dessinée par l'IA", canDraw ? "Un décor neuf, d'après le lieu choisi." : "Réglez d'abord l'IA des images (🚀 Configuration initiale, étape 4).", canDraw));
        mapChoices.Children.Add(MapChoice(Assistant.MapImage, "📁", "Mon image", "Une image en largeur sur votre PC."));
        mapChoices.Children.Add(MapChoice(Assistant.MapDrawn, "🎨", "Dessinée par le logiciel", "Une ville au coucher du soleil, sans IA."));
        stops.ValueChanged += (_, _) => applyRules();
        DrawMapDetail();
        mapBox.Children.Add(Section("③ La carte", "L'image qui défile pendant le niveau."));
        mapBox.Children.Add(mapChoices);
        mapBox.Children.Add(mapDetail);
        all.Children.Add(Ui.Card(mapBox, Ui.Res("Violet")));

        // ④ Les ennemis
        var diff = Combo("Difficulté", 1, "🙂 Facile : peu d'ennemis, des familles faibles", "😠 Normal : comme un niveau du jeu", "🔥 Difficile : des ennemis forts dès le début", "💀 Mania : encore plus nombreux");
        var retro = new CheckBox { Content = "🕹️ Ajouter des ennemis rétro (SOR1 à 3) dans la 2e moitié" };
        var finals = new List<(string, object)> { ("🎲 Au hasard, selon la difficulté", LevelRecipe.Auto), ("🌀 Aucun : on sort par un portail", "") };
        finals.AddRange(StoryGenerator.FinalOpponents.Select(f => ((Sor4.Core.Levels.LevelBuilder.IsBoss(f.Path) ? "👑 " : "💪 ") + f.Label, (object)f.Path)));
        var final = Tagged("Adversaire de fin", 360, finals, LevelRecipe.Auto);
        var loots = new List<(string, object)> { ("🎲 Varié selon l'étape", "") };
        loots.AddRange(new (Sor4.Core.Levels.CrateLoot, string)[]
        {
            (Sor4.Core.Levels.CrateLoot.Mix, "🎲 Vie et argent"), (Sor4.Core.Levels.CrateLoot.Everything, "🎁 De tout (vie, armes, étoile)"),
            (Sor4.Core.Levels.CrateLoot.Weapons, "🔪 Armes variées"), (Sor4.Core.Levels.CrateLoot.Apple, "🍎 Pommes"),
            (Sor4.Core.Levels.CrateLoot.Chicken, "🍗 Poulets"), (Sor4.Core.Levels.CrateLoot.Money, "💰 Argent"), (Sor4.Core.Levels.CrateLoot.Nothing, "∅ Rien"),
        }.Select(l => (l.Item2, (object)l.Item1.ToString())));
        var loot = Tagged("Contenu des objets cassables", 360, loots, "");
        all.Children.Add(Ui.Card(Ui.Stack(Section("④ Les ennemis", "Le logiciel remplit chaque étape, de plus en plus dure, comme dans le jeu d'origine."),
            Ui.Text("💪 Difficulté", 12.5, FontWeights.SemiBold), diff, retro,
            Ui.Text("👑 Adversaire de fin (dernière étape : sa mort termine le niveau)", 12.5, FontWeights.SemiBold), final,
            Ui.Text("📦 Objets cassables", 12.5, FontWeights.SemiBold), loot), Ui.Res("Orange")));

        // ⑤ Animations et événements
        var ambItems = new List<(string, object)> { ("🪄 D'après le lieu", LevelRecipe.Auto), ("— Aucune", "") };
        ambItems.AddRange(Sor4.Core.Levels.MapEffects.Ambiences.Select(a => (a.Label, (object)a.Key)));
        var amb = Tagged("Ambiance", 360, ambItems, LevelRecipe.Auto);
        var lightItems = new List<(string, object)> { ("🪄 D'après le lieu", LevelRecipe.Auto), ("— Aucune", "") };
        lightItems.AddRange(Sor4.Core.Levels.MapEffects.LightKinds.Select(k => (k.Label + ", supports dessinés", (object)k.Key)));
        var lights = Tagged("Flammes", 360, lightItems, LevelRecipe.Auto);
        var lightsNote = Ui.Muted("");
        var evNote = Ui.Muted("");
        int maxEvents = 2;
        var evAuto = new RadioButton { Content = "🪄 Au hasard, d'après le lieu (0 à 2 par niveau)", GroupName = "ev", IsChecked = true };
        var evNone = new RadioButton { Content = "— Aucun", GroupName = "ev" };
        var evPick = new RadioButton { Content = "🎯 Ceux-ci (2 au plus) :", GroupName = "ev" };
        var evBoxes = Sor4.Core.Levels.MapEffects.Events.Where(e => e.Value != Sor4.Core.Levels.StopEvent.None)
            .Select(e => new CheckBox { Content = e.Label, Tag = e.Value, Margin = new Thickness(24, 1, 0, 1), IsEnabled = false }).ToList();
        evPick.Checked += (_, _) => evBoxes.ForEach(c => c.IsEnabled = true);
        evPick.Unchecked += (_, _) => evBoxes.ForEach(c => c.IsEnabled = false);
        foreach (var c in evBoxes)
            c.Checked += (_, _) => { if (evBoxes.Count(x => x.IsChecked == true) > maxEvents) c.IsChecked = false; };
        var ev = Ui.Stack(evAuto, evNone, evPick);
        foreach (var c in evBoxes) ev.Children.Add(c);
        all.Children.Add(Ui.Card(Ui.Stack(Section("⑤ Les animations et les événements", "Les animations du jeu : rien n'est à dessiner. Les flammes s'allument sur des supports que le logiciel dessine dans la carte (ou sur ceux d'un décor 🔥)."),
            Ui.Text("🎞️ Ambiance", 12.5, FontWeights.SemiBold), amb,
            Ui.Text("🔥 Flammes", 12.5, FontWeights.SemiBold), lights, lightsNote,
            Ui.Text("🧪 Événements d'étape (à l'essai) : jamais à la première étape ni à la dernière", 12.5, FontWeights.SemiBold), ev, evNote), Ui.Res("Violet")));

        bool ruling = false;
        applyRules = () =>
        {
            if (ruling) return;
            ruling = true;
            try
            {
                var decor = _map == Assistant.MapDecor ? decors.FirstOrDefault(x => x.Id == _decor) : null;
                // Longueur : pas plus d'étapes que le décor n'en tient.
                int max = Sor4.Core.Levels.NewMapBuilder.MaxStops;
                if (decor != null) max = Math.Clamp(Sor4.Core.Story.ExistingMaps.MaxStops(decor.Width), 2, max);
                stops.Maximum = max;
                if (stops.Value > max) stops.Value = max;
                stopsLimit.Text = decor != null && max < Sor4.Core.Levels.NewMapBuilder.MaxStops ? $"ℹ️ « {decor.Label} » tient au plus {max} étapes." : "";
                // Flammes : un décor 🔥 a déjà les siennes.
                bool drawn = decor is { Lights.Count: > 0 };
                lights.IsEnabled = !drawn;
                if (drawn) lights.SelectedIndex = 0;
                lightsNote.Text = drawn ? $"🔥 Ce décor a déjà ses {decor!.Lights.Count} flammes dessinées : le jeu les allume, il n'y a rien à choisir." : "";
                // Événements : seulement sur les étapes du milieu.
                int slots = Math.Max(0, (int)stops.Value - 2);
                maxEvents = Math.Min(2, slots);
                ev.IsEnabled = slots > 0;
                if (slots == 0) evNone.IsChecked = true;
                foreach (var c in evBoxes.Where(c => c.IsChecked == true).Skip(maxEvents).ToList()) c.IsChecked = false;
                evPick.Content = $"🎯 Ceux-ci ({maxEvents} au plus) :";
                evNote.Text = slots == 0 ? "ℹ️ Avec 2 étapes, aucune étape du milieu n'est libre pour un événement." : slots == 1 ? "ℹ️ Une seule étape du milieu : 1 événement au plus." : "";
            }
            finally { ruling = false; }
        };
        applyRules();

        // ⑥ Création
        LevelRecipe Recipe() => new()
        {
            Stops = (int)stops.Value, Difficulty = diff.SelectedIndex, Retro = retro.IsChecked == true,
            Final = TagOf<string>(final),
            Loot = TagOf<string>(loot) is { Length: > 0 } l ? Enum.Parse<Sor4.Core.Levels.CrateLoot>(l) : null,
            Ambience = TagOf<string>(amb), Lights = TagOf<string>(lights),
            Events = evAuto.IsChecked == true ? null : evNone.IsChecked == true ? new() : evBoxes.Where(c => c.IsChecked == true).Select(c => (Sor4.Core.Levels.StopEvent)c.Tag).ToList(),
        };
        bool Check()
        {
            if (name.Text.Trim().Length == 0) { MainWindow.ShowWarning("Donnez un nom au niveau."); return false; }
            if (_map == Assistant.MapImage && !System.IO.File.Exists(_imageFile)) { MainWindow.ShowWarning("Choisissez l'image de la carte (③ La carte, « 📂 Choisir une image »)."); return false; }
            if (_map == Assistant.MapAi && Scene().Length < 5) { MainWindow.ShowWarning("Décrivez le lieu à dessiner en quelques mots."); return false; }
            if (_map == Assistant.MapDecor && decors.All(d => d.Id != _decor)) { MainWindow.ShowWarning("Choisissez un décor."); return false; }
            if (evPick.IsChecked == true && evBoxes.All(c => c.IsChecked != true)) { MainWindow.ShowWarning("Cochez au moins un événement, ou choisissez « Au hasard » ou « Aucun »."); return false; }
            return true;
        }
        void Go(bool save)
        {
            if (!Check()) return;
            string value = _map == Assistant.MapDecor ? _decor : _map == Assistant.MapImage ? _imageFile : "";
            string scene = _map == Assistant.MapDecor ? "" : Scene();
            Assistant.Open(new Assistant.LevelWish(name.Text.Trim(), _map, value, scene, Recipe(), save));
        }
        all.Children.Add(Ui.Card(Ui.Stack(Section("⑥ Créer le niveau"),
            Ui.Muted("« ✅ Créer le niveau » prépare la carte (téléchargement du décor ou dessin par l'IA), remplit les étapes, ajoute les animations et enregistre le niveau. " +
                     "Il s'ouvre ensuite dans 🛠️ Niveaux, où tout reste modifiable ; glissez-le dans « 🎮 Histoire perso » pour le jouer."),
            Ui.Row(Ui.Button("✅ Créer le niveau", (_, _) => Go(true), big: true),
                   Ui.Button("✏️ Préparer sans enregistrer", (_, _) => Go(false)))), Ui.Res("Orange")));
        return all;
    }

    private UIElement StoryForm()
    {
        var name = new TextBox { Width = 360, Text = "Ma nouvelle histoire" };
        AutomationProperties.SetName(name, "Nom de l'histoire");
        var (levels, levelsText) = Count("Nombre de niveaux", 2, 12, 6, n => $"🗺️ {n} niveaux (1 niveau = 1 chapitre, avec son boss)");
        var diff = Combo("Difficulté", 1, "🙂 Facile", "😠 Normal", "🔥 Difficile", "💀 Mania");
        var vol = Combo("Longueur des niveaux", 1, "⚡ Courts (4 à 6 étapes)", "⚔️ Normaux (5 à 7 étapes)", "🏋️ Longs (6 à 8 étapes)");
        var retro = new CheckBox { Content = "🕹️ Ajouter des ennemis rétro (SOR1 à 3) dans la 2e moitié" };
        var c = AiKeyStore.Client();
        var useAi = new CheckBox { Content = "🧠 Laisser l'IA imaginer les niveaux", IsChecked = c.CanDesign, IsEnabled = c.CanDesign };
        var useImg = new CheckBox { Content = "✨ Faire dessiner les cartes par l'IA", IsChecked = c.CanDraw, IsEnabled = c.CanDraw };
        return Ui.Card(Ui.Stack(
            Ui.Sub("② Votre histoire"),
            Ui.Text("📝 Nom", 12.5, FontWeights.SemiBold), name,
            levelsText, levels,
            Ui.Text("💪 Difficulté", 12.5, FontWeights.SemiBold), diff,
            Ui.Text("⏱️ Longueur", 12.5, FontWeights.SemiBold), vol,
            retro, useAi, Ui.Muted(AiState(false)), useImg, Ui.Muted(AiState(true)),
            Ui.Muted("La page 📖 Histoires s'ouvre sur « ✨ Créer automatiquement », déjà remplie. Vous pouvez y relire la demande envoyée à l'IA, puis cliquer sur « 🪄 Générer l'histoire »."),
            Ui.Row(Ui.Button("➡️ Continuer dans 📖 Histoires", (_, _) =>
                Assistant.Open(new Assistant.StoryWish(name.Text.Trim(), (int)levels.Value, diff.SelectedIndex, vol.SelectedIndex,
                    retro.IsChecked == true, useAi.IsChecked == true, useImg.IsChecked == true)), big: true))), Ui.Res("Orange"));
    }

    private UIElement SurvivalForm()
    {
        var name = new TextBox { Width = 360, Text = "" };
        AutomationProperties.SetName(name, "Nom de la survie");
        (string Kind, string Label)[] kinds =
        {
            ("detente", "🙂 Détente : on souffle, peu d'ennemis à la fois"),
            ("marathon", "🏃 Marathon : longue montée en puissance"),
            ("boss", "👑 Boss : beaucoup de boss"),
            ("brutale", "💀 Brutale : très dur dès le début"),
            ("", "➕ Comme l'origine, à retoucher moi-même"),
        };
        var kind = Combo("Style de survie", 0, kinds.Select(k => k.Label).ToArray());
        return Ui.Card(Ui.Stack(
            Ui.Sub("② Votre survie"),
            Ui.Text("🎯 Style", 12.5, FontWeights.SemiBold), kind,
            Ui.Text("📝 Nom (facultatif)", 12.5, FontWeights.SemiBold), name,
            Ui.Muted("La page 🏟️ Survie s'ouvre avec ce modèle : réglez la difficulté, les vies et les étoiles, puis « 💾 Enregistrer »."),
            Ui.Row(Ui.Button("➡️ Continuer dans 🏟️ Survie", (_, _) =>
                Assistant.Open(new Assistant.SurvivalWish(name.Text.Trim(), kinds[kind.SelectedIndex].Kind)), big: true))), Ui.Res("Orange"));
    }
}
