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
        // Le modèle choisi (FLUX.3, 9B ou 4B) est chargé s'il ne l'est pas : sinon l'IA dessinerait avec un autre sans le dire.
        void Busy(string t) => MainWindow.Instance.SetBusyText(t);
        if (await client.EnsureImageModelAsync(Busy))
            Services.Log($"IA locale : modèle d'images {Services.Studio?.State.Ai.LocalImageModel} chargé avant de dessiner.");
        var (w, h) = client.ImageSize;
        string style = Services.Studio?.State.Ai.CustomImageStyle ?? "";
        int minW = arena ? NewMapBuilder.ArenaMinWidthPx : NewMapBuilder.MinWidthPx, maxW = arena ? NewMapBuilder.ArenaMaxWidthPx : NewMapBuilder.MaxWidthPx;
        int target = Math.Clamp(width, minW, maxW);
        int wanted = arena ? 1 : Services.Studio?.State.Ai.ImagesPerMap ?? 0;
        if (client.CanChain)
        {
            // Par tronçons : chaque tronçon est une image entière du lieu, sans recopier le précédent ; les jonctions sont repeintes ensuite.
            int n;
            (n, target) = arena ? (1, target) : SectionMap.Plan(target, wanted, w, h, minW, maxW);
            long seed = Random.Shared.NextInt64(1, 1L << 40);
            var sections = new List<RgbaImage>();
            for (int i = 0; i < n; i++)
            {
                Busy($"✨ {(title == null ? "" : title + " — ")}{(n > 1 ? $"tronçon {i + 1} sur {n}" : "image")}… (la première peut prendre quelques minutes)");
                progress?.Report(i / (double)(n + Math.Max(0, n - 1) * 0.3));
                var bytes = await client.DrawFromAsync(SectionMap.SectionPrompt(scene, i, n, style, seed), Array.Empty<byte>(), null, 0, seed + i);
                sections.Add(await Task.Run(() => ChainedMap.Resize(TextureCodec.DecodePng(bytes), w, h)));
            }
            var strip = await Task.Run(() => { SectionMap.Harmonize(sections, ChainedMap.FloorLine); return SectionMap.Stitch(sections); });
            if (n > 1) await SeamsAsync(client, strip, n, w, scene, style, title, seed);
            progress?.Report(1);
            var map = await Task.Run(() => ChainedMap.ToMap(strip, target));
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
    /// Repeint chaque jonction entre deux tronçons sur une bande étroite, avec un modèle qui sait repeindre une zone
    /// (le modèle choisi, ou le 9B / 4B si c'est FLUX.3). Une jonction ratée garde un simple fondu.
    /// </summary>
    static async Task SeamsAsync(Sor4.Core.Ai.AiClient client, RgbaImage strip, int n, int w, string scene, string style, string? title, long seed)
    {
        if (await client.SeamModelAsync() is { } seamModel && await client.EnsureLoadedAsync(seamModel, t => MainWindow.Instance.SetBusyText(t)))
            Services.Log($"IA locale : {seamModel.Short} chargé pour repeindre les jonctions des tronçons.");
        var joins = SectionMap.Joins(n, w);
        string prompt = SectionMap.SeamPrompt(scene, style);
        int ok = 0;
        for (int k = 0; k < joins.Count; k++)
        {
            MainWindow.Instance.SetBusyText($"✨ {(title == null ? "" : title + " — ")}raccord {k + 1} sur {joins.Count}…");
            int x0 = SectionMap.WindowX(joins[k], strip.Width), center = joins[k] - x0;
            try
            {
                var (win, mask) = await Task.Run(() => (TextureCodec.EncodePng(SectionMap.SeamInit(SectionMap.Window(strip, x0), center)), TextureCodec.EncodePng(SectionMap.SeamMask(Math.Min(SectionMap.SeamWindow, strip.Width - x0), strip.Height, center))));
                var bytes = await client.DrawFromAsync(prompt, win, mask, SectionMap.SeamStrength, seed + 500 + k, default, Math.Min(SectionMap.SeamWindow, strip.Width - x0), strip.Height);
                await Task.Run(() => SectionMap.PasteSeam(strip, x0, TextureCodec.DecodePng(bytes), center));
                ok++;
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                Services.Log($"Raccord {k + 1} sur {joins.Count} non repeint ({ex.Message}) : simple fondu.");
                SectionMap.CrossFade(strip, joins[k]);
            }
        }
        Services.Log($"Niveau par tronçons : {n} tronçons, {ok} raccord(s) sur {joins.Count} repeints.");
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
        // Qualité haute avec FLUX.3 (qui ne repeint pas une zone) : le 9B, ou le 4B, fait ce passage s'il est sur le PC.
        double strength = HdStrength;
        if (!await client.LoadedCanInpaintAsync())
        {
            strength = HdStrengthOverFlux;
            if (await client.SeamModelAsync() is { } fix && await client.EnsureLoadedAsync(fix, t => MainWindow.Instance.SetBusyText(t)))
                Services.Log($"Qualité haute : {fix.Short} chargé pour repasser l'image à {map.Height} px de haut.");
            if (!await client.LoadedCanInpaintAsync()) { Services.Log("Qualité haute : ni le 9B ni le 4B sur le PC, image agrandie seulement."); return map; }
        }
        prompt += HdDetail;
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
                var bytes = await client.DrawFromAsync(prompt, part, mask, strength, seed + i, default, t.Size, t.Size);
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

    /// <summary>Ce que la qualité haute demande en plus : le rendu des décors peints du jeu, détaillé et doux.</summary>
    public const string HdDetail = " Peinture numérique détaillée et douce, comme les décors peints de Streets of Rage 4 : textures fines (briques, béton, métal, bois), petits détails nets, lumières douces, pas de gros contours noirs.";

    /// <summary>Force de la finition : assez pour redessiner les traits et les textures, trop faible pour changer le décor.</summary>
    public const double HdStrength = 0.35;

    /// <summary>
    /// Force quand le 9B repasse une image de FLUX.3 : à 0,35 il la recopiait presque à l'identique (essai : aucune différence) ;
    /// à 0,6 il adoucit les contours et peint les matières sans changer le décor ni laisser de raccord entre morceaux ; à 0,8 il change le décor.
    /// </summary>
    public const double HdStrengthOverFlux = 0.6;

    static RgbaImage Crop(RgbaImage src, int x0, int y0, int size)
    {
        var px = new byte[size * size * 4];
        for (int y = 0; y < size; y++) Buffer.BlockCopy(src.Pixels, ((y0 + y) * src.Width + x0) * 4, px, y * size * 4, size * 4);
        return new RgbaImage(size, size, px, src.Premultiplied);
    }
}
