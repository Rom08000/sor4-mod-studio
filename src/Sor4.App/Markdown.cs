using System.IO;
using System.Text.RegularExpressions;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Documents;
using System.Windows.Media;
using System.Windows.Media.Imaging;

namespace Sor4.App;

/// <summary>
/// Petit lecteur Markdown pour le manuel intégré : titres (et sommaire), listes, citations, tableaux simples,
/// gras, code et images (captures intégrées à l'exe sous « images/… »).
/// </summary>
public static partial class Markdown
{
    public static IEnumerable<Block> Render(string md, Panel toc, FlowDocumentScrollViewer viewer)
    {
        List? list = null;
        foreach (var raw in md.Replace("\r", "").Split('\n'))
        {
            string line = raw.TrimEnd();
            if (line.Length == 0) { list = null; continue; }
            if (line.StartsWith("<")) continue;   // HTML (bannière du README) : ignoré
            var img = ImageRx().Match(line);
            if (img.Success)
            {
                list = null;
                if (Picture(img.Groups[2].Value) is { } b) yield return b;
                continue;
            }
            var h = HeadingRx().Match(line);
            if (h.Success)
            {
                list = null;
                int lvl = h.Groups[1].Value.Length;
                var p = new Paragraph { FontWeight = FontWeights.Bold, Margin = new Thickness(0, lvl == 1 ? 0 : 14, 0, 4),
                                        FontSize = lvl switch { 1 => 22, 2 => 17, _ => 14.5 }, Foreground = lvl <= 2 ? Ui.Res("Orange") : Ui.Res("Texte") };
                Inlines(p.Inlines, h.Groups[2].Value);
                if (lvl == 2 || lvl == 3)
                {
                    var target = p;
                    var link = new Button { Style = Ui.Style("Lien"), HorizontalAlignment = HorizontalAlignment.Stretch, HorizontalContentAlignment = HorizontalAlignment.Left,
                                            Margin = new Thickness(lvl == 3 ? 12 : 0, 1, 0, 1),
                                            Content = new TextBlock { Text = Plain(h.Groups[2].Value), TextWrapping = TextWrapping.Wrap, FontSize = lvl == 2 ? 12.5 : 11.5,
                                                                      FontWeight = lvl == 2 ? FontWeights.SemiBold : FontWeights.Normal } };
                    link.Click += (_, _) => target.BringIntoView();
                    toc.Children.Add(link);
                }
                yield return p;
                continue;
            }
            var li = ListRx().Match(line);
            if (li.Success)
            {
                bool numbered = char.IsDigit(li.Groups[2].Value[0]);
                if (list == null)
                {
                    list = new List { MarkerStyle = numbered ? TextMarkerStyle.Decimal : TextMarkerStyle.Disc, Margin = new Thickness(0, 2, 0, 6), Padding = new Thickness(22, 0, 0, 0) };
                    yield return list;
                }
                var p = new Paragraph { Margin = new Thickness(0, 1, 0, 1) };
                Inlines(p.Inlines, li.Groups[3].Value);
                list.ListItems.Add(new ListItem(p));
                continue;
            }
            list = null;
            if (line.StartsWith('|'))
            {
                if (SepRx().IsMatch(line)) continue;
                var cells = line.Trim('|').Split('|').Select(c => c.Trim()).Where(c => c.Length > 0).ToArray();
                var row = new Paragraph { Margin = new Thickness(0, 1, 0, 1) };
                for (int i = 0; i < cells.Length; i++)
                {
                    if (i > 0) row.Inlines.Add(new Run("  ·  ") { Foreground = Ui.Res("Texte2") });
                    if (ImageRx().Match(cells[i]) is { Success: true }) continue;
                    Inlines(row.Inlines, cells[i]);
                }
                if (row.Inlines.Count > 0) yield return row;
                continue;
            }
            if (line.StartsWith('>'))
            {
                var q = new Paragraph { Margin = new Thickness(0, 4, 0, 6), Padding = new Thickness(10, 6, 10, 6), Background = Ui.Res("Panneau2"),
                                        BorderBrush = Ui.Res("Violet"), BorderThickness = new Thickness(3, 0, 0, 0) };
                Inlines(q.Inlines, line.TrimStart('>', ' ').Replace("[!WARNING]", "⚠️").Replace("[!NOTE]", "ℹ️").Replace("[!TIP]", "💡"));
                yield return q;
                continue;
            }
            if (line.StartsWith("---")) continue;
            var para = new Paragraph { Margin = new Thickness(0, 2, 0, 6) };
            Inlines(para.Inlines, line);
            yield return para;
        }
    }

    private static Block? Picture(string path)
    {
        string name = "images/" + Path.GetFileName(path);
        try
        {
            using var s = typeof(Markdown).Assembly.GetManifestResourceStream(name);
            if (s == null) return null;
            var bmp = new BitmapImage();
            bmp.BeginInit(); bmp.CacheOption = BitmapCacheOption.OnLoad; bmp.StreamSource = s; bmp.EndInit(); bmp.Freeze();
            var image = new Image { Source = bmp, MaxWidth = 760, Stretch = Stretch.Uniform, HorizontalAlignment = HorizontalAlignment.Left };
            var frame = new Border { Child = image, BorderBrush = Ui.Res("Violet"), BorderThickness = new Thickness(1), CornerRadius = new CornerRadius(6),
                                     HorizontalAlignment = HorizontalAlignment.Left, Margin = new Thickness(0, 4, 0, 10) };
            return new BlockUIContainer(frame);
        }
        catch { return null; }
    }

    private static string Plain(string s) => InlineRx().Replace(s, m => m.Groups["b"].Success ? m.Groups["b"].Value : m.Groups["c"].Success ? m.Groups["c"].Value : m.Groups["i"].Success ? m.Groups["i"].Value : m.Groups["t"].Value);

    private static void Inlines(InlineCollection into, string s)
    {
        int at = 0;
        foreach (Match m in InlineRx().Matches(s))
        {
            if (m.Index > at) into.Add(new Run(s[at..m.Index]));
            if (m.Groups["b"].Success) into.Add(new Bold(new Run(m.Groups["b"].Value)) { Foreground = Ui.Res("Texte") });
            else if (m.Groups["c"].Success) into.Add(new Run(m.Groups["c"].Value) { FontFamily = new FontFamily("Consolas"), Background = Ui.Res("Panneau2") });
            else if (m.Groups["i"].Success) into.Add(new Italic(new Run(m.Groups["i"].Value)) { Foreground = Ui.Res("Texte2") });
            else into.Add(new Run(m.Groups["t"].Value) { Foreground = Ui.Res("Violet") });
            at = m.Index + m.Length;
        }
        if (at < s.Length) into.Add(new Run(s[at..]));
    }

    [GeneratedRegex(@"^!\[([^\]]*)\]\(([^)]+)\)")] private static partial Regex ImageRx();
    [GeneratedRegex(@"^(#{1,4})\s+(.*)$")] private static partial Regex HeadingRx();
    [GeneratedRegex(@"^(\s*)([-*]|\d+\.)\s+(.*)$")] private static partial Regex ListRx();
    [GeneratedRegex(@"^\|[\s:|-]+\|$")] private static partial Regex SepRx();
    [GeneratedRegex(@"\*\*(?<b>.+?)\*\*|`(?<c>[^`]+)`|\[(?<t>[^\]]+)\]\([^)]+\)|(?<![\w*])\*(?<i>[^*\s][^*]*?)\*(?![\w*])")] private static partial Regex InlineRx();
}
