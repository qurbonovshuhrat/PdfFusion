namespace PdfFusion.Core.Models;

/// <summary>
/// Yadro tomonidan tashlanadigan yagona istisno turi.
/// <see cref="Kind"/> UI uchun, <see cref="Exception.Message"/> esa log uchun (texnik matn).
/// </summary>
public sealed class PdfFusionException : Exception
{
    public PdfFusionException(
        ErrorKind kind,
        string? filePath,
        string technicalMessage,
        Exception? innerException = null,
        bool isOutput = false)
        : base(technicalMessage, innerException)
    {
        Kind = kind;
        FilePath = filePath;
        IsOutput = isOutput;
    }

    /// <summary>Xatolik turi.</summary>
    public ErrorKind Kind { get; }

    /// <summary>Xatolikka sabab bo'lgan fayl (agar ma'lum bo'lsa).</summary>
    public string? FilePath { get; }

    /// <summary>Xatolik natija (saqlanadigan) fayliga tegishli bo'lsa true.</summary>
    public bool IsOutput { get; }
}
