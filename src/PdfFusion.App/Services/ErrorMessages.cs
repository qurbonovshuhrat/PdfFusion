using PdfFusion.Core.Models;

namespace PdfFusion.App.Services;

/// <summary>
/// Xato turlarini foydalanuvchiga tushunarli o'zbekcha matnlarga aylantiradi.
/// Texnik tafsilotlar (stack trace) faqat log faylga yoziladi.
/// </summary>
public static class ErrorMessages
{
    public const string GeneralTitle = "Xatolik yuz berdi";

    /// <summary>Kiruvchi (birlashtiriladigan) fayl uchun xabar.</summary>
    public static string ForInput(ErrorKind kind) => kind switch
    {
        ErrorKind.FileNotFound => "Fayl topilmadi. U o‘chirilgan yoki boshqa joyga ko‘chirilgan bo‘lishi mumkin.",
        ErrorKind.EmptyFile => "Fayl bo‘sh (0 bayt).",
        ErrorKind.FileTooLarge => "Fayl juda katta (2 GB dan ortiq) va uni qayta ishlab bo‘lmaydi.",
        ErrorKind.ImageTooLarge => "Rasm o‘lchami juda katta (150 megapikseldan ortiq).",
        ErrorKind.UnsupportedFormat => "Ushbu fayl formati qo‘llab-quvvatlanmaydi.",
        ErrorKind.CorruptedFile => "Fayl buzilgan yoki uni o‘qib bo‘lmadi.",
        ErrorKind.PasswordProtected => "Ushbu PDF fayl parol bilan himoyalangan.",
        ErrorKind.NoPages => "PDF faylda birorta ham sahifa yo‘q.",
        ErrorKind.FileLocked => "Fayl boshqa dastur tomonidan band qilingan. Uni yopib, qayta urinib ko‘ring.",
        ErrorKind.AccessDenied => "Faylga kirish uchun ruxsat mavjud emas.",
        ErrorKind.InsufficientMemory => "Faylni qayta ishlash uchun operativ xotira yetarli emas.",
        ErrorKind.DiskFull => "Natijani saqlash uchun diskda yetarli joy yo‘q.",
        ErrorKind.EmptyList => "Birlashtirish uchun kamida bitta fayl qo‘shing.",
        ErrorKind.Cancelled => "Jarayon bekor qilindi.",
        _ => "Faylni qayta ishlashda kutilmagan xatolik yuz berdi."
    };

    /// <summary>Natija (saqlanadigan) fayl uchun xabar.</summary>
    public static string ForOutput(ErrorKind kind) => kind switch
    {
        ErrorKind.FileLocked => "Natija fayli boshqa dasturda ochiq. Uni yopib, qayta urinib ko‘ring.",
        ErrorKind.AccessDenied => "Tanlangan joyga saqlash uchun ruxsat mavjud emas. Boshqa papkani tanlang.",
        ErrorKind.DiskFull => "Natijani saqlash uchun diskda yetarli joy yo‘q.",
        ErrorKind.InvalidOutputPath => "Saqlash yo‘li noto‘g‘ri. Boshqa fayl nomi yoki papkani tanlang.",
        ErrorKind.OutputIsInput => "Natija fayli birlashtirilayotgan fayllardan biri bilan bir xil bo‘lishi mumkin emas. Boshqa nom tanlang.",
        ErrorKind.FileNotFound => "Saqlash papkasi topilmadi. Boshqa joyni tanlang.",
        ErrorKind.InsufficientMemory => "Natijani tayyorlash uchun operativ xotira yetarli emas.",
        ErrorKind.Cancelled => "Jarayon bekor qilindi.",
        _ => "Natija faylini saqlab bo‘lmadi."
    };

    /// <summary>Istisnoni (exception) foydalanuvchi matniga aylantiradi.</summary>
    public static string Describe(PdfFusionException exception) =>
        exception.IsOutput ? ForOutput(exception.Kind) : ForInput(exception.Kind);

    /// <summary>Kutilmagan xatolik uchun umumiy matn.</summary>
    public static string Unexpected() =>
        "Kutilmagan xatolik yuz berdi. Texnik tafsilotlar log faylga yozildi. Iltimos, qayta urinib ko‘ring.";
}
