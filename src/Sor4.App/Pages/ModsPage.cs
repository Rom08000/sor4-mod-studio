using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Microsoft.Win32;
using Sor4.Core;
using Sor4.Core.Catalog;
using Sor4.Core.Game;
using Sor4.Core.Mods;

namespace Sor4.App.Pages;

public sealed class ModsPage : UserControl, IRefreshable, IShotStep
{
    private TabControl? _tabs;
    public async Task ShotAsync(string action) { if (action == "catalogue" && _tabs != null) { _tabs.SelectedIndex = 1; await Task.Delay(15000); } }

    private readonly StackPanel _library = new();
    private readonly WrapPanel _catalog = new();
    private readonly TextBlock _catalogInfo = Ui.Muted("");
    private readonly TextBox _search = new() { Width = 280 };
    private readonly ComboBox _sort = new();
    private readonly Button _prev, _next;
    private int _page = 1;
    private int _total;
    private bool _catalogLoaded;

    public ModsPage()
    {
        var tabs = new TabControl { Background = Brushes.Transparent, BorderThickness = new Thickness(0) };
        _tabs = tabs;

        // --- Bibliothèque ---
        var libRoot = Ui.Stack(
            Ui.Muted("Vos mods installés. Un seul mod qui remplace « bigfile » peut être actif à la fois ; les autres (textures, bots…) se combinent s'ils ne touchent pas aux mêmes fichiers."),
            Ui.Row(
                Ui.Button("📦 Importer une archive…", async (_, _) => await PickArchiveAsync()),
                Ui.Button("🌐 Ouvrir Nexus Mods", (_, _) => Open(NexusMods.GameUrl))),
            Ui.Muted("Astuce : vous pouvez aussi glisser-déposer un fichier .zip, .7z ou .rar n'importe où dans la fenêtre."),
            _library);
        tabs.Items.Add(new TabItem { Header = Header("📚 Ma bibliothèque"), Content = Ui.Scroll(libRoot) });

        // --- Catalogue GameBanana ---
        _sort.Items.Add(new ComboBoxItem { Content = "⬇️ Les plus téléchargés", Tag = GameBananaSort.MostDownloaded });
        _sort.Items.Add(new ComboBoxItem { Content = "🆕 Les plus récents", Tag = GameBananaSort.Newest });
        _sort.Items.Add(new ComboBoxItem { Content = "❤️ Les plus aimés", Tag = GameBananaSort.MostLiked });
        _sort.SelectedIndex = 0;
        _sort.SelectionChanged += async (_, _) => { _page = 1; await LoadCatalogAsync(); };
        _search.KeyDown += async (_, e) => { if (e.Key == System.Windows.Input.Key.Enter) { _page = 1; await LoadCatalogAsync(); } };
        _prev = Ui.Button("◀ Précédent", async (_, _) => { if (_page > 1) { _page--; await LoadCatalogAsync(); } });
        _next = Ui.Button("Suivant ▶", async (_, _) => { _page++; await LoadCatalogAsync(); });
        var searchRow = Ui.Row(
            Ui.Text("🔎 ", 18), _search,
            Ui.Button("Rechercher", async (_, _) => { _page = 1; await LoadCatalogAsync(); }),
            _sort);
        ((Button)searchRow.Children[2]).Margin = new Thickness(8, 0, 10, 0);
        var catRoot = Ui.Stack(
            Ui.Muted("Catalogue public de GameBanana. Choisissez un mod, puis « Installer » : il est téléchargé et ajouté à votre bibliothèque, sans quitter l'appli."),
            searchRow, _catalogInfo, _catalog, Ui.Row(_prev, _next));
        tabs.Items.Add(new TabItem { Header = Header("🍌 Catalogue GameBanana"), Content = Ui.Scroll(catRoot) });
        tabs.SelectionChanged += async (_, e) =>
        {
            if (e.Source == tabs && tabs.SelectedIndex == 1 && !_catalogLoaded) await LoadCatalogAsync();
        };

        Content = new DockPanel { Children = { DockTop(Ui.Title("Mods 🧩")), tabs } };
    }

    private static UIElement DockTop(UIElement e) { DockPanel.SetDock(e, Dock.Top); return e; }

