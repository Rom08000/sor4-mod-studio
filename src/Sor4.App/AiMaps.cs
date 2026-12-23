using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Textures;

namespace Sor4.App;

/// <summary>Création de l'image d'une carte neuve par l'IA d'images (plusieurs images assemblées en une longue rue).</summary>
public static class AiMaps
{
    /// <summary>Crée l'image d'une carte de <paramref name="width"/> pixels (1 400 de haut) à partir d'une description.</summary>
    public static async Task<RgbaImage> DrawAsync(string scene, int width, IProgress<double>? progress, string? title = null)
    {
        var client = AiKeyStore.Client();
        if (!client.CanDraw) throw new InvalidOperationException("Aucune IA d'images n'est prête : réglez-la dans Réglages ➜ 🤖 Intelligence artificielle (IA locale avec son adresse, ou OpenAI avec sa clé).");
        var (w, h) = client.ImageSize;
        int parts = StoryGenerator.PartsFor(width, w, h);
        var images = new List<RgbaImage>();
        for (int i = 0; i < parts; i++)
        {
            MainWindow.Instance.SetBusyText($"✨ {(title == null ? "" : title + " — ")}image {i + 1} sur {parts}… (une IA locale met souvent une minute par image)");
            progress?.Report(i / (double)parts);
            var bytes = await client.DrawAsync(StoryGenerator.ImagePrompt(scene, i, parts, Services.Studio?.State.Ai.CustomImageStyle));
            images.Add(await Task.Run(() => TextureCodec.DecodePng(bytes)));
        }
        progress?.Report(1);
        return await Task.Run(() => StoryGenerator.Compose(images, Math.Clamp(width, NewMapBuilder.MinWidthPx, NewMapBuilder.MaxWidthPx)));
    }
}
