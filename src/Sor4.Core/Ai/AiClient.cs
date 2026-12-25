using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sor4.Core.Ai;

/// <summary>
/// Réglages de l'intelligence artificielle (gardés dans l'état de l'appli). Les clés n'y sont jamais :
/// l'appli les range à part, chiffrées pour l'utilisateur Windows.
/// </summary>
public sealed class AiSettings
{
    public const string None = "aucune", OpenAi = "openai", Anthropic = "anthropic", Local = "locale", Groq = "groq", Gemini = "gemini";

    /// <summary>Qui dessine les cartes : aucune, openai ou locale.</summary>
    public string ImageProvider { get; set; } = None;
    /// <summary>Qui imagine les niveaux (noms, décors, ennemis) : aucune (le logiciel seul), anthropic, openai ou locale.</summary>
    public string TextProvider { get; set; } = None;
    /// <summary>Adresse de l'IA locale compatible OpenAI (ex. « http://ordinateur:8888 »), saisie par l'utilisateur.</summary>
    public string LocalUrl { get; set; } = "";
    public string LocalTextModel { get; set; } = "";
    /// <summary>Modèle d'images choisi dans la liste de l'IA locale (vide = celui qui est chargé).</summary>
    public string LocalImageModel { get; set; } = "";
    /// <summary>Taille demandée à l'IA locale (multiple de 16).</summary>
    public int LocalWidth { get; set; } = 2048;
    public int LocalHeight { get; set; } = 880;
    /// <summary>Finition haute définition des images de l'IA locale : « tout » (arènes et niveaux), « arenes », ou « jamais ».</summary>
    public string HdFinish { get; set; } = HdAll;
    public const string HdAll = "tout", HdArenas = "arenes", HdNever = "jamais";
    /// <summary>1 = ancienne taille par défaut (1 792 x 768) passée à 2 048 x 880, le plus grand format que l'IA locale peint d'un coup.</summary>
    public int SizeRevision { get; set; }

    /// <summary>Met à jour les réglages écrits par une version précédente (taille par défaut agrandie).</summary>
    public void Upgrade()
    {
        if (SizeRevision >= 1) return;
        if (LocalWidth == 1792 && LocalHeight == 768) { LocalWidth = 2048; LocalHeight = 880; }
        SizeRevision = 1;
    }
    public string OpenAiImageModel { get; set; } = "gpt-image-1";
    public string OpenAiTextModel { get; set; } = "gpt-4.1-mini";
    public string AnthropicModel { get; set; } = "claude-sonnet-4-5";
    /// <summary>Groq et Gemini : offres gratuites (avec limites d'usage), clé gratuite à créer sur leur site.</summary>
    public string GroqModel { get; set; } = "openai/gpt-oss-120b";
    public string GeminiModel { get; set; } = "gemini-2.5-flash";
    /// <summary>Demande personnalisée pour imaginer une histoire (null = créée automatiquement par le logiciel).</summary>
    public string? CustomStoryPrompt { get; set; }
    /// <summary>Style personnalisé ajouté à chaque demande d'image (null = style SOR4 du logiciel).</summary>
    public string? CustomImageStyle { get; set; }
    /// <summary>Nombre d'images IA par carte : 0 = automatique (selon la longueur de la carte), sinon 2 à 12.</summary>
    public int ImagesPerMap { get; set; }

    public AiSettings Clone() => (AiSettings)MemberwiseClone();
}

/// <summary>
/// Modèle d'images que le studio sait charger lui-même dans Unsloth Studio (téléchargé la première fois).
/// <see cref="BaseRepo"/> null : Unsloth Studio choisit les fichiers d'accompagnement.
/// <see cref="Inpaint"/> faux : le modèle ne sait pas repeindre une zone masquée (raccords entre tronçons, finition HD) ;
/// il dessine alors les tronçons entiers, et un modèle qui le sait (9B ou 4B) fait les raccords.
/// <see cref="MinVramGb"/> : mémoire de carte graphique conseillée ; <see cref="DiskGb"/> : place totale sur le disque.
/// </summary>
public sealed record ImageModelPreset(string Repo, string File, string? BaseRepo, string Label, string Hint, bool Inpaint, double MinVramGb, double DiskGb)
{
    public static readonly ImageModelPreset Fast = new("unsloth/FLUX.2-klein-4B-GGUF", "flux-2-klein-4b-Q4_K_M.gguf", "black-forest-labs/FLUX.2-klein-4B",
        "⚡ FLUX.2 klein 4B : rapide", "Arènes et niveaux. Le plus rapide et le plus léger : convient dès 8 Go de carte graphique, mais des décors plus ternes.", true, 8, 10.8);
    public static readonly ImageModelPreset Pretty = new("unsloth/FLUX.2-klein-9B-GGUF", "flux-2-klein-9b-Q5_K_M.gguf", null,
        "✨ FLUX.2 klein 9B : plus beau", "Arènes et niveaux. Décors plus riches et plus propres que le 4B, environ 2 fois plus lent. Sert aussi à raccorder les tronçons dessinés par FLUX.3.", true, 12, 23.6);
    public static readonly ImageModelPreset Best = new("unsloth/flux-3-image-klein-GGUF", "flux-3-image-klein-Q8_0.gguf", null,
        "🌟 FLUX.3 klein : le plus beau", "Le plus beau et le plus fidèle à la consigne : environ 1 minute par image, arènes et niveaux (un niveau = plusieurs tronçons variés). Il ne sait pas repeindre une zone : les raccords entre tronçons sont faits par le 9B (ou le 4B) s'il est sur le PC.", false, 12, 11.7);
    public static readonly IReadOnlyList<ImageModelPreset> All = new[] { Best, Pretty, Fast };
    public static ImageModelPreset? Find(string? repo) => All.FirstOrDefault(p => string.Equals(p.Repo, repo?.Trim(), StringComparison.OrdinalIgnoreCase));
    public string Short => Label.Split(':')[0].Trim();

