using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;

namespace Sor4.App;

/// <summary>Petites fabriques de contrôles pour garder les pages lisibles.</summary>
public static class Ui
{
    public static Brush Res(string key) => (Brush)Application.Current.Resources[key];
    public static Style Style(string key) => (Style)Application.Current.Resources[key];

    public static TextBlock Title(string text) => new() { Text = text, Style = Style("Titre") };
    public static TextBlock Sub(string text) => new() { Text = text, Style = Style("SousTitre") };
    public static TextBlock Muted(string text) => new() { Text = text, Style = Style("Discret") };

    public static TextBlock Text(string text, double size = 14, FontWeight? weight = null, Brush? color = null)
    {
        var t = new TextBlock { Text = text, FontSize = size, TextWrapping = TextWrapping.Wrap };
        if (weight.HasValue) t.FontWeight = weight.Value;
        if (color != null) t.Foreground = color;
        return t;
    }

    public static Border Card(UIElement child, Brush? accent = null)
    {
        var b = new Border { Style = Style("Carte"), Child = child };
        if (accent != null)
        {
            b.BorderBrush = accent;
            b.BorderThickness = new Thickness(0, 4, 0, 0);
        }
        return b;
    }

    public static StackPanel Stack(params UIElement[] children)
    {
        var s = new StackPanel();
        foreach (var c in children) s.Children.Add(c);
        return s;
    }

    public static StackPanel Row(params UIElement[] children)
    {
        var s = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 8, 0, 0) };
        foreach (var c in children) s.Children.Add(c);
        return s;
    }

    public static Button Button(string text, RoutedEventHandler onClick, bool big = false)
    {
        var b = new Button { Content = text, Style = Style(big ? "GrosBouton" : "Bouton") };
        b.Click += onClick;
        return b;
    }

    /// <summary>Police d'icônes de Windows (Segoe Fluent Icons sur Windows 11, Segoe MDL2 Assets sur Windows 10).</summary>
    public static readonly FontFamily IconFont = new("Segoe Fluent Icons, Segoe MDL2 Assets");

    /// <summary>Glyphes utilisés (Segoe MDL2 Assets).</summary>
    public static class Glyph
    {
        public const string Globe = "\uE774";
        public const string Download = "\uE896";
        public const string Image = "\uEB9F";
    }

    /// <summary>Petit bouton à icône (glyphe de police système, jamais d'emoji : ils s'affichaient en cercle vide).</summary>
    public static Button IconButton(string glyph, string toolTip, RoutedEventHandler onClick)
    {
        var b = new Button
        {
            Content = new TextBlock { Text = glyph, FontFamily = IconFont, FontSize = 16, FontWeight = FontWeights.Normal },
            Style = Style("Bouton"), ToolTip = toolTip, Padding = new Thickness(11, 9, 11, 9),
        };
        System.Windows.Automation.AutomationProperties.SetName(b, toolTip);
        b.Click += onClick;
        return b;
    }

    public static ScrollViewer Scroll(UIElement content) =>
        new() { Content = content, VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalScrollBarVisibility = ScrollBarVisibility.Disabled };

    /// <summary>Écran vide illustré.</summary>
    public static UIElement Empty(string emoji, string text)
    {
        var s = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, Margin = new Thickness(0, 40, 0, 40) };
        s.Children.Add(new TextBlock { Text = emoji, FontSize = 56, HorizontalAlignment = HorizontalAlignment.Center });
        s.Children.Add(new TextBlock
        {
            Text = text, FontSize = 16, Foreground = Res("Texte2"), TextAlignment = TextAlignment.Center,
            TextWrapping = TextWrapping.Wrap, MaxWidth = 520, Margin = new Thickness(0, 10, 0, 0),
        });
        return s;
    }

    public static string Size(long bytes) => bytes switch
    {
        >= 1024 * 1024 => $"{bytes / 1024d / 1024d:0.0} Mo",
        >= 1024 => $"{bytes / 1024d:0} Ko",
        _ => $"{bytes} o",
    };
}
