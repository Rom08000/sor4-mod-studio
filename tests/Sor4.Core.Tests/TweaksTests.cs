using Sor4.Core.Formats;
using Sor4.Core.Tweaks;

namespace Sor4.Core.Tests;

public class TweaksTests
{
    private const string Roo = "characters/sor3_playables/chrsor3roo";
    private const string Shiva3 = "characters/sor3_playables/chrsor3shiva";
    private const string Zan = "characters/sor3_playables/chrsor3zan";

    // Le bigfile contient des noms en double (ex. FeedbackData) : instantané par position.
    private sealed class Snap
    {
        public readonly byte[][] Payloads;
        private readonly Bigfile _bf;
        public Snap(Bigfile bf) { _bf = bf; Payloads = bf.Entries.Select(e => e.Payload.ToArray()).ToArray(); }
        public byte[] this[string key]
        {
            get
            {
                int i = _bf.Entries.FindIndex(e => e.TypeName + "|" + e.Name == key);
                return Payloads[i];
            }
        }
    }

    private static Snap Snapshot(Bigfile bf) => new(bf);

    private static void AssertNonPlayablesUnchanged(Bigfile bf, Snap before)
    {
        for (int i = 0; i < bf.Entries.Count; i++)
        {
            var e = bf.Entries[i];
            if (CharacterCatalog.IsPlayable(e)) continue;
            Assert.True(before.Payloads[i].AsSpan().SequenceEqual(e.Payload), e.Name);
        }
    }

    [SampleFact]
    public void Vanilla_21_jouables_vie_100_et_armes()
    {
        var chars = CharacterCatalog.Read(Samples.Vanilla());
        Assert.Equal(21, chars.Count);
        Assert.DoesNotContain(chars, c => c.EntryName.Contains("special") || c.EntryName.Contains("ultra"));
        Assert.All(chars, c => Assert.Equal(100.0, c.MaxHealth));
        Assert.False(chars.Single(c => c.EntryName == Roo).CanPickupWeapons);
        Assert.False(chars.Single(c => c.EntryName == Shiva3).CanPickupWeapons);
        Assert.All(chars.Where(c => c.EntryName != Roo && c.EntryName != Shiva3), c => Assert.True(c.CanPickupWeapons, c.EntryName));
        Assert.Equal("objects/pickup_zan_ball", chars.Single(c => c.EntryName == Zan).WeaponReplacement);
        Assert.All(chars.Where(c => c.EntryName != Zan), c => Assert.Equal("", c.WeaponReplacement));
        Assert.Equal("Roo (SOR3)", chars.Single(c => c.EntryName == Roo).DisplayName);
        Assert.Equal("Estel (SOR4)", chars.Single(c => c.EntryName.EndsWith("estel_playable")).DisplayName);
    }

