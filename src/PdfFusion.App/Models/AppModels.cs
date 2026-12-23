using PdfFusion.Core.Models;

namespace PdfFusion.App.Models;

/// <summary>Interfeys mavzusi.</summary>
public enum AppTheme
{
    Light,
    Dark
}

/// <summary>Ro'yxatdagi faylning holati.</summary>
public enum FileItemState
{
    /// <summary>Fayl tekshirilmoqda (sahifa soni, format).</summary>
    Loading,

    /// <summary>Fayl birlashtirishga tayyor.</summary>
    Ready,

    /// <summary>Fayl tayyor, lekin ogohlantirish bor (masalan, kengaytma mos emas).</summary>
    Warning,

    /// <summary>Faylni o'qib bo'lmadi — birlashtirishda o'tkazib yuboriladi.</summary>
    Error
}

/// <summary>Holat satrining ohangi (ikonka va rang tanlash uchun).</summary>
public enum StatusTone
{
    Neutral,
    Info,
    Success,
    Warning,
    Error
}

/// <summary>Muloqot oynasi turi.</summary>
public enum DialogKind
{
    Info,
    Success,
    Warning,
    Error,
    Question
}

/// <summary>Uch tugmali muloqot oynasi natijasi.</summary>
public enum DialogChoice
{
    Primary,
    Secondary,
    Cancel
}

/// <summary>ComboBox uchun qiymat + o'zbekcha nom + izoh.</summary>
public sealed record OptionItem<T>(T Value, string Title, string Description = "")
{
    public override string ToString() => Title;
}

/// <summary>
/// Foydalanuvchi sozlamalari (%LOCALAPPDATA%\PdfFusion\settings.json).
/// Rasm sifati ataylab saqlanmaydi: har ishga tushishda "Original" tanlanadi.
/// </summary>
public sealed class AppSettings
{
    public AppTheme? Theme { get; set; }

    public PageFormat PageFormat { get; set; } = PageFormat.A4;

    public PageOrientationMode Orientation { get; set; } = PageOrientationMode.Auto;

    public ImageFitMode FitMode { get; set; } = ImageFitMode.FitToPage;

    public double MarginMillimeters { get; set; }

    public bool AddBookmarks { get; set; }

    public string? LastInputDirectory { get; set; }

    public string? LastOutputDirectory { get; set; }

    public double WindowWidth { get; set; }

    public double WindowHeight { get; set; }

    public bool WindowMaximized { get; set; }
}
