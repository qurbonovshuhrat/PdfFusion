using System.Diagnostics;
using PdfFusion.Core.Models;

namespace PdfFusion.Core.Services;

/// <summary>Saqlash manzilini tekshiradi.</summary>
public static class OutputPathValidator
{
    /// <summary>Yo'lni to'liq ko'rinishga keltiradi va tekshiradi.</summary>
    /// <exception cref="PdfFusionException">Yo'l noto'g'ri yoki papka mavjud bo'lmasa.</exception>
    public static string Validate(string outputPath)
    {
        if (string.IsNullOrWhiteSpace(outputPath))
        {
            throw Invalid(outputPath, "Output path is empty.");
        }

        string fullPath;
        try
        {
            fullPath = Path.GetFullPath(outputPath);
        }
        catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or System.Security.SecurityException)
        {
            throw Invalid(outputPath, ex.Message, ex);
        }

        var fileName = Path.GetFileName(fullPath);
        if (string.IsNullOrWhiteSpace(fileName) || fileName.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0)
        {
            throw Invalid(fullPath, "Output file name is invalid.");
        }

        var directory = Path.GetDirectoryName(fullPath);
        if (string.IsNullOrEmpty(directory) || !Directory.Exists(directory))
        {
            throw Invalid(fullPath, "Output directory does not exist.");
        }

        if (Directory.Exists(fullPath))
        {
            throw Invalid(fullPath, "Output path points to a directory.");
        }

        return fullPath;
    }

    private static PdfFusionException Invalid(string? path, string message, Exception? inner = null) =>
        new(ErrorKind.InvalidOutputPath, path, message, inner, isOutput: true);
}

/// <summary>
/// Vaqtinchalik faylni yakuniy manzilga xavfsiz ko'chiradi. Bir disk ichida bu atomar operatsiya:
/// xatolik bo'lsa foydalanuvchining avvalgi fayli o'zgarishsiz qoladi.
/// </summary>
public static class SafeFileCommitter
{
    public static void Commit(string tempPath, string destinationPath)
    {
        try
        {
            File.Move(tempPath, destinationPath, overwrite: true);
        }
        catch (UnauthorizedAccessException ex) when (File.Exists(destinationPath) && IsLocked(destinationPath))
        {
            // Windows boshqa dasturda ochiq faylni almashtirishda ACCESS_DENIED qaytaradi.
            throw new PdfFusionException(ErrorKind.FileLocked, destinationPath, ex.Message, ex, isOutput: true);
        }
        catch (UnauthorizedAccessException ex)
        {
            throw new PdfFusionException(ErrorKind.AccessDenied, destinationPath, ex.Message, ex, isOutput: true);
        }
        catch (IOException ex)
        {
            var kind = ExceptionClassifier.Classify(ex, isOutput: true);
            throw new PdfFusionException(kind == ErrorKind.Unknown ? ErrorKind.SaveFailed : kind, destinationPath, ex.Message, ex, isOutput: true);
        }
    }

    /// <summary>Fayl boshqa jarayon tomonidan band qilinganligini tekshiradi.</summary>
    internal static bool IsLocked(string path)
    {
        try
        {
            using var stream = new FileStream(path, FileMode.Open, FileAccess.ReadWrite, FileShare.None);
            return false;
        }
        catch (IOException)
        {
            return true;
        }
        catch
        {
            return false;
        }
    }
}

/// <summary>Diskdagi bo'sh joyni aniqlaydi (tarmoq yo'llarida null).</summary>
internal static class DiskSpaceChecker
{
    public static long? GetAvailableBytes(string directory)
    {
        try
        {
            var root = Path.GetPathRoot(directory);
            if (string.IsNullOrEmpty(root) || root.StartsWith(@"\\", StringComparison.Ordinal))
            {
                return null;
            }

            return new DriveInfo(root).AvailableFreeSpace;
        }
        catch
        {
            return null;
        }
    }
}

/// <summary>
/// Progress xabarlarini cheklaydi (UI oqimini bosib yubormaslik uchun) va foizning
/// kamaymasligini kafolatlaydi.
/// </summary>
internal sealed class ProgressReporter
{
    private static readonly long MinInterval = Stopwatch.Frequency / 25; // ~40 ms
    private readonly IProgress<MergeProgress>? _progress;
    private readonly int _totalFiles;
    private long _lastTimestamp;
    private MergeStage? _lastStage;
    private int _lastIndex = int.MinValue;
    private double _lastPercent;

    public ProgressReporter(IProgress<MergeProgress>? progress, int totalFiles)
    {
        _progress = progress;
        _totalFiles = totalFiles;
    }

    public void Report(MergeStage stage, double percent, bool indeterminate, int fileIndex, string? fileName, bool force = false)
    {
        if (_progress is null)
        {
            return;
        }

        percent = Math.Max(_lastPercent, Math.Clamp(percent, 0, 100));
        var now = Stopwatch.GetTimestamp();
        var important = force || stage != _lastStage || fileIndex != _lastIndex;
        if (!important && (now - _lastTimestamp < MinInterval || percent - _lastPercent < 0.1))
        {
            return;
        }

        _lastTimestamp = now;
        _lastStage = stage;
        _lastIndex = fileIndex;
        _lastPercent = percent;
        _progress.Report(new MergeProgress(stage, percent, indeterminate, fileIndex, _totalFiles, fileName));
    }
}
