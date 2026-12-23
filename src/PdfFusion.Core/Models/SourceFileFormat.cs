namespace PdfFusion.Core.Models;

/// <summary>
/// Fayl tarkibi (signature) bo'yicha aniqlangan haqiqiy format.
/// </summary>
public enum SourceFileFormat
{
    Unknown = 0,
    Pdf,
    Jpeg,
    Png,
    Webp
}

public static class SourceFileFormatExtensions
{
    /// <summary>Format rasm ekanligini bildiradi.</summary>
    public static bool IsImage(this SourceFileFormat format) =>
        format is SourceFileFormat.Jpeg or SourceFileFormat.Png or SourceFileFormat.Webp;

    /// <summary>Foydalanuvchiga ko'rsatiladigan qisqa format nomi.</summary>
    public static string ToDisplayName(this SourceFileFormat format) => format switch
    {
        SourceFileFormat.Pdf => "PDF",
        SourceFileFormat.Jpeg => "JPG",
        SourceFileFormat.Png => "PNG",
        SourceFileFormat.Webp => "WEBP",
        _ => "?"
    };
}
