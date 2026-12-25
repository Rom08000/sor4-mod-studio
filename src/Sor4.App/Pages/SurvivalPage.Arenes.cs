using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using Microsoft.Win32;
using Sor4.Core.Levels;
using Sor4.Core.Survival;
using Sor4.Core.Textures;

namespace Sor4.App.Pages;

// Page « Survie » : création d'arènes (cartes neuves ajoutées aux lieux de la Survie du jeu).
public sealed partial class SurvivalPage
{
    public const string TestSurvivalName = "🧪 Essai d'arène";
    private CustomLevel? _arena;          // arène en cours de création ou de modification
    private RgbaImage? _arenaImage;       // image choisie (IA, fichier, décors du jeu) ; null = dessinée par le logiciel
    private List<SurvivalBiome>? _arenaBiomes;
    private List<(DecorPiece Piece, RgbaImage Thumb)>? _arenaPieces;

    private List<SurvivalBiome> ArenaBiomes()
    {
        if (_arenaBiomes == null)
        {
            try { _arenaBiomes = Services.Studio!.ReadSurvivalBiomes(); }
            catch (Exception ex) when (ex is IOException or InvalidDataException) { _arenaBiomes = new(); }
        }
        return _arenaBiomes;
    }

    /// <summary>
    /// Pièges que le jeu tire au hasard dans chaque lieu (lus dans ses arènes, build 10813006). Null : aucun (dojo).
    /// </summary>
    internal static string? PlaceHazards(string? biome) => biome switch
    {
        "survival_retro_6" => null,   // l'alien de SOR2, en pixels d'époque, jure sur un décor peint : non repris
        "survival_factory_1" => "lasers, presses, tapis roulants et distributeurs, avec leurs boutons",
        "survival_volcano_2" => "jets de feu et pluie de météores",
        "survival_gladiator_3" => "boules à pointes et lance-flammes",
        "survival_carrier_4" => "éclairs",
        "survival_temple_5" => "boules, rochers sur lianes et flèches, avec leurs dalles",
        null or "survival_dojo_0" => null,
        _ => "ceux du jeu",
    };

    /// <summary>Niveaux joués de suite dans un même lieu, lus dans le jeu (4 à l'origine).</summary>
    private static string ArenaRhythm()
    {
        try { return Services.Studio!.ReadSurvivalRhythm().ByPlace.ToString(); }
        catch (Exception ex) when (ex is IOException or InvalidDataException) { return "4"; }
    }

    private string BiomeLabel(string? key) => ArenaBiomes().FirstOrDefault(b => b.Key == key)?.Label ?? key ?? "?";

    /// <summary>Carte « 🗺️ Mes arènes » : liste, création, modification.</summary>
    private UIElement ArenasCard()
    {
        var studio = Services.Studio!;
        var list = Ui.Stack();
        var arenas = studio.State.Levels.Where(l => l.IsArena).ToList();
        if (arenas.Count == 0)
            list.Children.Add(Ui.Empty("🗺️", "Pas encore d'arène créée. Dessinez-en une, demandez-la à l'IA, prenez votre image ou assemblez un décor du jeu !"));
        foreach (var lv in arenas)
        {
            var t = Ui.Text($"🗺️ {lv.Name}  ·  {BiomeLabel(lv.Map!.Arena)}" + (lv.Map.Stops[0].Trap != TrapKind.None ? "  ·  pièges" : ""));
            t.VerticalAlignment = VerticalAlignment.Center; t.Width = 520;
            var b = Ui.Button("✏️ Modifier", (_, _) => StartArena(lv.Clone()));
            AutomationProperties.SetName(b, "Modifier l'arène " + lv.Name);
            list.Children.Add(Ui.Row(t, b));
        }
        var create = Ui.Button("➕ Créer une arène", (_, _) =>
        {
            var biomes = ArenaBiomes();
            if (biomes.Count == 0) { MainWindow.ShowWarning("Lieux de la Survie introuvables dans le jeu 😕 Vérifiez le dossier du jeu dans l'Accueil."); return; }
            var lv = new CustomLevel { Name = NewArenaName("Mon arène"), Map = NewMapBuilder.NewArena(biomes.First(b => !b.Key.Contains("retro")).Key) };
            StartArena(lv);
        }, big: true);
        AutomationProperties.SetName(create, "Créer une arène");
        var random = Ui.Button("🎲 Arène au hasard", async (_, _) => await RandomArenaAsync());
        AutomationProperties.SetName(random, "Créer une arène au hasard");
        var set = Ui.Button("🎲 Une arène par lieu", async (_, _) => await ArenaSetAsync());
        AutomationProperties.SetName(set, "Créer une arène au hasard dans chaque lieu");
        return Ui.Card(Ui.Stack(
            Ui.Sub("🗺️ Mes arènes"),
            Ui.Muted("Une arène est une carte neuve, de la taille d'un écran, ajoutée à un lieu de la Survie (usine, volcan, temple…). " +
                     "Les vagues, la musique, les armes et la sortie vers le niveau suivant restent celles du jeu ; c'est le décor qui est nouveau, " +
                     "avec les pièges et les objets au sol que vous choisissez. Cochez-la ensuite dans une survie (ci-dessous) pour la jouer."),
            list, Ui.Row(create, random, set),
            QualityBox.Build(() => Enumerable.Repeat(NewMapBuilder.ArenaDefaultWidthPx, Math.Max(1, OpenBiomes().Count)).ToList(), arena: true).View,
            Ui.Muted("🎲 « Au hasard » tire un lieu, une de ses scènes, l'ambiance et les objets au sol, puis l'IA peint l'image : il ne reste qu'à enregistrer. " +
                     "« Une arène par lieu » en crée une dans chacun des lieux, d'un coup, et prépare une survie qui les joue toutes.")), Ui.Res("J1"));
    }

