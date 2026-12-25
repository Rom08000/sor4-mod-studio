using Sor4.Core.Story;
using Sor4.Core.Textures;
using Xunit;

namespace Sor4.Core.Tests;

public class ChainedMapTests
{
    private static RgbaImage Solid(int w, int h, byte r, byte g, byte b)
    {
        var px = new byte[w * h * 4];
        for (int i = 0; i < px.Length; i += 4) { px[i] = r; px[i + 1] = g; px[i + 2] = b; px[i + 3] = 255; }
        return new RgbaImage(w, h, px, false);
    }

    [Fact]
    public void Floor_line_matches_the_walkable_band()
    {
        // Le sol de l'image (30 % du bas) tombe sur la bande jouable par défaut (420 px sur 1 400).
        Assert.Equal(420, (int)Math.Round((1 - ChainedMap.FloorLine) * 1400));
        var g = ChainedMap.Guide(1792, 768, 3);
        int floor = (int)Math.Round(768 * ChainedMap.FloorLine);
        int i = (floor * 1792 + 900) * 4;
        Assert.InRange(g.Pixels[i], 60, 120); // bordure sombre exactement à la ligne du sol
    }

    [Fact]
    public void Next_guide_keeps_the_end_of_the_previous_image()
    {
        var prev = Solid(1792, 768, 10, 20, 30);
        prev.Pixels[(5 * 1792 + 1791) * 4] = 200;
        var g = ChainedMap.NextGuide(prev);
        int keep = ChainedMap.Keep(1792);
        Assert.Equal(200, g.Pixels[(5 * 1792 + keep - 1) * 4]);
    }

    [Fact]
    public void Stitch_overlaps_by_the_kept_band_and_colors_are_matched()
    {
        int keep = ChainedMap.Keep(1792);
        var a = Solid(1792, 768, 100, 100, 100);
        var b = ChainedMap.MatchColors(Solid(1792, 768, 160, 160, 160), a);
        Assert.Equal(100, b.Pixels[0]);
        var map = ChainedMap.Stitch(new[] { a, b, b });
        Assert.Equal(1792 + 2 * (1792 - keep), map.Width);
        Assert.Equal(1400, ChainedMap.ToMap(map, 7000).Height);
        Assert.Equal(7000, ChainedMap.ToMap(map, 7000).Width);
        Assert.True(ChainedMap.PartsFor(7000, 1792, 768) * (1792 - keep) * 1400 / 768 + keep * 1400 / 768 >= 7000);
    }

    [Fact]
    public void Images_per_map_setting_drives_the_count_and_length()
    {
        // Automatique : autant d'images que la largeur l'exige, largeur inchangée.
        var auto = ChainedMap.Plan(12000, 0, 1792, 768, 4000, 40000);
        Assert.Equal((ChainedMap.PartsFor(12000, 1792, 768), 12000), auto);
        // Plus d'images : la carte s'allonge pour toutes les montrer.
        var many = ChainedMap.Plan(12000, 10, 1792, 768, 4000, 40000);
        Assert.Equal(10, many.Parts);
        Assert.Equal(ChainedMap.WidthOf(10, 1792, 768), many.Width);
        Assert.True(many.Width > 12000);
        Assert.Equal(10, ChainedMap.PartsFor(many.Width, 1792, 768));
        // Moins d'images : largeur gardée (la fin est complétée), nombre respecté.
        Assert.Equal((2, 12000), ChainedMap.Plan(12000, 2, 1792, 768, 4000, 40000));
        Assert.Equal(12, ChainedMap.Plan(12000, 40, 1792, 768, 4000, 40000).Parts);
    }
}
