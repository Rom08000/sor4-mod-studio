using System.Net.Http.Headers;
using System.Text.Json;
using System.Text.RegularExpressions;

namespace Sor4.Core.Catalog;

public enum GameBananaSort
{
    MostDownloaded,
    Newest,
    MostLiked,
}

public sealed record GameBananaModSummary(
    long Id,
    string Name,
    string ProfileUrl,
    string Submitter,
    string Category,
    int LikeCount,
    int ViewCount,
    string? ThumbnailUrl,
    string? Version,
    bool HasContentRatings = false);

public sealed record GameBananaPage(int TotalCount, int Page, IReadOnlyList<GameBananaModSummary> Mods);

public sealed record GameBananaFile(long Id, string FileName, long Size, string DownloadUrl, string Description, string? Md5);

public sealed record GameBananaModDetails(long Id, string Name, string TextHtml, string ProfileUrl, IReadOnlyList<GameBananaFile> Files)
{
    /// <summary>Texte de description sans balises HTML.</summary>
    public string PlainText => GameBananaClient.StripHtml(TextHtml);
}

/// <summary>Client de l'API publique GameBanana (v11, sans clé). Jeu Streets of Rage 4 = 8173.</summary>
public sealed class GameBananaClient
{
    public const int GameId = 8173;
    public const string BaseUrl = "https://gamebanana.com/apiv11";
    private readonly HttpClient _http;

    public GameBananaClient(HttpClient? http = null)
    {
        _http = http ?? new HttpClient();
        if (_http.DefaultRequestHeaders.UserAgent.Count == 0)
            _http.DefaultRequestHeaders.UserAgent.Add(new ProductInfoHeaderValue("SOR4ModStudio", "0.1.0"));
    }

    public static string BuildListUrl(GameBananaSort sort, int page, int perPage, string? search)
    {
        if (!string.IsNullOrWhiteSpace(search))
        {
            // L'index ignore la recherche ; l'API de recherche renvoie 15 résultats par page.
            return $"{BaseUrl}/Util/Search/Results?_sModelName=Mod&_sOrder=best_match&_idGameRow={GameId}" +
                   $"&_sSearchString={Uri.EscapeDataString(search.Trim())}&_nPage={page}";
        }
        string s = sort switch
        {
            GameBananaSort.Newest => "Generic_Newest",
            GameBananaSort.MostLiked => "Generic_MostLiked",
            _ => "Generic_MostDownloaded",
        };
        return $"{BaseUrl}/Mod/Index?_nPerpage={perPage}&_nPage={page}&_aFilters%5BGeneric_Game%5D={GameId}&_sSort={s}";
    }

    public async Task<GameBananaPage> ListAsync(GameBananaSort sort, int page = 1, int perPage = 20, string? search = null, CancellationToken ct = default)
    {
        string json = await _http.GetStringAsync(BuildListUrl(sort, page, perPage, search), ct).ConfigureAwait(false);
        return ParseList(json, page);
    }

    public async Task<GameBananaModDetails> GetDetailsAsync(long id, CancellationToken ct = default)
    {
        string json = await _http.GetStringAsync($"{BaseUrl}/Mod/{id}/ProfilePage", ct).ConfigureAwait(false);
        return ParseDetails(json);
    }

    /// <summary>Télécharge un fichier en signalant la progression (0 à 1, ou -1 si taille inconnue).</summary>
    public async Task DownloadAsync(string url, string destination, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        using var resp = await _http.GetAsync(url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false);
        resp.EnsureSuccessStatusCode();
        long? total = resp.Content.Headers.ContentLength;
        string tmp = destination + ".part";
        await using (var src = await resp.Content.ReadAsStreamAsync(ct).ConfigureAwait(false))
        await using (var dst = new FileStream(tmp, FileMode.Create, FileAccess.Write, FileShare.None))
        {
            var buffer = new byte[81920];
            long read = 0;
            int n;
            while ((n = await src.ReadAsync(buffer, ct).ConfigureAwait(false)) > 0)
            {
                await dst.WriteAsync(buffer.AsMemory(0, n), ct).ConfigureAwait(false);
                read += n;
                progress?.Report(total is > 0 ? (double)read / total.Value : -1);
            }
        }
        File.Move(tmp, destination, overwrite: true);
        progress?.Report(1);
    }