    private static TextBlock Header(string text) => new() { Text = text, Margin = new Thickness(2, 0, 2, 0) };

    private static void Open(string url)
    {
        try { GameLauncher.OpenUrl(url); } catch (Exception ex) { MainWindow.ShowWarning(ex.Message); }
    }

    public void Refresh() => RefreshLibrary();

    // ---------- Bibliothèque ----------

    private void RefreshLibrary()
    {
        _library.Children.Clear();
        var studio = Services.Studio;
        if (studio == null)
        {
            _library.Children.Add(Ui.Empty("🔍", "Choisissez d'abord le dossier du jeu dans l'Accueil."));
            return;
        }
        var mods = studio.Mods.List();
        if (mods.Count == 0)
        {
            _library.Children.Add(Ui.Empty("🥡", "Aucun mod pour l'instant. Parcourez le catalogue GameBanana ou importez une archive !"));
            return;
        }
        foreach (var m in mods)
        {
            bool active = studio.IsActive(m.Id);
            var kinds = new List<string>();
            if (m.HasBigfile) kinds.Add("bigfile (données du jeu)");
            if (m.Files.Any(f => f.Kind is ModFileKind.TextureTable or ModFileKind.Textures)) kinds.Add("fichiers de textures");
            if (m.IsTextureMod) kinds.Add($"Textures ({m.TexturesRecognized} image(s))");
            if (m.Files.Any(f => f.Kind == ModFileKind.ExeDirFile)) kinds.Add("fichiers à côté de SOR4.exe");
            if (m.Files.Any(f => f.Kind == ModFileKind.DataFile)) kinds.Add("autres fichiers data");
            string count = m.Files.Count > 0 ? $"{m.Files.Count} fichier(s) : " : "";
            var panel = Ui.Stack(
                Ui.Text((active ? "🟢 " : "⚪ ") + m.Name, 17, FontWeights.Bold),
                Ui.Muted($"{count}{string.Join(", ", kinds)} • source : {SourceLabel(m)}" +
                         (m.Author != null ? $" • par {m.Author}" : "")));
            if (m.IsTextureMod)
            {
                panel.Children.Add(Ui.Muted("🖼️ " + m.DescribeTextures() +
                    (m.TextureTarget != null ? " • personnage choisi : " + m.TextureTarget : "")));
                if (m.TexturesAmbiguous > 0 || (m.TexturesRecognized == 0 && m.Files.Count == 0))
                    panel.Children.Add(Ui.Text("⚠️ Certaines images n'ont pas pu être associées automatiquement à un personnage du jeu : " +
                                               "cliquez sur « Remplace quel personnage ? ».", 13, null, Ui.Res("Orange")));
            }
            if (m.GameBuildAtImport != null && studio.Game.BuildId != null && m.GameBuildAtImport != studio.Game.BuildId)
                panel.Children.Add(Ui.Text($"⚠️ Importé pour la version {m.GameBuildAtImport}, votre jeu est en version {studio.Game.BuildId}.", 13, null, Ui.Res("Orange")));
            if (m.HasBigfile && !active)
            {
                var other = studio.State.ActiveMods.FirstOrDefault(a => a.HasBigfile);
                if (other != null) panel.Children.Add(Ui.Muted("Activer ce mod désactivera « " + (studio.Mods.Get(other.Id)?.Name ?? other.Id) + " » (un seul bigfile à la fois)."));
            }
            var id = m.Id;
            panel.Children.Add(Ui.Row(
                active
                    ? Ui.Button("⏸️ Désactiver", async (_, _) => await Act("Désactivation…", p => studio.DeactivateMod(id, p)))
                    : Ui.Button("▶️ Activer", async (_, _) => await ActivateAsync(m)),
                m.IsTextureMod ? Ui.Button("🎯 Remplace quel personnage ?", async (_, _) => await ChooseTargetAsync(m)) : new Border(),
                m.IsTextureMod ? Ui.Button("📋 Rapport", (_, _) => ShowTextureReport(m)) : new Border(),
                Ui.Button("🗑️ Désinstaller", async (_, _) =>
                {
                    if (MainWindow.Confirm($"Désinstaller « {m.Name} » ? Il sera retiré du jeu et de la bibliothèque."))
                        await Act("Désinstallation…", p => studio.UninstallMod(id, p));
                }),
                m.SourceUrl != null ? Ui.IconButton(Ui.Glyph.Globe, "Ouvrir la page du mod", (_, _) => Open(m.SourceUrl)) : new Border()));
            _library.Children.Add(Ui.Card(panel, active ? Ui.Res("J3") : null));
        }
    }

