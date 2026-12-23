using Sor4.Core.Ai;

namespace Sor4.App;

/// <summary>État de l'IA en une phrase (Réglages, Niveaux, Histoires).</summary>
public static class AiStatus
{
    public static string Describe(LocalProbe r)
    {
        if (r.Error != null) return (r.Reachable ? "⚠️ IA locale : " : "❌ IA locale : ") + r.Error;
        int img = r.Images.Count(), txt = r.Texts.Count();
        string loaded = r.LoadedImage is { } li ? $"✅ modèle d'images chargé : {li.Name}" : img == 0
            ? "⚠️ aucun modèle d'images proposé"
            : "⚠️ aucun modèle d'images chargé : chargez-en un dans votre IA locale (par exemple FLUX.2 klein)";
        var texts = r.Texts.Where(m => m.Loaded == true).Select(m => m.Name).ToList();
        return $"✅ IA locale joignable · {img} modèle(s) d'images, {txt} de texte · {loaded}" +
               (texts.Count > 0 ? $" · texte chargé : {string.Join(", ", texts)}" : "");
    }

    /// <summary>
    /// Avant une création : si l'IA locale doit servir, vérifie qu'elle répond et qu'un modèle d'images est chargé.
    /// Renvoie null si tout va bien, sinon le message à montrer.
    /// </summary>
    public static async Task<string?> CheckLocalAsync(bool forImages, bool forText)
    {
        var st = Services.Studio!.State.Ai;
        bool img = forImages && st.ImageProvider == AiSettings.Local, txt = forText && st.TextProvider == AiSettings.Local;
        if (!img && !txt) return null;
        var r = await AiKeyStore.Client().ProbeLocalAsync();
        if (r.Error != null) return Describe(r);
        if (img && r.LoadedImage == null && r.Images.Any(m => m.Loaded != null))
            return "⚠️ Votre IA locale répond, mais aucun modèle d'images n'est chargé. Chargez-en un (par exemple FLUX.2 klein dans Unsloth Studio), puis réessayez.";
        if (txt && st.LocalTextModel.Length > 0 && r.Texts.FirstOrDefault(m => m.Id == st.LocalTextModel) is { Loaded: false })
            return $"⚠️ Le modèle de texte « {st.LocalTextModel} » n'est pas chargé dans votre IA locale. Chargez-le, ou choisissez « Le logiciel seul » pour imaginer les niveaux.";
        return null;
    }
}