    /// <summary>
    /// Modèle conseillé selon la carte graphique : 12 Go ou plus ➜ FLUX.3 klein ; 8 à 12 Go ➜ 4B ;
    /// moins de 8 Go ➜ aucun (null). Mémoire inconnue ➜ 4B, le plus sûr.
    /// </summary>
    public static ImageModelPreset? Recommend(double? vramGb) => vramGb switch
    {
        null => Fast,
        >= 11.5 => Best,
        >= 7.5 => Fast,
        _ => null,
    };

    /// <summary>Le modèle tient-il dans cette carte graphique (mémoire inconnue = oui) ?</summary>
    public bool Fits(double? vramGb) => vramGb is not { } v || v + 0.5 >= MinVramGb;
}

/// <summary>Matériel du PC qui fait tourner l'IA locale (Unsloth Studio) ; null si inconnu.</summary>
public sealed record LocalHardware(string? Gpu, double? VramGb, double? DiskFreeGb);

/// <summary>Clés d'accès (jamais enregistrées dans l'état ni dans le dépôt).</summary>
public sealed record AiKeys(string? OpenAi, string? Anthropic, string? Local, string? Groq = null, string? Gemini = null);

/// <summary>Un modèle proposé par l'IA locale. <see cref="Loaded"/> : null = l'IA ne le dit pas.</summary>
public sealed record LocalModel(string Id, string Name, bool IsImage, bool? Loaded);

/// <summary>Résultat de l'interrogation de l'IA locale.</summary>
public sealed record LocalProbe(bool Reachable, string? Error, IReadOnlyList<LocalModel> Models)
{
    public IEnumerable<LocalModel> Images => Models.Where(m => m.IsImage);
    public IEnumerable<LocalModel> Texts => Models.Where(m => !m.IsImage);
    public LocalModel? LoadedImage => Images.FirstOrDefault(m => m.Loaded == true);
}

public sealed class AiException : Exception
{
    public AiException(string message, Exception? inner = null) : base(message, inner) { }
}

/// <summary>Appels aux IA : images (OpenAI ou IA locale) et texte JSON (Anthropic, OpenAI ou IA locale).</summary>
public sealed class AiClient
{
    public const string OpenAiBase = "https://api.openai.com", AnthropicBase = "https://api.anthropic.com",
        GroqBase = "https://api.groq.com/openai", GeminiBase = "https://generativelanguage.googleapis.com/v1beta/openai";
    private readonly HttpClient _http;
    private readonly AiSettings _s;
    private readonly AiKeys _keys;

    public AiClient(HttpClient http, AiSettings settings, AiKeys keys)
    {
        _http = http; _s = settings; _keys = keys;
    }

    public bool CanDraw => _s.ImageProvider switch
    {
        AiSettings.OpenAi => !string.IsNullOrWhiteSpace(_keys.OpenAi),
        AiSettings.Local => LocalBase() != null,
        _ => false,
    };

    public bool CanDesign => _s.TextProvider switch
    {
        AiSettings.OpenAi => !string.IsNullOrWhiteSpace(_keys.OpenAi),
        AiSettings.Anthropic => !string.IsNullOrWhiteSpace(_keys.Anthropic),
        AiSettings.Local => LocalBase() != null,
        AiSettings.Groq => !string.IsNullOrWhiteSpace(_keys.Groq),
        AiSettings.Gemini => !string.IsNullOrWhiteSpace(_keys.Gemini),
        _ => false,
    };

    /// <summary>Taille d'une image demandée (une carte en assemble plusieurs).</summary>
    public (int W, int H) ImageSize => _s.ImageProvider == AiSettings.Local
        ? (Math.Clamp(_s.LocalWidth / 16 * 16, 256, 2048), Math.Clamp(_s.LocalHeight / 16 * 16, 256, 2048))
        : (1536, 1024);

    private string? LocalBase()
    {
        string u = (_s.LocalUrl ?? "").Trim().TrimEnd('/');
        if (u.EndsWith("/v1", StringComparison.OrdinalIgnoreCase)) u = u[..^3];
        return Uri.TryCreate(u, UriKind.Absolute, out var uri) && (uri.Scheme == "http" || uri.Scheme == "https") ? u : null;
    }

    // ---------- IA locale : joignable ? quels modèles ? ----------

    private static readonly string[] ImageHints = { "flux", "sdxl", "stable-diffusion", "diffusion", "z-image", "qwen-image", "hidream", "dall", "gpt-image", "sd3", "sd-", "kandinsky", "pixart", "playground", "chroma", "lumina", "krea", "ideogram", "hunyuanimage" };

    /// <summary>Le modèle est-il un modèle d'images ? (champ « task » s'il existe, sinon d'après son nom.)</summary>
    public static bool LooksLikeImageModel(string id, string? task)
    {
        if (!string.IsNullOrEmpty(task)) return task.Contains("image", StringComparison.OrdinalIgnoreCase) && !task.Contains("image-to-text", StringComparison.OrdinalIgnoreCase);
        string n = id.ToLowerInvariant();
        return ImageHints.Any(n.Contains) && !n.Contains("edit");
    }