    [SampleFact]
    public void Armes_pour_tous()
    {
        var bf = Samples.Vanilla();
        var before = Snapshot(bf);
        var report = TweakEngine.Apply(bf, TweakSettings.WeaponsForAll(bf));
        Assert.Equal(new[] { Roo, Shiva3 }.OrderBy(x => x), report.ChangedByTweak["armes"].OrderBy(x => x));

        foreach (var c in CharacterCatalog.Read(bf)) Assert.True(c.CanPickupWeapons, c.EntryName);
        AssertNonPlayablesUnchanged(bf, before);

        // Shiva (SOR3) : seul le champ 134 change. Roo : le champ 134, plus des coups d'arme ajoutés après les siens.
        foreach (var name in new[] { Roo, Shiva3 })
        {
            var oldMsg = ProtoMessage.Parse(before["CharacterData|" + name]);
            var newMsg = ProtoMessage.Parse(bf.Find("CharacterData", name)!.Payload);
            var oldOthers = oldMsg.Fields.Where(f => f.Number != 134 && f.Number != 99).Select(Bytes).ToList();
            var newOthers = newMsg.Fields.Where(f => f.Number != 134 && f.Number != 99).Select(Bytes).ToList();
            Assert.Equal(oldOthers, newOthers);
            var oldMoves = oldMsg.GetAll(99).Select(Bytes).ToList();
            var newMoves = newMsg.GetAll(99).Select(Bytes).ToList();
            Assert.Equal(oldMoves, newMoves.Take(oldMoves.Count).ToList());
            Assert.Equal(1UL, newMsg.Get(134)!.Varint);
            Assert.Single(newMsg.GetAll(134));
            if (name == Shiva3) Assert.Equal(oldMoves.Count, newMoves.Count);
        }

        // Roo reçoit les coups d'arme d'Axel (SOR3) pour lesquels il a déjà une animation dans le jeu.
        var rooMsg = ProtoMessage.Parse(bf.Find("CharacterData", Roo)!.Payload);
        Assert.True(WeaponMoves.HasWeaponMoves(rooMsg));
        var rooAnims = WeaponMoves.AnimationNames(bf, rooMsg);
        var added = rooMsg.GetAll(99).Skip(40).Select(f => f.AsMessage()!.Get(1)!.String).ToList();
        Assert.Equal(new[] { "WeaponAttack", "WeaponAttackKnife", "WeaponThrow", "WeaponThrowAir", "WeaponThrowKnife" },
                     added.OrderBy(x => x, StringComparer.Ordinal).ToArray());
        Assert.All(added, n => Assert.Contains(n, rooAnims));
        // Copie à l'octet des coups du donneur.
        var donor = ProtoMessage.Parse(bf.Find("CharacterData", WeaponMoves.Donor)!.Payload).GetAll(99)
            .ToDictionary(f => f.AsMessage()!.Get(1)!.String, Bytes);
        foreach (var f in rooMsg.GetAll(99).Skip(40)) Assert.Equal(donor[f.AsMessage()!.Get(1)!.String], Bytes(f));

        // Shiva (SOR3) n'a aucune animation d'arme : elle ramasse mais ne peut pas frapper (signalé, pas inventé).
        Assert.False(WeaponMoves.HasWeaponMoves(ProtoMessage.Parse(bf.Find("CharacterData", Shiva3)!.Payload)));
        // Tous les autres jouables avaient déjà leurs coups d'arme dans le jeu de base.
        foreach (var e in CharacterCatalog.Playables(bf).Where(e => e.Name != Shiva3))
            Assert.True(WeaponMoves.HasWeaponMoves(ProtoMessage.Parse(e.Payload)), e.Name);

        // Réappliquer sur un fichier déjà modifié n'ajoute rien.
        var again = TweakEngine.Apply(bf, TweakSettings.WeaponsForAll(bf));
        Assert.Empty(again.ChangedByTweak["armes"]);
        // Les jouables qui pouvaient déjà ramasser sont strictement inchangés.
        foreach (var e in CharacterCatalog.Playables(bf).Where(e => e.Name != Roo && e.Name != Shiva3))
            Assert.True(before[e.TypeName + "|" + e.Name].AsSpan().SequenceEqual(e.Payload), e.Name);
    }

