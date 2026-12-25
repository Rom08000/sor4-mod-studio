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

// Page « Niveaux » : analyse des décors (IA qui regarde l'image, ou nom du lieu).
public sealed partial class LevelsPage
{
    /// <summary>
    /// Analyse des décors : l'IA de conception regarde l'image si elle le peut, sinon le nom du lieu sert.
    /// Après une erreur de l'IA, les images suivantes sont analysées sans elle (un seul message).
    /// </summary>
    private sealed class DecorAnalyzer
    {
        private AiClient? _ai;
        public string? AiError { get; private set; }
        public int ByAi, ByName;
        public DecorAnalyzer() { try { var c = AiKeyStore.Client(); if (c.CanSee) _ai = c; } catch (Exception) { } }
        public bool UsesAi => _ai != null;

        public async Task<MapAnalysis> AnalyzeAsync(RgbaImage img, string file, string scene, int stops)
        {
            if (_ai != null)
            {
                try
                {
                    int h = Math.Clamp((int)(2400.0 * img.Height / Math.Max(1, img.Width)), 120, 320);
                    var small = await Task.Run(() => TextureCodec.EncodePng(MapImage.FitHeight(img, h, 1, 2400)));
                    var (sys, prompt) = MapAnalyzer.VisionPrompt(file);
                    var a = MapAnalyzer.Parse(await _ai.SeeAsync(sys, prompt, small), scene, stops);
                    if (a != null) { ByAi++; return a; }
                }
                catch (AiException ex) { AiError = ex.Message; _ai = null; }
            }
            ByName++;
            return MapAnalyzer.FromScene(scene, stops);
        }

        public string Explain() => (ByAi > 0 ? $"🧠 {ByAi} décor(s) regardé(s) par l'IA. " : "") +
                                   (ByName > 0 ? $"🏷️ {ByName} analysé(s) d'après le nom du lieu (sans IA qui regarde les images, rien n'est ajouté au hasard). " : "") +
                                   (AiError != null ? $"\n😕 L'IA n'a pas pu regarder les images : {AiError}" : "");
    }

    private static string AnalyzerIntro(DecorAnalyzer an) => an.UsesAi
        ? "🧠 L'IA de conception regarde chaque image et choisit ce qui va avec le décor."
        : "🏷️ Aucune IA réglée ne regarde les images : l'analyse se fait d'après le nom du lieu (« egouts » ➜ torches, « prison » ➜ grille…). " +
          "Pour une vraie analyse de l'image : Réglages ➜ Intelligence artificielle (Claude, OpenAI, Gemini ou IA locale qui voit les images).";

    /// <summary>Analyse les niveaux cochés et leur ajoute ambiance, flammes et événements si le décor s'y prête.</summary>
    private async Task AnalyzeCheckedAsync()
    {
        var studio = Services.Studio!;
        if (!MayLeaveEdit()) return;
        var levels = studio.State.Levels.Where(l => _selected.Contains(l.Id) && l.Map != null).ToList();
        if (levels.Count == 0) return;
        var an = new DecorAnalyzer();
        if (!MainWindow.Confirm($"🔍 Analyser {levels.Count} niveau(x) ?\n\n{AnalyzerIntro(an)}\n\nAmbiance, flammes (avec supports dessinés par le logiciel) et événements sont " +
                                "ajoutés seulement si le décor s'y prête ; ces choix remplacent ceux déjà faits pour ces niveaux. Les ennemis ne changent pas.")) return;
        var lib = studio.LevelLibrary;
        var lines = new List<string>();
        var rnd = new Random();
        await MainWindow.Instance.RunBusy($"🔍 Analyse de {levels.Count} niveau(x)…", async prog =>
        {
            for (int k = 0; k < levels.Count; k++)
            {
                var lv = levels[k];
                MainWindow.Instance.SetBusyText($"🔍 Niveau {k + 1} sur {levels.Count} : {lv.Name}…");
                prog.Report(k / (double)levels.Count);
                try
                {
                    string file = System.IO.Path.Combine(lib.FolderOf(lv), LevelLibrary.ImageFile);
                    string scene = string.IsNullOrWhiteSpace(lv.Map!.Prompt) || lv.Map.Prompt == lv.Name ? MapAnalyzer.SceneFromFileName(lv.Name) : lv.Map.Prompt;
                    MapAnalysis a;
                    if (lv.Map.Source == NewMapSpec.SourceImage && System.IO.File.Exists(file))
                        a = await an.AnalyzeAsync(await Task.Run(() => ReadImage(file)), file, scene, lv.Map.Stops.Count);
                    else { an.ByName++; a = MapAnalyzer.FromScene(scene, lv.Map.Stops.Count); }
                    MapAnalyzer.Apply(lv.Map, a, rnd);
                    await Task.Run(() => lib.Save(lv, null));
                    lines.Add($"• {lv.Name} : {a.Summary()}" + (a.Why.Length > 0 ? $" — {a.Why}" : ""));
                }
                catch (Exception ex) { lines.Add($"• {lv.Name} : 😕 {ex.Message}"); }
            }
        }, "🔍");
        studio.SaveState();
        if (_edit != null && levels.FirstOrDefault(l => l.Id == _edit.Id) is { } open) StartEdit(open.Clone(), false);
        FillList();
        var mine = SyncMyStory(studio);
        if (studio.State.Settings.Story?.Name == MyStoryName && mine.Chapters.Count > 0 && levels.Any(l => studio.State.MyStoryIds?.Contains(l.Id) == true))
        { studio.SaveState(); await StoriesPage.UseStoryAsync(mine); FillSlots(); }
        MainWindow.ShowInfo($"🔍 Analyse terminée.\n{an.Explain()}\n\n" + string.Join("\n", lines.Take(15)) + (lines.Count > 15 ? $"\n… et {lines.Count - 15} autre(s)." : "") +
                            "\n\nTout reste modifiable dans l'éditeur du niveau (partie « Animations »).");
    }
}
