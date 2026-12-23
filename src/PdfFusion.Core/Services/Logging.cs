using System.Text;
using PdfFusion.Core.Interfaces;

namespace PdfFusion.Core.Services;

/// <summary>
/// Oddiy, oqimlarga xavfsiz fayl logger. Har kuni alohida fayl, 14 kundan eski loglar o'chiriladi.
/// Logger hech qachon istisno tashlamaydi — log yozilmasa ham dastur ishlashda davom etadi.
/// </summary>
public sealed class FileLogger : IAppLogger
{
    private const int RetentionDays = 14;
    private readonly object _sync = new();

    public FileLogger(string directory)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(directory);
        LogDirectory = directory;
        try
        {
            Directory.CreateDirectory(directory);
            DeleteOldLogs();
        }
        catch
        {
            // Log papkasini yaratib bo'lmasa ham dastur ishlashi kerak.
        }
    }

    public string LogDirectory { get; }

    public string CurrentLogFile => Path.Combine(LogDirectory, $"pdffusion-{DateTime.Now:yyyyMMdd}.log");

    public void Info(string message) => Write("INFO", message, null);

    public void Warning(string message, Exception? exception = null) => Write("WARN", message, exception);

    public void Error(string message, Exception? exception = null) => Write("ERROR", message, exception);

    private void Write(string level, string message, Exception? exception)
    {
        try
        {
            var builder = new StringBuilder()
                .Append(DateTime.Now.ToString("yyyy-MM-dd HH:mm:ss.fff"))
                .Append(" [").Append(level).Append("] [T")
                .Append(Environment.CurrentManagedThreadId).Append("] ")
                .Append(message);
            if (exception is not null)
            {
                builder.AppendLine().Append(exception);
            }

            builder.AppendLine();
            lock (_sync)
            {
                File.AppendAllText(CurrentLogFile, builder.ToString(), Encoding.UTF8);
            }
        }
        catch
        {
            // Logger xatosi asosiy jarayonga ta'sir qilmasligi kerak.
        }
    }

    private void DeleteOldLogs()
    {
        var threshold = DateTime.Now.AddDays(-RetentionDays);
        foreach (var file in Directory.EnumerateFiles(LogDirectory, "pdffusion-*.log"))
        {
            try
            {
                if (File.GetLastWriteTime(file) < threshold)
                {
                    File.Delete(file);
                }
            }
            catch
            {
                // Eski logni o'chirib bo'lmasa — muhim emas.
            }
        }
    }
}

/// <summary>Hech narsa yozmaydigan logger (testlar va zaxira holat uchun).</summary>
public sealed class NullLogger : IAppLogger
{
    public static NullLogger Instance { get; } = new();

    public void Info(string message)
    {
    }

    public void Warning(string message, Exception? exception = null)
    {
    }

    public void Error(string message, Exception? exception = null)
    {
    }
}
