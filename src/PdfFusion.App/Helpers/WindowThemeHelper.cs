using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;
using System.Windows.Media;

namespace PdfFusion.App.Helpers;

/// <summary>
/// Windows sarlavha panelini mavzuga moslaydi (DWM atributlari):
/// Windows 10 (1809+) da qorong'i sarlavha, Windows 11 da yumaloq burchak va sarlavha ranglari.
/// Qo'llab-quvvatlanmaydigan tizimlarda xatolar e'tiborsiz qoldiriladi.
/// </summary>
public static class WindowThemeHelper
{
    private const int DwmwaUseImmersiveDarkModeBefore20H1 = 19;
    private const int DwmwaUseImmersiveDarkMode = 20;
    private const int DwmwaWindowCornerPreference = 33;
    private const int DwmwaBorderColor = 34;
    private const int DwmwaCaptionColor = 35;
    private const int DwmwaTextColor = 36;
    private const int DwmwcpRound = 2;

    /// <summary>Oynaga mavzu ranglarini qo'llaydi (oyna HWND yaratilgandan keyin chaqiriladi).</summary>
    public static void Apply(Window window, bool isDark, bool roundCorners = true)
    {
        var handle = new WindowInteropHelper(window).Handle;
        if (handle == IntPtr.Zero)
        {
            return;
        }

        try
        {
            var dark = isDark ? 1 : 0;
            if (NativeMethods.DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkMode, ref dark, sizeof(int)) != 0)
            {
                NativeMethods.DwmSetWindowAttribute(handle, DwmwaUseImmersiveDarkModeBefore20H1, ref dark, sizeof(int));
            }

            if (roundCorners)
            {
                var corner = DwmwcpRound;
                NativeMethods.DwmSetWindowAttribute(handle, DwmwaWindowCornerPreference, ref corner, sizeof(int));
            }

            SetColor(handle, DwmwaCaptionColor, window.TryFindResource("CaptionColor"));
            SetColor(handle, DwmwaTextColor, window.TryFindResource("CaptionTextColor"));
            SetColor(handle, DwmwaBorderColor, window.TryFindResource("WindowBorderColor"));
        }
        catch (DllNotFoundException)
        {
            // DWM mavjud emas — standart ko'rinish qoladi.
        }
        catch (EntryPointNotFoundException)
        {
            // Eski tizim — standart ko'rinish qoladi.
        }
    }

    private static void SetColor(IntPtr handle, int attribute, object? resource)
    {
        if (resource is not Color color)
        {
            return;
        }

        // COLORREF formati: 0x00BBGGRR
        var colorRef = color.R | (color.G << 8) | (color.B << 16);
        NativeMethods.DwmSetWindowAttribute(handle, attribute, ref colorRef, sizeof(int));
    }

    private static class NativeMethods
    {
        [DllImport("dwmapi.dll", PreserveSig = true)]
        internal static extern int DwmSetWindowAttribute(IntPtr hwnd, int attribute, ref int value, int size);
    }
}
