using System.Buffers.Binary;

namespace Sor4.Core.Formats;

/// <summary>Entrée de table de textures : nom, position et taille dans le fichier « textures » associé.</summary>
public readonly record struct TextureEntry(string Name, long Offset, int Size);

/// <summary>
/// Fichiers data/texture_table, texture_table02, texture_table08 : suite d'entrées
/// { chaîne (7 bits + UTF-16LE), int64 LE position, int32 LE taille } jusqu'à la fin du fichier.
/// Les mods de textures ajoutent leurs images à la fin du fichier textures et ne changent que position/taille ici.
/// </summary>
public sealed class TextureTable
{
    public List<TextureEntry> Entries { get; } = new();

    public static TextureTable Load(string path) => Parse(File.ReadAllBytes(path));

    public static TextureTable Parse(ReadOnlySpan<byte> data)
    {
        var t = new TextureTable();
        int pos = 0;
        while (pos < data.Length)
        {
            string name = BinaryStrings.ReadString(data, ref pos);
            if (pos + 12 > data.Length) throw new InvalidDataException("Entrée de table de textures tronquée.");
            long offset = BinaryPrimitives.ReadInt64LittleEndian(data.Slice(pos));
            int size = BinaryPrimitives.ReadInt32LittleEndian(data.Slice(pos + 8));
            pos += 12;
            t.Entries.Add(new TextureEntry(name, offset, size));
        }
        return t;
    }

    /// <summary>Sérialise la table au format du jeu (relire puis réécrire redonne les mêmes octets).</summary>
    public byte[] ToBytes()
    {
        using var ms = new MemoryStream();
        Span<byte> num = stackalloc byte[12];
        foreach (var e in Entries)
        {
            BinaryStrings.WriteString(ms, e.Name);
            BinaryPrimitives.WriteInt64LittleEndian(num, e.Offset);
            BinaryPrimitives.WriteInt32LittleEndian(num.Slice(8), e.Size);
            ms.Write(num);
        }
        return ms.ToArray();
    }

    /// <summary>Fin de la zone utilisée dans le fichier textures (position + taille maximale).</summary>
    public long MaxEnd => Entries.Count == 0 ? 0 : Entries.Max(e => e.Offset + e.Size);

    public long TotalSize => Entries.Sum(e => (long)e.Size);
}
