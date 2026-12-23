namespace PdfFusion.Core.Models;

/// <summary>To'rtburchak (PDF punktlarida, koordinata boshi chap-yuqori burchakda).</summary>
public readonly record struct LayoutRect(double X, double Y, double Width, double Height)
{
    public double Right => X + Width;

    public double Bottom => Y + Height;
}

/// <summary>Rasm sahifasining hisoblangan maketi.</summary>
public readonly record struct PageLayout(double PageWidth, double PageHeight, LayoutRect ImageRect)
{
    public bool IsLandscape => PageWidth > PageHeight;
}

/// <summary>
/// 2D affin almashtirish (WPF/PDFsharp XMatrix konvensiyasi):
/// x' = M11·s + M21·t + OffsetX, y' = M12·s + M22·t + OffsetY.
/// </summary>
public readonly record struct AffineTransform(double M11, double M12, double M21, double M22, double OffsetX, double OffsetY)
{
    public (double X, double Y) Apply(double s, double t) =>
        (M11 * s + M21 * t + OffsetX, M12 * s + M22 * t + OffsetY);
}

/// <summary>EXIF Orientation tegi qiymatlari (1..8).</summary>
public enum ExifOrientation
{
    TopLeft = 1,
    TopRight = 2,
    BottomRight = 3,
    BottomLeft = 4,
    LeftTop = 5,
    RightTop = 6,
    RightBottom = 7,
    LeftBottom = 8
}

public static class ExifOrientationExtensions
{
    /// <summary>5..8 qiymatlarda rasm 90° buriladi, ya'ni eni va bo'yi almashadi.</summary>
    public static bool SwapsDimensions(this ExifOrientation orientation) => orientation >= ExifOrientation.LeftTop;

    /// <summary>Raqamli EXIF qiymatini xavfsiz enumga aylantiradi (noto'g'ri qiymat → TopLeft).</summary>
    public static ExifOrientation FromValue(int value) =>
        value is >= 1 and <= 8 ? (ExifOrientation)value : ExifOrientation.TopLeft;
}

/// <summary>Sahifa formatlari o'lchamlari.</summary>
public static class PageSizes
{
    public const double PointsPerInch = 72.0;
    public const double MillimetersPerInch = 25.4;

    /// <summary>Vertikal (portrait) holatdagi o'lcham, mm.</summary>
    public static (double Width, double Height) GetMillimeters(PageFormat format) => format switch
    {
        PageFormat.A3 => (297.0, 420.0),
        PageFormat.A5 => (148.0, 210.0),
        PageFormat.Letter => (215.9, 279.4),
        _ => (210.0, 297.0)
    };

    /// <summary>Vertikal (portrait) holatdagi o'lcham, PDF punktlarida.</summary>
    public static (double Width, double Height) GetPoints(PageFormat format)
    {
        var (width, height) = GetMillimeters(format);
        return (MillimetersToPoints(width), MillimetersToPoints(height));
    }

    public static double MillimetersToPoints(double millimeters) => millimeters * PointsPerInch / MillimetersPerInch;
}
