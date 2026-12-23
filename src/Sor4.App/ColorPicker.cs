using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Shapes;
using Sor4.Core.Characters;

namespace Sor4.App;

/// <summary>
/// Palette de sélection de couleur : grand carré (intensité / clarté), barre des teintes, code Hex,
/// aperçu, couleurs assorties et couleur au hasard. Tout se fait à la souris ; le code Hex est facultatif.
/// </summary>
public sealed class ColorPicker : Grid
{
    private const double SquareW = 300, SquareH = 190, BarH = 16;
    private readonly Border _hueLayer = new() { Width = SquareW, Height = SquareH };
    private readonly Canvas _square = new() { Width = SquareW, Height = SquareH, Background = Brushes.Transparent, Cursor = Cursors.Cross, ClipToBounds = true };
    private readonly Ellipse _squareThumb = new() { Width = 16, Height = 16, Stroke = Brushes.White, StrokeThickness = 3, IsHitTestVisible = false };
    private readonly Canvas _bar = new() { Width = SquareW, Height = BarH, Cursor = Cursors.Hand };
    private readonly Ellipse _barThumb = new() { Width = 20, Height = 20, Stroke = Brushes.White, StrokeThickness = 3, IsHitTestVisible = false };
    private readonly Ellipse _dot = new() { Width = 22, Height = 22, Margin = new Thickness(0, 0, 8, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBox _hex = new() { Width = 110, FontSize = 15, Padding = new Thickness(6, 3, 6, 3), VerticalAlignment = VerticalAlignment.Center };
    private readonly TextBlock _hexError = new() { Foreground = Brushes.IndianRed, Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
    private readonly Border _preview = new() { Width = 170, Height = 190, CornerRadius = new CornerRadius(14), Margin = new Thickness(18, 0, 0, 0) };
    private readonly TextBlock _previewText = new() { FontSize = 18, FontWeight = FontWeights.Bold, HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
    private readonly StackPanel _harmonies = new() { Margin = new Thickness(0, 12, 0, 0) };
    private readonly Random _rng = new();
    private Hsv _color = new(220, 0.75, 0.85);
    private bool _updating;

    /// <summary>La couleur a changé (souris, code Hex, couleur assortie ou hasard).</summary>
    public event Action<Hsv>? ColorChanged;

    public Hsv Color { get => _color; set => SetColor(value, raise: false); }

    public ColorPicker()
    {
        // Carré : teinte pure, dégradé blanc de gauche à droite, puis noir de haut en bas.
        var square = new Grid { Width = SquareW, Height = SquareH };
        square.Children.Add(_hueLayer);
        square.Children.Add(new Rectangle { Fill = new LinearGradientBrush(Colors.White, Argb(255, 255, 255, 0), 0) });
        square.Children.Add(new Rectangle { Fill = new LinearGradientBrush(Argb(0, 0, 0, 0), Colors.Black, 90) });
        _square.Children.Add(_squareThumb);
        square.Children.Add(_square);
        var squareBorder = new Border { CornerRadius = new CornerRadius(10), ClipToBounds = true, Child = square, Width = SquareW, Height = SquareH,
                                        Clip = new RectangleGeometry(new Rect(0, 0, SquareW, SquareH), 10, 10) };
        Hook(_square, p => SetColor(_color with { S = Math.Clamp(p.X / SquareW, 0, 1), V = 1 - Math.Clamp(p.Y / SquareH, 0, 1) }, raise: true));

        // Barre des teintes.
        var rainbow = new LinearGradientBrush { StartPoint = new Point(0, 0), EndPoint = new Point(1, 0) };
        for (int i = 0; i <= 6; i++) { var (r, g, b) = ColorMath.ToRgb(new Hsv(i * 60 % 360 + (i == 6 ? 359.9 : 0), 1, 1)); rainbow.GradientStops.Add(new GradientStop(System.Windows.Media.Color.FromRgb(r, g, b), i / 6.0)); }
        _bar.Children.Add(new Border { Width = SquareW, Height = BarH, CornerRadius = new CornerRadius(BarH / 2), Background = rainbow });
        _bar.Children.Add(_barThumb);
        Canvas.SetTop(_barThumb, (BarH - 20) / 2);
        Hook(_bar, p => SetColor(_color with { H = Math.Clamp(p.X / SquareW, 0, 0.9999) * 360 }, raise: true));

        // Code Hex.
        _hex.KeyDown += (_, e) => { if (e.Key == Key.Enter) ApplyHex(); };
        _hex.LostFocus += (_, _) => ApplyHex();
        System.Windows.Automation.AutomationProperties.SetName(_hex, "Code de la couleur (Hex)");
        var copy = Ui.Button("📋 Copier", (_, _) => { try { Clipboard.SetText(ColorMath.ToHex(_color)); } catch { } });
        var random = Ui.Button("🎲 Couleur au hasard", (_, _) => SetColor(ColorMath.Random(_rng), raise: true));
        var hexRow = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 12, 0, 0) };
        hexRow.Children.Add(_dot); hexRow.Children.Add(_hex); hexRow.Children.Add(_hexError);

        var left = new StackPanel();
        left.Children.Add(squareBorder);
        left.Children.Add(new Border { Height = 22, Child = _bar, Margin = new Thickness(0, 12, 0, 0), Padding = new Thickness(0, 3, 0, 0) });
        left.Children.Add(hexRow);
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(0, 10, 0, 0) };
        buttons.Children.Add(random); buttons.Children.Add(copy);
        left.Children.Add(buttons);

        _preview.Child = _previewText;
        var top = new StackPanel { Orientation = Orientation.Horizontal };
        top.Children.Add(left); top.Children.Add(_preview);
        var all = new StackPanel();
        all.Children.Add(top);
        all.Children.Add(_harmonies);
        Children.Add(all);
        SetColor(_color, raise: false);
    }

    private static System.Windows.Media.Color Argb(byte r, byte g, byte b, byte a) => System.Windows.Media.Color.FromArgb(a, r, g, b);
    public static System.Windows.Media.Color ToWpf(Hsv c) { var (r, g, b) = ColorMath.ToRgb(c); return System.Windows.Media.Color.FromRgb(r, g, b); }

    private static void Hook(Canvas target, Action<Point> onPoint)
    {
        target.MouseLeftButtonDown += (_, e) => { target.CaptureMouse(); onPoint(e.GetPosition(target)); e.Handled = true; };
        target.MouseMove += (_, e) => { if (target.IsMouseCaptured) onPoint(e.GetPosition(target)); };
        target.MouseLeftButtonUp += (_, _) => target.ReleaseMouseCapture();
    }

    private void ApplyHex()
    {
        if (_updating) return;
        var c = ColorMath.ParseHex(_hex.Text);
        if (c == null) { _hexError.Text = "Code invalide (ex. #9656D6)"; return; }
        _hexError.Text = "";
        if (ColorMath.ToHex(c.Value) != ColorMath.ToHex(_color)) SetColor(c.Value, raise: true);
    }

    private void SetColor(Hsv c, bool raise)
    {
        _color = c;
        _updating = true;
        var wpf = ToWpf(c);
        _hueLayer.Background = new SolidColorBrush(ToWpf(new Hsv(c.H, 1, 1)));
        Canvas.SetLeft(_squareThumb, c.S * SquareW - 8); Canvas.SetTop(_squareThumb, (1 - c.V) * SquareH - 8);
        Canvas.SetLeft(_barThumb, c.H / 360 * SquareW - 10);
        _barThumb.Fill = new SolidColorBrush(ToWpf(new Hsv(c.H, 1, 1)));
        _dot.Fill = _preview.Background = new SolidColorBrush(wpf);
        string hex = ColorMath.ToHex(c);
        if (!_hex.IsKeyboardFocused) _hex.Text = hex;
        _hexError.Text = "";
        _previewText.Text = hex;
        _previewText.Foreground = c.V > 0.6 && c.S < 0.6 || c.V > 0.85 ? Brushes.Black : Brushes.White;
        BuildHarmonies();
        _updating = false;
        if (raise) ColorChanged?.Invoke(c);
    }

    private void BuildHarmonies()
    {
        _harmonies.Children.Clear();
        _harmonies.Children.Add(Ui.Text("Couleurs assorties (cliquez pour l'essayer)", 13, FontWeights.Bold));
        var wrap = new WrapPanel();
        foreach (var (group, colors) in ColorMath.Harmonies(_color))
        {
            var box = new StackPanel { Margin = new Thickness(0, 6, 18, 0) };
            box.Children.Add(Ui.Muted(group));
            var strip = new StackPanel { Orientation = Orientation.Horizontal };
            for (int i = 0; i < colors.Count; i++)
            {
                var col = colors[i];
                var b = new Button
                {
                    Width = 46, Height = 30, Cursor = Cursors.Hand, BorderThickness = new Thickness(0),
                    Background = new SolidColorBrush(ToWpf(col)), ToolTip = ColorMath.ToHex(col),
                    Template = SwatchTemplate(i == 0, i == colors.Count - 1),
                };
                System.Windows.Automation.AutomationProperties.SetName(b, $"{group} {ColorMath.ToHex(col)}");
                b.Click += (_, _) => SetColor(col, raise: true);
                strip.Children.Add(b);
            }
            box.Children.Add(strip);
            wrap.Children.Add(box);
        }
        _harmonies.Children.Add(wrap);
    }

    private static ControlTemplate SwatchTemplate(bool first, bool last)
    {
        var t = new ControlTemplate(typeof(Button));
        var f = new FrameworkElementFactory(typeof(Border));
        f.SetValue(Border.CornerRadiusProperty, new CornerRadius(first ? 8 : 0, last ? 8 : 0, last ? 8 : 0, first ? 8 : 0));
        f.SetBinding(Border.BackgroundProperty, new System.Windows.Data.Binding("Background") { RelativeSource = System.Windows.Data.RelativeSource.TemplatedParent });
        t.VisualTree = f;
        return t;
    }
}