    [SampleFact]
    public void Essai_Shiva4_garde_les_armes()
    {
        var bf = Samples.Vanilla();
        var before = Snapshot(bf);
        string shiva = ShivaHoldsWeaponsTweak.Shiva;
        var old = ProtoMessage.Parse(before["CharacterData|" + shiva]);
        Assert.False(WeaponMoves.HasWeaponAttack(old));     // d'origine : seulement des lancers
        Assert.Equal(1UL, old.Get(165)!.Varint);

        var report = TweakEngine.Apply(bf, new TweakSettings { ShivaHoldsWeapons = true });
        Assert.Equal(new[] { shiva, ShivaHoldsWeaponsTweak.ShivaSprite }, report.ChangedByTweak["shiva-armes"]);
        // Animation « PickupWeapon » : l'événement de lâcher (24) disparaît de l'image 20, l'effet visuel (26) et le reste restent.
        static ProtoMessage Pick(byte[] payload) => ProtoMessage.Parse(payload).GetAll(1).Select(f => f.AsMessage()!).Single(a => a.Get(1)?.String == "PickupWeapon");
        var pickOld = Pick(before["AnimatedSpriteData|" + ShivaHoldsWeaponsTweak.ShivaSprite]);
        var sprNew = ProtoMessage.Parse(bf.Find("AnimatedSpriteData", ShivaHoldsWeaponsTweak.ShivaSprite)!.Payload);
        var animNames = sprNew.GetAll(1).Select(f => f.AsMessage()!.Get(1)!.String).ToList();
        Assert.DoesNotContain("PickupWeapon", animNames);   // le jeu doit prendre « Pickup », toujours présent
        Assert.Contains("Pickup", animNames);
        Assert.Equal(75, animNames.Count);
        Assert.Contains(ShivaHoldsWeaponsTweak.StrikeAnimation, animNames);
        // Lancer : 33 images de « PickupWeapon » d'origine, lâcher (24) à l'image 20, aucun point d'arme à 0.
        var thrNew = sprNew.GetAll(1).Select(f => f.AsMessage()!).Single(a => a.Get(1)?.String == "WeaponThrow");
        var thrFrames = thrNew.GetAll(3).Select(f => f.AsMessage()!).ToList();
        Assert.Equal(33, thrFrames.Count);
        Assert.Equal(new[] { 20 }, thrFrames.Select((f, i) => (f, i)).Where(x => x.f.Get(3) is { } ev && Convert.ToHexString(ev.Bytes.ToArray()).Contains("C201")).Select(x => x.i));
        Assert.All(thrFrames, f => Assert.NotEqual(0UL, f.Get(5)!.AsMessage()!.GetPath("1.2.1")!.Varint));
        // Frappe : 22 images, aucun lâcher, zone de frappe à partir de la poussée (image 8).
        var strikeAnim = sprNew.GetAll(1).Select(f => f.AsMessage()!).Single(a => a.Get(1)?.String == ShivaHoldsWeaponsTweak.StrikeAnimation);
        Assert.Equal(22, strikeAnim.GetAll(3).Count());
        Assert.DoesNotContain("C201", Convert.ToHexString(strikeAnim.ToBytes()));
        // 0.1.14/0.1.15 : arme horizontale (angle 0) de la poussée (image 8) à l'avant-dernière image, centrée sur la main tendue.
        var sf = strikeAnim.GetAll(3).Select(f => f.AsMessage()!.Get(5)!.AsMessage()!).ToList();
        for (int i = 8; i < sf.Count - 1; i++)
        {
            Assert.Equal(0UL, sf[i].GetPath("2.1")!.Varint);
            Assert.Equal((ulong)Math.Round(1.4 * 65536), sf[i].GetPath("1.1.1")!.Varint);
            Assert.Equal((ulong)Math.Round(2.6 * 65536), sf[i].GetPath("1.2.1")!.Varint);
        }
        for (int i = 0; i < 8; i++)                            // 0.1.17 : préparation à l'horizontale, à la hanche (Stand)
            Assert.Equal(0UL, sf[i].GetPath("2.1")?.Varint ?? 0UL);
        Assert.Contains(strikeAnim.GetAll(4).Select(b => b.AsMessage()!), b => b.Get(2)!.Varint == 0 && b.Get(3)!.Varint == 8);
        Assert.Contains(strikeAnim.GetAll(4).Select(b => b.AsMessage()!), b => b.Get(2)!.Varint == 3 && b.Get(4)!.Varint == 22);
        var own = ProtoMessage.Parse(bf.Find("CharacterData", shiva)!.Payload).GetAll(99).Select(f => f.AsMessage()!).Single(m => m.Get(1)!.String == "WeaponAttack");
        Assert.Equal(ShivaHoldsWeaponsTweak.StrikeAnimation, own.Get(5)!.String);
        // 0.1.13 : un seul enchaînement à la touche de frappe, vers lui-même, à l'image 12 (pas Claw2).
        var strikeLinks = own.GetAll(7).Select(l => l.AsMessage()!).Where(l => l.Get(2)!.Varint == 1).ToList();
        Assert.Single(strikeLinks);
        Assert.Equal("WeaponAttack", strikeLinks[0].Get(1)!.String);
        Assert.Equal(12UL << 16, strikeLinks[0].Get(4)!.AsMessage()!.Get(1)!.Varint);
        Assert.False(ShivaHoldsWeaponsTweak.ChainStrikeToItself(own));   // idempotent
        // Lâcher d'arme (événement 24) : retiré de Stand, Walk, Jump…, gardé dans les lancers et les coups spéciaux.
        bool Releases(string anim) => sprNew.GetAll(1).Select(f => f.AsMessage()!).Single(a => a.Get(1)?.String == anim).GetAll(3)
            .Any(f => f.AsMessage()!.Get(3) is { } ev && Convert.ToHexString(ev.AsMessage()!.ToBytes()).Contains("C201"));
        foreach (var a in new[] { "Stand", "Walk", "JumpStart", "Jump", "Land", "Catch", "StandHitMiddle", "StandHitHigh", "PickupWeaponOff" })
            Assert.False(Releases(a), a);
        foreach (var a in new[] { "WeaponThrow", "Ultra", "UltraAlt", "GrabFront", "GrabBack" })
            Assert.True(Releases(a), a);
        var stand = sprNew.GetAll(1).Select(f => f.AsMessage()!).Single(a => a.Get(1)?.String == "Stand");
        Assert.Null(stand.GetAll(3).First().AsMessage()!.Get(3));
        Assert.Equal(56, stand.GetAll(3).Count());
        // Point d'arme : toutes les images en ont un ; Claw (16 images, aucun à l'origine) reprend celui de Stand.
        Assert.All(sprNew.GetAll(1).SelectMany(a => a.AsMessage()!.GetAll(3)), f => Assert.NotNull(f.AsMessage()!.Get(5)));
        var claw = sprNew.GetAll(1).Select(f => f.AsMessage()!).Single(a => a.Get(1)?.String == "Claw");
        var standAnchor = Convert.ToHexString(stand.GetAll(3).First().AsMessage()!.Get(5)!.Bytes.ToArray());
        Assert.All(claw.GetAll(3), f => Assert.Equal(standAnchor, Convert.ToHexString(f.AsMessage()!.Get(5)!.Bytes.ToArray())));
        var walkOld = ProtoMessage.Parse(before["AnimatedSpriteData|" + ShivaHoldsWeaponsTweak.ShivaSprite]).GetAll(1).Select(f => f.AsMessage()!).Single(a => a.Get(1)?.String == "Walk");
        var walkNew = sprNew.GetAll(1).Select(f => f.AsMessage()!).Single(a => a.Get(1)?.String == "Walk");
        for (int i = 1; i < walkOld.GetAll(3).Count(); i++)   // les points existants ne bougent pas
            Assert.Equal(Convert.ToHexString(walkOld.GetAll(3).ElementAt(i).AsMessage()!.ToBytes()), Convert.ToHexString(walkNew.GetAll(3).ElementAt(i).AsMessage()!.ToBytes()));
        var pickNew = sprNew.GetAll(1).Select(f => f.AsMessage()!).Single(a => a.Get(1)?.String == "PickupWeaponOff");
        string Hex(ProtoMessage a, int i) => Convert.ToHexString(a.GetAll(3).ElementAt(i).AsMessage()!.ToBytes());
        Assert.Equal(pickOld.GetAll(3).Count(), pickNew.GetAll(3).Count());
        for (int i = 0; i < pickOld.GetAll(3).Count(); i++) if (i != 20) Assert.Equal(Hex(pickOld, i), Hex(pickNew, i));
        var ev = pickNew.GetAll(3).ElementAt(20).AsMessage()!.Get(3)!.AsMessage()!;
        Assert.Contains("fxhitheavydirectionalshiva", System.Text.Encoding.ASCII.GetString(ev.ToBytes()));
        Assert.DoesNotContain(Convert.ToHexString(new byte[] { 0xC2, 0x01 }), Convert.ToHexString(ev.ToBytes()));
        Assert.Contains(Convert.ToHexString(new byte[] { 0xC2, 0x01 }), Convert.ToHexString(pickOld.GetAll(3).ElementAt(20).AsMessage()!.Get(3)!.AsMessage()!.ToBytes()));
        var msg = ProtoMessage.Parse(bf.Find("CharacterData", shiva)!.Payload);
        Assert.Equal(0UL, msg.Get(165)!.Varint);
        Assert.Equal(0UL, msg.Get(166)!.Varint);
        Assert.True(WeaponMoves.HasWeaponAttack(msg));
        var moves = msg.GetAll(99).ToList();
        var kept = old.GetAll(99).ToList();   // ses lancers restent : il peut toujours lancer l'arme avec la touche
        Assert.Equal(kept.Count + 1, moves.Count);
        var added = moves[^1].AsMessage()!;
        Assert.Equal("WeaponAttack", added.Get(1)!.String);
        Assert.Equal(ShivaHoldsWeaponsTweak.StrikeAnimation, added.Get(5)!.String);   // 0.1.12 : poussée de paume
        Assert.Equal(1UL, added.Get(22)!.Varint);
        Assert.Contains("Claw", WeaponMoves.AnimationNames(bf, msg));
        // Le reste de Shiva est intact, et personne d'autre n'est touché.
        Assert.Equal(old.Fields.Where(f => f.Number is not (99 or 165 or 166)).Select(Bytes), msg.Fields.Where(f => f.Number is not (99 or 165 or 166)).Select(Bytes));
        Assert.Equal(kept.Select(Bytes), moves.Take(moves.Count - 1).Select(Bytes));
        for (int i = 0; i < bf.Entries.Count; i++)
            if (bf.Entries[i].Name != shiva && bf.Entries[i].Name != ShivaHoldsWeaponsTweak.ShivaSprite) Assert.True(before.Payloads[i].AsSpan().SequenceEqual(bf.Entries[i].Payload), bf.Entries[i].Name);
        // Le fichier modifié se relit, et réappliquer ne change rien.
        Assert.Empty(TweakEngine.Apply(bf, new TweakSettings { ShivaHoldsWeapons = true }).ChangedByTweak["shiva-armes"]);
    }

