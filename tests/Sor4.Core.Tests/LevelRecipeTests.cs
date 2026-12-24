using Sor4.Core.Levels;
using Sor4.Core.Story;

namespace Sor4.Core.Tests;

/// <summary>Assistant de création : un niveau complet à partir de tous ses choix.</summary>
public class LevelRecipeTests
{
    private static List<EnemyKind> Kinds() => new[]
    {
        "galsia/chrsor4_l0_galsia", "galsia/chrsor4_l3_bt", "donovan/chrsor4_l0_donovan", "signal/chrsor4_l0_signal_y",
        "cop/chrsor4cop_l0_cop", "diamond/chrsor4_l0_diamond", "raven/chrsor4raven_l0_raven", "karate/chrsor4karate_l7_tiger",
        "bigben/chrsor4bigben_l0_bigben", "koobo/chrsor4baabo", "elite/chrsor4_l0_elite",
    }.Select(p => new EnemyKind("characters/sor4_enemies/" + p, p, "SOR4"))
     .Append(new EnemyKind("characters/sor1_enemies/chrsor1_galsia", "galsia rétro", "SOR1"))
     .Concat(LevelBuilder.Bosses.Select(b => new EnemyKind(b.Path, b.Label, "Boss"))).ToList();

    [Fact]
    public void Every_choice_ends_up_in_the_level()
    {
        var kinds = Kinds();
        var boss = StoryGenerator.FinalOpponents.First(f => LevelBuilder.IsBoss(f.Path) && kinds.Any(k => k.Path == f.Path)).Path;
        var r = new LevelRecipe
        {
            Stops = 6, Difficulty = 3, Retro = true, Final = boss, Loot = CrateLoot.Chicken,
            Ambience = "pluie", Lights = "bougie", Events = new() { StopEvent.Gate, StopEvent.FlameThrowers, StopEvent.DoorBreak },
        };
        var s = new NewMapSpec { WidthPx = NewMapBuilder.WidthFor(6) };
        r.ApplyEnemies(s, kinds, new Random(3));
        r.ApplyEffects(s, "un lieu quelconque", new Random(3));
        Assert.Equal(6, s.Stops.Count);
        Assert.Equal(boss, s.FinalBoss);
        Assert.Contains(s.Stops[^1].Enemies, e => e.Character == boss && e.Count == 1);
        Assert.Contains(s.Stops.Skip(3).SelectMany(st => st.Enemies), e => e.Character.Contains("sor1_"));
        Assert.DoesNotContain(s.Stops.Take(3).SelectMany(st => st.Enemies), e => e.Character.Contains("sor1_"));
        Assert.All(s.Stops, st => { Assert.Equal(CrateLoot.Chicken, st.Loot); Assert.True(st.Crates > 0); });
        Assert.Equal("pluie", s.Ambience);
        Assert.Equal("bougie", s.AutoLights);
        Assert.Equal(new[] { StopEvent.Gate, StopEvent.FlameThrowers }, s.Stops.Where(st => st.Event != StopEvent.None).Select(st => st.Event).OrderBy(e => e));
        Assert.Equal(StopEvent.None, s.Stops[0].Event);
        Assert.Equal(StopEvent.None, s.Stops[^1].Event);
    }

    [Fact]
    public void Nothing_means_nothing_and_harder_means_stronger()
    {
        var kinds = Kinds();
        var none = new LevelRecipe { Stops = 4, Final = "", Ambience = "", Lights = "", Events = new() };
        var s = new NewMapSpec();
        s.Lights.Add(new MapLight { Kind = "torche", XPx = 10, YPx = 900 });
        none.ApplyEnemies(s, kinds, new Random(1));
        none.ApplyEffects(s, "les égouts sous la pluie", new Random(1));
        Assert.Null(s.FinalBoss);
        Assert.DoesNotContain(s.Stops.SelectMany(st => st.Enemies), e => LevelBuilder.IsBoss(e.Character));
        Assert.Null(s.Ambience); Assert.Null(s.AutoLights); Assert.Empty(s.Lights);
        Assert.All(s.Stops, st => Assert.Equal(StopEvent.None, st.Event));

        // Automatique : d'après le lieu ; un décor aux flammes dessinées garde les siennes.
        var auto = new LevelRecipe { Stops = 4 };
        var d = new NewMapSpec();
        d.Lights.Add(new MapLight { Kind = "torche", XPx = 10, YPx = 900 });
        auto.ApplyEnemies(d, kinds, new Random(2));
        auto.ApplyEffects(d, "les égouts sous la pluie", new Random(2));
        Assert.Equal("pluie", d.Ambience);
        Assert.Null(d.AutoLights); Assert.Single(d.Lights);
        Assert.NotNull(d.FinalBoss);

        int Total(int diff) => Enumerable.Range(0, 20).Sum(seed =>
        {
            var x = new NewMapSpec();
            new LevelRecipe { Stops = 5, Difficulty = diff, Final = "" }.ApplyEnemies(x, kinds, new Random(seed));
            return x.Stops.Sum(st => st.Total);
        });
        Assert.True(Total(0) < Total(1) && Total(1) < Total(3));
    }
}