    private static string SourceLabel(ModInfo m) => m.Source switch
    {
        "gamebanana" => "GameBanana",
        "nexus" => "Nexus Mods",
        _ => "archive importée",
    };

    private async Task ActivateAsync(ModInfo m)
    {
        var studio = Services.Studio!;
        if (m.HasBigfile)
        {
            ModCompatibility? compat = null;
            await MainWindow.Instance.RunBusy("Vérification du mod…", _ => Task.Run(() =>
                compat = ModLibrary.CheckCompatibility(studio.Mods.FilePath(m.Id, ModStudio.BigfileRel), studio.LoadBase())));
            if (compat == null) return;
            if (!compat.LooksCompatible && !MainWindow.Confirm(compat.Describe() + "\n\nActiver quand même ?")) return;
        }
        await Act("Activation de « " + m.Name + " »…", p => studio.ActivateMod(m.Id, p));
        if (!studio.IsActive(m.Id)) return;
        if (m.IsTextureMod && studio.LastTextureReport is { } tr && (tr.Conflicts.Count > 0 || tr.Warnings.Count > 0))
            ShowInstallWarnings(tr);
        MainWindow.Instance.SetStatus("Mod activé : " + m.Name + ". Cliquez sur « ▶ JOUER » dans l'Accueil !");
    }

    private static void ShowInstallWarnings(TextureInstallReport tr)
    {
        var lines = new List<string>();
        if (tr.Conflicts.Count > 0)
        {
            lines.Add($"{tr.Conflicts.Count} texture(s) remplacée(s) par plusieurs mods actifs : le plus récent de la bibliothèque l'emporte.");
            lines.AddRange(tr.Conflicts.Take(12).Select(c => " • " + c));
            if (tr.Conflicts.Count > 12) lines.Add($" • … et {tr.Conflicts.Count - 12} autre(s)");
        }
        lines.AddRange(tr.Warnings.Take(12).Select(w => "⚠️ " + w));
        MainWindow.ShowInfo(string.Join("\n", lines));
    }

    /// <summary>Rapport d'import d'un mod de textures : reconnues / ambiguës / inconnues / ignorées.</summary>
    private static void ShowTextureReport(ModInfo m)
    {
        var sb = new System.Text.StringBuilder();
        sb.AppendLine($"« {m.Name} » : {m.Textures.Count} image(s) PNG.");
        sb.AppendLine($"✅ {m.TexturesRecognized} texture(s) reconnue(s)");
        sb.AppendLine($"❓ {m.TexturesAmbiguous} ambiguë(s) (plusieurs personnages possibles : non installées)");
        sb.AppendLine($"❌ {m.TexturesUnknown} inconnue(s) (aucune texture du jeu de ce nom : ignorées)");
        sb.AppendLine($"📄 {m.IgnoredFiles.Count} autre(s) fichier(s) ignoré(s)");
        var details = new List<string>();
        foreach (var g in m.Textures.Where(t => t.Status == Sor4.Core.Textures.TextureMatchStatus.Recognized).GroupBy(t => Sor4.Core.Textures.TextureMatcher.FolderOf(t.Entry!)).Take(10))
            details.Add($"✅ {g.Count()} → {g.Key}");
        foreach (var t in m.Textures.Where(t => t.Status == Sor4.Core.Textures.TextureMatchStatus.Ambiguous).Take(8))
            details.Add($"❓ {t.ArchivePath} : {string.Join(" ou ", t.Candidates.Take(3).Select(Sor4.Core.Textures.TextureMatcher.FolderOf))}");
        foreach (var t in m.Textures.Where(t => t.Status == Sor4.Core.Textures.TextureMatchStatus.Unknown).Take(8))
            details.Add($"❌ {t.ArchivePath}");
        foreach (var f in m.IgnoredFiles.Take(8)) details.Add($"📄 {f}");
        if (details.Count > 0) { sb.AppendLine(); sb.AppendLine(string.Join("\n", details)); }
        if (m.TexturesAmbiguous > 0)
        {
            sb.AppendLine();
            sb.AppendLine("Pour installer les images ambiguës, choisissez « Remplace quel personnage ? ».");
        }
        MainWindow.ShowInfo(sb.ToString().TrimEnd());
    }

