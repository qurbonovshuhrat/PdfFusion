namespace PdfFusion.Core.Models;

/// <summary>Birlashtiriladigan bitta manba fayl. Format har doim fayl tarkibidan qayta aniqlanadi.</summary>
/// <param name="FilePath">Faylning to'liq yo'li.</param>
/// <param name="DisplayName">Xatcho'p nomi (null bo'lsa fayl nomi ishlatiladi).</param>
public sealed record MergeInput(string FilePath, string? DisplayName = null);

/// <summary>Jarayon bosqichlari.</summary>
public enum MergeStage
{
    Preparing,
    Processing,
    Saving,
    Completed
}

/// <summary>Jarayon holati haqida xabar (UI ProgressBar uchun).</summary>
/// <param name="Stage">Joriy bosqich.</param>
/// <param name="Percent">0..100 oralig'idagi haqiqiy foiz.</param>
/// <param name="IsIndeterminate">Aniq foizni hisoblab bo'lmaydigan bosqich (masalan, saqlash).</param>
/// <param name="CurrentFileIndex">Joriy fayl indeksi (0 dan), yo'q bo'lsa -1.</param>
/// <param name="TotalFiles">Jami fayllar soni.</param>
/// <param name="CurrentFileName">Joriy fayl nomi.</param>
public readonly record struct MergeProgress(
    MergeStage Stage,
    double Percent,
    bool IsIndeterminate,
    int CurrentFileIndex,
    int TotalFiles,
    string? CurrentFileName);

/// <summary>Muvaffaqiyatli birlashtirish natijasi.</summary>
public sealed record MergeResult(
    string OutputPath,
    int PageCount,
    int FileCount,
    long OutputSizeBytes,
    TimeSpan Elapsed);

/// <summary>Fayl qo'shilganda o'tkaziladigan tekshiruv natijasi.</summary>
public sealed record FileInspectionResult
{
    public required string FilePath { get; init; }

    /// <summary>Tarkib bo'yicha aniqlangan haqiqiy format.</summary>
    public SourceFileFormat Format { get; init; }

    /// <summary>Kengaytma bo'yicha kutilgan format.</summary>
    public SourceFileFormat ExtensionFormat { get; init; }

    public long SizeBytes { get; init; }

    /// <summary>PDF sahifalar soni (rasm uchun 1).</summary>
    public int PageCount { get; init; }

    /// <summary>Rasmning EXIF orientatsiyasi hisobga olingan eni (piksel).</summary>
    public int PixelWidth { get; init; }

    /// <summary>Rasmning EXIF orientatsiyasi hisobga olingan bo'yi (piksel).</summary>
    public int PixelHeight { get; init; }

    public ErrorKind Error { get; init; }

    /// <summary>Log uchun texnik tafsilot.</summary>
    public string? TechnicalDetails { get; init; }

    public bool IsValid => Error == ErrorKind.None;

    /// <summary>Kengaytma haqiqiy formatga mos kelmaydi (masalan, .jpg nomli PNG fayl).</summary>
    public bool HasExtensionMismatch => IsValid && ExtensionFormat != Format;
}
