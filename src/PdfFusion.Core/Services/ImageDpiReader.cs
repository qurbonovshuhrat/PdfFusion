using System.Buffers.Binary;
using PdfFusion.Core.Models;

namespace PdfFusion.Core.Services;

/// <summary>
/// Rasmning fizik o'lchamini aniqlash uchun DPI ni o'qiydi:
/// JPEG — JFIF (APP0) yoki EXIF (APP1) XResolution, PNG — pHYs bo'lagi. Topilmasa null.
/// </summary>
internal static class ImageDpiReader
{
    private const int ScanLimit = 256 * 1024;

    public static double? TryReadHorizontalDpi(string path, SourceFileFormat format)
    {
        try
        {
            using var stream = SharedFile.OpenRead(path);
            var buffer = new byte[(int)Math.Min(stream.Length, ScanLimit)];
            var read = stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
            ReadOnlySpan<byte> data = buffer.AsSpan(0, read);
            var dpi = format switch
            {
                SourceFileFormat.Jpeg => ReadJpeg(data),
                SourceFileFormat.Png => ReadPng(data),
                _ => null
            };
            return dpi is > 1 and < 20000 ? dpi : null;
        }
        catch
        {
            return null;
        }
    }

    internal static double? ReadJpeg(ReadOnlySpan<byte> data)
    {
        double? jfif = null;
        double? exif = null;
        var position = 2; // SOI dan keyin
        while (position + 4 <= data.Length)
        {
            if (data[position] != 0xFF)
            {
                break;
            }

            var marker = data[position + 1];
            if (marker == 0xFF)
            {
                position++;
                continue;
            }

            if (marker is 0xD8 or 0x01 or >= 0xD0 and <= 0xD7)
            {
                position += 2;
                continue;
            }

            if (marker is 0xDA or 0xD9)
            {
                break; // Rasm ma'lumotlari boshlandi
            }

            int length = BinaryPrimitives.ReadUInt16BigEndian(data.Slice(position + 2, 2));
            if (length < 2 || position + 2 + length > data.Length)
            {
                break;
            }

            var segment = data.Slice(position + 4, length - 2);
            if (marker == 0xE0 && segment.Length >= 12 && segment[..5].SequenceEqual("JFIF\0"u8))
            {
                var units = segment[7];
                int density = BinaryPrimitives.ReadUInt16BigEndian(segment.Slice(8, 2));
                if (density > 0)
                {
                    jfif = units switch
                    {
                        1 => density,
                        2 => density * 2.54,
                        _ => null
                    };
                }
            }
            else if (marker == 0xE1 && segment.Length > 6 && segment[..6].SequenceEqual("Exif\0\0"u8))
            {
                exif = ReadExifResolution(segment[6..]);
            }

            position += 2 + length;
        }

        return jfif ?? exif;
    }

    /// <summary>TIFF IFD0 dagi XResolution (0x011A) va ResolutionUnit (0x0128) teglarini o'qiydi.</summary>
    internal static double? ReadExifResolution(ReadOnlySpan<byte> tiff)
    {
        if (tiff.Length < 8)
        {
            return null;
        }

        bool little;
        if (tiff[0] == (byte)'I' && tiff[1] == (byte)'I')
        {
            little = true;
        }
        else if (tiff[0] == (byte)'M' && tiff[1] == (byte)'M')
        {
            little = false;
        }
        else
        {
            return null;
        }

        ushort U16(ReadOnlySpan<byte> s) => little ? BinaryPrimitives.ReadUInt16LittleEndian(s) : BinaryPrimitives.ReadUInt16BigEndian(s);
        uint U32(ReadOnlySpan<byte> s) => little ? BinaryPrimitives.ReadUInt32LittleEndian(s) : BinaryPrimitives.ReadUInt32BigEndian(s);

        if (U16(tiff.Slice(2, 2)) != 42)
        {
            return null;
        }

        var ifd = U32(tiff.Slice(4, 4));
        if (ifd + 2 > tiff.Length)
        {
            return null;
        }

        int count = U16(tiff.Slice((int)ifd, 2));
        double? resolution = null;
        var unit = 2; // dyuym
        for (var i = 0; i < count; i++)
        {
            var entry = (int)ifd + 2 + i * 12;
            if (entry + 12 > tiff.Length)
            {
                break;
            }

            var tag = U16(tiff.Slice(entry, 2));
            var type = U16(tiff.Slice(entry + 2, 2));
            if (tag == 0x011A && type == 5)
            {
                var offset = U32(tiff.Slice(entry + 8, 4));
                if (offset + 8 <= tiff.Length)
                {
                    var numerator = U32(tiff.Slice((int)offset, 4));
                    var denominator = U32(tiff.Slice((int)offset + 4, 4));
                    if (denominator != 0)
                    {
                        resolution = (double)numerator / denominator;
                    }
                }
            }
            else if (tag == 0x0128 && type == 3)
            {
                unit = U16(tiff.Slice(entry + 8, 2));
            }
        }

        return resolution is null ? null : unit == 3 ? resolution * 2.54 : resolution;
    }

    internal static double? ReadPng(ReadOnlySpan<byte> data)
    {
        var position = 8; // PNG imzosidan keyin
        while (position + 12 <= data.Length)
        {
            var length = BinaryPrimitives.ReadUInt32BigEndian(data.Slice(position, 4));
            var type = data.Slice(position + 4, 4);
            if (type.SequenceEqual("IDAT"u8) || length > int.MaxValue)
            {
                break;
            }

            if (type.SequenceEqual("pHYs"u8) && length >= 9 && position + 8 + 9 <= data.Length)
            {
                var chunk = data.Slice(position + 8, 9);
                var pixelsPerUnitX = BinaryPrimitives.ReadUInt32BigEndian(chunk[..4]);
                return chunk[8] == 1 && pixelsPerUnitX > 0 ? pixelsPerUnitX * 0.0254 : null;
            }

            position += 12 + (int)length;
        }

        return null;
    }
}
