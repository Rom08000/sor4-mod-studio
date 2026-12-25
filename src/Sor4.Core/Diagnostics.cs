using System.Text;
using System.Text.RegularExpressions;

namespace Sor4.Core;

/// <summary>
/// Texte de diagnostic à copier-coller pour signaler un problème : versions, jeu, menu perso, réglages utiles et fin du journal.
/// Ni clé, ni mot de passe ; le dossier de l'utilisateur est remplacé par %USERPROFILE%.
/// </summary>
public static class Diagnostics
{
    public sealed record Input(
        string AppVersion, string? GameFolder, string? GameBuild, bool? SteamCopy, bool? MenuCompatible, bool GameRunning,
        string AiProvider, int Levels, int StoryChapters, bool CustomStoryInGame, IReadOnlyList<string> JournalTail);

    public static string Build(Input i, string? userProfile = null)
    {
        var sb = new StringBuilder();
        sb.AppendLine("📋 Diagnostic SOR4 Mod Studio");
        sb.AppendLine($"• Logiciel : {i.AppVersion} · Windows {Environment.OSVersion.Version}");
        if (i.GameFolder == null) sb.AppendLine("• Jeu : non trouvé");
        else
        {
            sb.AppendLine($"• Jeu : {i.GameFolder} (build {i.GameBuild ?? "inconnu"})" + (i.SteamCopy switch { true => " · jeu Steam", false => " · copie hors Steam", _ => "" }));
            sb.AppendLine("• Menu perso : " + (i.MenuCompatible switch
            {
                true => "version du jeu prise en charge",
                false => "⚠️ version du jeu NON prise en charge (mise à jour Steam ?)",
                _ => "contrôle impossible (fichier illisible)",
            }));
            sb.AppendLine("• Jeu ouvert : " + (i.GameRunning ? "oui" : "non"));
        }
        sb.AppendLine($"• IA de conception : {i.AiProvider}");
        sb.AppendLine($"• Niveaux : {i.Levels} · histoire perso : {i.StoryChapters} chapitre(s)" + (i.CustomStoryInGame ? ", dans le jeu" : ""));
        sb.AppendLine($"• Fin du journal ({i.JournalTail.Count} lignes) :");
        foreach (var l in i.JournalTail) sb.AppendLine("  " + l);
        return Clean(sb.ToString(), userProfile ?? Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
    }

    /// <summary>Retire le dossier de l'utilisateur et tout ce qui ressemble à une clé.</summary>
    public static string Clean(string text, string? userProfile)
    {
        if (!string.IsNullOrEmpty(userProfile) && userProfile.Length > 3)
            text = Regex.Replace(text, Regex.Escape(userProfile), "%USERPROFILE%", RegexOptions.IgnoreCase);
        text = Regex.Replace(text, @"\b(sk-[A-Za-z0-9_\-]{8,}|gsk_[A-Za-z0-9]{8,}|AIza[A-Za-z0-9_\-]{20,}|ghp_[A-Za-z0-9]{20,}|github_pat_[A-Za-z0-9_]{20,})", "[clé masquée]");
        text = Regex.Replace(text, @"(?i)(bearer\s+|x-api-key[:=]\s*|api[_-]?key[:=]\s*)\S+", "$1[clé masquée]");
        return text;
    }

    /// <summary>Dernières lignes d'un fichier texte (vide si absent).</summary>
    public static IReadOnlyList<string> Tail(string file, int lines)
    {
        try
        {
            if (!File.Exists(file)) return Array.Empty<string>();
            using var fs = new FileStream(file, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
            using var sr = new StreamReader(fs);
            var q = new Queue<string>();
            while (sr.ReadLine() is { } l) { q.Enqueue(l); if (q.Count > lines) q.Dequeue(); }
            return q.ToList();
        }
        catch (Exception) { return Array.Empty<string>(); }
    }
}
