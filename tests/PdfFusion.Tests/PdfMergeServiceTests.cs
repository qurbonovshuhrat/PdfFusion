using System.Text;
using PdfFusion.Core.Models;
using PdfFusion.Core.Services;

namespace PdfFusion.Tests;

public sealed class PdfMergeServiceTests : IDisposable
{
    private const double A4Width = 595.2756;
    private const double A4Height = 841.8898;
    private const double Tolerance = 0.5;

    private readonly TestWorkspace _workspace = new();
    private readonly TempFileManager _tempFiles = new();
    private readonly PdfMergeService _service;

    public PdfMergeServiceTests() => _service = new PdfMergeService(_tempFiles);

    public void Dispose() => _workspace.Dispose();

    private static MergeInput[] Inputs(params string[] paths) => paths.Select(p => new MergeInput(p)).ToArray();

    [Fact]
    public async Task SinglePdf_IsProcessed_WithOriginalPageSizes()
    {
        var pdf = _workspace.CreatePdf("one.pdf", (300, 400), (842, 595));
        var output = _workspace.PathOf("out.pdf");

        var result = await _service.MergeAsync(Inputs(pdf), output);

        Assert.Equal(2, result.PageCount);
        Assert.True(File.Exists(output));
        using var document = TestWorkspace.OpenPdf(output);
        Assert.Equal(2, document.PageCount);
        Assert.Equal(300, document.Pages[0].Width.Point, Tolerance);
        Assert.Equal(400, document.Pages[0].Height.Point, Tolerance);
        Assert.Equal(842, document.Pages[1].Width.Point, Tolerance); // Gorizontal sahifa saqlanadi
        Assert.Equal(595, document.Pages[1].Height.Point, Tolerance);
    }

    [Fact]
    public async Task MultiplePdfs_AreMerged_InGivenOrder_WithCorrectPageCount()
    {
        var a = _workspace.CreatePdf("a.pdf", (300, 300), (300, 300));
        var b = _workspace.CreatePdf("b.pdf", (500, 500));
        var c = _workspace.CreatePdf("c.pdf", (700, 700), (700, 700), (700, 700));
        var output = _workspace.PathOf("merged.pdf");

        var result = await _service.MergeAsync(Inputs(c, a, b), output);

        Assert.Equal(6, result.PageCount);
        Assert.Equal(3, result.FileCount);
        using var document = TestWorkspace.OpenPdf(output);
        var widths = Enumerable.Range(0, document.PageCount).Select(i => Math.Round(document.Pages[i].Width.Point)).ToArray();
        Assert.Equal(new double[] { 700, 700, 700, 300, 300, 500 }, widths);
    }

    [Fact]
    public async Task JpegAndPng_AreConverted_ToA4Pages()
    {
        var jpg = _workspace.CreateJpeg("photo.jpg", 400, 600);
        var png = _workspace.CreatePng("image.png", 300, 500);
        var output = _workspace.PathOf("images.pdf");

        var result = await _service.MergeAsync(Inputs(jpg, png), output);

        Assert.Equal(2, result.PageCount);
        using var document = TestWorkspace.OpenPdf(output);
        for (var i = 0; i < 2; i++)
        {
            Assert.Equal(A4Width, document.Pages[i].Width.Point, Tolerance);
            Assert.Equal(A4Height, document.Pages[i].Height.Point, Tolerance);
        }
    }

    [Fact]
    public async Task Webp_IsConverted_ToPdfPage()
    {
        var webp = _workspace.CreateWebp("picture.webp", 640, 480);
        var output = _workspace.PathOf("webp.pdf");

        var result = await _service.MergeAsync(Inputs(webp), output);

        Assert.Equal(1, result.PageCount);
        using var document = TestWorkspace.OpenPdf(output);
        // 640x480 — gorizontal rasm, avtomatik orientatsiyada A4 gorizontal sahifa.
        Assert.Equal(A4Height, document.Pages[0].Width.Point, Tolerance);
        Assert.Equal(A4Width, document.Pages[0].Height.Point, Tolerance);
    }

