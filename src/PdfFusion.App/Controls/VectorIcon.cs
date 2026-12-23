using System.Windows;
using System.Windows.Documents;
using System.Windows.Media;

namespace PdfFusion.App.Controls;

/// <summary>
/// 24×24 koordinata tizimida chizilgan vektor ikonka. Har qanday o'lcham va DPI da aniq ko'rinadi,
/// rangni ota elementning <see cref="TextElement.ForegroundProperty"/> qiymatidan meros qilib oladi.
/// </summary>
public sealed class VectorIcon : FrameworkElement
{
    private const double DesignSize = 24.0;

    public static readonly DependencyProperty DataProperty = DependencyProperty.Register(
        nameof(Data), typeof(Geometry), typeof(VectorIcon),
        new FrameworkPropertyMetadata(null, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty ForegroundProperty = TextElement.ForegroundProperty.AddOwner(
        typeof(VectorIcon),
        new FrameworkPropertyMetadata(Brushes.Black, FrameworkPropertyMetadataOptions.Inherits | FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty StrokeThicknessProperty = DependencyProperty.Register(
        nameof(StrokeThickness), typeof(double), typeof(VectorIcon),
        new FrameworkPropertyMetadata(2.0, FrameworkPropertyMetadataOptions.AffectsRender));

    public static readonly DependencyProperty IsFilledProperty = DependencyProperty.Register(
        nameof(IsFilled), typeof(bool), typeof(VectorIcon),
        new FrameworkPropertyMetadata(false, FrameworkPropertyMetadataOptions.AffectsRender));

    static VectorIcon()
    {
        // Ikonkalar sichqoncha hodisalarini ota tugmaga o'tkazib yuboradi.
        IsHitTestVisibleProperty.OverrideMetadata(typeof(VectorIcon), new UIPropertyMetadata(false));
        SnapsToDevicePixelsProperty.OverrideMetadata(typeof(VectorIcon), new FrameworkPropertyMetadata(true));
    }

    /// <summary>24×24 maydonda chizilgan geometriya.</summary>
    public Geometry? Data
    {
        get => (Geometry?)GetValue(DataProperty);
        set => SetValue(DataProperty, value);
    }

    /// <summary>Ikonka rangi (meros qilinadi).</summary>
    public Brush? Foreground
    {
        get => (Brush?)GetValue(ForegroundProperty);
        set => SetValue(ForegroundProperty, value);
    }

    /// <summary>Chiziq qalinligi (24 birlikli tizimda).</summary>
    public double StrokeThickness
    {
        get => (double)GetValue(StrokeThicknessProperty);
        set => SetValue(StrokeThicknessProperty, value);
    }

    /// <summary>True bo'lsa geometriya to'ldirib chiziladi (masalan, nuqtalar).</summary>
    public bool IsFilled
    {
        get => (bool)GetValue(IsFilledProperty);
        set => SetValue(IsFilledProperty, value);
    }

    protected override Size MeasureOverride(Size availableSize)
    {
        var width = double.IsNaN(Width) ? 20 : Width;
        var height = double.IsNaN(Height) ? 20 : Height;
        return new Size(
            double.IsInfinity(availableSize.Width) ? width : Math.Min(width, availableSize.Width),
            double.IsInfinity(availableSize.Height) ? height : Math.Min(height, availableSize.Height));
    }

    protected override void OnRender(DrawingContext drawingContext)
    {
        var geometry = Data;
        var brush = Foreground;
        if (geometry is null || brush is null || ActualWidth <= 0 || ActualHeight <= 0)
        {
            return;
        }

        var scale = Math.Min(ActualWidth, ActualHeight) / DesignSize;
        var offsetX = (ActualWidth - DesignSize * scale) / 2;
        var offsetY = (ActualHeight - DesignSize * scale) / 2;

        drawingContext.PushTransform(new MatrixTransform(scale, 0, 0, scale, offsetX, offsetY));
        if (IsFilled)
        {
            drawingContext.DrawGeometry(brush, null, geometry);
        }
        else
        {
            var pen = new Pen(brush, StrokeThickness)
            {
                StartLineCap = PenLineCap.Round,
                EndLineCap = PenLineCap.Round,
                LineJoin = PenLineJoin.Round
            };
            pen.Freeze();
            drawingContext.DrawGeometry(null, pen, geometry);
        }

        drawingContext.Pop();
    }
}
