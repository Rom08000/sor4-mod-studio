using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;

namespace Sor4.App;

/// <summary>
/// « 📝 Demande envoyée à l'IA » : montre la demande créée automatiquement (grisée, non modifiable),
/// ou laisse l'utilisateur écrire la sienne. La demande personnalisée est enregistrée tout de suite.
/// </summary>
public static class PromptEditor
{
    public static Expander Build(string title, string hint, Func<string> auto, Func<string?> get, Action<string?> set)
    {
        var own = new CheckBox { Content = "✏️ Écrire ma propre demande (sinon : demande créée automatiquement, grisée)", IsChecked = get() != null, Margin = new Thickness(0, 4, 0, 4) };
        var box = new TextBox
        {
            TextWrapping = TextWrapping.Wrap, AcceptsReturn = true, MinHeight = 90, MaxHeight = 220, FontSize = 13,
            VerticalScrollBarVisibility = ScrollBarVisibility.Auto, HorizontalAlignment = HorizontalAlignment.Left, Width = 900,
        };
        AutomationProperties.SetName(box, title);
        AutomationProperties.SetName(own, title + " : personnaliser");
        var reset = Ui.Button("↩️ Reprendre la demande automatique", (_, _) => { set(null); own.IsChecked = false; });
        void Show()
        {
            bool mine = own.IsChecked == true;
            box.IsReadOnly = !mine; box.Opacity = mine ? 1 : 0.55;
            box.Text = mine ? (get() ?? auto()) : auto();
            reset.Visibility = mine ? Visibility.Visible : Visibility.Collapsed;
        }
        own.Checked += (_, _) => { if (get() == null) set(auto()); Show(); };
        own.Unchecked += (_, _) => { set(null); Show(); };
        box.TextChanged += (_, _) => { if (own.IsChecked == true && !box.IsReadOnly) set(box.Text); };
        var exp = new Expander
        {
            Header = "📝 " + title, Margin = new Thickness(0, 6, 0, 4),
            Content = Ui.Stack(Ui.Muted(hint), own, box, Ui.Row(reset)),
        };
        AutomationProperties.SetName(exp, title);
        exp.Expanded += (_, _) => Show();
        Show();
        return exp;
    }
}
