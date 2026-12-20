using Sor4.Core.Formats;

namespace Sor4.Core.Tests;

public class ProtoTreeTests
{
    private static byte[] FieldBytes(ProtoField f)
    {
        using var ms = new MemoryStream();
        f.WriteTo(ms);
        return ms.ToArray();
    }

    /// <summary>Charge récursivement tous les sous-messages possibles (pour éprouver le décodage paresseux).</summary>
    private static void LoadDeep(ProtoMessage m, int depth = 0)
    {
        if (depth > 20) return;
        foreach (var f in m.Fields)
            if (f.Wire == WireType.LengthDelimited && f.AsMessage() is { } sub) LoadDeep(sub, depth + 1);
    }

    [Fact]
    public void Synthetique_modifier_un_champ_ne_change_que_lui_et_les_longueurs_parentes()
    {
        // { 1: 5, 9: { 1: 6553600 }, 134: 0 (défaut explicite), 200: "abc" }
        byte[] data = { 0x08, 0x05, 0x4A, 0x04, 0x08, 0x80, 0x80, 0x90, 0x03, 0xB0, 0x08, 0x00, 0xC2, 0x0C, 0x03, 0x61, 0x62, 0x63 };
        // Correction de la longueur du champ 9 : varint 6553600 = 80 80 90 03 (4 octets) + clé 08 = 5 octets.
        data[3] = 0x05;
        var m = ProtoMessage.Parse(data);
        Assert.Equal(data, m.ToBytes());
        Assert.Equal(100.0, ScaledInt.ReadField(m, 9));

        ScaledInt.Write(m.GetMessage(9)!, 300); // 19660800 = 80 80 B0 09
        byte[] after = m.ToBytes();
        byte[] expected = { 0x08, 0x05, 0x4A, 0x05, 0x08, 0x80, 0x80, 0xB0, 0x09, 0xB0, 0x08, 0x00, 0xC2, 0x0C, 0x03, 0x61, 0x62, 0x63 };
        Assert.Equal(expected, after);
        // Le booléen à 0 explicite est conservé.
        Assert.Equal(0UL, ProtoMessage.Parse(after).Get(134)!.Varint);
    }

    [Fact]
    public void Synthetique_longueur_parente_recalculee_et_varint_non_canonique_conserve()
    {
        // { 2: 0x80 0x00 (varint 0 non canonique), 135: { 1: "ab" } }
        byte[] data = { 0x10, 0x80, 0x00, 0xBA, 0x08, 0x04, 0x0A, 0x02, 0x61, 0x62 };
        var m = ProtoMessage.Parse(data);
        Assert.Equal("ab", m.GetPath("135.1")!.String);
        m.GetPath("135.1")!.Bytes = Array.Empty<byte>();
        byte[] expected = { 0x10, 0x80, 0x00, 0xBA, 0x08, 0x02, 0x0A, 0x00 };
        Assert.Equal(expected, m.ToBytes());
    }

    [Fact]
    public void Synthetique_ajout_de_champ_en_ordre_croissant()
    {
        byte[] data = { 0x08, 0x01, 0xC2, 0x0C, 0x00 }; // 1:1, 200:""
        var m = ProtoMessage.Parse(data);
        m.SetVarint(134, 1);
        Assert.Equal(new byte[] { 0x08, 0x01, 0xB0, 0x08, 0x01, 0xC2, 0x0C, 0x00 }, m.ToBytes());
    }

    [Fact]
    public void ScaledInt_negatif_en_complement_a_deux()
    {
        var m = new ProtoMessage();
        ScaledInt.Write(m, -1.5);
        byte[] b = m.ToBytes();
        Assert.Equal(11, b.Length); // clé + varint 10 octets
        Assert.Equal(-1.5, ScaledInt.Read(ProtoMessage.Parse(b)));
    }

    [SampleFact]
    public void Aller_retour_sans_modification_identique_pour_tous_les_CharacterData()
    {
        var bf = Samples.Vanilla();
        int n = 0;
        foreach (var e in bf.OfType("CharacterData"))
        {
            var m = ProtoMessage.Parse(e.Payload);
            LoadDeep(m);
            Assert.False(m.IsModified, e.Name);
            Assert.True(e.Payload.AsSpan().SequenceEqual(m.ToBytes()), e.Name);
            n++;
        }
        Assert.Equal(237, n);
    }

    [SampleFact]
    public void Modifier_la_vie_d_Axel_ne_change_aucun_autre_champ()
    {
        var bf = Samples.Vanilla();
        var e = bf.Find("CharacterData", "characters/sor4_playables/chrsor4axel")!;
        var before = ProtoMessage.Parse(e.Payload);
        var m = ProtoMessage.Parse(e.Payload);
        LoadDeep(m);
        ScaledInt.Write(m.GetMessage(9)!, 250);
        var after = ProtoMessage.Parse(m.ToBytes());

        Assert.Equal(before.Fields.Count, after.Fields.Count);
        for (int i = 0; i < before.Fields.Count; i++)
        {
            Assert.Equal(before.Fields[i].Number, after.Fields[i].Number);
            if (before.Fields[i].Number == 9) continue;
            Assert.Equal(FieldBytes(before.Fields[i]), FieldBytes(after.Fields[i]));
        }
        var hpBefore = before.GetMessage(9)!;
        var hpAfter = after.GetMessage(9)!;
        Assert.Equal(250.0, ScaledInt.Read(hpAfter));
        Assert.Equal(hpBefore.Fields.Count, hpAfter.Fields.Count);
        for (int i = 0; i < hpBefore.Fields.Count; i++)
            if (hpBefore.Fields[i].Number != 1)
                Assert.Equal(FieldBytes(hpBefore.Fields[i]), FieldBytes(hpAfter.Fields[i]));
        // Taille : 6553600 et 16384000 s'encodent tous deux sur 4 octets → même longueur totale.
        Assert.Equal(e.Payload.Length, m.ToBytes().Length);
    }
}
