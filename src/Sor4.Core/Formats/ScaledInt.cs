namespace Sor4.Core.Formats;

/// <summary>
/// « ScaledInt » du jeu : message imbriqué dont le champ 1 (varint) vaut valeur × 65 536.
/// Les valeurs négatives sont des int32 étendus en complément à deux sur 64 bits.
/// Exemple : vie max 100 → { 1: 6553600 }.
/// </summary>
public static class ScaledInt
{
    public const double Scale = 65536.0;

    public static double Read(ProtoMessage scaled)
    {
        var f = scaled.Get(1);
        if (f == null || f.Wire != WireType.Varint) return 0;
        return (int)unchecked((long)f.Varint) / Scale;
    }

    public static void Write(ProtoMessage scaled, double value)
    {
        long raw = (long)Math.Round(value * Scale, MidpointRounding.AwayFromZero);
        if (raw < int.MinValue || raw > int.MaxValue) throw new ArgumentOutOfRangeException(nameof(value), "Valeur hors limites pour un ScaledInt.");
        scaled.SetVarint(1, unchecked((ulong)raw));
    }

    public static double? ReadField(ProtoMessage parent, int number)
    {
        var m = parent.GetMessage(number);
        return m == null ? null : Read(m);
    }
}
