using System.IO;
using PdfFusion.App.Helpers;
using PdfFusion.App.Models;
using PdfFusion.App.Services;
using PdfFusion.Core.Models;

namespace PdfFusion.App.ViewModels;

/// <summary>Ro'yxatdagi bitta fayl: nomi, formati, hajmi, sahifa soni va holati.</summary>
public sealed class FileItemViewModel : ObservableObject, IDragAwareItem
{
    private int _index;
    private SourceFileFormat _format;
    private long _sizeBytes;
    private int _pageCount;
    private int _pixelWidth;
    private int _pixelHeight;
    private FileItemState _state = FileItemState.Loading;
    private ErrorKind _error;
    private string? _message;
    private bool _isDragging;

    public FileItemViewModel(string filePath, SourceFileFormat guessedFormat, long sizeBytes)
    {
        FilePath = filePath;
        FileName = Path.GetFileName(filePath);
        DirectoryPath = Path.GetDirectoryName(filePath) ?? string.Empty;
        _format = guessedFormat;
        _sizeBytes = sizeBytes;
    }

    public string FilePath { get; }

    public string FileName { get; }

    public string DirectoryPath { get; }

    /// <summary>Faylni tekshirishni bekor qilish uchun (fayl ro'yxatdan olib tashlansa).</summary>
    public CancellationTokenSource InspectionCancellation { get; } = new();

    /// <summary>Joriy tekshiruv vazifasi (birlashtirishdan oldin kutish uchun).</summary>
    public Task InspectionTask { get; set; } = Task.CompletedTask;

    /// <summary>Ro'yxatdagi tartib raqami (1 dan boshlab).</summary>
    public int Index
    {
        get => _index;
        set => SetProperty(ref _index, value);
    }

    public SourceFileFormat Format
    {
        get => _format;
        private set
        {
            if (SetProperty(ref _format, value))
            {
                OnPropertyChanged(nameof(FormatText));
                OnPropertyChanged(nameof(IsPdf));
                OnPropertyChanged(nameof(IsImage));
                OnPropertyChanged(nameof(DetailsText));
            }
        }
    }

    public string FormatText => Format == SourceFileFormat.Unknown
        ? (Path.GetExtension(FileName).TrimStart('.').ToUpperInvariant() is { Length: > 0 } ext ? ext : "?")
        : Format.ToDisplayName();

    public bool IsPdf => Format == SourceFileFormat.Pdf;

    public bool IsImage => Format.IsImage();

    public long SizeBytes
    {
        get => _sizeBytes;
        private set
        {
            if (SetProperty(ref _sizeBytes, value))
            {
                OnPropertyChanged(nameof(SizeText));
                OnPropertyChanged(nameof(DetailsText));
            }
        }
    }

    public string SizeText => DisplayFormatter.FormatSize(SizeBytes);

    /// <summary>PDF sahifalari soni; rasm uchun 1 (natijada bitta sahifa).</summary>
    public int PageCount
    {
        get => _pageCount;
        private set
        {
            if (SetProperty(ref _pageCount, value))
            {
                OnPropertyChanged(nameof(DetailsText));
            }
        }
    }

    public FileItemState State
    {
        get => _state;
        private set
        {
            if (SetProperty(ref _state, value))
            {
                OnPropertyChanged(nameof(IsLoading));
                OnPropertyChanged(nameof(HasError));
                OnPropertyChanged(nameof(HasWarning));
                OnPropertyChanged(nameof(IsMergeable));
                OnPropertyChanged(nameof(DetailsText));
                OnPropertyChanged(nameof(ToolTipText));
            }
        }
    }

    public bool IsLoading => State == FileItemState.Loading;

    public bool HasError => State == FileItemState.Error;

    public bool HasWarning => State == FileItemState.Warning;

    /// <summary>Birlashtirishga kiritiladimi (xatoli fayllar o'tkazib yuboriladi).</summary>
    public bool IsMergeable => State is FileItemState.Ready or FileItemState.Warning;

    public ErrorKind Error
    {
        get => _error;
        private set => SetProperty(ref _error, value);
    }

    /// <summary>Xato yoki ogohlantirish matni.</summary>
    public string? Message
    {
        get => _message;
        private set
        {
            if (SetProperty(ref _message, value))
            {
                OnPropertyChanged(nameof(ToolTipText));
            }
        }
    }

    /// <summary>Qatordagi ikkinchi satr: "12 sahifa · 2,4 MB" yoki "4032×3024 px · 3,1 MB".</summary>
    public string DetailsText
    {
        get
        {
            if (State == FileItemState.Loading)
            {
                return "Tekshirilmoqda… · " + SizeText;
            }

            if (State == FileItemState.Error)
            {
                return SizeText;
            }

            if (IsPdf)
            {
                return DisplayFormatter.FormatPages(PageCount) + " · " + SizeText;
            }

            return _pixelWidth > 0
                ? string.Create(DisplayFormatter.Culture, $"{_pixelWidth}×{_pixelHeight} px · {SizeText}")
                : SizeText;
        }
    }

    public string ToolTipText => string.IsNullOrEmpty(Message) ? FilePath : FilePath + Environment.NewLine + Message;

    public bool IsDragging
    {
        get => _isDragging;
        set => SetProperty(ref _isDragging, value);
    }

    /// <summary>Tekshiruv natijasini qo'llaydi.</summary>
    public void ApplyInspection(FileInspectionResult result)
    {
        SizeBytes = result.SizeBytes;
        if (result.Format != SourceFileFormat.Unknown)
        {
            Format = result.Format;
        }

        if (!result.IsValid)
        {
            MarkFailed(result.Error, ErrorMessages.ForInput(result.Error));
            return;
        }

        _pixelWidth = result.PixelWidth;
        _pixelHeight = result.PixelHeight;
        PageCount = result.Format == SourceFileFormat.Pdf ? result.PageCount : 1;
        Error = ErrorKind.None;

        if (result.HasExtensionMismatch)
        {
            Message = $"Fayl kengaytmasi mazmuniga mos emas: aslida bu {result.Format.ToDisplayName()} fayl. U to‘g‘ri qayta ishlanadi.";
            State = FileItemState.Warning;
        }
        else
        {
            Message = null;
            State = FileItemState.Ready;
        }

        OnPropertyChanged(nameof(DetailsText));
    }

    /// <summary>Faylni xatoli deb belgilaydi (birlashtirishda o'tkazib yuboriladi).</summary>
    public void MarkFailed(ErrorKind kind, string message)
    {
        Error = kind;
        Message = message;
        PageCount = 0;
        State = FileItemState.Error;
    }
}