    [SampleFact]
    public void Option_Zan_vide_la_reference_de_remplacement()
    {
        var bf = Samples.Vanilla();
        var before = Snapshot(bf);
        var report = TweakEngine.Apply(bf, new TweakSettings { ZanKeepsRealWeapons = true });
        Assert.Equal(new[] { Zan }, report.ChangedByTweak["zan-armes"]);
        var zan = ProtoMessage.Parse(bf.Find("CharacterData", Zan)!.Payload);
        Assert.Equal("", zan.GetPath("135.1")!.String);
        Assert.Equal(before["CharacterData|" + Zan].Length - "objects/pickup_zan_ball".Length, bf.Find("CharacterData", Zan)!.Payload.Length);
        AssertNonPlayablesUnchanged(bf, before);
    }

    [SampleFact]
    public void Vie_x1_5_donne_150_pour_tous_les_jouables()
    {
        var bf = Samples.Vanilla();
        var before = Snapshot(bf);
        var report = TweakEngine.Apply(bf, new TweakSettings { HealthMultiplier = 1.5 });
        Assert.Equal(21, report.ChangedByTweak["vie"].Count);
        Assert.All(CharacterCatalog.Read(bf), c => Assert.Equal(150.0, c.MaxHealth));
        AssertNonPlayablesUnchanged(bf, before);
        // Les sous-personnages (special/ultra) ne sont pas touchés.
        Assert.True(before["CharacterData|characters/sor4_playables/chrsor4shivaultra"].AsSpan()
            .SequenceEqual(bf.Find("CharacterData", "characters/sor4_playables/chrsor4shivaultra")!.Payload));
    }

