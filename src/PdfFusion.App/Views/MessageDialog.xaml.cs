using System.Windows;
using System.Windows.Input;
using PdfFusion.App.Models;

namespace PdfFusion.App.Views;

/// <summary>
/// Zamonaviy ko'rinishdagi xabar/tasdiqlash oynasi (mavzuga mos, o'zbekcha tugmalar).
/// Esc — bekor qilish, Enter — asosiy tugma.
/// </summary>
public partial class MessageDialog : Window
{
    private DialogChoice _choice = DialogChoice.Cancel;

    public MessageDialog(
        string title,
        string message,
        DialogKind kind,
        string primaryText,
        string? secondaryText = null,
        string? cancelText = null,
        string? details = null)
    {
        InitializeComponent();

        TitleText.Text = title;
        MessageText.Text = message;
        PrimaryButton.Content = primaryText;

        if (!string.IsNullOrWhiteSpace(secondaryText))
        {
            SecondaryButton.Content = secondaryText;
            SecondaryButton.Visibility = Visibility.Visible;
        }

        if (!string.IsNullOrWhiteSpace(cancelText))
        {
            CancelButton.Content = cancelText;
            CancelButton.Visibility = Visibility.Visible;
        }

        if (!string.IsNullOrWhiteSpace(details))
        {
            DetailsText.Text = details;
            DetailsPanel.Visibility = Visibility.Visible;
        }

        var (iconKey, brushKey, softBrushKey) = kind switch
        {
            DialogKind.Success => ("Icon.CheckCircle", "SuccessBrush", "SuccessSoftBrush"),
            DialogKind.Warning => ("Icon.Warning", "WarningBrush", "WarningSoftBrush"),
            DialogKind.Error => ("Icon.AlertCircle", "DangerBrush", "DangerSoftBrush"),
            DialogKind.Question => ("Icon.Help", "AccentBrush", "AccentSoftBrush"),
            _ => ("Icon.Info", "AccentBrush", "AccentSoftBrush")
        };

        KindIcon.SetResourceReference(Controls.VectorIcon.DataProperty, iconKey);
        KindIcon.SetResourceReference(Controls.VectorIcon.ForegroundProperty, brushKey);
        IconCircle.SetResourceReference(System.Windows.Controls.Border.BackgroundProperty, softBrushKey);

        Loaded += (_, _) => PrimaryButton.Focus();
    }

    /// <summary>Foydalanuvchi tanlovi.</summary>
    public DialogChoice Choice => _choice;

    protected override void OnKeyDown(KeyEventArgs e)
    {
        if (e.Key == Key.Escape)
        {
            _choice = DialogChoice.Cancel;
            e.Handled = true;
            Close();
            return;
        }

        base.OnKeyDown(e);
    }

    private void OnPrimaryClick(object sender, RoutedEventArgs e) => CloseWith(DialogChoice.Primary);

    private void OnSecondaryClick(object sender, RoutedEventArgs e) => CloseWith(DialogChoice.Secondary);

    private void OnCancelClick(object sender, RoutedEventArgs e) => CloseWith(DialogChoice.Cancel);

    private void CloseWith(DialogChoice choice)
    {
        _choice = choice;
        Close();
    }

    private void OnCardMouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        // Sarlavhasiz oynani sichqoncha bilan surish.
        if (e.ButtonState == MouseButtonState.Pressed)
        {
            DragMove();
        }
    }
}