    /// <summary>Lieux qui peuvent encore recevoir une arène (au plus <see cref="SurvivalConfig.MaxArenasPerBiome"/>, celles du jeu comprises).</summary>
    private List<SurvivalBiome> OpenBiomes()
    {
        var mine = Services.Studio!.State.Levels.Where(l => l.IsArena).GroupBy(l => l.Map!.Arena ?? "").ToDictionary(g => g.Key, g => g.Count());
        return ArenaBiomes().Where(b => b.Levels + mine.GetValueOrDefault(b.Key) < SurvivalConfig.MaxArenasPerBiome).ToList();
    }

    /// <summary>Image de l'IA mise à la taille d'une arène ; les hauteurs du sol suivent la mise à l'échelle.</summary>
    private static RgbaImage FitArenaImage(NewMapSpec spec, RgbaImage img, string source)
    {
        var fit = NewMapBuilder.FitArena(img, out double k);
        spec.Source = source; spec.WidthPx = fit.Width; spec.HeightPx = fit.Height;
        spec.FloorBottomPx = (int)Math.Round(spec.FloorBottomPx * k); spec.FloorTopPx = (int)Math.Round(spec.FloorTopPx * k);
        if (spec.FloorTopPx > spec.HeightPx - 40) spec.FloorTopPx = 420;
        return fit;
    }

    private static string ArenaAiPrompt(NewMapSpec spec) =>
        spec.Prompt + " ; une arène de combat fermée, courte, au même décor sur toute sa largeur. " + NewMapBuilder.ArenaHazardHint(spec);

    /// <summary>« 🎲 Arène au hasard » : lieu, scène, ambiance et objets tirés au hasard ; l'IA peint l'image, l'éditeur s'ouvre pour enregistrer.</summary>
    private async Task RandomArenaAsync()
    {
        var open = OpenBiomes();
        if (open.Count == 0) { MainWindow.ShowWarning(ArenaBiomes().Count == 0 ? "Lieux de la Survie introuvables dans le jeu 😕 Vérifiez le dossier du jeu dans l'Accueil." : "Tous les lieux sont complets 🔒 (" + SurvivalConfig.MaxArenasPerBiome + " arènes par lieu, celles du jeu comprises)."); return; }
        var spec = NewMapBuilder.RandomArena(open[Random.Shared.Next(open.Count)].Key, Random.Shared);
        var lv = new CustomLevel { Name = NewArenaName(NewMapBuilder.ArenaName(spec.Prompt!)), Map = spec };
        if (!AiKeyStore.Client().CanDraw) { StartArena(lv); MainWindow.Instance.SetStatus("🎲 Arène tirée au hasard : choisissez son image (aucune IA d'images n'est réglée)."); return; }
        RgbaImage? made = null;
        bool ok = await MainWindow.Instance.RunBusy($"🎲 {BiomeLabel(spec.Arena)} : création de l'image…",
            async p => made = await AiMaps.DrawAsync(ArenaAiPrompt(spec), NewMapBuilder.ArenaDefaultWidthPx, p, BiomeLabel(spec.Arena), arena: true), "🎲");
        StartArena(lv, ok && made != null ? FitArenaImage(spec, made, NewMapSpec.SourceAi) : null);
    }

