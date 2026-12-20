using System.Buffers.Binary;
using System.IO.Compression;
using System.Text;
using StbImageSharp;

namespace Sor4.Core.Textures;

/// <summary>Image RGBA 8 bits (4 octets par pixel, lignes de haut en bas).</summary>
public sealed class RgbaImage
{
    public RgbaImage(int width, int height, byte[] pixels, bool premultiplied)
    {
        if (width <= 0 || height <= 0) throw new ArgumentException("Dimensions d'image invalides.");
        if (pixels.Length != checked(width * height * 4)) throw new ArgumentException("Taille des pixels incohérente.");
        Width = width;
        Height = height;
        Pixels = pixels;
        Premultiplied = premultiplied;
    }

    public int Width { get; }
    public int Height { get; }
    public byte[] Pixels { get; }
    /// <summary>Vrai si les composantes R, G, B sont déjà multipliées par l'alpha (format du jeu).</summary>
    public bool Premultiplied { get; }
}

/// <summary>
/// Textures de Streets of Rage 4 : dans data/textures*, chaque image est un flux DEFLATE brut contenant un fichier XNB
/// (Texture2DReader, format Color, 1 niveau de mipmap), pixels RGBA 8 bits à alpha prémultiplié.
/// Ce codec convertit PNG ↔ XNB ↔ flux compressé. Le décodage PNG utilise StbImageSharp (domaine public / MIT).
/// </summary>
public static class TextureCodec
{
    public const string Texture2DReader = "Microsoft.Xna.Framework.Content.Texture2DReader";
    /// <summary>Taille de l'en-tête XNB produit (jusqu'au champ « taille des données » inclus).</summary>
    public const int XnbHeaderSize = 85;

    // ---------- PNG ----------

    /// <summary>Décode un PNG (ou autre format reconnu par stb_image) en RGBA non prémultiplié.</summary>
    public static RgbaImage DecodePng(byte[] png)
    {
        ImageResult img;
        try { img = ImageResult.FromMemory(png, ColorComponents.RedGreenBlueAlpha); }
        catch (Exception ex) { throw new InvalidDataException("Image illisible : " + ex.Message, ex); }
        return new RgbaImage(img.Width, img.Height, img.Data, premultiplied: false);
    }

