using System.IO;
using System.Windows;
using Microsoft.Win32;
using PdfFusion.App.Models;
using PdfFusion.App.Views;

namespace PdfFusion.App.Services;

/// <summary>Fayl tanlash va xabar oynalari (ViewModel'ni UI'dan ajratish uchun).</summary>
public interface IDialogService
{
    /// <summary>Bir nechta fayl tanlash oynasi. Bekor qilinsa null.</summary>
    IReadOnlyList<string>? PickFiles(string? initialDirectory);

    /// <summary>Natija faylini saqlash oynasi. Bekor qilinsa null.</summary>
    string? PickOutputFile(string? initialDirectory, string defaultFileName);

    void ShowMessage(string title, string message, DialogKind kind, string? details = null);

    bool Confirm(string title, string message, string confirmText, string cancelText, DialogKind kind = DialogKind.Question, string? details = null);

    DialogChoice Choose(string title, string message, string primaryText, string secondaryText, string cancelText, DialogKind kind, string? details = null);
}

public sealed class DialogService : IDialogService
{
    private const string OpenFilter =
        "PDF va rasmlar (*.pdf; *.jpg; *.jpeg; *.png; *.webp)|*.pdf;*.jpg;*.jpeg;*.png;*.webp|" +
        "PDF hujjatlar (*.pdf)|*.pdf|" +
        "Rasmlar (*.jpg; *.jpeg; *.png; *.webp)|*.jpg;*.jpeg;*.png;*.webp|" +
        "Barcha fayllar (*.*)|*.*";

    public IReadOnlyList<string>? PickFiles(string? initialDirectory)
    {
        var dialog = new OpenFileDialog
        {
            Title = "Fayl qo‘shish",
            Filter = OpenFilter,
            Multiselect = true,
            CheckFileExists = true,
            CheckPathExists = true,
            DereferenceLinks = true
        };

        if (IsExistingDirectory(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return ShowFileDialog(dialog) ? dialog.FileNames : null;
    }

    public string? PickOutputFile(string? initialDirectory, string defaultFileName)
    {
        var dialog = new SaveFileDialog
        {
            Title = "PDF faylni saqlash",
            Filter = "PDF hujjat (*.pdf)|*.pdf",
            DefaultExt = ".pdf",
            AddExtension = true,
            FileName = defaultFileName,
            CheckPathExists = true,

            // Ustiga yozishni o'zbekcha tasdiqlash oynasi bilan o'zimiz so'raymiz.
            OverwritePrompt = false
        };

        if (IsExistingDirectory(initialDirectory))
        {
            dialog.InitialDirectory = initialDirectory;
        }

        return ShowFileDialog(dialog) ? dialog.FileName : null;
    }

    public void ShowMessage(string title, string message, DialogKind kind, string? details = null) =>
        Show(new MessageDialog(title, message, kind, "Yopish", details: details));

    public bool Confirm(string title, string message, string confirmText, string cancelText, DialogKind kind = DialogKind.Question, string? details = null) =>
        Show(new MessageDialog(title, message, kind, confirmText, cancelText: cancelText, details: details)) == DialogChoice.Primary;

    public DialogChoice Choose(string title, string message, string primaryText, string secondaryText, string cancelText, DialogKind kind, string? details = null) =>
        Show(new MessageDialog(title, message, kind, primaryText, secondaryText, cancelText, details));

    private static bool ShowFileDialog(CommonDialog dialog)
    {
        var owner = GetOwner();
        return (owner is null ? dialog.ShowDialog() : dialog.ShowDialog(owner)) == true;
    }

    private static DialogChoice Show(MessageDialog dialog)
    {
        var owner = GetOwner();
        if (owner is not null)
        {
            dialog.Owner = owner;
        }
        else
        {
            dialog.WindowStartupLocation = WindowStartupLocation.CenterScreen;
        }

        dialog.ShowDialog();
        return dialog.Choice;
    }

    private static Window? GetOwner()
    {
        var application = Application.Current;
        if (application is null)
        {
            return null;
        }

        var active = application.Windows.OfType<Window>().FirstOrDefault(w => w.IsActive && w.IsVisible);
        if (active is not null)
        {
            return active;
        }

        var main = application.MainWindow;
        return main is { IsVisible: true } ? main : null;
    }

    private static bool IsExistingDirectory(string? path)
    {
        if (string.IsNullOrWhiteSpace(path))
        {
            return false;
        }

        try
        {
            return Directory.Exists(path);
        }
        catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or ArgumentException)
        {
            return false;
        }
    }
}
