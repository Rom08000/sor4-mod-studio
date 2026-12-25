using System.IO;
using System.Windows;
using System.Windows.Controls;
using Microsoft.Win32;
using Sor4.Core;
using Sor4.Core.Game;
using Sor4.Core.Players;

namespace Sor4.App.Pages;

public sealed class HomePage : UserControl, IRefreshable
{
    private readonly StackPanel _root = new();

    public HomePage()
    {
        Content = Ui.Scroll(_root);
    }

    public void Refresh()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title("Prêt à cogner ? 👊"));
        var game = Services.Game;
        var studio = Services.Studio;
        if (game == null || studio == null)
        {
            _root.Children.Add(Ui.Card(Ui.Stack(
                Ui.Empty("🔍", "Streets of Rage 4 n'a pas été trouvé automatiquement dans Steam."),
                Ui.Row(Ui.Button("📁 Choisir le dossier du jeu", (_, _) => ChooseFolder())))));
            return;
        }

        GameState state;
        try { state = studio.DetectState(); }
        catch (Exception ex) { state = GameState.Unknown; Services.Log("État illisible : " + ex.Message); }

        var (emoji, label, brush) = state switch
        {
            GameState.Original => ("✨", "Jeu d'origine", "J3"),
            GameState.ModifiedByStudio => ("🛠️", "Modifié par SOR4 Mod Studio", "Orange"),
            GameState.ModifiedByOtherTool => ("⚠️", "Modifié par un autre outil", "Rouge"),
            _ => ("❔", "Version du jeu inconnue : impossible de dire s'il est d'origine", "Texte2"),
        };
        bool knownBuild = KnownBuilds.VanillaBigfile(game.BuildId) != null;
        var info = Ui.Stack(
            Ui.Text("🎮 Streets of Rage 4 détecté", 20, FontWeights.Bold),
            Ui.Muted("Dossier : " + game.RootPath),
            Ui.Muted("Version Steam (build) : " + (game.BuildId ?? "inconnue") + (knownBuild ? "  ✅ version reconnue" : "")),
            Ui.Text($"{emoji}  {label}", 18, FontWeights.SemiBold, Ui.Res(brush)));
        info.Children[^1].SetValue(MarginProperty, new Thickness(0, 10, 0, 0));

        var active = studio.State.ActiveMods.Select(a => studio.Mods.Get(a.Id)?.Name ?? a.Id).ToList();
        info.Children.Add(Ui.Muted(active.Count == 0 ? "Aucun mod actif." : "Mods actifs : " + string.Join(", ", active)));
        var withoutStory = studio.State.Settings.Clone(); withoutStory.Story = null;
        if (!withoutStory.IsNeutral) info.Children.Add(Ui.Muted("Réglages maison appliqués (armes / vie)."));
        if (studio.State.Settings.Story is { } st) info.Children.Add(Ui.Muted($"📗 Histoire « {st.Name} » en place ({st.Chapters.Count} chapitres)."));
        info.Children.Add(Ui.Muted(RageBotsConfig.IsInstalled(game)
            ? "🤖 Mod « Rage Bots » détecté : les bots se règlent dans la page Joueurs."
            : "🤖 Mod « Rage Bots » absent (facultatif, pour jouer avec des bots)."));
        _root.Children.Add(Ui.Card(info, Ui.Res("Orange")));

        // Histoire perso (entrée « HISTOIRE PERSO » du menu du jeu), choisie avant de lancer le jeu.
        var story = StoriesPage.StoryPicker("HistoireAccueil", 320);
        bool ready = true;
        story.SelectionChanged += async (_, _) =>
        {
            if (!ready) return;
            var chosen = StoriesPage.Selected(story);
            if (chosen?.Name == studio.State.Settings.Story?.Name) return;
            ready = false;
            if (chosen == null) { ready = true; return; }
            if (await StoriesPage.UseStoryAsync(chosen)) Refresh();
            else story.SelectedItem = story.Items.Cast<ComboBoxItem>().FirstOrDefault(i => i.Tag is string t && t == studio.State.Settings.Story?.Name);
            ready = true;
        };
        var storyLabel = Ui.Text("📖 Histoire perso :  ", 15, FontWeights.SemiBold);
        storyLabel.VerticalAlignment = VerticalAlignment.Center;
        var storyRow = Ui.Row(storyLabel, story,
            Ui.Button("✏️ Créer ou modifier une histoire", (_, _) => MainWindow.Instance.Navigate("histoires")));
        storyRow.Margin = new Thickness(0, 4, 0, 8);
        _root.Children.Add(storyRow);

        _root.Children.Add(Ui.Row(
            Ui.Button("▶  JOUER", (_, _) => Play(), big: true),
            Ui.Button("↩️  Revenir au jeu d'origine", async (_, _) => await RestoreAsync()),
            Ui.Button("📁  Changer de dossier", (_, _) => ChooseFolder())));

        var vanillaHost = new StackPanel { Margin = new Thickness(0, 16, 0, 0) };
        _root.Children.Add(vanillaHost);
        _ = LoadVanillaCandidatesAsync(vanillaHost, studio);
    }

    private async Task LoadVanillaCandidatesAsync(StackPanel host, ModStudio studio)
    {
        try
        {
            var manifest = studio.Backups.LoadManifest(studio.Game);
            if (manifest.Vanilla != null)
            {
                host.Children.Add(Ui.Card(Ui.Stack(
                    Ui.Text("🛡️ Copie du jeu d'origine en lieu sûr", 14, FontWeights.SemiBold),
                    Ui.Muted(manifest.Vanilla.Verified
                        ? "Vérifiée : identique au jeu d'origine de cette version."
                        : "Non vérifiée (version du jeu inconnue), mais lisible."))));
                return;
            }
            var cands = await Task.Run(() => studio.Backups.FindVanillaCandidates(studio.Game));
            foreach (var c in cands.Where(c => c.Readable))
            {
                var panel = Ui.Stack(
                    Ui.Text("💡 Une copie du jeu d'origine a été trouvée", 14, FontWeights.SemiBold),
                    Ui.Muted($"Fichier laissé par un autre outil : {Path.GetFileName(c.Path)} ({Ui.Size(c.Size)}). " +
                             (c.Verified ? "✅ Vérifié : c'est bien le jeu d'origine de votre version." : "Non vérifié (version inconnue).") +
                             " Il ne sera jamais modifié : on en garde seulement une copie comme référence."));
                panel.Children.Add(Ui.Row(Ui.Button("🛡️ Utiliser comme « jeu d'origine »", async (_, _) =>
                {
                    if (await MainWindow.Instance.RunBusy("Copie de la référence…", _ => Task.Run(() => studio.Backups.ImportVanillaReference(studio.Game, c))))
                        Refresh();
                })));
                host.Children.Add(Ui.Card(panel, Ui.Res("Violet")));
            }
        }
        catch (Exception ex)
        {
            Services.Log("Recherche de copie d'origine : " + ex.Message);
        }
    }

    public static void Play()
    {
        try
        {
            bool custom = Services.Studio?.State.Settings.Story != null;
            string how = GameLauncher.Play(Services.Game, custom, (ok, msg) =>
            {
                Services.Log("Menu perso : " + msg);
                Application.Current?.Dispatcher.BeginInvoke(() => {
                    if (ok) MainWindow.Instance?.SetStatus("🎮 " + msg + " Dans le jeu : « HISTOIRE PERSO » ou « NIVEAUX PERSO ».");
                    else
                    {
                        MainWindow.Instance?.SetStatus("⚠️ " + msg);
                        if (msg == Sor4.Core.Game.MenuPatch.UnsupportedVersion) MainWindow.ShowWarning(msg);
                    }
                });
            });
            MainWindow.Instance.SetStatus(how == "Steam" ? "Lancement via Steam… Bonne baston ! 🥊"
                : custom ? "Lancement de SOR4.exe avec le menu perso… ⏳" : "Lancement de SOR4.exe… Bonne baston ! 🥊");
        }
        catch (Exception ex)
        {
            MainWindow.ShowWarning(ex.Message);
        }
    }

    private void ChooseFolder()
    {
        var dlg = new OpenFolderDialog { Title = "Choisissez le dossier « Streets of Rage 4 » (celui qui contient data et x64)" };
        if (dlg.ShowDialog() != true) return;
        var g = Services.Locator.FromFolder(dlg.FolderName);
        if (g == null)
        {
            MainWindow.ShowWarning("Ce dossier ne contient pas data\\bigfile. Choisissez le dossier principal du jeu.");
            return;
        }
        Services.SetGame(g, remember: true);
    }

    private async Task RestoreAsync()
    {
        var studio = Services.Studio!;
        var m = studio.Backups.LoadManifest(studio.Game);
        bool hasVanilla = studio.Backups.GetVanillaBigfilePath(studio.Game) != null;
        if (m.Files.Count == 0 && !hasVanilla)
        {
            MainWindow.ShowInfo("Rien à restaurer : SOR4 Mod Studio n'a encore rien modifié dans votre jeu. 👍");
            return;
        }
        string text = "Revenir au jeu d'origine ?\n\n" +
                      "• Les mods activés ici et les réglages maison sont retirés.\n" +
                      (hasVanilla
                          ? "• data\\bigfile est remplacé par la copie du jeu d'origine (cela retire aussi les changements faits par d'autres outils sur ce fichier).\n"
                          : "• data\\bigfile revient à son état d'avant SOR4 Mod Studio.\n") +
                      "• Les fichiers que SOR4 Mod Studio ne gère pas ne sont pas touchés.\n" +
                      (m.TextureOrigins.Count > 0 ? "• Les textures ajoutées sont retirées (data\\textures* reprend sa taille d'origine, contrôle SHA-256 : peut prendre une minute).\n" : "") +
                      "\nVos mods restent dans la bibliothèque.";
        if (!MainWindow.Confirm(text)) return;
        RestoreReport? report = null;
        await MainWindow.Instance.RunBusy("Retour au jeu d'origine…", p => Task.Run(() =>
        {
            if (m.Files.Count == 0 && hasVanilla) studio.Backups.EnsureBackup(studio.Game, ModStudio.BigfileRel);
            report = studio.RestoreOriginal(p);
        }), "↩️");
        if (report is { Warnings.Count: > 0 })
            MainWindow.ShowWarning("Retour au jeu d'origine incomplet :\n\n" + string.Join("\n", report.Warnings));
        MainWindow.Instance.SetStatus("Jeu remis comme à l'origine.");
        Refresh();
    }
}
