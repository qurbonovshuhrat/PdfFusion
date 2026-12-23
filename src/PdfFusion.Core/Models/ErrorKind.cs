namespace PdfFusion.Core.Models;

/// <summary>
/// Xatolik turlari. Yadro faqat turini qaytaradi, foydalanuvchiga
/// ko'rsatiladigan o'zbekcha matnni UI qatlami tanlaydi.
/// </summary>
public enum ErrorKind
{
    None = 0,
    Unknown,
    FileNotFound,
    EmptyFile,
    FileTooLarge,
    ImageTooLarge,
    UnsupportedFormat,
    CorruptedFile,
    PasswordProtected,
    NoPages,
    FileLocked,
    AccessDenied,
    DiskFull,
    InvalidOutputPath,
    OutputIsInput,
    EmptyList,
    InsufficientMemory,
    SaveFailed,
    Cancelled
}
