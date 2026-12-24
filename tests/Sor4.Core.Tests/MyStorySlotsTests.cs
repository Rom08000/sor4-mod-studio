using Sor4.Core.Levels;

namespace Sor4.Core.Tests;

public class MyStorySlotsTests
{
    private static List<CustomLevel> Levels(int n) => Enumerable.Range(1, n).Select(i => new CustomLevel { Id = "n" + i, Name = "Niveau " + i }).ToList();

    [Fact]
    public void First_time_takes_the_first_12_levels_then_keeps_the_choice()
    {
        var lv = Levels(15);
        Assert.Equal(lv.Take(12).Select(l => l.Id), MyStorySlots.Normalize(null, lv));
        Assert.Equal(new[] { "n3", "n1" }, MyStorySlots.Normalize(new[] { "n3", "gone", "n1", "n3" }, lv));
        Assert.Equal(12, MyStorySlots.Normalize(lv.Select(l => l.Id).ToList(), lv).Count);
    }

    [Fact]
    public void Dropping_places_swaps_and_never_exceeds_12()
    {
        var slots = new List<string> { "a", "b", "c" };
        Assert.True(MyStorySlots.Place(slots, "x", 1));          // depuis la liste : remplace
        Assert.Equal(new[] { "a", "x", "c" }, slots);
        Assert.True(MyStorySlots.Place(slots, "c", 0));          // entre chapitres : échange
        Assert.Equal(new[] { "c", "x", "a" }, slots);
        Assert.True(MyStorySlots.Place(slots, "y", 9));          // place libre : à la suite
        Assert.Equal(new[] { "c", "x", "a", "y" }, slots);
        Assert.False(MyStorySlots.Place(slots, "y", 11));
        Assert.True(MyStorySlots.Place(slots, "c", 11));         // chapitre posé sur une place libre : passe en dernier
        Assert.Equal(new[] { "x", "a", "y", "c" }, slots);
        var full = Enumerable.Range(0, 12).Select(i => "f" + i).ToList();
        Assert.False(MyStorySlots.AddIfRoom(full, "z"));
        Assert.True(MyStorySlots.Place(full, "z", 4));
        Assert.Equal(12, full.Count);
        Assert.True(MyStorySlots.Remove(full, "z"));
        Assert.Equal(11, full.Count);
    }

    [Fact]
    public void Chapters_follow_the_slots()
    {
        var lv = Levels(3);
        var ch = MyStorySlots.Chapters(new[] { "n2", "n1" }, lv);
        Assert.Equal(2, ch.Count);
        Assert.Equal(lv[1].StagePaths(), ch[0]);
    }
}