    [SampleFact]
    public void Tous_les_reglages_puis_ecriture_relecture()
    {
        var bf = Samples.Vanilla();
        var s = TweakSettings.WeaponsForAll(bf, zanKeepsRealWeapons: true);
        s.HealthMultiplier = 3.0;
        TweakEngine.Apply(bf, s);
        var back = Bigfile.LoadCompressed(bf.ToCompressed());
        var chars = CharacterCatalog.Read(back);
        Assert.All(chars, c => { Assert.True(c.CanPickupWeapons); Assert.Equal(300.0, c.MaxHealth); Assert.Equal("", c.WeaponReplacement); });
    }

    [SampleFact("bigfile.vanilla.raw")]
    public void Nourriture_et_solidite_des_armes()
    {
        var bf = Samples.Vanilla();
        var s = new TweakSettings { FoodMultiplier = 2, WeaponDurabilityMultiplier = 3 };
        var rep = TweakEngine.Apply(bf, s);
        var back = Bigfile.LoadCompressed(bf.ToCompressed());
        double Field(string name, string path)
        {
            var m = ProtoMessage.Parse(back.Find(PickupTweak.PickupType, "objects/" + name)!.Payload);
            var f = m.GetPath(path)!;
            return (int)unchecked((long)f.Varint) / 65536.0;
        }
        Assert.Equal(60, Field("pickup_apple", "2.1"));
        Assert.Equal(200, Field("pickup_chicken", "2.1"));
        Assert.Equal(450, Field("pickup_lead_pipe", "3.3.1"));
        Assert.Equal(1, Field("pickup_shuriken", "3.3.1"));          // usage unique : inchangé
        Assert.Equal(9999, Field("pickup_lead_pipe_invincible", "3.3.1"));
        Assert.Equal(0, Field("pickup_star", "2.1"));
        Assert.Contains("objects/pickup_apple", rep.ChangedByTweak["objets"]);
        Assert.Throws<ArgumentOutOfRangeException>(() => new PickupTweak(4, 1));
    }

