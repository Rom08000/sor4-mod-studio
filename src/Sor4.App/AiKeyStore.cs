using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Sor4.Core.Ai;

namespace Sor4.App;

/// <summary>
/// Clés des IA, chiffrées pour l'utilisateur Windows (DPAPI) dans %LOCALAPPDATA%\SOR4ModStudio\cles-ia.bin.
/// Elles ne sont jamais écrites en clair, ni dans l'état de l'appli, ni dans le journal.
/// </summary>
public static class AiKeyStore
{
    private static readonly byte[] Entropy = Encoding.UTF8.GetBytes("SOR4ModStudio/cles-ia/v1");

    private static string FilePath => Path.Combine(Services.Paths.Root, "cles-ia.bin");

    private sealed class Data
    {
        public string? OpenAi { get; set; }
        public string? Anthropic { get; set; }
        public string? Local { get; set; }
    }

    public static AiKeys Load()
    {
        try
        {
            if (!File.Exists(FilePath)) return new AiKeys(null, null, null);
            var plain = ProtectedData.Unprotect(File.ReadAllBytes(FilePath), Entropy, DataProtectionScope.CurrentUser);
            var d = JsonSerializer.Deserialize<Data>(plain) ?? new Data();
            return new AiKeys(d.OpenAi, d.Anthropic, d.Local);
        }
        catch (Exception ex) when (ex is CryptographicException or JsonException or IOException)
        {
            return new AiKeys(null, null, null);
        }
    }

    /// <summary>Enregistre les clés ; une valeur null garde l'ancienne, une chaîne vide l'efface.</summary>
    public static void Save(string? openAi, string? anthropic, string? local)
    {
        var old = Load();
        var d = new Data
        {
            OpenAi = Pick(openAi, old.OpenAi), Anthropic = Pick(anthropic, old.Anthropic), Local = Pick(local, old.Local),
        };
        var plain = JsonSerializer.SerializeToUtf8Bytes(d);
        var enc = ProtectedData.Protect(plain, Entropy, DataProtectionScope.CurrentUser);
        Array.Clear(plain);
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        File.WriteAllBytes(FilePath, enc);
    }

    private static string? Pick(string? value, string? old) => value == null ? old : value.Trim().Length == 0 ? null : value.Trim();

    public static AiClient Client() => new(Services.Http, Services.Studio!.State.Ai, Load());
}