    [Fact]
    public async Task MixedPdfAndImages_PreserveUserOrder()
    {
        var pdf1 = _workspace.CreatePdf("first.pdf", (200, 200));
        var jpg = _workspace.CreateJpeg("second.jpg", 100, 200);
        var pdf2 = _workspace.CreatePdf("third.pdf", (400, 400), (400, 400));
        var webp = _workspace.CreateWebp("fourth.webp", 100, 100);
        var output = _workspace.PathOf("mixed.pdf");

        var result = await _service.MergeAsync(Inputs(pdf1, jpg, pdf2, webp), output);

        Assert.Equal(5, result.PageCount);
        using var document = TestWorkspace.OpenPdf(output);
        var widths = Enumerable.Range(0, document.PageCount).Select(i => Math.Round(document.Pages[i].Width.Point)).ToArray();
        Assert.Equal(new double[] { 200, Math.Round(A4Width), 400, 400, Math.Round(A4Width) }, widths);
    }

    [Fact]
    public async Task ForcedLandscapeOrientation_IsApplied()
    {
        var jpg = _workspace.CreateJpeg("portrait.jpg", 300, 600);
        var output = _workspace.PathOf("landscape.pdf");

        await _service.MergeAsync(Inputs(jpg), output, new MergeOptions { Orientation = PageOrientationMode.Landscape });

        using var document = TestWorkspace.OpenPdf(output);
        Assert.Equal(A4Height, document.Pages[0].Width.Point, Tolerance);
        Assert.Equal(A4Width, document.Pages[0].Height.Point, Tolerance);
    }

    [Theory]
    [InlineData(ImageQuality.Original)]
    [InlineData(ImageQuality.Medium)]
    public async Task ExifRotatedJpeg_UsesDisplayedOrientation(ImageQuality quality)
    {
        // Xom rasm 600x300 (gorizontal), EXIF=6 (90° burish) → ko'rinishi 300x600 (vertikal).
        var jpg = _workspace.CreateJpeg("rotated.jpg", 600, 300, exifOrientation: 6);
        var output = _workspace.PathOf("rotated.pdf");

        await _service.MergeAsync(Inputs(jpg), output, new MergeOptions { ImageQuality = quality });

        using var document = TestWorkspace.OpenPdf(output);
        Assert.Equal(A4Width, document.Pages[0].Width.Point, Tolerance);
        Assert.Equal(A4Height, document.Pages[0].Height.Point, Tolerance);
    }

    [Fact]
    public async Task OriginalQuality_EmbedsJpegBytesUnchanged()
    {
        var jpg = _workspace.CreateJpeg("exact.jpg", 320, 240, quality: 77);
        var output = _workspace.PathOf("exact.pdf");

        await _service.MergeAsync(Inputs(jpg), output, new MergeOptions { ImageQuality = ImageQuality.Original });

        var jpegBytes = File.ReadAllBytes(jpg);
        var pdfBytes = File.ReadAllBytes(output);
        Assert.True(pdfBytes.AsSpan().IndexOf(jpegBytes) >= 0, "Asl JPEG baytlari PDF ichida o'zgarishsiz bo'lishi kerak.");
    }

    [Fact]
    public async Task StrongCompression_ProducesSmallerFile_ThanOriginal()
    {
        var png = _workspace.CreateNoisyPng("noisy.png", 1600, 1200);
        var original = _workspace.PathOf("original.pdf");
        var compressed = _workspace.PathOf("compressed.pdf");

        var originalResult = await _service.MergeAsync(Inputs(png), original, new MergeOptions { ImageQuality = ImageQuality.Original });
        var compressedResult = await _service.MergeAsync(Inputs(png), compressed, new MergeOptions { ImageQuality = ImageQuality.Strong });

        Assert.True(compressedResult.OutputSizeBytes < originalResult.OutputSizeBytes / 2,
            $"Kuchli siqish natijasi kichikroq bo'lishi kerak: {compressedResult.OutputSizeBytes} >= {originalResult.OutputSizeBytes}/2");
    }

    [Fact]
    public async Task TransparentPng_IsFlattenedOnWhite_WithoutSoftMask()
    {
        var png = _workspace.CreatePng("alpha.png", 200, 200, transparent: true);
        var output = _workspace.PathOf("alpha.pdf");

        await _service.MergeAsync(Inputs(png), output);

        var text = Encoding.Latin1.GetString(File.ReadAllBytes(output));
        Assert.DoesNotContain("/SMask", text, StringComparison.Ordinal);
    }

    [Fact]
    public async Task Bookmarks_AreCreated_PerSourceFile()
    {
        var a = _workspace.CreatePdf("Hisobot.pdf", 2);
        var b = _workspace.CreateJpeg("Rasm.jpg", 100, 100);
        var output = _workspace.PathOf("bookmarks.pdf");

        await _service.MergeAsync(Inputs(a, b), output, new MergeOptions { AddBookmarks = true });

        using var document = TestWorkspace.OpenPdf(output);
        var titles = document.Outlines.Select(o => o.Title).ToArray();
        Assert.Equal(new[] { "Hisobot", "Rasm" }, titles);
    }

