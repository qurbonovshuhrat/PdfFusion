using PdfFusion.Core.Models;
using PdfFusion.Core.Services;
using SkiaSharp;

namespace PdfFusion.Tests;

public sealed class PageLayoutCalculatorTests
{
    private const double Tolerance = 0.01;

    [Fact]
    public void LandscapeImage_AutoOrientation_GivesLandscapeA4_AndFitsCentered()
    {
        var layout = PageLayoutCalculator.Calculate(2000, 1000, 96, new MergeOptions());

        Assert.True(layout.IsLandscape);
        Assert.Equal(841.89, layout.PageWidth, 0.01);
        Assert.Equal(595.28, layout.PageHeight, 0.01);
        // Eni bo'yicha to'liq sig'adi, proporsiya 2:1 saqlanadi.
        Assert.Equal(layout.PageWidth, layout.ImageRect.Width, Tolerance);
        Assert.Equal(layout.ImageRect.Width / 2, layout.ImageRect.Height, Tolerance);
        Assert.Equal((layout.PageHeight - layout.ImageRect.Height) / 2, layout.ImageRect.Y, Tolerance);
        Assert.Equal(0, layout.ImageRect.X, Tolerance);
    }

    [Fact]
    public void Margins_AreRespected()
    {
        var options = new MergeOptions { MarginMillimeters = 10, Orientation = PageOrientationMode.Portrait };
        var layout = PageLayoutCalculator.Calculate(1000, 1000, 96, options);
        var margin = PageSizes.MillimetersToPoints(10);

        Assert.Equal(margin, layout.ImageRect.X, Tolerance);
        Assert.Equal(layout.PageWidth - 2 * margin, layout.ImageRect.Width, Tolerance);
        Assert.Equal(layout.ImageRect.Width, layout.ImageRect.Height, Tolerance); // kvadrat saqlanadi
        Assert.True(layout.ImageRect.Y >= margin);
    }

    [Fact]
    public void ShrinkOnly_KeepsNaturalSize_ForSmallImage()
    {
        // 300 DPI da 300 px = 1 dyuym = 72 pt.
        var options = new MergeOptions { FitMode = ImageFitMode.ShrinkOnly };
        var layout = PageLayoutCalculator.Calculate(300, 150, 300, options);

        Assert.Equal(72, layout.ImageRect.Width, Tolerance);
        Assert.Equal(36, layout.ImageRect.Height, Tolerance);
        Assert.Equal((layout.PageWidth - 72) / 2, layout.ImageRect.X, Tolerance);
    }

    [Fact]
    public void ShrinkOnly_ShrinksHugeImage_ToFitPage()
    {
        var options = new MergeOptions { FitMode = ImageFitMode.ShrinkOnly, Orientation = PageOrientationMode.Portrait };
        var layout = PageLayoutCalculator.Calculate(10000, 20000, 72, options);

        Assert.True(layout.ImageRect.Width <= layout.PageWidth + Tolerance);
        Assert.True(layout.ImageRect.Height <= layout.PageHeight + Tolerance);
        Assert.Equal(0.5, layout.ImageRect.Width / layout.ImageRect.Height, Tolerance);
    }

    [Theory]
    [InlineData(PageFormat.A4, 210, 297)]
    [InlineData(PageFormat.A3, 297, 420)]
    [InlineData(PageFormat.A5, 148, 210)]
    [InlineData(PageFormat.Letter, 215.9, 279.4)]
    public void PageFormats_HaveCorrectSizes(PageFormat format, double widthMm, double heightMm)
    {
        var layout = PageLayoutCalculator.Calculate(100, 200, 96, new MergeOptions { PageFormat = format });
        Assert.Equal(PageSizes.MillimetersToPoints(widthMm), layout.PageWidth, Tolerance);
        Assert.Equal(PageSizes.MillimetersToPoints(heightMm), layout.PageHeight, Tolerance);
    }
}

public sealed class OrientationTransformTests
{
    private static readonly LayoutRect Rect = new(10, 20, 100, 50);

