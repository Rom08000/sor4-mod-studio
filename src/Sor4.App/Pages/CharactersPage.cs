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
    private readonly List<RecolorRule> _rules = new();
    private RgbaImage? _preview;
    private ComboBox? _character, _target;
    private Image? _before, _after;
    private Slider? _tolerance;
    private ColorPicker? _picker;
    private double _fromHue = -1;
    private WrapPanel? _chips;
    private TextBlock? _rulesText;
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
        _character.SelectionChanged += (_, _) => FillOutfits();
        _target.SelectionChanged += (_, _) => _ = LoadPreviewAsync();
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("1️⃣ Le personnage"),
            Ui.Row(Label("Personnage"), _character),
            Ui.Row(Label("Tenue à modifier"), _target),
            Ui.Muted("Conseil : modifiez une tenue que vous n'utilisez pas, pour garder celle d'origine. Les images de chaque tenue ont leurs propres tailles : on part donc toujours de la tenue choisie.")), Ui.Res("Violet")));

        // 2. Couleurs
        _before = new Image { Height = 280, Margin = new Thickness(0, 0, 16, 0) };
        _after = new Image { Height = 280 };
        RenderOptions.SetBitmapScalingMode(_before, BitmapScalingMode.HighQuality);
        _chips = new WrapPanel();
        _swatch = new Border { Width = 36, Height = 24, CornerRadius = new CornerRadius(6), Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        _tolerance = HSlider(10, 60, 25);
        _tolerance.ValueChanged += (_, _) => UpdateAfter();
        _picker = new ColorPicker { Margin = new Thickness(0, 6, 0, 10) };
        _picker.ColorChanged += _ => UpdateAfter();
        _rulesText = Ui.Muted("");
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("2️⃣ Nouvelles couleurs"),
            Ui.Row(Ui.Stack(Ui.Muted("Avant"), _before), Ui.Stack(Ui.Muted("Après"), _after)),
            Ui.Text("Couleur à changer (cliquez sur une pastille) :", 14, FontWeights.Bold), _chips,
            Ui.Row(Ui.Text("Nouvelle couleur (palette ci-dessous)", 14, FontWeights.Bold), _swatch), _picker,
            Ui.Text("Étendue (plus large = plus de nuances changées)", 14), _tolerance,
            Ui.Row(Ui.Button("➕ Garder et changer une autre couleur", (_, _) => KeepRule()),
                   Ui.Button("↩️ Repartir des couleurs d'origine", (_, _) => { _rules.Clear(); _fromHue = -1; UpdateAfter(); })),
            _rulesText,
            Ui.Row(Ui.Button("🎨 Créer et installer cette tenue", async (_, _) => await CreateRecolorAsync(), big: true))), Ui.Res("Orange")));

        // 3. Images perso
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("3️⃣ Ou vos propres images"),
            Ui.Muted("Exportez les images de la tenue, retouchez-les dans votre logiciel de dessin en gardant leur nom et leur taille, puis installez le dossier. " +
                     "Les images non retouchées peuvent rester : elles seront simplement réinstallées à l'identique."),
            Ui.Row(Ui.Button("📤 Exporter les images à retoucher", async (_, _) => await ExportAsync()),
                   Ui.Button("📥 Installer mes images retouchées…", async (_, _) => await InstallFolderAsync()))), Ui.Res("Vert")));

        FillOutfits();
    }

    private static TextBlock Label(string t) { var l = Ui.Text(t, 14, FontWeights.Bold); l.Width = 150; l.VerticalAlignment = VerticalAlignment.Center; return l; }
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
        _rules.Clear(); _fromHue = -1;
        // Tenue « palette » (personnages rétro) : l'aperçu montre le personnage de la tenue d'origine, couleurs approximatives.
        var shown = src.IsPalette ? _outfits.FirstOrDefault(o => o.Character == src.Character && o.Variant == 0) ?? src : src;
        string name = CharacterLook.PreviewName(_index, shown.Folder);
        _preview = await Task.Run(() => CharacterLook.ReadImage(studio.Game.DataDir, name));
        _before!.Source = _preview == null ? null : ToBitmap(_preview);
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
                chip.Click += (_, _) => { _fromHue = h; _picker!.Color = CurrentAverage(); UpdateAfter(); };
                System.Windows.Automation.AutomationProperties.SetName(chip, $"Couleur {_chips.Children.Count + 1}");
                _chips.Children.Add(chip);
            }
        UpdateAfter();
    }

    private List<RecolorRule> AllRules()
    {
        var all = new List<RecolorRule>(_rules);
        if (_fromHue >= 0) all.Add(CurrentRule());
        return all;
    }

    /// <summary>Couleur moyenne, dans l'aperçu, de la zone de la pastille choisie (point de départ de la palette).</summary>
    private Hsv CurrentAverage() =>
        _preview == null ? new Hsv(_fromHue, 0.75, 0.85) : CharacterLook.AverageColor(_preview, _fromHue, _tolerance!.Value);

    private RecolorRule CurrentRule() => CharacterLook.RuleFor(_fromHue, CurrentAverage(), _picker!.Color, _tolerance!.Value);

    private void KeepRule()
    {
        if (_fromHue < 0) { MainWindow.ShowInfo("Cliquez d'abord sur une pastille pour choisir la couleur à changer."); return; }
        _rules.Add(CurrentRule());
        _fromHue = -1;
        UpdateAfter();
    }

    private void UpdateAfter()
    {
        if (_swatch == null || _picker == null) return;
        _swatch.Background = new SolidColorBrush(ColorPicker.ToWpf(_picker.Color));
        foreach (var c in _chips?.Children.OfType<Button>() ?? Enumerable.Empty<Button>())
            c.BorderThickness = new Thickness(c.Background is SolidColorBrush b && _fromHue >= 0 && b.Color == FromHsv(_fromHue, 0.75, 0.85) ? 3 : 0);
        var rules = AllRules();
        _rulesText!.Text = (rules.Count == 0 ? "Aucune couleur changée pour l'instant." : $"{rules.Count} couleur(s) changée(s).")
            + (Source?.IsPalette == true ? "  Personnage rétro : l'aperçu part des couleurs d'origine, le résultat en jeu peut différer un peu." : "");
        _after!.Source = _preview == null ? null : ToBitmap(rules.Count == 0 ? _preview : CharacterLook.Recolor(_preview, rules));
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
        if (rules.Count == 0) { MainWindow.ShowInfo("Choisissez d'abord une couleur à changer (pastilles) et la nouvelle couleur."); return; }
        string dir = WorkDir(src);
        string name = $"Tenue perso – {src.Character}, {dst.Label[(dst.Label.IndexOf('–') + 2)..]}";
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
        Process.Start(new ProcessStartInfo("explorer.exe", copy) { UseShellExecute = true });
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
        IReadOnlyList<string> problems = Array.Empty<string>();
        string? summary = null;
        bool ok = await MainWindow.Instance.RunBusy("Vérification et installation de vos images…", p => Task.Run(() =>
        {
            string origin = EnsureExport(src, dir, p);
            problems = CharacterLook.Check(folder, origin);
            if (problems.Count == 0) summary = Install(folder, dst, $"Tenue perso – {src.Character}, images", p);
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
        return $"« {name} » est installée ✅\n\n{info.TexturesRecognized} image(s) sur {n} remplacent la {target.Label[(target.Label.IndexOf('–') + 2)..]}." +
               (info.TexturesRecognized < n ? $"\n{n - info.TexturesRecognized} image(s) n'existent pas dans cette tenue et sont ignorées." : "") +
               "\n\nDans le jeu, choisissez cette tenue à la sélection du personnage.";
    }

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
