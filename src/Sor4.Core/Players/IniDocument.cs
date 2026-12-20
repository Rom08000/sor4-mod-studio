using System.Text;

namespace Sor4.Core.Players;

/// <summary>
/// Fichier INI édité en conservant tout le reste à l'identique : commentaires, ordre, espaces,
/// fins de ligne (CRLF/LF), BOM et clés inconnues. Seule la ligne d'une clé modifiée change.
/// </summary>
public sealed class IniDocument
{
    private readonly List<string> _lines;
    private readonly List<string> _endings; // fin de ligne propre à chaque ligne ("\r\n", "\n" ou "")
    private readonly string _newline;
    private readonly byte[] _preamble;

    private IniDocument(List<string> lines, List<string> endings, string newline, byte[] preamble)
    {
        _lines = lines;
        _endings = endings;
        _newline = newline;
        _preamble = preamble;
    }

    public static IniDocument Load(string path) => Parse(File.ReadAllBytes(path));

    public static IniDocument Parse(byte[] bytes)
    {
        byte[] preamble = Array.Empty<byte>();
        int offset = 0;
        if (bytes.Length >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF)
        {
            preamble = new byte[] { 0xEF, 0xBB, 0xBF };
            offset = 3;
        }
        string text = Encoding.UTF8.GetString(bytes, offset, bytes.Length - offset);
        var lines = new List<string>();
        var endings = new List<string>();
        int start = 0;
        while (start < text.Length)
        {
            int nl = text.IndexOf('\n', start);
            if (nl < 0) { lines.Add(text[start..]); endings.Add(""); break; }
            bool cr = nl > start && text[nl - 1] == '\r';
            lines.Add(text[start..(cr ? nl - 1 : nl)]);
            endings.Add(cr ? "\r\n" : "\n");
            start = nl + 1;
        }
        string dominant = endings.Count(e => e == "\r\n") >= endings.Count(e => e == "\n") && endings.Any(e => e == "\r\n") ? "\r\n"
            : endings.Any(e => e == "\n") ? "\n" : "\r\n";
        return new IniDocument(lines, endings, dominant, preamble);
    }

    public byte[] ToBytes()
    {
        var sb = new StringBuilder();
        for (int i = 0; i < _lines.Count; i++) sb.Append(_lines[i]).Append(_endings[i]);
        return _preamble.Concat(Encoding.UTF8.GetBytes(sb.ToString())).ToArray();
    }

    public void Save(string path)
    {
        string tmp = path + Game.AtomicFile.TempSuffix;
        File.WriteAllBytes(tmp, ToBytes());
        File.Move(tmp, path, overwrite: true);
    }

    private void InsertLine(int index, string text)
    {
        // La ligne précédente doit se terminer par un saut de ligne.
        if (index > 0 && _endings[index - 1] == "") _endings[index - 1] = _newline;
        _lines.Insert(index, text);
        _endings.Insert(index, _newline);
    }

    public IReadOnlyList<string> Lines => _lines;

    private static bool IsComment(string t) => t.StartsWith(';') || t.StartsWith('#');

    private static string? SectionName(string line)
    {
        string t = line.Trim();
        return t.StartsWith('[') && t.EndsWith(']') ? t[1..^1].Trim() : null;
    }

    /// <summary>Index de la ligne « clé=valeur » dans la section, ou -1.</summary>
    private int FindKey(string section, string key, out int lastLineOfSection)
    {
        lastLineOfSection = -1;
        string? current = null;
        for (int i = 0; i < _lines.Count; i++)
        {
            string line = _lines[i];
            var sec = SectionName(line);
            if (sec != null) { current = sec; if (current.Equals(section, StringComparison.OrdinalIgnoreCase)) lastLineOfSection = i; continue; }
            if (current == null || !current.Equals(section, StringComparison.OrdinalIgnoreCase)) continue;
            string t = line.Trim();
            if (t.Length == 0 || IsComment(t)) continue;
            lastLineOfSection = i;
            int eq = line.IndexOf('=');
            if (eq < 0) continue;
            if (line[..eq].Trim().Equals(key, StringComparison.OrdinalIgnoreCase)) return i;
        }
        return -1;
    }

    public bool HasSection(string section) =>
        _lines.Any(l => SectionName(l)?.Equals(section, StringComparison.OrdinalIgnoreCase) == true);

    public string? Get(string section, string key)
    {
        int i = FindKey(section, key, out _);
        if (i < 0) return null;
        string line = _lines[i];
        string v = line[(line.IndexOf('=') + 1)..];
        return v.Trim();
    }

    public int? GetInt(string section, string key) =>
        int.TryParse(Get(section, key), out int v) ? v : null;

    public bool? GetBool(string section, string key) => GetInt(section, key) is { } v ? v != 0 : null;

    /// <summary>Modifie (ou ajoute en fin de section) la clé. Renvoie vrai si le fichier change.</summary>
    public bool Set(string section, string key, string value)
    {
        int i = FindKey(section, key, out int last);
        if (i >= 0)
        {
            string line = _lines[i];
            int eq = line.IndexOf('=');
            string after = line[(eq + 1)..];
            string lead = after[..(after.Length - after.TrimStart().Length)];
            string trail = after[after.TrimEnd().Length..];
            if (after.Trim() == value) return false;
            _lines[i] = line[..(eq + 1)] + lead + value + trail;
            return true;
        }
        if (last >= 0)
        {
            InsertLine(last + 1, $"{key}={value}");
            return true;
        }
        if (_lines.Count > 0 && _lines[^1].Trim().Length > 0) InsertLine(_lines.Count, "");
        InsertLine(_lines.Count, $"[{section}]");
        InsertLine(_lines.Count, $"{key}={value}");
        return true;
    }

    public bool Set(string section, string key, int value) => Set(section, key, value.ToString(System.Globalization.CultureInfo.InvariantCulture));
    public bool Set(string section, string key, bool value) => Set(section, key, value ? "1" : "0");
}
