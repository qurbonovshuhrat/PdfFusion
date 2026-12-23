using System.IO;
using System.Text.Json;
using System.Text.Json.Serialization;
using PdfFusion.App.Models;
using PdfFusion.Core.Interfaces;

namespace PdfFusion.App.Services;

/// <summary>Sozlamalarni yuklash/saqlash.</summary>
public interface ISettingsService
{
    AppSettings Current { get; }

    AppSettings Load();

    void Save();
}

/// <summary>
/// Sozlamalarni JSON faylda saqlaydi. Yozish atomar: avval vaqtinchalik faylga, keyin almashtirish —
/// shunda dastur yozish paytida to'xtasa ham sozlamalar fayli buzilmaydi.
/// </summary>
public sealed class SettingsService : ISettingsService
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
        Converters = { new JsonStringEnumConverter() }
    };

    private readonly IAppLogger _logger;
    private readonly string _filePath;

    public SettingsService(IAppLogger logger)
        : this(logger, AppPaths.SettingsFile)
    {
    }

    public SettingsService(IAppLogger logger, string filePath)
    {
        _logger = logger;
        _filePath = filePath;
    }

    public AppSettings Current { get; private set; } = new();

    public AppSettings Load()
    {
        try
        {
            if (File.Exists(_filePath))
            {
                var json = File.ReadAllText(_filePath);
                Current = JsonSerializer.Deserialize<AppSettings>(json, JsonOptions) ?? new AppSettings();
                Sanitize(Current);
            }
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or JsonException or NotSupportedException)
        {
            _logger.Warning("Sozlamalarni o'qib bo'lmadi, standart qiymatlar ishlatiladi.", ex);
            Current = new AppSettings();
        }

        return Current;
    }

    public void Save()
    {
        var tempPath = _filePath + ".tmp";
        try
        {
            Directory.CreateDirectory(Path.GetDirectoryName(_filePath)!);
            File.WriteAllText(tempPath, JsonSerializer.Serialize(Current, JsonOptions));
            File.Move(tempPath, _filePath, overwrite: true);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or NotSupportedException)
        {
            _logger.Warning("Sozlamalarni saqlab bo'lmadi.", ex);
            try
            {
                File.Delete(tempPath);
            }
            catch (Exception cleanupEx) when (cleanupEx is IOException or UnauthorizedAccessException)
            {
                _logger.Warning("Sozlamalar vaqtinchalik faylini o'chirib bo'lmadi.", cleanupEx);
            }
        }
    }

    /// <summary>Qo'lda tahrirlangan noto'g'ri qiymatlarni xavfsiz chegaraga qaytaradi.</summary>
    private static void Sanitize(AppSettings settings)
    {
        if (!Enum.IsDefined(settings.PageFormat))
        {
            settings.PageFormat = Core.Models.PageFormat.A4;
        }

        if (!Enum.IsDefined(settings.Orientation))
        {
            settings.Orientation = Core.Models.PageOrientationMode.Auto;
        }

        if (!Enum.IsDefined(settings.FitMode))
        {
            settings.FitMode = Core.Models.ImageFitMode.FitToPage;
        }

        if (settings.Theme is { } theme && !Enum.IsDefined(theme))
        {
            settings.Theme = null;
        }

        if (double.IsNaN(settings.MarginMillimeters) || settings.MarginMillimeters < 0 || settings.MarginMillimeters > 50)
        {
            settings.MarginMillimeters = 0;
        }

        if (double.IsNaN(settings.WindowWidth) || settings.WindowWidth < 0)
        {
            settings.WindowWidth = 0;
        }

        if (double.IsNaN(settings.WindowHeight) || settings.WindowHeight < 0)
        {
            settings.WindowHeight = 0;
        }
    }
}
