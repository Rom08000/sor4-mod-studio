using System.Buffers.Binary;
using System.IO.Compression;

namespace Sor4.Core.Formats;

/// <summary>Une ressource du bigfile : type, nom et données protobuf brutes.</summary>
public sealed class BigfileEntry
{
    public BigfileEntry(string typeName, string name, byte[] payload)
    {
        TypeName = typeName;
        Name = name;
        Payload = payload;
    }

    public string TypeName { get; }
    public string Name { get; }
    public byte[] Payload { get; set; }

    public override string ToString() => $"{TypeName} {Name} ({Payload.Length} o)";
}

/// <summary>
/// Le fichier data/bigfile de Streets of Rage 4.
/// Format (constaté) : flux DEFLATE brut ; une fois décompressé :
/// int32 LE nombre d'entrées, puis pour chaque entrée : chaîne type, chaîne nom, int32 LE taille, données.
/// </summary>
public sealed class Bigfile
{
    public List<BigfileEntry> Entries { get; } = new();

    public BigfileEntry? Find(string typeName, string name) =>
        Entries.FirstOrDefault(e => e.TypeName == typeName && e.Name == name);

    public IEnumerable<BigfileEntry> OfType(string typeName) => Entries.Where(e => e.TypeName == typeName);

    // ---------- Lecture ----------

    public static byte[] Decompress(Stream compressed)
    {
        using var deflate = new DeflateStream(compressed, CompressionMode.Decompress, leaveOpen: true);
        using var ms = new MemoryStream();
        deflate.CopyTo(ms);
        return ms.ToArray();
    }

    public static byte[] Decompress(byte[] compressed)
    {
        using var ms = new MemoryStream(compressed, writable: false);
        return Decompress(ms);
    }

    public static byte[] DecompressFile(string path)
    {
        using var fs = File.OpenRead(path);
        return Decompress(fs);
    }

    public static Bigfile Load(string path) => ParseRaw(DecompressFile(path));

    public static Bigfile LoadCompressed(byte[] compressed) => ParseRaw(Decompress(compressed));

    /// <summary>Analyse le flux décompressé. Lève InvalidDataException si le flux n'est pas entièrement consommé.</summary>
    public static Bigfile ParseRaw(ReadOnlySpan<byte> raw)
    {
        if (raw.Length < 4) throw new InvalidDataException("Bigfile trop court.");
        int count = BinaryPrimitives.ReadInt32LittleEndian(raw);
        if (count < 0) throw new InvalidDataException("Nombre d'entrées négatif.");
        var bf = new Bigfile();
        bf.Entries.Capacity = count;
        int pos = 4;
        for (int i = 0; i < count; i++)
        {
            string type = BinaryStrings.ReadString(raw, ref pos);
            string name = BinaryStrings.ReadString(raw, ref pos);
            if (pos + 4 > raw.Length) throw new InvalidDataException($"Entrée {i} tronquée.");
            int size = BinaryPrimitives.ReadInt32LittleEndian(raw.Slice(pos));
            pos += 4;
            if (size < 0 || pos + size > raw.Length) throw new InvalidDataException($"Taille invalide pour l'entrée {i} ({name}).");
            bf.Entries.Add(new BigfileEntry(type, name, raw.Slice(pos, size).ToArray()));
            pos += size;
        }
        if (pos != raw.Length)
            throw new InvalidDataException($"Données en trop après la dernière entrée ({raw.Length - pos} octets).");
        return bf;
    }

    // ---------- Écriture ----------

    public byte[] ToRaw()
    {
        long estimate = 4 + Entries.Sum(e => (long)e.Payload.Length + 8 + 2 * (e.TypeName.Length + e.Name.Length));
        using var ms = new MemoryStream((int)Math.Min(int.MaxValue, estimate));
        Span<byte> buf = stackalloc byte[4];
        BinaryPrimitives.WriteInt32LittleEndian(buf, Entries.Count);
        ms.Write(buf);
        foreach (var e in Entries)
        {
            BinaryStrings.WriteString(ms, e.TypeName);
            BinaryStrings.WriteString(ms, e.Name);
            BinaryPrimitives.WriteInt32LittleEndian(buf, e.Payload.Length);
            ms.Write(buf);
            ms.Write(e.Payload, 0, e.Payload.Length);
        }
        return ms.ToArray();
    }

    public static byte[] Compress(byte[] raw)
    {
        using var ms = new MemoryStream();
        using (var deflate = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true))
            deflate.Write(raw, 0, raw.Length);
        return ms.ToArray();
    }

    public byte[] ToCompressed() => Compress(ToRaw());
}
