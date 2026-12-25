using System.Security.Cryptography;
using System.Text.Json;

namespace Sor4.Core.Levels;

/// <summary>Un décor prêt à l'emploi : image créée par l'IA, publiée à part sur GitHub et téléchargée à la demande.</summary>
public sealed record StandardBackground(string Id, string Label, string Scene, int Width, long Size, string Sha256)
{
    /// <summary>Flammes déjà dessinées dans l'image (torches, foyers), repérées une fois pour toutes : le jeu les anime.</summary>
    public List<MapLight> Lights { get; init; } = new();

    public string FileName => Id + ".jpg";
    public string Url => $"https://github.com/{StandardBackgrounds.Repo}/releases/download/{StandardBackgrounds.Tag}/{FileName}";
}

/// <summary>
/// Catalogue des décors prêts à l'emploi. Les images (plusieurs Mo chacune) ne sont pas dans l'exe : elles sont
/// sur la publication <see cref="Tag"/> et vérifiées (taille, SHA-256) après téléchargement ; l'exe n'embarque
/// que le catalogue et les vignettes.
/// </summary>
public static class StandardBackgrounds
{
    public const string Repo = "Romain08000/sor4-mod-studio", Tag = "fonds-v1";

    public static IReadOnlyList<StandardBackground> Parse(string json)
    {
        var list = JsonSerializer.Deserialize<List<StandardBackground>>(json, new JsonSerializerOptions { PropertyNameCaseInsensitive = true }) ?? new();
        foreach (var b in list)
            if (string.IsNullOrWhiteSpace(b.Id) || b.Id.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || b.Id.Contains("..") || b.Sha256.Length != 64)
                throw new InvalidDataException("Catalogue des décors invalide : " + b.Id);
        return list;
    }

    /// <summary>Chemin local du décor, téléchargé s'il manque ou s'il est abîmé.</summary>
    public static async Task<string> GetAsync(HttpClient http, StandardBackground bg, string folder, IProgress<double>? progress = null, CancellationToken ct = default)
    {
        Directory.CreateDirectory(folder);
        string path = Path.Combine(folder, bg.FileName);
        if (File.Exists(path) && IsValid(path, bg)) return path;
        string tmp = path + ".part";
        using (var res = await http.GetAsync(bg.Url, HttpCompletionOption.ResponseHeadersRead, ct).ConfigureAwait(false))
        {
            res.EnsureSuccessStatusCode();
            await using var src = await res.Content.ReadAsStreamAsync(ct).ConfigureAwait(false);
            await using var dst = File.Create(tmp);
            var buf = new byte[1 << 16];
            long done = 0; int n;
            while ((n = await src.ReadAsync(buf, ct).ConfigureAwait(false)) > 0)
            {
                await dst.WriteAsync(buf.AsMemory(0, n), ct).ConfigureAwait(false);
                done += n;
                if (bg.Size > 0) progress?.Report(Math.Min(1, (double)done / bg.Size));
            }
        }
        if (!IsValid(tmp, bg)) { File.Delete(tmp); throw new InvalidDataException($"Décor « {bg.Label} » mal téléchargé (fichier incomplet ou modifié). Réessayez."); }
        File.Move(tmp, path, overwrite: true);
        return path;
    }

    public static bool IsValid(string path, StandardBackground bg)
    {
        if (new FileInfo(path).Length != bg.Size) return false;
        using var fs = File.OpenRead(path);
        return Convert.ToHexString(SHA256.HashData(fs)).Equals(bg.Sha256, StringComparison.OrdinalIgnoreCase);
    }
}
