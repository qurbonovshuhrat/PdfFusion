using PdfFusion.Core.Interfaces;
using PdfFusion.Core.Models;
using PdfSharp.Drawing;
using PdfSharp.Pdf;

namespace PdfFusion.Core.Services;

/// <summary>
/// Bitta rasmni PDF hujjatga alohida sahifa sifatida qo'shadi (PDFsharp'ga bog'liq qism).
/// </summary>
internal sealed class ImagePageWriter
{
    private readonly IAppLogger _logger;

    public ImagePageWriter(IAppLogger logger) => _logger = logger;

    public PdfPage AddImagePage(PdfDocument document, string path, SourceFileFormat format, MergeOptions options, CancellationToken cancellationToken)
    {
        using var stream = SharedFile.OpenRead(path);
        using var codec = ImageRenderer.CreateCodec(stream, path);
        var header = ImageRenderer.ReadHeader(codec, path, FileInspector.MaxImagePixels);
        var orientedWidth = header.OrientedWidth;
        var orientedHeight = header.OrientedHeight;

        var dpi = options.FitMode == ImageFitMode.ShrinkOnly
            ? ImageDpiReader.TryReadHorizontalDpi(path, format) ?? PageLayoutCalculator.DefaultDpi
            : PageLayoutCalculator.DefaultDpi;
        var layout = PageLayoutCalculator.Calculate(orientedWidth, orientedHeight, dpi, options);
        cancellationToken.ThrowIfCancellationRequested();

        XImage? image = null;
        MemoryStream? imageStream = null;
        var drawOrientation = ExifOrientation.TopLeft;
        try
        {
            if (options.ImageQuality == ImageQuality.Original && format == SourceFileFormat.Jpeg)
            {
                // Asl sifat: JPEG baytlari o'zgarishsiz PDFga joylanadi (qayta siqish yo'q).
                // EXIF orientatsiyasi PDF matritsasi orqali qo'llaniladi.
                (image, imageStream) = TryCreatePassthroughJpeg(path);
                if (image is not null)
                {
                    drawOrientation = header.Orientation;
                }
            }

            if (image is null)
            {
                var (targetWidth, targetHeight) = ImageRenderer.ComputeTargetSize(orientedWidth, orientedHeight, layout.ImageRect, options.ImageQuality);
                var encoded = ImageRenderer.Render(codec, header, targetWidth, targetHeight, options.ImageQuality, path, cancellationToken);
                imageStream = new MemoryStream(encoded, writable: false);
                image = XImage.FromStream(imageStream);
            }

            cancellationToken.ThrowIfCancellationRequested();

            var page = document.AddPage();
            page.Width = XUnit.FromPoint(layout.PageWidth);
            page.Height = XUnit.FromPoint(layout.PageHeight);
            using (var graphics = XGraphics.FromPdfPage(page))
            {
                var t = OrientationTransform.Create(drawOrientation, layout.ImageRect);
                var state = graphics.Save();
                graphics.MultiplyTransform(new XMatrix(t.M11, t.M12, t.M21, t.M22, t.OffsetX, t.OffsetY));
                // Rasm birlik kvadratga chiziladi, joylashuv va burish to'liq matritsada.
                graphics.DrawImage(image, 0, 0, 1, 1);
                graphics.Restore(state);
            }

            return page;
        }
        finally
        {
            image?.Dispose();
            imageStream?.Dispose();
        }
    }

    private (XImage? Image, MemoryStream? Stream) TryCreatePassthroughJpeg(string path)
    {
        var bytes = SharedFile.ReadAllBytes(path);
        var stream = new MemoryStream(bytes, writable: false);
        try
        {
            return (XImage.FromStream(stream), stream);
        }
        catch (Exception ex) when (ex is not OutOfMemoryException)
        {
            // Masalan, PDFsharp qo'llamaydigan JPEG varianti — yo'qotishsiz qayta kodlashga o'tamiz.
            _logger.Warning($"JPEG passthrough is not possible for '{path}', falling back to lossless re-encoding.", ex);
            stream.Dispose();
            return (null, null);
        }
    }
}
