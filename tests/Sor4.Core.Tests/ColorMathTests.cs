using Sor4.Core.Characters;
using Sor4.Core.Textures;

namespace Sor4.Core.Tests;

public class ColorMathTests
{
    [Fact]
    public void Hex_aller_retour_et_codes_invalides()
    {
        var c = ColorMath.ParseHex("#9656D6")!.Value;
        Assert.Equal(270, c.H, 0);
        Assert.Equal("#9656D6", ColorMath.ToHex(c));
        Assert.Equal("#FF0000", ColorMath.ToHex(ColorMath.ParseHex("f00")!.Value));
        Assert.Null(ColorMath.ParseHex("#12345"));
        Assert.Null(ColorMath.ParseHex("bonjour"));
    }

    [Fact]
    public void Couleurs_assorties()
    {
        var h = ColorMath.Harmonies(new Hsv(270, 0.6, 0.84));
        Assert.Equal(new[] { 240.0, 270, 300 }, h[0].Colors.Select(x => x.H));
        Assert.Equal(90, h[1].Colors[1].H, 6);
        Assert.Equal(new[] { 270.0, 30, 150 }, h[3].Colors.Select(x => Math.Round(x.H)));
    }

    [Fact]
    public void La_zone_prend_la_couleur_choisie()
    {
        // 2 pixels rouges (sombre et clair) + 1 gris : le gris ne bouge pas, la moyenne des rouges devient la couleur choisie.
        var img = new RgbaImage(3, 1, new byte[] { 200, 20, 20, 255, 100, 10, 10, 255, 120, 120, 120, 255 }, premultiplied: false);
        var avg = CharacterLook.AverageColor(img, 0, 25);
        var target = ColorMath.ParseHex("#3060C0")!.Value;
        var outImg = CharacterLook.Recolor(img, new[] { CharacterLook.RuleFor(0, avg, target, 25) });
        var a = ColorMath.FromRgb(outImg.Pixels[0], outImg.Pixels[1], outImg.Pixels[2]);
        var b = ColorMath.FromRgb(outImg.Pixels[4], outImg.Pixels[5], outImg.Pixels[6]);
        Assert.Equal(target.H, a.H, 0);
        Assert.Equal(target.V, (a.V + b.V) / 2, 1);      // moyenne = couleur choisie
        Assert.True(a.V > b.V);                           // ombre et reflet gardés
        Assert.Equal(new byte[] { 120, 120, 120 }, outImg.Pixels[8..11]);
    }
}
