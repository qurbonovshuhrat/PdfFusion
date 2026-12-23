using PdfFusion.Core.Models;
using SkiaSharp;

namespace PdfFusion.Core.Services;

/// <summary>
/// SkiaSharp asosidagi rasm qayta ishlash: dekodlash (JPEG/PNG/WEBP), EXIF orientatsiya,
/// shaffoflikni oq fon bilan almashtirish, o'lchamini o'zgartirish va kodlash.
/// </summary>
internal static class ImageRenderer
{
    /// <summary>Rasm sarlavhasi (xom, ya'ni orientatsiyasiz o'lchamlar).</summary>
    internal readonly record struct ImageHeader(int Width, int Height, ExifOrientation Orientation, bool HasAlpha)
    {
        public int OrientedWidth => Orientation.SwapsDimensions() ? Height : Width;

        public int OrientedHeight => Orientation.SwapsDimensions() ? Width : Height;
    }

    /// <summary>
    /// Tekshiruv uchun: rasmni kichraytirilgan holda to'liq dekodlab ko'radi (buzilganligini aniqlash).
    /// </summary>
    /// <returns>Orientatsiya hisobga olingan o'lchamlar.</returns>
    public static (int Width, int Height) Validate(string path, long maxPixels, CancellationToken cancellationToken)
    {
        using var stream = SharedFile.OpenRead(path);
        using var codec = CreateCodec(stream, path);
        var header = ReadHeader(codec, path, maxPixels);
        cancellationToken.ThrowIfCancellationRequested();

        var scale = Math.Min(1f, 1024f / Math.Max(header.Width, header.Height));
        var size = scale < 1f ? codec.GetScaledDimensions(scale) : new SKSizeI(header.Width, header.Height);
        if (size.Width <= 0 || size.Height <= 0)
        {
            size = new SKSizeI(header.Width, header.Height);
        }

        using var bitmap = DecodeRaw(codec, size, path);
        return (header.OrientedWidth, header.OrientedHeight);
    }

    /// <summary>Fayl oqimidan dekoder yaratadi. Oqim dekoder bilan birga yopiladi.</summary>
    public static SKCodec CreateCodec(Stream stream, string path)
    {
        var codec = SKCodec.Create(stream, out var result);
        if (codec is null)
        {
            throw new PdfFusionException(ErrorKind.CorruptedFile, path, $"Image decoder could not be created: {result}.");
        }

        return codec;
    }

    public static ImageHeader ReadHeader(SKCodec codec, string path, long maxPixels)
    {
        var info = codec.Info;
        if (info.Width <= 0 || info.Height <= 0)
        {
            throw new PdfFusionException(ErrorKind.CorruptedFile, path, $"Invalid image size {info.Width}x{info.Height}.");
        }

        if ((long)info.Width * info.Height > maxPixels)
        {
            throw new PdfFusionException(ErrorKind.ImageTooLarge, path, $"Image has {(long)info.Width * info.Height} pixels, limit is {maxPixels}.");
        }

        var orientation = ExifOrientationExtensions.FromValue((int)codec.EncodedOrigin);
        return new ImageHeader(info.Width, info.Height, orientation, info.AlphaType != SKAlphaType.Opaque);
    }

    /// <summary>
    /// Rasmni PDF uchun tayyorlaydi: kerakli o'lchamda dekodlaydi, orientatsiyani to'g'rilaydi,
    /// oq fonga qo'yadi va sifat rejimiga ko'ra PNG (yo'qotishsiz) yoki JPEG ga kodlaydi.
    /// </summary>
    public static byte[] Render(
        SKCodec codec,
        ImageHeader header,
        int targetWidth,
        int targetHeight,
        ImageQuality quality,
        string path,
        CancellationToken cancellationToken)
    {
        var swap = header.Orientation.SwapsDimensions();
        var rawTargetWidth = swap ? targetHeight : targetWidth;
        var rawTargetHeight = swap ? targetWidth : targetHeight;

        // JPEG/WEBP dekoderlari kichraytirib dekodlashni qo'llaydi — tezroq va kam xotira.
        var decodeSize = new SKSizeI(header.Width, header.Height);
        var scale = (float)rawTargetWidth / header.Width;
        if (scale < 1f)
        {
            var scaled = codec.GetScaledDimensions(scale);
            if (scaled.Width >= rawTargetWidth && scaled.Height >= rawTargetHeight)
            {
                decodeSize = scaled;
            }
        }

        using var decoded = DecodeRaw(codec, decodeSize, path);
        cancellationToken.ThrowIfCancellationRequested();
        using var composed = Compose(decoded, header.Orientation, targetWidth, targetHeight);
        cancellationToken.ThrowIfCancellationRequested();
        return Encode(composed, quality, path);
    }

