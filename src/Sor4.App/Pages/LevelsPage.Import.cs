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

// Page « Niveaux » : dossier des niveaux, nouveau niveau, import de cartes.
public sealed partial class LevelsPage
{
    /// <summary>Relit le dossier des niveaux et affiche ce qui a changé dans <paramref name="info"/>.</summary>
    private async Task SyncFolderAsync(Sor4.Core.ModStudio studio, StackPanel info, bool quiet)
    {
        info.Children.Clear();
        try
        {
            var taken = studio.State.Levels.Select(l => l.Name).ToHashSet();
            var (rep, missing) = await Task.Run(() => studio.SyncLevelsFolder(ReadImage, (name, width) =>
            {
                var lv = NewLevel();
                string n = name;
                for (int i = 2; taken.Contains(n); i++) n = $"{name} {i}";
                taken.Add(n);
                lv.Name = n;
                lv.Map!.WidthPx = width;
                NewMapBuilder.Spread(lv.Map);
                return lv;
            }));
            _missing = missing.Select(l => l.Id).ToHashSet();
            if (rep.Imported.Count > 0)
            {
                SyncMyStory(studio); studio.SaveState();
                info.Children.Add(Ui.Text("🆕 Nouveaux niveaux créés depuis vos images : " + string.Join(", ", rep.Imported.Select(l => "« " + l.Name + " »")) +
                                          ". Ils ont 5 étapes de base : cliquez sur leur nom dans la liste « 🗺️ Mes niveaux » pour régler les ennemis et le sol.", 13, FontWeights.SemiBold, Ui.Res("J3")));
            }
            foreach (var w in rep.Waiting) info.Children.Add(Ui.Muted($"⏳ « {w} » : sous-dossier vide. Déposez-y une ou plusieurs images (PNG, JPEG), puis 🔄 Actualiser."));
            foreach (var p in rep.Problems) info.Children.Add(Ui.Text("⚠️ " + p, 13, FontWeights.Normal, Ui.Res("Rouge")));
            foreach (var m in missing) info.Children.Add(Ui.Text($"📁❓ « {m.Name} » : son dossier n'est plus dans le dossier des niveaux. Remettez-le, ou supprimez le niveau.", 13, FontWeights.Normal, Ui.Res("J4")));
            if (!quiet && info.Children.Count == 0) info.Children.Add(Ui.Muted($"✅ Dossier relu : {rep.Found.Count} niveau(x), rien de nouveau."));
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            info.Children.Add(Ui.Text("⚠️ Dossier des niveaux illisible : " + ex.Message, 13, FontWeights.Normal, Ui.Res("Rouge")));
        }
    }

    private UIElement FolderCard(Sor4.Core.ModStudio studio, StackPanel info)
    {
        string root = studio.LevelsFolder;
        var name = new TextBox { Width = 260, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 8, 0) };
        AutomationProperties.SetName(name, "Nom du nouveau sous-dossier");
        var add = Ui.Button("➕ Nouveau sous-dossier", (_, _) =>
        {
            string n = name.Text.Trim();
            if (n.Length == 0) { MainWindow.ShowWarning("Donnez un nom au sous-dossier (ce sera le nom du niveau)."); return; }
            try
            {
                string dir = studio.LevelLibrary.CreateFolder(n);
                OpenFolder(dir);
                MainWindow.ShowInfo($"📁 Sous-dossier « {System.IO.Path.GetFileName(dir)} » créé.\n\nDéposez-y une ou plusieurs images de décor (elles seront mises bout à bout, dans l'ordre de leur nom), puis cliquez sur « 🔄 Actualiser ».");
                Refresh();
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { MainWindow.ShowWarning(ex.Message); }
        });
        var refresh = Ui.Button("🔄 Actualiser", (_, _) => { _verbose = true; Refresh(); });
        var open = Ui.Button("📂 Ouvrir le dossier", (_, _) => { System.IO.Directory.CreateDirectory(root); OpenFolder(root); });
        AutomationProperties.SetName(refresh, "Actualiser le dossier des niveaux");
        AutomationProperties.SetName(add, "Nouveau sous-dossier");
        return Ui.Card(Ui.Stack(
            Ui.Sub("📁 Dossier des niveaux"),
            Ui.Muted("Chaque niveau a son sous-dossier, avec son image (fond.png) et ses réglages (niveau.json). Un sous-dossier qui ne contient que des images devient un nouveau niveau : " +
                     "ses images sont mises bout à bout, dans l'ordre de leur nom. Les niveaux supprimés vont dans « _corbeille ». Dossier modifiable dans Réglages ➜ 📁 Dossiers et sauvegardes."),
            Ui.Text("📍 " + root, 13, FontWeights.SemiBold),
            Ui.Row(open, refresh),
            Ui.Row(name, add),
            info), Ui.Res("J1"));
    }

    private bool _verbose;

