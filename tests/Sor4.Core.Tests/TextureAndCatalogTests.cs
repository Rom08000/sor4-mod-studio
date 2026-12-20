using Sor4.Core.Catalog;
using Sor4.Core.Formats;

namespace Sor4.Core.Tests;

public class TextureTableTests
{
    [SampleFact("texture_table", "texture_table02", "texture_table08")]
    public void Parcours_complet_des_trois_tables()
    {
        var expected = new Dictionary<string, int> { ["texture_table"] = 13721, ["texture_table02"] = 10772, ["texture_table08"] = 1309 };
        foreach (var (file, count) in expected)
        {
            var t = TextureTable.Load(Samples.Require(file));
            Assert.Equal(count, t.Entries.Count);
            Assert.All(t.Entries, e => { Assert.True(e.Offset >= 0); Assert.True(e.Size > 0); Assert.False(string.IsNullOrEmpty(e.Name)); });
            // Somme cohérente : les tailles cumulées tiennent dans la zone adressée.
            Assert.True(t.TotalSize <= t.MaxEnd, file);
            Assert.Contains(t.Entries, e => e.Offset == 0);
        }
        var main = TextureTable.Load(Samples.Require("texture_table"));
        Assert.Equal(new TextureEntry("blank", 0, 76), main.Entries[0]);
    }

    [Fact]
    public void Synthetique_entree_tronquee_refusee()
    {
        using var ms = new MemoryStream();
        BinaryStrings.WriteString(ms, "blank");
        ms.Write(new byte[12]);
        Assert.Single(TextureTable.Parse(ms.ToArray()).Entries);
        ms.Write(new byte[] { 2, 0x61, 0 });
        Assert.Throws<InvalidDataException>(() => TextureTable.Parse(ms.ToArray()));
    }
}

public class GameBananaTests
{
    private static string Fixture(string name) => File.ReadAllText(Path.Combine(AppContext.BaseDirectory, "Fixtures", name));

    [Fact]
    public void Liste_les_plus_telecharges()
    {
        var page = GameBananaClient.ParseList(Fixture("gamebanana_index.json"));
        Assert.Equal(405, page.TotalCount);
        Assert.Equal(2, page.Mods.Count);
        var m = page.Mods[0];
        Assert.Equal(473047, m.Id);
        Assert.Equal("Streets of Rage 4: REIGNITED", m.Name);
        Assert.Equal("FuzzYD", m.Submitter);
        Assert.Equal("Other/Misc", m.Category);
        Assert.Equal("https://gamebanana.com/mods/473047", m.ProfileUrl);
        Assert.Equal("https://images.gamebanana.com/img/ss/mods/220-90_68a171bf449db.jpg", m.ThumbnailUrl);
        Assert.True(m.ViewCount > 0);
        Assert.Equal("SOR4 Shiva", page.Mods[1].Name);
    }

    [Fact]
    public void Resultats_de_recherche()
    {
        var page = GameBananaClient.ParseList(Fixture("gamebanana_search.json"));
        Assert.Equal(61, page.TotalCount);
        Assert.Equal("SoR 4 Young Axel Skin Mod", page.Mods[0].Name);
        Assert.All(page.Mods, m => Assert.True(m.Id > 0));
    }

    [Fact]
    public void Fiche_detaillee_et_fichiers()
    {
        var d = GameBananaClient.ParseDetails(Fixture("gamebanana_profile_473047.json"));
        Assert.Equal("Streets of Rage 4: REIGNITED", d.Name);
        var f = Assert.Single(d.Files);
        Assert.Equal("sor4-reignited-v210.zip", f.FileName);
        Assert.Equal(5300404, f.Size);
        Assert.Equal("https://gamebanana.com/dl/1940143", f.DownloadUrl);
        Assert.False(string.IsNullOrWhiteSpace(d.PlainText));
        Assert.DoesNotContain("<", d.PlainText.Replace("<-", ""));
    }

    [Fact]
    public void Construction_des_adresses()
    {
        Assert.Equal("https://gamebanana.com/apiv11/Mod/Index?_nPerpage=20&_nPage=2&_aFilters%5BGeneric_Game%5D=8173&_sSort=Generic_Newest",
            GameBananaClient.BuildListUrl(GameBananaSort.Newest, 2, 20, null));
        Assert.Contains("Util/Search/Results", GameBananaClient.BuildListUrl(GameBananaSort.MostDownloaded, 1, 20, "axel blaze"));
        Assert.Contains("_sSearchString=axel%20blaze", GameBananaClient.BuildListUrl(GameBananaSort.MostDownloaded, 1, 20, "axel blaze"));
    }
}
