using System.ComponentModel;
using System.Runtime.CompilerServices;

namespace PdfFusion.App.Helpers;

/// <summary>INotifyPropertyChanged uchun oddiy bazaviy sinf (MVVM).</summary>
public abstract class ObservableObject : INotifyPropertyChanged
{
    public event PropertyChangedEventHandler? PropertyChanged;

    protected void OnPropertyChanged([CallerMemberName] string? propertyName = null) =>
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));

    /// <summary>Qiymat o'zgargan bo'lsa yangilaydi va xabar beradi.</summary>
    /// <returns>Qiymat o'zgargan bo'lsa true.</returns>
    protected bool SetProperty<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value))
        {
            return false;
        }

        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }
}
