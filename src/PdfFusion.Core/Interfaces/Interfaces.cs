using PdfFusion.Core.Models;

namespace PdfFusion.Core.Interfaces;

/// <summary>Texnik log yozuvchi (foydalanuvchiga ko'rsatilmaydi).</summary>
public interface IAppLogger
{
    void Info(string message);

    void Warning(string message, Exception? exception = null);

    void Error(string message, Exception? exception = null);
}

/// <summary>Qo'shilgan faylni tekshiradi: format, sahifalar soni, buzilganlik, parol.</summary>
public interface IFileInspector
{
    /// <summary>Faylni fon oqimida tekshiradi.</summary>
    Task<FileInspectionResult> InspectAsync(string filePath, CancellationToken cancellationToken = default);

    /// <summary>Faylni joriy oqimda tekshiradi. Istisno tashlamaydi (bekor qilishdan tashqari).</summary>
    FileInspectionResult Inspect(string filePath, CancellationToken cancellationToken = default);
}

/// <summary>PDF va rasmlarni bitta PDF hujjatga birlashtiruvchi servis.</summary>
public interface IPdfMergeService
{
    /// <summary>
    /// Fayllarni berilgan tartibda birlashtiradi. Natija avval vaqtinchalik faylga yoziladi va faqat
    /// muvaffaqiyatli tugagach <paramref name="outputPath"/> manziliga ko'chiriladi.
    /// </summary>
    /// <exception cref="PdfFusionException">Har qanday kutilgan xatolik.</exception>
    /// <exception cref="OperationCanceledException">Jarayon bekor qilinganda.</exception>
    Task<MergeResult> MergeAsync(
        IReadOnlyList<MergeInput> inputs,
        string outputPath,
        MergeOptions? options = null,
        IProgress<MergeProgress>? progress = null,
        CancellationToken cancellationToken = default);
}

/// <summary>Noyob nomli vaqtinchalik fayllarni yaratish va tozalash.</summary>
public interface ITempFileManager
{
    /// <summary>Berilgan papkada noyob vaqtinchalik fayl yo'lini yaratadi va ro'yxatga oladi.</summary>
    string CreateTempFilePath(string directory);

    /// <summary>Vaqtinchalik faylni o'chiradi va ro'yxatdan chiqaradi.</summary>
    void Delete(string path);

    /// <summary>Fayl yakuniy manzilga ko'chirilgach, uni faqat ro'yxatdan chiqaradi.</summary>
    void Release(string path);

    /// <summary>Joriy seansdagi barcha vaqtinchalik fayllarni o'chiradi.</summary>
    void CleanupAll();

    /// <summary>Oldingi (kutilmaganda yopilgan) seanslardan qolgan vaqtinchalik fayllarni o'chiradi.</summary>
    int CleanupStaleFiles();

    IReadOnlyCollection<string> TrackedFiles { get; }
}
