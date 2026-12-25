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
        var models = Ui.Stack();
        ImageModelPreset? recommended = null;
        bool busy = false;
        int listRun = 0;

        // Charge (et télécharge la première fois) un modèle connu, puis en fait le modèle d'images du studio.
        async Task UseModel(ImageModelPreset p)
        {
            if (busy) return;
            busy = true; Keep(); bar.Visibility = Visibility.Visible; bar.Value = 0;
            try
            {
                var prog = new Progress<double>(f => bar.Value = f);
                await AiKeyStore.Client().LoadImageModelAsync(p, prog, t => Say(t));
                studio.State.Ai.ImageProvider = AiSettings.Local;
                studio.State.Ai.LocalImageModel = p.Repo;
                studio.SaveState();
                Services.Log($"IA locale : modèle d'images choisi {p.Repo} ({p.File}).");
                Say($"✅ {p.Short} est chargé et choisi : l'IA locale dessinera vos cartes avec lui. La première image prend quelques minutes (préparation)." +
                    (p.Inpaint ? "" : " Pour raccorder les tronçons d'un niveau, le studio chargera de lui-même le 9B (ou le 4B) s'il est sur le PC."), "J3");
                await ShowModels();
            }
            catch (Exception ex) when (ex is AiException or HttpRequestException or TaskCanceledException or InvalidOperationException)
            {
                Say("❌ " + ex.Message, "Rouge");
            }
            finally { busy = false; bar.Visibility = Visibility.Collapsed; }
        }

        // Liste des modèles d'images : ceux de l'IA locale et ceux que le studio sait installer, avec le conseillé pour ce PC.
        async Task ShowModels()
        {
            int run = ++listRun;   // une seule liste à la fois : la dernière demande gagne
            models.Children.Clear();
            models.Children.Add(Ui.Muted("⏳ Recherche des modèles d'images et de la carte graphique…"));
            var client = AiKeyStore.Client();
            var probe = await client.ProbeLocalAsync();
            if (run != listRun) return;
            if (probe.Error != null) { models.Children.Clear(); return; }
            var hw = await client.HardwareAsync();
            var current = await client.LoadedImageModelAsync();
            recommended = ImageModelPreset.Recommend(hw.VramGb);
            string chosen = studio.State.Ai.LocalImageModel;

            var hwLine = Ui.Muted(hw.Gpu == null && hw.VramGb == null
                ? "💻 Carte graphique : inconnue (votre IA ne la donne pas) — le conseil part d'une carte de 8 Go."
                : $"💻 Carte graphique : {hw.Gpu ?? "inconnue"}{(hw.VramGb is { } v ? $", {v:0} Go" : "")}" +
                  (hw.DiskFreeGb is { } f ? $" · 💾 {f:0.#} Go libres sur le disque des modèles" : ""));

            var plans = new Dictionary<ImageModelPreset, long?>();
            foreach (var p in ImageModelPreset.All) plans[p] = await client.DownloadBytesAsync(p);
            if (run != listRun) return;
            models.Children.Clear();
            models.Children.Add(Ui.Text("🖼️ Modèles d'images", 13.5, FontWeights.SemiBold));
            models.Children.Add(hwLine);
            bool anyAdaptedInstalled = ImageModelPreset.All.Any(p => p.Fits(hw.VramGb) && plans[p] == 0);

            foreach (var p in ImageModelPreset.All)
            {
                bool isLoaded = current is { } c && string.Equals(c.Repo, p.Repo, StringComparison.OrdinalIgnoreCase) && string.Equals(c.File, p.File, StringComparison.OrdinalIgnoreCase);
                bool isChosen = string.Equals(chosen, p.Repo, StringComparison.OrdinalIgnoreCase);
                long? dl = plans[p];
                bool tooBig = !p.Fits(hw.VramGb);
                bool noRoom = dl is > 0 && hw.DiskFreeGb is { } free && dl.Value / 1e9 > free - 1;
                string state = isLoaded ? "✅ chargé" : dl == 0 ? "💾 sur le PC" : dl is > 0 ? $"📥 à télécharger ({dl.Value / 1e9:0.#} Go)" : "❔ téléchargé si besoin";
                string head = p.Label + " — " + state + (isChosen ? " · 🎯 choisi" : "") + (p == recommended ? " · conseillé pour votre PC" : "");
                var line = Ui.Stack(Ui.Text(head, 12.5, FontWeights.SemiBold, Ui.Res(tooBig ? "Texte2" : p == recommended ? "J3" : "Texte"))
                    , Ui.Muted(p.Hint + $" Place sur le disque : environ {p.DiskGb:0} Go." +
                        (tooBig ? $" ⚠️ Trop lourd pour votre carte ({p.MinVramGb:0} Go conseillés) : très lent ou refusé." : "") +
                        (noRoom ? $" ⚠️ Pas assez de place libre pour le télécharger." : "")));
                var row = Ui.Stack(line);
                if (!(isLoaded && isChosen))
                {
                    var btn = Ui.Button(dl is > 0 ? "📥 Télécharger et utiliser" : "✅ Utiliser ce modèle", async (_, _) => await UseModel(p));
                    btn.IsEnabled = !noRoom; btn.HorizontalAlignment = HorizontalAlignment.Left; btn.Margin = new Thickness(0, 4, 0, 0);
                    AutomationProperties.SetName(btn, "Utiliser " + p.Short);
                    row.Children.Add(btn);
                }
                row.Margin = new Thickness(0, 2, 0, 2);
                models.Children.Add(Ui.Card(row, p == recommended ? Ui.Res("J3") : null));
            }

            // Autres modèles d'images déjà dans l'IA locale : utilisables, mais à charger soi-même.
            foreach (var m in probe.Images.Where(m => ImageModelPreset.Find(m.Id) == null))
            {
                var row = Ui.Stack(Ui.Stack(Ui.Text("🧩 " + m.Name + (m.Loaded == true ? " — ✅ chargé" : " — 💾 sur le PC") +
                        (string.Equals(chosen, m.Id, StringComparison.OrdinalIgnoreCase) ? " · 🎯 choisi" : ""), 12.5, FontWeights.SemiBold),
                    Ui.Muted("Modèle non testé avec le studio : à charger vous-même dans Unsloth Studio. Les modèles ⭐ ci-dessus donnent des cartes dans le style du jeu.")));
                if (!string.Equals(chosen, m.Id, StringComparison.OrdinalIgnoreCase))
                {
                    var pick = Ui.Button("Choisir", (_, _) => { studio.State.Ai.ImageProvider = AiSettings.Local; studio.State.Ai.LocalImageModel = m.Id; studio.SaveState(); _ = ShowModels(); });
                    pick.HorizontalAlignment = HorizontalAlignment.Left; pick.Margin = new Thickness(0, 4, 0, 0);
                    row.Children.Add(pick);
                }
                models.Children.Add(row);
            }

            if (recommended == null)
                models.Children.Add(Ui.Text($"⚠️ Votre carte graphique ({hw.VramGb:0} Go) est trop petite pour un modèle d'images confortable : le ⚡ 4B peut fonctionner, mais très lentement. Sans IA d'images, le studio dessine les cartes lui-même.", 12.5, FontWeights.SemiBold, Ui.Res("Rouge")));
            else if (!anyAdaptedInstalled)
                models.Children.Add(Ui.Text($"👉 Aucun modèle adapté n'est encore sur votre PC : « 📥 Télécharger et utiliser » sur ⭐ {recommended.Short} ({(plans[recommended] is > 0 ? $"{plans[recommended]!.Value / 1e9:0.#} Go" : $"environ {recommended.DiskGb:0} Go")}).", 12.5, FontWeights.SemiBold, Ui.Res("J3")));
        }

        var test = Ui.Button("🔌 Tester la connexion", async (s, _) =>
        {
            Keep();
            Say("⏳ Interrogation de l'IA locale…");
            var r = await AiKeyStore.Client().ProbeLocalAsync();
            Say(AiStatus.Describe(r), r.Error == null ? "J3" : "Rouge");
            if (r.Error == null) await ShowModels();
        });
        var load = Ui.Button("📥 Charger le modèle conseillé", async (s, _) =>
        {
            Keep();
            if (recommended == null) await ShowModels();
            await UseModel(recommended ?? ImageModelPreset.Fast);
        });
        if (chosen) _ = ShowModels();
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
                  "« 🔌 Tester la connexion » : la liste des modèles d'images apparaît, avec ⭐ celui qui convient à votre carte graphique. « 📥 Charger le modèle conseillé » le télécharge (la première fois) et le choisit."),
            Ui.Row(Link("🌐 Télécharger Unsloth pour Windows", "https://unsloth.ai/download/windows"), Link("📘 Guide d'installation", "https://unsloth.ai/docs/get-started/install/windows-installation")),
            Ui.Text("🌍 Adresse", 12.5, FontWeights.SemiBold), url,
            Ui.Text("🔑 Clé d'accès (facultative)" + (keys.Local != null ? " — 🔐 déjà enregistrée" : ""), 12.5, FontWeights.SemiBold), key,
            Ui.Row(test, load, use), bar, status, models,
            Ui.Muted("⭐ Modèles conseillés · Images : 🌟 FLUX.3 klein dès 12 Go de carte graphique (avec le 9B ou le 4B sur le PC pour raccorder les tronçons des niveaux), ⚡ FLUX.2 klein 4B de 8 à 12 Go. " +
                     "Texte : Groq ou Gemini (étape 3) font mieux et plus vite qu'un modèle local ; si vous tenez au local, un petit modèle de 4 milliards de paramètres en Q4 (environ 3 Go) tient à côté de FLUX."));
    }
}
