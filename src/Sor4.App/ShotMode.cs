using System.IO;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sor4.App;

/// <summary>Page qui sait se mettre dans un état précis pour une capture (onglet, élément sélectionné…).</summary>
public interface IShotStep
{
    Task ShotAsync(string action);
}

/// <summary>
/// Mode capture (développement, manuel, README) : SOR4MS_SHOTS=dossier et SOR4MS_SHOTSTEPS="accueil;niveaux@0;…".
/// La fenêtre s'ouvre hors écran sans prendre le focus, chaque page est photographiée (fenêtre + page entière), puis l'appli se ferme.
/// </summary>
public partial class MainWindow
{
    internal static readonly string? ShotDir = Environment.GetEnvironmentVariable("SOR4MS_SHOTS") is { Length: > 0 } d ? d : null;

    private void PrepareShotMode()
    {
        WindowStartupLocation = WindowStartupLocation.Manual;
        Left = -32000; Top = 0; ShowActivated = false; ShowInTaskbar = false;
        // Sans écran réel (session de service), Windows limite la fenêtre à 1024 px : on lève la limite pour garder 1240 × 820.
        SourceInitialized += (_, _) =>
        {
            var src = System.Windows.Interop.HwndSource.FromHwnd(new System.Windows.Interop.WindowInteropHelper(this).Handle);
            src?.AddHook((IntPtr h, int msg, IntPtr w, IntPtr l, ref bool handled) =>
            {
                if (msg == 0x0024)   // WM_GETMINMAXINFO
                {
                    var mmi = System.Runtime.InteropServices.Marshal.PtrToStructure<MinMaxInfo>(l);
                    mmi.MaxTrackX = mmi.MaxSizeX = 4000; mmi.MaxTrackY = mmi.MaxSizeY = 4000;
                    System.Runtime.InteropServices.Marshal.StructureToPtr(mmi, l, false);
                    handled = true;
                }
                return IntPtr.Zero;
            });
            Width = 1240; Height = 820;
        };
    }

    [System.Runtime.InteropServices.StructLayout(System.Runtime.InteropServices.LayoutKind.Sequential)]
    private struct MinMaxInfo
    {
        public int ResX, ResY, MaxSizeX, MaxSizeY, MaxPosX, MaxPosY, MinTrackX, MinTrackY, MaxTrackX, MaxTrackY;
    }

