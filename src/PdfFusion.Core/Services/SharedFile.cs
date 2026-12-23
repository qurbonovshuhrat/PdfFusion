using PdfFusion.Core.Models;

namespace PdfFusion.Core.Services;

/// <summary>
/// Manba fayllarni faqat o'qish uchun ochadi. Boshqa dasturlar faylni o'qishi/yozishi bloklanmaydi,
/// asl fayllar hech qachon o'zgartirilmaydi.
/// </summary>
internal static class SharedFile
{
    private const int BufferSize = 64 * 1024;

    public static FileStream OpenRead(string path, bool sequential = false) =>
        new(path, new FileStreamOptions
        {
            Mode = FileMode.Open,
            Access = FileAccess.Read,
            Share = FileShare.ReadWrite | FileShare.Delete,
            BufferSize = BufferSize,
            Options = sequential ? FileOptions.SequentialScan : FileOptions.None
        });

    /// <summary>Fayl boshidan <paramref name="buffer"/> hajmicha bayt o'qiydi.</summary>
    public static int ReadHeader(string path, Span<byte> buffer)
    {
        using var stream = OpenRead(path);
        return stream.ReadAtLeast(buffer, buffer.Length, throwOnEndOfStream: false);
    }

    /// <summary>Faylni to'liq o'qiydi (faqat rasm fayllari uchun ishlatiladi).</summary>
    public static byte[] ReadAllBytes(string path)
    {
        using var stream = OpenRead(path, sequential: true);
        var length = stream.Length;
        if (length > Array.MaxLength)
        {
            throw new PdfFusionException(ErrorKind.FileTooLarge, path, $"File is too large to load: {length} bytes.");
        }

        var buffer = new byte[length];
        stream.ReadExactly(buffer);
        return buffer;
    }
}