    // Xom rasmning chap-yuqori (0,0) va o'ng-yuqori (1,0) burchaklari qayerga tushishi.
    [Theory]
    [InlineData(ExifOrientation.TopLeft, 10, 20, 110, 20)]
    [InlineData(ExifOrientation.TopRight, 110, 20, 10, 20)]
    [InlineData(ExifOrientation.BottomRight, 110, 70, 10, 70)]
    [InlineData(ExifOrientation.BottomLeft, 10, 70, 110, 70)]
    [InlineData(ExifOrientation.LeftTop, 10, 20, 10, 70)]
    [InlineData(ExifOrientation.RightTop, 110, 20, 110, 70)]
    [InlineData(ExifOrientation.RightBottom, 110, 70, 110, 20)]
    [InlineData(ExifOrientation.LeftBottom, 10, 70, 10, 20)]
    public void Corners_AreMappedCorrectly(ExifOrientation orientation, double x0, double y0, double x1, double y1)
    {
        var t = OrientationTransform.Create(orientation, Rect);
        Assert.Equal((x0, y0), t.Apply(0, 0));
        Assert.Equal((x1, y1), t.Apply(1, 0));
    }

    [Theory]
    [InlineData(ExifOrientation.TopLeft, false)]
    [InlineData(ExifOrientation.BottomRight, false)]
    [InlineData(ExifOrientation.RightTop, true)]
    [InlineData(ExifOrientation.LeftBottom, true)]
    public void SwapsDimensions_IsCorrect(ExifOrientation orientation, bool expected) =>
        Assert.Equal(expected, orientation.SwapsDimensions());

    [Fact]
    public void Compose_RotatesPixels_ForOrientation6()
    {
        // Xom 4x2 rasm: chap yarmi qizil, o'ng yarmi ko'k. EXIF 6 (90° CW) → 2x4: yuqori qizil, past ko'k.
        using var source = TestWorkspace.CreateSplitBitmap(4, 2, SKColors.Red, SKColors.Blue);
        using var composed = ImageRenderer.Compose(source, ExifOrientation.RightTop, 2, 4);

        Assert.Equal(2, composed.Width);
        Assert.Equal(4, composed.Height);
        Assert.Equal(SKColors.Red, composed.GetPixel(0, 0));
        Assert.Equal(SKColors.Red, composed.GetPixel(1, 1));
        Assert.Equal(SKColors.Blue, composed.GetPixel(0, 3));
        Assert.Equal(SKColors.Blue, composed.GetPixel(1, 2));
    }

