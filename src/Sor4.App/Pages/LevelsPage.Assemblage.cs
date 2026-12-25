using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using Sor4.Core.Formats;
using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.App.Pages;

/// <summary>« 🧱 Assembler des décors du jeu » (0.2.3) : morceaux de sol plat des niveaux du jeu, mis bout à bout.</summary>
public sealed partial class LevelsPage
{
    /// <summary>Morceaux utilisables et leur vignette, gardés pour la session (le calcul prend une demi-minute).</summary>
    private static List<(DecorPiece Piece, RgbaImage Thumb)>? _decorPieces;
    private readonly List<DecorPiece> _assembly = new();
    private RgbaImage? _assembledImage;

    private const double ThumbScale = 0.125;

    internal static (Bigfile Bf, string DataDir) GameData()
    {
        var studio = Services.Studio ?? throw new InvalidOperationException("Choisissez d'abord le dossier du jeu dans l'Accueil.");
        // Les décors d'origine : la sauvegarde du jeu d'origine si elle existe, sinon le jeu tel qu'il est.
        string path = studio.Backups.GetVanillaBigfilePath(studio.Game) ?? studio.Game.BigfilePath;
        return (Bigfile.Load(path), studio.Game.DataDir);
    }

    private UIElement AssembleCard(NewMapSpec spec, RadioButton radio)
    {
        var box = new StackPanel { Margin = new Thickness(24, 2, 0, 6) };
        var order = Ui.Muted("");
        var grid = new WrapPanel { MaxWidth = 900, HorizontalAlignment = HorizontalAlignment.Left };
        void ShowOrder() => order.Text = _assembly.Count == 0
            ? "Cliquez sur les morceaux dans l'ordre où vous voulez les traverser (2 à " + GameDecors.MaxPieces + ")."
            : "Ordre : " + string.Join("  ➜  ", _assembly.Select((p, i) => $"{i + 1}. {p.Label}"));
        void Fill()
        {
            grid.Children.Clear();
            foreach (var (piece, thumb) in _decorPieces!)
            {
                var t = new ToggleButton
                {
                    Margin = new Thickness(0, 0, 6, 6), Padding = new Thickness(2), ToolTip = piece.Label,
                    IsChecked = _assembly.Any(a => a.Id == piece.Id),
                    Content = new StackPanel { Children = { new Image { Source = ToBitmap(thumb, 260), Width = 260, Height = 70, Stretch = System.Windows.Media.Stretch.UniformToFill }, Ui.Muted(piece.Label) } },
                };
                AutomationProperties.SetName(t, "Morceau " + piece.Label);
                t.Click += (_, _) =>
                {
                    int at = _assembly.FindIndex(a => a.Id == piece.Id);
                    if (at >= 0) _assembly.RemoveAt(at);
                    else if (_assembly.Count < GameDecors.MaxPieces) _assembly.Add(piece);
                    t.IsChecked = _assembly.Any(a => a.Id == piece.Id);
                    ShowOrder();
                };
                grid.Children.Add(t);
            }
            ShowOrder();
        }
        var load = Ui.Button("🔎 Voir les morceaux du jeu", async (_, _) =>
        {
            if (_decorPieces == null)
            {
                List<(DecorPiece, RgbaImage)>? found = null;
                bool ok = await MainWindow.Instance.RunBusy("🧱 Lecture des décors du jeu…", async p => found = await Task.Run(() =>
                {
                    var (bf, data) = GameData();
                    using var tx = new GameTextures(data);
                    var all = GameDecors.Pieces(bf);
                    var res = new List<(DecorPiece, RgbaImage)>();
                    for (int i = 0; i < all.Count; i++)
                    {
                        p.Report(i / (double)all.Count);
                        try
                        {
                            var img = GameDecors.Render(bf, tx, all[i], ThumbScale, out double cov);
                            if (cov >= GameDecors.MinCoverage) res.Add((all[i], img));   // morceaux troués écartés
                        }
                        catch (Exception ex) when (ex is InvalidDataException or IOException) { }
                    }
                    return res;
                }), "🧱");
                if (!ok || found == null) return;
                if (found.Count == 0) { MainWindow.ShowWarning("Aucun décor du jeu n'a pu être lu 😕 Vérifiez le dossier du jeu dans l'Accueil."); return; }
                _decorPieces = found;
            }
            Fill();
        });
        AutomationProperties.SetName(load, "Voir les morceaux du jeu");
        var make = Ui.Button("🧱 Assembler", async (_, _) =>
        {
            if (_assembly.Count < 2) { MainWindow.ShowWarning("Choisissez au moins 2 morceaux, dans l'ordre où vous voulez les traverser."); return; }
            RgbaImage? made = null;
            var chosen = _assembly.ToList();
            bool ok = await MainWindow.Instance.RunBusy("🧱 Assemblage de la carte…", async p => made = await Task.Run(() =>
            {
                var (bf, data) = GameData();
                using var tx = new GameTextures(data);
                var parts = new List<RgbaImage>();
                for (int i = 0; i < chosen.Count; i++) { p.Report(i / (double)chosen.Count); parts.Add(GameDecors.Render(bf, tx, chosen[i])); }
                return MapImage.FitHeight(GameDecors.Assemble(parts));
            }), "🧱");
            if (!ok || made == null) return;
            _pickedImage = _assembledImage = made;
            spec.Source = NewMapSpec.SourceImage;
            spec.Prompt = string.Join(", ", chosen.Select(c => c.Label.Split(" · ")[0]).Distinct());
            spec.WidthPx = made.Width; spec.HeightPx = made.Height;
            spec.FloorBottomPx = GameDecors.TargetFloorBottom; spec.FloorTopPx = GameDecors.TargetFloorTop;
            spec.Lights.RemoveAll(l => !l.Support);
            DrawEditor();
        });
        AutomationProperties.SetName(make, "Assembler");
        box.Children.Add(Ui.Muted("Le logiciel prend des morceaux de rue des niveaux du jeu (là où le sol est plat), les redessine et les met bout à bout. Les morceaux viennent de votre jeu : rien n'est téléchargé."));
        box.Children.Add(Ui.Row(load, make));
        box.Children.Add(order);
        box.Children.Add(grid);
        if (_decorPieces != null) Fill(); else ShowOrder();
        box.Visibility = radio.IsChecked == true ? Visibility.Visible : Visibility.Collapsed;
        radio.Checked += (_, _) => box.Visibility = Visibility.Visible;
        radio.Unchecked += (_, _) => box.Visibility = Visibility.Collapsed;
        return box;
    }
}
