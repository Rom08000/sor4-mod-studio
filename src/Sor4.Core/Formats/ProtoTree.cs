using System.Buffers.Binary;
using System.Text;

namespace Sor4.Core.Formats;

public enum WireType
{
    Varint = 0,
    Fixed64 = 1,
    LengthDelimited = 2,
    Fixed32 = 5,
}

/// <summary>
/// Champ protobuf générique (sans schéma). Conserve ses octets d'origine : tant qu'il n'est pas modifié,
/// il est réécrit tel quel (y compris un encodage non canonique ou une valeur par défaut explicite).
/// </summary>
public sealed class ProtoField
{
    private byte[]? _raw;        // octets d'origine du champ complet (clé + valeur), null si créé
    private byte[] _tag;         // octets d'origine de la clé (réutilisés à la réécriture)
    private ulong _varint;
    private byte[] _bytes;       // valeur Fixed32/Fixed64/LengthDelimited (sans préfixe de longueur)
    private ProtoMessage? _sub;  // sous-message décodé paresseusement
    private bool _subTried;
    private bool _dirty;

    internal ProtoField(int number, WireType wire, byte[] tag, ulong varint, byte[] bytes, byte[]? raw)
    {
        Number = number;
        Wire = wire;
        _tag = tag;
        _varint = varint;
        _bytes = bytes;
        _raw = raw;
    }

    public static ProtoField CreateVarint(int number, ulong value) =>
        new(number, WireType.Varint, ProtoWriter.Key(number, WireType.Varint), value, Array.Empty<byte>(), null) { _dirty = true };

    public static ProtoField CreateBytes(int number, byte[] value) =>
        new(number, WireType.LengthDelimited, ProtoWriter.Key(number, WireType.LengthDelimited), 0, value, null) { _dirty = true };

    public static ProtoField CreateFloat(int number, float value)
    {
        var b = new byte[4];
        BinaryPrimitives.WriteSingleLittleEndian(b, value);
        return new(number, WireType.Fixed32, ProtoWriter.Key(number, WireType.Fixed32), 0, b, null) { _dirty = true };
    }

    public static ProtoField CreateMessage(int number, ProtoMessage message)
    {
        var f = new ProtoField(number, WireType.LengthDelimited, ProtoWriter.Key(number, WireType.LengthDelimited), 0, Array.Empty<byte>(), null)
        {
            _dirty = true, _sub = message, _subTried = true,
        };
        return f;
    }

    public int Number { get; }
    public WireType Wire { get; }

    /// <summary>Vrai si ce champ (ou un sous-message chargé) a changé depuis la lecture.</summary>
    public bool IsModified => _dirty || _raw == null || (_sub != null && _sub.IsModified);

    public ulong Varint
    {
        get { Expect(WireType.Varint); return _varint; }
        set
        {
            Expect(WireType.Varint);
            if (_varint == value) return;
            _varint = value;
            _dirty = true;
        }
    }

    /// <summary>Valeur varint vue comme entier signé (int32 négatif encodé sur 64 bits en complément à deux).</summary>
    public long Int64
    {
        get => unchecked((long)Varint);
        set => Varint = unchecked((ulong)value);
    }

    public bool Bool
    {
        get => Varint != 0;
        set => Varint = value ? 1UL : 0UL;
    }

    public uint Fixed32 { get { Expect(WireType.Fixed32); return BinaryPrimitives.ReadUInt32LittleEndian(_bytes); } }
    public float Float { get { Expect(WireType.Fixed32); return BinaryPrimitives.ReadSingleLittleEndian(_bytes); } }
    public ulong Fixed64 { get { Expect(WireType.Fixed64); return BinaryPrimitives.ReadUInt64LittleEndian(_bytes); } }

    /// <summary>Valeur brute d'un champ à longueur (chaîne, octets, ou sous-message encodé).</summary>
    public byte[] Bytes
    {
        get
        {
            Expect(WireType.LengthDelimited);
            if (_sub != null && _sub.IsModified) return _sub.ToBytes();
            return _bytes;
        }
        set
        {
            Expect(WireType.LengthDelimited);
            _bytes = value;
            _sub = null;
            _subTried = false;
            _dirty = true;
        }
    }

