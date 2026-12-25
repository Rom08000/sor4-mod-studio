using System.IO;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using Sor4.Core.Survival;

namespace Sor4.App.Pages;

/// <summary>
/// Survie personnalisée : elle remplace le contenu du mode Survie du jeu (même menu, mêmes arènes, mêmes vagues),
/// en réglant la force des vagues, la montée en puissance, le soin et les étoiles. Réversible à tout moment.
/// </summary>
public sealed partial class SurvivalPage : UserControl, IRefreshable
{
    public const string OriginLabel = "🏟️ Survie d'origine";
    private readonly StackPanel _root = new();
    private CustomSurvival? _edit;
    private string? _editOriginal;

    public SurvivalPage() => Content = Ui.Scroll(_root);

    public void Refresh() => Build();

    private void Build()
    {
        _root.Children.Clear();
        _root.Children.Add(Ui.Title("Survie 🏟️"));
        if (Services.Studio != null && Assistant.TakeSurvival() is { } wish)
        {
            var preset = CustomSurvival.Preset(wish.Kind);
            preset.Name = NewName(wish.Name.Length > 0 ? wish.Name : preset.Name);
            _edit = preset; _editOriginal = null;
        }
        var studio = Services.Studio;
        if (studio == null) { _root.Children.Add(Ui.Empty("🔍", "Choisissez d'abord le dossier du jeu dans l'Accueil.")); return; }

        // 1) Survie jouée
        var picker = new ComboBox { Width = 300 };
        AutomationProperties.SetName(picker, "Survie");
        picker.Items.Add(new ComboBoxItem { Content = OriginLabel, Tag = null });
        foreach (var sv in studio.State.Survivals) picker.Items.Add(new ComboBoxItem { Content = "🔥 " + sv.Name, Tag = sv.Name });
        string? active = studio.State.Settings.Survival?.Name;
        picker.SelectedItem = picker.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string?)i.Tag == active) ?? picker.Items[0];
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("🎬 Survie jouée"),
            Ui.Muted("Dans le jeu : menu « Survie », comme d'habitude. Le menu, les arènes, les ennemis et les bonus restent ceux du jeu ; c'est le dosage qui change " +
                     "(force des vagues, montée en puissance, soin entre les niveaux, étoiles), plus les arènes que vous créez. Retour à la Survie d'origine quand vous voulez. " +
                     "La « Reprise en Survie » (Réglages) marche aussi avec une survie personnalisée."),
            Ui.Muted("🎁 Les améliorations (dégâts, régénération, armes dorées, coups spéciaux de feu…) restent proposées à la fin de chaque niveau, exactement comme dans la Survie d'origine, y compris avec une survie personnalisée."),
            Ui.Text(active == null ? "En ce moment : 🏟️ Survie d'origine" : $"En ce moment : 🔥 {active}", 16, FontWeights.SemiBold, Ui.Res("Violet")),
            Ui.Row(picker, Ui.Button("✅ Utiliser cette survie", async (_, _) =>
            {
                string? name = (picker.SelectedItem as ComboBoxItem)?.Tag as string;
                var sv = name == null ? null : studio.State.Survivals.FirstOrDefault(x => x.Name == name);
                if (await UseAsync(sv)) Build();
            }))), Ui.Res("Violet")));

        // 2) Mes survies
        var list = Ui.Stack();
        if (studio.State.Survivals.Count == 0) list.Children.Add(Ui.Muted("Aucune survie créée pour l'instant. 📭"));
        foreach (var sv in studio.State.Survivals)
        {
            var t = Ui.Text($"🔥 {sv.Name}  ·  départ {sv.StartPercent} %, montée {sv.GrowthPercent} %, plafond {sv.MaxPercent} %");
            t.VerticalAlignment = VerticalAlignment.Center; t.Width = 520;
            if (sv.Arenas.Count > 0) t.Text += $"  ·  🗺️ {sv.Arenas.Count} arène(s)";
            var b = Ui.Button("✏️ Modifier", (_, _) => { _edit = sv.Clone(); _editOriginal = sv.Name; _arena = null; Build(); });
            AutomationProperties.SetName(b, "Modifier " + sv.Name);
            list.Children.Add(Ui.Row(t, b));
        }
        UIElement New(string kind, string label) => Ui.Button(label, (_, _) =>
        {
            var sv = CustomSurvival.Preset(kind);
            sv.Name = NewName(sv.Name);
            _edit = sv; _editOriginal = null; _arena = null; Build();
        });
        _root.Children.Add(Ui.Card(Ui.Stack(
            Ui.Sub("📚 Mes survies"),
            Ui.Muted("Partez d'un modèle, puis retouchez-le."),
            list,
            Ui.Row(New("detente", "🙂 Détente"), New("marathon", "🏃 Marathon"), New("boss", "👑 Boss"), New("brutale", "💀 Brutale"), New("", "➕ Vide (comme l'origine)"))), Ui.Res("Orange")));

        if (_edit != null) _root.Children.Add(Editor(_edit));

        // 3) Mes arènes (cartes neuves)
        _root.Children.Add(ArenasCard());
        if (_arena != null) _root.Children.Add(ArenaEditor(_arena));
    }

    private string NewName(string baseName)
    {
        var names = Services.Studio!.State.Survivals.Select(s => s.Name).ToHashSet();
        if (!names.Contains(baseName)) return baseName;
        for (int i = 2; ; i++) if (!names.Contains($"{baseName} {i}")) return $"{baseName} {i}";
    }

    private UIElement Editor(CustomSurvival sv)
    {
        var studio = Services.Studio!;
        var name = new TextBox { Text = sv.Name, Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
        AutomationProperties.SetName(name, "Nom de la survie");
        var panel = Ui.Stack(Ui.Sub("✏️ " + (string.IsNullOrEmpty(sv.Name) ? "Nouvelle survie" : sv.Name)), Ui.Text("📝 Nom", 13, FontWeights.SemiBold), name);

        Slider Slide(string label, double min, double max, double value, double step, Func<double, string> text, Action<double> set)
        {
            var l = Ui.Text("", 14, FontWeights.Bold, Ui.Res("Violet"));
            var s = new Slider { Minimum = min, Maximum = max, Value = value, TickFrequency = step, IsSnapToTickEnabled = true, Width = 420, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 0, 0, 8) };
            AutomationProperties.SetName(s, label);
            void Upd() { l.Text = text(s.Value); set(s.Value); }
            s.ValueChanged += (_, _) => Upd(); Upd();
            panel.Children.Add(l); panel.Children.Add(s);
            return s;
        }
        Slide("Force au départ", 25, 300, sv.StartPercent, 5, v => $"💪 Vagues du 1er niveau : {v:0} % de l'origine", v => sv.StartPercent = (int)v);
        Slide("Montée en puissance", 25, 300, sv.GrowthPercent, 5, v => $"📈 Renforcement d'un niveau à l'autre : {v:0} %", v => sv.GrowthPercent = (int)v);
        Slide("Plafond", 25, 300, sv.MaxPercent, 5, v => $"🧱 Force maximale d'un niveau : {v:0} %", v => sv.MaxPercent = (int)v);
        Slide("Pause entre vagues", 0.5, 8, sv.PauseSeconds, 0.5, v => $"⏸️ Pause entre deux vagues : {v:0.#} s (2 s à l'origine)", v => sv.PauseSeconds = v);
        Slide("Étoiles par niveau", 0, 5, sv.StarsPerLevel, 1, v => v == 0 ? "⭐ Étoiles posées à chaque niveau : aucune (comme à l'origine)" : $"⭐ Étoiles posées à chaque niveau : {v:0}", v => sv.StarsPerLevel = (int)v);
        Slide("Armes de l'arène", 0, 100, sv.WeaponPercent, 5, v => $"🗡️ Chances d'armes de l'arène : {v:0} % (20 % à l'origine)", v => sv.WeaponPercent = (int)v);
        Slide("Niveaux de boss", 0, 60, sv.BossLevelPercent, 5, v => v == 0 ? "👑 Niveaux de boss en plus : non (comme à l'origine)" : $"👑 Niveaux de boss en plus : {v:0} % (à l'essai)", v => sv.BossLevelPercent = (int)v);

        var heal = new ComboBox { Width = 300, HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 2, 0, 8) };
        AutomationProperties.SetName(heal, "Soin entre les niveaux");
        foreach (var (path, label) in SurvivalConfig.HealingItems) heal.Items.Add(new ComboBoxItem { Content = label, Tag = path });
        heal.SelectedItem = heal.Items.Cast<ComboBoxItem>().FirstOrDefault(i => (string)i.Tag == sv.HealingItem) ?? heal.Items[0];
        heal.SelectionChanged += (_, _) => sv.HealingItem = (heal.SelectedItem as ComboBoxItem)?.Tag as string ?? SurvivalConfig.Apple;
        panel.Children.Add(Ui.Text("🍎 Soin donné entre les niveaux", 13, FontWeights.SemiBold));
        panel.Children.Add(heal);
        ArenaChoices(panel, sv);

        var save = Ui.Button("💾 Enregistrer", (_, _) => Save(sv, name.Text.Trim(), false));
        var play = Ui.Button("▶️ Enregistrer et utiliser", (_, _) => Save(sv, name.Text.Trim(), true), big: true);
        var cancel = Ui.Button("✖️ Annuler", (_, _) => { _edit = null; Build(); });
        var del = Ui.Button("🗑️ Supprimer", async (_, _) =>
        {
            if (_editOriginal == null || !MainWindow.Confirm($"Supprimer « {_editOriginal} » ?")) return;
            bool wasActive = studio.State.Settings.Survival?.Name == _editOriginal;
            studio.State.Survivals.RemoveAll(x => x.Name == _editOriginal);
            studio.SaveState();
            if (wasActive) await UseAsync(null);
            _edit = null; Build();
        });
        del.IsEnabled = _editOriginal != null;
        AutomationProperties.SetName(play, "Enregistrer et utiliser la survie");
        panel.Children.Add(Ui.Row(play, save, cancel, del));
        return Ui.Card(panel, Ui.Res("J3"));
    }

    private async void Save(CustomSurvival sv, string name, bool use)
    {
        try { await SaveCore(sv, name, use); }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            MainWindow.ShowWarning("La survie n'a pas pu être enregistrée 😕\n\n" + ex.Message);
        }
    }

    private async Task SaveCore(CustomSurvival sv, string name, bool use)
    {
        var studio = Services.Studio!;
        if (name.Length == 0) { MainWindow.ShowWarning("Donnez un nom à la survie."); return; }
        if (studio.State.Survivals.Any(x => x.Name == name && x.Name != _editOriginal)) { MainWindow.ShowWarning($"Une survie s'appelle déjà « {name} »."); return; }
        sv.Name = name;
        int idx = _editOriginal == null ? -1 : studio.State.Survivals.FindIndex(x => x.Name == _editOriginal);
        if (idx >= 0) studio.State.Survivals[idx] = sv.Clone(); else studio.State.Survivals.Add(sv.Clone());
        bool wasActive = _editOriginal != null && studio.State.Settings.Survival?.Name == _editOriginal;
        studio.SaveState();
        _edit = null; _editOriginal = null;
        if (use || wasActive) await UseAsync(sv);
        Build();
    }

    /// <summary>Écrit la survie choisie dans le jeu (null = Survie d'origine), avec les autres réglages inchangés.</summary>
    public static async Task<bool> UseAsync(CustomSurvival? sv)
    {
        var studio = Services.Studio!;
        var s = studio.State.Settings.Clone();
        s.Survival = sv?.Clone();
        bool ok = await MainWindow.Instance.RunBusy(sv == null ? "Retour à la Survie d'origine…" : $"Mise en place de « {sv.Name} »…",
            _ => Task.Run(() => studio.ApplySettings(s)), "🏟️");
        if (ok) MainWindow.Instance.SetStatus(sv == null ? "Survie d'origine remise ✅" : $"Survie « {sv.Name} » prête ✅ : jouez en mode Survie.");
        return ok;
    }
}
