using PdfFusion.Core.Models;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;

namespace PdfFusion.Core.Services;

/// <summary>
/// Manba PDF'ni sahifalarni import qilish rejimida ochadi va oqim bilan birga boshqaradi.
/// Parolli va buzilgan fayllarni aniq ajratib beradi.
/// </summary>
internal sealed class PdfSource : IDisposable
{
    private readonly FileStream _stream;

    private PdfSource(FileStream stream, PdfDocument document)
    {
        _stream = stream;
        Document = document;
    }

    public PdfDocument Document { get; }

    /// <summary>PDF'ni import rejimida ochadi.</summary>
    /// <exception cref="PdfFusionException">Fayl topilmasa, band bo'lsa, parolli yoki buzilgan bo'lsa.</exception>
    public static PdfSource OpenForImport(string path)
    {
        FileStream stream;
        try
        {
            stream = SharedFile.OpenRead(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException)
        {
            var kind = ExceptionClassifier.Classify(ex);
            throw new PdfFusionException(kind == ErrorKind.Unknown ? ErrorKind.CorruptedFile : kind, path, ex.Message, ex);
        }

        try
        {
            // Eslatma: PDFsharp 6.2.4 da parol-provayder bilan Abort qilish NullReferenceException beradi,
            // shuning uchun provayder bermaymiz — parolli faylda PdfReaderException tashlanadi.
            var document = PdfReader.Open(stream, PdfDocumentOpenMode.Import);
            return new PdfSource(stream, document);
        }
        catch (Exception ex)
        {
            stream.Dispose();
            if (ex is OutOfMemoryException or InsufficientMemoryException)
            {
                throw new PdfFusionException(ErrorKind.InsufficientMemory, path, ex.Message, ex);
            }

            var kind = IsPasswordError(ex) || PdfEncryptionProbe.LooksEncrypted(path)
                ? ErrorKind.PasswordProtected
                : ErrorKind.CorruptedFile;
            throw new PdfFusionException(kind, path, ex.Message, ex);
        }
    }

    private static bool IsPasswordError(Exception exception) =>
        exception is PdfReaderException && exception.Message.Contains("password", StringComparison.OrdinalIgnoreCase);

    public void Dispose()
    {
        Document.Dispose();
        _stream.Dispose();
    }
}

/// <summary>
/// PDF ochilmay qolganda uning shifrlanganligini tekshiradi: trailer yoki xref-oqim lug'atida
/// <c>/Encrypt</c> kaliti bo'lsa, fayl parol bilan himoyalangan hisoblanadi.
/// </summary>
internal static class PdfEncryptionProbe
{
    private const int WindowSize = 256 * 1024;

    public static bool LooksEncrypted(string path)
    {
        try
        {
            using var stream = SharedFile.OpenRead(path);
            var length = stream.Length;
            if (ContainsEncryptKey(stream, 0, Math.Min(length, WindowSize)))
            {
                return true;
            }

            return length > WindowSize && ContainsEncryptKey(stream, Math.Max(WindowSize, length - WindowSize), length);
        }
        catch
        {
            return false;
        }
    }

    private static bool ContainsEncryptKey(FileStream stream, long start, long end)
    {
        var buffer = new byte[end - start];
        stream.Position = start;
        stream.ReadExactly(buffer);
        ReadOnlySpan<byte> key = "/Encrypt"u8;
        ReadOnlySpan<byte> span = buffer;
        var offset = 0;
        while (offset < span.Length)
        {
            var index = span[offset..].IndexOf(key);
            if (index < 0)
            {
                return false;
            }

            var next = offset + index + key.Length;
            if (next >= span.Length)
            {
                return true;
            }

            var c = span[next];
            // "/Encrypt 12 0 R" yoki "/Encrypt<<...>>" — "/EncryptMetadata" emas.
            if (c is (byte)' ' or (byte)'\r' or (byte)'\n' or (byte)'\t' or (byte)'\f' or (byte)'<' or 0 || c is >= (byte)'0' and <= (byte)'9')
            {
                return true;
            }

            offset = next;
        }

        return false;
    }
}