    /// <summary>Choix manuel du dossier du jeu remplacé par les images (liste des dossiers « animatedsprites/…/spr… »).</summary>
    private async Task ChooseTargetAsync(ModInfo m)
    {
        var studio = Services.Studio!;
        IReadOnlyList<string> folders = Array.Empty<string>();
        await MainWindow.Instance.RunBusy("Lecture des textures du jeu…", _ => Task.Run(() => folders = studio.LoadTextureIndex().SpriteFolders()), "🖼️");
        if (folders.Count == 0)
        {
            MainWindow.ShowWarning("Impossible de lire la liste des textures du jeu (data/texture_table introuvable ?).");
            return;
        }
        var suggested = ModLibrary.SuggestedTargets(m).Where(folders.Contains).ToList();
        var options = new List<(string, string)> { ("Automatique (d'après les noms des fichiers)", "") };
        options.AddRange(suggested.Select(f => ("⭐ " + FolderLabel(f), f)));
        options.AddRange(folders.Where(f => !suggested.Contains(f)).Select(f => (FolderLabel(f), f)));
        string? chosen = ThemedDialog.Choose(
            $"Remplace quel personnage ?\n\nLes images de « {m.Name} » seront associées aux textures de ce dossier du jeu, par nom de fichier. " +
            "Les dossiers suggérés (⭐) contiennent des images de mêmes noms.", options, m.TextureTarget ?? "");
        if (chosen == null) return;
        ModInfo? updated = null;
        await Act("Association des images…", p => updated = studio.SetTextureTarget(m.Id, chosen.Length == 0 ? null : chosen, p));
        if (updated == null) return;
        ShowTextureReport(updated);
        if (!studio.IsActive(updated.Id) && updated.TexturesRecognized > 0 &&
            MainWindow.Confirm($"Activer « {updated.Name} » maintenant ({updated.TexturesRecognized} texture(s)) ?"))
            await ActivateAsync(updated);
    }

    /// <summary>« animatedsprites/sor2/playables/sprsor2shiva » → « sprsor2shiva (sor2/playables) ».</summary>
    private static string FolderLabel(string folder)
    {
        string name = folder[(folder.LastIndexOf('/') + 1)..];
        string parent = Sor4.Core.Textures.TextureMatcher.FolderOf(folder);
        if (parent.StartsWith("animatedsprites/", StringComparison.Ordinal)) parent = parent["animatedsprites/".Length..];
        return $"{name}   ({parent})";
    }

    private async Task Act(string message, Action<IProgress<double>> action)
    {
        await MainWindow.Instance.RunBusy(message, p => Task.Run(() => action(p)));
        RefreshLibrary();
    }

    private async Task PickArchiveAsync()
    {
        var dlg = new OpenFileDialog
        {
            Title = "Choisir une archive de mod",
            Filter = "Archives de mod (*.zip;*.7z;*.rar)|*.zip;*.7z;*.rar",
            Multiselect = true,
        };
        if (dlg.ShowDialog() != true) return;
        foreach (var f in dlg.FileNames) await ImportArchiveAsync(f, null);
    }

