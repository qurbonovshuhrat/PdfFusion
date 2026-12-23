using System.Windows;
using Microsoft.Win32;
using PdfFusion.App.Helpers;
using PdfFusion.App.Models;

namespace PdfFusion.App.Services;

/// <summary>Yorug'/qorong'i mavzuni boshqarish.</summary>
public interface IThemeService
{
    AppTheme CurrentTheme { get; }

    event EventHandler? ThemeChanged;

    void Apply(AppTheme theme);

    /// <summary>Windows tizimida tanlangan ilova mavzusi.</summary>
    AppTheme GetSystemTheme();

    /// <summary>Oynaning sarlavha panelini joriy mavzuga moslaydi.</summary>
    void ApplyToWindow(Window window);
}

/// <summary>
/// Mavzu ranglari alohida ResourceDictionary'larda (Colors.Light/Colors.Dark). Almashtirishda lug'at
/// o'zgartiriladi; barcha elementlar DynamicResource orqali darhol yangilanadi.
/// </summary>
public sealed class ThemeService : IThemeService
{
    private const string ColorsMarker = "/Themes/Colors.";

    public AppTheme CurrentTheme { get; private set; } = AppTheme.Light;

    public event EventHandler? ThemeChanged;

    public void Apply(AppTheme theme)
    {
        var application = Application.Current;
        if (application is null)
        {
            return;
        }

        var dictionaries = application.Resources.MergedDictionaries;
        var replacement = new ResourceDictionary
        {
            Source = new Uri($"pack://application:,,,/PdfFusion;component/Themes/Colors.{theme}.xaml", UriKind.Absolute)
        };

        var index = -1;
        for (var i = 0; i < dictionaries.Count; i++)
        {
            if (dictionaries[i].Source?.OriginalString.Contains(ColorsMarker, StringComparison.OrdinalIgnoreCase) == true)
            {
                index = i;
                break;
            }
        }

        if (index >= 0)
        {
            dictionaries[index] = replacement;
        }
        else
        {
            dictionaries.Insert(0, replacement);
        }

        CurrentTheme = theme;
        foreach (Window window in application.Windows)
        {
            ApplyToWindow(window);
        }

        ThemeChanged?.Invoke(this, EventArgs.Empty);
    }

    public void ApplyToWindow(Window window) => WindowThemeHelper.Apply(window, CurrentTheme == AppTheme.Dark);

    public AppTheme GetSystemTheme()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(@"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("AppsUseLightTheme") is int value && value == 0 ? AppTheme.Dark : AppTheme.Light;
        }
        catch (Exception ex) when (ex is System.Security.SecurityException or UnauthorizedAccessException or System.IO.IOException)
        {
            return AppTheme.Light;
        }
    }
}
