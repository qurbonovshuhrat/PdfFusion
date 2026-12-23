using PdfFusion.Core.Models;

namespace PdfFusion.Core.Services;

/// <summary>
/// EXIF orientatsiyasi uchun affin matritsa quradi.
/// Matritsa xom (saqlangan) rasmning normallashtirilgan koordinatalarini (s, t ∈ [0..1], t=0 — yuqori qator)
/// berilgan to'rtburchakdagi to'g'ri ko'rinishga o'tkazadi. Y o'qi pastga yo'nalgan.
/// </summary>
public static class OrientationTransform
{
    public static AffineTransform Create(ExifOrientation orientation, LayoutRect rect)
    {
        var x = rect.X;
        var y = rect.Y;
        var w = rect.Width;
        var h = rect.Height;
        return orientation switch
        {
            // (s,t) → (1-s, t): gorizontal ko'zgu
            ExifOrientation.TopRight => new AffineTransform(-w, 0, 0, h, x + w, y),
            // (s,t) → (1-s, 1-t): 180° burish
            ExifOrientation.BottomRight => new AffineTransform(-w, 0, 0, -h, x + w, y + h),
            // (s,t) → (s, 1-t): vertikal ko'zgu
            ExifOrientation.BottomLeft => new AffineTransform(w, 0, 0, -h, x, y + h),
            // (s,t) → (t, s): transpozitsiya
            ExifOrientation.LeftTop => new AffineTransform(0, h, w, 0, x, y),
            // (s,t) → (1-t, s): soat strelkasi bo'yicha 90°
            ExifOrientation.RightTop => new AffineTransform(0, h, -w, 0, x + w, y),
            // (s,t) → (1-t, 1-s): teskari transpozitsiya
            ExifOrientation.RightBottom => new AffineTransform(0, -h, -w, 0, x + w, y + h),
            // (s,t) → (t, 1-s): soat strelkasiga qarshi 90°
            ExifOrientation.LeftBottom => new AffineTransform(0, -h, w, 0, x, y + h),
            _ => new AffineTransform(w, 0, 0, h, x, y)
        };
    }
}
