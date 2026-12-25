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

// Page « Niveaux » : éditeur d'un niveau : carte et étapes.
public sealed partial class LevelsPage
{
    // ---------- Éditeur ----------

    private Canvas? _crateLayer;
    private NewMapSpec? _crateSpec;
    private double _crateScale;

    /// <summary>Icône de l'aperçu pour le contenu d'un objet cassable.</summary>
    private static string LootIcon(string? pickup) => pickup switch
    {
        null => "📦",
        var p when p.Contains("apple") => "🍎",
        var p when p.Contains("golden_chicken") => "🌟",
        var p when p.Contains("chicken") => "🍗",
        var p when p.Contains("star") => "⭐",
        var p when p.Contains("money") => "💰",
        _ => "🔪",
    };

    /// <summary>Redessine les objets cassables sur l'aperçu de la carte.</summary>
    private void DrawPreview()
    {
        if (_crateLayer == null || _crateSpec == null) return;
        _crateLayer.Children.Clear();
        double k = _crateScale;
        foreach (var stop in _crateSpec.Stops)
            foreach (var c in NewMapBuilder.CratePlaces(_crateSpec, stop))
            {
                var mark = new TextBlock { Text = LootIcon(c.Pickup), FontSize = 13, ToolTip = c.Pickup?.Replace("objects/pickup_", "") };
                Canvas.SetLeft(mark, (c.X - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit * k - 7);
                Canvas.SetTop(mark, (NewMapBuilder.Top(_crateSpec) - c.Y) * NewMapBuilder.PxPerUnit * k - 16);
                _crateLayer.Children.Add(mark);
            }
        foreach (var stop in _crateSpec.Stops)
        {
            // Objets posés au sol (sans caisse) et pièges, 0.2.3.
            foreach (var g in MapEffects.GroundPlaces(_crateSpec, stop))
                Mark(LootIcon(g.Item), "Posé au sol : " + g.Item.Replace("objects/pickup_", ""), g.X, g.Y, 1);
            var trap = MapEffects.TrapKinds.First(t => t.Value == stop.Trap);
            foreach (var t in MapEffects.TrapPlaces(_crateSpec, stop))
                Mark(stop.Trap == TrapKind.Steam ? "💨" : "🌋", trap.Label, t.X, t.Y, 0.9);
        }
        void Mark(string icon, string tip, double x, double y, double opacity)
        {
            var m = new TextBlock { Text = icon, FontSize = 13, Opacity = opacity, ToolTip = tip };
            Canvas.SetLeft(m, (x - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit * k - 7);
            Canvas.SetTop(m, (NewMapBuilder.Top(_crateSpec) - y) * NewMapBuilder.PxPerUnit * k - 16);
            _crateLayer.Children.Add(m);
        }
        foreach (var l in MapSupports.Effective(_crateSpec))
        {
            var kind = MapEffects.LightKinds.FirstOrDefault(x => x.Key == l.Kind) ?? MapEffects.LightKinds[0];
            var mark = new TextBlock { Text = kind.Label[..kind.Label.IndexOf(' ')], FontSize = 15, Opacity = l.Auto ? 0.75 : 1,
                ToolTip = kind.Label + (l.Auto ? " (posée automatiquement)" : l.Support ? " (support dessiné par le logiciel)" : "") };
            Canvas.SetLeft(mark, l.XPx * k - 8);
            Canvas.SetTop(mark, (_crateSpec.HeightPx - l.YPx) * k - 18);
            _crateLayer.Children.Add(mark);
        }
    }

    private void DrawEditor()
    {
        if (_editor == null || _edit?.Map == null) return;
        _editor.Children.Clear();
        var lv = _edit;
        var spec = lv.Map;
        var panel = Ui.Stack(Ui.Sub(_isNew ? "✨ Nouveau niveau" : $"✏️ Modifier « {lv.Name} »"));

        var name = new TextBox { Name = "NomNiveau", Text = lv.Name, Width = 320, FontSize = 14, Padding = new Thickness(6, 4, 6, 4) };
        AutomationProperties.SetName(name, "Nom du niveau");
        name.TextChanged += (_, _) => lv.Name = name.Text.Trim();
        panel.Children.Add(Ui.Row(new TextBlock { Text = "Nom : ", FontSize = 14, VerticalAlignment = VerticalAlignment.Center }, name));

        panel.Children.Add(Ui.Card(MapCard(spec), Ui.Res("Orange")));
        panel.Children.Add(Ui.Card(StopsCard(spec), Ui.Res("Violet")));

        panel.Children.Add(Ui.Row(
            Ui.Button("💾 Enregistrer", async (_, _) => await SaveAsync(false), big: true),
            Ui.Button("▶ Enregistrer et jouer", async (_, _) => await SaveAsync(true), big: true),
            Ui.Button("✖ Fermer sans enregistrer", (_, _) => { if (!MayLeaveEdit()) return; _edit = null; FillList(); ShowNothing(); })));
        if (!_isNew) panel.Children.Add(Ui.Row(Ui.Button("🗑️ Supprimer ce niveau", async (_, _) => await DeleteAsync())));
        panel.Children.Add(Ui.Muted("🧪 À l'essai : les cartes neuves sont encore peu testées en jeu. Si quelque chose cloche, une courte vidéo du début et d'une étape aide beaucoup à corriger."));
        _editor.Children.Add(Ui.Card(panel, Ui.Res("Violet")));
    }

    private UIElement MapCard(NewMapSpec spec)
    {
        var card = Ui.Stack(Ui.Text("🖼️ La carte", 14, FontWeights.Bold),
            Ui.Muted("Une seule grande image qui défile de gauche à droite. Le logiciel la met à 1 400 pixels de haut ; la bande du sol (en vert) est l'endroit où l'on marche."));

        var drawn = new RadioButton { Content = "🎨 Carte dessinée par le logiciel (ville au coucher du soleil)", GroupName = "source", IsChecked = spec.Source is not (NewMapSpec.SourceImage or NewMapSpec.SourceAi), Margin = new Thickness(0, 2, 0, 2) };
        bool assembled = spec.Source == NewMapSpec.SourceImage && _pickedImage != null && ReferenceEquals(_pickedImage, _assembledImage);
        var mine = new RadioButton { Content = "📁 Mon image (PNG ou JPG, en largeur : un long décor)", GroupName = "source", IsChecked = spec.Source == NewMapSpec.SourceImage && !assembled, Margin = new Thickness(0, 2, 0, 2) };
        var assemble = new RadioButton { Content = "🧱 Assembler des décors du jeu (morceaux de rue des niveaux de votre jeu)", GroupName = "source", IsChecked = assembled, Margin = new Thickness(0, 2, 0, 2) };
        AutomationProperties.SetName(assemble, "Assembler des décors du jeu");
        var ai = new RadioButton { Content = "✨ Image créée par l'IA à partir d'une description (à régler dans 🚀 Configuration initiale, étape 4, ou Réglages ➜ 🤖 Intelligence artificielle)", GroupName = "source", IsChecked = spec.Source == NewMapSpec.SourceAi, Margin = new Thickness(0, 2, 0, 2) };
        AutomationProperties.SetName(ai, "Image créée par l'IA");
        var prompt = new TextBox { Text = spec.Prompt ?? StoryGenerator.Scenes[0].Scene, Width = 620, TextWrapping = TextWrapping.Wrap, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(24, 2, 0, 2) };
        AutomationProperties.SetName(prompt, "Description du décor");
        var draw = Ui.Button("✨ Créer l'image", async (_, _) =>
        {
            spec.Prompt = prompt.Text.Trim();
            if (spec.Prompt.Length < 5) { MainWindow.ShowWarning("Décrivez le décor en quelques mots, par exemple : docks du port la nuit, avec des conteneurs."); return; }
            if (!await DrawAiAsync(spec)) return;
            // Animations assorties à la description, si rien n'est encore choisi (modifiables ensuite).
            var rnd = new Random();
            if (spec.Ambience == null && spec.AutoLights == null && spec.Lights.Count == 0)
            {
                spec.Ambience = MapEffects.SuggestAmbience(spec.Prompt, rnd);
                spec.AutoLights = MapEffects.SuggestLights(spec.Prompt);
            }
            if (spec.Stops.All(st => st.Event == StopEvent.None) && spec.Stops.Count >= 3)
                MapEffects.AssignEvents(spec, new[] { MapEffects.SuggestEvent(spec.Prompt, rnd) }, rnd);
            DrawEditor();
        });
        AutomationProperties.SetName(draw, "Créer l'image");
        AutomationProperties.SetName(drawn, "Carte dessinée");
        AutomationProperties.SetName(mine, "Mon image");
        var pick = Ui.Button("📂 Choisir une image…", (_, _) =>
        {
            var dlg = new OpenFileDialog { Title = "Choisir l'image de la carte", Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp" };
            if (dlg.ShowDialog() != true) return;
            try
            {
                var img = MapImage.FitHeight(ReadImage(dlg.FileName));
                _pickedImage = img;
                spec.Source = NewMapSpec.SourceImage;
                spec.WidthPx = img.Width; spec.HeightPx = img.Height;
                DrawEditor();
            }
            catch (Exception ex) { MainWindow.ShowWarning("Image illisible 😕\n\n" + ex.Message); }
        });
        AutomationProperties.SetName(pick, "Choisir une image");
        drawn.Checked += (_, _) =>
        {
            if (spec.Source == NewMapSpec.SourceDrawn) return;
            spec.Source = NewMapSpec.SourceDrawn;
            spec.WidthPx = NewMapBuilder.WidthFor(spec.Stops.Count); spec.HeightPx = MapImage.StandardHeight;
            DrawEditor();
        };
        ai.Checked += (_, _) =>
        {
            if (spec.Source == NewMapSpec.SourceAi) return;
            // Cocher ne lance rien : la création ne part qu'avec « ✨ Créer l'image » (elle peut durer longtemps).
            if (spec.Source == NewMapSpec.SourceImage) _pickedImage = null;   // l'image choisie n'est pas celle de l'IA
            spec.Source = NewMapSpec.SourceAi;   // sans image créée, l'enregistrement demandera de cliquer sur « Créer l'image »
            prompt.Focus();
            prompt.SelectAll();
        };
        mine.Checked += (_, _) =>
        {
            if (spec.Source == NewMapSpec.SourceImage) return;
            if (_pickedImage == null || spec.Source == NewMapSpec.SourceAi) { pick.RaiseEvent(new RoutedEventArgs(System.Windows.Controls.Primitives.ButtonBase.ClickEvent)); if (_pickedImage == null) drawn.IsChecked = true; return; }
            spec.Source = NewMapSpec.SourceImage; spec.WidthPx = _pickedImage.Width; spec.HeightPx = _pickedImage.Height;
            DrawEditor();
        };
        card.Children.Add(drawn);
        card.Children.Add(StandardPicker(spec));
        card.Children.Add(Ui.Row(mine, pick));
        card.Children.Add(assemble);
        card.Children.Add(AssembleCard(spec, assemble));
        card.Children.Add(ai);
        card.Children.Add(Ui.Row(prompt, draw));
        var (quality, _) = QualityBox.Build(() => new[] { AiMapWidth(spec) }, arena: false);
        if (quality is FrameworkElement qe) qe.Margin = new Thickness(24, 0, 0, 0);
        card.Children.Add(quality);
        var studio = Services.Studio!;
        var aiSet = studio.State.Ai;
        var style = PromptEditor.Build("Style demandé à l'IA des images",
            "Envoyé à l'IA avant votre description du décor, pour chaque morceau de la carte. Gardez « Aucun personnage, aucun texte » pour éviter des personnages ou du texte dans le décor.",
            () => StoryGenerator.StylePrompt, () => aiSet.CustomImageStyle, v => { aiSet.CustomImageStyle = v; studio.SaveState(); });
        style.Margin = new Thickness(24, 4, 0, 4);
        style.IsEnabled = ai.IsChecked == true;
        ai.Checked += (_, _) => style.IsEnabled = true; ai.Unchecked += (_, _) => style.IsEnabled = false;
        card.Children.Add(style);
        card.Children.Add(Ui.Muted("💡 Décrivez un lieu, sans personnage : le style des décors de SOR4 et le sol en bas sont ajoutés tout seuls. L'image est faite de plusieurs morceaux mis bout à bout. Ajustez ensuite la bande verte du sol si besoin."));

        // Aperçu : image réduite, bande du sol et zones de combat des étapes.
        const int previewWidth = 900;
        var img = CurrentImage(spec);
        var bmp = ToBitmap(img, previewWidth);
        double k = bmp.PixelWidth / (double)img.Width;
        var canvas = new Canvas { Width = bmp.PixelWidth, Height = bmp.PixelHeight, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 6, 0, 4), ClipToBounds = true };
        AutomationProperties.SetName(canvas, "Aperçu de la carte");
        canvas.Children.Add(new Image { Source = bmp, Width = bmp.PixelWidth, Height = bmp.PixelHeight });
        var floor = new Rectangle { Fill = new SolidColorBrush(Color.FromArgb(70, 60, 220, 120)), Stroke = new SolidColorBrush(Color.FromRgb(60, 220, 120)), StrokeThickness = 1.5, Width = bmp.PixelWidth };
        canvas.Children.Add(floor);
        void PlaceFloor()
        {
            floor.Height = Math.Max(1, (spec.FloorTopPx - spec.FloorBottomPx) * k);
            Canvas.SetTop(floor, (spec.HeightPx - spec.FloorTopPx) * k);
        }
        PlaceFloor();
        for (int i = 0; i < spec.Stops.Count; i++)
        {
            double left = (NewMapBuilder.StopX(spec, spec.Stops[i]) - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit * k;
            double w = NewMapBuilder.ArenaWidth * NewMapBuilder.PxPerUnit * k;
            var zone = new Border { Width = w, Height = bmp.PixelHeight, BorderBrush = new SolidColorBrush(Color.FromRgb(255, 200, 60)), BorderThickness = new Thickness(2, 0, 2, 0), Background = new SolidColorBrush(Color.FromArgb(30, 255, 200, 60)) };
            zone.Child = new TextBlock { Text = $" ⚔️ {i + 1}", Foreground = Brushes.White, FontWeight = FontWeights.Bold, Margin = new Thickness(4, 4, 0, 0) };
            Canvas.SetLeft(zone, left);
            canvas.Children.Add(zone);
        }
        // Objets cassables (emplacements réels), redessinés à chaque changement d'objets.
        _crateLayer = new Canvas { Width = bmp.PixelWidth, Height = bmp.PixelHeight, IsHitTestVisible = false };
        _crateSpec = spec; _crateScale = k;
        canvas.Children.Add(_crateLayer);
        DrawPreview();
        var exit = new Border { Background = new SolidColorBrush(Color.FromArgb(200, 30, 160, 90)), CornerRadius = new CornerRadius(4), Padding = new Thickness(4, 1, 4, 1),
            Child = new TextBlock { Text = "🌀 SORTIE", Foreground = Brushes.White, FontWeight = FontWeights.Bold, FontSize = 11 } };
        Canvas.SetLeft(exit, Math.Min(bmp.PixelWidth - 70, (NewMapBuilder.ExitTriggerX(spec) - NewMapBuilder.Left) * NewMapBuilder.PxPerUnit * k - 10)); Canvas.SetTop(exit, 4);
        bool bossEnd = NewMapBuilder.FinalBossOf(spec) != null;
        if (!bossEnd) canvas.Children.Add(exit);

        // Flammes : un clic sur l'aperçu pose la flamme choisie (sur un support dessiné), un clic dessus la retire.
        var lightKind = new ComboBox { Width = 190 };
        AutomationProperties.SetName(lightKind, "Flamme à poser");
        lightKind.Items.Add(new ComboBoxItem { Content = "— Pas de flamme", Tag = "" });
        foreach (var lk in MapEffects.LightKinds) lightKind.Items.Add(new ComboBoxItem { Content = lk.Label, Tag = lk.Key });
        lightKind.SelectedIndex = 0;
        var drawSupport = new CheckBox { Content = "🖌️ Dessiner aussi le support", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(8, 0, 0, 0),
            ToolTip = "Le logiciel dessine l'applique, le chandelier ou le tonneau sous la flamme (pour une image qui n'en a pas à cet endroit)." };
        canvas.Cursor = System.Windows.Input.Cursors.Arrow;
        lightKind.SelectionChanged += (_, _) => canvas.Cursor = (lightKind.SelectedItem as ComboBoxItem)?.Tag is string { Length: > 0 }
            ? System.Windows.Input.Cursors.Cross : System.Windows.Input.Cursors.Arrow;
        canvas.MouseLeftButtonDown += (_, e) =>
        {
            var pos = e.GetPosition(canvas);
            int x = (int)Math.Round(pos.X / k), y = (int)Math.Round(spec.HeightPx - pos.Y / k);
            var near = spec.Lights.FirstOrDefault(l => Math.Abs(l.XPx - x) * k < 10 && Math.Abs(l.YPx - y) * k < 12);
            if (near != null) spec.Lights.Remove(near);
            else if ((lightKind.SelectedItem as ComboBoxItem)?.Tag is string { Length: > 0 } key)
            {
                if (spec.Lights.Count >= 40) { MainWindow.ShowWarning("Au plus 40 flammes par carte."); return; }
                spec.Lights.Add(new MapLight { Kind = key, XPx = x, YPx = y, Support = drawSupport.IsChecked == true });
            }
            else return;
            DrawPreview();
        };
        card.Children.Add(canvas);
        card.Children.Add(Ui.Muted($"Taille : {spec.WidthPx:N0} × {spec.HeightPx:N0} pixels  ·  ⚔️ = zone de combat d'une étape  ·  🍎🍗⭐💰🔪📦 = objets cassables et leur contenu" + (bossEnd ? "  ·  👑 le niveau se termine à la mort du boss de la dernière étape" : "  ·  🌀 SORTIE = portail de fin du niveau")));

        // Sol : deux curseurs.
        Slider FloorSlider(string label, int value, int min, int max, Action<int> set, out TextBlock text)
        {
            var t = Ui.Text("", 13, FontWeights.SemiBold);
            var sl = new Slider { Minimum = min, Maximum = max, Value = value, Width = 420, HorizontalAlignment = HorizontalAlignment.Left, TickFrequency = 10, IsSnapToTickEnabled = true };
            AutomationProperties.SetName(sl, label);
            void Upd() => t.Text = $"{label} : {(int)sl.Value} pixels depuis le bas";
            sl.ValueChanged += (_, _) => { set((int)sl.Value); Upd(); PlaceFloor(); };
            Upd();
            text = t;
            return sl;
        }
        var bottom = FloorSlider("Bas du sol", spec.FloorBottomPx, 0, 400, v => spec.FloorBottomPx = Math.Min(v, spec.FloorTopPx - 150), out var bottomText);
        var top = FloorSlider("Haut du sol", spec.FloorTopPx, 200, 900, v => spec.FloorTopPx = Math.Max(v, spec.FloorBottomPx + 150), out var topText);
        card.Children.Add(bottomText); card.Children.Add(bottom);
        card.Children.Add(topText); card.Children.Add(top);

        // Animations du jeu : ambiance sur toute la carte et flammes posées sur l'image.
        var amb = new ComboBox { Width = 230 };
        AutomationProperties.SetName(amb, "Ambiance animée");
        amb.Items.Add(new ComboBoxItem { Content = "— Aucune", Tag = "" });
        foreach (var a in MapEffects.Ambiences) amb.Items.Add(new ComboBoxItem { Content = a.Label, Tag = a.Key });
        amb.SelectedItem = amb.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == (spec.Ambience ?? "")) ?? amb.Items[0];
        amb.SelectionChanged += (_, _) => { if ((amb.SelectedItem as ComboBoxItem)?.Tag is string a) spec.Ambience = a.Length == 0 ? null : a; };
        card.Children.Add(Ui.Text("🎞️ Animations", 13, FontWeights.SemiBold));
        card.Children.Add(Ui.Row(new TextBlock { Text = "Ambiance :", VerticalAlignment = VerticalAlignment.Center }, amb));
        var auto = new ComboBox { Width = 260 };
        AutomationProperties.SetName(auto, "Flammes automatiques");
        auto.Items.Add(new ComboBoxItem { Content = "— Pas de flammes automatiques", Tag = "" });
        foreach (var lk in MapEffects.LightKinds) auto.Items.Add(new ComboBoxItem { Content = lk.Label + " le long de la carte", Tag = lk.Key });
        auto.SelectedItem = auto.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == (spec.AutoLights ?? "")) ?? auto.Items[0];
        auto.SelectionChanged += (_, _) => { if ((auto.SelectedItem as ComboBoxItem)?.Tag is string a) { spec.AutoLights = a.Length == 0 ? null : a; DrawPreview(); } };
        var drawnDecor = spec.Source == NewMapSpec.SourceImage && spec.Lights.Any(l => !l.Support)
            ? Standard().FirstOrDefault(b => b.Lights.Count > 0 && b.Scene == spec.Prompt) : null;
        if (drawnDecor != null) { auto.IsEnabled = false; auto.SelectedIndex = 0; spec.AutoLights = null; }
        card.Children.Add(Ui.Row(new TextBlock { Text = "Automatiques :", VerticalAlignment = VerticalAlignment.Center }, auto));
        if (drawnDecor != null) card.Children.Add(Ui.Muted($"🔥 « {drawnDecor.Label} » a déjà ses flammes dessinées : le jeu les allume, pas de flammes automatiques en plus."));
        card.Children.Add(Ui.Row(new TextBlock { Text = "À la main :", VerticalAlignment = VerticalAlignment.Center }, lightKind, drawSupport,
            Ui.Button("🧹 Retirer", (_, _) => { spec.Lights.Clear(); spec.AutoLights = null; auto.SelectedIndex = 0; DrawPreview(); })));
        card.Children.Add(Ui.Muted("Ce sont les animations du jeu (pluie du niveau 3, feuilles et pétales du niveau 6, poussière, torche du bar de Diva, bougies, feu de tonneau). " +
            "Automatiques : le logiciel dessine les appliques, chandeliers ou tonneaux le long du mur du fond et y allume les flammes. " +
            "À la main : choisissez une flamme puis cliquez sur l'aperçu (cochez « Dessiner aussi le support » si l'image n'en a pas à cet endroit) ; un clic sur une flamme la retire. " +
            "Les décors prêts à l'emploi qui ont des torches ou des foyers dessinés les allument tout seuls."));
        return card;
    }

    private static readonly (SpawnRhythm Value, string Label)[] Rhythms =
    {
        (SpawnRhythm.Groups, "👥 Par groupes"),
        (SpawnRhythm.Steady, "⏱️ Un par un"),
        (SpawnRhythm.Together, "💥 Tous d'un coup"),
    };

    internal static readonly (CrateLoot Value, string Label)[] Loots =
    {
        (CrateLoot.Mix, "🎲 Vie et argent"),
        (CrateLoot.Everything, "🎁 De tout (vie, armes, étoile)"),
        (CrateLoot.Weapons, "🔪 Armes variées"),
        (CrateLoot.Apple, "🍎 Pommes"),
        (CrateLoot.Chicken, "🍗 Poulets"),
        (CrateLoot.GoldenChicken, "🍗✨ Poulets dorés"),
        (CrateLoot.Star, "⭐ Étoiles"),
        (CrateLoot.Money, "💰 Argent"),
        (CrateLoot.Specific, "🎯 Un objet précis…"),
        (CrateLoot.Nothing, "∅ Rien"),
    };

    private static readonly (SpawnSide Value, string Label)[] Sides =
    {
        (SpawnSide.Both, "↔️ Des deux côtés"),
        (SpawnSide.Left, "⬅️ Par la gauche"),
        (SpawnSide.Right, "➡️ Par la droite"),
    };

    private ComboBox EnemyCombo(string selected, string name)
    {
        var combo = new ComboBox { Width = 230, Name = name };
        void Group(string title) => combo.Items.Add(new ComboBoxItem { Content = "— " + title + " —", IsEnabled = false, FontWeight = FontWeights.Bold });
        Group("Ennemis de SOR4");
        foreach (var k in _kinds.Where(k => k.Group == "SOR4")) combo.Items.Add(new ComboBoxItem { Content = k.Label, Tag = k.Path });
        Group("👑 Boss");
        foreach (var b in LevelBuilder.Bosses) combo.Items.Add(new ComboBoxItem { Content = "👑 " + b.Label, Tag = b.Path });
        Group("Ennemis rétro (SOR1 à SOR3)");
        foreach (var k in _kinds.Where(k => k.Group != "SOR4")) combo.Items.Add(new ComboBoxItem { Content = k.Label, Tag = k.Path });
        combo.SelectedItem = combo.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string?)x.Tag == selected);
        return combo;
    }

    internal static UIElement Stepper(string name, int value, int min, int max, Action<int> set)
    {
        var text = new TextBlock { Text = value.ToString(), Width = 34, TextAlignment = TextAlignment.Center, FontSize = 14, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center };
        int v = value;
        void Change(int d) { v = Math.Clamp(v + d, min, max); text.Text = v.ToString(); set(v); }
        var minus = Ui.IconButton("\uE738", "Moins " + name, (_, _) => Change(-1));
        var plus = Ui.IconButton("\uE710", "Plus " + name, (_, _) => Change(+1));
        AutomationProperties.SetName(text, name);
        return Ui.Row(minus, text, plus);
    }

    private UIElement StopsCard(NewMapSpec spec)
    {
        var card = Ui.Stack(Ui.Text("⚔️ Étapes et ennemis", 14, FontWeights.Bold),
            Ui.Muted("Pour chaque étape : les ennemis (une ligne par type, avec leur nombre), comment ils arrivent et de quel côté. " +
                     "Les boutons 🙂 😠 🔥 remplissent l'étape d'un coup, 🎲 la remplit au hasard (ennemis, arrivée, objets) ; tout reste à retoucher ensuite."));
        card.Children.Add(Ui.Row(Ui.Button("🎲 Tout le niveau au hasard", (_, _) =>
        {
            StoryGenerator.RandomizeLevel(spec, _kinds, new Random());
            DrawEditor();
            MainWindow.Instance.SetStatus("🎲 Étapes tirées au hasard, de plus en plus dures, avec un adversaire de fin dans la dernière étape. Recliquez pour un autre tirage.");
        }), Ui.Muted("de plus en plus dur d'une étape à l'autre, avec un boss ou un ennemi coriace à la fin")));
        int relays = NewMapBuilder.StopsNeeded(spec) - spec.Stops.Count;
        if (relays > 0)
            card.Children.Add(Ui.Text($"🔗 Carte longue : le logiciel ajoutera {relays} étape(s) de relais entre vos étapes (mêmes ennemis, un peu moins nombreux), pour ne jamais marcher plus d'un écran sans combattre.", 13, FontWeights.SemiBold, Ui.Res("Violet")));
        var totalText = Ui.Text("", 15, FontWeights.SemiBold, Ui.Res("Violet"));
        void UpdTotal() => totalText.Text = $"👥 {spec.Stops.Sum(s => s.Total)} ennemis au total, sur {spec.Stops.Count} étape(s)";

        for (int i = 0; i < spec.Stops.Count; i++)
        {
            int si = i;
            var stop = spec.Stops[i];
            var box = Ui.Stack();
            var stopTotal = Ui.Text("", 13, FontWeights.SemiBold);
            void UpdStop() { stopTotal.Text = $"  ·  {stop.Total} ennemi(s)   "; UpdTotal(); }

            var head = Ui.Row(Ui.Text($"Étape {i + 1}", 16, FontWeights.Bold), stopTotal,
                Ui.Button("🙂 Calme", (_, _) => { NewMapBuilder.ApplyPreset(stop, 0, DefaultEnemies()); DrawEditor(); }),
                Ui.Button("😠 Normal", (_, _) => { NewMapBuilder.ApplyPreset(stop, 1, DefaultEnemies()); DrawEditor(); }),
                Ui.Button("🔥 Intense", (_, _) => { NewMapBuilder.ApplyPreset(stop, 2, DefaultEnemies()); DrawEditor(); }),
                Ui.Button("🎲 Aléatoire", (_, _) =>
                {
                    StoryGenerator.RandomizeStop(stop, spec.Stops.Count == 1 ? 0.5 : si / (double)(spec.Stops.Count - 1), _kinds, new Random());
                    DrawEditor();
                }),
                Ui.IconButton("\uE8C8", $"Dupliquer l'étape {i + 1}", (_, _) =>
                {
                    if (spec.Stops.Count >= NewMapBuilder.MaxStops) { MainWindow.ShowWarning($"Au plus {NewMapBuilder.MaxStops} étapes."); return; }
                    spec.Stops.Insert(si + 1, stop.Clone()); Resize(spec); DrawEditor();
                }),
                Ui.IconButton("\uE74D", $"Retirer l'étape {i + 1}", (_, _) =>
                {
                    if (spec.Stops.Count == 1) { MainWindow.ShowWarning("Un niveau garde au moins une étape."); return; }
                    spec.Stops.RemoveAt(si); Resize(spec); DrawEditor();
                }));
            box.Children.Add(head);

            for (int j = 0; j < stop.Enemies.Count; j++)
            {
                int ej = j;
                var e = stop.Enemies[j];
                var combo = EnemyCombo(e.Character, $"Etape{i + 1}_Ennemi{j + 1}");
                AutomationProperties.SetName(combo, $"Étape {i + 1}, ennemi {j + 1}");
                combo.SelectionChanged += (_, _) =>
                {
                    if ((combo.SelectedItem as ComboBoxItem)?.Tag is not string p) return;
                    bool wasEnd = NewMapBuilder.FinalBossOf(spec) != null;
                    e.Character = p;
                    if (spec.FinalBoss != null && NewMapBuilder.FinalBossOf(spec) == null) spec.FinalBoss = null;
                    // Un boss vient seul (avec son escorte sur d'autres lignes) : 1 par défaut.
                    if (LevelBuilder.IsBoss(p) && e.Count > 1) { e.Count = 1; DrawEditor(); }
                    // Boss ajouté ou retiré de la dernière étape : la carte change (sortie ou fin à la mort du boss).
                    else if (wasEnd != (NewMapBuilder.FinalBossOf(spec) != null)) DrawEditor();
                };
                var del = Ui.IconButton("\uE711", $"Retirer l'ennemi {j + 1} de l'étape {i + 1}", (_, _) =>
                {
                    if (stop.Enemies.Count == 1) { MainWindow.ShowWarning("Une étape garde au moins un type d'ennemi."); return; }
                    stop.Enemies.RemoveAt(ej);
                    if (spec.FinalBoss != null && NewMapBuilder.FinalBossOf(spec) == null) spec.FinalBoss = null;
                    DrawEditor();
                });
                box.Children.Add(Ui.Row(new TextBlock { Text = "×", FontSize = 14, VerticalAlignment = VerticalAlignment.Center, Width = 14 },
                    Stepper($"Nombre étape {i + 1} ennemi {j + 1}", e.Count, 1, 30, v => { e.Count = v; UpdStop(); }), combo, del));
            }
            box.Children.Add(Ui.Row(Ui.Button("➕ Ajouter un type d'ennemi", (_, _) =>
            {
                stop.Enemies.Add(new StopEnemy { Character = DefaultEnemies()[stop.Enemies.Count % DefaultEnemies().Count], Count = 2 });
                DrawEditor();
            })));

            // Rythme et côté.
            var rhythm = new ComboBox { Width = 170 };
            AutomationProperties.SetName(rhythm, $"Rythme de l'étape {i + 1}");
            foreach (var r in Rhythms) rhythm.Items.Add(new ComboBoxItem { Content = r.Label, Tag = r.Value });
            rhythm.SelectedItem = rhythm.Items.Cast<ComboBoxItem>().First(x => (SpawnRhythm)x.Tag == stop.Rhythm);
            var detail = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
            void DrawDetail()
            {
                detail.Children.Clear();
                if (stop.Rhythm == SpawnRhythm.Groups)
                {
                    detail.Children.Add(new TextBlock { Text = "de", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
                    detail.Children.Add(Stepper($"Taille des groupes étape {si + 1}", stop.GroupSize, 1, 10, v => stop.GroupSize = v));
                    detail.Children.Add(new TextBlock { Text = "— le groupe suivant arrive quand il ne reste qu'un ennemi, après", VerticalAlignment = VerticalAlignment.Center });
                    detail.Children.Add(Stepper($"Pause étape {si + 1}", stop.DelaySeconds, 1, 15, v => stop.DelaySeconds = v));
                    detail.Children.Add(new TextBlock { Text = "s", VerticalAlignment = VerticalAlignment.Center });
                }
                else if (stop.Rhythm == SpawnRhythm.Steady)
                {
                    detail.Children.Add(new TextBlock { Text = "toutes les", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(6, 0, 0, 0) });
                    detail.Children.Add(Stepper($"Délai étape {si + 1}", stop.DelaySeconds, 1, 15, v => stop.DelaySeconds = v));
                    detail.Children.Add(new TextBlock { Text = "secondes", VerticalAlignment = VerticalAlignment.Center });
                }
            }
            rhythm.SelectionChanged += (_, _) => { if ((rhythm.SelectedItem as ComboBoxItem)?.Tag is SpawnRhythm r) { stop.Rhythm = r; DrawDetail(); } };
            DrawDetail();
            var side = new ComboBox { Width = 170 };
            AutomationProperties.SetName(side, $"Côté d'arrivée de l'étape {i + 1}");
            foreach (var s in Sides) side.Items.Add(new ComboBoxItem { Content = s.Label, Tag = s.Value });
            side.SelectedItem = side.Items.Cast<ComboBoxItem>().First(x => (SpawnSide)x.Tag == stop.Side);
            side.SelectionChanged += (_, _) => { if ((side.SelectedItem as ComboBoxItem)?.Tag is SpawnSide s) stop.Side = s; };
            box.Children.Add(Ui.Row(new TextBlock { Text = "Arrivée :", VerticalAlignment = VerticalAlignment.Center }, rhythm, detail));
            box.Children.Add(Ui.Row(new TextBlock { Text = "Côté :", VerticalAlignment = VerticalAlignment.Center }, side));

            // Objets cassables et ravitaillement.
            var crateKind = new ComboBox { Width = 190 };
            AutomationProperties.SetName(crateKind, $"Objet cassable de l'étape {i + 1}");
            foreach (var k in NewMapBuilder.CrateKinds) crateKind.Items.Add(new ComboBoxItem { Content = k.Label, Tag = k.Path });
            crateKind.SelectedItem = crateKind.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == stop.CrateKind) ?? crateKind.Items[0];
            crateKind.SelectionChanged += (_, _) => { if ((crateKind.SelectedItem as ComboBoxItem)?.Tag is string k) { stop.CrateKind = k; UpdStop(); DrawPreview(); } };
            var loot = new ComboBox { Width = 170 };
            AutomationProperties.SetName(loot, $"Contenu des objets de l'étape {i + 1}");
            foreach (var l in Loots) loot.Items.Add(new ComboBoxItem { Content = l.Label, Tag = l.Value });
            loot.SelectedItem = loot.Items.Cast<ComboBoxItem>().First(x => (CrateLoot)x.Tag == stop.Loot);
            var item = new ComboBox { Width = 200 };
            AutomationProperties.SetName(item, $"Objet précis de l'étape {i + 1}");
            foreach (var it in NewMapBuilder.LootItems) item.Items.Add(new ComboBoxItem { Content = it.Label, Tag = it.Path });
            item.SelectedItem = item.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == stop.LootItem) ?? item.Items[0];
            item.Visibility = stop.Loot == CrateLoot.Specific ? Visibility.Visible : Visibility.Collapsed;
            item.SelectionChanged += (_, _) => { if ((item.SelectedItem as ComboBoxItem)?.Tag is string it) { stop.LootItem = it; DrawPreview(); } };
            loot.SelectionChanged += (_, _) =>
            {
                if ((loot.SelectedItem as ComboBoxItem)?.Tag is not CrateLoot l) return;
                stop.Loot = l;
                item.Visibility = l == CrateLoot.Specific ? Visibility.Visible : Visibility.Collapsed;
                if (l == CrateLoot.Specific && (item.SelectedItem as ComboBoxItem)?.Tag is string it) stop.LootItem = it;
                UpdStop(); DrawPreview();
            };
            box.Children.Add(Ui.Row(new TextBlock { Text = "Objets :", VerticalAlignment = VerticalAlignment.Center },
                Stepper($"Objets cassables étape {i + 1}", stop.Crates, 0, NewMapBuilder.MaxCrates, v => { stop.Crates = v; UpdStop(); DrawPreview(); }),
                crateKind, new TextBlock { Text = "contenant", VerticalAlignment = VerticalAlignment.Center }, loot, item));
            // Objets posés au sol, sans caisse (0.2.3).
            var gLoot = new ComboBox { Width = 170 };
            AutomationProperties.SetName(gLoot, $"Objets au sol de l'étape {i + 1}");
            foreach (var l in Loots.Where(l => l.Value != CrateLoot.Nothing)) gLoot.Items.Add(new ComboBoxItem { Content = l.Label, Tag = l.Value });
            gLoot.SelectedItem = gLoot.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (CrateLoot)x.Tag == stop.GroundLoot) ?? gLoot.Items[0];
            var gItem = new ComboBox { Width = 200 };
            AutomationProperties.SetName(gItem, $"Objet précis au sol de l'étape {i + 1}");
            foreach (var it in NewMapBuilder.LootItems) gItem.Items.Add(new ComboBoxItem { Content = it.Label, Tag = it.Path });
            gItem.SelectedItem = gItem.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (string)x.Tag == stop.GroundItem) ?? gItem.Items[0];
            gItem.Visibility = stop.GroundLoot == CrateLoot.Specific ? Visibility.Visible : Visibility.Collapsed;
            gItem.SelectionChanged += (_, _) => { if ((gItem.SelectedItem as ComboBoxItem)?.Tag is string it) { stop.GroundItem = it; DrawPreview(); } };
            gLoot.SelectionChanged += (_, _) =>
            {
                if ((gLoot.SelectedItem as ComboBoxItem)?.Tag is not CrateLoot l) return;
                stop.GroundLoot = l;
                gItem.Visibility = l == CrateLoot.Specific ? Visibility.Visible : Visibility.Collapsed;
                if (l == CrateLoot.Specific && (gItem.SelectedItem as ComboBoxItem)?.Tag is string it) stop.GroundItem = it;
                DrawPreview();
            };
            box.Children.Add(Ui.Row(new TextBlock { Text = "Au sol :", VerticalAlignment = VerticalAlignment.Center },
                Stepper($"Objets au sol étape {i + 1}", stop.GroundItems, 0, MapEffects.MaxGroundItems, v => { stop.GroundItems = v; DrawPreview(); }),
                new TextBlock { Text = "à ramasser :", VerticalAlignment = VerticalAlignment.Center }, gLoot, gItem));
            // Pièges du jeu (0.2.3).
            var trap = new ComboBox { Width = 300 };
            AutomationProperties.SetName(trap, $"Piège de l'étape {i + 1}");
            foreach (var t in MapEffects.TrapKinds) trap.Items.Add(new ComboBoxItem { Content = t.Label, Tag = t.Value });
            trap.SelectedItem = trap.Items.Cast<ComboBoxItem>().First(x => (TrapKind)x.Tag == stop.Trap);
            var trapCount = Stepper($"Nombre de pièges étape {i + 1}", Math.Clamp(stop.Traps, 1, MapEffects.MaxTraps), 1, MapEffects.MaxTraps, v => { stop.Traps = v; DrawPreview(); });
            trapCount.Visibility = stop.Trap == TrapKind.None ? Visibility.Collapsed : Visibility.Visible;
            trap.SelectionChanged += (_, _) =>
            {
                if ((trap.SelectedItem as ComboBoxItem)?.Tag is not TrapKind t) return;
                stop.Trap = t; trapCount.Visibility = t == TrapKind.None ? Visibility.Collapsed : Visibility.Visible; DrawPreview();
            };
            box.Children.Add(Ui.Row(new TextBlock { Text = "Piège :", VerticalAlignment = VerticalAlignment.Center }, trap, trapCount));
            // Animation du jeu au début de l'étape.
            var evt = new ComboBox { Width = 330 };
            AutomationProperties.SetName(evt, $"Événement de l'étape {i + 1}");
            foreach (var ev in MapEffects.Events) evt.Items.Add(new ComboBoxItem { Content = ev.Label, Tag = ev.Value });
            evt.SelectedItem = evt.Items.Cast<ComboBoxItem>().First(x => (StopEvent)x.Tag == stop.Event);
            evt.SelectionChanged += (_, _) => { if ((evt.SelectedItem as ComboBoxItem)?.Tag is StopEvent v) stop.Event = v; };
            box.Children.Add(Ui.Row(new TextBlock { Text = "Événement 🧪 :", VerticalAlignment = VerticalAlignment.Center }, evt));
            UpdStop();
            card.Children.Add(Ui.Card(box, i % 2 == 0 ? Ui.Res("Orange") : Ui.Res("Violet")));
        }
        card.Children.Add(Ui.Row(Ui.Button("➕ Ajouter une étape", (_, _) =>
        {
            if (spec.Stops.Count >= NewMapBuilder.MaxStops) { MainWindow.ShowWarning($"Au plus {NewMapBuilder.MaxStops} étapes."); return; }
            var stop = new MapStop();
            NewMapBuilder.ApplyPreset(stop, 1, DefaultEnemies());
            spec.Stops.Add(stop); Resize(spec); DrawEditor();
        })));
        card.Children.Add(Ui.Muted("La difficulté choisie dans le jeu ajoute encore des ennemis, comme dans les niveaux d'origine."));
        card.Children.Add(Ui.Muted("🧪 Événements (à l'essai) : la grille de cellule du niveau 2 (la moitié des ennemis de l'étape en sort, 4 au plus), la porte qu'un Donovan défonce (début du niveau 1), ou deux lance-flammes de la Survie aux bords de la zone de combat. Ces objets apportent leur propre image : pas besoin de les dessiner."));
        card.Children.Add(totalText);
        UpdTotal();
        return card;
    }

    /// <summary>Après un ajout ou un retrait d'étape : la carte dessinée s'allonge ou raccourcit, les étapes restent régulièrement réparties.</summary>
    private void Resize(NewMapSpec spec)
    {
        if (spec.Source == NewMapSpec.SourceDrawn) spec.WidthPx = NewMapBuilder.WidthFor(spec.Stops.Count);
        NewMapBuilder.Spread(spec);
    }
}