    /// <summary>Encode une image en PNG RGBA (sans filtre, compression zlib). Sert à l'aperçu et aux tests.</summary>
    public static byte[] EncodePng(RgbaImage image)
    {
        var src = image.Premultiplied ? Unpremultiply(image) : image;
        using var ms = new MemoryStream();
        ms.Write(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A });
        var ihdr = new byte[13];
        BinaryPrimitives.WriteInt32BigEndian(ihdr, src.Width);
        BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4), src.Height);
        ihdr[8] = 8;  // 8 bits par composante
        ihdr[9] = 6;  // RGBA
        WriteChunk(ms, "IHDR", ihdr);
        using (var raw = new MemoryStream())
        {
            using (var z = new ZLibStream(raw, CompressionLevel.Optimal, leaveOpen: true))
            {
                int stride = src.Width * 4;
                for (int y = 0; y < src.Height; y++)
                {
                    z.WriteByte(0); // filtre « aucun »
                    z.Write(src.Pixels, y * stride, stride);
                }
            }
            WriteChunk(ms, "IDAT", raw.ToArray());
        }
        WriteChunk(ms, "IEND", Array.Empty<byte>());
        return ms.ToArray();
    }

    private static void WriteChunk(Stream s, string type, byte[] data)
    {
        Span<byte> len = stackalloc byte[4];
        BinaryPrimitives.WriteInt32BigEndian(len, data.Length);
        s.Write(len);
        byte[] t = Encoding.ASCII.GetBytes(type);
        s.Write(t);
        s.Write(data);
        uint crc = Crc32.Update(Crc32.Update(0xFFFFFFFFu, t), data) ^ 0xFFFFFFFFu;
        Span<byte> c = stackalloc byte[4];
        BinaryPrimitives.WriteUInt32BigEndian(c, crc);
        s.Write(c);
    }

    private static class Crc32
    {
        private static readonly uint[] Table = Build();

        private static uint[] Build()
        {
            var t = new uint[256];
            for (uint n = 0; n < 256; n++)
            {
                uint c = n;
                for (int k = 0; k < 8; k++) c = (c & 1) != 0 ? 0xEDB88320u ^ (c >> 1) : c >> 1;
                t[n] = c;
            }
            return t;
        }

        public static uint Update(uint crc, byte[] data)
        {
            foreach (byte b in data) crc = Table[(crc ^ b) & 0xFF] ^ (crc >> 8);
            return crc;
        }
    }

    // ---------- Alpha prémultiplié ----------

    public static RgbaImage Premultiply(RgbaImage image)
    {
        if (image.Premultiplied) return image;
        var p = (byte[])image.Pixels.Clone();
        for (int i = 0; i < p.Length; i += 4)
        {
            int a = p[i + 3];
            if (a == 255) continue;
            p[i] = (byte)((p[i] * a + 127) / 255);
            p[i + 1] = (byte)((p[i + 1] * a + 127) / 255);
            p[i + 2] = (byte)((p[i + 2] * a + 127) / 255);
        }
        return new RgbaImage(image.Width, image.Height, p, premultiplied: true);
    }

    public static RgbaImage Unpremultiply(RgbaImage image)
    {
        if (!image.Premultiplied) return image;
        var p = (byte[])image.Pixels.Clone();
        for (int i = 0; i < p.Length; i += 4)
        {
            int a = p[i + 3];
            if (a == 255) continue;
            if (a == 0) { p[i] = p[i + 1] = p[i + 2] = 0; continue; }
            p[i] = (byte)Math.Min(255, (p[i] * 255 + a / 2) / a);
            p[i + 1] = (byte)Math.Min(255, (p[i + 1] * 255 + a / 2) / a);
            p[i + 2] = (byte)Math.Min(255, (p[i + 2] * 255 + a / 2) / a);
        }
        return new RgbaImage(image.Width, image.Height, p, premultiplied: false);
    }

    // ---------- XNB ----------

    /// <summary>Construit le fichier XNB (Texture2D, format Color) à partir d'une image (prémultipliée si besoin).</summary>
    public static byte[] BuildXnb(RgbaImage image)
    {
        var img = Premultiply(image);
        byte[] reader = Encoding.UTF8.GetBytes(Texture2DReader);
        int dataSize = img.Pixels.Length;
        int total = XnbHeaderSize + dataSize;
        var x = new byte[total];
        int p = 0;
        x[p++] = (byte)'X'; x[p++] = (byte)'N'; x[p++] = (byte)'B'; x[p++] = (byte)'w';
        x[p++] = 5;   // version XNA 4.0
        x[p++] = 0;   // drapeaux : ni HiDef ni compression XNB
        BinaryPrimitives.WriteInt32LittleEndian(x.AsSpan(p), total); p += 4;
        x[p++] = 1;   // 1 lecteur de type (entier 7 bits)
        x[p++] = (byte)reader.Length; // 47 < 128 : un seul octet en 7 bits
        reader.CopyTo(x, p); p += reader.Length;
        BinaryPrimitives.WriteInt32LittleEndian(x.AsSpan(p), 0); p += 4; // version du lecteur
        x[p++] = 0;   // ressources partagées
        x[p++] = 1;   // index de type de l'objet principal (1 = premier lecteur)
        BinaryPrimitives.WriteInt32LittleEndian(x.AsSpan(p), 0); p += 4;          // SurfaceFormat.Color
        BinaryPrimitives.WriteInt32LittleEndian(x.AsSpan(p), img.Width); p += 4;
        BinaryPrimitives.WriteInt32LittleEndian(x.AsSpan(p), img.Height); p += 4;
        BinaryPrimitives.WriteInt32LittleEndian(x.AsSpan(p), 1); p += 4;          // niveaux de mipmap
        BinaryPrimitives.WriteInt32LittleEndian(x.AsSpan(p), dataSize); p += 4;
        if (p != XnbHeaderSize) throw new InvalidOperationException("En-tête XNB inattendu.");
        img.Pixels.CopyTo(x, p);
        return x;
    }

    /// <summary>Lit un XNB Texture2D (format Color, premier niveau) : renvoie l'image à alpha prémultiplié.</summary>
    public static RgbaImage ParseXnb(ReadOnlySpan<byte> x)
    {
        if (x.Length < 10 || x[0] != 'X' || x[1] != 'N' || x[2] != 'B')
            throw new InvalidDataException("Ce n'est pas un fichier XNB.");
        if (x[4] != 5) throw new InvalidDataException($"Version XNB non prise en charge ({x[4]}).");
        if ((x[5] & 0xC0) != 0) throw new InvalidDataException("XNB compressé (LZX/LZ4) non pris en charge.");
        uint total = BinaryPrimitives.ReadUInt32LittleEndian(x.Slice(6));
        if (total != x.Length) throw new InvalidDataException("Taille XNB incohérente.");
        int p = 10;
        int readers = Read7Bit(x, ref p);
        if (readers < 1) throw new InvalidDataException("XNB sans lecteur de type.");
        string firstReader = "";
        for (int i = 0; i < readers; i++)
        {
            int len = Read7Bit(x, ref p);
            string name = Encoding.UTF8.GetString(x.Slice(p, len));
            p += len + 4;
            if (i == 0) firstReader = name;
        }
        if (!firstReader.StartsWith(Texture2DReader, StringComparison.Ordinal))
            throw new InvalidDataException("Ce XNB ne contient pas une texture : " + firstReader);
        Read7Bit(x, ref p); // ressources partagées
        Read7Bit(x, ref p); // index de type
        int format = BinaryPrimitives.ReadInt32LittleEndian(x.Slice(p)); p += 4;
        if (format != 0) throw new InvalidDataException($"Format de surface non pris en charge ({format}).");
        int w = BinaryPrimitives.ReadInt32LittleEndian(x.Slice(p)); p += 4;
        int h = BinaryPrimitives.ReadInt32LittleEndian(x.Slice(p)); p += 4;
        p += 4; // niveaux de mipmap : seul le premier est lu
        int size = BinaryPrimitives.ReadInt32LittleEndian(x.Slice(p)); p += 4;
        if (w <= 0 || h <= 0 || size != (long)w * h * 4 || p + size > x.Length)
            throw new InvalidDataException("Données de texture incohérentes.");
        return new RgbaImage(w, h, x.Slice(p, size).ToArray(), premultiplied: true);
    }

    private static int Read7Bit(ReadOnlySpan<byte> d, ref int pos)
    {
        int r = 0, s = 0;
        while (true)
        {
            if (pos >= d.Length || s > 28) throw new InvalidDataException("Entier 7 bits invalide dans le XNB.");
            byte b = d[pos++];
            r |= (b & 0x7F) << s;
            s += 7;
            if (b < 0x80) return r;
        }
    }

    // ---------- Compression ----------

    public static byte[] Deflate(byte[] data)
    {
        using var ms = new MemoryStream();
        using (var z = new DeflateStream(ms, CompressionLevel.Optimal, leaveOpen: true)) z.Write(data, 0, data.Length);
        return ms.ToArray();
    }

    /// <summary>Décompresse un flux DEFLATE brut (le jeu ne termine pas toujours le flux : on lit tout ce qui est disponible).</summary>
    public static byte[] Inflate(byte[] compressed)
    {
        using var z = new DeflateStream(new MemoryStream(compressed), CompressionMode.Decompress);
        using var o = new MemoryStream();
        var buf = new byte[1 << 16];
        try
        {
            int n;
            while ((n = z.Read(buf, 0, buf.Length)) > 0) o.Write(buf, 0, n);
        }
        catch (InvalidDataException) when (o.Length > 0) { /* flux non terminé : données déjà lues */ }
        return o.ToArray();
    }

    // ---------- Raccourcis ----------

    /// <summary>PNG → données prêtes à ajouter dans data/textures* (XNB compressé).</summary>
    public static byte[] PngToGameTexture(byte[] png, out int width, out int height)
    {
        var img = DecodePng(png);
        width = img.Width;
        height = img.Height;
        return Deflate(BuildXnb(img));
    }

    /// <summary>Texture du jeu (XNB compressé) → image prémultipliée.</summary>
    public static RgbaImage GameTextureToImage(byte[] stored) => ParseXnb(Inflate(stored));

    /// <summary>Texture du jeu → PNG (alpha normal), pour l'aperçu.</summary>
    public static byte[] GameTextureToPng(byte[] stored) => EncodePng(GameTextureToImage(stored));
}
