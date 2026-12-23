using System.Net.Http;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Ai;
using Sor4.Core.Game;
using Sor4.Core.Players;

namespace Sor4.App.Pages;

/// <summary>
/// 🚀 Configuration initiale : les réglages à faire une fois, dans l'ordre, chacun avec son état (✅ / ⚠️)
/// et un petit tutoriel. Tout se fait ici ; les liens n'ouvrent que les sites où l'on crée un compte ou télécharge.
/// </summary>
public sealed class SetupPage : UserControl, IRefreshable
{
    private readonly StackPanel _root = new();

    public SetupPage()
    {
        Content = Ui.Scroll(_root);
        Build();
    }

    public void Refresh() => Build();

    private static UIElement Step(string num, string title, bool? ok, string state, params UIElement[] body)
    {
        string badge = ok switch { true => "✅", false => "⚠️", null => "➖" };
        var head = new Grid();
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = GridLength.Auto });
        head.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
        var n = new Border
        {
            Width = 30, Height = 30, CornerRadius = new CornerRadius(15), Margin = new Thickness(0, 0, 10, 0), VerticalAlignment = VerticalAlignment.Top,
            Background = ok == true ? Ui.Res("J3") : Ui.Res("Panneau2"),
            Child = new TextBlock { Text = num, FontWeight = FontWeights.Black, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center },
        };
        var right = Ui.Stack(Ui.Sub(title), Ui.Text($"{badge} {state}", 12.5, FontWeights.SemiBold, ok == true ? Ui.Res("J3") : ok == false ? Ui.Res("J4") : Ui.Res("Texte2")));
        foreach (var b in body) right.Children.Add(b);
        Grid.SetColumn(right, 1);
        head.Children.Add(n); head.Children.Add(right);
        return Ui.Card(head, ok == true ? Ui.Res("J3") : Ui.Res("Violet"));
    }

    private static UIElement Steps(params string[] lines)
    {
        var s = Ui.Stack();
        for (int i = 0; i < lines.Length; i++) s.Children.Add(Ui.Text($"{i + 1}. {lines[i]}", 12.5));
        s.Margin = new Thickness(0, 2, 0, 4);
        return s;
    }

    private static Button Link(string text, string url) => Ui.Button(text, (_, _) =>
    {
        try { GameLauncher.OpenUrl(url); } catch (Exception ex) { MainWindow.ShowWarning(ex.Message); }
    });

    private void Build()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title("Configuration initiale 🚀"));
        _root.Children.Add(Ui.Muted("À faire une seule fois, dans l'ordre. Les étapes 3 et 4 sont facultatives : sans IA, le logiciel crée tout seul les niveaux et dessine les cartes."));

        // 1) Le jeu
        var game = Services.Game;
        _root.Children.Add(Step("1", "🎮 Le jeu", game != null,
            game != null ? "Streets of Rage 4 trouvé : " + game.RootPath : "Jeu pas encore trouvé",
            game != null ? Ui.Muted("Rien à faire. Pour changer de dossier : Accueil ➜ « 📁 Changer de dossier ».")
                         : Ui.Stack(Ui.Muted("Indiquez le dossier « Streets of Rage 4 » (celui qui contient data et x64). Avec Steam : clic droit sur le jeu ➜ Gérer ➜ Parcourir les fichiers locaux."),
                                    Ui.Row(Ui.Button("📁 Choisir le dossier du jeu", (_, _) => MainWindow.Instance.Navigate("accueil"))))));
        var studio = Services.Studio;
        if (studio == null || game == null) { _root.Children.Add(Ui.Muted("Les étapes suivantes apparaîtront dès que le jeu sera trouvé.")); return; }

        // 2) Rage Bots
        bool bots = RageBotsConfig.IsInstalled(game);
        _root.Children.Add(Step("2", "🤖 Bots joueurs (mod « Rage Bots »)", bots ? true : null,
            bots ? "Rage Bots installé : les bots sont réglables dans 👥 Joueurs" : "Facultatif : pour jouer avec des bots",
            bots ? Ui.Muted("Rien à faire.") : Ui.Stack(
                Steps("Ouvrez 🧩 Mods, puis le catalogue GameBanana.", "Cherchez « Rage Bots » et cliquez sur « Installer ».", "Revenez dans 👥 Joueurs pour régler chaque bot."),
                Ui.Row(Ui.Button("🧩 Ouvrir les Mods", (_, _) => MainWindow.Instance.Navigate("mods"))))));

        // 3) IA de texte gratuite
        _root.Children.Add(TextAiStep(studio));

        // 4) IA locale des images (Unsloth)
        _root.Children.Add(ImageAiStep(studio));

        // 5) Dossier des niveaux
        _root.Children.Add(Step("5", "📁 Dossier des niveaux", true, studio.LevelsFolder,
            Ui.Muted("Chaque niveau y a son sous-dossier (images et réglages). Vous pouvez le déplacer, par exemple sur un autre disque."),
            Ui.Row(Ui.Button("📂 Ouvrir", (_, _) => { System.IO.Directory.CreateDirectory(studio.LevelsFolder); LevelsPage.OpenFolder(studio.LevelsFolder); }),
                   Ui.Button("🎛️ Changer dans Réglages", (_, _) => { Ui.SelectTab("reglages", 3); MainWindow.Instance.Navigate("reglages"); }))));

        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("🎉 C'est prêt !"),
            Ui.Muted("L'assistant vous guide pour créer un niveau, une histoire ou une survie en quelques questions."),
            Ui.Row(Ui.Button("🧙 Lancer l'assistant", (_, _) => MainWindow.Instance.Navigate("assistant"), big: true))), Ui.Res("Orange")));
    }

    private UIElement TextAiStep(Sor4.Core.ModStudio studio)
    {
        var ai = studio.State.Ai;
        var keys = AiKeyStore.Load();
        bool ready = AiKeyStore.Client().CanDesign;
        string who = ai.TextProvider switch
        {
            AiSettings.Groq => "Groq", AiSettings.Gemini => "Gemini", AiSettings.OpenAi => "OpenAI", AiSettings.Anthropic => "Claude", AiSettings.Local => "votre IA locale", _ => "",
        };
        var result = Ui.Stack();
        var choice = new ComboBox { Width = 380 };
        choice.Items.Add(new ComboBoxItem { Content = "🆓 Groq (gratuit, très rapide) — conseillé", Tag = AiSettings.Groq });
        choice.Items.Add(new ComboBoxItem { Content = "🆓 Gemini de Google (gratuit)", Tag = AiSettings.Gemini });
        choice.SelectedIndex = ai.TextProvider == AiSettings.Gemini ? 1 : 0;
        AutomationProperties.SetName(choice, "IA gratuite qui imagine les niveaux");
        var key = new PasswordBox { Width = 380 };
        AutomationProperties.SetName(key, "Clé de l'IA gratuite");
        var tuto = Ui.Stack();
        void Tuto()
        {
            tuto.Children.Clear();
            bool groq = (string)((ComboBoxItem)choice.SelectedItem).Tag == AiSettings.Groq;
            bool has = groq ? keys.Groq != null : keys.Gemini != null;
            tuto.Children.Add(groq
                ? Steps("Cliquez sur « 🌐 Créer ma clé Groq » : le site console.groq.com s'ouvre.",
                        "Connectez-vous (compte Google, GitHub ou e-mail ; gratuit, sans carte bancaire).",
                        "Dans « API Keys », cliquez sur « Create API Key », donnez-lui un nom (par exemple SOR4), puis copiez la clé (elle commence par gsk_).",
                        "Collez-la ci-dessous, puis « 💾 Enregistrer et tester ».")
                : Steps("Cliquez sur « 🌐 Créer ma clé Gemini » : le site aistudio.google.com s'ouvre.",
                        "Connectez-vous avec votre compte Google (gratuit).",
                        "Cliquez sur « Get API key », puis « Create API key », et copiez la clé (elle commence par AIza).",
                        "Collez-la ci-dessous, puis « 💾 Enregistrer et tester »."));
            tuto.Children.Add(Ui.Row(groq ? Link("🌐 Créer ma clé Groq", "https://console.groq.com/keys") : Link("🌐 Créer ma clé Gemini", "https://aistudio.google.com/apikey")));
            if (has) tuto.Children.Add(Ui.Muted("🔐 Une clé est déjà enregistrée. Laissez le champ vide pour la garder."));
        }
        choice.SelectionChanged += (_, _) => Tuto();
        Tuto();
        var save = Ui.Button("💾 Enregistrer et tester", async (s, _) =>
        {
            var btn = (Button)s;
            string provider = (string)((ComboBoxItem)choice.SelectedItem).Tag;
            string? k = key.Password.Trim().Length > 0 ? key.Password.Trim() : null;
            if (provider == AiSettings.Groq) AiKeyStore.Save(null, null, null, groq: k); else AiKeyStore.Save(null, null, null, gemini: k);
            key.Clear();
            studio.State.Ai.TextProvider = provider;
            studio.SaveState();
            result.Children.Clear();
            result.Children.Add(Ui.Muted("⏳ Essai en cours…"));
            btn.IsEnabled = false;
            try
            {
                await AiKeyStore.Client().TestTextAsync();
                result.Children.Clear();
                result.Children.Add(Ui.Text("✅ Ça marche : l'IA a répondu. Elle imaginera vos niveaux (Histoires ➜ « 🧠 Laisser l'IA imaginer »).", 12.5, FontWeights.SemiBold, Ui.Res("J3")));
            }
            catch (Exception ex) when (ex is AiException or HttpRequestException or TaskCanceledException or InvalidOperationException)
            {
                result.Children.Clear();
                result.Children.Add(Ui.Text("❌ " + ex.Message, 12.5, FontWeights.SemiBold, Ui.Res("Rouge")));
            }
            finally { btn.IsEnabled = true; }
        });
        return Step("3", "🧠 IA qui imagine les niveaux (gratuite)", ready ? true : null,
            ready ? $"Prête : {who}" : "Facultatif : sans elle, le logiciel imagine les niveaux tout seul",
            Ui.Muted("Elle invente les noms, les décors et les ennemis de chaque niveau. Un abonnement Claude Pro ou ChatGPT Plus ne donne pas de clé : prenez Groq ou Gemini, gratuits."),
            choice, tuto, Ui.Text("🔑 Clé", 12.5, FontWeights.SemiBold), key, Ui.Row(save), result);
    }

    private UIElement ImageAiStep(Sor4.Core.ModStudio studio)
    {
        var ai = studio.State.Ai;
        var keys = AiKeyStore.Load();
        bool chosen = ai.ImageProvider == AiSettings.Local && ai.LocalUrl.Length > 0;
        var url = new TextBox { Width = 380, Text = ai.LocalUrl.Length > 0 ? ai.LocalUrl : "http://localhost:8888" };
        AutomationProperties.SetName(url, "Adresse d'Unsloth Studio");
        var key = new PasswordBox { Width = 380 };
        AutomationProperties.SetName(key, "Clé d'Unsloth Studio");
        var status = Ui.Stack();
        var bar = new ProgressBar { Height = 8, Width = 380, HorizontalAlignment = HorizontalAlignment.Left, Visibility = Visibility.Collapsed, Margin = new Thickness(0, 4, 0, 4), Maximum = 1 };
        void Say(string t, string color = "Texte2") { status.Children.Clear(); status.Children.Add(Ui.Text(t, 12.5, FontWeights.SemiBold, Ui.Res(color))); }
        void Keep()
        {
            studio.State.Ai.LocalUrl = url.Text.Trim();
            if (key.Password.Trim().Length > 0) { AiKeyStore.Save(null, null, key.Password.Trim()); key.Clear(); }
            studio.SaveState();
        }
        var test = Ui.Button("🔌 Tester la connexion", async (s, _) =>
        {
            Keep();
            Say("⏳ Interrogation de l'IA locale…");
            var r = await AiKeyStore.Client().ProbeLocalAsync();
            Say(AiStatus.Describe(r), r.Error == null ? "J3" : "Rouge");
        });
        var load = Ui.Button("📥 Charger le modèle d'images conseillé", async (s, _) =>
        {
            var btn = (Button)s;
            Keep();
            btn.IsEnabled = false; bar.Visibility = Visibility.Visible; bar.Value = 0;
            try
            {
                var prog = new Progress<double>(f => bar.Value = f);
                await AiKeyStore.Client().LoadRecommendedImageModelAsync(prog, t => Say(t));
                studio.State.Ai.ImageProvider = AiSettings.Local;
                studio.State.Ai.LocalImageModel = "";
                studio.SaveState();
                Say("✅ FLUX.2 klein (Q4) est chargé : l'IA locale dessinera vos cartes. La première image prend 3 à 4 minutes (préparation), les suivantes environ 20 secondes.", "J3");
            }
            catch (Exception ex) when (ex is AiException or HttpRequestException or TaskCanceledException or InvalidOperationException)
            {
                Say("❌ " + ex.Message, "Rouge");
            }
            finally { btn.IsEnabled = true; bar.Visibility = Visibility.Collapsed; }
        });
        var use = Ui.Button("✅ Utiliser l'IA locale pour les images", (_, _) =>
        {
            Keep();
            studio.State.Ai.ImageProvider = AiSettings.Local;
            studio.SaveState();
            Refresh();
        });
        return Step("4", "🖼️ IA qui dessine les cartes (locale, gratuite)", chosen ? true : null,
            chosen ? "Prête : Unsloth Studio, " + ai.LocalUrl : "Facultatif : demande un PC avec une carte graphique NVIDIA de 8 Go ou plus",
            Ui.Muted("Unsloth Studio fait tourner l'IA d'images sur votre propre PC : rien ne part sur Internet et c'est gratuit. Sans elle, le logiciel dessine la carte lui-même."),
            Steps("Téléchargez et installez Unsloth (bouton ci-dessous ; ou, dans PowerShell : winget install --id UnslothAI.Unsloth -e).",
                  "Lancez Unsloth et laissez-le finir sa première installation (plusieurs minutes).",
                  "Laissez l'adresse http://localhost:8888 si Unsloth est sur ce PC ; sinon mettez l'adresse du PC qui l'héberge.",
                  "Si vous avez créé une clé d'accès dans Unsloth Studio, collez-la ; sinon laissez vide.",
                  "« 🔌 Tester la connexion », puis « 📥 Charger le modèle d'images conseillé » (environ 8 Go à télécharger la première fois)."),
            Ui.Row(Link("🌐 Télécharger Unsloth pour Windows", "https://unsloth.ai/download/windows"), Link("📘 Guide d'installation", "https://unsloth.ai/docs/get-started/install/windows-installation")),
            Ui.Text("🌍 Adresse", 12.5, FontWeights.SemiBold), url,
            Ui.Text("🔑 Clé d'accès (facultative)" + (keys.Local != null ? " — 🔐 déjà enregistrée" : ""), 12.5, FontWeights.SemiBold), key,
            Ui.Row(test, load, use), bar, status,
            Ui.Muted("⭐ Modèles conseillés · Images : FLUX.2 klein 4B en Q4_K_M, mode mémoire « balanced » (environ 10 Go, tient sur une carte de 12 Go). " +
                     "Texte : Groq ou Gemini (étape 3) font mieux et plus vite qu'un modèle local ; si vous tenez au local, un petit modèle de 4 milliards de paramètres en Q4 (environ 3 Go) tient à côté de FLUX."));
    }
}
