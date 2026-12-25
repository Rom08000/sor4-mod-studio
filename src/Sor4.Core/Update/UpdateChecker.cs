using System.Net.Http.Headers;
using System.Security.Cryptography;
using System.Text.Json;

namespace Sor4.Core.Update;

/// <summary>Une version plus récente publiée sur GitHub.</summary>
public sealed record UpdateInfo(Version Version, string Tag, string DownloadUrl, long Size, string? Sha256, string PageUrl, string Notes);

/// <summary>
/// Vérifie les versions publiées sur GitHub (dépôt public, sans clé) et remplace l'exe en place.
/// Les préversions comptent : toutes les versions actuelles en sont.
/// </summary>
public sealed class UpdateChecker
{
    public const string Repo = "Romain08000/sor4-mod-studio";
    public const string AssetName = "SOR4ModStudio.exe";
    public const string ReleasesPage = "https://github.com/" + Repo + "/releases";

    private readonly HttpClient _http;

    public UpdateChecker(HttpClient? http = null, string? currentVersion = null)
    {
        _http = http ?? new HttpClient { Timeout = TimeSpan.FromMinutes(10) };
        if (_http.DefaultRequestHeaders.UserAgent.Count == 0)
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SOR4ModStudio", currentVersion ?? "0"));
    }

    /// <summary>« v0.1.2 », « 0.1.2+abc » ou « 0.1.2-beta » → 0.1.2 ; null si illisible.</summary>
    public static Version? ParseVersion(string? text)
    {
        if (string.IsNullOrWhiteSpace(text)) return null;
        var t = text.Trim().TrimStart('v', 'V');
        int cut = t.IndexOfAny(new[] { '+', '-', ' ' });
        if (cut >= 0) t = t[..cut];
        if (!Version.TryParse(t, out var v)) return null;
        return new Version(v.Major, v.Minor, Math.Max(v.Build, 0));
    }

    /// <summary>Choisit, dans la réponse JSON de GitHub, la version la plus haute qui dépasse <paramref name="current"/> et contient l'exe.</summary>
    public static UpdateInfo? Pick(string releasesJson, Version current)
    {
        using var doc = JsonDocument.Parse(releasesJson);
        if (doc.RootElement.ValueKind != JsonValueKind.Array) return null;
        UpdateInfo? best = null;
        var newer = new List<(Version V, string Body)>();
        foreach (var r in doc.RootElement.EnumerateArray())
        {
            if (r.TryGetProperty("draft", out var d) && d.ValueKind == JsonValueKind.True) continue;
            string tag = r.TryGetProperty("tag_name", out var tg) ? tg.GetString() ?? "" : "";
            var v = ParseVersion(tag);
            if (v != null && v > current) newer.Add((v, r.TryGetProperty("body", out var nb) ? nb.GetString() ?? "" : ""));
            if (v == null || v <= current || (best != null && v <= best.Version)) continue;
            if (!r.TryGetProperty("assets", out var assets) || assets.ValueKind != JsonValueKind.Array) continue;
            foreach (var a in assets.EnumerateArray())
            {
                if (!string.Equals(a.GetProperty("name").GetString(), AssetName, StringComparison.OrdinalIgnoreCase)) continue;
                string? sha = null;
                if (a.TryGetProperty("digest", out var dg) && dg.GetString() is { } ds && ds.StartsWith("sha256:", StringComparison.OrdinalIgnoreCase))
                    sha = ds[7..].ToLowerInvariant();
                best = new UpdateInfo(v, tag,
                    a.GetProperty("browser_download_url").GetString() ?? "",
                    a.TryGetProperty("size", out var sz) ? sz.GetInt64() : 0,
                    sha,
                    r.TryGetProperty("html_url", out var h) ? h.GetString() ?? ReleasesPage : ReleasesPage,
                    r.TryGetProperty("body", out var b) ? b.GetString() ?? "" : "");
                break;
            }
        }
        // Notes de toutes les versions sautées, de la plus récente à la plus ancienne (extraits du CHANGELOG publiés).
        if (best != null && newer.Count > 1)
            best = best with { Notes = string.Join("\n\n", newer.Where(n => n.V <= best.Version).OrderByDescending(n => n.V)
                .Select(n => $"## {n.V}\n{n.Body.Trim()}")) };
        return best;
    }

