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

// Page « Niveaux » : fonds : décors du jeu, image IA, image perso.
public sealed partial class LevelsPage
{
    // ---------- Images ----------

    /// <summary>Lit une image (PNG, JPG, BMP…) avec le décodeur de Windows.</summary>
    private static IReadOnlyList<StandardBackground>? _standard;
    internal static IReadOnlyList<StandardBackground> Standard()
    {
        if (_standard != null) return _standard;
        using var s = typeof(LevelsPage).Assembly.GetManifestResourceStream("fonds/catalogue.json");
        _standard = s == null ? Array.Empty<StandardBackground>() : StandardBackgrounds.Parse(new StreamReader(s).ReadToEnd());
        return _standard;
    }

    internal static BitmapImage? Thumb(string id)
    {
        using var s = typeof(LevelsPage).Assembly.GetManifestResourceStream($"fonds/{id}.jpg");
        if (s == null) return null;
        var b = new BitmapImage(); b.BeginInit(); b.CacheOption = BitmapCacheOption.OnLoad; b.StreamSource = s; b.EndInit(); b.Freeze();
        return b;
    }

    /// <summary>Décors prêts à l'emploi : vignettes cliquables ; l'image complète est téléchargée au clic.</summary>
    private UIElement StandardPicker(NewMapSpec spec)
    {
        var list = Standard();
        var exp = new Expander
        {
            Header = $"🏙️ Décor prêt à l'emploi ({list.Count} décors créés par l'IA, téléchargés au besoin)",
            IsExpanded = false, Margin = new Thickness(0, 2, 0, 2),
        };
        AutomationProperties.SetName(exp, "Décors prêts à l'emploi");
        if (list.Count == 0) { exp.Content = Ui.Muted("Aucun décor dans cette version."); return exp; }
        // Vignettes créées seulement à l'ouverture (38 images).
        exp.Expanded += (_, _) =>
        {
            if (exp.Content != null) return;
            var wrap = new WrapPanel { Margin = new Thickness(24, 4, 0, 4) };
            foreach (var bg in list)
            {
                var b = bg;
                var tile = new Button
                {
                    Margin = new Thickness(0, 0, 8, 8), Padding = new Thickness(4), Cursor = System.Windows.Input.Cursors.Hand,
                    ToolTip = b.Scene + $"\n{b.Width:N0} pixels de large · {b.Size / 1048576.0:0.0} Mo à télécharger la 1re fois",
                    Content = Ui.Stack(new Image { Source = Thumb(b.Id), Width = 210, Height = 70, Stretch = Stretch.UniformToFill },
                                       new TextBlock { Text = b.Label, FontSize = 12, Width = 210, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 3, 0, 0) }),
                };
                AutomationProperties.SetName(tile, "Décor " + b.Label);
                tile.Click += async (_, _) =>
                {
                    if (!await UseStandardAsync(spec, b)) return;
                    if (NewMapBuilder.WidthFor(spec.Stops.Count) > spec.WidthPx)
                        MainWindow.ShowWarning($"Ce décor accueille au plus {ExistingMaps.MaxStops(spec.WidthPx)} étapes ; retirez des étapes avant d'enregistrer.");
                    DrawEditor();
                    MainWindow.Instance.SetStatus($"🏙️ Décor « {b.Label} » choisi.");
                };
                wrap.Children.Add(tile);
            }
            exp.Content = wrap;
        };
        return exp;
    }

    /// <summary>Télécharge (la 1re fois) un décor prêt à l'emploi et le pose sur la carte, avec ses flammes dessinées.</summary>
    private async Task<bool> UseStandardAsync(NewMapSpec spec, StandardBackground b)
    {
        string? file = null;
        string folder = System.IO.Path.Combine(Services.Paths.Downloads, "decors");
        bool ok = await MainWindow.Instance.RunBusy($"Téléchargement du décor « {b.Label} »…",
            async p => file = await StandardBackgrounds.GetAsync(Services.Http, b, folder, p), "🏙️");
        if (!ok || file == null) return false;
        try
        {
            var img = MapImage.FitHeight(ReadImage(file));
            _pickedImage = img;
            spec.Source = NewMapSpec.SourceImage;
            spec.Prompt = b.Scene;
            spec.WidthPx = img.Width; spec.HeightPx = img.Height;
            spec.FloorBottomPx = 30; spec.FloorTopPx = 420;   // même ligne du sol que les cartes IA
            // Flammes déjà dessinées dans ce décor : le jeu les anime, sans supports en plus.
            spec.Lights = b.Lights.Select(l => l.Clone()).ToList();
            if (b.Lights.Count > 0) spec.AutoLights = null;
            return true;
        }
        catch (Exception ex) { MainWindow.ShowWarning("Décor illisible 😕\n\n" + ex.Message); return false; }
    }

    /// <summary>Largeur demandée à l'IA pour la carte de ce niveau (ses étapes, plus de quoi marcher).</summary>
    private static int AiMapWidth(NewMapSpec spec) =>
        Math.Max(spec.Source == NewMapSpec.SourceDrawn ? 0 : spec.WidthPx, NewMapBuilder.WidthFor(Math.Max(spec.Stops.Count, NewMapBuilder.MinStops)) + 3000);

    /// <summary>Fait créer l'image de la carte par l'IA d'après la description <see cref="NewMapSpec.Prompt"/>.</summary>
    private async Task<bool> DrawAiAsync(NewMapSpec spec)
    {
        int width = AiMapWidth(spec);
        if (await AiStatus.CheckLocalAsync(true, false) is { } problem) { MainWindow.ShowWarning(problem); return false; }
        RgbaImage? made = null;
        bool done = await MainWindow.Instance.RunBusy("✨ Création de l'image de la carte…", async p => made = await AiMaps.DrawAsync(spec.Prompt!, width, p), "✨");
        if (!done || made == null) return false;
        _pickedImage = made;
        spec.Source = NewMapSpec.SourceAi; spec.WidthPx = made.Width; spec.HeightPx = made.Height;
        spec.FloorBottomPx = 30; spec.FloorTopPx = 420;
        spec.Lights.RemoveAll(l => !l.Support);   // flammes d'un ancien décor : leurs supports n'existent plus
        return true;
    }

    /// <summary>
    /// Fin de l'assistant de création : la carte choisie (décor, image, IA ou dessinée), puis les animations
    /// d'après le lieu, et l'enregistrement si demandé. En cas d'échec de la carte, le niveau reste ouvert.
    /// </summary>
    private async Task FinishWishAsync(Assistant.LevelWish wish)
    {
        var lv = _edit; var spec = lv?.Map;
        if (lv == null || spec == null) return;
        var rnd = new Random();
        bool mapOk = true;
        string scene = wish.Scene;
        switch (wish.Map)
        {
            case Assistant.MapDecor:
                var b = Standard().FirstOrDefault(x => x.Id == wish.Value);
                mapOk = b != null && await UseStandardAsync(spec, b);
                if (b != null) scene = b.Label + " " + b.Scene;
                break;
            case Assistant.MapImage:
                try
                {
                    var img = MapImage.FitHeight(ReadImage(wish.Value));
                    _pickedImage = img;
                    spec.Source = NewMapSpec.SourceImage; spec.WidthPx = img.Width; spec.HeightPx = img.Height;
                    if (scene.Length > 0) spec.Prompt = scene;
                }
                catch (Exception ex) { MainWindow.ShowWarning("Image illisible 😕\n\n" + ex.Message); mapOk = false; }
                break;
            case Assistant.MapAi:
                spec.Prompt = scene;
                mapOk = scene.Length >= 5 && await DrawAiAsync(spec);
                break;
            default:
                spec.Source = NewMapSpec.SourceDrawn; spec.Prompt = scene.Length > 0 ? scene : spec.Prompt;
                spec.WidthPx = NewMapBuilder.WidthFor(spec.Stops.Count); spec.HeightPx = MapImage.StandardHeight;
                break;
        }
        if (!mapOk)
        {
            spec.Source = NewMapSpec.SourceDrawn; _pickedImage = null;
            spec.WidthPx = NewMapBuilder.WidthFor(spec.Stops.Count); spec.HeightPx = MapImage.StandardHeight;
        }
        // Carte plus courte que le niveau demandé : des étapes du milieu sont retirées (la dernière et son adversaire restent).
        int before = spec.Stops.Count;
        if (spec.Source is NewMapSpec.SourceImage or NewMapSpec.SourceAi)
            while (spec.Stops.Count > ExistingMaps.MaxStops(spec.WidthPx) && spec.Stops.Count > 2) spec.Stops.RemoveAt(spec.Stops.Count / 2);
        NewMapBuilder.Spread(spec);
        wish.Recipe.ApplyEffects(spec, scene, rnd);
        DrawEditor();
        string note = (before > spec.Stops.Count ? $" Cette carte tient {spec.Stops.Count} étapes : {before - spec.Stops.Count} retirée(s)." : "") +
                      (mapOk ? "" : " ⚠️ La carte choisie n'a pas pu être préparée : carte dessinée par le logiciel à la place, à changer ci-dessous.");
        if (wish.Save && mapOk)
        {
            await SaveAsync(false);
            var studio = Services.Studio!;
            if (studio.State.Levels.FirstOrDefault(l => l.Id == lv.Id) is { } saved)
            {
                StartEdit(saved.Clone(), false); FillList();   // rouvert : on voit le résultat et on peut le retoucher
                bool inStory = studio.State.MyStoryIds.Contains(lv.Id);
                MainWindow.Instance.SetStatus($"🧙 Niveau « {lv.Name} » créé et enregistré" + (inStory ? ", ajouté à « 🎮 Histoire perso »." : " (glissez-le dans « 🎮 Histoire perso » pour le jouer).") + note);
            }
        }
        else MainWindow.Instance.SetStatus("🧙 Niveau préparé par l'assistant : vérifiez-le puis « 💾 Enregistrer »." + note);
        if (!mapOk) MainWindow.ShowWarning("La carte choisie n'a pas pu être préparée 😕\nLe niveau est ouvert avec la carte dessinée par le logiciel : choisissez-en une autre, puis « 💾 Enregistrer ».");
    }

    internal static RgbaImage ReadImage(string file)
    {
        var bmp = new BitmapImage();
        bmp.BeginInit();
        bmp.CacheOption = BitmapCacheOption.OnLoad;
        bmp.UriSource = new Uri(file);
        bmp.EndInit();
        var conv = new FormatConvertedBitmap(bmp, PixelFormats.Bgra32, null, 0);
        int w = conv.PixelWidth, h = conv.PixelHeight;
        var px = new byte[w * h * 4];
        conv.CopyPixels(px, w * 4, 0);
        for (int i = 0; i < px.Length; i += 4) (px[i], px[i + 2]) = (px[i + 2], px[i]);
        return new RgbaImage(w, h, px, premultiplied: false);
    }

    internal static BitmapSource ToBitmap(RgbaImage img, int maxWidth)
    {
        int step = Math.Max(1, (int)Math.Ceiling(img.Width / (double)maxWidth));
        int w = img.Width / step, h = img.Height / step;
        var px = new byte[w * h * 4];
        for (int y = 0; y < h; y++)
            for (int x = 0; x < w; x++)
            {
                int s = ((y * step) * img.Width + x * step) * 4, d = (y * w + x) * 4;
                px[d] = img.Pixels[s + 2]; px[d + 1] = img.Pixels[s + 1]; px[d + 2] = img.Pixels[s]; px[d + 3] = 255;
            }
        var bmp = BitmapSource.Create(w, h, 96, 96, PixelFormats.Bgra32, null, px, w * 4);
        bmp.Freeze();
        return bmp;
    }

    private RgbaImage CurrentImage(NewMapSpec spec)
    {
        if (spec.Source is NewMapSpec.SourceImage or NewMapSpec.SourceAi && _pickedImage != null) return _pickedImage;
        if (_previewImage == null || _previewImage.Width != spec.WidthPx)
            _previewImage = MapImage.Generate(spec.WidthPx, spec.HeightPx, spec.FloorBottomPx, spec.FloorTopPx);
        return _previewImage;
    }
}