    private async Task ShotTourAsync()
    {
        Directory.CreateDirectory(ShotDir!);
        // La fenêtre de la session de service est limitée à 1024 px : on donne au contenu la taille normale de la fenêtre.
        // On détache donc le contenu de la fenêtre et on le met en page nous-mêmes, à la taille normale (1240 × 820).
        var rootEl = (FrameworkElement)Content;
        Content = null;
        var host = new Border { Background = (Brush)FindResource("Fond"), Child = rootEl, Width = 1224, Height = 781 };
        System.Windows.Documents.TextElement.SetForeground(host, Foreground);
        System.Windows.Documents.TextElement.SetFontFamily(host, FontFamily);
        System.Windows.Documents.TextElement.SetFontSize(host, FontSize);
        void Layout() { host.Measure(new Size(1224, 781)); host.Arrange(new Rect(0, 0, 1224, 781)); host.UpdateLayout(); }
        string steps = Environment.GetEnvironmentVariable("SOR4MS_SHOTSTEPS") is { Length: > 0 } s ? s
            : "accueil;demarrage;assistant;mods;joueurs;personnages;niveaux;histoires;survie;reglages;aide";
        var clipped = new List<string>();
        foreach (var raw in steps.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
        {
            try
            {
                var parts = raw.Split('@', 2);
                string name = raw.Replace('@', '_').Replace(':', '-');
                var tp = parts[0].Split(':', 2);
                string tag = tp[0];
                if (!_factories.ContainsKey(tag)) { Services.Log("Capture : page inconnue " + tag); continue; }
                if (tp.Length > 1 && int.TryParse(tp[1], out int tab)) Ui.SelectTab(tag, tab);
                _pages.Remove(tag);
                Navigate(tag);
                for (int k = 0; k < 10; k++) { Layout(); await Task.Delay(250); }
                if (parts.Length > 1 && PageHost.Content is IShotStep st) { await st.ShotAsync(parts[1]); for (int k = 0; k < 6; k++) { Layout(); await Task.Delay(250); } }
                ((FrameworkElement)PageHost.Content).BeginAnimation(OpacityProperty, null);
                ((FrameworkElement)PageHost.Content).Opacity = 1;
                Layout(); Layout();
                Save(host, Path.Combine(ShotDir!, name + ".png"));
                foreach (var cut in ClippedTexts((DependencyObject)PageHost.Content)) clipped.Add($"{name} : texte coupé « {cut} »");
                Layout();
                if (FindScroll((DependencyObject)PageHost.Content) is { Content: FrameworkElement inner } sv)
                {
                    inner.Measure(new Size(sv.ActualWidth, double.PositiveInfinity));
                    var full = new Border { Background = (Brush)FindResource("Fond"), Width = sv.ActualWidth };
                    var vb = new VisualBrush(inner) { Stretch = Stretch.None, AlignmentX = AlignmentX.Left, AlignmentY = AlignmentY.Top, ViewboxUnits = BrushMappingMode.Absolute, Viewbox = new Rect(0, 0, sv.ActualWidth, inner.DesiredSize.Height), ViewportUnits = BrushMappingMode.Absolute, Viewport = new Rect(0, 0, sv.ActualWidth, inner.DesiredSize.Height) };
                    SaveBrush(vb, (int)sv.ActualWidth, (int)Math.Min(inner.ActualHeight, 12000), Path.Combine(ShotDir!, name + "_full.png"));
                }
            }
            catch (Exception ex) { Services.Log("Capture " + raw + " : " + ex); }
        }
        // Contrôle automatique : textes sur une ligne plus larges que leur place (bouton au texte coupé…).
        File.WriteAllLines(Path.Combine(ShotDir!, "controle.txt"),
            clipped.Count == 0 ? new[] { "Aucun texte coupé." } : clipped.Distinct().ToArray());
        Application.Current.Shutdown();
    }

    /// <summary>Textes visibles sur une seule ligne, sans « … », plus larges que la place qu'ils ont.</summary>
    private static IEnumerable<string> ClippedTexts(DependencyObject root)
    {
        var found = new List<string>();
        void Walk(DependencyObject o)
        {
            if (o is TextBlock tb && tb.IsVisible && tb.ActualWidth > 0 && tb.TextWrapping == TextWrapping.NoWrap && tb.TextTrimming == TextTrimming.None
                && !string.IsNullOrWhiteSpace(tb.Text))
            {
                var ft = new FormattedText(tb.Text, System.Globalization.CultureInfo.CurrentUICulture, tb.FlowDirection,
                    new Typeface(tb.FontFamily, tb.FontStyle, tb.FontWeight, tb.FontStretch), tb.FontSize, Brushes.Black, 1.0);
                // Place réellement visible : celle du parent qui le contient (bouton, cellule), moins les marges.
                double room = tb.ActualWidth;
                if (VisualTreeHelper.GetParent(tb) is FrameworkElement p && p.ActualWidth > 0) room = Math.Min(room, p.ActualWidth);
                if (ft.WidthIncludingTrailingWhitespace > room + 2) found.Add(tb.Text.Length > 60 ? tb.Text[..60] + "…" : tb.Text);
            }
            for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++) Walk(VisualTreeHelper.GetChild(o, i));
        }
        Walk(root);
        return found;
    }

    private static ScrollViewer? FindScroll(DependencyObject o)
    {
        if (o is ScrollViewer sv) return sv;
        for (int i = 0; i < VisualTreeHelper.GetChildrenCount(o); i++)
            if (FindScroll(VisualTreeHelper.GetChild(o, i)) is { } f) return f;
        return null;
    }

    private static void Save(FrameworkElement e, string file)
    {
        var rtb = new RenderTargetBitmap((int)e.ActualWidth, (int)e.ActualHeight, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(e);
        Write(rtb, file);
    }

    private void SaveBrush(Brush b, int w, int h, string file)
    {
        if (w <= 0 || h <= 0) return;
        var dv = new DrawingVisual();
        using (var dc = dv.RenderOpen())
        {
            dc.DrawRectangle((Brush)FindResource("Fond"), null, new Rect(0, 0, w, h));
            dc.DrawRectangle(b, null, new Rect(0, 0, w, h));
        }
        var rtb = new RenderTargetBitmap(w, h, 96, 96, PixelFormats.Pbgra32);
        rtb.Render(dv);
        Write(rtb, file);
    }

    private static void Write(BitmapSource bmp, string file)
    {
        var enc = new PngBitmapEncoder();
        enc.Frames.Add(BitmapFrame.Create(bmp));
        using var fs = File.Create(file);
        enc.Save(fs);
    }
}
