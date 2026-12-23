using PdfFusion.Core.Models;

namespace PdfFusion.Core.Services;

/// <summary>
/// Fayl formatini kengaytma bo'yicha emas, balki tarkibdagi "magic bytes" bo'yicha aniqlaydi.
/// Shu tufayli kengaytmasi o'zgartirilgan fayllar ham to'g'ri qayta ishlanadi.
/// </summary>
public static class FileFormatDetector
{
    /// <summary>PDF sarlavhasi faylning birinchi 1024 baytida bo'lishi mumkin (PDF spetsifikatsiyasi).</summary>
    public const int HeaderSize = 1024;

    public static IReadOnlyList<string> SupportedExtensions { get; } = [".pdf", ".jpg", ".jpeg", ".png", ".webp"];

    /// <summary>Fayl tanlash oynasi uchun filtr namunasi.</summary>
    public static string DialogFilterPattern { get; } = "*.pdf;*.jpg;*.jpeg;*.png;*.webp";

    private static ReadOnlySpan<byte> PngSignature => [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A];

    private static ReadOnlySpan<byte> PdfSignature => "%PDF-"u8;

    /// <summary>Kengaytma bo'yicha kutilgan format.</summary>
    public static SourceFileFormat FromExtension(string? path)
    {
        var extension = Path.GetExtension(path)?.ToLowerInvariant();
        return extension switch
        {
            ".pdf" => SourceFileFormat.Pdf,
            ".jpg" or ".jpeg" => SourceFileFormat.Jpeg,
            ".png" => SourceFileFormat.Png,
            ".webp" => SourceFileFormat.Webp,
            _ => SourceFileFormat.Unknown
        };
    }

    public static bool HasSupportedExtension(string? path) => FromExtension(path) != SourceFileFormat.Unknown;

    /// <summary>Fayl sarlavhasi baytlari bo'yicha formatni aniqlaydi.</summary>
    public static SourceFileFormat Detect(ReadOnlySpan<byte> header)
    {
        if (header.Length >= 3 && header[0] == 0xFF && header[1] == 0xD8 && header[2] == 0xFF)
        {
            return SourceFileFormat.Jpeg;
        }

        if (header.Length >= PngSignature.Length && header[..PngSignature.Length].SequenceEqual(PngSignature))
        {
            return SourceFileFormat.Png;
        }

        if (header.Length >= 12 && header[..4].SequenceEqual("RIFF"u8) && header.Slice(8, 4).SequenceEqual("WEBP"u8))
        {
            return SourceFileFormat.Webp;
        }

        var limit = Math.Min(header.Length, HeaderSize);
        if (header[..limit].IndexOf(PdfSignature) >= 0)
        {
            return SourceFileFormat.Pdf;
        }

        return SourceFileFormat.Unknown;
    }

    /// <summary>Faylning boshini o'qib, formatini aniqlaydi.</summary>
    /// <exception cref="IOException">Faylni o'qib bo'lmasa.</exception>
    public static SourceFileFormat DetectFromFile(string path)
    {
        Span<byte> buffer = stackalloc byte[HeaderSize];
        var read = SharedFile.ReadHeader(path, buffer);
        return Detect(buffer[..read]);
    }
}
