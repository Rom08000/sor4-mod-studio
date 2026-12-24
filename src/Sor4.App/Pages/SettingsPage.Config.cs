using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core;

namespace Sor4.App.Pages;

public sealed partial class SettingsPage
{
    /// <summary>Export et restauration de toute la configuration du logiciel dans un seul fichier.</summary>
    private UIElement BuildConfigCard(ModStudio studio)
    {
        var withImages = new CheckBox
        {
            Content = "🖼️ Inclure les images des niveaux (fichier plus gros : quelques Mo par niveau)",
            IsChecked = true, Margin = new Thickness(0, 4, 0, 4),
        };
        AutomationProperties.SetName(withImages, "Inclure les images des niveaux");

        var export = Ui.Button("📤 Exporter la configuration…", async (_, _) =>
        {
            var dlg = new Microsoft.Win32.SaveFileDialog
            {
                Title = "Enregistrer la configuration",
                FileName = $"SOR4 Mod Studio {DateTime.Now:yyyy-MM-dd}{ConfigBackup.Extension}",
                Filter = $"Configuration SOR4 Mod Studio (*{ConfigBackup.Extension})|*{ConfigBackup.Extension}",
            };
            if (dlg.ShowDialog() != true) return;
            string file = dlg.FileName;
            if (!file.EndsWith(ConfigBackup.Extension, StringComparison.OrdinalIgnoreCase)) file = Path.ChangeExtension(file, null) + ConfigBackup.Extension;
            bool images = withImages.IsChecked == true;
            int n = 0;
            bool ok = await MainWindow.Instance.RunBusy("📤 Export de la configuration…",
                _ => Task.Run(() => n = ConfigBackup.Export(studio.State, studio.LevelLibrary, file, images, Services.Version)), "📤");
            if (!ok) return;
            MainWindow.ShowInfo($"📤 Configuration exportée ✅\n\n{file}\n\n" +
                                $"{studio.State.Levels.Count} niveau(x)" + (images ? $" dont {n} avec image" : " (sans les images)") +
                                $", {studio.State.Stories.Count} histoire(s), {studio.State.Survivals.Count} survie(s), réglages du jeu, des joueurs et de l'IA.\n\n" +
                                "🔑 Les clés de l'IA ne sont pas dans le fichier : sur un autre PC, saisissez-les à nouveau.");
        });

        var restore = Ui.Button("📥 Restaurer une configuration…", async (_, _) =>
        {
            var dlg = new Microsoft.Win32.OpenFileDialog
            {
                Title = "Choisir une configuration à restaurer",
                Filter = $"Configuration SOR4 Mod Studio (*{ConfigBackup.Extension})|*{ConfigBackup.Extension}|Archives zip (*.zip)|*.zip",
            };
            if (dlg.ShowDialog() != true) return;
            ConfigExport c;
            try { c = ConfigBackup.Read(dlg.FileName); }
            catch (Exception ex) when (ex is InvalidDataException or IOException or System.Text.Json.JsonException or UnauthorizedAccessException)
            {
                MainWindow.ShowWarning("Configuration illisible 😕\n\n" + ex.Message);
                return;
            }
            if (!MainWindow.Confirm($"Restaurer la configuration du {c.Date:dd/MM/yyyy à HH:mm} (version {c.AppVersion}) ?\n\n" +
                                    "• Réglages du jeu, des joueurs, de la Survie et de l'IA : remplacés.\n" +
                                    $"• {c.Levels.Count} niveau(x), {c.Stories.Count} histoire(s), {c.Survivals.Count} survie(s) : ajoutés ; ceux qui existent déjà sont mis à jour, les vôtres sont gardés.\n\n" +
                                    "Votre configuration actuelle est d'abord copiée, pour pouvoir revenir en arrière.")) return;
            ConfigRestoreReport? rep = null;
            string safetyDir = Path.Combine(studio.Paths.Root, "configurations");
            bool ok = await MainWindow.Instance.RunBusy("📥 Restauration de la configuration…", _ => Task.Run(() =>
            {
                rep = ConfigBackup.Restore(studio.State, studio.LevelLibrary, dlg.FileName, safetyDir, Services.Version);
                studio.SaveState();
            }), "📥");
            if (!ok || rep == null) return;
            Refresh();
            MainWindow.ShowInfo("📥 Configuration restaurée ✅\n\n" +
                                $"{rep.Levels} niveau(x) (dont {rep.Images} avec image), {rep.Stories} histoire(s), {rep.Survivals} survie(s).\n\n" +
                                "Pour les mettre dans le jeu : onglet 🎮 Jeu ➜ « 💾 Appliquer », puis choisissez l'histoire à jouer dans la page Histoires.\n" +
                                "🔑 Les clés de l'IA ne sont pas restaurées : vérifiez-les dans l'onglet 🤖 Intelligence artificielle.\n\n" +
                                $"Copie de votre configuration d'avant : {rep.SafetyCopy}");
        });
        AutomationProperties.SetName(export, "Exporter la configuration");
        AutomationProperties.SetName(restore, "Restaurer une configuration");

        return Ui.Card(Ui.Stack(
            Ui.Sub("🧳 Exporter ou restaurer la configuration"),
            Ui.Muted("Un seul fichier avec vos réglages du jeu, vos joueurs, vos histoires, vos survies, vos niveaux et les réglages de l'IA : " +
                     "pour le garder de côté ou tout reprendre sur un autre PC. Les clés de l'IA, les mods installés et le dossier du jeu restent propres à chaque PC."),
            withImages,
            Ui.Row(export, restore)), Ui.Res("J2"));
    }
}
