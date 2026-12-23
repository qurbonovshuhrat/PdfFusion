using PdfFusion.Core.Models;
using PdfFusion.Core.Services;

namespace PdfFusion.Tests;

public sealed class FileInspectorTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();
    private readonly FileInspector _inspector = new();

    public void Dispose() => _workspace.Dispose();

    [Fact]
    public void ValidPdf_ReportsPageCount()
    {
        var pdf = _workspace.CreatePdf("doc.pdf", 7);
        var result = _inspector.Inspect(pdf);
        Assert.True(result.IsValid);
        Assert.Equal(SourceFileFormat.Pdf, result.Format);
        Assert.Equal(7, result.PageCount);
        Assert.True(result.SizeBytes > 0);
    }

    [Fact]
    public void PasswordProtectedPdf_IsDetected()
    {
        var pdf = _workspace.CreateEncryptedPdf("secret.pdf");
        var result = _inspector.Inspect(pdf);
        Assert.Equal(ErrorKind.PasswordProtected, result.Error);
    }

    [Fact]
    public void CorruptedPdf_IsDetected()
    {
        var pdf = _workspace.WriteText("broken.pdf", "%PDF-1.5\n1 0 obj << /Type /Catalog >> broken");
        var result = _inspector.Inspect(pdf);
        Assert.Equal(ErrorKind.CorruptedFile, result.Error);
    }

    [Fact]
    public void TruncatedPdf_IsDetected()
    {
        var full = File.ReadAllBytes(_workspace.CreatePdf("full.pdf", 3));
        var truncated = _workspace.WriteBytes("truncated.pdf", full.Take(full.Length / 2).ToArray());
        var result = _inspector.Inspect(truncated);
        Assert.Equal(ErrorKind.CorruptedFile, result.Error);
    }

    [Fact]
    public void CorruptedImage_IsDetected()
    {
        var jpgBytes = File.ReadAllBytes(_workspace.CreateJpeg("ok.jpg", 400, 400));
        var truncated = _workspace.WriteBytes("broken.jpg", jpgBytes.Take(jpgBytes.Length / 3).ToArray());
        var result = _inspector.Inspect(truncated);
        Assert.Equal(ErrorKind.CorruptedFile, result.Error);
    }

    [Fact]
    public void PngSignatureWithGarbage_IsCorrupted()
    {
        byte[] bytes = [0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A, 1, 2, 3, 4, 5, 6, 7, 8, 9, 10];
        var path = _workspace.WriteBytes("garbage.png", bytes);
        var result = _inspector.Inspect(path);
        Assert.Equal(ErrorKind.CorruptedFile, result.Error);
    }

    [Fact]
    public void EmptyFile_IsDetected()
    {
        var path = _workspace.WriteBytes("empty.pdf", []);
        var result = _inspector.Inspect(path);
        Assert.Equal(ErrorKind.EmptyFile, result.Error);
    }

    [Fact]
    public void MissingFile_IsDetected()
    {
        var result = _inspector.Inspect(_workspace.PathOf("nope.png"));
        Assert.Equal(ErrorKind.FileNotFound, result.Error);
    }

    [Fact]
    public void UnsupportedContent_WithPdfExtension_IsRejected()
    {
        var path = _workspace.WriteText("document.pdf", "Bu oddiy matn fayli, PDF emas.");
        var result = _inspector.Inspect(path);
        Assert.Equal(ErrorKind.UnsupportedFormat, result.Error);
    }

    [Fact]
    public void RenamedExtension_DetectsRealFormat()
    {
        var png = _workspace.CreatePng("real.png", 50, 40);
        var renamed = _workspace.PathOf("fake.jpg");
        File.Move(png, renamed);

        var result = _inspector.Inspect(renamed);

        Assert.True(result.IsValid);
        Assert.Equal(SourceFileFormat.Png, result.Format);
        Assert.Equal(SourceFileFormat.Jpeg, result.ExtensionFormat);
        Assert.True(result.HasExtensionMismatch);
    }

    [Fact]
    public async Task RenamedExtension_IsMergedUsingRealFormat()
    {
        var png = _workspace.CreatePng("real.png", 50, 40);
        var renamed = _workspace.PathOf("looks-like.jpg");
        File.Move(png, renamed);
        var service = new PdfMergeService(new TempFileManager());

        var result = await service.MergeAsync([new MergeInput(renamed)], _workspace.PathOf("out.pdf"));

        Assert.Equal(1, result.PageCount);
    }

    [Fact]
    public void Webp_IsRecognized_WithOrientedSize()
    {
        var webp = _workspace.CreateWebp("pic.webp", 320, 200);
        var result = _inspector.Inspect(webp);
        Assert.True(result.IsValid);
        Assert.Equal(SourceFileFormat.Webp, result.Format);
        Assert.Equal(320, result.PixelWidth);
        Assert.Equal(200, result.PixelHeight);
    }

    [Fact]
    public void ExifOrientation_SwapsReportedDimensions()
    {
        var jpg = _workspace.CreateJpeg("rot.jpg", 300, 100, exifOrientation: 8);
        var result = _inspector.Inspect(jpg);
        Assert.True(result.IsValid);
        Assert.Equal(100, result.PixelWidth);
        Assert.Equal(300, result.PixelHeight);
    }

    [Fact]
    public async Task InspectAsync_RunsInBackground_AndReturnsResult()
    {
        var pdf = _workspace.CreatePdf("async.pdf", 2);
        var result = await _inspector.InspectAsync(pdf);
        Assert.Equal(2, result.PageCount);
    }
}
