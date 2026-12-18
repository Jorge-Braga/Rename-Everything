using System.IO;
using System.Text;

namespace RenameEverything.Core;

public sealed class ExifInfo
{
    public DateTime? DateTaken { get; set; }
    public string CameraMake { get; set; } = string.Empty;
    public string CameraModel { get; set; } = string.Empty;
    public int Width { get; set; }
    public int Height { get; set; }

    public string Resolution => Width > 0 && Height > 0 ? $"{Width}x{Height}" : string.Empty;

    public string GetTag(string tagName) => tagName.ToLowerInvariant() switch
    {
        "exifdata" or "data" => DateTaken?.ToString("dd-MM-yyyy") ?? string.Empty,
        "exifdataiso" or "dataiso" => DateTaken?.ToString("yyyy-MM-dd") ?? string.Empty,
        "exifhora" or "hora" => DateTaken?.ToString("HH-mm-ss") ?? string.Empty,
        "exifano" or "ano" => DateTaken?.ToString("yyyy") ?? string.Empty,
        "exifmes" or "mes" => DateTaken?.ToString("MM") ?? string.Empty,
        "exifdia" or "dia" => DateTaken?.ToString("dd") ?? string.Empty,
        "exifcamera" or "camera" => !string.IsNullOrWhiteSpace(CameraModel) ? CameraModel : CameraMake,
        "exifmarca" or "marca" => CameraMake,
        "exifresolucao" or "resolucao" => Resolution,
        _ => string.Empty
    };
}

/// <summary>
/// Leitor leve e 100% nativo (sem dependências externas) de metadados EXIF e dimensões para JPEG.
/// </summary>
public static class ExifReader
{
    public static ExifInfo Read(string filePath)
    {
        var info = new ExifInfo();
        if (!File.Exists(filePath)) return info;

        string ext = Path.GetExtension(filePath);
        if (!ext.Equals(".jpg", StringComparison.OrdinalIgnoreCase) &&
            !ext.Equals(".jpeg", StringComparison.OrdinalIgnoreCase))
            return info;

        try
        {
            using var fs = new FileStream(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite);
            using var br = new BinaryReader(fs);
            if (fs.Length < 4 || br.ReadByte() != 0xFF || br.ReadByte() != 0xD8)
                return info;

            while (fs.Position + 4 <= fs.Length)
            {
                byte b = br.ReadByte();
                if (b != 0xFF) break;
                byte marker = br.ReadByte();
                while (marker == 0xFF && fs.Position < fs.Length)
                    marker = br.ReadByte();

                if (marker == 0xD9 || marker == 0xDA) break; // EOI or SOS

                int segLen = (br.ReadByte() << 8) | br.ReadByte();
                if (segLen < 2 || fs.Position + segLen - 2 > fs.Length) break;
                long segStart = fs.Position;

                // APP1 (EXIF)
                if (marker == 0xE1 && segLen > 8)
                {
                    byte[] seg = br.ReadBytes(segLen - 2);
                    ParseApp1Exif(seg, info);
                }
                // SOF0 / SOF1 / SOF2 (image dimensions)
                else if (marker is 0xC0 or 0xC1 or 0xC2 && segLen >= 7 && info.Width == 0)
                {
                    br.ReadByte(); // precision
                    info.Height = (br.ReadByte() << 8) | br.ReadByte();
                    info.Width = (br.ReadByte() << 8) | br.ReadByte();
                }

                fs.Position = segStart + segLen - 2;
                if (info.DateTaken.HasValue && !string.IsNullOrEmpty(info.CameraModel) && info.Width > 0)
                    break;
            }
        }
        catch
        {
            // Arquivo ilegível ou corrompido
        }

        return info;
    }

    private static void ParseApp1Exif(byte[] data, ExifInfo info)
    {
        if (data.Length < 14) return;
        if (data[0] != 'E' || data[1] != 'x' || data[2] != 'i' || data[3] != 'f' || data[4] != 0 || data[5] != 0)
            return;

        int tiffStart = 6;
        bool littleEndian = data[tiffStart] == 'I' && data[tiffStart + 1] == 'I';
        if (!littleEndian && !(data[tiffStart] == 'M' && data[tiffStart + 1] == 'M'))
            return;

        ushort ReadU16(int o) => littleEndian
            ? (ushort)(data[o] | (data[o + 1] << 8))
            : (ushort)((data[o] << 8) | data[o + 1]);

        uint ReadU32(int o) => littleEndian
            ? (uint)(data[o] | (data[o + 1] << 8) | (data[o + 2] << 16) | (data[o + 3] << 24))
            : (uint)((data[o] << 24) | (data[o + 1] << 16) | (data[o + 2] << 8) | data[o + 3]);

        string ReadAscii(int valOffset, int count)
        {
            if (count <= 0 || valOffset < 0 || valOffset + count > data.Length) return string.Empty;
            return Encoding.ASCII.GetString(data, valOffset, count).Trim('\0', ' ');
        }

        int ifd0Offset = tiffStart + (int)ReadU32(tiffStart + 4);
        int exifIfdOffset = -1;

        void ReadIfd(int ifdOffset)
        {
            if (ifdOffset < tiffStart || ifdOffset + 2 > data.Length) return;
            int entries = ReadU16(ifdOffset);
            int pos = ifdOffset + 2;

            for (int i = 0; i < entries && pos + 12 <= data.Length; i++, pos += 12)
            {
                ushort tag = ReadU16(pos);
                ushort type = ReadU16(pos + 2);
                int count = (int)ReadU32(pos + 4);
                int valField = pos + 8;

                if (tag == 0x8769) // ExifIFDPointer
                {
                    exifIfdOffset = tiffStart + (int)ReadU32(valField);
                    continue;
                }

                if (type == 2) // ASCII
                {
                    int strOffset = count <= 4 ? valField : tiffStart + (int)ReadU32(valField);
                    string s = ReadAscii(strOffset, count);
                    if (tag == 0x010F && string.IsNullOrEmpty(info.CameraMake)) info.CameraMake = s;
                    else if (tag == 0x0110 && string.IsNullOrEmpty(info.CameraModel)) info.CameraModel = s;
                    else if (tag == 0x9003 || (tag == 0x0132 && !info.DateTaken.HasValue))
                    {
                        if (TryParseExifDate(s, out var dt))
                            info.DateTaken = dt;
                    }
                }
            }
        }

        ReadIfd(ifd0Offset);
        if (exifIfdOffset > 0) ReadIfd(exifIfdOffset);
    }

    private static bool TryParseExifDate(string s, out DateTime dt)
    {
        // Standard EXIF format: "YYYY:MM:DD HH:MM:SS"
        return DateTime.TryParseExact(
            s.Trim(),
            new[] { "yyyy:MM:dd HH:mm:ss", "yyyy-MM-dd HH:mm:ss", "yyyy:MM:dd" },
            System.Globalization.CultureInfo.InvariantCulture,
            System.Globalization.DateTimeStyles.None,
            out dt);
    }
}