    /// <summary>« 🎲 Une arène par lieu » : une arène au hasard dans chaque lieu, peinte par l'IA et enregistrée, puis une survie qui les joue.</summary>
    private async Task ArenaSetAsync()
    {
        var studio = Services.Studio!;
        var open = OpenBiomes();
        if (ArenaBiomes().Count == 0) { MainWindow.ShowWarning("Lieux de la Survie introuvables dans le jeu 😕 Vérifiez le dossier du jeu dans l'Accueil."); return; }
        if (!AiKeyStore.Client().CanDraw) { MainWindow.ShowWarning("Aucune IA d'images n'est prête : réglez-la dans Réglages ➜ 🤖 Intelligence artificielle."); return; }
        if (open.Count == 0) { MainWindow.ShowWarning("Tous les lieux sont complets 🔒"); return; }
        if (!MainWindow.Confirm($"Créer {open.Count} arène(s) au hasard, une par lieu ({string.Join(", ", open.Select(b => b.Label))}) ?\n\n" +
                                $"L'IA peint chaque image : comptez environ une demi-minute par arène avec une IA rapide, davantage avec une IA locale.")) return;
        var made = new List<CustomLevel>();
        var failed = new List<string>();
        await MainWindow.Instance.RunBusy("🎲 Création des arènes…", async p =>
        {
            for (int i = 0; i < open.Count; i++)
            {
                var b = open[i];
                p.Report(i / (double)open.Count);
                MainWindow.Instance.SetBusyText($"🎲 Arène {i + 1} sur {open.Count} : {b.Label}…");
                try
                {
                    var spec = NewMapBuilder.RandomArena(b.Key, Random.Shared);
                    var img = await AiMaps.DrawAsync(ArenaAiPrompt(spec), NewMapBuilder.ArenaDefaultWidthPx, null, $"{b.Label} ({i + 1}/{open.Count})", arena: true);
                    var fit = FitArenaImage(spec, img, NewMapSpec.SourceAi);
                    NewMapBuilder.ValidateArena(spec);
                    var lv = new CustomLevel { Name = NewArenaName(NewMapBuilder.ArenaName(spec.Prompt!)), Map = spec };
                    while (made.Any(m => m.Name == lv.Name)) lv.Name += " bis";
                    await Task.Run(() => studio.LevelLibrary.Save(lv, fit));
                    made.Add(lv);
                    // Enregistrée au fur et à mesure : une panne de l'IA en cours de route ne perd pas les arènes déjà faites.
                    await MainWindow.Instance.Dispatcher.InvokeAsync(() => { studio.State.Levels.Add(lv.Clone()); studio.SaveState(); });
                }
                catch (Exception ex) when (ex is not OperationCanceledException)
                {
                    Services.Log($"Arène au hasard ({b.Label}) : échec - {ex.Message}");
                    failed.Add($"{b.Label} : {ex.Message}");
                }
            }
            p.Report(1);
        }, "🎲");
        if (made.Count == 0) { MainWindow.ShowWarning("Aucune arène n'a pu être créée 😕\n\n" + string.Join("\n", failed)); Build(); return; }
        var sv = new CustomSurvival { Name = NewName("🎲 Une arène par lieu") };
        sv.Arenas.AddRange(made.Select(m => m.Id));
        studio.State.Survivals.Add(sv.Clone());
        studio.SaveState();
        Build();
        string msg = $"🎉 {made.Count} arène(s) créée(s) : " + string.Join(", ", made.Select(m => $"« {m.Name} »")) + "." +
                     (failed.Count > 0 ? "\n\n⚠️ Échec pour : " + string.Join(" ; ", failed) : "") +
                     $"\n\nLa survie « {sv.Name} » les joue toutes, en plus des arènes du jeu. L'utiliser maintenant ?";
        if (MainWindow.Confirm(msg)) await UseAsync(sv);
    }

    private string NewArenaName(string baseName)
    {
        var names = Services.Studio!.State.Levels.Select(l => l.Name).ToHashSet();
        if (!names.Contains(baseName)) return baseName;
        for (int i = 2; ; i++) if (!names.Contains($"{baseName} {i}")) return $"{baseName} {i}";
    }

    private void StartArena(CustomLevel lv, RgbaImage? image = null)
    {
        _arena = lv; _edit = null;
        _arenaImage = image;
        if (image == null && lv.Map!.Source != NewMapSpec.SourceDrawn)
        {
            string file = Services.Studio!.LevelImagePath(lv.Id);
            if (File.Exists(file)) try { _arenaImage = LevelsPage.ReadImage(file); } catch (Exception ex) when (ex is IOException or NotSupportedException) { }
        }
        Build();
    }

    private RgbaImage ArenaImage(NewMapSpec spec) =>
        spec.Source != NewMapSpec.SourceDrawn && _arenaImage != null ? _arenaImage : MapImage.Generate(spec.WidthPx, spec.HeightPx, spec.FloorBottomPx, spec.FloorTopPx);

