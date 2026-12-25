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

// Page « Niveaux » : enregistrement, jeu, suppression.
public sealed partial class LevelsPage
{
    // ---------- Enregistrement ----------

    private async Task SaveAsync(bool play)
    {
        var studio = Services.Studio!;
        var lv = _edit!;
        var spec = lv.Map!;
        if (string.IsNullOrWhiteSpace(lv.Name)) { MainWindow.ShowWarning("Donnez un nom au niveau."); return; }
        if (studio.State.Levels.Any(l => l.Name == lv.Name && l.Id != lv.Id)) { MainWindow.ShowWarning($"Un niveau s'appelle déjà « {lv.Name} »."); return; }
        if (spec.Source is NewMapSpec.SourceImage or NewMapSpec.SourceAi && _pickedImage == null) { MainWindow.ShowWarning(spec.Source == NewMapSpec.SourceAi ? "Cliquez sur « ✨ Créer l'image » pour que l'IA crée la carte, ou prenez la carte dessinée par le logiciel." : "Choisissez l'image de la carte, ou prenez la carte dessinée par le logiciel."); return; }
        NewMapBuilder.Spread(spec);
        var known = _kinds.Select(k => k.Path).Concat(LevelBuilder.Bosses.Select(b => b.Path)).ToHashSet();
        try { NewMapBuilder.Validate(spec, known.Contains); }
        catch (InvalidDataException ex) { MainWindow.ShowWarning(ex.Message); return; }

        // L'image de la carte, rangée avec les données du logiciel (elle est ajoutée aux textures du jeu à l'application).
        var image = CurrentImage(spec);
        var lib = studio.LevelLibrary;
        bool ok = await MainWindow.Instance.RunBusy("Préparation de l'image de la carte…", _ => Task.Run(() => lib.Save(lv, image)), "🖼️");
        if (!ok) return;

        int idx = studio.State.Levels.FindIndex(l => l.Id == lv.Id);
        if (idx >= 0) studio.State.Levels[idx] = lv.Clone();
        else studio.State.Levels.Add(lv.Clone());
        if (idx < 0)
        {
            var slots = MyStorySlots.Normalize(studio.State.MyStoryIds, studio.State.Levels.Where(l => l.Id != lv.Id).ToList());
            if (MyStorySlots.AddIfRoom(slots, lv.Id)) studio.State.MyStoryIds = slots;
        }
        SyncMyStory(studio);
        studio.SaveState();
        _edit = null;
        MainWindow.Instance.SetStatus($"Niveau « {lv.Name} » enregistré 💾");
        if (play) await PlayAsync(lv.Id);
        else
        {
            // Si l'histoire jouée contient ce niveau, on la remet à jour dans le jeu.
            var active = studio.State.Settings.Story;
            if (active != null && active.Chapters.Any(c => c.Any(p => lv.StagePaths().Contains(p))))
            {
                if (active.Name == TestStoryName) await StoriesPage.UseStoryAsync(TestStory(lv));
                // « Mes niveaux » (jusqu'à 12 cartes) est longue à réécrire : pas à chaque enregistrement.
                else if (active.Name == MyStoryName)
                    MainWindow.Instance.SetStatus($"Niveau « {lv.Name} » enregistré 💾 — pour le mettre dans le jeu : « 🎮 Mettre dans le jeu » (colonne Histoire perso).");
                else await StoriesPage.UseStoryAsync(studio.State.Stories.FirstOrDefault(s => s.Name == active.Name));
            }
            Refresh();
        }
    }

    /// <summary>
    /// L'histoire « Mes niveaux » : un chapitre par niveau placé dans la colonne « 🎮 Histoire perso » (12 au plus),
    /// complétée dans le jeu par les chapitres d'origine. Mise à jour à chaque changement.
    /// </summary>
    private static CustomStory SyncMyStory(Sor4.Core.ModStudio studio)
    {
        var slots = MyStorySlots.Normalize(studio.State.MyStoryIds, studio.State.Levels);
        studio.State.MyStoryIds = slots;
        var story = studio.State.Stories.FirstOrDefault(s => s.Name == MyStoryName);
        if (story == null) { story = new CustomStory { Name = MyStoryName }; studio.State.Stories.Add(story); }
        story.Chapters = MyStorySlots.Chapters(slots, studio.State.Levels);
        if (story.Chapters.Count == 0) studio.State.Stories.Remove(story);
        return story;
    }

    /// <summary>Met ce seul niveau dans le jeu, en chapitre 1 : quelques secondes, toujours au même endroit.</summary>
    private async Task PlayAsync(string id)
    {
        var studio = Services.Studio!;
        var lv = studio.State.Levels.FirstOrDefault(l => l.Id == id);
        if (lv == null) return;
        SyncMyStory(studio);
        studio.SaveState();
        const int chapter = 1;
        if (await StoriesPage.UseStoryAsync(TestStory(lv)))
        {
            MainWindow.Instance.SetStatus($"Prêt ✅ : dans le jeu, « HISTOIRE PERSO » (ou « NIVEAUX PERSO », chapitre {chapter}).");
            if (MainWindow.Confirm($"Niveau « {lv.Name} » prêt ✅\n\nDans le jeu : « HISTOIRE PERSO » (chapitre 1), ou « NIVEAUX PERSO » puis le chapitre 1.\n\nLancer le jeu maintenant ?"))
                HomePage.Play();
        }
        Refresh();
    }

    private async Task DeleteAsync()
    {
        var studio = Services.Studio!;
        var lv = _edit!;
        if (!MainWindow.Confirm($"Supprimer le niveau « {lv.Name} » ?")) return;
        var stored = studio.State.Levels.FirstOrDefault(l => l.Id == lv.Id) ?? lv;
        await DeleteLevelsAsync(new[] { stored });
    }

    /// <summary>Supprime des niveaux : retirés des histoires, dossiers mis à la corbeille, histoire du jeu remise à jour.</summary>
    private async Task DeleteLevelsAsync(IReadOnlyList<CustomLevel> levels)
    {
        var studio = Services.Studio!;
        var ids = levels.Select(l => l.Id).ToHashSet();
        var paths = levels.SelectMany(l => l.StagePaths()).ToHashSet();
        studio.State.Levels.RemoveAll(l => ids.Contains(l.Id));
        foreach (var st in studio.State.Stories) foreach (var ch in st.Chapters) ch.RemoveAll(paths.Contains);
        foreach (var st in studio.State.Stories) st.Chapters.RemoveAll(c => c.Count == 0);
        studio.State.Stories.RemoveAll(s => s.Chapters.Count == 0);
        SyncMyStory(studio);
        studio.SaveState();
        var failed = new List<string>();
        foreach (var lv in levels)
        {
            try { studio.LevelLibrary.MoveToTrash(lv); }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException) { failed.Add($"« {lv.Name} » : {ex.Message}"); }
        }
        if (failed.Count > 0)
            MainWindow.ShowWarning("Ces dossiers de niveau n'ont pas pu aller dans « _corbeille » (ouverts dans l'Explorateur ?) :\n\n" + string.Join("\n", failed));
        var active = studio.State.Settings.Story;
        if (active?.Name == TestStoryName && !active.Chapters.Any(c => c.Any(paths.Contains))) { /* autre niveau à l'essai : rien à changer */ }
        else if (active != null)
            await StoriesPage.UseStoryAsync(studio.State.Stories.FirstOrDefault(s => s.Name == active.Name));
        _selected.ExceptWith(ids);
        if (_edit != null && ids.Contains(_edit.Id)) _edit = null;
        Refresh();
    }
}