    // ---------- Analyse JSON ----------

    public static GameBananaPage ParseList(string json, int page = 1)
    {
        using var doc = JsonDocument.Parse(json);
        var root = doc.RootElement;
        int total = 0;
        if (root.TryGetProperty("_aMetadata", out var meta) && meta.TryGetProperty("_nRecordCount", out var rc) && rc.ValueKind == JsonValueKind.Number)
            total = rc.GetInt32();
        var mods = new List<GameBananaModSummary>();
        if (root.TryGetProperty("_aRecords", out var recs) && recs.ValueKind == JsonValueKind.Array)
        {
            foreach (var r in recs.EnumerateArray())
            {
                if (Str(r, "_sModelName") is { } model && model != "Mod") continue;
                mods.Add(new GameBananaModSummary(
                    Id: Long(r, "_idRow"),
                    Name: Str(r, "_sName") ?? "(sans nom)",
                    ProfileUrl: Str(r, "_sProfileUrl") ?? "",
                    Submitter: r.TryGetProperty("_aSubmitter", out var sub) ? Str(sub, "_sName") ?? "" : "",
                    Category: r.TryGetProperty("_aRootCategory", out var cat) ? Str(cat, "_sName") ?? "" : "",
                    LikeCount: (int)Long(r, "_nLikeCount"),
                    ViewCount: (int)Long(r, "_nViewCount"),
                    ThumbnailUrl: Thumbnail(r),
                    Version: Str(r, "_sVersion"),
                    HasContentRatings: r.TryGetProperty("_bHasContentRatings", out var cr) && cr.ValueKind == JsonValueKind.True));
            }
        }
        return new GameBananaPage(total, page, mods);
    }

    public static GameBananaModDetails ParseDetails(string json)
    {
        using var doc = JsonDocument.Parse(json);
        var r = doc.RootElement;
        var files = new List<GameBananaFile>();
        if (r.TryGetProperty("_aFiles", out var fa) && fa.ValueKind == JsonValueKind.Array)
        {
            foreach (var f in fa.EnumerateArray())
            {
                files.Add(new GameBananaFile(
                    Long(f, "_idRow"),
                    Str(f, "_sFile") ?? "",
                    Long(f, "_nFilesize"),
                    Str(f, "_sDownloadUrl") ?? "",
                    Str(f, "_sDescription") ?? "",
                    Str(f, "_sMd5Checksum")));
            }
        }
        return new GameBananaModDetails(Long(r, "_idRow"), Str(r, "_sName") ?? "", Str(r, "_sText") ?? "", Str(r, "_sProfileUrl") ?? "", files);
    }

    private static string? Thumbnail(JsonElement r)
    {
        if (!r.TryGetProperty("_aPreviewMedia", out var pm) || pm.ValueKind != JsonValueKind.Object) return null;
        if (!pm.TryGetProperty("_aImages", out var imgs) || imgs.ValueKind != JsonValueKind.Array) return null;
        foreach (var img in imgs.EnumerateArray())
        {
            string? baseUrl = Str(img, "_sBaseUrl");
            string? file = Str(img, "_sFile220") ?? Str(img, "_sFile100") ?? Str(img, "_sFile");
            if (baseUrl != null && file != null) return baseUrl.TrimEnd('/') + "/" + file;
        }
        return null;
    }

    private static string? Str(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

    private static long Long(JsonElement e, string name) =>
        e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out long l) ? l : 0;

    public static string StripHtml(string html)
    {
        string s = Regex.Replace(html, @"<\s*br\s*/?>|</p>|</li>|</h\d>", "\n", RegexOptions.IgnoreCase);
        s = Regex.Replace(s, "<[^>]+>", "");
        s = System.Net.WebUtility.HtmlDecode(s);
        s = Regex.Replace(s, @"\n{3,}", "\n\n");
        return s.Trim();
    }
}

/// <summary>Nexus Mods (sans Premium) : ouverture du site ; téléchargement manuel puis import.</summary>
public static class NexusMods
{
    public const string GameUrl = "https://www.nexusmods.com/streetsofrage4";
}
