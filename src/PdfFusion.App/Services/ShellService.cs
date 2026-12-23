using System.ComponentModel;
using System.Diagnostics;
using System.IO;
using PdfFusion.Core.Interfaces;

namespace PdfFusion.App.Services;

/// <summary>Fayl va papkalarni Windows orqali ochish.</summary>
public interface IShellService
{
    /// <summary>Faylni standart dastur bilan ochadi. Muvaffaqiyatsiz bo'lsa false.</summary>
    bool OpenFile(string path);

    /// <summary>Explorer'da papkani ochib, faylni belgilaydi. Muvaffaqiyatsiz bo'lsa false.</summary>
    bool ShowInFolder(string path);
}

public sealed class ShellService(IAppLogger logger) : IShellService
{
    public bool OpenFile(string path)
    {
        if (!File.Exists(path))
        {
            return false;
        }

        try
        {
            using var process = Process.Start(new ProcessStartInfo(path) { UseShellExecute = true });
            return true;
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            logger.Warning($"Faylni ochib bo'lmadi: {path}", ex);
            return false;
        }
    }

    public bool ShowInFolder(string path)
    {
        try
        {
            if (File.Exists(path))
            {
                // Windows fayl nomlarida qo'shtirnoq (") bo'lishi mumkin emas, shuning uchun yo'lni
                // qo'shtirnoq ichiga olish xavfsiz: argument buyruq sifatida talqin qilinmaydi.
                var fullPath = Path.GetFullPath(path);
                var info = new ProcessStartInfo("explorer.exe", $"/select,\"{fullPath}\"") { UseShellExecute = false };
                using var process = Process.Start(info);
                return true;
            }

            var directory = Path.GetDirectoryName(path);
            if (!string.IsNullOrEmpty(directory) && Directory.Exists(directory))
            {
                using var process = Process.Start(new ProcessStartInfo(directory) { UseShellExecute = true });
                return true;
            }
        }
        catch (Exception ex) when (ex is Win32Exception or InvalidOperationException or IOException)
        {
            logger.Warning($"Papkani ochib bo'lmadi: {path}", ex);
        }

        return false;
    }
}
