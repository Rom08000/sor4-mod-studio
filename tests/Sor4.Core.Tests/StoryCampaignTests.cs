using Sor4.Core.Formats;
using Sor4.Core.Story;
using Sor4.Core.Tweaks;

namespace Sor4.Core.Tests;

public class StoryCampaignTests
{
    private const string L11 = "levels/main_campaign/lvl_stage1_1", L21 = "levels/main_campaign/lvl_stage2_1";
    private const string Bonus = "levels/main_campaign/lvl_bonus1", L13 = "levels/main_campaign/lvl_stage1_3";

    [SampleFact]
    public void Reads_the_twelve_original_chapters()
    {
        var ch = StoryCampaign.ReadChapters(Samples.Vanilla());
        Assert.Equal(12, ch.Count);
        Assert.Equal(new[] { L11, "levels/main_campaign/lvl_stage1_2", "levels/main_campaign/lvl_stage1_3" }, ch[0]);
        Assert.Equal(39, ch.Sum(c => c.Count));
        var levels = StoryCampaign.AvailableLevels(Samples.Vanilla());
        Assert.Contains(levels, l => l.Path == Bonus && !l.Experimental);
        Assert.DoesNotContain(levels, l => l.Path.Contains("/tests/") || l.Path.Contains("/versus/") || l.Path.Contains("/training/"));
    }

    [SampleFact]
    public void A_short_story_is_repeated_up_to_the_12_chapters_the_game_expects()
    {
        var bf = Samples.Vanilla();
        StoryCampaign.Write(bf, new[] { new[] { L13 }, new[] { L21, "levels/main_campaign/lvl_stage2_3" } });
        var ch = StoryCampaign.ReadChapters(Bigfile.ParseRaw(bf.ToRaw()));
        Assert.Equal(12, ch.Count);
        Assert.Equal(new[] { L13 }, ch[0]);
        Assert.Equal(new[] { L21, "levels/main_campaign/lvl_stage2_3" }, ch[1]);
        Assert.Equal(new[] { L13 }, ch[10]);
        Assert.Equal(new[] { L21, "levels/main_campaign/lvl_stage2_3" }, ch[11]);
    }

    [SampleFact]
    public void A_chapter_must_end_on_a_level_that_ends_a_chapter()
    {
        var bf = Samples.Vanilla();
        Assert.True(StoryCampaign.EndsChapter(bf, "levels/main_campaign/lvl_stage1_3"));
        Assert.False(StoryCampaign.EndsChapter(bf, "levels/main_campaign/lvl_stage1_1"));
        Assert.Empty(StoryCampaign.Validate(bf, StoryCampaign.ReadChapters(bf)));
        var errs = StoryCampaign.Validate(bf, new[] { new[] { "levels/main_campaign/lvl_stage1_1" } });
        Assert.Contains(errs, e => e.Contains("planterait"));
        var levels = StoryCampaign.AvailableLevels(bf);
        Assert.True(levels.First(l => l.Path == "levels/main_campaign/lvl_stage1_3").EndsChapter);
        Assert.Contains("🏁", levels.First(l => l.Path == "levels/main_campaign/lvl_stage1_3").Label);
        Assert.NotEmpty(StoryCampaign.CheckEndings(new[] { new[] { "levels/main_campaign/lvl_stage1_1" } }, levels));
        Assert.Empty(StoryCampaign.CheckEndings(new[] { new[] { "levels/main_campaign/lvl_stage1_1", "levels/main_campaign/lvl_stage1_3" } }, levels));
    }

    [SampleFact]
    public void New_map_levels_are_offered_in_the_story_editor()
    {
        var mine = new Sor4.Core.Levels.CustomLevel { Id = "abc", Name = "Ma ville", Map = new Sor4.Core.Levels.NewMapSpec { Stops = { new(), new(), new() } } };
        var levels = StoryCampaign.AvailableLevels(Samples.Vanilla(), new[] { mine });
        var l = Assert.Single(levels, x => x.Group == "Mes niveaux");
        Assert.Equal(mine.StagePath(0), l.Path);
        Assert.Contains("Ma ville", l.Label);
        Assert.Contains("3 étape", l.Label);
    }

    [SampleFact]
    public void Writes_a_second_story_and_keeps_everything_else()
    {
        var bf = Bigfile.ParseRaw(Samples.VanillaRaw());
        var before = bf.Entries.Select(e => e.Payload).ToArray();
        var origin = StoryCampaign.ReadChapters(bf);
        var story = new CustomStory { Name = "Essai", Chapters = origin.Select(c => c.ToList()).ToList() };
        story.Chapters[0] = new() { L21, Bonus, L13 };
        story.Chapters.Add(new() { L11, L13 });                 // 13e chapitre
        var report = TweakEngine.Apply(bf, new TweakSettings { Story = story });
        Assert.Equal(new[] { StoryCampaign.MetaType }, report.ChangedByTweak["histoire"]);

        var reread = Bigfile.ParseRaw(bf.ToRaw());
        var ch = StoryCampaign.ReadChapters(reread);
        Assert.Equal(13, ch.Count);
        Assert.Equal(new[] { L21, Bonus, L13 }, ch[0]);
        Assert.Equal(origin[1], ch[1]);
        Assert.Equal(new[] { L11, L13 }, ch[12]);
        // Seuils de score repris : chapitre 1 garde les siens, le 13e reprend ceux du 12e.
        var meta = ProtoMessage.Parse(reread.OfType(StoryCampaign.MetaType).First().Payload);
        var chapters = meta.GetAll(14).First().AsMessage()!.GetAll(1).Select(f => f.AsMessage()!).ToList();
        Assert.Equal(46800UL, chapters[0].Get(5)!.Varint);
        Assert.Equal(chapters[11].Get(5)!.Varint, chapters[12].Get(5)!.Varint);
        // Rien d'autre ne change.
        for (int i = 0; i < before.Length; i++)
            if (reread.Entries[i].TypeName != StoryCampaign.MetaType) Assert.True(before[i].AsSpan().SequenceEqual(reread.Entries[i].Payload));

        // Revenir à l'histoire d'origine redonne le fichier d'origine à l'octet près pour cette entrée.
        var bf2 = Bigfile.ParseRaw(bf.ToRaw());
        StoryCampaign.Write(bf2, origin.Select(c => (IReadOnlyList<string>)c).ToList());
        var metaIdx = Array.FindIndex(bf.Entries.ToArray(), e => e.TypeName == StoryCampaign.MetaType);
        Assert.True(before[metaIdx].AsSpan().SequenceEqual(bf2.Entries[metaIdx].Payload));
    }

    [SampleFact]
    public void Rejects_unknown_levels_and_empty_chapters()
    {
        var bf = Samples.Vanilla();
        var errors = StoryCampaign.Validate(bf, new List<IReadOnlyList<string>> { new List<string>(), new List<string> { "levels/nope" } });
        Assert.Equal(2, errors.Count);
    }
}