    public string String
    {
        get => Encoding.UTF8.GetString(Bytes);
        set => Bytes = Encoding.UTF8.GetBytes(value);
    }

    /// <summary>Décode (une seule fois) la valeur comme sous-message ; null si ce n'est pas un message valide.</summary>
    public ProtoMessage? AsMessage()
    {
        if (Wire != WireType.LengthDelimited) return null;
        if (!_subTried)
        {
            _subTried = true;
            _sub = ProtoMessage.TryParse(_bytes, out var m) ? m : null;
        }
        return _sub;
    }

    internal void WriteTo(Stream s)
    {
        if (!IsModified)
        {
            s.Write(_raw!, 0, _raw!.Length);
            return;
        }
        s.Write(_tag, 0, _tag.Length);
        switch (Wire)
        {
            case WireType.Varint:
                ProtoWriter.WriteVarint(s, _varint);
                break;
            case WireType.Fixed32:
            case WireType.Fixed64:
                s.Write(_bytes, 0, _bytes.Length);
                break;
            case WireType.LengthDelimited:
                byte[] payload = _sub != null ? _sub.ToBytes() : _bytes;
                ProtoWriter.WriteVarint(s, (ulong)payload.Length);
                s.Write(payload, 0, payload.Length);
                break;
        }
    }

    private void Expect(WireType w)
    {
        if (Wire != w) throw new InvalidOperationException($"Le champ {Number} est de type {Wire}, pas {w}.");
    }

    public override string ToString() => Wire switch
    {
        WireType.Varint => $"{Number}: {_varint}",
        WireType.LengthDelimited => $"{Number}: [{_bytes.Length} o]",
        _ => $"{Number}: {Wire}",
    };
}

/// <summary>
/// Message protobuf générique : liste ordonnée de champs. Seuls les champs modifiés sont ré-encodés,
/// les longueurs des parents étant recalculées ; tout le reste est recopié octet pour octet.
/// </summary>
public sealed class ProtoMessage
{
    private readonly byte[]? _original;
    private bool _structureChanged;

    public ProtoMessage() { Fields = new List<ProtoField>(); _structureChanged = true; }

    private ProtoMessage(byte[] original, List<ProtoField> fields)
    {
        _original = original;
        Fields = fields;
    }

    public List<ProtoField> Fields { get; }

    public bool IsModified => _structureChanged || _original == null || Fields.Any(f => f.IsModified);

    public static ProtoMessage Parse(byte[] data)
    {
        if (!TryParse(data, out var m, out string? error)) throw new InvalidDataException("Message protobuf invalide : " + error);
        return m;
    }

    public static bool TryParse(byte[] data, out ProtoMessage message) => TryParse(data, out message, out _);

    public static bool TryParse(byte[] data, out ProtoMessage message, out string? error)
    {
        message = null!;
        error = null;
        var fields = new List<ProtoField>();
        int pos = 0;
        while (pos < data.Length)
        {
            int start = pos;
            if (!ProtoReader.TryReadVarint(data, ref pos, out ulong key)) { error = "clé tronquée"; return false; }
            int number = (int)(key >> 3);
            if ((key >> 3) > int.MaxValue || number <= 0) { error = "numéro de champ invalide"; return false; }
            var wire = (WireType)(key & 7);
            byte[] tag = data.AsSpan(start, pos - start).ToArray();
            ulong v = 0;
            byte[] bytes = Array.Empty<byte>();
            switch (wire)
            {
                case WireType.Varint:
                    if (!ProtoReader.TryReadVarint(data, ref pos, out v)) { error = "varint tronqué"; return false; }
                    break;
                case WireType.Fixed64:
                    if (pos + 8 > data.Length) { error = "fixed64 tronqué"; return false; }
                    bytes = data.AsSpan(pos, 8).ToArray(); pos += 8;
                    break;
                case WireType.Fixed32:
                    if (pos + 4 > data.Length) { error = "fixed32 tronqué"; return false; }
                    bytes = data.AsSpan(pos, 4).ToArray(); pos += 4;
                    break;
                case WireType.LengthDelimited:
                    if (!ProtoReader.TryReadVarint(data, ref pos, out ulong len) || len > (ulong)(data.Length - pos)) { error = "longueur invalide"; return false; }
                    bytes = data.AsSpan(pos, (int)len).ToArray(); pos += (int)len;
                    break;
                default:
                    error = $"type de fil non géré ({(int)wire})";
                    return false;
            }
            fields.Add(new ProtoField(number, wire, tag, v, bytes, data.AsSpan(start, pos - start).ToArray()));
        }
        message = new ProtoMessage(data, fields);
        return true;
    }

