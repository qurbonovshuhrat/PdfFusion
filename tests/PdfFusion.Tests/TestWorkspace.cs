using PdfSharp.Drawing;
using PdfSharp.Pdf;
using PdfSharp.Pdf.IO;
using SkiaSharp;

namespace PdfFusion.Tests;

/// <summary>
/// Har bir test uchun alohida vaqtinchalik papka va test fayllarini (PDF, JPEG, PNG, WEBP) yaratuvchi yordamchi.
/// </summary>
internal sealed class TestWorkspace : IDisposable
{
    public TestWorkspace()
    {
        Root = Path.Combine(Path.GetTempPath(), "PdfFusionTests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(Root);
    }

    public string Root { get; }

    public string PathOf(string name) => Path.Combine(Root, name);

    /// <summary>Berilgan o'lchamdagi sahifalardan iborat PDF yaratadi.</summary>
    public string CreatePdf(string name, params (double Width, double Height)[] pageSizes)
    {
        var path = PathOf(name);
        using var document = new PdfDocument();
        foreach (var (width, height) in pageSizes)
        {
            var page = document.AddPage();
            page.Width = XUnit.FromPoint(width);
            page.Height = XUnit.FromPoint(height);
            using var graphics = XGraphics.FromPdfPage(page);
            graphics.DrawRectangle(XPens.Black, XBrushes.LightGray, 20, 20, width - 40, height - 40);
        }

        document.Save(path);
        return path;
    }

    public string CreatePdf(string name, int pageCount) =>
        CreatePdf(name, Enumerable.Repeat((595.0, 842.0), pageCount).ToArray());

    public string CreateEncryptedPdf(string name)
    {
        var path = PathOf(name);
        using var document = new PdfDocument();
        document.AddPage();
        document.SecuritySettings.UserPassword = "secret";
        document.SecuritySettings.OwnerPassword = "owner";
        document.Save(path);
        return path;
    }

    /// <summary>Chap yarmi <paramref name="left"/>, o'ng yarmi <paramref name="right"/> rangli rasm.</summary>
    public static SKBitmap CreateSplitBitmap(int width, int height, SKColor left, SKColor right, byte alpha = 255)
    {
        var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Unpremul));
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                var c = x < width / 2 ? left : right;
                bitmap.SetPixel(x, y, c.WithAlpha(alpha));
            }
        }

        return bitmap;
    }

    public string CreateJpeg(string name, int width, int height, int exifOrientation = 0, int quality = 90)
    {
        using var bitmap = CreateSplitBitmap(width, height, SKColors.Red, SKColors.Blue);
        using var data = bitmap.PeekPixels().Encode(new SKJpegEncoderOptions(quality))!;
        var bytes = data.ToArray();
        if (exifOrientation > 0)
        {
            bytes = InsertExifOrientation(bytes, (ushort)exifOrientation);
        }

        return WriteBytes(name, bytes);
    }

    public string CreatePng(string name, int width, int height, bool transparent = false)
    {
        using var bitmap = CreateSplitBitmap(width, height, SKColors.Green, SKColors.Yellow, transparent ? (byte)80 : (byte)255);
        using var data = bitmap.PeekPixels().Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.AllFilters, 6))!;
        return WriteBytes(name, data.ToArray());
    }

    /// <summary>Siqish testlari uchun shovqinli (yomon siqiladigan) PNG.</summary>
    public string CreateNoisyPng(string name, int width, int height)
    {
        var random = new Random(42);
        using var bitmap = new SKBitmap(new SKImageInfo(width, height, SKColorType.Rgba8888, SKAlphaType.Opaque));
        for (var y = 0; y < height; y++)
        {
            for (var x = 0; x < width; x++)
            {
                bitmap.SetPixel(x, y, new SKColor((byte)random.Next(256), (byte)random.Next(256), (byte)random.Next(256)));
            }
        }

        using var data = bitmap.PeekPixels().Encode(new SKPngEncoderOptions(SKPngEncoderFilterFlags.AllFilters, 6))!;
        return WriteBytes(name, data.ToArray());
    }

    public string CreateWebp(string name, int width, int height)
    {
        using var bitmap = CreateSplitBitmap(width, height, SKColors.Orange, SKColors.Purple);
        using var data = bitmap.PeekPixels().Encode(new SKWebpEncoderOptions(SKWebpEncoderCompression.Lossy, 85))!;
        return WriteBytes(name, data.ToArray());
    }

    public string WriteBytes(string name, byte[] bytes)
    {
        var path = PathOf(name);
        File.WriteAllBytes(path, bytes);
        return path;
    }

    public string WriteText(string name, string text)
    {
        var path = PathOf(name);
        File.WriteAllText(path, text);
        return path;
    }

    /// <summary>JPEG ga EXIF Orientation tegini (APP1) qo'shadi.</summary>
    public static byte[] InsertExifOrientation(byte[] jpeg, ushort orientation)
    {
        byte[] tiff =
        [
            0x49, 0x49, 0x2A, 0x00, 0x08, 0x00, 0x00, 0x00, // "II*\0", IFD0 ofseti = 8
            0x01, 0x00,                                     // 1 ta yozuv
            0x12, 0x01, 0x03, 0x00, 0x01, 0x00, 0x00, 0x00, // Orientation, SHORT, count=1
            (byte)orientation, 0x00, 0x00, 0x00,
            0x00, 0x00, 0x00, 0x00                          // keyingi IFD yo'q
        ];
        var payload = "Exif\0\0"u8.ToArray().Concat(tiff).ToArray();
        var length = payload.Length + 2;
        var segment = new byte[] { 0xFF, 0xE1, (byte)(length >> 8), (byte)(length & 0xFF) }.Concat(payload);
        return jpeg.Take(2).Concat(segment).Concat(jpeg.Skip(2)).ToArray();
    }

    public static PdfDocument OpenPdf(string path) => PdfReader.Open(path, PdfDocumentOpenMode.Import);

    public string[] TempFilesInRoot() =>
        Directory.GetFiles(Root, "~PdfFusion_*.tmp");

    public void Dispose()
    {
        try
        {
            Directory.Delete(Root, recursive: true);
        }
        catch
        {
            // Test papkasini o'chirib bo'lmasa — muhim emas.
        }
    }
}

/// <summary>Progress xabarlarini sinxron qabul qiluvchi (testlar uchun).</summary>
internal sealed class SyncProgress<T>(Action<T> handler) : IProgress<T>
{
    public void Report(T value) => handler(value);
}