    internal static void OpenFolder(string dir)
    {
        try { System.Diagnostics.Process.Start(new System.Diagnostics.ProcessStartInfo("explorer.exe", "\"" + dir + "\"") { UseShellExecute = true }); }
        catch (Exception ex) when (ex is System.ComponentModel.Win32Exception or InvalidOperationException) { MainWindow.ShowWarning(ex.Message); }
    }

    private IReadOnlyList<string> DefaultEnemies()
    {
        var wanted = new[] { "/chrsor4_l0_galsia", "/chrsor4_l0_donovan", "/chrsor4_l0_signal" };
        var found = wanted.Select(w => _kinds.FirstOrDefault(k => k.Path.EndsWith(w, StringComparison.Ordinal))?.Path).OfType<string>().ToList();
        if (found.Count == 0) found = _kinds.Take(3).Select(k => k.Path).ToList();
        return found;
    }

    private CustomLevel NewLevel()
    {
        var spec = new NewMapSpec();
        int[] presets = { 0, 1, 1, 2, 2 };   // 5 étapes, de plus en plus dures (comme un niveau du jeu)
        for (int i = 0; i < presets.Length; i++)
        {
            var stop = new MapStop();
            NewMapBuilder.ApplyPreset(stop, presets[i], DefaultEnemies());
            spec.Stops.Add(stop);
        }
        spec.WidthPx = NewMapBuilder.WidthFor(spec.Stops.Count);
        spec.HeightPx = MapImage.StandardHeight;
        NewMapBuilder.Spread(spec);
        return new CustomLevel { Name = NewName(), Map = spec };
    }

    /// <summary>
    /// Import en masse : chaque image choisie devient un niveau (nom du fichier, étapes tirées au hasard, de plus
    /// en plus dures, adversaire de fin) ; on peut ensuite en faire une histoire d'un clic.
    /// </summary>
    private async Task ImportManyAsync()
    {
        var studio = Services.Studio!;
        var dlg = new OpenFileDialog
        {
            Title = "Choisir les images des cartes (plusieurs à la fois : Ctrl ou Maj + clic)",
            Filter = "Images (*.png;*.jpg;*.jpeg;*.bmp)|*.png;*.jpg;*.jpeg;*.bmp", Multiselect = true,
        };
        if (dlg.ShowDialog() != true || dlg.FileNames.Length == 0) return;
        var files = dlg.FileNames.OrderBy(f => f, StringComparer.CurrentCultureIgnoreCase).ToList();
        var an = new DecorAnalyzer();
        bool analyze = MainWindow.Confirm($"🔍 Analyser les {files.Count} carte(s) pendant l'import ?\n\n{AnalyzerIntro(an)}\n\n" +
            "Oui : ambiance (pluie, feuilles…), flammes (torches, bougies, braseros, avec leurs supports dessinés par le logiciel) et événements (grille, porte, lance-flammes) " +
            "sont ajoutés seulement si le décor s'y prête.\nNon : import sans animation (vous pourrez analyser plus tard avec « 🔍 Analyser les cochés »).");
        var found = new List<string>();
        var made = new List<CustomLevel>();
        var errors = new List<string>();
        var names = studio.State.Levels.Select(l => l.Name).ToHashSet();
        var lib = studio.LevelLibrary;
        var rnd = new Random();
        await MainWindow.Instance.RunBusy($"📥 Import de {files.Count} carte(s)…", async p =>
        {
            for (int k = 0; k < files.Count; k++)
            {
                string f = files[k];
                MainWindow.Instance.SetBusyText($"📥 Carte {k + 1} sur {files.Count} : {System.IO.Path.GetFileName(f)}…");
                p.Report(k / (double)files.Count);
                try
                {
                    var img = MapImage.FitHeight(ReadImage(f));
                    string baseName = LevelLibrary.SafeName(System.IO.Path.GetFileNameWithoutExtension(f));
                    string name = baseName;
                    for (int i = 2; names.Contains(name); i++) name = $"{baseName} {i}";
                    names.Add(name);
                    var spec = new NewMapSpec();
                    int n = Math.Clamp(ExistingMaps.MaxStops(img.Width), 2, 6);
                    for (int i = 0; i < n; i++) spec.Stops.Add(new MapStop());
                    ExistingMaps.FitTo(spec, new MapChoice("", name, name, img.Width, spec.FloorBottomPx, spec.FloorTopPx));
                    StoryGenerator.RandomizeLevel(spec, _kinds, rnd);
                    if (analyze)
                    {
                        var a = await an.AnalyzeAsync(img, f, MapAnalyzer.SceneFromFileName(f), spec.Stops.Count);
                        MapAnalyzer.Apply(spec, a, rnd);
                        found.Add($"• {name} : {a.Summary()}" + (a.Why.Length > 0 ? $" — {a.Why}" : ""));
                    }
                    var lv = new CustomLevel { Name = name, Map = spec };
                    await Task.Run(() => lib.Save(lv, img));
                    made.Add(lv);
                }
                catch (Exception ex) { errors.Add($"{System.IO.Path.GetFileName(f)} : {ex.Message}"); }
            }
        }, "📥");
        if (made.Count > 0)
        {
            studio.State.Levels.AddRange(made.Select(l => l.Clone()));
            SyncMyStory(studio);
            studio.SaveState();
            FillList();
        }
        string report = $"📥 {made.Count} niveau(x) créé(s) sur {files.Count} image(s), avec des étapes tirées au hasard (à retoucher dans l'éditeur).";
        if (analyze) report += $"\n\n🔍 {an.Explain()}\n" + string.Join("\n", found.Take(12)) + (found.Count > 12 ? $"\n… et {found.Count - 12} autre(s)." : "");
        if (errors.Count > 0) report += "\n\n😕 Images non importées :\n" + string.Join("\n", errors.Take(10)) + (errors.Count > 10 ? $"\n… et {errors.Count - 10} autre(s)." : "");
        if (made.Count < 2) { if (made.Count == 0) MainWindow.ShowWarning(report); else MainWindow.ShowInfo(report); return; }
        int chapters = Math.Min(made.Count, StoryCampaign.MaxChapters);
        if (!MainWindow.Confirm(report + $"\n\nEn faire une histoire ({chapters} chapitres, dans l'ordre des fichiers) ?" +
                                (chapters > 12 ? "\n🧪 Au-delà de 12 chapitres, c'est à l'essai : l'écran du jeu n'en montre peut-être que 12." : "") +
                                (chapters < 12 ? $"\nLes chapitres {chapters + 1} à 12 seront ceux du jeu d'origine." : ""))) return;
        string storyName = "📥 " + LevelLibrary.SafeName(System.IO.Path.GetFileName(System.IO.Path.GetDirectoryName(files[0])) ?? "Import");
        string baseStory = storyName;
        for (int i = 2; studio.State.Stories.Any(s => s.Name == storyName); i++) storyName = $"{baseStory} {i}";
        studio.State.Stories.Add(new CustomStory { Name = storyName, Chapters = StoryGenerator.Chapters(made.Take(chapters)) });
        studio.SaveState();
        MainWindow.ShowInfo($"🎉 Histoire « {storyName} » créée. Choisissez-la dans la page Histoires (« 🎬 Histoire perso »).");
    }