    [Fact]
    public async Task EmptyList_Throws_EmptyList()
    {
        var ex = await Assert.ThrowsAsync<PdfFusionException>(() => _service.MergeAsync([], _workspace.PathOf("x.pdf")));
        Assert.Equal(ErrorKind.EmptyList, ex.Kind);
    }

    [Fact]
    public async Task PasswordProtectedPdf_Throws_PasswordProtected()
    {
        var encrypted = _workspace.CreateEncryptedPdf("locked.pdf");
        var ex = await Assert.ThrowsAsync<PdfFusionException>(() => _service.MergeAsync(Inputs(encrypted), _workspace.PathOf("x.pdf")));
        Assert.Equal(ErrorKind.PasswordProtected, ex.Kind);
        Assert.Equal(encrypted, ex.FilePath);
    }

    [Fact]
    public async Task CorruptedPdf_Throws_CorruptedFile()
    {
        var corrupted = _workspace.WriteText("broken.pdf", "%PDF-1.7\nthis is not a real pdf\n");
        var ex = await Assert.ThrowsAsync<PdfFusionException>(() => _service.MergeAsync(Inputs(corrupted), _workspace.PathOf("x.pdf")));
        Assert.Equal(ErrorKind.CorruptedFile, ex.Kind);
    }

    [Fact]
    public async Task MissingInput_Throws_FileNotFound()
    {
        var missing = _workspace.PathOf("deleted.pdf");
        var ex = await Assert.ThrowsAsync<PdfFusionException>(() => _service.MergeAsync(Inputs(missing), _workspace.PathOf("x.pdf")));
        Assert.Equal(ErrorKind.FileNotFound, ex.Kind);
    }

    [Fact]
    public async Task LockedInput_Throws_FileLocked()
    {
        var pdf = _workspace.CreatePdf("busy.pdf", 1);
        using var lockHandle = new FileStream(pdf, FileMode.Open, FileAccess.ReadWrite, FileShare.None);

        var ex = await Assert.ThrowsAsync<PdfFusionException>(() => _service.MergeAsync(Inputs(pdf), _workspace.PathOf("x.pdf")));
        Assert.Equal(ErrorKind.FileLocked, ex.Kind);
    }

    [Fact]
    public async Task OutputSameAsInput_Throws_OutputIsInput()
    {
        var pdf = _workspace.CreatePdf("same.pdf", 1);
        var ex = await Assert.ThrowsAsync<PdfFusionException>(() => _service.MergeAsync(Inputs(pdf), pdf));
        Assert.Equal(ErrorKind.OutputIsInput, ex.Kind);
    }

    [Fact]
    public async Task NonExistingOutputDirectory_Throws_InvalidOutputPath()
    {
        var pdf = _workspace.CreatePdf("in.pdf", 1);
        var output = Path.Combine(_workspace.Root, "no-such-folder", "out.pdf");
        var ex = await Assert.ThrowsAsync<PdfFusionException>(() => _service.MergeAsync(Inputs(pdf), output));
        Assert.Equal(ErrorKind.InvalidOutputPath, ex.Kind);
        Assert.True(ex.IsOutput);
    }

    [Fact]
    public async Task Cancellation_StopsProcess_AndLeavesNoTempOrOutputFile()
    {
        var files = Enumerable.Range(1, 4).Select(i => _workspace.CreatePdf($"doc{i}.pdf", 3)).ToArray();
        var output = _workspace.PathOf("cancelled.pdf");
        using var cts = new CancellationTokenSource();
        var progress = new SyncProgress<MergeProgress>(p =>
        {
            if (p.Stage == MergeStage.Processing && p.CurrentFileIndex == 1)
            {
                cts.Cancel();
            }
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _service.MergeAsync(Inputs(files), output, null, progress, cts.Token));

        Assert.False(File.Exists(output));
        Assert.Empty(_workspace.TempFilesInRoot());
        Assert.Empty(_tempFiles.TrackedFiles);
    }

    [Fact]
    public async Task Cancellation_KeepsExistingOutputFileUntouched()
    {
        var files = Enumerable.Range(1, 3).Select(i => _workspace.CreatePdf($"doc{i}.pdf", 2)).ToArray();
        var output = _workspace.WriteText("existing.pdf", "ORIGINAL CONTENT");
        using var cts = new CancellationTokenSource();
        var progress = new SyncProgress<MergeProgress>(p =>
        {
            if (p.Stage == MergeStage.Saving)
            {
                cts.Cancel(); // Saqlash bosqichida bekor qilish
            }
        });

        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => _service.MergeAsync(Inputs(files), output, null, progress, cts.Token));

        Assert.Equal("ORIGINAL CONTENT", File.ReadAllText(output));
        Assert.Empty(_workspace.TempFilesInRoot());
    }

