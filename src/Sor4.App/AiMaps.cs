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
        // Le modèle choisi (4B, 9B ou FLUX.3) est chargé s'il ne l'est pas : sinon l'IA dessinerait avec un autre sans le dire.
        // Un niveau prolonge la rue image après image (zone masquée) : FLUX.3 ne le sait pas, le studio prend alors le 9B ou le 4B.
        if (await client.EnsureImageModelAsync(t => { MainWindow.Instance.SetBusyText(t); if (t.StartsWith("ℹ️")) Services.Log(t); }, default, needInpaint: !arena && client.CanChain))
            Services.Log($"IA locale : modèle d'images {Services.Studio?.State.Ai.LocalImageModel} chargé avant de dessiner.");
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
            var map = await Task.Run(() => ChainedMap.ToMap(ChainedMap.Stitch(chain), target));
            return await FinishAsync(client, map, StoryGenerator.ImagePrompt(scene, 0, 1, style), title, arena);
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

    /// <summary>
    /// Finition haute définition (IA locale) : l'IA peint chaque image à moins de la moitié de la hauteur de la carte
    /// (768 à 880 px pour 1 400, et 656 px pour les ajouts d'une rue), donc la carte agrandie manque de détails.
    /// La carte finie est repassée par morceaux de 1 024 px, à sa taille réelle et à faible force : l'IA garde le dessin
    /// et ajoute les détails fins ; les morceaux se fondent sur leurs recouvrements. Un morceau raté garde l'image agrandie.
    /// </summary>
    static async Task<RgbaImage> FinishAsync(Sor4.Core.Ai.AiClient client, RgbaImage map, string prompt, string? title, bool arena)
    {
        string mode = Services.Studio?.State.Ai.HdFinish ?? Sor4.Core.Ai.AiSettings.HdAll;
        if (mode == Sor4.Core.Ai.AiSettings.HdNever || (mode == Sor4.Core.Ai.AiSettings.HdArenas && !arena)) return map;
        // FLUX.3 dessine déjà net à 2 048 px mais ne sait pas repeindre une zone masquée : pas de finition.
        if (!await client.LoadedCanInpaintAsync()) { Services.Log("Finition HD : non disponible avec ce modèle d'images (il ne repeint pas une zone), image agrandie seulement."); return map; }
        var tiles = ImageScale.Tiles(map.Width, map.Height);
        byte[] mask = await Task.Run(() => TextureCodec.EncodePng(new RgbaImage(tiles[0].Size, tiles[0].Size, Enumerable.Repeat((byte)255, tiles[0].Size * tiles[0].Size * 4).ToArray(), false)));
        var done = new List<((int X, int Y, int Size) Tile, RgbaImage Image)>();
        long seed = Random.Shared.NextInt64(1, 1L << 40);
        int failed = 0;
        for (int i = 0; i < tiles.Count; i++)
        {
            var t = tiles[i];
            MainWindow.Instance.SetBusyText($"✨ {(title == null ? "" : title + " — ")}finition haute définition, morceau {i + 1} sur {tiles.Count}…");
            try
            {
                byte[] part = await Task.Run(() => TextureCodec.EncodePng(Crop(map, t.X, t.Y, t.Size)));
                var bytes = await client.DrawFromAsync(prompt, part, mask, HdStrength, seed + i, default, t.Size, t.Size);
                done.Add((t, await Task.Run(() => TextureCodec.DecodePng(bytes))));
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                failed++; Services.Log($"Finition HD : morceau {i + 1} sur {tiles.Count} non repeint ({ex.Message}).");
                // Modèle qui refuse de repeindre une zone : inutile d'essayer les autres morceaux.
                if (done.Count == 0 && ex.Message.Contains("inpaint", StringComparison.OrdinalIgnoreCase)) { failed = tiles.Count; break; }
            }
        }
        Services.Log($"Finition HD : {done.Count} morceau(x) sur {tiles.Count} repeints à {map.Width} x {map.Height}{(failed > 0 ? $", {failed} gardé(s) tel(s) quel(s)" : "")}.");
        return done.Count == 0 ? map : await Task.Run(() => ImageScale.Blend(map, done));
    }

    /// <summary>Force de la finition : assez pour redessiner les traits et les textures, trop faible pour changer le décor.</summary>
    public const double HdStrength = 0.35;

    static RgbaImage Crop(RgbaImage src, int x0, int y0, int size)
    {
        var px = new byte[size * size * 4];
        for (int y = 0; y < size; y++) Buffer.BlockCopy(src.Pixels, ((y0 + y) * src.Width + x0) * 4, px, y * size * 4, size * 4);
        return new RgbaImage(size, size, px, src.Premultiplied);
    }
}