    /// <summary>Importe une archive (fichier choisi, glissé-déposé ou téléchargé).</summary>
    public async Task<ModInfo?> ImportArchiveAsync(string path, GameBananaModDetails? from, GameBananaModSummary? summary = null)
    {
        var studio = Services.Studio;
        if (studio == null)
        {
            MainWindow.ShowWarning("Choisissez d'abord le dossier du jeu dans l'Accueil.");
            return null;
        }
        ModInfo? info = null;
        bool ok = await MainWindow.Instance.RunBusy("Installation de " + Path.GetFileName(path) + "…", _ => Task.Run(() =>
        {
            var index = studio.LoadTextureIndex();
            info = from == null
                ? studio.Mods.ImportArchive(path, null, studio.Game.BuildId, Path.GetFileName(path).Contains("nexus", StringComparison.OrdinalIgnoreCase) ? "nexus" : "zip", textureIndex: index)
                : studio.Mods.ImportArchive(path, from.Name, studio.Game.BuildId, "gamebanana", from.Id.ToString(), from.ProfileUrl, summary?.Submitter, index);
        }), "📦");
        RefreshLibrary();
        if (ok && info != null)
        {
            if (info.IsTextureMod && info.Files.Count == 0)
            {
                ShowTextureReport(info);
                if (info.TexturesRecognized == 0)
                {
                    if (MainWindow.Confirm($"Aucune image de « {info.Name} » n'a été associée automatiquement. Choisir maintenant le personnage qu'elles remplacent ?"))
                        await ChooseTargetAsync(info);
                    return info;
                }
                if (MainWindow.Confirm($"Activer « {info.Name} » maintenant ({info.TexturesRecognized} texture(s)) ?"))
                    await ActivateAsync(studio.Mods.Get(info.Id) ?? info);
                return info;
            }
            string extra = info.IgnoredFiles.Count > 0 ? $"\n\n{info.IgnoredFiles.Count} fichier(s) ignoré(s) (lisez-moi, aperçus…)." : "";
            string tex = info.IsTextureMod ? $"\n{info.DescribeTextures()}." : "";
            if (MainWindow.Confirm($"« {info.Name} » est dans votre bibliothèque ({info.Files.Count} fichier(s) à installer).{tex}{extra}\n\nL'activer maintenant ?"))
                await ActivateAsync(info);
        }
        return info;
    }

    // ---------- Catalogue ----------

    private async Task LoadCatalogAsync()
    {
        _catalogLoaded = true;
        _catalog.Children.Clear();
        _catalogInfo.Text = "Chargement du catalogue… ⏳";
        var sort = (GameBananaSort)((ComboBoxItem)_sort.SelectedItem).Tag;
        string? q = string.IsNullOrWhiteSpace(_search.Text) ? null : _search.Text.Trim();
        try
        {
            var page = await Services.GameBanana.ListAsync(sort, _page, 20, q);
            _total = page.TotalCount;
            int pages = Math.Max(1, (int)Math.Ceiling(_total / (double)(q == null ? 20 : 15)));
            _catalogInfo.Text = $"{_total} mod(s) • page {_page} / {pages}" + (q != null ? " • la recherche est triée par pertinence" : "");
            _prev.IsEnabled = _page > 1;
            _next.IsEnabled = _page < pages;
            if (page.Mods.Count == 0) _catalog.Children.Add(Ui.Empty("🙈", "Aucun mod ne correspond. Essayez un autre mot (en anglais : axel, skin, music…)."));
            foreach (var m in page.Mods) _catalog.Children.Add(ModTile(m));
        }
        catch (Exception ex)
        {
            Services.Log("Catalogue : " + ex);
            _catalogInfo.Text = "";
            _catalog.Children.Add(Ui.Empty("📡", "Impossible de joindre GameBanana. Vérifiez votre connexion internet puis réessayez.\n(" + ex.Message + ")"));
        }
    }

    private static readonly System.Net.Http.HttpClient Thumbs = NewThumbClient();
    private static System.Net.Http.HttpClient NewThumbClient()
    {
        var c = new System.Net.Http.HttpClient { Timeout = TimeSpan.FromSeconds(20) };
        c.DefaultRequestHeaders.UserAgent.ParseAdd("SOR4ModStudio");
        return c;
    }

