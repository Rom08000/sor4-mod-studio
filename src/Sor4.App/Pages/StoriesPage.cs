using Sor4.Core.Ai;
using Sor4.Core.Levels;
using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Story;

namespace Sor4.App.Pages;

/// <summary>
/// Histoires : choisir l'histoire jouée par « HISTOIRE PERSO » (menu principal du jeu), et créer ses propres histoires
/// en enchaînant des niveaux existants (chapitres remplacés ou ajoutés après le 12e).
/// </summary>
public sealed class StoriesPage : UserControl, IRefreshable
{
    private readonly StackPanel _root = new();
    private List<List<string>> _origin = new();
    private List<StoryLevel> _levels = new();
    private CustomStory? _edit;      // copie de travail
    private string? _editOriginalName;
    private StackPanel? _editor;
    private Assistant.StoryWish? _wish;

    public StoriesPage() => Content = Ui.Scroll(_root);

    public void Refresh() => _ = BuildAsync();

    /// <summary>Écrit l'histoire perso dans le jeu (null = aucune), avec les autres réglages inchangés. L'histoire d'origine ne change jamais.</summary>
    public static async Task<bool> UseStoryAsync(CustomStory? story)
    {
        var studio = Services.Studio!;
        var s = studio.State.Settings.Clone();
        s.Story = story?.Clone();
        // Les niveaux créés utilisés par cette histoire sont écrits avec elle.
        var used = story?.Chapters.SelectMany(c => c).ToHashSet() ?? new HashSet<string>();
        s.Levels = studio.State.Levels.Where(l => l.StagePaths().Any(used.Contains)).Select(l => l.Clone()).ToList();
        bool ok = await MainWindow.Instance.RunBusy(story == null ? "Retrait de l'histoire perso…" : $"Mise en place de « {story.Name} »…",
            _ => Task.Run(() => studio.ApplySettings(s)), "📖");
        if (ok) MainWindow.Instance.SetStatus(story == null ? "Histoire perso retirée ✅" : $"Histoire « {story.Name} » prête ✅ : dans le jeu, « HISTOIRE PERSO » (lancez-le avec ▶ JOUER).");
        return ok;
    }

    public static ComboBox StoryPicker(string name, double width = 300)
    {
        var studio = Services.Studio!;
        var box = new ComboBox { Name = name, Width = width };
        foreach (var st in studio.State.Stories) box.Items.Add(new ComboBoxItem { Content = "📗 " + st.Name, Tag = st.Name });
        if (box.Items.Count == 0) box.Items.Add(new ComboBoxItem { Content = "📭 Aucune histoire pour l'instant", Tag = null, IsEnabled = false });
        string? active = studio.State.Settings.Story?.Name;
        box.SelectedItem = box.Items.Cast<ComboBoxItem>().FirstOrDefault(i => i.Tag is string t && t == active);
        if (box.SelectedItem == null && studio.State.Stories.Count == 0) box.SelectedIndex = 0;
        return box;
    }

    public static CustomStory? Selected(ComboBox box) =>
        (box.SelectedItem as ComboBoxItem)?.Tag is string n ? Services.Studio!.State.Stories.FirstOrDefault(s => s.Name == n) : null;

