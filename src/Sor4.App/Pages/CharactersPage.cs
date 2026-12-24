using System.Diagnostics;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Sor4.Core.Characters;
using Sor4.Core.Textures;

namespace Sor4.App.Pages;

/// <summary>Assistant d'apparence : nouvelles couleurs ou vos propres images pour une tenue d'un personnage.</summary>
public sealed class CharactersPage : UserControl, IRefreshable
{
    private readonly StackPanel _root = new();
    private TextureIndex? _index;
    private IReadOnlyList<Outfit> _outfits = Array.Empty<Outfit>();
    /// <summary>Une partie du personnage (vêtement, cheveux, peau…) et la couleur qu'on lui donne.</summary>
    private sealed class Part { public RecolorRule Zone = null!; public Hsv Color; }
    private readonly List<Part> _parts = new();
    private Part? _current;
    private bool _syncing;
    private RgbaImage? _preview;
    private ComboBox? _character, _target;
    private Image? _before, _after;
    private Slider? _tolerance;
    private ColorPicker? _picker;
    private WrapPanel? _chips, _partsPanel, _shortcuts;
    private TextBlock? _rulesText, _currentName;
    private Border? _swatch;

    public CharactersPage() => Content = Ui.Scroll(_root);

    public void Refresh() => _ = BuildAsync();