    /// <summary>
    /// Notes de version (Markdown du CHANGELOG) en lignes lisibles pour la bulle ⓘ : titres, puces « • », sans ** ni liens.
    /// </summary>
    public static List<(string Text, bool Title)> ReadableNotes(string markdown)
    {
        var lines = new List<(string, bool)>();
        foreach (var raw in markdown.Replace("\r", "").Split('\n'))
        {
            string l = raw.Trim();
            if (l.Length == 0) continue;
            bool title = l.StartsWith('#');
            l = l.TrimStart('#').Trim();
            if (l.StartsWith("- ") || l.StartsWith("* ")) l = "• " + l[2..];
            l = System.Text.RegularExpressions.Regex.Replace(l, @"\[([^\]]+)\]\([^)]*\)", "$1").Replace("**", "").Replace("`", "");
            lines.Add((l, title));
        }
        return lines;
    }

    /// <summary>Interroge GitHub ; null si aucune version plus récente (ou pas de réseau : l'appli ne doit jamais bloquer pour ça).</summary>
    public async Task<UpdateInfo?> CheckAsync(Version current, CancellationToken ct = default)
    {
        using var req = new HttpRequestMessage(HttpMethod.Get, $"https://api.github.com/repos/{Repo}/releases?per_page=20");
        req.Headers.Accept.ParseAdd("application/vnd.github+json");
        using var res = await _http.SendAsync(req, ct).ConfigureAwait(false);
        res.EnsureSuccessStatusCode();
        return Pick(await res.Content.ReadAsStringAsync(ct).ConfigureAwait(false), current);
    }

    /// <summary>Télécharge l'exe et vérifie sa taille et son empreinte SHA-256 publiées par GitHub.</summary>
    public async Task DownloadAsync(UpdateInfo info, string destination, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        string tmp = destination + ".part";
        using (var res = await _http.GetAsync(info.DownloadUrl, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
        {
            res.EnsureSuccessStatusCode();
            long total = res.Content.Headers.ContentLength ?? info.Size;
            await using var src = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await using var dst = File.Create(tmp);
            var buf = new byte[1 << 16];
            long done = 0;
            int n;
            while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
                done += n;
                if (total > 0) progress?.Report((double)done / total);
            }
        }
        Verify(tmp, info);
        File.Move(tmp, destination, overwrite: true);
    }

    /// <summary>Refuse un fichier dont la taille ou l'empreinte ne correspond pas à la publication.</summary>
    public static void Verify(string path, UpdateInfo info)
    {
        long len = new FileInfo(path).Length;
        if (info.Size > 0 && len != info.Size)
        {
            File.Delete(path);
            throw new InvalidDataException($"Téléchargement incomplet ({len} octets au lieu de {info.Size}). Réessayez plus tard.");
        }
        if (info.Sha256 != null)
        {
            string sha;
            using (var fs = File.OpenRead(path)) sha = Convert.ToHexString(SHA256.HashData(fs)).ToLowerInvariant();
            if (sha != info.Sha256)
            {
                File.Delete(path);
                throw new InvalidDataException("Le fichier téléchargé ne correspond pas à celui publié (empreinte différente). Rien n'a été remplacé.");
            }
        }
    }

    /// <summary>
    /// Remplace l'exe en cours d'exécution : Windows interdit de l'écraser mais permet de le renommer.
    /// L'ancien devient « .old » (supprimé au prochain démarrage) ; en cas d'échec, il est remis en place.
    /// </summary>
    public static void SwapExecutable(string currentExe, string newExe)
    {
        string old = currentExe + ".old";
        if (File.Exists(old)) File.Delete(old);
        File.Move(currentExe, old);
        try { File.Move(newExe, currentExe); }
        catch { File.Move(old, currentExe); throw; }
    }

    /// <summary>Supprime l'ancien exe laissé par une mise à jour précédente (silencieux s'il est encore verrouillé).</summary>
    public static void CleanupOld(string currentExe)
    {
        try { var old = currentExe + ".old"; if (File.Exists(old)) File.Delete(old); } catch (IOException) { } catch (UnauthorizedAccessException) { }
    }
}