    /// <summary>Lit la liste « /v1/models » (format OpenAI, compris par Unsloth Studio, LM Studio, Ollama…).</summary>
    public static List<LocalModel> ParseModels(string json)
    {
        var list = new List<LocalModel>();
        var root = JsonNode.Parse(json);
        var data = root?["data"] as JsonArray ?? root?["models"] as JsonArray;
        if (data == null) return list;
        foreach (var m in data)
        {
            if (m is not JsonObject o) continue;
            string? id = Str(o["id"]) ?? Str(o["name"]) ?? Str(o["model"]);
            if (string.IsNullOrWhiteSpace(id)) continue;
            string name = Str(o["display_name"]) ?? id;
            bool? loaded = o["loaded"] is JsonValue lv && lv.TryGetValue<bool>(out var b) ? b
                : Str(o["status"]?["value"]) is { } st ? st.Equals("loaded", StringComparison.OrdinalIgnoreCase)
                : Str(o["state"]) is { } st2 ? st2.Equals("loaded", StringComparison.OrdinalIgnoreCase) : null;
            if (Str(o["task"]) is { } t && t.Contains("embed", StringComparison.OrdinalIgnoreCase)) continue;
            list.Add(new LocalModel(id, name, LooksLikeImageModel(id, Str(o["task"]) ?? Str(o["type"])), loaded));
        }
        return list.OrderByDescending(m => m.Loaded == true).ThenBy(m => m.Name, StringComparer.OrdinalIgnoreCase).ToList();
    }

    private static string? Str(JsonNode? n) => n is JsonValue v && v.TryGetValue<string>(out var s) ? s : null;