    [SampleFact("bigfile.vanilla.raw")]
    public void Degats_et_vie_des_ennemis_sans_toucher_aux_jouables()
    {
        var bf = Samples.Vanilla();
        TweakEngine.Apply(bf, new TweakSettings { EnemyDamageMultiplier = 0.5, EnemyHealthMultiplier = 2 });
        var back = Bigfile.LoadCompressed(bf.ToCompressed());
        var galsia = ProtoMessage.Parse(back.Entries.First(e => e.Name.EndsWith("/chrsor4_l0_galsia")).Payload);
        var jab = galsia.GetAll(99).Select(f => f.AsMessage()!).First(m => System.Text.Encoding.UTF8.GetString(m.Get(1)!.Bytes) == "Jab");
        Assert.Equal(3, ScaledInt.Read(jab.GetMessage(6)!.GetMessage(1)!));          // 6 → 3
        Assert.Equal(200.0 * 0 + ScaledInt.Read(ProtoMessage.Parse(Samples.Vanilla().Entries.First(e => e.Name.EndsWith("/chrsor4_l0_galsia")).Payload).GetMessage(9)!) * 2,
                     ScaledInt.Read(galsia.GetMessage(9)!));
        Assert.All(CharacterCatalog.Read(back), c => Assert.Equal(100.0, c.MaxHealth)); // jouables intacts
        Assert.Throws<ArgumentOutOfRangeException>(() => new EnemyTweak(3, 1));
    }

    [Fact]
    public void Reglage_neutre_et_bornes()
    {
        Assert.True(new TweakSettings().IsNeutral);
        Assert.Empty(TweakEngine.Build(new TweakSettings()));
        Assert.Throws<ArgumentOutOfRangeException>(() => new HealthTweak(5));
    }

    private static byte[] Bytes(ProtoField f)
    {
        using var ms = new MemoryStream();
        f.WriteTo(ms);
        return ms.ToArray();
    }
}
