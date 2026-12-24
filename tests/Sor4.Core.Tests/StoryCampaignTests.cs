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
    public void A_short_story_goes_to_campaign_2_and_is_completed_with_the_original_chapters()
    {
        var bf = Samples.Vanilla();
        var origin = StoryCampaign.ReadChapters(bf);
        Assert.Empty(StoryCampaign.ReadCustomChapters(bf));
        StoryCampaign.Write(bf, new[] { new[] { L13 }, new[] { L21, "levels/main_campaign/lvl_stage2_3" } });
        var re = Bigfile.ParseRaw(bf.ToRaw());
        Assert.Equal(origin, StoryCampaign.ReadChapters(re));          // histoire d'origine intacte
        var ch = StoryCampaign.ReadCustomChapters(re);
        Assert.Equal(12, ch.Count);
        Assert.Equal(new[] { L13 }, ch[0]);
        Assert.Equal(new[] { L21, "levels/main_campaign/lvl_stage2_3" }, ch[1]);
        for (int i = 2; i < 12; i++) Assert.Equal(origin[i], ch[i]);  // la fin = chapitres d'origine de même rang
        var meta = ProtoMessage.Parse(re.OfType(StoryCampaign.MetaType).First().Payload);
        Assert.Equal(3, meta.GetAll(14).Count());
        // Réécrire la même histoire ne change rien ; une autre remplace la campagne n° 2 sans en ajouter.
        Assert.False(StoryCampaign.Write(re, ch));
        Assert.True(StoryCampaign.Write(re, new[] { new[] { L21, "levels/main_campaign/lvl_stage2_3" } }));
        Assert.Equal(3, ProtoMessage.Parse(re.OfType(StoryCampaign.MetaType).First().Payload).GetAll(14).Count());
    }

    [SampleFact]
    public void The_main_menu_gets_custom_labels_chapter_titles_and_layout()
    {
        var bf = Samples.Vanilla();
        var lv = new Sor4.Core.Levels.CustomLevel { Id = "abc", Name = "Carte neuve" };
        var chapters = new List<IReadOnlyList<string>> { new[] { lv.StagePath(0) }, new[] { L21, "levels/main_campaign/lvl_stage2_3" } };
        var changed = StoryMenu.Apply(bf, chapters, new Dictionary<string, string> { [lv.StagePath(0)] = lv.Name });
        Assert.Contains(StoryMenu.LocType, changed);
        Assert.Contains(StoryMenu.GuiType, changed);
        var re = Bigfile.ParseRaw(bf.ToRaw());
        var langs = ProtoMessage.Parse(re.OfType(StoryMenu.LocType).First().Payload).GetAll(1).Select(f => f.AsMessage()!)
            .ToDictionary(l => l.Get(1)!.String, l => l.GetAll(2).Select(f => f.AsMessage()!).GroupBy(x => x.Get(1)!.String).ToDictionary(g => g.Key, g => g.First().Get(2)!.String));
        Assert.Equal("HISTOIRE PERSO", langs["fr"]["JOIN"]);
        Assert.Equal("NIVEAUX PERSO", langs["fr"]["QUIT_ONLINE_SESSION"]);
        Assert.Equal("CUSTOM STORY", langs["en"]["JOIN"]);
        Assert.Equal("CARTE NEUVE", langs["fr"]["DBG_STAGE1"]);
        Assert.Equal("CARTE NEUVE", langs["en"]["CHALLENGE_NAME_2_0"]);
        Assert.Equal(langs["fr"]["STAGE_2"], langs["fr"]["DBG_STAGE2"]);  // niveau d'origine : nom du chapitre d'origine
        Assert.Equal(langs["en"]["STAGE_2"], langs["en"]["CHALLENGE_NAME_2_1"]);
        Assert.Equal(1351, re.Find(StoryMenu.GuiType, StoryMenu.MainMenu)!.Payload.Length);
        // Deuxième passage : plus rien à changer.
        Assert.Empty(StoryMenu.Apply(re, chapters, new Dictionary<string, string> { [lv.StagePath(0)] = lv.Name }));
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
    public void Writes_the_custom_story_and_keeps_everything_else()
    {
        var bf = Bigfile.ParseRaw(Samples.VanillaRaw());
        var before = bf.Entries.Select(e => e.Payload).ToArray();
        var origin = StoryCampaign.ReadChapters(bf);
        var story = new CustomStory { Name = "Essai", Chapters = origin.Select(c => c.ToList()).ToList() };
        story.Chapters[0] = new() { L21, Bonus, L13 };
        story.Chapters.Add(new() { L11, L13 });                 // 13e chapitre
        var report = TweakEngine.Apply(bf, new TweakSettings { Story = story });
        Assert.Contains(StoryCampaign.MetaType, report.ChangedByTweak["histoire"]);

        var reread = Bigfile.ParseRaw(bf.ToRaw());
        Assert.Equal(origin, StoryCampaign.ReadChapters(reread));
        var ch = StoryCampaign.ReadCustomChapters(reread);
        Assert.Equal(13, ch.Count);
        Assert.Equal(new[] { L21, Bonus, L13 }, ch[0]);
        Assert.Equal(origin[1], ch[1]);
        Assert.Equal(new[] { L11, L13 }, ch[12]);
        // Seuils de score repris : chapitre 1 garde ceux du chapitre d'origine 1, le 13e reprend ceux du 12e.
        var meta = ProtoMessage.Parse(reread.OfType(StoryCampaign.MetaType).First().Payload);
        var camps = meta.GetAll(14).Select(f => f.AsMessage()!).ToList();
        var chapters = camps[StoryCampaign.CustomCampaign].GetAll(1).Select(f => f.AsMessage()!).ToList();
        Assert.Equal(46800UL, chapters[0].Get(5)!.Varint);
        Assert.Equal(chapters[11].Get(5)!.Varint, chapters[12].Get(5)!.Varint);
        // Les deux campagnes du jeu sont intactes à l'octet près.
        var vanillaCamps = ProtoMessage.Parse(before[Array.FindIndex(bf.Entries.ToArray(), e => e.TypeName == StoryCampaign.MetaType)]).GetAll(14).ToList();
        for (int i = 0; i < 2; i++) Assert.True(vanillaCamps[i].Bytes.AsSpan().SequenceEqual(meta.GetAll(14).ElementAt(i).Bytes));
        // Rien d'autre ne change (hors textes et mise en page du menu).
        for (int i = 0; i < before.Length; i++)
            if (reread.Entries[i].TypeName is not (StoryCampaign.MetaType or StoryMenu.LocType or StoryMenu.GuiType))
                Assert.True(before[i].AsSpan().SequenceEqual(reread.Entries[i].Payload));
    }

    [SampleFact]
    public void Rejects_unknown_levels_and_empty_chapters()
    {
        var bf = Samples.Vanilla();
        var errors = StoryCampaign.Validate(bf, new List<IReadOnlyList<string>> { new List<string>(), new List<string> { "levels/nope" } });
        Assert.Equal(2, errors.Count);
    }
}
