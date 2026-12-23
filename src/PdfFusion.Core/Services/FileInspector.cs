using PdfFusion.Core.Interfaces;
using PdfFusion.Core.Models;

namespace PdfFusion.Core.Services;

/// <summary>
/// Fayl qo'shilganda uni tekshiradi: mavjudligi, hajmi, haqiqiy formati, PDF sahifalari soni,
/// parol himoyasi va rasmning butunligi. Natijani istisnosiz qaytaradi.
/// </summary>
public sealed class FileInspector : IFileInspector
{
    /// <summary>Maksimal fayl hajmi (~2 GB) — PDFsharp ofsetlari cheklovi.</summary>
    public const long MaxFileSizeBytes = int.MaxValue;

    /// <summary>Maksimal rasm o'lchami (piksel) — xotira sarfini nazorat qilish uchun.</summary>
    public const long MaxImagePixels = 150_000_000;

    private readonly IAppLogger _logger;

    public FileInspector(IAppLogger? logger = null) => _logger = logger ?? NullLogger.Instance;

    public Task<FileInspectionResult> InspectAsync(string filePath, CancellationToken cancellationToken = default) =>
        Task.Run(() => Inspect(filePath, cancellationToken), cancellationToken);

    public FileInspectionResult Inspect(string filePath, CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(filePath);
        cancellationToken.ThrowIfCancellationRequested();

        var result = new FileInspectionResult
        {
            FilePath = filePath,
            ExtensionFormat = FileFormatDetector.FromExtension(filePath)
        };

        try
        {
            var info = new FileInfo(filePath);
            if (!info.Exists)
            {
                return result with { Error = ErrorKind.FileNotFound };
            }

            result = result with { SizeBytes = info.Length };
            if (info.Length == 0)
            {
                return result with { Error = ErrorKind.EmptyFile };
            }

            if (info.Length > MaxFileSizeBytes)
            {
                return result with { Error = ErrorKind.FileTooLarge };
            }

            var format = FileFormatDetector.DetectFromFile(filePath);
            if (format == SourceFileFormat.Unknown)
            {
                return result with { Error = ErrorKind.UnsupportedFormat };
            }

            result = result with { Format = format };
            cancellationToken.ThrowIfCancellationRequested();
            return format == SourceFileFormat.Pdf ? InspectPdf(result) : InspectImage(result, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (PdfFusionException ex)
        {
            _logger.Warning($"Inspection failed ({ex.Kind}) for '{filePath}': {ex.Message}", ex.InnerException);
            return result with { Error = ex.Kind, TechnicalDetails = ex.Message };
        }
        catch (Exception ex)
        {
            var kind = ExceptionClassifier.Classify(ex);
            if (kind == ErrorKind.Unknown)
            {
                kind = ErrorKind.CorruptedFile;
            }

            _logger.Warning($"Inspection failed ({kind}) for '{filePath}'.", ex);
            return result with { Error = kind, TechnicalDetails = ex.Message };
        }
    }

    private static FileInspectionResult InspectPdf(FileInspectionResult result)
    {
        using var source = PdfSource.OpenForImport(result.FilePath);
        var pages = source.Document.PageCount;
        return pages == 0
            ? result with { Error = ErrorKind.NoPages }
            : result with { PageCount = pages };
    }

    private static FileInspectionResult InspectImage(FileInspectionResult result, CancellationToken cancellationToken)
    {
        var (width, height) = ImageRenderer.Validate(result.FilePath, MaxImagePixels, cancellationToken);
        return result with { PageCount = 1, PixelWidth = width, PixelHeight = height };
    }
}
