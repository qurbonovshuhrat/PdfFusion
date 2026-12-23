using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace PdfFusion.App.Helpers;

/// <summary>
/// Ro'yxatda element qayerga qo'yilishini ko'rsatuvchi gorizontal chiziq (drag &amp; drop paytida).
/// </summary>
public sealed class InsertionAdorner : Adorner
{
    private readonly Pen _pen;
    private readonly Brush _brush;
    private double _lineY = double.NaN;

    public InsertionAdorner(UIElement adornedElement, Brush brush)
        : base(adornedElement)
    {
        IsHitTestVisible = false;
        _brush = brush;
        _pen = new Pen(brush, 2.5) { StartLineCap = PenLineCap.Round, EndLineCap = PenLineCap.Round };
        _pen.Freeze();
    }

    /// <summary>Chiziqning adorned element koordinatalaridagi Y holati (NaN — ko'rsatilmaydi).</summary>
    public double LineY
    {
        get => _lineY;
        set
        {
            if (!_lineY.Equals(value))
            {
                _lineY = value;
                InvalidateVisual();
            }
        }
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        if (double.IsNaN(_lineY))
        {
            return;
        }

        var element = (FrameworkElement)AdornedElement;
        var y = Math.Clamp(_lineY, 2, Math.Max(2, element.ActualHeight - 2));
        const double inset = 10;
        var right = Math.Max(inset, element.ActualWidth - inset - 12);
        drawingContext.DrawLine(_pen, new Point(inset + 4, y), new Point(right - 4, y));
        drawingContext.DrawEllipse(_brush, null, new Point(inset + 2, y), 4, 4);
        drawingContext.DrawEllipse(_brush, null, new Point(right - 2, y), 4, 4);
    }
}