    /// <summary>
    /// Interroge l'IA locale : est-elle joignable, et quels modèles (images, texte) propose-t-elle, chargés ou non ?
    /// Ne lève jamais d'exception : l'erreur est dans le résultat, en clair.
    /// </summary>
    public async Task<LocalProbe> ProbeLocalAsync(CancellationToken ct = default)
    {
        if (LocalBase() is not { } b) return new LocalProbe(false, "Adresse de l'IA locale vide ou invalide (exemple : http://mon-pc:8888).", Array.Empty<LocalModel>());
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(8));
        async Task<(int Code, string Body)> Get(string path)
        {
            using var req = new HttpRequestMessage(HttpMethod.Get, b + path);
            if (!string.IsNullOrWhiteSpace(_keys.Local)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _keys.Local.Trim());
            using var res = await _http.SendAsync(req, cts.Token);
            return ((int)res.StatusCode, await res.Content.ReadAsStringAsync(cts.Token));
        }
        (int code, string body) r;
        try { r = await Get("/v1/models"); }
        catch (HttpRequestException ex) { return new LocalProbe(false, $"Injoignable : {ex.Message}. L'IA locale est-elle lancée, et l'adresse est-elle la bonne ?", Array.Empty<LocalModel>()); }
        catch (OperationCanceledException) when (!ct.IsCancellationRequested) { return new LocalProbe(false, "Pas de réponse en 8 secondes : l'IA locale est-elle lancée, et le pare-feu la laisse-t-il passer ?", Array.Empty<LocalModel>()); }
        if (r.code is 401 or 403) return new LocalProbe(true, "Joignable, mais la clé est refusée : saisissez la clé de l'IA locale ci-dessous.", Array.Empty<LocalModel>());
        if (r.code != 200) return new LocalProbe(true, $"Joignable, mais la liste des modèles est refusée ({r.code}). Est-ce bien un serveur compatible OpenAI ?", Array.Empty<LocalModel>());
        List<LocalModel> models;
        try { models = ParseModels(r.body); }
        catch (JsonException) { return new LocalProbe(true, "Joignable, mais la réponse n'est pas une liste de modèles.", Array.Empty<LocalModel>()); }
        // Unsloth Studio : le modèle d'images chargé (s'il n'est pas déjà marqué). Sans effet sur un autre serveur.
        try
        {
            var st = await Get("/api/inference/images/status");
            if (st.Code == 200 && JsonNode.Parse(st.Body) is JsonObject o && o["loaded"] is JsonValue lv && lv.TryGetValue<bool>(out var loaded) && loaded
                && Str(o["repo_id"]) is { Length: > 0 } repo && !models.Any(m => m.Id == repo && m.Loaded == true))
            {
                models.RemoveAll(m => m.Id == repo);
                models.Insert(0, new LocalModel(repo, repo.Split('/').Last(), true, true));
            }
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException or InvalidOperationException) { }
        return new LocalProbe(true, null, models);
    }

    /// <summary>Vérifie que l'IA qui imagine les niveaux répond (un tout petit appel). Lève AiException sinon.</summary>
    public async Task TestTextAsync(CancellationToken ct = default)
    {
        string json = await DesignAsync("Tu réponds uniquement en JSON.", "Renvoie exactement cet objet JSON : {\"ok\":true}", ct);
        if (!json.Contains("ok", StringComparison.OrdinalIgnoreCase)) throw new AiException("L'IA a répondu, mais pas ce qui était demandé.");
    }

    /// <summary>Modèle d'images conseillé pour une carte graphique de 8 à 12 Go : FLUX.2 klein 4B, quantifié Q4, mémoire équilibrée.</summary>
    public const string RecommendedImageRepo = "unsloth/FLUX.2-klein-4B-GGUF", RecommendedImageFile = "flux-2-klein-4b-Q4_K_M.gguf",
        RecommendedImageBase = "black-forest-labs/FLUX.2-klein-4B";

    /// <summary>
    /// Unsloth Studio : charge (et télécharge la première fois, environ 8 Go) le modèle d'images conseillé,
    /// puis attend qu'il soit prêt. <paramref name="say"/> reçoit l'avancement en clair.
    /// </summary>
    public Task LoadRecommendedImageModelAsync(IProgress<double>? progress, Action<string>? say, CancellationToken ct = default)
        => LoadImageModelAsync(ImageModelPreset.Fast, progress, say, ct);

    /// <summary>Modèle d'images chargé dans Unsloth Studio (dépôt et fichier), ou null si aucun ou si l'IA ne le dit pas.</summary>
    public async Task<(string Repo, string File)?> LoadedImageModelAsync(CancellationToken ct = default)
    {
        string? b = LocalBase(); if (b == null) return null;
        using var req = new HttpRequestMessage(HttpMethod.Get, b + "/api/inference/images/status");
        if (!string.IsNullOrWhiteSpace(_keys.Local)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _keys.Local.Trim());
        try
        {
            using var res = await _http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode || JsonNode.Parse(await res.Content.ReadAsStringAsync(ct)) is not JsonObject s) return null;
            if (s["loaded"] is not JsonValue lv || !lv.TryGetValue<bool>(out var ok) || !ok) return null;
            return (Str(s["repo_id"]) ?? "", Str(s["gguf_filename"]) ?? Str(s["gguf_variant"]) ?? "");
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or TaskCanceledException) { return null; }
    }

    /// <summary>
    /// Avant de dessiner avec l'IA locale : si le modèle choisi est un modèle connu (4B ou 9B) et qu'un autre est chargé,
    /// le charge à sa place. Sans cela, Unsloth Studio dessinerait sans rien dire avec le modèle déjà chargé.
    /// Renvoie vrai si un chargement a eu lieu.
    /// </summary>
    public async Task<bool> EnsureImageModelAsync(Action<string>? say, CancellationToken ct = default, bool needInpaint = false)
    {
        if (_s.ImageProvider != AiSettings.Local || ImageModelPreset.Find(_s.LocalImageModel) is not { } want) return false;
        // Modèle qui ne sait pas prolonger une rue (FLUX.3) : les niveaux passent par le 9B s'il est déjà téléchargé, sinon le 4B.
        if (needInpaint && !want.Inpaint)
        {
            var partner = await DownloadBytesAsync(ImageModelPreset.Pretty, ct) == 0 ? ImageModelPreset.Pretty : ImageModelPreset.Fast;
            say?.Invoke($"ℹ️ {want.Short} ne sait pas prolonger une rue : ce niveau est dessiné avec {partner.Short}.");
            want = partner;
        }
        if (await LoadedImageModelAsync(ct) is { } cur && string.Equals(cur.Repo, want.Repo, StringComparison.OrdinalIgnoreCase)
            && (cur.File.Length == 0 || string.Equals(cur.File, want.File, StringComparison.OrdinalIgnoreCase))) return false;
        say?.Invoke($"🔄 Chargement de {want.Short} dans votre IA locale…");
        await LoadImageModelAsync(want, null, say, ct);
        return true;
    }

    /// <summary>Modèle connu choisi dans les réglages (null : autre modèle, ou IA non locale).</summary>
    public ImageModelPreset? ChosenPreset => _s.ImageProvider == AiSettings.Local ? ImageModelPreset.Find(_s.LocalImageModel) : null;

    /// <summary>
    /// Modèle qui repeint les jonctions des tronçons d'un niveau : le modèle choisi s'il sait repeindre une zone ;
    /// sinon le 9B s'il est déjà sur le PC, ou le 4B. Null si le modèle choisi n'est pas un modèle connu (on garde celui qui est chargé).
    /// </summary>
    public async Task<ImageModelPreset?> SeamModelAsync(CancellationToken ct = default)
    {
        if (ChosenPreset is not { } chosen) return null;
        if (chosen.Inpaint) return chosen;
        if (await DownloadBytesAsync(ImageModelPreset.Pretty, ct) == 0) return ImageModelPreset.Pretty;
        // Ni 9B ni 4B sur le PC : pas de téléchargement imposé en plein travail, les jonctions gardent un simple fondu.
        return await DownloadBytesAsync(ImageModelPreset.Fast, ct) == 0 ? ImageModelPreset.Fast : null;
    }

    /// <summary>Charge ce modèle connu s'il n'est pas déjà chargé. Renvoie vrai si un chargement a eu lieu.</summary>
    public async Task<bool> EnsureLoadedAsync(ImageModelPreset want, Action<string>? say, CancellationToken ct = default)
    {
        if (_s.ImageProvider != AiSettings.Local) return false;
        if (await LoadedImageModelAsync(ct) is { } cur && string.Equals(cur.Repo, want.Repo, StringComparison.OrdinalIgnoreCase)
            && (cur.File.Length == 0 || string.Equals(cur.File, want.File, StringComparison.OrdinalIgnoreCase))) return false;
        say?.Invoke($"🔄 Chargement de {want.Short} dans votre IA locale…");
        await LoadImageModelAsync(want, null, say, ct);
        return true;
    }

    /// <summary>
    /// Le modèle d'images chargé sait-il repeindre une zone masquée ? Faux pour un modèle connu qui ne le sait pas (FLUX.3) ;
    /// vrai sinon (modèle inconnu : on essaie, et la finition s'arrête au premier refus).
    /// </summary>
    public async Task<bool> LoadedCanInpaintAsync(CancellationToken ct = default)
        => _s.ImageProvider != AiSettings.Local || await LoadedImageModelAsync(ct) is not { } cur || ImageModelPreset.Find(cur.Repo) is not { } p || p.Inpaint;

    async Task<JsonObject?> LocalJsonAsync(HttpMethod m, string path, JsonObject? body, CancellationToken ct, int timeoutSec = 30)
    {
        if (LocalBase() is not { } b) return null;
        using var cts = CancellationTokenSource.CreateLinkedTokenSource(ct);
        cts.CancelAfter(TimeSpan.FromSeconds(timeoutSec));
        using var req = new HttpRequestMessage(m, b + path);
        if (!string.IsNullOrWhiteSpace(_keys.Local)) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _keys.Local.Trim());
        if (body != null) req.Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
        try
        {
            using var res = await _http.SendAsync(req, cts.Token);
            if (!res.IsSuccessStatusCode) return null;
            return JsonNode.Parse(await res.Content.ReadAsStringAsync(cts.Token)) as JsonObject;
        }
        catch (Exception ex) when (ex is HttpRequestException or JsonException or OperationCanceledException && !ct.IsCancellationRequested) { return null; }
    }

    static double? Num(JsonNode? n) => n is JsonValue v && v.TryGetValue<double>(out var d) ? d : null;

    /// <summary>Carte graphique et place libre du PC de l'IA locale (Unsloth Studio) ; champs null si l'IA ne le dit pas.</summary>
    public async Task<LocalHardware> HardwareAsync(CancellationToken ct = default)
    {
        var hw = await LocalJsonAsync(HttpMethod.Get, "/api/system/hardware", null, ct, 10);
        var disk = await LocalJsonAsync(HttpMethod.Get, "/api/system/disk", null, ct, 10);
        var gpu = hw?["gpu"] as JsonObject;
        return new LocalHardware(Str(gpu?["gpu_name"]), Num(gpu?["vram_total_gb"]), Num(disk?["free_gb"]));
    }

    /// <summary>Octets qu'il reste à télécharger pour ce modèle (0 = déjà sur le PC) ; null si l'IA ne sait pas le dire.</summary>
    public async Task<long?> DownloadBytesAsync(ImageModelPreset model, CancellationToken ct = default)
    {
        var body = new JsonObject { ["model_path"] = model.Repo, ["gguf_filename"] = model.File };
        if (model.BaseRepo != null) body["base_repo"] = model.BaseRepo;
        var plan = await LocalJsonAsync(HttpMethod.Post, "/api/inference/images/download-plan", body, ct, 60);
        if (plan == null || plan["plan_failed"] is JsonValue f && f.TryGetValue<bool>(out var failed) && failed) return null;
        return Num(plan["total_bytes"]) is { } t ? (long)t : null;
    }

    /// <summary>Charge (et télécharge la première fois) un modèle d'images dans Unsloth Studio, puis attend qu'il soit prêt.</summary>
    public async Task LoadImageModelAsync(ImageModelPreset model, IProgress<double>? progress, Action<string>? say, CancellationToken ct = default)
    {
        string b = LocalBase() ?? throw new AiException("Indiquez d'abord l'adresse de l'IA locale.");
        HttpRequestMessage Req(HttpMethod m, string path, JsonObject? body = null)
        {
            var r = new HttpRequestMessage(m, b + path);
            if (!string.IsNullOrWhiteSpace(_keys.Local)) r.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _keys.Local.Trim());
            if (body != null) r.Content = new StringContent(body.ToJsonString(), System.Text.Encoding.UTF8, "application/json");
            return r;
        }
        var load = new JsonObject
        {
            ["model_path"] = model.Repo, ["gguf_filename"] = model.File, ["model_kind"] = "gguf",
            ["memory_mode"] = "balanced", ["text_encoder_quant"] = "int8",
            ["load_token"] = "sor4ms-" + Guid.NewGuid().ToString("N")[..8],
        };
        if (model.BaseRepo != null) load["base_repo"] = model.BaseRepo;
        string? lastSaid = null;
        void Tell(string t) { if (t != lastSaid) { lastSaid = t; say?.Invoke(t); } }
        Tell("📥 Demande de chargement envoyée à Unsloth Studio…");
        var post = Task.Run(async () =>
        {
            using var req = Req(HttpMethod.Post, "/api/inference/images/load", load);
            using var res = await _http.SendAsync(req, ct);
            string txt = await res.Content.ReadAsStringAsync(ct);
            if (!res.IsSuccessStatusCode)
                throw new AiException((int)res.StatusCode is 401 or 403
                    ? "Unsloth Studio refuse la demande : saisissez sa clé (Réglages ➜ 🤖, « Clé de l'IA locale »)."
                    : $"Unsloth Studio a refusé le chargement ({(int)res.StatusCode}) : {(txt.Length > 300 ? txt[..300] : txt)}");
        }, ct);
        var started = DateTime.UtcNow;
        while (true)
        {
            // La demande de chargement peut répondre avant que le modèle soit prêt : on attend quand même entre deux relevés.
            if (!post.IsCompleted) await Task.WhenAny(post, Task.Delay(2500, ct)); else await Task.Delay(1500, ct);
            if (post.IsFaulted) throw post.Exception!.InnerException!;
            try
            {
                using (var req = Req(HttpMethod.Get, "/api/inference/images/load-progress"))
                using (var res = await _http.SendAsync(req, ct))
                    if (res.IsSuccessStatusCode && JsonNode.Parse(await res.Content.ReadAsStringAsync(ct)) is JsonObject p)
                    {
                        if (Str(p["error"]) is { Length: > 0 } err) throw new AiException("Unsloth Studio : " + err);
                        string phase = Str(p["phase"]) ?? "";
                        double f = p["fraction"] is JsonValue fv && fv.TryGetValue<double>(out var d) ? d : 0;
                        long got = p["bytes_downloaded"] is JsonValue bv && bv.TryGetValue<long>(out var l) ? l : 0;
                        long tot = p["bytes_total"] is JsonValue tv && tv.TryGetValue<long>(out var t) ? t : 0;
                        if (phase == "downloading" && tot > 0) { progress?.Report(f); Tell($"📥 Téléchargement du modèle : {got / 1e9:0.0} Go sur {tot / 1e9:0.0} Go…"); }
                        else if (phase.Length > 0) Tell(phase switch { "finalizing" => "🧩 Mise en place du modèle…", "ready" => "✅ Modèle prêt.", "downloading" => "📥 Vérification des fichiers du modèle…", "loading" => "⏳ Chargement du modèle en mémoire…", _ => "⏳ Chargement du modèle…" });
                    }
                using (var req = Req(HttpMethod.Get, "/api/inference/images/status"))
                using (var res = await _http.SendAsync(req, ct))
                    if (res.IsSuccessStatusCode && JsonNode.Parse(await res.Content.ReadAsStringAsync(ct)) is JsonObject s
                        && s["loaded"] is JsonValue lv && lv.TryGetValue<bool>(out var ok) && ok
                        && string.Equals(Str(s["repo_id"]), model.Repo, StringComparison.OrdinalIgnoreCase)
                        && (Str(s["gguf_filename"]) ?? model.File).Equals(model.File, StringComparison.OrdinalIgnoreCase))
                    { progress?.Report(1); return; }
            }
            catch (Exception ex) when (ex is HttpRequestException or JsonException) { }
            if (DateTime.UtcNow - started > TimeSpan.FromMinutes(90)) throw new AiException("Le chargement dure depuis plus d'1 h 30 : vérifiez Unsloth Studio et votre connexion.");
        }
    }

    // ---------- Images ----------

    /// <summary>Crée une image (PNG ou JPG) à partir d'une description.</summary>
    public async Task<byte[]> DrawAsync(string prompt, CancellationToken ct = default)
    {
        var (w, h) = ImageSize;
        JsonObject body;
        string url, who;
        string? key;
        if (_s.ImageProvider == AiSettings.OpenAi)
        {
            who = "OpenAI"; key = _keys.OpenAi; url = OpenAiBase + "/v1/images/generations";
            body = new JsonObject { ["model"] = _s.OpenAiImageModel, ["prompt"] = prompt, ["n"] = 1, ["size"] = $"{w}x{h}" };
            if (!_s.OpenAiImageModel.StartsWith("gpt-image", StringComparison.OrdinalIgnoreCase)) body["response_format"] = "b64_json";
        }
        else if (_s.ImageProvider == AiSettings.Local && LocalBase() is { } b)
        {
            who = "l'IA locale"; key = _keys.Local; url = b + "/v1/images/generations";
            body = new JsonObject { ["prompt"] = prompt, ["n"] = 1, ["width"] = w, ["height"] = h, ["response_format"] = "b64_json", ["output_format"] = "png" };
            if (!string.IsNullOrWhiteSpace(_s.LocalImageModel)) body["model"] = _s.LocalImageModel.Trim();
        }
        else throw new AiException("Aucune IA d'images n'est réglée : voir Réglages ➜ Intelligence artificielle.");

        var json = await PostAsync(url, body, key, who, bearer: true, ct);
        var item = json["data"]?.AsArray().FirstOrDefault();
        if (item?["b64_json"]?.GetValue<string>() is { Length: > 0 } b64) return Convert.FromBase64String(b64);
        if (item?["url"]?.GetValue<string>() is { Length: > 0 } link)
        {
            var abs = Uri.TryCreate(link, UriKind.Absolute, out var u) ? u : new Uri(new Uri(url), link);
            using var req = new HttpRequestMessage(HttpMethod.Get, abs);
            if (!string.IsNullOrWhiteSpace(key) && _s.ImageProvider == AiSettings.Local) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key);
            using var res = await _http.SendAsync(req, ct);
            if (!res.IsSuccessStatusCode) throw new AiException($"{who} : image introuvable ({(int)res.StatusCode}).");
            return await res.Content.ReadAsByteArrayAsync(ct);
        }
        throw new AiException($"{who} n'a renvoyé aucune image.");
    }

    /// <summary>Vrai si l'IA d'images sait prolonger une image (IA locale Unsloth Studio : esquisse + inpainting).</summary>
    public bool CanChain => _s.ImageProvider == AiSettings.Local && LocalBase() != null;

    /// <summary>
    /// IA locale (Unsloth Studio) : dessine à partir d'une esquisse (<paramref name="init"/>), et seulement dans la zone
    /// blanche de <paramref name="mask"/> s'il est donné. L'image passe par la galerie d'Unsloth Studio et en est retirée aussitôt.
    /// </summary>
    public async Task<byte[]> DrawFromAsync(string prompt, byte[] init, byte[]? mask, double strength, long seed, CancellationToken ct = default, int width = 0, int height = 0)
    {
        string b = LocalBase() ?? throw new AiException("Adresse de l'IA locale invalide.");
        var (w, h) = width > 0 && height > 0 ? (width, height) : ImageSize;
        var body = new JsonObject
        {
            ["prompt"] = prompt, ["width"] = w, ["height"] = h, ["seed"] = seed,
        };
        // Sans esquisse (tableau vide) : image entièrement libre, à la taille demandée.
        if (init.Length > 0) { body["strength"] = strength; body["init_image"] = "data:image/png;base64," + Convert.ToBase64String(init); }
        if (mask != null) body["mask_image"] = "data:image/png;base64," + Convert.ToBase64String(mask);
        var json = await PostAsync(b + "/api/inference/images/generate", body, _keys.Local, "l'IA locale", bearer: true, ct);
        string id = json["images"]?.AsArray().FirstOrDefault()?["id"]?.ToString() ?? throw new AiException("L'IA locale n'a renvoyé aucune image.");
        using var get = new HttpRequestMessage(HttpMethod.Get, $"{b}/api/inference/images/gallery/{Uri.EscapeDataString(id)}/file");
        if (!string.IsNullOrWhiteSpace(_keys.Local)) get.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _keys.Local.Trim());
        byte[] png;
        using (var res = await _http.SendAsync(get, ct))
        {
            if (!res.IsSuccessStatusCode) throw new AiException($"L'IA locale : image introuvable ({(int)res.StatusCode}).");
            png = await res.Content.ReadAsByteArrayAsync(ct);
        }
        try
        {
            using var del = new HttpRequestMessage(HttpMethod.Delete, $"{b}/api/inference/images/gallery/{Uri.EscapeDataString(id)}");
            if (!string.IsNullOrWhiteSpace(_keys.Local)) del.Headers.Authorization = new AuthenticationHeaderValue("Bearer", _keys.Local.Trim());
            using var _ = await _http.SendAsync(del, ct);
        }
        catch (HttpRequestException) { /* la galerie garde l'image : sans gravité */ }
        return png;
    }

    // ---------- Texte ----------

    /// <summary>Demande une réponse JSON (objet) ; renvoie le texte JSON.</summary>
    public async Task<string> DesignAsync(string system, string prompt, CancellationToken ct = default)
    {
        string text;
        if (_s.TextProvider == AiSettings.Anthropic)
        {
            var body = new JsonObject
            {
                ["model"] = _s.AnthropicModel, ["max_tokens"] = 8000, ["system"] = system,
                ["messages"] = new JsonArray(new JsonObject { ["role"] = "user", ["content"] = prompt }),
            };
            var json = await PostAsync(AnthropicBase + "/v1/messages", body, _keys.Anthropic, "Claude (Anthropic)", bearer: false, ct);
            text = string.Concat(json["content"]?.AsArray().Select(c => c?["type"]?.GetValue<string>() == "text" ? c["text"]?.GetValue<string>() : null) ?? Array.Empty<string>());
        }
        else if (_s.TextProvider is AiSettings.OpenAi or AiSettings.Local or AiSettings.Groq or AiSettings.Gemini)
        {
            bool local = _s.TextProvider == AiSettings.Local;
            var (url, model, key, who) = _s.TextProvider switch
            {
                AiSettings.Local => ((LocalBase() ?? throw new AiException("Adresse de l'IA locale invalide.")) + "/v1/chat/completions",
                                     string.IsNullOrWhiteSpace(_s.LocalTextModel) ? "local" : _s.LocalTextModel, _keys.Local, "l'IA locale"),
                AiSettings.Groq => (GroqBase + "/v1/chat/completions", OrDefault(_s.GroqModel, "openai/gpt-oss-120b"), _keys.Groq, "Groq"),
                AiSettings.Gemini => (GeminiBase + "/chat/completions", OrDefault(_s.GeminiModel, "gemini-2.5-flash"), _keys.Gemini, "Gemini (Google)"),
                _ => (OpenAiBase + "/v1/chat/completions", _s.OpenAiTextModel, _keys.OpenAi, "OpenAI"),
            };
            var body = new JsonObject
            {
                ["model"] = model,
                ["messages"] = new JsonArray(new JsonObject { ["role"] = "system", ["content"] = system }, new JsonObject { ["role"] = "user", ["content"] = prompt }),
            };
            if (!local) body["response_format"] = new JsonObject { ["type"] = "json_object" };
            var json = await PostAsync(url, body, key, who, bearer: true, ct);
            text = json["choices"]?.AsArray().FirstOrDefault()?["message"]?["content"]?.GetValue<string>() ?? "";
        }
        else throw new AiException("Aucune IA de conception n'est réglée : voir Réglages ➜ Intelligence artificielle.");
        return ExtractJson(text);
    }

    /// <summary>L'IA de conception réglée peut-elle regarder une image ? (Groq : modèle texte seulement.)</summary>
    public bool CanSee => _s.TextProvider is AiSettings.Anthropic or AiSettings.OpenAi or AiSettings.Gemini or AiSettings.Local;

    /// <summary>
    /// Montre une image (PNG) à l'IA de conception et demande une réponse JSON (objet). Une IA qui ne voit pas
    /// les images répond par une erreur : l'appelant se replie alors sur une analyse sans IA.
    /// </summary>
    public async Task<string> SeeAsync(string system, string prompt, byte[] png, CancellationToken ct = default)
    {
        string b64 = Convert.ToBase64String(png);
        string text;
        if (_s.TextProvider == AiSettings.Anthropic)
        {
            var body = new JsonObject
            {
                ["model"] = _s.AnthropicModel, ["max_tokens"] = 1000, ["system"] = system,
                ["messages"] = new JsonArray(new JsonObject
                {
                    ["role"] = "user",
                    ["content"] = new JsonArray(
                        new JsonObject { ["type"] = "image", ["source"] = new JsonObject { ["type"] = "base64", ["media_type"] = "image/png", ["data"] = b64 } },
                        new JsonObject { ["type"] = "text", ["text"] = prompt }),
                }),
            };
            var json = await PostAsync(AnthropicBase + "/v1/messages", body, _keys.Anthropic, "Claude (Anthropic)", bearer: false, ct);
            text = string.Concat(json["content"]?.AsArray().Select(c => c?["type"]?.GetValue<string>() == "text" ? c["text"]?.GetValue<string>() : null) ?? Array.Empty<string>());
        }
        else if (_s.TextProvider is AiSettings.OpenAi or AiSettings.Local or AiSettings.Gemini)
        {
            var (url, model, key, who) = _s.TextProvider switch
            {
                AiSettings.Local => ((LocalBase() ?? throw new AiException("Adresse de l'IA locale invalide.")) + "/v1/chat/completions",
                                     string.IsNullOrWhiteSpace(_s.LocalTextModel) ? "local" : _s.LocalTextModel, _keys.Local, "l'IA locale"),
                AiSettings.Gemini => (GeminiBase + "/chat/completions", OrDefault(_s.GeminiModel, "gemini-2.5-flash"), _keys.Gemini, "Gemini (Google)"),
                _ => (OpenAiBase + "/v1/chat/completions", _s.OpenAiTextModel, _keys.OpenAi, "OpenAI"),
            };
            var body = new JsonObject
            {
                ["model"] = model,
                ["messages"] = new JsonArray(
                    new JsonObject { ["role"] = "system", ["content"] = system },
                    new JsonObject
                    {
                        ["role"] = "user",
                        ["content"] = new JsonArray(
                            new JsonObject { ["type"] = "text", ["text"] = prompt },
                            new JsonObject { ["type"] = "image_url", ["image_url"] = new JsonObject { ["url"] = "data:image/png;base64," + b64 } }),
                    }),
            };
            var json = await PostAsync(url, body, key, who, bearer: true, ct);
            text = json["choices"]?.AsArray().FirstOrDefault()?["message"]?["content"]?.GetValue<string>() ?? "";
        }
        else throw new AiException("L'IA de conception réglée ne regarde pas les images.");
        return ExtractJson(text);
    }

    private static string OrDefault(string? v, string d) => string.IsNullOrWhiteSpace(v) ? d : v.Trim();

    /// <summary>Garde l'objet JSON d'une réponse (l'IA ajoute parfois du texte ou des balises ```).</summary>
    public static string ExtractJson(string text)
    {
        int a = text.IndexOf('{'), b = text.LastIndexOf('}');
        if (a < 0 || b <= a) throw new AiException("Réponse de l'IA sans données exploitables.");
        return text[a..(b + 1)];
    }

    /// <summary>Services en ligne : un « surchargé » (503/529) passager est réessayé 2 fois (après 4 puis 10 s).</summary>
    private async Task<JsonNode> PostAsync(string url, JsonObject body, string? key, string who, bool bearer, CancellationToken ct)
    {
        bool online = who != "l'IA locale";
        for (int attempt = 0; ; attempt++)
        {
            try { return await PostOnceAsync(url, body, key, who, bearer, ct); }
            catch (AiException ex) when (online && attempt < 2 && (ex.Message.Contains("(503)") || ex.Message.Contains("(529)")))
            {
                await Task.Delay(TimeSpan.FromSeconds(attempt == 0 ? 4 : 10), ct);
            }
        }
    }

    private async Task<JsonNode> PostOnceAsync(string url, JsonObject body, string? key, string who, bool bearer, CancellationToken ct)
    {
        using var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(body.ToJsonString(), Encoding.UTF8, "application/json"),
        };
        if (!string.IsNullOrWhiteSpace(key))
        {
            if (bearer) req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", key.Trim());
            else req.Headers.Add("x-api-key", key.Trim());
        }
        if (!bearer) req.Headers.Add("anthropic-version", "2023-06-01");
        HttpResponseMessage res;
        try { res = await _http.SendAsync(req, ct); }
        catch (HttpRequestException ex) { throw new AiException($"{who} injoignable : {ex.Message}", ex); }
        catch (TaskCanceledException ex) when (!ct.IsCancellationRequested) { throw new AiException($"{who} ne répond pas (délai dépassé).", ex); }
        using (res)
        {
            string txt = await res.Content.ReadAsStringAsync(ct);
            if (!res.IsSuccessStatusCode)
            {
                string detail = txt;
                try
                {
                    var n = JsonNode.Parse(txt);
                    if (n is JsonArray arr && arr.Count > 0) n = arr[0];   // Gemini renvoie [ { "error": … } ]
                    if (n is JsonObject o) detail = o["error"]?["message"]?.ToString() ?? o["detail"]?.ToString() ?? txt;
                }
                catch (Exception e) when (e is JsonException or InvalidOperationException) { }
                if (detail.Length > 300) detail = detail[..300] + "…";
                detail = detail.Trim().TrimEnd('.');
                string hint = (int)res.StatusCode switch
                {
                    401 or 403 => " Vérifiez la clé dans Réglages.",
                    429 => " Quota ou limite atteinte : réessayez plus tard.",
                    503 when who == "l'IA locale" => " Chargez d'abord un modèle dans votre IA locale (par exemple FLUX.2 klein dans Unsloth Studio), puis réessayez.",
                    503 or 529 => " Service surchargé pour le moment : réessayez dans une minute, ou choisissez un autre modèle dans Réglages.",
                    _ => "",
                };
                throw new AiException($"{who} a refusé la demande ({(int)res.StatusCode}) : {detail}.{hint}");
            }
            try { return JsonNode.Parse(txt) ?? throw new AiException($"{who} : réponse vide."); }
            catch (JsonException ex) { throw new AiException($"{who} : réponse illisible.", ex); }
        }
    }
}
