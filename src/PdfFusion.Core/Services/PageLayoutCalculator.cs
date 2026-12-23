using PdfFusion.Core.Models;

namespace PdfFusion.Core.Services;

/// <summary>
/// Rasm uchun sahifa o'lchami va rasm joylashadigan to'rtburchakni hisoblaydi.
/// Rasm hech qachon cho'zilmaydi (bir xil masshtab), kesilmaydi va doim markazda bo'ladi.
/// </summary>
public static class PageLayoutCalculator
{
    public const double DefaultDpi = 96.0;

    /// <param name="imageWidthPx">Orientatsiya hisobga olingan rasm eni.</param>
    /// <param name="imageHeightPx">Orientatsiya hisobga olingan rasm bo'yi.</param>
    /// <param name="horizontalDpi">Rasm DPI qiymati (faqat <see cref="ImageFitMode.ShrinkOnly"/> uchun).</param>
    /// <param name="options">Sozlamalar.</param>
    public static PageLayout Calculate(int imageWidthPx, int imageHeightPx, double horizontalDpi, MergeOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageWidthPx);
        ArgumentOutOfRangeException.ThrowIfNegativeOrZero(imageHeightPx);

        var (portraitWidth, portraitHeight) = PageSizes.GetPoints(options.PageFormat);
        var landscape = options.Orientation switch
        {
            PageOrientationMode.Landscape => true,
            PageOrientationMode.Portrait => false,
            _ => imageWidthPx > imageHeightPx
        };

        var pageWidth = landscape ? portraitHeight : portraitWidth;
        var pageHeight = landscape ? portraitWidth : portraitHeight;

        // Chekka sahifaning eng kichik tomonining 1/4 qismidan oshmasin.
        var margin = Math.Clamp(PageSizes.MillimetersToPoints(Math.Max(0, options.MarginMillimeters)), 0, Math.Min(pageWidth, pageHeight) / 4);
        var availableWidth = pageWidth - 2 * margin;
        var availableHeight = pageHeight - 2 * margin;

        // Punkt / piksel masshtabi — ikkala o'q uchun bir xil, shuning uchun proporsiya saqlanadi.
        var fitScale = Math.Min(availableWidth / imageWidthPx, availableHeight / imageHeightPx);
        var scale = fitScale;
        if (options.FitMode == ImageFitMode.ShrinkOnly)
        {
            var dpi = horizontalDpi is > 1 and < 20000 ? horizontalDpi : DefaultDpi;
            var naturalScale = PageSizes.PointsPerInch / dpi;
            scale = Math.Min(naturalScale, fitScale);
        }

        var width = imageWidthPx * scale;
        var height = imageHeightPx * scale;
        var x = (pageWidth - width) / 2;
        var y = (pageHeight - height) / 2;
        return new PageLayout(pageWidth, pageHeight, new LayoutRect(x, y, width, height));
    }
}