    /// <summary>Éditeur d'une arène : lieu, image, ambiance, pièges, objets au sol, aperçu.</summary>
    private UIElement ArenaEditor(CustomLevel lv)
    {
        var studio = Services.Studio!;
        var spec = lv.Map!;
        var stop = spec.Stops[0];
        bool isNew = studio.State.Levels.All(l => l.Id != lv.Id);
        var panel = Ui.Stack(Ui.Sub(isNew ? "✨ Nouvelle arène" : "✏️ " + lv.Name));

        var name = new TextBox { Text = lv.Name, Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
        AutomationProperties.SetName(name, "Nom de l'arène");
        name.TextChanged += (_, _) => lv.Name = name.Text.Trim();
        panel.Children.Add(Ui.Text("📝 Nom", 13, FontWeights.SemiBold)); panel.Children.Add(name);

        // Lieu : il donne la musique, les armes, les objets cassables et l'ordre de passage.
        var biome = new ComboBox { Name = "LieuArene", Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
        AutomationProperties.SetName(biome, "Lieu de la Survie");
        foreach (var b in ArenaBiomes())
            biome.Items.Add(new ComboBoxItem { Content = b.IsStart ? $"{b.Label} : la 1re arène, toujours jouée" : $"{b.Label}  ({b.Levels} arène(s) du jeu)", Tag = b.Key });
        biome.SelectedItem = biome.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == spec.Arena) ?? (biome.Items.Count > 0 ? biome.Items[0] : null);
        if (biome.SelectedItem is ComboBoxItem first) spec.Arena = (string)first.Tag;
        Action? biomeChanged = null;   // mis à jour plus bas (pièges du lieu)
        biome.SelectionChanged += (_, _) => { if ((biome.SelectedItem as ComboBoxItem)?.Tag is string k) { spec.Arena = k; biomeChanged?.Invoke(); } };
        panel.Children.Add(Ui.Text("📍 Lieu de la Survie", 13, FontWeights.SemiBold));
        panel.Children.Add(Ui.Muted("L'arène y prend place parmi celles du jeu : même musique, mêmes armes, même moment de la partie."));
        panel.Children.Add(biome);

        // Aperçu
        var preview = new Image { Height = 170, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 8) };
        AutomationProperties.SetName(preview, "Aperçu de l'arène");
        var info = Ui.Muted("");
        void ShowPreview()
        {
            var img = ArenaImage(spec);
            preview.Source = LevelsPage.ToBitmap(img, 900);
            string src = spec.Source switch
            {
                NewMapSpec.SourceAi => "✨ image créée par l'IA",
                NewMapSpec.SourceImage => "🖼️ votre image ou un décor du jeu",
                _ => "🎨 carte dessinée par le logiciel",
            };
            info.Text = $"{src} · {img.Width:N0} × {img.Height:N0} px (la largeur d'un écran, la caméra bouge à peine).";
        }
        void SetImage(RgbaImage img, string source)
        {
            _arenaImage = FitArenaImage(spec, img, source);
            ShowPreview();
        }

        var drawn = Ui.Button("🎨 Dessin rapide (pour essayer)", (_, _) =>
        {
            spec.Source = NewMapSpec.SourceDrawn; _arenaImage = null;
            spec.WidthPx = NewMapBuilder.ArenaDefaultWidthPx; spec.HeightPx = MapImage.StandardHeight; spec.FloorBottomPx = 30; spec.FloorTopPx = 420;
            ShowPreview();
        });
        var prompt = new TextBox { Text = spec.Prompt ?? "", Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 4) };
        AutomationProperties.SetName(prompt, "Description de l'arène pour l'IA");
        prompt.TextChanged += (_, _) => spec.Prompt = prompt.Text.Trim().Length == 0 ? null : prompt.Text.Trim();
        // Description du lieu : celle du thème du lieu choisi, tant que l'utilisateur ne l'a pas changée.
        string lastScene = NewMapBuilder.ArenaScene(spec.Arena);
        if (string.IsNullOrWhiteSpace(spec.Prompt)) prompt.Text = lastScene;
        var oldBiome = biomeChanged;
        biomeChanged = () =>
        {
            oldBiome?.Invoke();
            string scene = NewMapBuilder.ArenaScene(spec.Arena);
            if (string.IsNullOrWhiteSpace(prompt.Text) || prompt.Text.Trim() == lastScene) prompt.Text = scene;
            lastScene = scene;
        };
        // Scène affichée : description et nom suivent ensemble (un nom choisi par l'utilisateur est gardé).
        void SetScene(string scene)
        {
            string old = prompt.Text.Trim();
            prompt.Text = lastScene = scene;
            name.Text = NewMapBuilder.RenameForScene(name.Text, old, scene,
                n => studio.State.Levels.Any(l => l.Id != lv.Id && string.Equals(l.Name, n, StringComparison.OrdinalIgnoreCase)));
        }
        async Task<bool> PaintAsync()
        {
            RgbaImage? made = null;
            bool ok = await MainWindow.Instance.RunBusy("✨ Création de l'image de l'arène…",
                async p => made = await AiMaps.DrawAsync(ArenaAiPrompt(spec), NewMapBuilder.ArenaDefaultWidthPx, p, arena: true), "✨");
            if (ok && made != null) SetImage(made, NewMapSpec.SourceAi);
            Services.Log(ok && made != null ? $"Arène « {lv.Name} » : image IA {made.Width} x {made.Height} pour « {NewMapBuilder.ArenaName(spec.Prompt ?? "")} »." : $"Arène « {lv.Name} » : pas de nouvelle image IA.");
            return ok && made != null;
        }
        var ai = Ui.Button("✨ Image par l'IA (conseillé)", async (_, _) =>
        {
            // Description du lieu laissée telle que proposée : une variante du lieu au hasard, pour que les arènes varient.
            var variants = NewMapBuilder.ArenaScenes(spec.Arena);
            if (string.IsNullOrWhiteSpace(spec.Prompt) || variants.Contains(spec.Prompt!.Trim()))
                SetScene(variants[Random.Shared.Next(variants.Count)]);
            await PaintAsync();
        });
        // Autre scène du lieu, tirée au hasard (différente de celle affichée). Si l'image vient de l'IA, elle ne correspondrait
        // plus : on propose de la repeindre, et sans nouvelle image rien ne change (description, nom et image restent ensemble).
        var reroll = Ui.Button("🎲 Autre scène", async (_, _) =>
        {
            var others = NewMapBuilder.ArenaScenes(spec.Arena).Where(s => s != prompt.Text.Trim()).ToList();
            if (others.Count == 0) return;
            string next = others[Random.Shared.Next(others.Count)];
            if (spec.Source != NewMapSpec.SourceAi || _arenaImage == null) { SetScene(next); return; }
            if (!AiKeyStore.Client().CanDraw)
            {
                MainWindow.ShowWarning("L'image actuelle a été peinte pour l'autre scène, et aucune IA d'images n'est prête pour en peindre une nouvelle 😕\n\nRéglez-la dans Réglages ➜ 🤖 Intelligence artificielle.");
                return;
            }
            string shown = next.Length > 140 ? next[..next.LastIndexOf(' ', 140)] + "…" : next;
            if (!MainWindow.Confirm($"Nouvelle scène : « {shown} ».\n\nL'IA va peindre une nouvelle image pour cette scène (l'image actuelle ne lui correspond plus). Continuer ?\n\nNon : l'arène reste telle quelle.")) return;
            string oldScene = prompt.Text, oldName = name.Text;
            SetScene(next);
            if (!await PaintAsync()) { prompt.Text = lastScene = oldScene; name.Text = oldName; }   // pas d'image : on revient à la scène peinte
        });
        AutomationProperties.SetName(reroll, "Autre scène du lieu au hasard");
        var file = Ui.Button("🖼️ Mon image…", (_, _) =>
        {
            var dlg = new OpenFileDialog { Filter = "Images|*.png;*.jpg;*.jpeg;*.bmp;*.webp", Title = "Image de l'arène" };
            if (dlg.ShowDialog() != true) return;
            try { SetImage(LevelsPage.ReadImage(dlg.FileName), NewMapSpec.SourceImage); }
            catch (Exception ex) when (ex is IOException or NotSupportedException or FileFormatException) { MainWindow.ShowWarning("Image illisible 😕\n\n" + ex.Message); }
        });
        AutomationProperties.SetName(drawn, "Carte dessinée par le logiciel");
        AutomationProperties.SetName(ai, "Créer l'image de l'arène avec l'IA");
        AutomationProperties.SetName(file, "Choisir mon image pour l'arène");

