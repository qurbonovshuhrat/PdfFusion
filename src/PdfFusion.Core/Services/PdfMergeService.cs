using System.Diagnostics;
using PdfFusion.Core.Interfaces;
using PdfFusion.Core.Models;
using PdfSharp.Pdf;

namespace PdfFusion.Core.Services;

/// <summary>
/// PDF va rasm fayllarini foydalanuvchi belgilagan tartibda bitta PDF hujjatga birlashtiradi.
/// <list type="bullet">
/// <item>PDF sahifalari rasmga aylantirilmaydi: matn, vektor grafika, o'lcham va orientatsiya saqlanadi.</item>
/// <item>Jarayon fon oqimida bajariladi, haqiqiy progress va bekor qilish qo'llab-quvvatlanadi.</item>
/// <item>Natija avval vaqtinchalik faylga yoziladi, keyin atomar ravishda yakuniy manzilga ko'chiriladi.</item>
/// </list>
/// </summary>
public sealed class PdfMergeService : IPdfMergeService
{
    /// <summary>Fayllarni qayta ishlash progressning shu qismini egallaydi, qolgani — saqlash.</summary>
    private const double ProcessingShare = 95.0;
    private const long DiskSpaceReserveBytes = 1024 * 1024;

    private readonly ITempFileManager _tempFiles;
    private readonly IAppLogger _logger;
    private readonly ImagePageWriter _imageWriter;

    public PdfMergeService(ITempFileManager tempFiles, IAppLogger? logger = null)
    {
        _tempFiles = tempFiles ?? throw new ArgumentNullException(nameof(tempFiles));
        _logger = logger ?? NullLogger.Instance;
        _imageWriter = new ImagePageWriter(_logger);
    }

    public Task<MergeResult> MergeAsync(
        IReadOnlyList<MergeInput> inputs,
        string outputPath,
        MergeOptions? options = null,
        IProgress<MergeProgress>? progress = null,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(inputs);
        ArgumentNullException.ThrowIfNull(outputPath);
        var snapshot = inputs.ToArray(); // Chaqiruvchi ro'yxatni o'zgartirsa ham tartib saqlanadi.
        return Task.Run(() => Merge(snapshot, outputPath, options ?? MergeOptions.Default, progress, cancellationToken), cancellationToken);
    }

    /// <summary>Sinxron birlashtirish (fon oqimida chaqiriladi).</summary>
    internal MergeResult Merge(
        IReadOnlyList<MergeInput> inputs,
        string outputPath,
        MergeOptions options,
        IProgress<MergeProgress>? progress,
        CancellationToken cancellationToken)
    {
        var stopwatch = Stopwatch.StartNew();
        var reporter = new ProgressReporter(progress, inputs.Count);
        reporter.Report(MergeStage.Preparing, 0, true, -1, null, force: true);

        if (inputs.Count == 0)
        {
            throw new PdfFusionException(ErrorKind.EmptyList, null, "No input files were provided.");
        }

        var destination = OutputPathValidator.Validate(outputPath);
        var sources = PrepareSources(inputs, destination, cancellationToken);
        EnsureDiskSpace(sources, destination, options);
        cancellationToken.ThrowIfCancellationRequested();

        var tempPath = _tempFiles.CreateTempFilePath(Path.GetDirectoryName(destination)!);
        var committed = false;
        try
        {
            int pageCount;
            using (var output = CreateOutputDocument(destination))
            {
                pageCount = AppendSources(output, sources, options, reporter, cancellationToken);
                cancellationToken.ThrowIfCancellationRequested();

                // PDFsharp saqlash jarayoni progress bermaydi — noaniq (indeterminate) holat.
                reporter.Report(MergeStage.Saving, ProcessingShare, true, sources.Count - 1, null, force: true);
                SaveDocument(output, tempPath, destination);
            }

            // Oxirgi imkoniyat: shu nuqtadan keyin bekor qilish natijaga ta'sir qilmaydi.
            cancellationToken.ThrowIfCancellationRequested();
            SafeFileCommitter.Commit(tempPath, destination);
            committed = true;
            _tempFiles.Release(tempPath);

            var size = new FileInfo(destination).Length;
            reporter.Report(MergeStage.Completed, 100, false, sources.Count - 1, null, force: true);
            _logger.Info($"Merge completed: {sources.Count} file(s), {pageCount} page(s), {size} bytes, {stopwatch.Elapsed.TotalSeconds:0.00}s.");
            return new MergeResult(destination, pageCount, sources.Count, size, stopwatch.Elapsed);
        }
        finally
        {
            if (!committed)
            {
                _tempFiles.Delete(tempPath); // Bekor qilish yoki xatolikda vaqtinchalik fayl qolmaydi.
            }
        }
    }

