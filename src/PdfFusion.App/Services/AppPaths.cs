using System.IO;

namespace PdfFusion.App.Services;

/// <summary>Dastur ma'lumotlari saqlanadigan lokal papkalar (%LOCALAPPDATA%\PdfFusion).</summary>
public static class AppPaths
{
    public static string DataDirectory { get; } = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData, Environment.SpecialFolderOption.Create),
        "PdfFusion");

    /// <summary>Texnik xatolar logi (foydalanuvchiga ko'rsatilmaydi).</summary>
    public static string LogDirectory { get; } = Path.Combine(DataDirectory, "Logs");

    /// <summary>Foydalanuvchi sozlamalari fayli.</summary>
    public static string SettingsFile { get; } = Path.Combine(DataDirectory, "settings.json");

    /// <summary>Vaqtinchalik fayllar jurnali (dastur kutilmaganda yopilsa, keyingi ishga tushishda tozalash uchun).</summary>
    public static string TempJournalDirectory { get; } = Path.Combine(DataDirectory, "TempJournal");
}