    private string NewName()
    {
        var names = Services.Studio!.State.Levels.Select(l => l.Name).ToHashSet();
        for (int i = 1; ; i++) if (!names.Contains($"Mon niveau {i}")) return $"Mon niveau {i}";
    }

    private string? _editSnapshot;
    private object? _imageAtStart;

    /// <summary>Le niveau ouvert a des changements non enregistrés (réglages ou image).</summary>
    private bool EditIsDirty() =>
        _edit != null && (_isNew || System.Text.Json.JsonSerializer.Serialize(_edit) != _editSnapshot || !ReferenceEquals(_pickedImage, _imageAtStart));

    /// <summary>Demande avant de perdre des changements ; true = on peut quitter le niveau ouvert.</summary>
    private bool MayLeaveEdit() =>
        !EditIsDirty() || MainWindow.Confirm($"Fermer sans enregistrer ? Vos changements sur « {_edit!.Name} » seront perdus.");

    private void StartEdit(CustomLevel lv, bool isNew)
    {
        _edit = lv; _isNew = isNew;
        _pickedImage = null;
        _previewImage = null;
        if (!isNew && lv.Map?.Source is NewMapSpec.SourceImage or NewMapSpec.SourceAi)
        {
            string file = Services.Studio!.LevelImagePath(lv.Id);
            if (File.Exists(file)) { try { _pickedImage = TextureCodec.DecodePng(File.ReadAllBytes(file)); } catch (InvalidDataException) { } }
        }
        _editSnapshot = System.Text.Json.JsonSerializer.Serialize(lv);
        _imageAtStart = _pickedImage;
        DrawEditor();
        if (lv.Map == null) DrawOldFormat(lv);
    }

    /// <summary>Niveau à l'ancien format : on ne peut que le jouer ou le supprimer.</summary>
    private void DrawOldFormat(CustomLevel lv)
    {
        if (_editor == null) return;
        _editor.Children.Clear();
        _editor.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub($"🗺️ {lv.Name}"),
            Ui.Muted("Ancien format (copie de cartes du jeu) : il ne se modifie plus. Vous pouvez le jouer ou le supprimer."),
            Ui.Row(Ui.Button("▶ Jouer", async (_, _) => await PlayAsync(lv.Id)), Ui.Button("🗑️ Supprimer", async (_, _) => await DeleteAsync()))), Ui.Res("Violet")));
    }
}