    private sealed record SourceFile(string Path, string DisplayName, SourceFileFormat Format, long Size);

    private static List<SourceFile> PrepareSources(IReadOnlyList<MergeInput> inputs, string destination, CancellationToken cancellationToken)
    {
        var sources = new List<SourceFile>(inputs.Count);
        foreach (var input in inputs)
        {
            cancellationToken.ThrowIfCancellationRequested();
            if (input is null || string.IsNullOrWhiteSpace(input.FilePath))
            {
                throw new PdfFusionException(ErrorKind.FileNotFound, input?.FilePath, "Input path is empty.");
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(input.FilePath);
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException)
            {
                throw new PdfFusionException(ErrorKind.FileNotFound, input.FilePath, ex.Message, ex);
            }

            if (string.Equals(fullPath, destination, StringComparison.OrdinalIgnoreCase))
            {
                throw new PdfFusionException(ErrorKind.OutputIsInput, destination, "Output path equals one of the input files.", isOutput: true);
            }

            var info = new FileInfo(fullPath);
            if (!info.Exists)
            {
                throw new PdfFusionException(ErrorKind.FileNotFound, fullPath, "Input file does not exist.");
            }

            if (info.Length == 0)
            {
                throw new PdfFusionException(ErrorKind.EmptyFile, fullPath, "Input file is empty.");
            }

            if (info.Length > FileInspector.MaxFileSizeBytes)
            {
                throw new PdfFusionException(ErrorKind.FileTooLarge, fullPath, $"Input file is too large: {info.Length} bytes.");
            }

            SourceFileFormat format;
            try
            {
                format = FileFormatDetector.DetectFromFile(fullPath);
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
            {
                var kind = ExceptionClassifier.Classify(ex);
                throw new PdfFusionException(kind == ErrorKind.Unknown ? ErrorKind.CorruptedFile : kind, fullPath, ex.Message, ex);
            }

            if (format == SourceFileFormat.Unknown)
            {
                throw new PdfFusionException(ErrorKind.UnsupportedFormat, fullPath, "File content is not PDF, JPEG, PNG or WEBP.");
            }

            var displayName = string.IsNullOrWhiteSpace(input.DisplayName)
                ? Path.GetFileNameWithoutExtension(fullPath)
                : input.DisplayName;
            sources.Add(new SourceFile(fullPath, displayName, format, info.Length));
        }

        return sources;
    }

    /// <summary>
    /// Oldindan tekshiruv: natija kamida PDF va (asl sifatdagi) JPEG fayllar hajmicha joy egallaydi.
    /// Qolgan holatlar saqlash vaqtida "disk to'ldi" xatosini ushlash orqali nazorat qilinadi.
    /// </summary>
    private static void EnsureDiskSpace(List<SourceFile> sources, string destination, MergeOptions options)
    {
        var lowerBound = sources
            .Where(s => s.Format == SourceFileFormat.Pdf || (s.Format == SourceFileFormat.Jpeg && options.ImageQuality == ImageQuality.Original))
            .Sum(s => s.Size);
        var available = DiskSpaceChecker.GetAvailableBytes(Path.GetDirectoryName(destination)!);
        if (available is { } free && free < lowerBound + DiskSpaceReserveBytes)
        {
            throw new PdfFusionException(
                ErrorKind.DiskFull,
                destination,
                $"Not enough free space: at least {lowerBound + DiskSpaceReserveBytes} bytes required, {free} available.",
                isOutput: true);
        }
    }

    private static PdfDocument CreateOutputDocument(string destination)
    {
        var document = new PdfDocument();
        document.Info.Title = Path.GetFileNameWithoutExtension(destination);
        document.Info.Creator = "PDF Fusion";
        document.Options.CompressContentStreams = true;
        return document;
    }

    private int AppendSources(PdfDocument output, List<SourceFile> sources, MergeOptions options, ProgressReporter reporter, CancellationToken cancellationToken)
    {
        // Progress fayl hajmlari bo'yicha og'irlashtiriladi, PDF ichida esa sahifama-sahifa yangilanadi.
        var totalWeight = sources.Sum(s => Math.Max(1L, s.Size));
        long completedWeight = 0;
        var pageCount = 0;

        for (var index = 0; index < sources.Count; index++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var source = sources[index];
            var weight = Math.Max(1L, source.Size);
            var fileName = Path.GetFileName(source.Path);
            var baseWeight = completedWeight;
            double Percent(double fraction) => ProcessingShare * (baseWeight + weight * fraction) / totalWeight;

            reporter.Report(MergeStage.Processing, Percent(0), false, index, fileName, force: true);
            try
            {
                PdfPage firstPage;
                int added;
                if (source.Format == SourceFileFormat.Pdf)
                {
                    var currentIndex = index;
                    (firstPage, added) = ImportPdf(output, source, f => reporter.Report(MergeStage.Processing, Percent(f), false, currentIndex, fileName), cancellationToken);
                }
                else
                {
                    firstPage = _imageWriter.AddImagePage(output, source.Path, source.Format, options, cancellationToken);
                    added = 1;
                }

                if (options.AddBookmarks)
                {
                    output.Outlines.Add(source.DisplayName, firstPage, true);
                }

                pageCount += added;
            }
            catch (OperationCanceledException)
            {
                throw;
            }
            catch (PdfFusionException)
            {
                throw;
            }
            catch (Exception ex)
            {
                var kind = ExceptionClassifier.Classify(ex);
                if (kind is ErrorKind.Unknown or ErrorKind.InvalidOutputPath)
                {
                    kind = ErrorKind.CorruptedFile; // Kutubxona faylni o'qiy olmadi.
                }

                throw new PdfFusionException(kind, source.Path, ex.Message, ex);
            }

            completedWeight += weight;
            reporter.Report(MergeStage.Processing, ProcessingShare * completedWeight / totalWeight, false, index, fileName);
        }

        if (options.AddBookmarks && sources.Count > 0)
        {
            output.PageMode = PdfPageMode.UseOutlines;
        }

        return pageCount;
    }

    /// <summary>Manba PDF sahifalarini asl holida (o'lcham, Rotate, resurslar, annotatsiyalar) import qiladi.</summary>
    private static (PdfPage FirstPage, int Count) ImportPdf(PdfDocument output, SourceFile source, Action<double> onPage, CancellationToken cancellationToken)
    {
        using var pdf = PdfSource.OpenForImport(source.Path);
        var document = pdf.Document;
        var count = document.PageCount;
        if (count == 0)
        {
            throw new PdfFusionException(ErrorKind.NoPages, source.Path, "PDF document has no pages.");
        }

        PdfPage? first = null;
        for (var i = 0; i < count; i++)
        {
            cancellationToken.ThrowIfCancellationRequested();
            var imported = output.AddPage(document.Pages[i]);
            first ??= imported;
            onPage((i + 1) / (double)count);
        }

        if (document.Version > output.Version)
        {
            output.Version = document.Version;
        }

        return (first!, count);
    }

    private static void SaveDocument(PdfDocument document, string tempPath, string destination)
    {
        try
        {
            using var stream = new FileStream(tempPath, new FileStreamOptions
            {
                Mode = FileMode.CreateNew,
                Access = FileAccess.Write,
                Share = FileShare.None,
                BufferSize = 1 << 16
            });
            document.Save(stream, closeStream: false);
            stream.Flush(flushToDisk: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException)
        {
            var kind = ExceptionClassifier.Classify(ex, isOutput: true);
            if (kind == ErrorKind.Unknown)
            {
                kind = ErrorKind.SaveFailed;
            }

            throw new PdfFusionException(kind, destination, ex.Message, ex, isOutput: true);
        }
        catch (Exception ex) when (ex is OutOfMemoryException or InsufficientMemoryException)
        {
            throw new PdfFusionException(ErrorKind.InsufficientMemory, destination, ex.Message, ex, isOutput: true);
        }
        catch (Exception ex) when (ex is not PdfFusionException and not OperationCanceledException)
        {
            throw new PdfFusionException(ErrorKind.SaveFailed, destination, ex.Message, ex, isOutput: true);
        }
    }
}