    private async Task BuildAsync()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title("Histoires 📖"));
        var studio = Services.Studio;
        if (studio == null) { _root.Children.Add(Ui.Empty("🔍", "Choisissez d'abord le dossier du jeu dans l'Accueil.")); return; }
        _root.Children.Add(Ui.Muted("Lecture des niveaux… ⏳"));
        try { (_origin, _levels) = await Task.Run(studio.ReadStory); }
        catch (Exception ex)
        {
            _root.Children.Clear();
            _root.Children.Add(Ui.Empty("😵", "Impossible de lire les niveaux du jeu : " + ex.Message));
            return;
        }
        _root.Children.RemoveAt(1);

        // 1) Histoire perso jouée
        var picker = StoryPicker("Histoire");
        var current = studio.State.Settings.Story;
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("🎬 Histoire perso"),
            Ui.Muted("Choisissez votre histoire, puis lancez le jeu avec ▶ JOUER (Accueil). Le menu principal du jeu gagne deux entrées sous « CHOIX DU NIVEAU » : " +
                     "« HISTOIRE PERSO » joue votre histoire depuis le début, « NIVEAUX PERSO » permet de choisir un de ses chapitres. " +
                     "« HISTOIRE » et « CHOIX DU NIVEAU » restent ceux du jeu d'origine. Une histoire de moins de 12 chapitres est complétée par les chapitres d'origine du jeu."),
            Ui.Text("💡 Les deux entrées n'apparaissent que si le jeu est lancé par SOR4 Mod Studio (▶ JOUER) : elles sont ajoutées au démarrage, sans modifier SOR4.exe. " +
                    "Le jeu démarre alors hors ligne (pas de parties en ligne pendant cette session).", 13, FontWeights.SemiBold, Ui.Res("Violet")),
            Ui.Text(current == null ? "En ce moment : aucune histoire perso dans le jeu" : $"En ce moment : 📗 {current.Name} ({current.Chapters.Count} chapitre(s))", 16, FontWeights.SemiBold, Ui.Res("Violet")),
            Ui.Row(picker, Ui.Button("✅ Utiliser cette histoire", async (_, _) =>
            {
                if (await UseStoryAsync(Selected(picker))) Refresh();
            }))), Ui.Res("Violet")));

        // 2) Mes histoires
        var list = Ui.Stack();
        if (studio.State.Stories.Count == 0)
            list.Children.Add(Ui.Muted("Aucune histoire créée pour l'instant. 📭"));
        foreach (var st in studio.State.Stories)
        {
            var t = Ui.Text($"📗 {st.Name}  ({st.Chapters.Count} chapitres, {st.Chapters.Sum(c => c.Count)} niveaux)");
            t.VerticalAlignment = VerticalAlignment.Center; t.Width = 380;
            var b = Ui.Button("✏️ Modifier", (_, _) => StartEdit(st.Clone(), st.Name));
            AutomationProperties.SetName(b, "Modifier " + st.Name);
            list.Children.Add(Ui.Row(t, b));
        }
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("📚 Mes histoires"),
            Ui.Muted("Une histoire enchaîne des niveaux dans l'ordre de votre choix : vos niveaux, niveaux de l'histoire, niveaux bonus rétro, Boss Rush, arènes de Survie (essai). " +
                     "Elle se joue dans le jeu avec « HISTOIRE PERSO » ; avec moins de 12 chapitres, la fin est complétée par les chapitres d'origine."),
            list,
            Ui.Row(
                Ui.Button("➕ Nouvelle histoire", (_, _) => StartEdit(new CustomStory
                {
                    Name = NewName("Nouvelle histoire"),
                    Chapters = new() { new() { (_levels.FirstOrDefault(l => l.EndsChapter) ?? _levels[0]).Path } },
                }, null)))), Ui.Res("Orange")));

        // 3) Histoire créée automatiquement
        _root.Children.Add(GeneratorCard(studio));

        // Sous-menu : une carte à la fois.
        var cards = _root.Children.Cast<UIElement>().Skip(_root.Children.Count - 3).ToList();
        foreach (var c in cards) _root.Children.Remove(c);
        if (_wish != null) Ui.SelectTab("histoires", 2);
        _root.Children.Add(Ui.Tabs("histoires", ("🎬 Histoire perso", cards[0]), ("📚 Mes histoires", cards[1]), ("✨ Créer automatiquement", cards[2])));
        _wish = null;

        _editor = new StackPanel();
        _root.Children.Add(_editor);
        if (_edit != null) DrawEditor();
    }

    /// <summary>« Générer automatiquement une nouvelle histoire » : des cartes neuves, de zéro, en crescendo.</summary>
    private UIElement GeneratorCard(Sor4.Core.ModStudio studio)
    {
        var client = AiKeyStore.Client();
        var name = new TextBox { Text = NewName("Histoire auto"), Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 6) };
        AutomationProperties.SetName(name, "Nom de l'histoire générée");
        var countLabel = Ui.Text("", 14, FontWeights.Bold, Ui.Res("Violet"));
        var count = new Slider { Minimum = 2, Maximum = 12, Value = 6, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 360, HorizontalAlignment = HorizontalAlignment.Left };
        AutomationProperties.SetName(count, "Nombre de niveaux");
        void Upd() => countLabel.Text = $"🗺️ {count.Value:0} niveaux (1 niveau = 1 chapitre, avec son boss)";
        count.ValueChanged += (_, _) => Upd(); Upd();
        ComboBox Combo(string label, params string[] items)
        {
            var c = new ComboBox { Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 6) };
            foreach (var i in items) c.Items.Add(i);
            c.SelectedIndex = 1;
            AutomationProperties.SetName(c, label);
            return c;
        }
        var diff = Combo("Difficulté", "🙂 Facile", "😠 Normal", "🔥 Difficile", "💀 Mania");
        var vol = Combo("Volume", "⚡ Court (4 à 6 étapes par niveau)", "⚔️ Normal (5 à 7 étapes)", "🏋️ Long (6 à 8 étapes)");
        var retro = new CheckBox { Content = "🕹️ Ajouter des ennemis rétro (SOR1 à 3) dans la 2e moitié", Margin = new Thickness(0, 2, 0, 4) };
        var useDesign = new CheckBox { Content = "🧠 Laisser l'IA imaginer les niveaux (noms, décors, familles d'ennemis, boss)", IsEnabled = client.CanDesign, IsChecked = client.CanDesign, Margin = new Thickness(0, 2, 0, 4) };
        var useDraw = new CheckBox { Content = "✨ Faire créer les images des cartes par l'IA (sinon : carte dessinée par le logiciel)", IsEnabled = client.CanDraw, IsChecked = client.CanDraw, Margin = new Thickness(0, 2, 0, 4) };
        var pool = MapPool.Build(studio);
        var reuse = new CheckBox
        {
            Content = $"🗂️ Reprendre des cartes déjà créées ({pool.Count} : vos niveaux avec image et les décors prêts à l'emploi) au lieu d'en créer de nouvelles",
            IsEnabled = pool.Count > 0, Margin = new Thickness(0, 2, 0, 4),
            ToolTip = "Rapide : aucune image à créer. Chaque niveau prend la carte la plus proche du décor imaginé, toutes différentes tant qu'il y en a assez.",
        };
        AutomationProperties.SetName(reuse, "Reprendre des cartes déjà créées");
        reuse.Checked += (_, _) => { useDraw.IsChecked = false; useDraw.IsEnabled = false; };
        reuse.Unchecked += (_, _) => useDraw.IsEnabled = client.CanDraw;
        AutomationProperties.SetName(useDesign, "IA de conception"); AutomationProperties.SetName(useDraw, "IA des images");
        // Réponses de l'assistant : elles pré-remplissent le formulaire (rien ne part sans clic).
        if ((_wish ??= Assistant.TakeStory()) is { } w)
        {
            if (w.Name.Length > 0) name.Text = w.Name;
            count.Value = w.Levels; diff.SelectedIndex = w.Difficulty; vol.SelectedIndex = w.Volume; retro.IsChecked = w.Retro;
            if (useDesign.IsEnabled) useDesign.IsChecked = w.UseAi;
            if (useDraw.IsEnabled) useDraw.IsChecked = w.UseAiImages;
        }
        // Case grisée : dire pourquoi, et comment l'activer (au survol et en clair sous la case).
        string WhyNot(bool images) => (images ? studio.State.Ai.ImageProvider : studio.State.Ai.TextProvider) switch
        {
            AiSettings.OpenAi => "il manque la clé OpenAI (Réglages ➜ 🤖 Intelligence artificielle).",
            AiSettings.Anthropic => "il manque la clé Anthropic (Réglages ➜ 🤖 Intelligence artificielle).",
            AiSettings.Gemini => "il manque la clé Gemini, gratuite (Réglages ➜ 🤖 Intelligence artificielle).",
            AiSettings.Groq => "il manque la clé Groq, gratuite (Réglages ➜ 🤖 Intelligence artificielle).",
            AiSettings.Local => "l'adresse de l'IA locale est vide (Réglages ➜ 🤖 Intelligence artificielle).",
            _ => images ? "choisissez une IA dans Réglages ➜ 🤖 ➜ « Qui crée l'image des cartes ? »."
                        : "choisissez une IA dans Réglages ➜ 🤖 ➜ « Qui imagine les niveaux ? » (Gemini ou Groq gratuits, Claude, OpenAI ou votre IA locale).",
        };
        UIElement WithHint(CheckBox box, bool images)
        {
            if (box.IsEnabled) return box;
            string why = "Indisponible : " + WhyNot(images);
            box.ToolTip = why; ToolTipService.SetShowOnDisabled(box, true);
            var hint = Ui.Muted("   ↳ " + why); hint.Margin = new Thickness(26, -4, 0, 4);
            return Ui.Stack(box, hint);
        }
        StoryRequest CurrentRequest() => new() { Name = name.Text.Trim(), Levels = (int)count.Value, Difficulty = diff.SelectedIndex, Volume = vol.SelectedIndex, Retro = retro.IsChecked == true };
        var ai = studio.State.Ai;
        var storyPrompt = PromptEditor.Build("Demande envoyée à l'IA qui imagine les niveaux",
            "C'est le texte envoyé à l'IA de conception (Gemini, Groq, Claude, OpenAI ou locale). Gardez la fin « Format: {…} » telle quelle : le logiciel en a besoin pour lire la réponse. " +
            "Les familles d'ennemis et les boss restent vérifiés contre les listes du jeu.",
            () => StoryGenerator.DesignPrompt(CurrentRequest()).Prompt, () => ai.CustomStoryPrompt, v => { ai.CustomStoryPrompt = v; studio.SaveState(); });
        var imageStyle = PromptEditor.Build("Style demandé à l'IA des images",
            "Ce texte est envoyé avant la description du décor de chaque carte. Gardez « Aucun personnage, aucun texte » pour éviter des personnages ou du texte dans le décor.",
            () => StoryGenerator.StylePrompt, () => ai.CustomImageStyle, v => { ai.CustomImageStyle = v; studio.SaveState(); });
        var (quality, refreshQuality) = QualityBox.Build(() => StoryGenerator.StoryWidths((int)count.Value, vol.SelectedIndex), arena: false);
        count.ValueChanged += (_, _) => refreshQuality(); vol.SelectionChanged += (_, _) => refreshQuality();
        void Gate() { quality.IsEnabled = useDraw.IsChecked == true; storyPrompt.IsEnabled = useDesign.IsChecked == true; imageStyle.IsEnabled = useDraw.IsChecked == true; }
        useDesign.Checked += (_, _) => Gate(); useDesign.Unchecked += (_, _) => Gate();
        useDraw.Checked += (_, _) => Gate(); useDraw.Unchecked += (_, _) => Gate();
        Gate();
        var go = Ui.Button("🪄 Générer l'histoire", async (_, _) =>
        {
            string n = name.Text.Trim();
            if (n.Length == 0) { MainWindow.ShowWarning("Donnez un nom à l'histoire."); return; }
            if (studio.State.Stories.Any(s => s.Name == n)) { MainWindow.ShowWarning($"Une histoire s'appelle déjà « {n} »."); return; }
            var req = new StoryRequest { Name = n, Levels = (int)count.Value, Difficulty = diff.SelectedIndex, Volume = vol.SelectedIndex, Retro = retro.IsChecked == true };
            bool design = useDesign.IsChecked == true, draw = useDraw.IsChecked == true, reusing = reuse.IsChecked == true;
            if (await AiStatus.CheckLocalAsync(draw, design) is { } problem) { MainWindow.ShowWarning(problem); return; }
            var chosenModel = studio.State.Ai.ImageProvider == AiSettings.Local ? Sor4.Core.Ai.ImageModelPreset.Find(studio.State.Ai.LocalImageModel) : null;
            double total = chosenModel == null ? 0 : StoryGenerator.StoryWidths(req.Levels, req.Volume)
                .Sum(w => Sor4.Core.Ai.MapTime.Seconds(chosenModel, w, false, studio.State.Ai.HdFinish == AiSettings.HdAll, studio.State.Ai.ImagesPerMap) ?? 0);
            if (draw && !MainWindow.Confirm(total > 0
                    ? $"L'IA va peindre {req.Levels} cartes avec {chosenModel!.Short}{(studio.State.Ai.HdFinish == AiSettings.HdAll ? " en qualité haute" : "")} : {Sor4.Core.Ai.MapTime.Text(total)} au total (ordre de grandeur). On y va ?"
                    : $"L'IA va créer les images de {req.Levels} cartes. Avec OpenAI, c'est payant. On y va ?")) return;
            List<CustomLevel>? made = null;
            string? title = null;

            bool ok = await MainWindow.Instance.RunBusy("🪄 Création de l'histoire…", async p =>
            {
                var (_, enemies) = await Task.Run(studio.ReadLevelCatalog);
                var ideas = StoryGenerator.DefaultIdeas(req);
                if (design)
                {
                    MainWindow.Instance.SetBusyText("🧠 L'IA imagine les niveaux…");
                    var (sys, prompt) = StoryGenerator.DesignPrompt(req);
                    if (!string.IsNullOrWhiteSpace(ai.CustomStoryPrompt)) prompt = ai.CustomStoryPrompt!;
                    string json = await client.DesignAsync(sys, prompt);
                    (title, ideas) = StoryGenerator.ParseDesign(json, req);
                }
                var taken = studio.State.Levels.Select(l => l.Name).ToHashSet();
                made = StoryGenerator.Generate(req, enemies, ideas, taken);
                var lib = studio.LevelLibrary;
                var maps = reusing ? ExistingMaps.Assign(made.Select(l => l.Map!.Prompt ?? l.Name).ToList(), pool, new Random()) : null;
                for (int i = 0; i < made.Count; i++)
                {
                    var lv = made[i]; var spec = lv.Map!;
                    MainWindow.Instance.SetBusyText($"🖼️ Carte {i + 1} sur {made.Count} : {lv.Name}…");
                    p.Report(i / (double)made.Count);
                    Sor4.Core.Textures.RgbaImage img;
                    if (maps != null)
                    {
                        MainWindow.Instance.SetBusyText($"🗂️ Carte {i + 1} sur {made.Count} : {lv.Name} ➜ « {maps[i].Label} »…");
                        img = await MapPool.LoadAsync(studio, maps[i]);
                        ExistingMaps.FitTo(spec, maps[i] with { Width = img.Width });
                    }
                    else if (draw && !string.IsNullOrWhiteSpace(spec.Prompt))
                    {
                        img = await AiMaps.DrawAsync(spec.Prompt!, spec.WidthPx, null, $"carte {i + 1}/{made.Count}");
                        spec.Source = NewMapSpec.SourceAi; spec.WidthPx = img.Width; spec.HeightPx = img.Height;
                    }
                    else img = await Task.Run(() => MapImage.Generate(spec.WidthPx, spec.HeightPx, spec.FloorBottomPx, spec.FloorTopPx, seed: spec.Seed));
                    // Rangée tout de suite : 12 cartes de 21 000 pixels gardées en mémoire dépasseraient 1 Go.
                    await Task.Run(() => lib.Save(lv, img));
                }
            }, "🪄");
            if (!ok || made == null) return;
            studio.State.Levels.AddRange(made.Select(l => l.Clone()));
            var story = new CustomStory { Name = n, Chapters = StoryGenerator.Chapters(made) };
            studio.State.Stories.Add(story);
            studio.SaveState();
            MainWindow.ShowInfo($"🎉 « {n} » est prête : {made.Count} niveaux neufs ({string.Join(", ", made.Select(l => l.Name))}).\n\n" +
                                "Choisissez-la dans « 🎬 Histoire perso », lancez le jeu avec ▶ JOUER, puis « HISTOIRE PERSO » dans le menu du jeu. Chaque niveau reste modifiable dans la page Niveaux.");
            Refresh();
        }, big: true);
        AutomationProperties.SetName(go, "Générer l'histoire");
        string aiState = (client.CanDesign, client.CanDraw) switch
        {
            (false, false) => "🤖 Aucune IA réglée : le logiciel crée tout seul (décors dessinés). Pour des décors créés par IA : Réglages ➜ 🤖 Intelligence artificielle.",
            _ => "🤖 IA prête : " + string.Join(" et ", new[] { client.CanDesign ? "conception des niveaux" : null, client.CanDraw ? "images des cartes" : null }.OfType<string>()) + ".",
        };
        var aiLine = Ui.Muted(aiState);
        var st = studio.State.Ai;
        if ((st.ImageProvider == AiSettings.Local || st.TextProvider == AiSettings.Local) && st.LocalUrl.Length > 0)
            _ = Task.Run(async () =>
            {
                var r = await client.ProbeLocalAsync();
                aiLine.Dispatcher.Invoke(() => aiLine.Text = aiState + "\n" + AiStatus.Describe(r));
            });
        return Ui.Card(Ui.Stack(
            Ui.Sub("🪄 Générer automatiquement une nouvelle histoire"),
            Ui.Muted("Le logiciel crée de zéro des cartes neuves, une par niveau, de plus en plus dures : d'abord des Galsia et des Donovan, puis la police, Diamond, Raven, Gold, les karatékas, Big Ben et l'Élite, " +
                     "des groupes plus gros qui arrivent des deux côtés, un mini-boss au milieu des niveaux avancés et, à la fin de chaque niveau, un adversaire coriace ou un boss de plus en plus redoutable : sa mort termine le niveau. Tonneaux, poubelles et caisses cachent pommes, poulets, argent, armes ou étoiles."),
            Ui.Text("📝 Nom", 13, FontWeights.SemiBold), name,
            countLabel, count,
            Ui.Text("🎚️ Difficulté", 13, FontWeights.SemiBold), diff,
            Ui.Text("📏 Volume (longueur des niveaux)", 13, FontWeights.SemiBold), vol,
            retro, WithHint(useDesign, false), WithHint(useDraw, true), quality, reuse, storyPrompt, imageStyle,
            aiLine,
            go), Ui.Res("J3"));
    }

    private string NewName(string baseName)
    {
        var names = Services.Studio!.State.Stories.Select(s => s.Name).ToHashSet();
        if (!names.Contains(baseName)) return baseName;
        for (int i = 2; ; i++) if (!names.Contains($"{baseName} {i}")) return $"{baseName} {i}";
    }

    private void StartEdit(CustomStory story, string? originalName)
    {
        _edit = story; _editOriginalName = originalName;
        DrawEditor();
        _editor?.BringIntoView();
    }

    private void DrawEditor()
    {
        if (_editor == null || _edit == null) return;
        _editor.Children.Clear();
        var st = _edit;
        var name = new TextBox { Name = "NomHistoire", Text = st.Name, Width = 320, FontSize = 14, Padding = new Thickness(6, 4, 6, 4) };
        name.TextChanged += (_, _) => st.Name = name.Text.Trim();
        var panel = Ui.Stack(
            Ui.Sub(_editOriginalName == null ? "✏️ Nouvelle histoire" : $"✏️ Modifier « {_editOriginalName} »"),
            Ui.Row(new TextBlock { Text = "Nom : ", FontSize = 14, VerticalAlignment = VerticalAlignment.Center }, name),
            Ui.Muted("Chaque chapitre joue ses niveaux l'un après l'autre. Les chapitres après le 12e sont un essai : le jeu ne les affiche peut-être pas."));

        for (int c = 0; c < st.Chapters.Count; c++)
        {
            int ci = c;
            var chapter = st.Chapters[c];
            bool extra = c >= _origin.Count;
            var box = Ui.Stack(Ui.Text($"{(extra ? "🧪" : "📘")} Chapitre {c + 1}" + (c < 12 ? $"  (case « {StoryCampaign.ChapterName(c)} » du jeu)" : "  (en plus des 12 du jeu)"),
                16, FontWeights.Bold));
            for (int i = 0; i < chapter.Count; i++)
            {
                int li = i;
                var combo = new ComboBox { Width = 420, Name = $"Niveau_{c + 1}_{i + 1}" };
                AutomationProperties.SetName(combo, $"Niveau {c + 1}-{i + 1}");
                foreach (var g in _levels.GroupBy(l => l.Group))
                {
                    combo.Items.Add(new ComboBoxItem { Content = "— " + g.Key + " —", IsEnabled = false, FontWeight = FontWeights.Bold });
                    foreach (var l in g) combo.Items.Add(new ComboBoxItem { Content = (l.Experimental ? "🧪 " : "") + l.Label, Tag = l.Path });
                }
                combo.SelectedItem = combo.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string?)x.Tag == chapter[i]);
                combo.SelectionChanged += (_, _) => { if ((combo.SelectedItem as ComboBoxItem)?.Tag is string p) chapter[li] = p; };
                var up = Ui.IconButton("\uE74A", $"Monter le niveau {c + 1}-{i + 1}", (_, _) => { if (li > 0) { (chapter[li - 1], chapter[li]) = (chapter[li], chapter[li - 1]); DrawEditor(); } });
                var del = Ui.IconButton("\uE74D", $"Retirer le niveau {c + 1}-{i + 1}", (_, _) =>
                {
                    if (chapter.Count == 1) { MainWindow.ShowWarning("Un chapitre garde au moins un niveau. Retirez plutôt le chapitre."); return; }
                    chapter.RemoveAt(li); DrawEditor();
                });
                box.Children.Add(Ui.Row(new TextBlock { Text = $"{i + 1}.", Width = 26, VerticalAlignment = VerticalAlignment.Center, FontSize = 14 }, combo, up, del));
            }
            var addLevel = Ui.Button("➕ Ajouter un niveau", (_, _) =>
            {
                if (chapter.Count >= StoryCampaign.MaxLevelsPerChapter) { MainWindow.ShowWarning($"Au plus {StoryCampaign.MaxLevelsPerChapter} niveaux par chapitre."); return; }
                chapter.Add(chapter[^1]); DrawEditor();
            });
            AutomationProperties.SetName(addLevel, $"Ajouter un niveau au chapitre {c + 1}");
            var row = Ui.Row(addLevel);
            if (c < _origin.Count)
                row.Children.Add(Ui.Button("↩️ Comme à l'origine", (_, _) => { st.Chapters[ci] = _origin[ci].ToList(); DrawEditor(); }));
            var delCh = Ui.Button("🗑️ Retirer ce chapitre", (_, _) =>
            {
                if (st.Chapters.Count == 1) { MainWindow.ShowWarning("Une histoire garde au moins un chapitre."); return; }
                st.Chapters.RemoveAt(ci); DrawEditor();
            });
            AutomationProperties.SetName(delCh, $"Retirer le chapitre {c + 1}");
            row.Children.Add(delCh);
            box.Children.Add(row);
            panel.Children.Add(Ui.Card(box, Ui.Res(extra ? "Violet" : "Orange")));
        }

        panel.Children.Add(Ui.Row(Ui.Button("➕ Ajouter un chapitre", (_, _) =>
        {
            if (st.Chapters.Count >= StoryCampaign.MaxChapters) { MainWindow.ShowWarning($"Au plus {StoryCampaign.MaxChapters} chapitres."); return; }
            st.Chapters.Add(new() { _levels[0].Path }); DrawEditor();
        })));
        panel.Children.Add(Ui.Row(
            Ui.Button("💾 Enregistrer", async (_, _) => await SaveAsync(false), big: true),
            Ui.Button("💾 Enregistrer et utiliser", async (_, _) => await SaveAsync(true), big: true),
            Ui.Button("✖ Fermer sans enregistrer", (_, _) => { _edit = null; _editor!.Children.Clear(); })));
        if (_editOriginalName != null)
            panel.Children.Add(Ui.Row(Ui.Button("🗑️ Supprimer cette histoire", async (_, _) => await DeleteAsync())));
        _editor.Children.Add(Ui.Card(panel, Ui.Res("Violet")));
    }

    private async Task SaveAsync(bool use)
    {
        var studio = Services.Studio!;
        var st = _edit!;
        if (string.IsNullOrWhiteSpace(st.Name)) { MainWindow.ShowWarning("Donnez un nom à l'histoire."); return; }
        if (studio.State.Stories.Any(s => s.Name == st.Name && s.Name != _editOriginalName))
        { MainWindow.ShowWarning($"Une histoire s'appelle déjà « {st.Name} »."); return; }
        var endings = StoryCampaign.CheckEndings(st.Chapters.Select(c => (IReadOnlyList<string>)c).ToList(), _levels);
        if (endings.Count > 0) { MainWindow.ShowWarning(string.Join("\n\n", endings.Distinct())); return; }
        var stories = studio.State.Stories;
        int idx = stories.FindIndex(s => s.Name == _editOriginalName);
        if (idx >= 0) stories[idx] = st.Clone(); else stories.Add(st.Clone());
        bool wasActive = _editOriginalName != null && studio.State.Settings.Story?.Name == _editOriginalName;
        studio.SaveState();
        MainWindow.Instance.SetStatus($"Histoire « {st.Name} » enregistrée 💾");
        _editOriginalName = st.Name;
        if (use || wasActive)
        {
            if (wasActive && !use) MainWindow.Instance.SetStatus("Cette histoire est celle du jeu : mise à jour…");
            if (!await UseStoryAsync(st)) return;
        }
        _edit = null;
        Refresh();
    }

    private async Task DeleteAsync()
    {
        var studio = Services.Studio!;
        string name = _editOriginalName!;
        if (!MainWindow.Confirm($"Supprimer l'histoire « {name} » ?")) return;
        bool active = studio.State.Settings.Story?.Name == name;
        if (active && !await UseStoryAsync(null)) return;
        studio.State.Stories.RemoveAll(s => s.Name == name);
        studio.SaveState();
        _edit = null;
        Refresh();
    }
}