    /// <summary>
    /// Sifat rejimiga ko'ra yakuniy piksel o'lchamini hisoblaydi.
    /// Asl sifatda o'lcham o'zgarmaydi; siqish rejimlarida sahifadagi o'lcham va maksimal DPI bo'yicha cheklanadi.
    /// </summary>
    public static (int Width, int Height) ComputeTargetSize(int orientedWidth, int orientedHeight, LayoutRect rect, ImageQuality quality)
    {
        if (ImageQualityProfile.For(quality) is not { } profile)
        {
            return (orientedWidth, orientedHeight);
        }

        var maxWidth = rect.Width / PageSizes.PointsPerInch * profile.MaxDpi;
        var maxHeight = rect.Height / PageSizes.PointsPerInch * profile.MaxDpi;
        var scale = Math.Min(1.0, Math.Min(maxWidth / orientedWidth, maxHeight / orientedHeight));
        return (Math.Max(1, (int)Math.Round(orientedWidth * scale)), Math.Max(1, (int)Math.Round(orientedHeight * scale)));
    }

    /// <summary>
    /// Manba bitmapni orientatsiya bo'yicha burib, berilgan o'lchamdagi oq fonli (shaffofliksiz) bitmapga chizadi.
    /// </summary>
    internal static SKBitmap Compose(SKBitmap source, ExifOrientation orientation, int width, int height)
    {
        var info = new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque, SKColorSpace.CreateSrgb());
        var target = AllocateBitmap(info, null);
        try
        {
            using var canvas = new SKCanvas(target);
            canvas.Clear(SKColors.White);

            // Normallashtirilgan matritsani manba piksel koordinatalariga moslaymiz.
            var t = OrientationTransform.Create(orientation, new LayoutRect(0, 0, width, height));
            var matrix = new SKMatrix(
                (float)(t.M11 / source.Width), (float)(t.M21 / source.Height), (float)t.OffsetX,
                (float)(t.M12 / source.Width), (float)(t.M22 / source.Height), (float)t.OffsetY,
                0f, 0f, 1f);
            canvas.SetMatrix(matrix);

            using var image = SKImage.FromBitmap(source);
            using var paint = new SKPaint();
            canvas.DrawImage(image, 0, 0, ChooseSampling(source, orientation, width), paint);
            return target;
        }
        catch
        {
            target.Dispose();
            throw;
        }
    }

    private static SKSamplingOptions ChooseSampling(SKBitmap source, ExifOrientation orientation, int targetWidth)
    {
        var sourceWidth = orientation.SwapsDimensions() ? source.Height : source.Width;
        var scale = (double)targetWidth / sourceWidth;
        if (Math.Abs(scale - 1.0) < 1e-9)
        {
            // 1:1 — piksellar aynan ko'chiriladi (burish ham yo'qotishsiz).
            return new SKSamplingOptions(SKFilterMode.Nearest, SKMipmapMode.None);
        }

        return scale >= 0.5
            ? new SKSamplingOptions(SKCubicResampler.Mitchell)
            : new SKSamplingOptions(SKFilterMode.Linear, SKMipmapMode.Linear);
    }

    private static SKBitmap DecodeRaw(SKCodec codec, SKSizeI size, string path)
    {
        var info = new SKImageInfo(size.Width, size.Height, SKColorType.Bgra8888, SKAlphaType.Premul, SKColorSpace.CreateSrgb());
        var bitmap = AllocateBitmap(info, path);
        var result = codec.GetPixels(info, bitmap.GetPixels());
        if (result != SKCodecResult.Success)
        {
            bitmap.Dispose();
            throw new PdfFusionException(ErrorKind.CorruptedFile, path, $"Image decoding failed: {result}.");
        }

        return bitmap;
    }

    private static SKBitmap AllocateBitmap(SKImageInfo info, string? path)
    {
        SKBitmap? bitmap = null;
        try
        {
            bitmap = new SKBitmap(info);
            if (bitmap.GetPixels() == IntPtr.Zero)
            {
                throw new InsufficientMemoryException("Bitmap pixels could not be allocated.");
            }

            return bitmap;
        }
        catch (Exception ex) when (ex is not PdfFusionException)
        {
            bitmap?.Dispose();
            throw new PdfFusionException(ErrorKind.InsufficientMemory, path, $"Cannot allocate {info.Width}x{info.Height} bitmap: {ex.Message}", ex);
        }
    }

    private static byte[] Encode(SKBitmap bitmap, ImageQuality quality, string path)
    {
        using var pixmap = bitmap.PeekPixels();
        var profile = ImageQualityProfile.For(quality);
        using var data = profile is { } p
            ? pixmap.Encode(new SKJpegEncoderOptions(
                p.JpegQuality,
                p.UseChromaSubsampling ? SKJpegEncoderDownsample.Downsample420 : SKJpegEncoderDownsample.Downsample444,
                SKJpegEncoderAlphaOption.Ignore))
            // Asl sifat: yo'qotishsiz PNG. PDFsharp uni o'zi qayta Flate bilan siqadi, shuning uchun bu yerda tez rejim.
            : pixmap.Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.NoFilters, 1));
        if (data is null)
        {
            throw new PdfFusionException(ErrorKind.Unknown, path, "Image encoding failed.");
        }

        return data.ToArray();
    }
}