    private async Task BuildAsync()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title("Personnages 🎨"));
        var studio = Services.Studio;
        if (studio == null) { _root.Children.Add(Ui.Empty("🔍", "Choisissez d'abord le dossier du jeu dans l'Accueil.")); return; }
        _root.Children.Add(Ui.Muted("Lecture des images du jeu… ⏳"));
        try { await Task.Run(() => { _index = studio.LoadTextureIndex(); _outfits = CharacterLook.ListOutfits(_index); }); }
        catch (Exception ex) { _root.Children.RemoveAt(1); _root.Children.Add(Ui.Empty("😕", "Images du jeu illisibles : " + ex.Message)); return; }
        _root.Children.RemoveAt(1);
        if (_outfits.Count == 0) { _root.Children.Add(Ui.Empty("🖼️", "Aucune tenue de personnage trouvée dans les fichiers du jeu.")); return; }

        _root.Children.Add(Ui.Muted("Donnez une nouvelle apparence à un personnage : de nouvelles couleurs en quelques clics, ou vos propres images. " +
                                    "Les coups et les animations restent ceux du personnage. La nouvelle apparence remplace une de ses tenues : " +
                                    "choisissez-la dans le jeu, à la sélection du personnage. Pour revenir en arrière, désactivez le mod dans la page Mods."));

        // 1. Personnage et tenues
        _character = new ComboBox { Name = "Personnage", Width = 260, ItemsSource = _outfits.Select(o => o.Character).Distinct().ToList(), SelectedIndex = 0 };
        _target = new ComboBox { Name = "Tenue", Width = 260 };
        System.Windows.Automation.AutomationProperties.SetName(_character, "Personnage"); System.Windows.Automation.AutomationProperties.SetName(_target, "Tenue à modifier");
        _character.SelectionChanged += (_, _) => FillOutfits();
        _target.SelectionChanged += (_, _) => _ = LoadPreviewAsync();
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("① Le personnage"),
            Ui.Row(Label("Personnage"), _character),
            Ui.Row(Label("Tenue à modifier"), _target),
            Ui.Muted("Conseil : modifiez une tenue que vous n'utilisez pas, pour garder celle d'origine. Les images de chaque tenue ont leurs propres tailles : on part donc toujours de la tenue choisie.")), Ui.Res("Violet")));

        // 2. Couleurs
        _before = new Image { Height = 380, Margin = new Thickness(0, 0, 16, 0), Cursor = System.Windows.Input.Cursors.Hand,
                              ToolTip = "Cliquez sur une partie du personnage pour la recolorer" };
        _after = new Image { Height = 380 };
        RenderOptions.SetBitmapScalingMode(_before, BitmapScalingMode.HighQuality);
        System.Windows.Automation.AutomationProperties.SetName(_before, "Image Avant : cliquez sur une partie");
        _before.MouseLeftButtonUp += (_, e) => PickAt(e.GetPosition(_before));
        _chips = new WrapPanel();
        _partsPanel = new WrapPanel { Margin = new Thickness(0, 4, 0, 6) };
        _shortcuts = new WrapPanel { Margin = new Thickness(0, 2, 0, 6) };
        _currentName = Ui.Text("", 13, FontWeights.Bold);
        _swatch = new Border { Width = 36, Height = 24, CornerRadius = new CornerRadius(6), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        _tolerance = HSlider(0, 3, CharacterLook.DefaultSpread);
        _tolerance.IsSnapToTickEnabled = true; _tolerance.TickFrequency = 1;
        _tolerance.ValueChanged += (_, _) => OnToleranceChanged();
        _picker = new ColorPicker { Margin = new Thickness(0, 6, 0, 10) };
        _picker.ColorChanged += c => { if (_current != null && !_syncing) { _current.Color = c; UpdateAfter(); } };
        _rulesText = Ui.Muted("");
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("② Nouvelles couleurs"),
            Ui.Text("1. Choisissez une partie : un raccourci ci-dessous, ou un clic directement sur le personnage dans l'image « Avant » (gants, ceinture, détail…).", 14),
            _shortcuts,
            Ui.Text("2. Choisissez sa nouvelle couleur dans la palette.   3. Cliquez sur une autre partie : la précédente est gardée.", 14),
            Ui.Muted("La partie choisie reste en couleur dans « Avant », le reste pâlit : c'est exactement ce qui va changer. Les ombres et les reflets sont gardés. " +
                     "Les parties qui ont la même couleur changent ensemble, car le jeu réutilise ses couleurs sur toutes les images du personnage. " +
                     "Les parties noires, grises ou blanches (cheveux, pantalon, chemise) se recolorent aussi, avec les autres zones de même ton."),
            Ui.Row(Ui.Stack(Ui.Muted("Avant (cliquez ici)"), _before), Ui.Stack(Ui.Muted("Après"), _after)),
            Ui.Text("Parties modifiées (cliquez pour la reprendre, ✖ pour l'annuler) :", 13, FontWeights.Bold), _partsPanel,
            Ui.Muted("Ou partez d'une couleur de la tenue :"), _chips,
            Ui.Row(_currentName, _swatch), _picker,
            Ui.Text("Étendue : à gauche, seulement les couleurs exactes de la partie ; à droite, aussi les nuances voisines (si des pixels restent d'origine)", 14), _tolerance,
            Ui.Row(Ui.Button("↩️ Repartir des couleurs d'origine", (_, _) => { _parts.Clear(); _current = null; UpdateAfter(); })),
            _rulesText,
            Ui.Row(Ui.Button("🎨 Créer et installer cette tenue", async (_, _) => await CreateRecolorAsync(), big: true))), Ui.Res("Orange")));

        // 3. Images perso
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("③ Ou vos propres images"),
            Ui.Muted("Exportez les images de la tenue, retouchez-les dans votre logiciel de dessin en gardant leur nom et leur taille, puis installez le dossier. " +
                     "Les images non retouchées peuvent rester : elles seront simplement réinstallées à l'identique."),
            Ui.Row(Ui.Button("📤 Exporter les images à retoucher", async (_, _) => await ExportAsync()),
                   Ui.Button("📥 Installer mes images retouchées…", async (_, _) => await InstallFolderAsync()))), Ui.Res("J3")));

        FillOutfits();
    }

    private static TextBlock Label(string t) { var l = Ui.Text(t, 13, FontWeights.Bold); l.Width = 150; l.VerticalAlignment = VerticalAlignment.Center; return l; }
    private static Slider HSlider(double min, double max, double v) =>
        new() { Minimum = min, Maximum = max, Value = v, Width = 520, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 8) };

    private IEnumerable<Outfit> CurrentOutfits() => _outfits.Where(o => o.Character == (string?)_character?.SelectedItem);
    private Outfit? Source => Target;
    private Outfit? Target => _target?.SelectedItem is ComboBoxItem { Tag: Outfit o } ? o : null;

    private void FillOutfits()
    {
        var list = CurrentOutfits().ToList();
        _target!.Items.Clear();
        foreach (var o in list) _target.Items.Add(new ComboBoxItem { Content = o.Label + (o.IsPalette ? "  (palette de couleurs)" : ""), Tag = o });
        _target.SelectedIndex = list.Count - 1;
    }

    private async Task LoadPreviewAsync()
    {
        var studio = Services.Studio; var src = Source;
        if (studio == null || src == null || _index == null) return;
        _parts.Clear(); _current = null;
        // Tenue « palette » (personnages rétro) : l'aperçu montre le personnage de la tenue d'origine, couleurs approximatives.
        var shown = src.IsPalette ? _outfits.FirstOrDefault(o => o.Character == src.Character && o.Variant == 0) ?? src : src;
        string name = CharacterLook.PreviewName(_index, shown.Folder);
        _preview = await Task.Run(() => CharacterLook.ReadImage(studio.Game.DataDir, name));
        _before!.Source = _preview == null ? null : ToBitmap(_preview);
        var preview = _preview;
        // Raccourcis : carte des parties du personnage (relevée à la main pour chaque personnage du jeu). Autre tenue du
        // même personnage : mêmes dessins, autres couleurs, la carte est transposée depuis la tenue d'origine.
        var model = PartModel.For(shown.Folder);
        if (model != null && preview != null && shown.Variant > 0 && !shown.IsPalette
            && _outfits.FirstOrDefault(o => o.Character == shown.Character && o.Variant == 0) is { } baseOutfit)
        {
            var basePreview = await Task.Run(() => CharacterLook.ReadImage(studio.Game.DataDir, CharacterLook.PreviewName(_index, baseOutfit.Folder)));
            if (basePreview != null) { var m0 = model; model = await Task.Run(() => m0.Derive(basePreview, preview)); }
        }
        _model = model;
        _owner = model == null || preview == null ? null : await Task.Run(() => model.Classify(preview));
        BuildShortcuts(model == null || preview == null ? Array.Empty<Zone>() : await Task.Run(() => CharacterLook.ModelParts(model, preview)));
        _chips!.Children.Clear();
        if (_preview != null)
            foreach (var (hue, _) in CharacterLook.DominantHues(_preview).Take(6))
            {
                double h = hue;
                var chip = new Button
                {
                    Width = 44, Height = 32, Margin = new Thickness(0, 4, 8, 4), Cursor = System.Windows.Input.Cursors.Hand,
                    Background = new SolidColorBrush(FromHsv(h, 0.75, 0.85)), ToolTip = "Changer cette couleur",
                };
                chip.Click += (_, _) =>
                {
                    var zone = new RecolorRule(h, h, 10 + CharacterLook.DefaultSpread * 10);
                    var avg = CharacterLook.AverageColor(_preview, zone);
                    AddOrSelect(zone with { Average = avg, Target = avg, Name = CharacterLook.ColorName(avg) });
                };
                System.Windows.Automation.AutomationProperties.SetName(chip, $"Couleur {_chips.Children.Count + 1}");
                _chips.Children.Add(chip);
            }
        UpdateAfter();
    }

    private PartModel? _model;
    private int[]? _owner;

    /// <summary>Raccourcis des parties du personnage (Cheveux, Peau, Jupe, Bottes…), d'après sa carte des parties.</summary>
    private void BuildShortcuts(IReadOnlyList<Zone> zones)
    {
        _shortcuts!.Children.Clear();
        if (zones.Count == 0)
        {
            _shortcuts.Children.Add(Ui.Muted("Pas de raccourcis pour ce personnage : cliquez directement sur la partie dans l'image « Avant »."));
            return;
        }
        foreach (var zone in zones)
        {
            var def = _model!.Parts[zone.Rule.Part];
            var label = new StackPanel { Orientation = Orientation.Horizontal };
            label.Children.Add(new TextBlock { Text = PartModel.Icon(def.Key) + " " + def.Name, FontSize = 14, VerticalAlignment = VerticalAlignment.Center });
            if (zone.Pixels > 0 && zone.Rule.Average is { } avg)
                label.Children.Add(new Border { Width = 14, Height = 14, CornerRadius = new CornerRadius(7), Margin = new Thickness(8, 0, 0, 0),
                                                Background = new SolidColorBrush(ColorPicker.ToWpf(avg)), BorderBrush = Brushes.White, BorderThickness = new Thickness(1) });
            var b = new Button
            {
                Content = label, Margin = new Thickness(0, 4, 8, 4), Padding = new Thickness(12, 6, 12, 6), Cursor = System.Windows.Input.Cursors.Hand,
                IsEnabled = zone.Pixels > 0,
                ToolTip = zone.Pixels > 0 ? $"Recolorer : {def.Name}" : $"{def.Name} : pas visible sur l'image d'aperçu de cette tenue",
            };
            System.Windows.Automation.AutomationProperties.SetName(b, "Raccourci " + def.Name);
            b.Click += (_, _) => AddOrSelect(zone.Rule);
            _shortcuts.Children.Add(b);
        }
    }

    /// <summary>Les parties dont la couleur a changé, prêtes à appliquer (dans l'ordre : la dernière choisie l'emporte en cas de recouvrement).</summary>
    private List<RecolorRule> AllRules() =>
        _parts.AsEnumerable().Reverse().Where(p => ColorMath.ToHex(p.Color) != ColorMath.ToHex(p.Zone.Average ?? p.Color))
              .Select(p => CharacterLook.WithColor(p.Zone, p.Color)).ToList();

    /// <summary>Clic dans l'image « Avant » : repère la partie sous la souris.</summary>
    private void PickAt(Point pos)
    {
        if (_preview == null || _before == null || _before.ActualWidth <= 0) return;
        int x = (int)(pos.X / _before.ActualWidth * _preview.Width), y = (int)(pos.Y / _before.ActualHeight * _preview.Height);
        // Déjà une partie choisie à cet endroit : on la reprend.
        if (x >= 0 && y >= 0 && x < _preview.Width && y < _preview.Height)
        {
            int i = (y * _preview.Width + x) * 4;
            var c = ColorMath.FromRgb(_preview.Pixels[i], _preview.Pixels[i + 1], _preview.Pixels[i + 2]);
            var hit = _parts.LastOrDefault(p => p.Zone.Model != null
                ? _owner != null && _owner[i / 4] == p.Zone.Part
                : _preview.Pixels[i + 3] > 0 && c.V >= 0.06 && CharacterLook.Weight(p.Zone, c.H, c.S, c.V) >= 0.5);
            if (hit != null) { Select(hit); return; }
        }
        var zone = CharacterLook.ZoneAt(_preview, x, y);
        if (zone == null)
        {
            MainWindow.Instance.SetStatus("Ici, rien à recolorer : fond, contour, noir, blanc ou gris. Cliquez sur une partie colorée.");
            return;
        }
        AddOrSelect(zone.Rule);
    }

    private void AddOrSelect(RecolorRule zone)
    {
        var same = _parts.FirstOrDefault(p => SameZone(p.Zone, zone));
        if (same != null) { Select(same); return; }
        var part = new Part { Zone = zone, Color = zone.Average ?? new Hsv(zone.FromHue, 0.75, 0.85) };
        _parts.Add(part);
        Select(part);
        MainWindow.Instance.SetStatus($"Partie choisie : {zone.Name}. Choisissez sa nouvelle couleur dans la palette 🎨");
    }

    /// <summary>Même partie déjà choisie (re-clic au même endroit ou sur une pièce de même couleur).</summary>
    private static bool SameZone(RecolorRule a, RecolorRule b)
    {
        if (a.Model != null || b.Model != null) return a.Model != null && b.Model != null && a.Part == b.Part;
        if (a.RegionBins != null && b.RegionBins != null)
            return a.RegionBins.Count(b.RegionBins.Contains) * 2 > Math.Min(a.RegionBins.Count, b.RegionBins.Count);
        return a.RegionBins == null && b.RegionBins == null && Math.Abs(((a.FromHue - b.FromHue) % 360 + 540) % 360 - 180) < 4;
    }

    private void Select(Part part)
    {
        _current = part;
        _syncing = true;
        _picker!.Color = part.Color;
        _tolerance!.Value = part.Zone.RegionBins != null ? part.Zone.Tolerance : CharacterLook.DefaultSpread;
        _syncing = false;
        UpdateAfter();
    }

    private void OnToleranceChanged()
    {
        if (_syncing || _current == null || _preview == null) return;
        var z = CharacterLook.WithSpread(_current.Zone, (int)Math.Round(_tolerance!.Value));
        _current.Zone = z with { Average = CharacterLook.AverageColor(_preview, z) };
        UpdateAfter();
    }

    private void UpdateAfter()
    {
        if (_swatch == null || _picker == null) return;
        _swatch.Background = new SolidColorBrush(ColorPicker.ToWpf(_current?.Color ?? _picker.Color));
        _currentName!.Text = _current == null ? "Nouvelle couleur : cliquez d'abord sur une partie dans « Avant »" : $"Nouvelle couleur de « {_current.Zone.Name} »";
        _picker.IsEnabled = _current != null; _tolerance!.IsEnabled = _current != null && _current.Zone.Model == null;   // partie nommée : déjà exacte
        _tolerance.ToolTip = _current != null && _current.Zone.Model != null ? "Étendue inutile ici : cette partie est déjà délimitée exactement." : null;
        ToolTipService.SetShowOnDisabled(_tolerance, true);
        _picker.Opacity = _current == null ? 0.5 : 1;
        BuildPartsPanel();
        var rules = AllRules();
        _rulesText!.Text = (rules.Count == 0 ? "Aucune couleur changée pour l'instant." : $"{rules.Count} partie(s) recolorée(s).")
            + (Source?.IsPalette == true ? "  Personnage rétro : l'aperçu part des couleurs d'origine, le résultat en jeu peut différer un peu." : "");
        if (_preview == null) { _before!.Source = _after!.Source = null; return; }
        _before!.Source = ToBitmap(_current == null ? _preview : CharacterLook.Highlight(_preview, _current.Zone));
        _after!.Source = ToBitmap(rules.Count == 0 ? _preview : CharacterLook.Recolor(_preview, rules));
    }

    private void BuildPartsPanel()
    {
        _partsPanel!.Children.Clear();
        if (_parts.Count == 0) { _partsPanel.Children.Add(Ui.Muted("Aucune pour l'instant.")); return; }
        foreach (var part in _parts)
        {
            var p = part;
            Border Dot(Hsv c) => new() { Width = 22, Height = 22, CornerRadius = new CornerRadius(11), Background = new SolidColorBrush(ColorPicker.ToWpf(c)),
                                         BorderBrush = Brushes.White, BorderThickness = new Thickness(2), VerticalAlignment = VerticalAlignment.Center };
            var row = new StackPanel { Orientation = Orientation.Horizontal };
            row.Children.Add(Dot(p.Zone.Average ?? p.Color));
            row.Children.Add(new TextBlock { Text = " → ", Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(Dot(p.Color));
            row.Children.Add(new TextBlock { Text = "  " + p.Zone.Name, Foreground = Brushes.White, VerticalAlignment = VerticalAlignment.Center, FontWeight = p == _current ? FontWeights.Bold : FontWeights.Normal });
            var remove = new Button { Content = "✖", Margin = new Thickness(8, 0, 0, 0), Padding = new Thickness(6, 0, 6, 0), Cursor = System.Windows.Input.Cursors.Hand,
                                      Background = Brushes.Transparent, Foreground = Brushes.White, BorderThickness = new Thickness(0), ToolTip = "Annuler cette partie" };
            System.Windows.Automation.AutomationProperties.SetName(remove, $"Annuler {p.Zone.Name}");
            remove.Click += (_, e) => { _parts.Remove(p); if (_current == p) _current = _parts.LastOrDefault(); if (_current != null) Select(_current); else UpdateAfter(); e.Handled = true; };
            row.Children.Add(remove);
            var card = new Button
            {
                Content = row, Margin = new Thickness(0, 4, 10, 4), Padding = new Thickness(10, 6, 6, 6), Cursor = System.Windows.Input.Cursors.Hand,
                BorderThickness = new Thickness(p == _current ? 2 : 1), ToolTip = "Reprendre cette partie",
                Background = new SolidColorBrush(Color.FromArgb(40, 255, 255, 255)),
            };
            System.Windows.Automation.AutomationProperties.SetName(card, $"Partie {p.Zone.Name}");
            card.Click += (_, _) => Select(p);
            _partsPanel.Children.Add(card);
        }
    }

    private string WorkDir(Outfit o) => Path.Combine(Services.Paths.Root, "personnages", o.Folder.Replace('/', '_'));

    /// <summary>Exporte (une seule fois) les images d'origine d'une tenue ; renvoie le dossier.</summary>
    private static string EnsureExport(Outfit o, string dir, IProgress<double> p)
    {
        string origin = Path.Combine(dir, "origine");
        if (Directory.Exists(origin) && Directory.EnumerateFiles(origin, "*.png", SearchOption.AllDirectories).Count() >= o.Images) return origin;
        if (Directory.Exists(origin)) Directory.Delete(origin, true);
        CharacterLook.Export(Services.Studio!.Game.DataDir, o.Folder, origin, p);
        return origin;
    }

    private async Task CreateRecolorAsync()
    {
        var studio = Services.Studio; var src = Source; var dst = Target;
        if (studio == null || src == null || dst == null) return;
        var rules = AllRules();
        if (rules.Count == 0) { MainWindow.ShowInfo("Cliquez d'abord sur une partie du personnage dans l'image « Avant », puis choisissez sa nouvelle couleur."); return; }
        string dir = WorkDir(src);
        string name = $"Tenue perso – {src.Character}, {OutfitName(dst.Label)}";
        if (!ConfirmReplace(name)) return;
        string? summary = null;
        bool ok = await MainWindow.Instance.RunBusy("Création de la tenue… (les images sont recoloriées une à une)", p => Task.Run(() =>
        {
            string origin = EnsureExport(src, dir, p);
            string colors = Path.Combine(dir, "couleurs");
            if (Directory.Exists(colors)) Directory.Delete(colors, true);
            CharacterLook.RecolorFolder(origin, colors, rules, p);
            summary = Install(colors, dst, name, p);
        }), "🎨");
        if (ok) Done(summary!);
    }

    private async Task ExportAsync()
    {
        var src = Source;
        if (Services.Studio == null || src == null) return;
        string dir = WorkDir(src); string? origin = null;
        bool ok = await MainWindow.Instance.RunBusy("Export des images de la tenue…", p => Task.Run(() => origin = EnsureExport(src, dir, p)), "📤");
        if (!ok) return;
        string copy = Path.Combine(dir, "a-retoucher");
        if (!Directory.Exists(copy)) CopyDir(origin!, copy);
        LevelsPage.OpenFolder(copy);
        MainWindow.Instance.SetStatus($"Images exportées dans {copy} 📤");
    }

    private async Task InstallFolderAsync()
    {
        var src = Source; var dst = Target;
        if (Services.Studio == null || src == null || dst == null) return;
        string dir = WorkDir(src);
        var dlg = new OpenFolderDialog { Title = "Dossier de vos images retouchées", InitialDirectory = Directory.Exists(Path.Combine(dir, "a-retoucher")) ? Path.Combine(dir, "a-retoucher") : dir };
        if (dlg.ShowDialog() != true) return;
        string folder = dlg.FolderName;
        string modName = $"Tenue perso – {src.Character}, images";
        if (!ConfirmReplace(modName)) return;
        IReadOnlyList<string> problems = Array.Empty<string>();
        string? summary = null;
        bool ok = await MainWindow.Instance.RunBusy("Vérification et installation de vos images…", p => Task.Run(() =>
        {
            string origin = EnsureExport(src, dir, p);
            problems = CharacterLook.Check(folder, origin);
            if (problems.Count == 0) summary = Install(folder, dst, modName, p);
        }), "📥");
        if (!ok) return;
        if (problems.Count > 0)
        {
            MainWindow.ShowWarning("Rien n'a été installé. Ces images ne correspondent pas à la tenue :\n\n" + string.Join("\n", problems.Take(12)) +
                                   (problems.Count > 12 ? $"\n… et {problems.Count - 12} autre(s)." : "") +
                                   "\n\nChaque image doit garder le nom et la taille de l'image exportée.");
            return;
        }
        Done(summary!);
    }

    /// <summary>Emballe les images en mod, remplace une éventuelle version précédente du même mod et l'active.</summary>
    private static string Install(string pngDir, Outfit target, string name, IProgress<double> p)
    {
        var studio = Services.Studio!;
        string zip = Path.Combine(Path.GetDirectoryName(pngDir)!, "tenue.zip");
        var index = studio.LoadTextureIndex();
        int n = CharacterLook.BuildModArchive(pngDir, target.Folder, zip, index);
        foreach (var old in studio.Mods.List().Where(m => m.Name == name).ToList()) studio.UninstallMod(old.Id, p);
        var info = studio.Mods.ImportArchive(zip, name, studio.Game.BuildId, textureIndex: index);
        info = studio.SetTextureTarget(info.Id, target.Folder);      // jamais ailleurs que dans cette tenue
        studio.ActivateMod(info.Id, p);
        return $"« {name} » est installée ✅\n\n{info.TexturesRecognized} image(s) sur {n} remplacent la {OutfitName(target.Label)}." +
               (info.TexturesRecognized < n ? $"\n{n - info.TexturesRecognized} image(s) n'existent pas dans cette tenue et sont ignorées." : "") +
               "\n\nDans le jeu, choisissez cette tenue à la sélection du personnage.";
    }

    private static string OutfitName(string label)
    {
        int i = label.IndexOf('–');
        return i >= 0 && i + 2 <= label.Length ? label[(i + 2)..] : label;
    }

    /// <summary>Une tenue perso du même nom serait remplacée : on demande d'abord.</summary>
    private static bool ConfirmReplace(string name) =>
        !Services.Studio!.Mods.List().Any(m => m.Name == name) ||
        MainWindow.Confirm($"Une tenue « {name} » est déjà installée. La remplacer par la nouvelle ?");

    private static void Done(string summary)
    {
        MainWindow.Instance.SetStatus("Tenue installée 🎉");
        MainWindow.ShowInfo(summary);
    }

    private static void CopyDir(string from, string to)
    {
        foreach (var f in Directory.GetFiles(from, "*", SearchOption.AllDirectories))
        {
            string d = Path.Combine(to, Path.GetRelativePath(from, f));
            Directory.CreateDirectory(Path.GetDirectoryName(d)!);
            File.Copy(f, d, true);
        }
    }

    private static BitmapSource ToBitmap(RgbaImage img)
    {
        var bgra = new byte[img.Pixels.Length];
        for (int i = 0; i < bgra.Length; i += 4)
        { bgra[i] = img.Pixels[i + 2]; bgra[i + 1] = img.Pixels[i + 1]; bgra[i + 2] = img.Pixels[i]; bgra[i + 3] = img.Pixels[i + 3]; }
        var bmp = BitmapSource.Create(img.Width, img.Height, 96, 96, PixelFormats.Bgra32, null, bgra, img.Width * 4);
        bmp.Freeze();
        return bmp;
    }

    private static Color FromHsv(double h, double s, double v)
    {
        double c = v * s, x = c * (1 - Math.Abs(h / 60 % 2 - 1)), m = v - c;
        var (r, g, b) = (h % 360) switch { < 60 => (c, x, 0.0), < 120 => (x, c, 0.0), < 180 => (0.0, c, x), < 240 => (0.0, x, c), < 300 => (x, 0.0, c), _ => (c, 0.0, x) };
        return Color.FromRgb((byte)((r + m) * 255), (byte)((g + m) * 255), (byte)((b + m) * 255));
    }
}
