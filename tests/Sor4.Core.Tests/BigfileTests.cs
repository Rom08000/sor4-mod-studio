using System.Security.Cryptography;
using Sor4.Core.Formats;

namespace Sor4.Core.Tests;

public class BigfileTests
{
    [SampleFact]
    public void Vanilla_A_24326_entrees_et_29_types()
    {
        var bf = Samples.Vanilla();
        Assert.Equal(24326, bf.Entries.Count);
        Assert.Equal(29, bf.Entries.Select(e => e.TypeName).Distinct().Count());
        Assert.Equal(22513, bf.OfType("SpriteData").Count());
        Assert.Equal(237, bf.OfType("CharacterData").Count());
        Assert.NotNull(bf.Find("MetaGameConfigData", "MetaGameConfig"));
        Assert.NotNull(bf.Find("GameplayConfigData", "gameplayconfig"));
    }

    [SampleFact("bigfile.vanilla", "bigfile.vanilla.raw")]
    public void Decompression_identique_au_flux_de_reference()
    {
        byte[] reference = File.ReadAllBytes(Samples.Require("bigfile.vanilla.raw"));
        Assert.Equal(74463279, reference.Length);
        Assert.True(reference.AsSpan().SequenceEqual(Samples.VanillaRaw()));
    }

    [SampleFact]
    public void Reecriture_decompressee_identique_a_l_octet()
    {
        byte[] raw = Samples.VanillaRaw();
        byte[] rewritten = Bigfile.ParseRaw(raw).ToRaw();
        Assert.Equal(raw.Length, rewritten.Length);
        Assert.Equal(SHA256.HashData(raw), SHA256.HashData(rewritten));
    }

    [SampleFact]
    public void Recompression_puis_relecture_identique()
    {
        byte[] raw = Samples.VanillaRaw();
        var bf = Bigfile.ParseRaw(raw);
        byte[] compressed = bf.ToCompressed();
        byte[] back = Bigfile.Decompress(compressed);
        Assert.Equal(SHA256.HashData(raw), SHA256.HashData(back));
        Assert.Equal(24326, Bigfile.LoadCompressed(compressed).Entries.Count);
    }

    [SampleFact("bigfile.vanilla", "bigfile.current")]
    public void Lecture_du_bigfile_modifie_par_un_mod_tiers()
    {
        var current = Bigfile.Load(Samples.Require("bigfile.current"));
        var vanilla = Samples.Vanilla();
        Assert.True(current.Entries.Count > 24000);
        // Noms en double possibles : comparaison par (clé, rang d'occurrence).
        static Dictionary<(string, int), byte[]> Index(Bigfile b)
        {
            var seen = new Dictionary<string, int>();
            var d = new Dictionary<(string, int), byte[]>();
            foreach (var e in b.Entries)
            {
                string k = e.TypeName + "|" + e.Name;
                seen[k] = seen.TryGetValue(k, out int n) ? n + 1 : 0;
                d[(k, seen[k])] = e.Payload;
            }
            return d;
        }
        var v = Index(vanilla);
        int changed = Index(current).Count(kv => !v.TryGetValue(kv.Key, out var p) || !p.AsSpan().SequenceEqual(kv.Value));
        Assert.Equal(418, changed);
        // La réécriture du flux décompressé reste identique à l'octet.
        byte[] raw = Bigfile.DecompressFile(Samples.Require("bigfile.current"));
        Assert.True(raw.AsSpan().SequenceEqual(Bigfile.ParseRaw(raw).ToRaw()));
    }

    [Fact]
    public void Synthetique_aller_retour_et_chaines_unicode()
    {
        var bf = new Bigfile();
        bf.Entries.Add(new BigfileEntry("MetaGameConfigData", "MetaGameConfig", new byte[] { 8, 1 }));
        bf.Entries.Add(new BigfileEntry("LocalizationData", "loc/é€", new byte[300]));
        byte[] raw = bf.ToRaw();
        var back = Bigfile.ParseRaw(raw);
        Assert.Equal(2, back.Entries.Count);
        Assert.Equal("loc/é€", back.Entries[1].Name);
        Assert.Equal(raw, back.ToRaw());
        Assert.Equal(raw, Bigfile.Decompress(Bigfile.Compress(raw)));
        // 'MetaGameConfigData' = 18 caractères = 36 octets : longueur 7 bits = 0x24.
        Assert.Equal(0x24, raw[4]);
    }

    [Fact]
    public void Synthetique_donnees_en_trop_refusees()
    {
        var bf = new Bigfile();
        bf.Entries.Add(new BigfileEntry("T", "n", new byte[] { 1 }));
        byte[] raw = bf.ToRaw().Concat(new byte[] { 0 }).ToArray();
        Assert.Throws<InvalidDataException>(() => Bigfile.ParseRaw(raw));
    }
}
