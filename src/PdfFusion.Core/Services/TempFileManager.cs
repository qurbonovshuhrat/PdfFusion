using System.Diagnostics;
using System.Text.RegularExpressions;
using PdfFusion.Core.Interfaces;

namespace PdfFusion.Core.Services;

/// <summary>
/// Vaqtinchalik fayllarni boshqaradi. Har bir fayl noyob nomga ega (<c>~PdfFusion_{GUID}.tmp</c>)
/// va faqat shu naqshga mos fayllar o'chiriladi — foydalanuvchi fayllariga hech qachon tegilmaydi.
/// Har bir jarayon o'z jurnaliga yozadi: dastur kutilmaganda yopilsa, keyingi ishga tushishda
/// qolib ketgan fayllar tozalanadi.
/// </summary>
public sealed partial class TempFileManager : ITempFileManager
{
    public const string FilePrefix = "~PdfFusion_";
    public const string FileExtension = ".tmp";

    private readonly object _sync = new();
    private readonly HashSet<string> _tracked = new(StringComparer.OrdinalIgnoreCase);
    private readonly string? _journalDirectory;
    private readonly string? _journalPath;
    private readonly IAppLogger _logger;

    /// <param name="journalDirectory">Jurnal papkasi (null — jurnalsiz, masalan testlarda).</param>
    /// <param name="logger">Logger.</param>
    public TempFileManager(string? journalDirectory = null, IAppLogger? logger = null)
    {
        _logger = logger ?? NullLogger.Instance;
        if (!string.IsNullOrWhiteSpace(journalDirectory))
        {
            _journalDirectory = journalDirectory;
            _journalPath = Path.Combine(journalDirectory, $"journal-{Environment.ProcessId}.txt");
        }
    }

    public IReadOnlyCollection<string> TrackedFiles
    {
        get
        {
            lock (_sync)
            {
                return _tracked.ToArray();
            }
        }
    }

    public string CreateTempFilePath(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        var path = Path.Combine(directory, FilePrefix + Guid.NewGuid().ToString("N") + FileExtension);
        lock (_sync)
        {
            _tracked.Add(path);
            PersistJournal();
        }

        return path;
    }

    public void Delete(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        if (!IsTempFileName(Path.GetFileName(path)))
        {
            _logger.Warning($"Refusing to delete a file that is not a PDF Fusion temp file: '{path}'.");
            return;
        }

        TryDeleteFile(path);
        lock (_sync)
        {
            _tracked.Remove(path);
            PersistJournal();
        }
    }

    public void Release(string path)
    {
        ArgumentNullException.ThrowIfNull(path);
        lock (_sync)
        {
            _tracked.Remove(path);
            PersistJournal();
        }
    }

    public void CleanupAll()
    {
        string[] files;
        lock (_sync)
        {
            files = _tracked.ToArray();
        }

        foreach (var file in files)
        {
            if (IsTempFileName(Path.GetFileName(file)))
            {
                TryDeleteFile(file);
            }
        }

        lock (_sync)
        {
            _tracked.Clear();
            PersistJournal();
        }
    }

    public int CleanupStaleFiles()
    {
        if (_journalDirectory is null || !Directory.Exists(_journalDirectory))
        {
            return 0;
        }

        var deleted = 0;
        foreach (var journal in Directory.EnumerateFiles(_journalDirectory, "journal-*.txt"))
        {
            if (string.Equals(journal, _journalPath, StringComparison.OrdinalIgnoreCase)
                || !TryParseProcessId(journal, out var processId)
                || IsProcessAlive(processId))
            {
                continue; // Ishlayotgan boshqa nusxaning fayllariga tegmaymiz.
            }

            try
            {
                foreach (var line in File.ReadAllLines(journal))
                {
                    var candidate = line.Trim();
                    if (candidate.Length == 0 || !Path.IsPathFullyQualified(candidate) || !IsTempFileName(Path.GetFileName(candidate)))
                    {
                        continue;
                    }

                    if (TryDeleteFile(candidate))
                    {
                        deleted++;
                    }
                }

                File.Delete(journal);
            }
            catch (Exception ex)
            {
                _logger.Warning($"Could not process stale temp journal '{journal}'.", ex);
            }
        }

        if (deleted > 0)
        {
            _logger.Info($"Removed {deleted} stale temporary file(s) from a previous session.");
        }

        return deleted;
    }

    /// <summary>Fayl nomi PDF Fusion vaqtinchalik fayli naqshiga mos keladimi.</summary>
    public static bool IsTempFileName(string? fileName) => fileName is not null && TempNameRegex().IsMatch(fileName);

    [GeneratedRegex(@"^~PdfFusion_[0-9a-f]{32}\.tmp$", RegexOptions.IgnoreCase | RegexOptions.CultureInvariant)]
    private static partial Regex TempNameRegex();

    private static bool TryParseProcessId(string journalPath, out int processId)
    {
        var name = Path.GetFileNameWithoutExtension(journalPath);
        return int.TryParse(name.AsSpan("journal-".Length), out processId);
    }

    private static bool IsProcessAlive(int processId)
    {
        try
        {
            using var process = Process.GetProcessById(processId);
            return !process.HasExited;
        }
        catch (ArgumentException)
        {
            return false;
        }
        catch (InvalidOperationException)
        {
            return false;
        }
        catch
        {
            return true; // Ishonch yo'q — xavfsiz tomonni tanlaymiz.
        }
    }

    private void PersistJournal()
    {
        if (_journalPath is null)
        {
            return;
        }

        try
        {
            if (_tracked.Count == 0)
            {
                if (File.Exists(_journalPath))
                {
                    File.Delete(_journalPath);
                }

                return;
            }

            Directory.CreateDirectory(_journalDirectory!);
            File.WriteAllLines(_journalPath, _tracked);
        }
        catch (Exception ex)
        {
            _logger.Warning("Could not update temp file journal.", ex);
        }
    }

    private bool TryDeleteFile(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                File.Delete(path);
                return true;
            }
        }
        catch (Exception ex)
        {
            _logger.Warning($"Could not delete temporary file '{path}'.", ex);
        }

        return false;
    }
}
