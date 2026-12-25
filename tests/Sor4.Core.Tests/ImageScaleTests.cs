using Sor4.Core.Ai;
using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class ImageScaleTests
{
    static RgbaImage Solid(int w, int h, byte r, byte g, byte b)
    {
        var px = new byte[w * h * 4];
        for (int i = 0; i < px.Length; i += 4) { px[i] = r; px[i + 1] = g; px[i + 2] = b; px[i + 3] = 255; }
        return new RgbaImage(w, h, px, false);
    }

    [Fact]
    public void Lanczos_keeps_a_flat_colour_and_gives_the_exact_size()
    {
        var im = ImageScale.Lanczos(Solid(200, 86, 40, 120, 200), 373, 160);
        Assert.Equal((373, 160), (im.Width, im.Height));
        for (int i = 0; i < im.Pixels.Length; i += 4) Assert.Equal((40, 120, 200), (im.Pixels[i], im.Pixels[i + 1], im.Pixels[i + 2]));
    }

    [Fact]
    public void Lanczos_keeps_an_edge_sharper_than_bilinear()
    {
        // Bord noir / blanc agrandi 4 fois : avec Lanczos, la transition (pixels ni noirs ni blancs) est plus courte qu'en bilinéaire (8 px).
        var px = new byte[20 * 4 * 4];
        for (int y = 0; y < 4; y++) for (int x = 0; x < 20; x++) { int i = (y * 20 + x) * 4; byte v = (byte)(x < 10 ? 0 : 255); px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = 255; }
        var big = ImageScale.Lanczos(new RgbaImage(20, 4, px, false), 80, 16);
        int grey = Enumerable.Range(0, 80).Count(x => big.Pixels[(8 * 80 + x) * 4] is > 20 and < 235);
        Assert.InRange(grey, 1, 6);
    }

    [Fact]
    public void Fitting_a_map_to_1400_px_keeps_its_proportions_and_repeats_a_short_image()
    {
        var fit = MapImage.FitHeight(Solid(2048, 880, 10, 20, 30), minWidth: 1, maxWidth: 40000);
        Assert.Equal((3258, 1400), (fit.Width, fit.Height));
        var wide = MapImage.FitHeight(Solid(100, 1400, 10, 20, 30), minWidth: 350);
        Assert.Equal(350, wide.Width);
        Assert.Equal(10, wide.Pixels[(700 * 350 + 340) * 4]);
    }

    [Fact]
    public void Tiles_cover_the_whole_map_with_overlap()
    {
        foreach (var (w, h) in new[] { (3266, 1400), (12000, 1400), (900, 700) })
        {
            var tiles = ImageScale.Tiles(w, h);
            foreach (var (x, y, s) in tiles) Assert.True(x >= 0 && y >= 0 && x + s <= w && y + s <= h);
            for (int yy = 0; yy < h; yy += 7) for (int xx = 0; xx < w; xx += 7)
                Assert.True(tiles.Any(t => xx >= t.X && xx < t.X + t.Size && yy >= t.Y && yy < t.Y + t.Size), $"{w}x{h} : trou en {xx},{yy}");
            // Recouvrement entre voisins d'au moins 128 px.
            var xs = tiles.Select(t => t.X).Distinct().OrderBy(v => v).ToList();
            for (int i = 1; i < xs.Count; i++) Assert.True(xs[i - 1] + tiles[0].Size - xs[i] >= 128);
        }
        Assert.Equal(8, ImageScale.Tiles(3266, 1400).Count); // une arène : 8 morceaux (environ 1 minute)
    }

    [Fact]
    public void Blending_unchanged_tiles_gives_back_the_image()
    {
        var rnd = new Random(3); var px = new byte[1500 * 1100 * 4]; rnd.NextBytes(px);
        for (int i = 3; i < px.Length; i += 4) px[i] = 255;
        var im = new RgbaImage(1500, 1100, px, false);
        var parts = ImageScale.Tiles(1500, 1100).Select(t =>
        {
            var c = new byte[t.Size * t.Size * 4];
            for (int y = 0; y < t.Size; y++) Buffer.BlockCopy(px, ((t.Y + y) * 1500 + t.X) * 4, c, y * t.Size * 4, t.Size * 4);
            return (t, new RgbaImage(t.Size, t.Size, c, false));
        }).ToList();
        Assert.Equal(px, ImageScale.Blend(im, parts).Pixels);
    }

    [Fact]
    public void Old_default_size_is_upgraded_but_a_chosen_size_is_kept()
    {
        var old = new AiSettings { LocalWidth = 1792, LocalHeight = 768 }; old.Upgrade();
        Assert.Equal((2048, 880, 1), (old.LocalWidth, old.LocalHeight, old.SizeRevision));
        var mine = new AiSettings { LocalWidth = 1536, LocalHeight = 640 }; mine.Upgrade();
        Assert.Equal((1536, 640), (mine.LocalWidth, mine.LocalHeight));
        var later = new AiSettings { LocalWidth = 1792, LocalHeight = 768, SizeRevision = 1 }; later.Upgrade();
        Assert.Equal(1792, later.LocalWidth);
        Assert.Equal(AiSettings.HdAll, new AiSettings().HdFinish);
    }
}

public class ImageModelPresetTests
{
    [Fact]
    public void Known_models_are_found_by_their_repository()
    {
        Assert.Same(ImageModelPreset.Fast, ImageModelPreset.Find("unsloth/FLUX.2-klein-4B-GGUF"));
        Assert.Same(ImageModelPreset.Pretty, ImageModelPreset.Find(" unsloth/flux.2-klein-9b-gguf "));
        Assert.Null(ImageModelPreset.Find("unsloth/Z-Image-Turbo-GGUF")); Assert.Equal(3, ImageModelPreset.All.Count);
        Assert.Null(ImageModelPreset.Find(""));
        Assert.All(ImageModelPreset.All, p => Assert.EndsWith(".gguf", p.File));
    }
}

public class ImageModelRecommendTests
{
    [Theory]
    [InlineData(24.0, "unsloth/flux-3-image-klein-GGUF")]
    [InlineData(12.0, "unsloth/flux-3-image-klein-GGUF")]
    [InlineData(8.0, "unsloth/FLUX.2-klein-4B-GGUF")]
    [InlineData(null, "unsloth/FLUX.2-klein-4B-GGUF")]
    [InlineData(6.0, null)]
    public void Recommendation_follows_the_graphics_card(double? vram, string? repo)
        => Assert.Equal(repo, ImageModelPreset.Recommend(vram)?.Repo);

    [Fact]
    public void Fits_and_inpaint_capabilities()
    {
        Assert.True(ImageModelPreset.Fast.Fits(8)); Assert.False(ImageModelPreset.Pretty.Fits(8)); Assert.True(ImageModelPreset.Best.Fits(12)); Assert.True(ImageModelPreset.Best.Fits(null));
        Assert.False(ImageModelPreset.Best.Inpaint); Assert.True(ImageModelPreset.Fast.Inpaint && ImageModelPreset.Pretty.Inpaint);
        Assert.Same(ImageModelPreset.Best, ImageModelPreset.Find("unsloth/flux-3-image-klein-GGUF"));
    }
}
