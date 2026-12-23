using System.Globalization;

namespace PdfFusion.App.Helpers;

/// <summary>Hajm, vaqt va sonlarni o'zbek (lotin) formatida ko'rsatish.</summary>
public static class DisplayFormatter
{
    private static readonly string[] SizeUnits = ["bayt", "KB", "MB", "GB", "TB"];

    /// <summary>uz-Latn-UZ madaniyati (o'nlik ajratuvchi — vergul); mavjud bo'lmasa invariant.</summary>
    public static CultureInfo Culture { get; } = CreateCulture();

    public static string FormatSize(long bytes)
    {
        if (bytes < 1024)
        {
            return string.Create(Culture, $"{Math.Max(0, bytes)} bayt");
        }

        double value = bytes;
        var unit = 0;
        while (value >= 1024 && unit < SizeUnits.Length - 1)
        {
            value /= 1024;
            unit++;
        }

        var format = value >= 100 ? "0" : value >= 10 ? "0.#" : "0.##";
        return value.ToString(format, Culture) + " " + SizeUnits[unit];
    }

    public static string FormatPages(int pages) => string.Create(Culture, $"{pages:N0} sahifa");

    public static string FormatFiles(int files) => string.Create(Culture, $"{files:N0} ta fayl");

    public static string FormatDuration(TimeSpan duration)
    {
        if (duration.TotalSeconds < 60)
        {
            var seconds = Math.Max(0.1, duration.TotalSeconds);
            return seconds.ToString(seconds < 10 ? "0.#" : "0", Culture) + " soniya";
        }

        var minutes = (int)duration.TotalMinutes;
        return string.Create(Culture, $"{minutes} daqiqa {duration.Seconds} soniya");
    }

    public static string FormatPercent(double percent) =>
        Math.Clamp(percent, 0, 100).ToString("0", Culture) + "%";

    private static CultureInfo CreateCulture()
    {
        try
        {
            return CultureInfo.GetCultureInfo("uz-Latn-UZ");
        }
        catch (CultureNotFoundException)
        {
            return CultureInfo.InvariantCulture;
        }
    }
}
