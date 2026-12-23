using PdfFusion.Core.Services;

namespace PdfFusion.Tests;

public sealed class TempFileManagerTests : IDisposable
{
    private readonly TestWorkspace _workspace = new();

    public void Dispose() => _workspace.Dispose();

    [Fact]
    public void CreatedPaths_AreUnique_AndMatchPattern()
    {
        var manager = new TempFileManager();
        var a = manager.CreateTempFilePath(_workspace.Root);
        var b = manager.CreateTempFilePath(_workspace.Root);

        Assert.NotEqual(a, b);
        Assert.True(TempFileManager.IsTempFileName(Path.GetFileName(a)));
        Assert.Equal(2, manager.TrackedFiles.Count);
    }

    [Fact]
    public void CleanupAll_DeletesTrackedTempFiles_Only()
    {
        var manager = new TempFileManager();
        var temp = manager.CreateTempFilePath(_workspace.Root);
        File.WriteAllText(temp, "temp");
        var userFile = _workspace.WriteText("user-document.pdf", "important");

        manager.CleanupAll();

        Assert.False(File.Exists(temp));
        Assert.True(File.Exists(userFile));
        Assert.Empty(manager.TrackedFiles);
    }

    [Fact]
    public void Delete_RefusesNonTempFiles()
    {
        var manager = new TempFileManager();
        var userFile = _workspace.WriteText("keep-me.pdf", "user data");

        manager.Delete(userFile);

        Assert.True(File.Exists(userFile));
    }

    [Fact]
    public void Release_KeepsFile_ButStopsTracking()
    {
        var manager = new TempFileManager();
        var temp = manager.CreateTempFilePath(_workspace.Root);
        File.WriteAllText(temp, "x");

        manager.Release(temp);
        manager.CleanupAll();

        Assert.True(File.Exists(temp));
    }

    [Fact]
    public void StaleJournal_FromDeadProcess_IsCleanedUp()
    {
        var journalDir = Path.Combine(_workspace.Root, "journal");
        Directory.CreateDirectory(journalDir);
        var staleTemp = Path.Combine(_workspace.Root, "~PdfFusion_" + Guid.NewGuid().ToString("N") + ".tmp");
        File.WriteAllText(staleTemp, "left over");
        var userFile = _workspace.WriteText("report.pdf", "user");
        // Mavjud bo'lmagan jarayon ID si bilan jurnal (oddiy fayl yo'li ham bor — u o'chirilmasligi kerak).
        var deadPid = int.MaxValue - 7;
        File.WriteAllLines(Path.Combine(journalDir, $"journal-{deadPid}.txt"), [staleTemp, userFile]);

        var manager = new TempFileManager(journalDir);
        var deleted = manager.CleanupStaleFiles();

        Assert.Equal(1, deleted);
        Assert.False(File.Exists(staleTemp));
        Assert.True(File.Exists(userFile));
        Assert.Empty(Directory.GetFiles(journalDir));
    }

    [Fact]
    public void Journal_IsWritten_AndRemovedWhenEmpty()
    {
        var journalDir = Path.Combine(_workspace.Root, "journal");
        var manager = new TempFileManager(journalDir);
        var temp = manager.CreateTempFilePath(_workspace.Root);

        var journalFile = Path.Combine(journalDir, $"journal-{Environment.ProcessId}.txt");
        Assert.Contains(temp, File.ReadAllLines(journalFile));

        manager.Delete(temp);
        Assert.False(File.Exists(journalFile));
    }
}
