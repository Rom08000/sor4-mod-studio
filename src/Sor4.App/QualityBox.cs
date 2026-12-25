using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Ai;

namespace Sor4.App;

/// <summary>
/// Case « ✨ Qualité haute » placée à côté de chaque bouton qui fait peindre une carte, avec le temps estimé pour ce qui est
/// choisi (nombre de cartes, longueur, modèle). Cochée, l'image est repassée à 1 400 px de haut par petits morceaux pour
/// ajouter de vrais détails (au lieu d'un simple agrandissement) : plus proche des décors du jeu, mais bien plus long.
/// </summary>
public static class QualityBox
{
    /// <summary>
    /// <paramref name="maps"/> : largeur de chaque carte à peindre, recalculée à chaque appel de la fonction renvoyée
    /// (à appeler quand le nombre de niveaux ou leur longueur change).
    /// </summary>
    public static (UIElement View, Action Refresh) Build(Func<IReadOnlyList<int>> maps, bool arena)
    {
        var ai = Services.Studio!.State.Ai;
        var box = new CheckBox
        {
            Content = "✨ Qualité haute (plus proche des décors du jeu, bien plus long)",
            IsChecked = ai.HdFinish == AiSettings.HdAll || (arena && ai.HdFinish == AiSettings.HdArenas),
            Margin = new Thickness(0, 4, 0, 0),
            ToolTip = "L'image est repassée à 1 400 px de haut (la taille des cartes du jeu) par petits morceaux : de vrais détails fins au lieu d'un simple agrandissement.\n" +
                      "Avec 🌟 FLUX.3 klein, ce passage est fait par le ✨ 9B (ou le ⚡ 4B), chargé automatiquement. Même réglage dans Réglages ➜ 🤖 ➜ Finition haute définition.",
        };
        AutomationProperties.SetName(box, "Qualité haute");
        var time = Ui.Muted("");
        time.Margin = new Thickness(26, 0, 0, 4);
        void Refresh()
        {
            var chosen = ai.ImageProvider == AiSettings.Local ? ImageModelPreset.Find(ai.LocalImageModel) : null;
            var widths = maps();
            if (chosen == null || widths.Count == 0)
            {
                time.Text = ai.ImageProvider == AiSettings.Local ? "⏱️ Temps estimé : inconnu pour ce modèle d'images." : "⏱️ La qualité haute ne concerne que l'IA locale (Unsloth Studio).";
                return;
            }
            double Sum(bool high) => widths.Sum(w => MapTime.Seconds(chosen, w, arena, high, arena ? 0 : ai.ImagesPerMap) ?? 0);
            string what = widths.Count == 1 ? (arena ? "une arène" : "la carte") : $"les {widths.Count} {(arena ? "arènes (une par lieu)" : "cartes")}";
            time.Text = $"⏱️ Temps estimé pour {what} avec {chosen.Short} : {MapTime.Text(Sum(box.IsChecked == true))}" +
                        (box.IsChecked == true ? $" (sans la qualité haute : {MapTime.Text(Sum(false))})" : $" (avec la qualité haute : {MapTime.Text(Sum(true))})") +
                        ". Mesuré sur une RTX 3060 12 Go : un ordre de grandeur.";
        }
        box.Checked += (_, _) => { Set(AiSettings.HdAll); Refresh(); };
        box.Unchecked += (_, _) => { Set(AiSettings.HdNever); Refresh(); };
        void Set(string mode) { if (ai.HdFinish == mode) return; ai.HdFinish = mode; Services.Studio!.SaveState(); }
        Refresh();
        return (Ui.Stack(box, time), Refresh);
    }
}