    [Fact]
    public void Compose_FlattensTransparency_OnWhite()
    {
        using var source = new SKBitmap(new SKImageInfo(2, 2, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        source.Erase(SKColors.Transparent);
        using var composed = ImageRenderer.Compose(source, ExifOrientation.TopLeft, 2, 2);
        Assert.Equal(SKColors.White, composed.GetPixel(1, 1));
    }
}

public sealed class FileFormatDetectorTests
{
    [Fact]
    public void DetectsAllSupportedSignatures()
    {
        Assert.Equal(SourceFileFormat.Jpeg, FileFormatDetector.Detect([0xFF, 0xD8, 0xFF, 0xE0]));
        Assert.Equal(SourceFileFormat.Png, FileFormatDetector.Detect([0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A]));
        Assert.Equal(SourceFileFormat.Webp, FileFormatDetector.Detect("RIFF\0\0\0\0WEBPVP8 "u8));
        Assert.Equal(SourceFileFormat.Pdf, FileFormatDetector.Detect("%PDF-1.7\n"u8));
        Assert.Equal(SourceFileFormat.Pdf, FileFormatDetector.Detect("garbage before header %PDF-1.4"u8));
        Assert.Equal(SourceFileFormat.Unknown, FileFormatDetector.Detect("PK\u0003\u0004 zip file"u8));
        Assert.Equal(SourceFileFormat.Unknown, FileFormatDetector.Detect([]));
    }

    [Theory]
    [InlineData("a.PDF", SourceFileFormat.Pdf)]
    [InlineData("b.jpeg", SourceFileFormat.Jpeg)]
    [InlineData("c.JPG", SourceFileFormat.Jpeg)]
    [InlineData("d.png", SourceFileFormat.Png)]
    [InlineData("e.webp", SourceFileFormat.Webp)]
    [InlineData("f.docx", SourceFileFormat.Unknown)]
    [InlineData("noextension", SourceFileFormat.Unknown)]
    public void FromExtension_Works(string name, SourceFileFormat expected) =>
        Assert.Equal(expected, FileFormatDetector.FromExtension(name));
}

public sealed class ExceptionClassifierTests
{
    [Theory]
    [InlineData(unchecked((int)0x80070070), ErrorKind.DiskFull)]
    [InlineData(unchecked((int)0x80070027), ErrorKind.DiskFull)]
    [InlineData(unchecked((int)0x80070020), ErrorKind.FileLocked)]
    [InlineData(unchecked((int)0x80070005), ErrorKind.AccessDenied)]
    [InlineData(unchecked((int)0x80070002), ErrorKind.FileNotFound)]
    [InlineData(unchecked((int)0x80004005), ErrorKind.Unknown)]
    public void HResults_AreClassified(int hresult, ErrorKind expected) =>
        Assert.Equal(expected, ExceptionClassifier.FromHResult(hresult));

    [Fact]
    public void CommonExceptions_AreClassified()
    {
        Assert.Equal(ErrorKind.AccessDenied, ExceptionClassifier.Classify(new UnauthorizedAccessException()));
        Assert.Equal(ErrorKind.FileNotFound, ExceptionClassifier.Classify(new FileNotFoundException()));
        Assert.Equal(ErrorKind.InvalidOutputPath, ExceptionClassifier.Classify(new DirectoryNotFoundException(), isOutput: true));
        Assert.Equal(ErrorKind.InsufficientMemory, ExceptionClassifier.Classify(new OutOfMemoryException()));
        Assert.Equal(ErrorKind.Cancelled, ExceptionClassifier.Classify(new OperationCanceledException()));
    }
}

public sealed class ImageDpiReaderTests
{
    [Fact]
    public void ReadsPngPhysChunk()
    {
        // 300 DPI ≈ 11811 piksel/metr
        using var workspace = new TestWorkspace();
        var bytes = File.ReadAllBytes(workspace.CreatePng("dpi.png", 10, 10));
        var withPhys = InsertPngChunk(bytes, "pHYs", [0, 0, 0x2E, 0x23, 0, 0, 0x2E, 0x23, 1]);
        var dpi = ImageDpiReader.ReadPng(withPhys);
        Assert.NotNull(dpi);
        Assert.Equal(300, dpi.Value, 0.5);
    }

    [Fact]
    public void ReadsJfifDensity()
    {
        byte[] jpeg =
        [
            0xFF, 0xD8, 0xFF, 0xE0, 0x00, 0x10, (byte)'J', (byte)'F', (byte)'I', (byte)'F', 0x00,
            0x01, 0x02, 0x01, 0x01, 0x2C, 0x01, 0x2C, 0x00, 0x00, 0xFF, 0xDA
        ];
        Assert.Equal(300, ImageDpiReader.ReadJpeg(jpeg));
    }

    private static byte[] InsertPngChunk(byte[] png, string type, byte[] data)
    {
        // IHDR (8 + 25 bayt) dan keyin qo'yamiz; CRC tekshirilmaydi (o'quvchi CRC ga qaramaydi).
        var chunk = new List<byte>();
        chunk.AddRange(BitConverter.GetBytes(data.Length).Reverse());
        chunk.AddRange(System.Text.Encoding.ASCII.GetBytes(type));
        chunk.AddRange(data);
        chunk.AddRange(new byte[4]);
        const int insertAt = 8 + 25;
        return png.Take(insertAt).Concat(chunk).Concat(png.Skip(insertAt)).ToArray();
    }
}
