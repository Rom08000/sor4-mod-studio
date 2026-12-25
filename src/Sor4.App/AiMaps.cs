using Sor4.Core.Levels;
using Sor4.Core.Story;
using Sor4.Core.Textures;

namespace Sor4.App;

/// <summary>Création de l'image d'une carte neuve par l'IA d'images (plusieurs images assemblées en une longue rue).</summary>
public static class AiMaps
{
    /// <summary>Crée l'image d'une carte de <paramref name="width"/> pixels (1 400 de haut) à partir d'une description.</summary>
    /// <param name="arena">Arène de Survie : largeur d'un écran, une seule image (pas de raccord), réglage « images par carte » ignoré.</param>
    public static async Task<RgbaImage> DrawAsync(string scene, int width, IProgress<double>? progress, string? title = null, bool arena = false)
    {
        var client = AiKeyStore.Client();
        if (!client.CanDraw) throw new InvalidOperationException("Aucune IA d'images n'est prête : réglez-la dans Réglages ➜ 🤖 Intelligence artificielle (IA locale avec son adresse, ou OpenAI avec sa clé).");
        var (w, h) = client.ImageSize;
        string style = Services.Studio?.State.Ai.CustomImageStyle ?? "";
        int minW = arena ? NewMapBuilder.ArenaMinWidthPx : NewMapBuilder.MinWidthPx, maxW = arena ? NewMapBuilder.ArenaMaxWidthPx : NewMapBuilder.MaxWidthPx;
        int target = Math.Clamp(width, minW, maxW);
        int wanted = arena ? 1 : Services.Studio?.State.Ai.ImagesPerMap ?? 0;
        if (client.CanChain)
        {
            // Une rue continue : chaque image prolonge la précédente, la limite mur / sol reste à la même hauteur.
            int n;
            (n, target) = ChainedMap.Plan(target, wanted, w, h, minW, maxW);
            long seed = Random.Shared.NextInt64(1, 1L << 40);
            var chain = new List<RgbaImage>();
            byte[] mask = await Task.Run(() => TextureCodec.EncodePng(ChainedMap.Mask(w, h)));
            for (int i = 0; i < n; i++)
            {
                MainWindow.Instance.SetBusyText($"✨ {(title == null ? "" : title + " — ")}image {i + 1} sur {n}… (la première peut prendre quelques minutes)");
                progress?.Report(i / (double)n);
                var prev = i == 0 ? null : chain[^1];
                byte[] init;
                if (prev == null)
                {
                    // 1re image : dessinée librement d'après le lieu (ambiance et décor du thème), puis sol imposé.
                    var free = await client.DrawAsync(StoryGenerator.ImagePrompt(scene, 0, n, style));
                    init = await Task.Run(() => TextureCodec.EncodePng(ChainedMap.FirstGuide(ChainedMap.Resize(TextureCodec.DecodePng(free), w, h), (int)(seed % int.MaxValue))));
                }
                else init = await Task.Run(() => TextureCodec.EncodePng(ChainedMap.NextGuide(prev, seed: (int)((seed + chain.Count) % int.MaxValue))));
                var bytes = await client.DrawFromAsync(StoryGenerator.ImagePrompt(scene, i, n, style), init, prev == null ? null : mask, prev == null ? ChainedMap.FirstStrength : 0.95, seed + i);
                var img = await Task.Run(() =>
                {
                    var im = ChainedMap.Resize(TextureCodec.DecodePng(bytes), w, h);
                    return prev == null ? im : ChainedMap.MatchColors(im, prev);
                });
                chain.Add(img);
            }
            progress?.Report(1);
            return await Task.Run(() => ChainedMap.ToMap(ChainedMap.Stitch(chain), target));
        }
        int parts = wanted > 0 ? Math.Clamp(wanted, 1, 12) : StoryGenerator.PartsFor(width, w, h);
        if (arena) parts = 1;
        var images = new List<RgbaImage>();
        for (int i = 0; i < parts; i++)
        {
            MainWindow.Instance.SetBusyText($"✨ {(title == null ? "" : title + " — ")}image {i + 1} sur {parts}… (une IA locale met souvent une minute par image)");
            progress?.Report(i / (double)parts);
            var bytes = await client.DrawAsync(StoryGenerator.ImagePrompt(scene, i, parts, style));
            images.Add(await Task.Run(() => TextureCodec.DecodePng(bytes)));
        }
        progress?.Report(1);
        return await Task.Run(() => StoryGenerator.Compose(images, Math.Clamp(width, minW, maxW)));
    }
}