    private UIElement ModTile(GameBananaModSummary m)
    {
        var img = new Image { Height = 124, Stretch = Stretch.UniformToFill, Margin = new Thickness(0, 0, 0, 8) };
        if (m.ThumbnailUrl != null)
        {
            // Téléchargée par le client HTTP de l'appli (même chemin réseau que le catalogue), puis décodée.
            string url = m.ThumbnailUrl;
            _ = Task.Run(async () =>
            {
                try
                {
                    byte[] data = await Thumbs.GetByteArrayAsync(url);
                    var bmp = new BitmapImage();
                    bmp.BeginInit();
                    bmp.StreamSource = new MemoryStream(data);
                    bmp.DecodePixelWidth = 440;
                    bmp.CacheOption = BitmapCacheOption.OnLoad;
                    bmp.EndInit();
                    bmp.Freeze();
                    await img.Dispatcher.InvokeAsync(() => img.Source = bmp);
                }
                catch { /* vignette facultative */ }
            });
        }
        var imgHost = new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Background = Ui.Res("Panneau2"), Child = img };
        var panel = Ui.Stack(
            imgHost,
            new TextBlock { Text = m.Name, FontSize = 14, FontWeight = FontWeights.Bold, TextTrimming = TextTrimming.CharacterEllipsis, ToolTip = m.Name },
            Ui.Muted($"par {m.Submitter} • {m.Category}"),
            Ui.Muted($"❤️ {m.LikeCount}   👁️ {m.ViewCount}" + (m.HasContentRatings ? "   🔞 contenu signalé" : "")));
        var install = Ui.Button("⬇️ Installer", async (_, _) => await InstallFromCatalogAsync(m));
        var page = Ui.IconButton(Ui.Glyph.Globe, "Ouvrir la page GameBanana", (_, _) => Open(m.ProfileUrl));
        panel.Children.Add(Ui.Row(install, page));
        return new Border { Style = Ui.Style("Carte"), Width = 262, Margin = new Thickness(0, 0, 14, 14), Child = panel };
    }

    private async Task InstallFromCatalogAsync(GameBananaModSummary m)
    {
        GameBananaModDetails? details = null;
        await MainWindow.Instance.RunBusy("Lecture de la fiche du mod…", async _ => details = await Services.GameBanana.GetDetailsAsync(m.Id), "🍌");
        if (details == null) return;
        var files = details.Files.ToList();
        if (files.Count == 0)
        {
            MainWindow.ShowWarning("Ce mod ne propose aucun fichier à télécharger sur GameBanana.");
            return;
        }
        var file = files.Count == 1 ? files[0] : ChooseFile(details);
        if (file == null) return;
        if (!ModLibrary.IsSupportedArchive(file.FileName))
        {
            MainWindow.ShowWarning($"« {file.FileName} » n'est pas une archive .zip, .7z ou .rar : SOR4 Mod Studio ne sait pas l'installer.");
            return;
        }
        string dest = Path.Combine(Services.Paths.Downloads, $"{details.Id}_{file.Id}_{Path.GetFileName(file.FileName)}");
        bool ok = await MainWindow.Instance.RunBusy($"Téléchargement de {file.FileName} ({Ui.Size(file.Size)})…",
            p => Services.GameBanana.DownloadAsync(file.DownloadUrl, dest, p), "⬇️");
        if (!ok) return;
        var info = await ImportArchiveAsync(dest, details, m);
        try { if (info != null) File.Delete(dest); } catch { /* sans gravité */ }
    }

    private static GameBananaFile? ChooseFile(GameBananaModDetails d)
    {
        var win = new Window
        {
            Title = "Quel fichier installer ?", Width = 620, SizeToContent = SizeToContent.Height, Owner = MainWindow.Instance,
            WindowStartupLocation = WindowStartupLocation.CenterOwner, Background = Ui.Res("Fond"), ResizeMode = ResizeMode.NoResize,
        };
        GameBananaFile? chosen = null;
        var list = Ui.Stack(Ui.Sub("« " + d.Name + " » propose plusieurs fichiers :"));
        foreach (var f in d.Files)
        {
            var b = Ui.Button($"{f.FileName}  ({Ui.Size(f.Size)})" + (string.IsNullOrWhiteSpace(f.Description) ? "" : "\n" + f.Description), (_, _) => { chosen = f; win.Close(); });
            b.Margin = new Thickness(0, 6, 0, 0);
            b.HorizontalContentAlignment = HorizontalAlignment.Left;
            list.Children.Add(b);
        }
        win.Content = new Border { Padding = new Thickness(20), Child = list };
        win.ShowDialog();
        return chosen;
    }
}
