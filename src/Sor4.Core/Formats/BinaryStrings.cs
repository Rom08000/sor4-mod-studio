using System.Text;

namespace Sor4.Core.Formats;

/// <summary>
/// Chaînes du jeu : longueur en octets codée en entier 7 bits (comme BinaryWriter.Write7BitEncodedInt),
/// suivie du texte en UTF-16LE.
/// </summary>
public static class BinaryStrings
{
    public static int Read7BitInt(ReadOnlySpan<byte> data, ref int pos)
    {
        int result = 0, shift = 0;
        while (true)
        {
            if (pos >= data.Length) throw new InvalidDataException("Fin de données inattendue dans un entier 7 bits.");
            if (shift > 28) throw new InvalidDataException("Entier 7 bits trop long.");
            byte b = data[pos++];
            result |= (b & 0x7F) << shift;
            shift += 7;
            if (b < 0x80) return result;
        }
    }

    public static void Write7BitInt(Stream s, int value)
    {
        uint v = (uint)value;
        while (v >= 0x80)
        {
            s.WriteByte((byte)(v | 0x80));
            v >>= 7;
        }
        s.WriteByte((byte)v);
    }

    public static string ReadString(ReadOnlySpan<byte> data, ref int pos)
    {
        int len = Read7BitInt(data, ref pos);
        if (len < 0 || pos + len > data.Length) throw new InvalidDataException("Longueur de chaîne invalide.");
        string s = Encoding.Unicode.GetString(data.Slice(pos, len));
        pos += len;
        return s;
    }

    public static void WriteString(Stream s, string value)
    {
        byte[] bytes = Encoding.Unicode.GetBytes(value);
        Write7BitInt(s, bytes.Length);
        s.Write(bytes, 0, bytes.Length);
    }
}
