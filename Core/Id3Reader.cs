using System.Text;
using System.Text.RegularExpressions;

namespace RenomearTudo.Core;

public sealed class Id3Tags
{
    public string Titulo { get; set; } = string.Empty;
    public string Artista { get; set; } = string.Empty;
    public string Album { get; set; } = string.Empty;
    public string Genero { get; set; } = string.Empty;
    public string Ano { get; set; } = string.Empty;
    public string Comentario { get; set; } = string.Empty;
    public string Numero { get; set; } = string.Empty;

    public string GetTag(string tagName) => tagName.ToLowerInvariant() switch
    {
        "titulo" or "título" => Titulo,
        "artista" => Artista,
        "album" or "álbum" => Album,
        "genero" or "gênero" => Genero,
        "ano" => Ano,
        "comentario" or "comentário" => Comentario,
        "numero" or "número" => Numero,
        _ => string.Empty
    };
}

public static class Id3Reader
{
    private static readonly string[] Id3v1Genres =
    {
        "Blues", "Classic Rock", "Country", "Dance", "Disco", "Funk", "Grunge", "Hip-Hop",
        "Jazz", "Metal", "New Age", "Oldies", "Other", "Pop", "R&B", "Rap", "Reggae", "Rock",
        "Techno", "Industrial", "Alternative", "Ska", "Death Metal", "Pranks", "Soundtrack",
        "Euro-Techno", "Ambient", "Trip-Hop", "Vocal", "Jazz+Funk", "Fusion", "Trance",
        "Classical", "Instrumental", "Acid", "House", "Game", "Sound Clip", "Gospel", "Noise",
        "AlternRock", "Bass", "Soul", "Punk", "Space", "Meditative", "Instrumental Pop",
        "Instrumental Rock", "Ethnic", "Gothic", "Darkwave", "Techno-Industrial", "Electronic",
        "Pop-Folk", "Eurodance", "Dream", "Southern Rock", "Comedy", "Cult", "Gangsta", "Top 40",
        "Christian Rap", "Pop/Funk", "Jungle", "Native American", "Cabaret", "New Wave",
        "Psychadelic", "Rave", "Showtunes", "Trailer", "Lo-Fi", "Tribal", "Acid Punk", "Acid Jazz",
        "Polka", "Retro", "Musical", "Rock & Roll", "Hard Rock", "Folk", "Folk-Rock",
        "National Folk", "Swing", "Fast Fusion", "Bebob", "Latin", "Revival", "Celtic",
        "Bluegrass", "Avantgarde", "Gothic Rock", "Progressive Rock", "Psychedelic Rock",
        "Symphonic Rock", "Slow Rock", "Big Band", "Chorus", "Easy Listening", "Acoustic",
        "Humour", "Speech", "Chanson", "Opera", "Chamber Music", "Sonata", "Symphony",
        "Booty Bass", "Primus", "Porn Groove", "Satire", "Slow Jam", "Club", "Tango", "Samba",
        "Folklore", "Ballad", "Power Ballad", "Rhythmic Soul", "Freestyle", "Duet", "Punk Rock",
        "Drum Solo", "A capella", "Euro-House", "Dance Hall", "Goa", "Drum & Bass", "Club-House",
        "Hardcore", "Terror", "Indie", "BritPop", "Negerpunk", "Polsk Punk", "Beat",
        "Christian Gangsta Rap", "Heavy Metal", "Black Metal", "Crossover", "Contemporary Christian",
        "Christian Rock", "Merengue", "Salsa", "Thrash Metal", "Anime", "JPop", "Synthpop"
    };

    public static Id3Tags Read(string filePath)
    {
        var tags = new Id3Tags();
        if (!File.Exists(filePath)) return tags;

        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            ReadId3v2(fs, tags);
            ReadId3v1Fallback(fs, tags);
        }
        catch
        {
            // Arquivo ilegível ou corrompido: retorna o que foi possível ler
        }

