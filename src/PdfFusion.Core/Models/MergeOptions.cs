namespace PdfFusion.Core.Models;

/// <summary>Rasmlar joylashtiriladigan sahifa formati.</summary>
public enum PageFormat
{
    A4,
    A3,
    A5,
    Letter
}

/// <summary>Rasm sahifasining orientatsiyasi.</summary>
public enum PageOrientationMode
{
    /// <summary>Rasm eni bo'yidan katta bo'lsa gorizontal, aks holda vertikal.</summary>
    Auto,
    Portrait,
    Landscape
}

/// <summary>Rasmni sahifaga joylashtirish usuli. Har ikkalasida rasm markazda va proporsiyasi saqlanadi.</summary>
public enum ImageFitMode
{
    /// <summary>Rasm chekkalar ichidagi maydonga to'liq sig'diriladi (kattalashtirish yoki kichraytirish).</summary>
    FitToPage,

    /// <summary>Rasm asl fizik o'lchamida (DPI bo'yicha) qo'yiladi, sahifadan katta bo'lsa kichraytiriladi.</summary>
    ShrinkOnly
}

/// <summary>Rasmlar sifati / siqish darajasi. PDF sahifalariga hech qachon qo'llanilmaydi.</summary>
public enum ImageQuality
{
    /// <summary>Asl sifat: JPEG baytlari o'zgarishsiz, PNG/WEBP esa yo'qotishsiz joylanadi.</summary>
    Original,
    High,
    Medium,
    Strong
}

/// <summary>Birlashtirish sozlamalari.</summary>
public sealed record MergeOptions
{
    public static MergeOptions Default { get; } = new();

    public PageFormat PageFormat { get; init; } = PageFormat.A4;

    public PageOrientationMode Orientation { get; init; } = PageOrientationMode.Auto;

    public ImageFitMode FitMode { get; init; } = ImageFitMode.FitToPage;

    /// <summary>Rasm sahifalaridagi chekka (mm).</summary>
    public double MarginMillimeters { get; init; }

    public ImageQuality ImageQuality { get; init; } = ImageQuality.Original;

    /// <summary>Har bir manba fayl uchun xatcho'p (bookmark) qo'shish.</summary>
    public bool AddBookmarks { get; init; }
}

/// <summary>Siqish rejimlari uchun aniq parametrlar.</summary>
public readonly record struct ImageQualityProfile(int MaxDpi, int JpegQuality, bool UseChromaSubsampling)
{
    /// <summary>Asl sifat uchun null qaytaradi (qayta siqish yo'q).</summary>
    public static ImageQualityProfile? For(ImageQuality quality) => quality switch
    {
        ImageQuality.High => new ImageQualityProfile(300, 92, false),
        ImageQuality.Medium => new ImageQualityProfile(200, 80, true),
        ImageQuality.Strong => new ImageQualityProfile(150, 65, true),
        _ => null
    };
}
