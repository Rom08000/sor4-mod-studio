using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Story;

namespace Sor4.App.Pages;

/// <summary>
/// 🧙 Assistant de création : quelques questions simples, puis la bonne page s'ouvre, déjà remplie.
/// Rien n'est créé ni écrit dans le jeu sans un clic sur « Créer » ou « Enregistrer » dans cette page.
/// </summary>
public sealed class AssistantPage : UserControl, IRefreshable, IShotStep
{
    public Task ShotAsync(string action) { _kind = action; Build(); return Task.CompletedTask; }

    private readonly StackPanel _root = new();
    private string _kind = "";

    public AssistantPage()
    {
        Content = Ui.Scroll(_root);
        Build();
    }

    public void Refresh() => Build();

    private void Build()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title("Assistant de création 🧙"));
        if (Services.Studio == null) { _root.Children.Add(Ui.Empty("🔍", "Choisissez d'abord le dossier du jeu (🚀 Configuration initiale, étape 1).")); return; }
        _root.Children.Add(Ui.Muted("Répondez à quelques questions : la page de création s'ouvre ensuite, déjà remplie. Vous pourrez encore tout modifier avant d'enregistrer."));

        _root.Children.Add(Ui.Sub("① Que voulez-vous créer ?"));
        var choices = new WrapPanel { Margin = new Thickness(0, 0, 0, 6) };
        choices.Children.Add(Choice("niveau", "🛠️", "Un niveau", "Une carte neuve, ses étapes et ses ennemis."));
        choices.Children.Add(Choice("histoire", "📖", "Une histoire", "Plusieurs niveaux qui s'enchaînent, avec des boss."));
        choices.Children.Add(Choice("survie", "🏟️", "Une survie", "Des vagues d'ennemis sans fin, de plus en plus dures."));
        _root.Children.Add(choices);

        switch (_kind)
        {
            case "niveau": _root.Children.Add(LevelForm()); break;
            case "histoire": _root.Children.Add(StoryForm()); break;
            case "survie": _root.Children.Add(SurvivalForm()); break;
        }
    }

    private UIElement Choice(string kind, string emoji, string title, string text)
    {
        var b = new RadioButton
        {
            Style = Ui.Style("Ligne"), GroupName = "kind", Width = 200, Margin = new Thickness(0), IsChecked = _kind == kind,
            Content = Ui.Stack(Ui.Text(emoji, 26), Ui.Text(title, 14, FontWeights.Bold), Ui.Text(text, 12, FontWeights.Normal, Ui.Res("Texte2"))),
        };
        AutomationProperties.SetName(b, "Créer " + title);
        b.Checked += (_, _) => { if (_kind != kind) { _kind = kind; Build(); } };
        var card = Ui.Card(b, _kind == kind ? Ui.Res("Orange") : null);
        card.Margin = new Thickness(0, 0, 10, 10); card.Padding = new Thickness(6);
        return card;
    }

    private static string AiState(bool images)
    {
        var c = AiKeyStore.Client();
        return images
            ? (c.CanDraw ? "✅ L'IA des images est prête." : "➖ Pas d'IA des images : le logiciel dessinera la carte (réglable dans 🚀 Configuration initiale, étape 4).")
            : (c.CanDesign ? "✅ L'IA qui imagine les niveaux est prête." : "➖ Pas d'IA de texte : le logiciel imaginera les niveaux seul (gratuit avec Groq ou Gemini : 🚀 Configuration initiale, étape 3).");
    }

    private static ComboBox Combo(string label, int selected, params string[] items)
    {
        var c = new ComboBox { Width = 360 };
        foreach (var i in items) c.Items.Add(i);
        c.SelectedIndex = selected;
        AutomationProperties.SetName(c, label);
        return c;
    }

    private static (Slider, TextBlock) Count(string label, int min, int max, int value, Func<int, string> text)
    {
        var t = Ui.Text("", 13, FontWeights.Bold, Ui.Res("Violet"));
        var s = new Slider { Minimum = min, Maximum = max, Value = value, TickFrequency = 1, IsSnapToTickEnabled = true, Width = 360 };
        AutomationProperties.SetName(s, label);
        void Upd() => t.Text = text((int)s.Value);
        s.ValueChanged += (_, _) => Upd(); Upd();
        return (s, t);
    }

    private UIElement LevelForm()
    {
        var name = new TextBox { Width = 360, Text = "Mon niveau" };
        AutomationProperties.SetName(name, "Nom du niveau");
        var (stops, stopsText) = Count("Nombre d'étapes", 2, 10, 5, n => $"🚩 {n} étapes (à chaque étape, la caméra s'arrête et une vague arrive)");
        var scenes = Combo("Décor", 0, StoryGenerator.Scenes.Select(s => "🏙️ " + s.Name).Append("✏️ Ma propre description").ToArray());
        var own = new TextBox { Width = 360, Height = 60, TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, Visibility = Visibility.Collapsed };
        AutomationProperties.SetName(own, "Description du décor");
        scenes.SelectionChanged += (_, _) => own.Visibility = scenes.SelectedIndex == StoryGenerator.Scenes.Length ? Visibility.Visible : Visibility.Collapsed;
        bool canDraw = AiKeyStore.Client().CanDraw;
        var useAi = new CheckBox { Content = "✨ Faire dessiner la carte par l'IA d'après ce décor", IsChecked = canDraw, IsEnabled = canDraw };
        return Ui.Card(Ui.Stack(
            Ui.Sub("② Votre niveau"),
            Ui.Text("📝 Nom", 12.5, FontWeights.SemiBold), name,
            stopsText, stops,
            Ui.Text("🖼️ Décor", 12.5, FontWeights.SemiBold), scenes, own,
            useAi, Ui.Muted(AiState(true)),
            Ui.Muted("La page 🛠️ Niveaux s'ouvre avec ce niveau. Réglez-y les ennemis de chaque étape, puis « ✨ Créer l'image » si l'IA dessine, et « 💾 Enregistrer »."),
            Ui.Row(Ui.Button("➡️ Continuer dans 🛠️ Niveaux", (_, _) =>
            {
                string scene = scenes.SelectedIndex < StoryGenerator.Scenes.Length ? StoryGenerator.Scenes[scenes.SelectedIndex].Scene : own.Text.Trim();
                Assistant.Open(new Assistant.LevelWish(name.Text.Trim(), (int)stops.Value, scene, useAi.IsChecked == true));
            }, big: true))), Ui.Res("Orange"));
    }

    private UIElement StoryForm()
    {
        var name = new TextBox { Width = 360, Text = "Ma nouvelle histoire" };
        AutomationProperties.SetName(name, "Nom de l'histoire");
        var (levels, levelsText) = Count("Nombre de niveaux", 2, 12, 6, n => $"🗺️ {n} niveaux (1 niveau = 1 chapitre, avec son boss)");
        var diff = Combo("Difficulté", 1, "🙂 Facile", "😠 Normal", "🔥 Difficile", "💀 Mania");
        var vol = Combo("Longueur des niveaux", 1, "⚡ Courts (4 à 6 étapes)", "⚔️ Normaux (5 à 7 étapes)", "🏋️ Longs (6 à 8 étapes)");
        var retro = new CheckBox { Content = "🕹️ Ajouter des ennemis rétro (SOR1 à 3) dans la 2e moitié" };
        var c = AiKeyStore.Client();
        var useAi = new CheckBox { Content = "🧠 Laisser l'IA imaginer les niveaux", IsChecked = c.CanDesign, IsEnabled = c.CanDesign };
        var useImg = new CheckBox { Content = "✨ Faire dessiner les cartes par l'IA", IsChecked = c.CanDraw, IsEnabled = c.CanDraw };
        return Ui.Card(Ui.Stack(
            Ui.Sub("② Votre histoire"),
            Ui.Text("📝 Nom", 12.5, FontWeights.SemiBold), name,
            levelsText, levels,
            Ui.Text("💪 Difficulté", 12.5, FontWeights.SemiBold), diff,
            Ui.Text("⏱️ Longueur", 12.5, FontWeights.SemiBold), vol,
            retro, useAi, Ui.Muted(AiState(false)), useImg, Ui.Muted(AiState(true)),
            Ui.Muted("La page 📖 Histoires s'ouvre sur « ✨ Créer automatiquement », déjà remplie. Vous pouvez y relire la demande envoyée à l'IA, puis cliquer sur « 🪄 Générer l'histoire »."),
            Ui.Row(Ui.Button("➡️ Continuer dans 📖 Histoires", (_, _) =>
                Assistant.Open(new Assistant.StoryWish(name.Text.Trim(), (int)levels.Value, diff.SelectedIndex, vol.SelectedIndex,
                    retro.IsChecked == true, useAi.IsChecked == true, useImg.IsChecked == true)), big: true))), Ui.Res("Orange"));
    }

    private UIElement SurvivalForm()
    {
        var name = new TextBox { Width = 360, Text = "" };
        AutomationProperties.SetName(name, "Nom de la survie");
        (string Kind, string Label)[] kinds =
        {
            ("detente", "🙂 Détente : on souffle, peu d'ennemis à la fois"),
            ("marathon", "🏃 Marathon : longue montée en puissance"),
            ("boss", "👑 Boss : beaucoup de boss"),
            ("brutale", "💀 Brutale : très dur dès le début"),
            ("", "➕ Comme l'origine, à retoucher moi-même"),
        };
        var kind = Combo("Style de survie", 0, kinds.Select(k => k.Label).ToArray());
        return Ui.Card(Ui.Stack(
            Ui.Sub("② Votre survie"),
            Ui.Text("🎯 Style", 12.5, FontWeights.SemiBold), kind,
            Ui.Text("📝 Nom (facultatif)", 12.5, FontWeights.SemiBold), name,
            Ui.Muted("La page 🏟️ Survie s'ouvre avec ce modèle : réglez la difficulté, les vies et les étoiles, puis « 💾 Enregistrer »."),
            Ui.Row(Ui.Button("➡️ Continuer dans 🏟️ Survie", (_, _) =>
                Assistant.Open(new Assistant.SurvivalWish(name.Text.Trim(), kinds[kind.SelectedIndex].Kind)), big: true))), Ui.Res("Orange"));
    }
}