        // Décors du jeu : un morceau d'une rue, d'un toit, d'un bateau… recadré à la taille d'une arène.
        var pieces = new WrapPanel { Margin = new Thickness(0, 4, 0, 4) };
        var game = Ui.Button("🧱 Un décor du jeu…", async (_, _) =>
        {
            if (_arenaPieces == null)
            {
                List<(DecorPiece, RgbaImage)>? found = null;
                bool ok = await MainWindow.Instance.RunBusy("🧱 Lecture des décors du jeu…", async p => found = await Task.Run(() =>
                {
                    var (bf, data) = LevelsPage.GameData();
                    using var tx = new GameTextures(data);
                    var all = GameDecors.Pieces(bf);
                    var res = new List<(DecorPiece, RgbaImage)>();
                    for (int i = 0; i < all.Count; i++)
                    {
                        p.Report(i / (double)all.Count);
                        try { var img = GameDecors.Render(bf, tx, all[i], 0.12, out double cov); if (cov >= GameDecors.MinCoverage) res.Add((all[i], img)); }
                        catch (Exception ex) when (ex is InvalidDataException or IOException) { }
                    }
                    return res;
                }), "🧱");
                if (!ok || found == null || found.Count == 0) { if (ok) MainWindow.ShowWarning("Aucun décor du jeu n'a pu être lu 😕"); return; }
                _arenaPieces = found;
            }
            pieces.Children.Clear();
            foreach (var (piece, thumb) in _arenaPieces)
            {
                var pick = new Button
                {
                    Content = Ui.Stack(new Image { Source = LevelsPage.ToBitmap(thumb, 220), Height = 60, Stretch = Stretch.Uniform }, Ui.Text(piece.Label, 11)),
                    Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(4), Cursor = System.Windows.Input.Cursors.Hand,
                };
                AutomationProperties.SetName(pick, "Décor " + piece.Label);
                pick.Click += async (_, _) =>
                {
                    RgbaImage? made = null;
                    bool ok = await MainWindow.Instance.RunBusy("🧱 Préparation du décor…", async _ => made = await Task.Run(() =>
                    {
                        var (bf, data) = LevelsPage.GameData();
                        using var tx = new GameTextures(data);
                        return MapImage.FitHeight(GameDecors.Render(bf, tx, piece));
                    }), "🧱");
                    if (!ok || made == null) return;
                    spec.FloorBottomPx = GameDecors.TargetFloorBottom; spec.FloorTopPx = GameDecors.TargetFloorTop;
                    SetImage(made, NewMapSpec.SourceImage);
                    pieces.Children.Clear();
                };
                pieces.Children.Add(pick);
            }
        });
        AutomationProperties.SetName(game, "Choisir un décor du jeu pour l'arène");
        panel.Children.Add(Ui.Text("🖼️ Image de l'arène", 13, FontWeights.SemiBold));
        panel.Children.Add(Ui.Muted("✨ L'IA peint un décor dans le thème du lieu choisi. Vous pouvez changer la description."));
        panel.Children.Add(Ui.Row(prompt, reroll, ai));
        panel.Children.Add(QualityBox.Build(() => new[] { NewMapBuilder.ArenaDefaultWidthPx }, arena: true).View);
        panel.Children.Add(Ui.Row(file, game, drawn));
        panel.Children.Add(pieces);
        panel.Children.Add(preview); panel.Children.Add(info);

