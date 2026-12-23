using System.Windows;
using System.Windows.Media;

namespace PdfFusion.App.Helpers;

/// <summary>Vizual daraxt bo'ylab qidirish yordamchilari.</summary>
public static class VisualTreeExtensions
{
    /// <summary>Elementning o'zi yoki eng yaqin <typeparamref name="T"/> turidagi ajdodi.</summary>
    public static T? FindAncestorOrSelf<T>(this DependencyObject? element) where T : DependencyObject
    {
        while (element is not null)
        {
            if (element is T match)
            {
                return match;
            }

            element = element is Visual or System.Windows.Media.Media3D.Visual3D
                ? VisualTreeHelper.GetParent(element)
                : LogicalTreeHelper.GetParent(element);
        }

        return null;
    }

    /// <summary>Birinchi <typeparamref name="T"/> turidagi avlod (chuqurlik bo'yicha).</summary>
    public static T? FindDescendant<T>(this DependencyObject? element) where T : DependencyObject
    {
        if (element is null)
        {
            return null;
        }

        var count = VisualTreeHelper.GetChildrenCount(element);
        for (var i = 0; i < count; i++)
        {
            var child = VisualTreeHelper.GetChild(element, i);
            if (child is T match)
            {
                return match;
            }

            var nested = FindDescendant<T>(child);
            if (nested is not null)
            {
                return nested;
            }
        }

        return null;
    }
}