        return tags;
    }

    private static void ReadId3v2(FileStream fs, Id3Tags tags)
    {
        if (fs.Length < 10) return;
        fs.Seek(0, SeekOrigin.Begin);
        byte[] header = new byte[10];
        if (fs.Read(header, 0, 10) != 10) return;
        if (header[0] != 'I' || header[1] != 'D' || header[2] != '3') return;

        int major = header[3];
        byte flags = header[5];
        int tagSize = ReadSyncSafeInt(header, 6);
        if (tagSize <= 0 || tagSize > Math.Min(fs.Length - 10, 16 * 1024 * 1024)) return;

        byte[] data = new byte[tagSize];
        int bytesRead = fs.Read(data, 0, tagSize);
        if (bytesRead <= 0) return;

        bool unsyncAll = (flags & 0x80) != 0;
        if (unsyncAll && major < 4)
        {
            data = RemoveUnsynchronisation(data, bytesRead);
            bytesRead = data.Length;
        }

        int pos = 0;
        // Extended header (bit 6)
        if ((flags & 0x40) != 0 && pos + 4 <= bytesRead)
        {
            int extSize = major >= 4 ? ReadSyncSafeInt(data, pos) : ReadBigEndianInt(data, pos);
            pos += (major == 3 ? extSize + 4 : extSize);
        }

        if (major == 2)
        {
            while (pos + 6 <= bytesRead)
            {
                if (data[pos] == 0) break;
                string frameId = Encoding.ASCII.GetString(data, pos, 3);
                int frameSize = (data[pos + 3] << 16) | (data[pos + 4] << 8) | data[pos + 5];
                pos += 6;
                if (frameSize <= 0 || pos + frameSize > bytesRead) break;
                ProcessFrame(frameId, data, pos, frameSize, tags);
                pos += frameSize;
            }
        }
        else if (major is 3 or 4)
        {
            while (pos + 10 <= bytesRead)
            {
                if (data[pos] == 0) break;
                string frameId = Encoding.ASCII.GetString(data, pos, 4);
                int frameSize = major >= 4 ? ReadSyncSafeInt(data, pos + 4) : ReadBigEndianInt(data, pos + 4);
                byte frameFlags2 = data[pos + 9];
                pos += 10;
                if (frameSize <= 0 || pos + frameSize > bytesRead) break;

                byte[] frameSlice = data;
                int sliceOffset = pos;
                int sliceLen = frameSize;

                if (major == 4 && ((frameFlags2 & 0x02) != 0 || unsyncAll))
                {
                    var tmp = new byte[frameSize];
                    Buffer.BlockCopy(data, pos, tmp, 0, frameSize);
                    frameSlice = RemoveUnsynchronisation(tmp, tmp.Length);
                    sliceOffset = 0;
                    sliceLen = frameSlice.Length;
                }

                // Skip data length indicator if set (ID3v2.4 bit 0 of flags2)
                if (major == 4 && (frameFlags2 & 0x01) != 0 && sliceLen >= 4)
                {
                    sliceOffset += 4;
                    sliceLen -= 4;
                }

                ProcessFrame(frameId, frameSlice, sliceOffset, sliceLen, tags);
                pos += frameSize;
            }
        }
    }

    private static void ProcessFrame(string id, byte[] data, int offset, int length, Id3Tags tags)
    {
        if (length <= 1) return;

        switch (id)
        {
            case "TIT2" or "TT2":
                if (string.IsNullOrEmpty(tags.Titulo))
                    tags.Titulo = DecodeTextFrame(data, offset, length);
                break;
            case "TPE1" or "TP1":
                if (string.IsNullOrEmpty(tags.Artista))
                    tags.Artista = DecodeTextFrame(data, offset, length);
                break;
            case "TALB" or "TAL":
                if (string.IsNullOrEmpty(tags.Album))
                    tags.Album = DecodeTextFrame(data, offset, length);
                break;
            case "TCON" or "TCO":
                if (string.IsNullOrEmpty(tags.Genero))
                    tags.Genero = NormalizeGenre(DecodeTextFrame(data, offset, length));
                break;
            case "TYER" or "TDRC" or "TYE":
                if (string.IsNullOrEmpty(tags.Ano))
                {
                    string yr = DecodeTextFrame(data, offset, length);
                    tags.Ano = yr.Length >= 4 ? yr[..4] : yr;
                }
                break;
            case "TRCK" or "TRK":
                if (string.IsNullOrEmpty(tags.Numero))
                {
                    string trk = DecodeTextFrame(data, offset, length);
                    int slash = trk.IndexOf('/');
                    tags.Numero = slash >= 0 ? trk[..slash].Trim() : trk.Trim();
                }
                break;
            case "COMM" or "COM":
                if (string.IsNullOrEmpty(tags.Comentario))
                    tags.Comentario = DecodeCommentFrame(data, offset, length);
                break;
        }
    }

    private static string DecodeTextFrame(byte[] data, int offset, int length)
    {
        byte enc = data[offset];
        return DecodeString(enc, data, offset + 1, length - 1).Trim('\0', ' ');
    }

    private static string DecodeCommentFrame(byte[] data, int offset, int length)
    {
        if (length <= 4) return string.Empty;
        byte enc = data[offset];
        int start = offset + 4; // skip encoding (1) + language (3)
        int end = offset + length;

        if (enc is 1 or 2)
        {
            // UTF-16 null-terminated short description (2 zero bytes aligned)
            int i = start;
            while (i + 1 < end)
            {
                if (data[i] == 0 && data[i + 1] == 0)
                {
                    i += 2;
                    break;
                }
                i += 2;
            }
            if (i < end) return DecodeString(enc, data, i, end - i).Trim('\0', ' ');
        }
        else
        {
            int i = start;
            while (i < end && data[i] != 0) i++;
            i++; // skip null separator
            if (i < end) return DecodeString(enc, data, i, end - i).Trim('\0', ' ');
        }
        return string.Empty;
    }

    private static string DecodeString(byte encodingByte, byte[] data, int offset, int length)
    {
        if (length <= 0) return string.Empty;
        return encodingByte switch
        {
            0 => Encoding.Latin1.GetString(data, offset, length),
            1 => DecodeUtf16WithBom(data, offset, length),
            2 => Encoding.BigEndianUnicode.GetString(data, offset, length),
            3 => Encoding.UTF8.GetString(data, offset, length),
            _ => Encoding.Latin1.GetString(data, offset, length)
        };
    }

    private static string DecodeUtf16WithBom(byte[] data, int offset, int length)
    {
        if (length >= 2)
        {
            if (data[offset] == 0xFF && data[offset + 1] == 0xFE)
                return Encoding.Unicode.GetString(data, offset + 2, length - 2);
            if (data[offset] == 0xFE && data[offset + 1] == 0xFF)
                return Encoding.BigEndianUnicode.GetString(data, offset + 2, length - 2);
        }
        return Encoding.Unicode.GetString(data, offset, length);
    }

    private static string NormalizeGenre(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw)) return string.Empty;
        raw = raw.Trim();
        var m = Regex.Match(raw, @"^\((\d+)\)(.*)$");
        if (m.Success)
        {
            string trailing = m.Groups[2].Value.Trim();
            if (!string.IsNullOrEmpty(trailing)) return trailing;
            if (int.TryParse(m.Groups[1].Value, out int idx) && idx >= 0 && idx < Id3v1Genres.Length)
                return Id3v1Genres[idx];
        }
        if (int.TryParse(raw, out int directIdx) && directIdx >= 0 && directIdx < Id3v1Genres.Length)
            return Id3v1Genres[directIdx];
        return raw;
    }

    private static void ReadId3v1Fallback(FileStream fs, Id3Tags tags)
    {
        if (fs.Length < 128) return;
        fs.Seek(-128, SeekOrigin.End);
        byte[] buf = new byte[128];
        if (fs.Read(buf, 0, 128) != 128) return;
        if (buf[0] != 'T' || buf[1] != 'A' || buf[2] != 'G') return;

        string ReadField(int start, int len) =>
            Encoding.Latin1.GetString(buf, start, len).TrimEnd('\0', ' ');

        if (string.IsNullOrEmpty(tags.Titulo)) tags.Titulo = ReadField(3, 30);
        if (string.IsNullOrEmpty(tags.Artista)) tags.Artista = ReadField(33, 30);
        if (string.IsNullOrEmpty(tags.Album)) tags.Album = ReadField(63, 30);
        if (string.IsNullOrEmpty(tags.Ano)) tags.Ano = ReadField(93, 4);

        // ID3v1.1 track number is stored in byte 126 when byte 125 == 0
        if (buf[125] == 0 && buf[126] != 0)
        {
            if (string.IsNullOrEmpty(tags.Comentario)) tags.Comentario = ReadField(97, 28);
            if (string.IsNullOrEmpty(tags.Numero)) tags.Numero = buf[126].ToString();
        }
        else
        {
            if (string.IsNullOrEmpty(tags.Comentario)) tags.Comentario = ReadField(97, 30);
        }

        if (string.IsNullOrEmpty(tags.Genero))
        {
            int g = buf[127];
            if (g < Id3v1Genres.Length) tags.Genero = Id3v1Genres[g];
        }
    }

    private static int ReadSyncSafeInt(byte[] b, int o) =>
        ((b[o] & 0x7F) << 21) | ((b[o + 1] & 0x7F) << 14) | ((b[o + 2] & 0x7F) << 7) | (b[o + 3] & 0x7F);

    private static int ReadBigEndianInt(byte[] b, int o) =>
        (b[o] << 24) | (b[o + 1] << 16) | (b[o + 2] << 8) | b[o + 3];

    private static byte[] RemoveUnsynchronisation(byte[] src, int len)
    {
        var list = new List<byte>(len);
        for (int i = 0; i < len; i++)
        {
            list.Add(src[i]);
            if (src[i] == 0xFF && i + 1 < len && src[i + 1] == 0x00)
                i++;
        }
        return list.ToArray();
    }
}