        // Ambiance
        var amb = new ComboBox { Name = "AmbianceArene", Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
        AutomationProperties.SetName(amb, "Ambiance de l'arène");
        amb.Items.Add(new ComboBoxItem { Content = "∅ Aucune", Tag = "" });
        foreach (var a in MapEffects.Ambiences) amb.Items.Add(new ComboBoxItem { Content = a.Label, Tag = a.Key });
        amb.SelectedItem = amb.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == (spec.Ambience ?? "")) ?? amb.Items[0];
        amb.SelectionChanged += (_, _) => { if ((amb.SelectedItem as ComboBoxItem)?.Tag is string k) spec.Ambience = k.Length == 0 ? null : k; };
        panel.Children.Add(Ui.Text("🌧️ Ambiance", 13, FontWeights.SemiBold)); panel.Children.Add(amb);

        // Pièges
        var trap = new ComboBox { Name = "PiegeArene", Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 4) };
        AutomationProperties.SetName(trap, "Pièges de l'arène");
        // Seulement les pièges de la Survie : ceux de l'Histoire ne s'y affichent pas.
        if (!NewMapBuilder.TrapWorksInArena(stop.Trap)) stop.Trap = TrapKind.None;
        foreach (var t in MapEffects.TrapKinds.Where(k => NewMapBuilder.TrapWorksInArena(k.Value))) trap.Items.Add(new ComboBoxItem { Content = t.Label, Tag = t.Value });
        trap.SelectedItem = trap.Items.Cast<ComboBoxItem>().First(x => (TrapKind)x.Tag == stop.Trap);
        var trapCount = LevelsPage.Stepper("Nombre de pièges", Math.Clamp(stop.Traps, 1, MapEffects.MaxTraps), 1, MapEffects.MaxTraps, v => stop.Traps = v);
        trapCount.Visibility = stop.Trap == TrapKind.None ? Visibility.Collapsed : Visibility.Visible;
        trap.SelectionChanged += (_, _) =>
        {
            if ((trap.SelectedItem as ComboBoxItem)?.Tag is not TrapKind t) return;
            stop.Trap = t; stop.Traps = Math.Clamp(stop.Traps, 1, MapEffects.MaxTraps);
            trapCount.Visibility = t == TrapKind.None ? Visibility.Collapsed : Visibility.Visible;
        };
        var suggest = Ui.Button("🎲 Selon le lieu", (_, _) =>
        {
            var t = MapEffects.TrapFor(spec.Prompt ?? BiomeLabel(spec.Arena));
            if (!NewMapBuilder.TrapWorksInArena(t)) t = TrapKind.None;
            trap.SelectedItem = trap.Items.Cast<ComboBoxItem>().First(x => (TrapKind)x.Tag == t);
            if (spec.Ambience == null && MapEffects.AmbienceFor(spec.Prompt ?? "") is { } a)
                amb.SelectedItem = amb.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == a) ?? amb.SelectedItem;
        });
        AutomationProperties.SetName(suggest, "Pièges et ambiance selon le lieu");
        // Pièges du lieu, comme dans le jeu : les groupes tirés au hasard pendant les vagues (boules, rochers, lance-flammes…).
        var placeHazards = new CheckBox { IsChecked = spec.GameHazards, Margin = new Thickness(0, 2, 0, 6) };
        AutomationProperties.SetName(placeHazards, "Pièges du lieu comme dans le jeu");
        placeHazards.Checked += (_, _) => spec.GameHazards = true;
        placeHazards.Unchecked += (_, _) => spec.GameHazards = false;
        void PlaceHazardsText()
        {
            string? what = PlaceHazards(spec.Arena);
            placeHazards.Content = spec.Arena == "survival_retro_6" ? "🎪 Pièges du lieu : non repris au lieu rétro (dessins en pixels d'époque, qui jureraient avec un décor peint)"
                : what == null ? "🎪 Pièges du lieu : ce lieu n'en a pas dans le jeu" : "🎪 Pièges du lieu, comme dans le jeu : " + what;
            placeHazards.IsEnabled = what != null;
        }
        PlaceHazardsText();
        biomeChanged += PlaceHazardsText;
        panel.Children.Add(Ui.Text("🎪 Pièges du lieu", 13, FontWeights.SemiBold));
        panel.Children.Add(placeHazards);
        panel.Children.Add(Ui.Text("🌋 Jets de lave en plus", 13, FontWeights.SemiBold));
        panel.Children.Add(Ui.Row(trap, trapCount, suggest));

        // Objets au sol
        var loot = new ComboBox { Name = "ObjetsArene", Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
        AutomationProperties.SetName(loot, "Objets posés au sol");
        foreach (var (v, l) in LevelsPage.Loots.Where(x => x.Value != CrateLoot.Specific)) loot.Items.Add(new ComboBoxItem { Content = l, Tag = v });
        loot.SelectedItem = loot.Items.Cast<ComboBoxItem>().FirstOrDefault(x => (CrateLoot)x.Tag == stop.GroundLoot) ?? loot.Items[0];
        loot.SelectionChanged += (_, _) => { if ((loot.SelectedItem as ComboBoxItem)?.Tag is CrateLoot c) stop.GroundLoot = c; };
        panel.Children.Add(Ui.Text("🗡️ Objets posés au sol au début", 13, FontWeights.SemiBold));
        panel.Children.Add(Ui.Row(LevelsPage.Stepper("Objets au sol", stop.GroundItems, 0, MapEffects.MaxGroundItems, v => stop.GroundItems = v), loot));

        var save = Ui.Button("💾 Enregistrer", async (_, _) => await SaveArenaAsync(lv, false));
        var play = Ui.Button("▶️ Enregistrer et essayer", async (_, _) => await SaveArenaAsync(lv, true), big: true);
        var cancel = Ui.Button("✖️ Annuler", (_, _) => { _arena = null; Build(); });
        var del = Ui.Button("🗑️ Supprimer", async (_, _) => await DeleteArenaAsync(lv));
        del.IsEnabled = !isNew;
        AutomationProperties.SetName(play, "Enregistrer et essayer l'arène");
        AutomationProperties.SetName(save, "Enregistrer l'arène");
        panel.Children.Add(Ui.Muted("▶️ « Essayer » prépare une survie d'essai qui ne joue que vos arènes, dans leurs lieux : lancez la Survie et allez jusqu'à ce lieu."));
        panel.Children.Add(Ui.Row(play, save, cancel, del));
        ShowPreview();
        return Ui.Card(panel, Ui.Res("J1"));
    }

    private async Task SaveArenaAsync(CustomLevel lv, bool play)
    {
        var studio = Services.Studio!;
        var spec = lv.Map!;
        if (string.IsNullOrWhiteSpace(lv.Name)) { MainWindow.ShowWarning("Donnez un nom à l'arène."); return; }
        if (studio.State.Levels.Any(l => l.Name == lv.Name && l.Id != lv.Id)) { MainWindow.ShowWarning($"Une carte s'appelle déjà « {lv.Name} »."); return; }
        if (spec.Source != NewMapSpec.SourceDrawn && _arenaImage == null) { MainWindow.ShowWarning("Choisissez l'image de l'arène, ou prenez la carte dessinée par le logiciel."); return; }
        try { NewMapBuilder.ValidateArena(spec); }
        catch (InvalidDataException ex) { MainWindow.ShowWarning(ex.Message); return; }
        var image = ArenaImage(spec);
        bool ok = await MainWindow.Instance.RunBusy("Préparation de l'image de l'arène…", _ => Task.Run(() => studio.LevelLibrary.Save(lv, image)), "🖼️");
        if (!ok) return;
        int idx = studio.State.Levels.FindIndex(l => l.Id == lv.Id);
        if (idx >= 0) studio.State.Levels[idx] = lv.Clone(); else studio.State.Levels.Add(lv.Clone());
        studio.SaveState();
        _arena = null;
        MainWindow.Instance.SetStatus($"Arène « {lv.Name} » enregistrée 💾");
        var active = studio.State.Settings.Survival;
        if (play)
        {
            var test = new CustomSurvival { Name = TestSurvivalName, Arenas = { lv.Id }, ArenasOnly = true };
            studio.State.Survivals.RemoveAll(s => s.Name == TestSurvivalName);
            studio.State.Survivals.Add(test.Clone());
            studio.SaveState();
            if (await UseAsync(test) && MainWindow.Confirm($"Arène « {lv.Name} » prête ✅\n\nDans le jeu : « SURVIE ». Elle remplace les arènes du lieu « {BiomeLabel(spec.Arena)} » le temps de l'essai.\n\nLancer le jeu maintenant ?"))
                HomePage.Play();
        }
        else if (active != null && active.Arenas.Contains(lv.Id)) await UseAsync(studio.State.Survivals.FirstOrDefault(s => s.Name == active.Name) ?? active);
        Build();
    }

    private async Task DeleteArenaAsync(CustomLevel lv)
    {
        var studio = Services.Studio!;
        if (!MainWindow.Confirm($"Supprimer l'arène « {lv.Name} » ?")) return;
        var stored = studio.State.Levels.FirstOrDefault(l => l.Id == lv.Id);
        if (stored == null) return;
        studio.State.Levels.Remove(stored);
        foreach (var sv in studio.State.Survivals) sv.Arenas.Remove(lv.Id);
        studio.SaveState();
        try { studio.LevelLibrary.MoveToTrash(stored); } catch (IOException) { }
        var active = studio.State.Settings.Survival;
        _arena = null;
        if (active != null && active.Arenas.Contains(lv.Id)) await UseAsync(studio.State.Survivals.FirstOrDefault(s => s.Name == active.Name));
        Build();
    }

    /// <summary>Partie « Arènes » de l'éditeur d'une survie : arènes créées à jouer, et « seulement les miennes ».</summary>
    private void ArenaChoices(StackPanel panel, CustomSurvival sv)
    {
        var arenas = Services.Studio!.State.Levels.Where(l => l.IsArena).ToList();
        panel.Children.Add(Ui.Text("🗺️ Mes arènes jouées dans cette survie", 13, FontWeights.SemiBold));
        if (arenas.Count == 0) { panel.Children.Add(Ui.Muted("Aucune arène créée (carte « 🗺️ Mes arènes » ci-dessus).")); return; }
        sv.Arenas.RemoveAll(id => arenas.All(a => a.Id != id));
        panel.Children.Add(Ui.Muted($"Le jeu joue d'abord le dojo, puis {ArenaRhythm()} niveaux de suite dans chaque lieu. Une arène seule dans son lieu y est rejouée. " +
                                    $"Au plus {SurvivalConfig.MaxArenasPerBiome} arènes par lieu, celles du jeu comprises (sauf « ne jouer que mes arènes »)."));
        var boxes = new List<(CheckBox Box, CustomLevel Arena)>();
        var only = new CheckBox { Content = "Dans ces lieux, ne jouer que mes arènes (sinon elles s'ajoutent à celles du jeu, tirées au hasard)", IsChecked = sv.ArenasOnly, Margin = new Thickness(0, 6, 0, 8) };
        var full = Ui.Muted("");
        void Limits()
        {
            // Une case non cochée est grisée quand son lieu est plein : rien d'impossible à choisir.
            var fullNames = new List<string>();
            foreach (var g in boxes.GroupBy(x => x.Arena.Map!.Arena))
            {
                int game = sv.ArenasOnly ? 0 : ArenaBiomes().FirstOrDefault(b => b.Key == g.Key)?.Levels ?? 0;
                bool isFull = game + g.Count(x => x.Box.IsChecked == true) >= SurvivalConfig.MaxArenasPerBiome;
                foreach (var (box, _) in g) box.IsEnabled = box.IsChecked == true || !isFull;
                if (isFull) fullNames.Add(BiomeLabel(g.Key));
            }
            full.Text = fullNames.Count == 0 ? "" : "🔒 Lieu complet : " + string.Join(", ", fullNames) + ".";
            full.Visibility = fullNames.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }
        foreach (var a in arenas)
        {
            var cb = new CheckBox { Content = $"{a.Name}  ·  {BiomeLabel(a.Map!.Arena)}", IsChecked = sv.Arenas.Contains(a.Id), Margin = new Thickness(0, 2, 0, 2) };
            AutomationProperties.SetName(cb, "Arène " + a.Name);
            cb.Checked += (_, _) => { if (!sv.Arenas.Contains(a.Id)) sv.Arenas.Add(a.Id); Limits(); };
            cb.Unchecked += (_, _) => { sv.Arenas.Remove(a.Id); Limits(); };
            boxes.Add((cb, a));
            panel.Children.Add(cb);
        }
        AutomationProperties.SetName(only, "Seulement mes arènes");
        only.Checked += (_, _) => { sv.ArenasOnly = true; Limits(); };
        only.Unchecked += (_, _) =>
        {
            sv.ArenasOnly = false;
            // Sans « seulement les miennes », les arènes du jeu comptent : on décoche ce qui dépasse.
            foreach (var g in boxes.GroupBy(x => x.Arena.Map!.Arena))
            {
                int room = SurvivalConfig.MaxArenasPerBiome - (ArenaBiomes().FirstOrDefault(b => b.Key == g.Key)?.Levels ?? 0);
                foreach (var (box, _) in g.Where(x => x.Box.IsChecked == true).Skip(Math.Max(0, room))) box.IsChecked = false;
            }
            Limits();
        };
        panel.Children.Add(full);
        panel.Children.Add(only);
        Limits();
    }
}
