using System.Security.Cryptography;
using Sor4.Core.Update;

namespace Sor4.Core.Tests;

public class UpdateCheckerTests
{
    private const string Json = """
    [
      {"tag_name":"v0.2.0","draft":true,"html_url":"x","body":"","assets":[{"name":"SOR4ModStudio.exe","size":1,"browser_download_url":"https://d/0.2.0"}]},
      {"tag_name":"v0.1.10","draft":false,"prerelease":true,"html_url":"https://p/0.1.10","body":"Notes","assets":[
        {"name":"autre.zip","size":5,"browser_download_url":"https://d/zip"},
        {"name":"SOR4ModStudio.exe","size":3,"digest":"sha256:ABCDEF","browser_download_url":"https://d/0.1.10"}]},
      {"tag_name":"v0.1.3","draft":false,"html_url":"https://p/0.1.3","body":"","assets":[{"name":"SOR4ModStudio.exe","size":2,"browser_download_url":"https://d/0.1.3"}]},
      {"tag_name":"v0.1.9","draft":false,"html_url":"https://p/0.1.9","body":"","assets":[]}
    ]
    """;

    [Theory]
    [InlineData("v0.1.2", "0.1.2")]
    [InlineData("0.1.2+a9290cfc", "0.1.2")]
    [InlineData("V1.0", "1.0.0")]
    [InlineData("0.1.2-beta", "0.1.2")]
    public void ParseVersion_Lit_Les_Formats(string text, string expected) =>
        Assert.Equal(Version.Parse(expected), UpdateChecker.ParseVersion(text));

    [Fact]
    public void ParseVersion_Illisible_Null() => Assert.Null(UpdateChecker.ParseVersion("nightly"));

    [Fact]
    public void Pick_Prend_La_Plus_Haute_Publiee_Avec_Exe()
    {
        var u = UpdateChecker.Pick(Json, new Version(0, 1, 2))!;
        // 0.2.0 est un brouillon, 0.1.9 n'a pas d'exe ; 0.1.10 > 0.1.3 (comparaison numérique, pas alphabétique).
        Assert.Equal(new Version(0, 1, 10), u.Version);
        Assert.Equal("https://d/0.1.10", u.DownloadUrl);
        Assert.Equal(3, u.Size);
        Assert.Equal("abcdef", u.Sha256);
        // Notes de toutes les versions sautées (0.1.10, 0.1.9, 0.1.3), la plus récente d'abord ; jamais le brouillon.
        Assert.StartsWith("## 0.1.10\nNotes", u.Notes);
        Assert.True(u.Notes.IndexOf("## 0.1.9") < u.Notes.IndexOf("## 0.1.3"));
        Assert.DoesNotContain("0.2.0", u.Notes);
        Assert.Equal("Notes", UpdateChecker.Pick(Json, new Version(0, 1, 9))!.Notes);
    }

    [Fact]
    public void Notes_lisibles_pour_la_bulle()
    {
        var l = UpdateChecker.ReadableNotes("## 0.2.2\n### Corrigé\n- 🚪 **Grille** au milieu de [nulle part](https://x)\n\n`code`");
        Assert.Equal(("0.2.2", true), l[0]);
        Assert.Equal(("Corrigé", true), l[1]);
        Assert.Equal(("• 🚪 Grille au milieu de nulle part", false), l[2]);
        Assert.Equal(("code", false), l[3]);
    }

    [Fact]
    public void Pick_Deja_A_Jour_Null()
    {
        Assert.Null(UpdateChecker.Pick(Json, new Version(0, 1, 10)));
        Assert.Null(UpdateChecker.Pick("[]", new Version(0, 1, 0)));
    }

    [Fact]
    public void Verify_Refuse_Taille_Ou_Empreinte_Differente_Et_Accepte_La_Bonne()
    {
        using var tmp = new TempDir();
        string f = Path.Combine(tmp.Path, "a.exe");
        byte[] data = { 1, 2, 3 };
        string sha = Convert.ToHexString(SHA256.HashData(data)).ToLowerInvariant();

        File.WriteAllBytes(f, data);
        UpdateChecker.Verify(f, new UpdateInfo(new Version(1, 0, 0), "v1", "", 3, sha, "", ""));
        Assert.True(File.Exists(f));

        Assert.Throws<InvalidDataException>(() => UpdateChecker.Verify(f, new UpdateInfo(new Version(1, 0, 0), "v1", "", 4, sha, "", "")));
        Assert.False(File.Exists(f));

        File.WriteAllBytes(f, data);
        Assert.Throws<InvalidDataException>(() => UpdateChecker.Verify(f, new UpdateInfo(new Version(1, 0, 0), "v1", "", 3, new string('0', 64), "", "")));
        Assert.False(File.Exists(f));
    }

    [Fact]
    public void SwapExecutable_Remplace_Et_Garde_L_Ancien_Puis_Nettoie()
    {
        using var tmp = new TempDir();
        string cur = Path.Combine(tmp.Path, "SOR4ModStudio.exe"), neu = Path.Combine(tmp.Path, "new.exe");
        File.WriteAllText(cur, "ancien");
        File.WriteAllText(neu, "nouveau");
        UpdateChecker.SwapExecutable(cur, neu);
        Assert.Equal("nouveau", File.ReadAllText(cur));
        Assert.Equal("ancien", File.ReadAllText(cur + ".old"));
        Assert.False(File.Exists(neu));
        UpdateChecker.CleanupOld(cur);
        Assert.False(File.Exists(cur + ".old"));
    }

    [Fact]
    public void SwapExecutable_Echec_Remet_L_Ancien()
    {
        using var tmp = new TempDir();
        string cur = Path.Combine(tmp.Path, "SOR4ModStudio.exe");
        File.WriteAllText(cur, "ancien");
        Assert.ThrowsAny<IOException>(() => UpdateChecker.SwapExecutable(cur, Path.Combine(tmp.Path, "absent.exe")));
        Assert.Equal("ancien", File.ReadAllText(cur));
    }
}