    [Fact]
    public async Task FailureMidway_KeepsExistingOutput_AndCleansTemp()
    {
        var good = _workspace.CreatePdf("good.pdf", 2);
        var bad = _workspace.WriteText("bad.pdf", "%PDF-1.4 garbage");
        var output = _workspace.WriteText("result.pdf", "PREVIOUS RESULT");

        var ex = await Assert.ThrowsAsync<PdfFusionException>(() => _service.MergeAsync(Inputs(good, bad), output));

        Assert.Equal(ErrorKind.CorruptedFile, ex.Kind);
        Assert.Equal(bad, ex.FilePath);
        Assert.Equal("PREVIOUS RESULT", File.ReadAllText(output));
        Assert.Empty(_workspace.TempFilesInRoot());
    }

    [Fact]
    public async Task ExistingOutput_IsReplacedSafely_OnSuccess()
    {
        var pdf = _workspace.CreatePdf("src.pdf", 3);
        var output = _workspace.WriteText("target.pdf", "OLD");

        var result = await _service.MergeAsync(Inputs(pdf), output);

        Assert.Equal(3, result.PageCount);
        using var document = TestWorkspace.OpenPdf(output);
        Assert.Equal(3, document.PageCount);
        Assert.Empty(_workspace.TempFilesInRoot());
    }

    [Fact]
    public async Task LockedOutput_Throws_FileLocked_AndKeepsOriginal()
    {
        var pdf = _workspace.CreatePdf("src.pdf", 1);
        var output = _workspace.WriteText("opened.pdf", "OPEN IN VIEWER");
        using (var viewerHandle = new FileStream(output, FileMode.Open, FileAccess.Read, FileShare.Read))
        {
            var ex = await Assert.ThrowsAsync<PdfFusionException>(() => _service.MergeAsync(Inputs(pdf), output));
            Assert.Equal(ErrorKind.FileLocked, ex.Kind);
            Assert.True(ex.IsOutput);
        }

        Assert.Equal("OPEN IN VIEWER", File.ReadAllText(output));
        Assert.Empty(_workspace.TempFilesInRoot());
    }

    [Fact]
    public async Task Progress_IsMonotonic_AndReaches100()
    {
        var files = new[]
        {
            _workspace.CreatePdf("p1.pdf", 5),
            _workspace.CreateJpeg("p2.jpg", 200, 200),
            _workspace.CreatePdf("p3.pdf", 2)
        };
        var reports = new List<MergeProgress>();
        var progress = new SyncProgress<MergeProgress>(reports.Add);

        await _service.MergeAsync(Inputs(files), _workspace.PathOf("progress.pdf"), null, progress);

        Assert.NotEmpty(reports);
        Assert.Equal(MergeStage.Completed, reports[^1].Stage);
        Assert.Equal(100, reports[^1].Percent);
        Assert.Contains(reports, r => r.Stage == MergeStage.Saving && r.IsIndeterminate);
        Assert.Contains(reports, r => r.CurrentFileName == "p2.jpg");
        for (var i = 1; i < reports.Count; i++)
        {
            Assert.True(reports[i].Percent >= reports[i - 1].Percent, "Progress kamaymasligi kerak.");
        }
    }

    [Fact]
    public async Task InputFiles_AreNeverModified()
    {
        var pdf = _workspace.CreatePdf("keep.pdf", 2);
        var jpg = _workspace.CreateJpeg("keep.jpg", 100, 80);
        var pdfHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(pdf)));
        var jpgHash = Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(jpg)));

        await _service.MergeAsync(Inputs(pdf, jpg), _workspace.PathOf("out.pdf"), new MergeOptions { ImageQuality = ImageQuality.Strong });

        Assert.Equal(pdfHash, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(pdf))));
        Assert.Equal(jpgHash, Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(File.ReadAllBytes(jpg))));
    }
}
