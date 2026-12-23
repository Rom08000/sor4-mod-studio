using System.Runtime.CompilerServices;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;

namespace Sor4.App;

/// <summary>
/// Rien ne dépasse du cadre :
/// - les champs à largeur fixe (listes déroulantes, zones de texte, curseurs) gardent leur largeur s'il y a la place, et rétrécissent sinon ;
/// - le texte des cases à cocher et des boutons radio passe à la ligne.
/// </summary>
public static class Fit
{
    private static readonly ConditionalWeakTable<FrameworkElement, object> Done = new();

    public static void Register()
    {
        foreach (var t in new[] { typeof(ComboBox), typeof(TextBox), typeof(PasswordBox), typeof(Slider) })
            EventManager.RegisterClassHandler(t, FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((s, e) => OnLoaded(s, e)));
        foreach (var t in new[] { typeof(CheckBox), typeof(RadioButton) })
            EventManager.RegisterClassHandler(t, FrameworkElement.SizeChangedEvent, new SizeChangedEventHandler((s, e) => OnToggleLoaded(s, e)));
        // (Loaded ne convient pas : WPF ne l'envoie qu'aux éléments qui ont leur propre abonné.)
    }

    private static void OnToggleLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not ToggleButton b || b.Content is not string text) return;
        if (b is RadioButton && (b.Style == Ui.Style("Nav") || b.Style == Ui.Style("Onglet") || b.Style == Ui.Style("Ligne"))) return;   // menus, onglets, listes
        b.Dispatcher.BeginInvoke(() => { if (b.Content is string t) b.Content = new TextBlock { Text = t, TextWrapping = TextWrapping.Wrap }; });
    }

    private static void OnLoaded(object sender, RoutedEventArgs e)
    {
        if (sender is not FrameworkElement el || double.IsNaN(el.Width) || Done.TryGetValue(el, out _)) return;
        Done.Add(el, true);
        double w = el.Width;
        if (el.Parent is WrapPanel wp)
        {
            // Dans une rangée : la largeur suit la place disponible (sans dépasser la largeur prévue).
            void Clamp()
            {
                if (wp.ActualWidth <= 0) return;
                double room = wp.ActualWidth - el.Margin.Left - el.Margin.Right - 2;
                el.Width = Math.Max(80, Math.Min(w, room));
            }
            wp.SizeChanged += (_, _) => Clamp();
            Clamp();
            return;
        }
        if (el.Parent is not StackPanel { Orientation: Orientation.Vertical } sp) return;
        el.Dispatcher.BeginInvoke(() =>
        {
            int i = sp.Children.IndexOf(el);
            if (i < 0) return;
            sp.Children.RemoveAt(i);
            var g = new Grid { Margin = el.Margin, HorizontalAlignment = HorizontalAlignment.Stretch };
            g.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star), MaxWidth = w });
            el.Margin = new Thickness(0);
            el.Width = double.NaN;
            el.HorizontalAlignment = HorizontalAlignment.Stretch;
            g.Children.Add(el);
            sp.Children.Insert(i, g);
        });
    }
}
