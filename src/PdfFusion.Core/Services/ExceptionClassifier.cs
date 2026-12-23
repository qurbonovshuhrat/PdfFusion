using PdfFusion.Core.Models;

namespace PdfFusion.Core.Services;

/// <summary>
/// .NET va Win32 istisnolarini foydalanuvchi uchun tushunarli <see cref="ErrorKind"/> ga aylantiradi.
/// </summary>
public static class ExceptionClassifier
{
    // Win32 xatolik kodlari (HRESULT = 0x8007xxxx)
    private const int ErrorFileNotFound = 2;
    private const int ErrorPathNotFound = 3;
    private const int ErrorAccessDenied = 5;
    private const int ErrorInvalidDrive = 15;
    private const int ErrorNotReady = 21;
    private const int ErrorSharingViolation = 32;
    private const int ErrorLockViolation = 33;
    private const int ErrorHandleDiskFull = 39;
    private const int ErrorBadNetPath = 53;
    private const int ErrorBadNetName = 67;
    private const int ErrorDiskFull = 112;
    private const int ErrorInvalidName = 123;
    private const int ErrorBadPathName = 161;
    private const int ErrorFileNameTooLong = 206;
    private const int ErrorUserMappedFile = 1224;

    /// <summary>Istisno turini aniqlaydi. Noma'lum bo'lsa ichki istisnoga ham qaraydi.</summary>
    /// <param name="exception">Istisno.</param>
    /// <param name="isOutput">Istisno natija fayliga tegishlimi (yo'l xatolari uchun ahamiyatli).</param>
    public static ErrorKind Classify(Exception exception, bool isOutput = false)
    {
        ArgumentNullException.ThrowIfNull(exception);
        var kind = ClassifySingle(exception, isOutput);
        if (kind == ErrorKind.Unknown && exception.InnerException is not null)
        {
            kind = ClassifySingle(exception.InnerException, isOutput);
        }

        return kind;
    }

    private static ErrorKind ClassifySingle(Exception exception, bool isOutput) => exception switch
    {
        PdfFusionException fusion => fusion.Kind,
        OperationCanceledException => ErrorKind.Cancelled,
        FileNotFoundException or DirectoryNotFoundException or DriveNotFoundException =>
            isOutput ? ErrorKind.InvalidOutputPath : ErrorKind.FileNotFound,
        UnauthorizedAccessException => ErrorKind.AccessDenied,
        PathTooLongException => isOutput ? ErrorKind.InvalidOutputPath : ErrorKind.FileNotFound,
        OutOfMemoryException or InsufficientMemoryException => ErrorKind.InsufficientMemory,
        IOException io => FromHResult(io.HResult, isOutput),
        _ => ErrorKind.Unknown
    };

    /// <summary>HRESULT dagi Win32 kodini tasniflaydi.</summary>
    public static ErrorKind FromHResult(int hresult, bool isOutput = false)
    {
        var value = unchecked((uint)hresult);
        if ((value & 0xFFFF0000u) != 0x80070000u)
        {
            return ErrorKind.Unknown;
        }

        var code = (int)(value & 0xFFFFu);
        return code switch
        {
            ErrorFileNotFound or ErrorPathNotFound or ErrorInvalidDrive or ErrorNotReady or ErrorBadNetPath or ErrorBadNetName =>
                isOutput ? ErrorKind.InvalidOutputPath : ErrorKind.FileNotFound,
            ErrorAccessDenied => ErrorKind.AccessDenied,
            ErrorSharingViolation or ErrorLockViolation or ErrorUserMappedFile => ErrorKind.FileLocked,
            ErrorHandleDiskFull or ErrorDiskFull => ErrorKind.DiskFull,
            ErrorInvalidName or ErrorBadPathName or ErrorFileNameTooLong =>
                isOutput ? ErrorKind.InvalidOutputPath : ErrorKind.FileNotFound,
            _ => ErrorKind.Unknown
        };
    }
}