    public byte[] ToBytes()
    {
        if (!IsModified) return _original!;
        using var ms = new MemoryStream();
        foreach (var f in Fields) f.WriteTo(ms);
        return ms.ToArray();
    }

    // ---------- Accès ----------

    public ProtoField? Get(int number) => Fields.FirstOrDefault(f => f.Number == number);

    public IEnumerable<ProtoField> GetAll(int number) => Fields.Where(f => f.Number == number);

    public ProtoMessage? GetMessage(int number) => Get(number)?.AsMessage();

    /// <summary>Accès par chemin pointé, ex. "9.1" ou "135.1". Renvoie null si un maillon manque.</summary>
    public ProtoField? GetPath(string path)
    {
        var parts = path.Split('.');
        ProtoMessage? m = this;
        for (int i = 0; i < parts.Length; i++)
        {
            if (m == null) return null;
            var f = m.Get(int.Parse(parts[i]));
            if (f == null) return null;
            if (i == parts.Length - 1) return f;
            m = f.AsMessage();
        }
        return null;
    }

    /// <summary>Insère un champ en respectant l'ordre croissant des numéros (ordre canonique).</summary>
    public void Insert(ProtoField field)
    {
        int idx = Fields.FindIndex(f => f.Number > field.Number);
        if (idx < 0) Fields.Add(field); else Fields.Insert(idx, field);
        _structureChanged = true;
    }

    /// <summary>
    /// Place en tête (ordre conservé) les champs dont le numéro vérifie <paramref name="first"/>,
    /// puis les autres par numéro croissant (ordre conservé pour les champs répétés).
    /// </summary>
    public void MoveToFront(Func<int, bool> first)
    {
        var order = Fields.Where(f => first(f.Number)).Concat(Fields.Where(f => !first(f.Number)).OrderBy(f => f.Number)).ToList();
        if (order.SequenceEqual(Fields)) return;
        Fields.Clear(); Fields.AddRange(order);
        _structureChanged = true;
    }

    public bool Remove(ProtoField field)
    {
        bool removed = Fields.Remove(field);
        if (removed) _structureChanged = true;
        return removed;
    }

    /// <summary>Fixe un varint (crée le champ s'il manque). Ne marque rien si la valeur est déjà identique.</summary>
    public ProtoField SetVarint(int number, ulong value)
    {
        var f = Get(number);
        if (f == null)
        {
            f = ProtoField.CreateVarint(number, value);
            Insert(f);
        }
        else f.Varint = value;
        return f;
    }

    public ProtoMessage GetOrAddMessage(int number)
    {
        var f = Get(number);
        if (f != null)
            return f.AsMessage() ?? throw new InvalidDataException($"Le champ {number} n'est pas un sous-message.");
        var m = new ProtoMessage();
        Insert(ProtoField.CreateMessage(number, m));
        return m;
    }
}

internal static class ProtoReader
{
    public static bool TryReadVarint(byte[] data, ref int pos, out ulong value)
    {
        value = 0;
        for (int shift = 0; shift < 70; shift += 7)
        {
            if (pos >= data.Length) return false;
            byte b = data[pos++];
            value |= (ulong)(b & 0x7F) << shift;
            if (b < 0x80) return true;
        }
        return false;
    }
}

internal static class ProtoWriter
{
    public static void WriteVarint(Stream s, ulong v)
    {
        while (v >= 0x80)
        {
            s.WriteByte((byte)(v | 0x80));
            v >>= 7;
        }
        s.WriteByte((byte)v);
    }

    public static byte[] Key(int number, WireType wire)
    {
        using var ms = new MemoryStream();
        WriteVarint(ms, ((ulong)number << 3) | (ulong)wire);
        return ms.ToArray();
    }
}
