using Sor4.Core.Levels;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class GameDecorsTests
{
    private static RgbaImage Plain(int w, int h, byte v)
    {
        var px = new byte[w * h * 4];
        for (int i = 0; i < px.Length; i += 4) { px[i] = px[i + 1] = px[i + 2] = v; px[i + 3] = 255; }
        return new RgbaImage(w, h, px, premultiplied: false);
    }

    [Fact]
    public void Pieces_are_put_end_to_end_with_a_soft_seam()
    {
        var map = GameDecors.Assemble(new[] { Plain(900, 100, 0), Plain(900, 100, 200), Plain(600, 100, 100) }, blend: 120);
        Assert.Equal(900 + 900 + 600 - 2 * 120, map.Width);
        Assert.Equal(100, map.Height);
        byte At(int x) => map.Pixels[(50 * map.Width + x) * 4];
        Assert.Equal(0, At(10));
        Assert.InRange(At(900 - 60), 60, 140);          // milieu du fondu entre noir et gris clair
        Assert.Equal(200, At(1200));
        Assert.Equal(100, At(map.Width - 5));
        Assert.Throws<ArgumentException>(() => GameDecors.Assemble(new[] { Plain(500, 100, 0), Plain(500, 90, 0) }));
    }

    [SampleFact]
    public void Flat_stretches_of_the_story_levels_are_found()
    {
        var pieces = GameDecors.Pieces(Samples.Vanilla());
        Assert.True(pieces.Count >= 20, $"{pieces.Count} morceaux");
        Assert.True(pieces.Select(p => p.Decor).Distinct().Count() >= 12);
        Assert.All(pieces, p =>
        {
            Assert.InRange(p.Width, GameDecors.MinPieceWidth / 2, GameDecors.PieceWidth * 2);
            Assert.InRange(p.Depth, 250, 900);
        });
        Assert.Equal(pieces.Count, pieces.Select(p => p.Id).Distinct().Count());
    }
}
