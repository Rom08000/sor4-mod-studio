using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace Sor4.App;

public enum DialogKind { Info, Warning, Question }

/// <summary>Petite boîte de dialogue au thème de l'appli (remplace les MessageBox Windows blancs).</summary>
public sealed class ThemedDialog : Window
{
    private bool _result;

    private ThemedDialog(string text, DialogKind kind, string? yes, string? no, UIElement? extra)
    {
        Title = "SOR4 Mod Studio";
        Width = 520;
        SizeToContent = SizeToContent.Height;
        ResizeMode = ResizeMode.NoResize;
        WindowStyle = WindowStyle.ToolWindow;
        ShowInTaskbar = false;
        Background = Ui.Res("Fond");
        Foreground = Ui.Res("Texte");
        var owner = MainWindow.Instance;
        if (owner != null && owner.IsLoaded)
        {
            Owner = owner;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;
        }
        else WindowStartupLocation = WindowStartupLocation.CenterScreen;

        // Glyphes Segoe MDL2 Assets / Segoe Fluent Icons : Info E946, Avertissement E7BA, Question E9CE.
        string glyph = kind switch { DialogKind.Warning => "\uE7BA", DialogKind.Question => "\uE9CE", _ => "\uE946" };
        var icon = new TextBlock
        {
            Text = glyph, FontFamily = Ui.IconFont, FontSize = 30, Margin = new Thickness(0, 2, 16, 0),
            Foreground = kind == DialogKind.Warning ? Ui.Res("Orange") : Ui.Res("Violet"), VerticalAlignment = VerticalAlignment.Top,
        };
        var message = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap, FontSize = 14, Foreground = Ui.Res("Texte") };
        var body = new DockPanel();
        DockPanel.SetDock(icon, Dock.Left);
        body.Children.Add(icon);
        var right = Ui.Stack(message);
        if (extra != null) { right.Children.Add(new Border { Height = 10 }); right.Children.Add(extra); }
        body.Children.Add(new ScrollViewer { Content = right, MaxHeight = 460, VerticalScrollBarVisibility = ScrollBarVisibility.Auto });

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right, Margin = new Thickness(0, 18, 0, 0) };
        var ok = Ui.Button(yes ?? "OK", (_, _) => { _result = true; Close(); });
        ok.IsDefault = true;
        buttons.Children.Add(ok);
        if (no != null)
        {
            var cancel = Ui.Button(no, (_, _) => { _result = false; Close(); });
            cancel.IsCancel = true;
            cancel.Margin = new Thickness(0);
            buttons.Children.Add(cancel);
        }
        else
        {
            ok.IsCancel = true;
            ok.Margin = new Thickness(0);
        }
        var root = new DockPanel { Margin = new Thickness(22) };
        DockPanel.SetDock(buttons, Dock.Bottom);
        root.Children.Add(buttons);
        root.Children.Add(body);
        Content = new Border { Background = Ui.Res("Panneau"), BorderBrush = Ui.Res("Violet"), BorderThickness = new Thickness(0, 3, 0, 0), Child = root };
        PreviewKeyDown += (_, e) => { if (e.Key == Key.Escape) { _result = false; Close(); } };
    }

    /// <summary>Affiche le message et attend la réponse (vrai = OK / Oui).</summary>
    public static bool Show(string text, DialogKind kind = DialogKind.Info, string? yes = null, string? no = null, UIElement? extra = null)
    {
        var d = new ThemedDialog(text, kind, yes, no, extra);
        d.ShowDialog();
        return d._result;
    }

    public static bool Ask(string text, string yes = "Oui", string no = "Non", UIElement? extra = null) =>
        Show(text, DialogKind.Question, yes, no, extra);

    /// <summary>Choix dans une liste déroulante ; renvoie null si annulé.</summary>
    public static T? Choose<T>(string text, IEnumerable<(string Label, T Value)> options, T? current = default) where T : class
    {
        var combo = new ComboBox { MinWidth = 420, IsTextSearchEnabled = true };
        foreach (var (label, value) in options)
        {
            var item = new ComboBoxItem { Content = label, Tag = value };
            combo.Items.Add(item);
            if (current != null && Equals(value, current)) combo.SelectedItem = item;
        }
        if (combo.SelectedIndex < 0 && combo.Items.Count > 0) combo.SelectedIndex = 0;
        if (!Show(text, DialogKind.Question, "Valider", "Annuler", combo)) return null;
        return (combo.SelectedItem as ComboBoxItem)?.Tag as T;
    }
}
