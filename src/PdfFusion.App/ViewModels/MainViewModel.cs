using System.Collections.ObjectModel;
using System.Collections.Specialized;
using System.ComponentModel;
using System.IO;
using System.Windows.Input;
using PdfFusion.App.Commands;
using PdfFusion.App.Helpers;
using PdfFusion.App.Models;
using PdfFusion.App.Services;
using PdfFusion.Core.Interfaces;
using PdfFusion.Core.Models;
using PdfFusion.Core.Services;

namespace PdfFusion.App.ViewModels;

/// <summary>
/// Asosiy oyna ViewModel'i: fayllar ro'yxati, sozlamalar, birlashtirish jarayoni va natija.
/// UI elementlariga to'g'ridan-to'g'ri murojaat qilmaydi (MVVM) — oynalar IDialogService orqali.
/// </summary>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    public const string DefaultOutputFileName = "Birlashtirilgan_hujjat.pdf";

    private const int MaxListedNames = 12;

    private readonly IFileInspector _inspector;
    private readonly IPdfMergeService _mergeService;
    private readonly IDialogService _dialogs;
    private readonly ISettingsService _settingsService;
    private readonly IThemeService _themeService;
    private readonly IShellService _shell;
    private readonly IAppLogger _logger;

    // Bir vaqtda ko'pi bilan 3 ta fayl tekshiriladi (disk va CPU ni ortiqcha yuklamaslik uchun).
    private readonly SemaphoreSlim _inspectionGate = new(3, 3);

    private CancellationTokenSource? _mergeCancellation;
    private Task _mergeTask = Task.CompletedTask;

    private FileItemViewModel? _selectedFile;
    private PageFormat _selectedPageFormat;
    private PageOrientationMode _selectedOrientation;
    private ImageFitMode _selectedFitMode;
    private double _selectedMargin;
    private ImageQuality _selectedQuality = ImageQuality.Original;
    private bool _addBookmarks;

    private bool _isBusy;
    private bool _isPreparingMerge;
    private bool _isAddingFiles;
    private bool _isCancelling;
    private double _progressPercent;
    private bool _isProgressIndeterminate;
    private string _progressText = string.Empty;

    private bool _hasResult;
    private StatusTone _resultTone;
    private string _resultTitle = string.Empty;
    private string _resultDetails = string.Empty;
    private string? _resultPath;

    private bool _isFileDragOver;
    private bool _isCompactLayout;
    private bool _isSettingsExpanded;
    private bool _isDarkTheme;
    private bool _disposed;

    public MainViewModel(
        IFileInspector inspector,
        IPdfMergeService mergeService,
        IDialogService dialogs,
        ISettingsService settingsService,
        IThemeService themeService,
        IShellService shell,
        IAppLogger logger)
    {
        _inspector = inspector;
        _mergeService = mergeService;
        _dialogs = dialogs;
        _settingsService = settingsService;
        _themeService = themeService;
        _shell = shell;
        _logger = logger;

        var settings = settingsService.Current;
        _selectedPageFormat = settings.PageFormat;
        _selectedOrientation = settings.Orientation;
        _selectedFitMode = settings.FitMode;
        _selectedMargin = MarginOptions.Any(o => o.Value.Equals(settings.MarginMillimeters)) ? settings.MarginMillimeters : 0;
        _addBookmarks = settings.AddBookmarks;
        _isDarkTheme = themeService.CurrentTheme == AppTheme.Dark;
        themeService.ThemeChanged += OnThemeChanged;

        Files.CollectionChanged += OnFilesChanged;

        AddFilesCommand = new AsyncRelayCommand(AddFilesFromDialogAsync, () => CanEditList, HandleUnexpectedError);
        DropFilesCommand = new RelayCommand<FileDropRequest>(r => _ = AddPathsSafeAsync(r.Paths, r.InsertIndex), _ => CanEditList);
        RemoveFileCommand = new RelayCommand<FileItemViewModel>(RemoveFile, _ => CanEditList);
        RemoveSelectedCommand = new RelayCommand(() => RemoveFile(SelectedFile!), () => CanEditList && SelectedFile is not null);
        ClearAllCommand = new RelayCommand(ClearAll, () => CanEditList && Files.Count > 0);
        MoveUpCommand = new RelayCommand<FileItemViewModel>(item => Move(item, -1), item => CanEditList && Files.IndexOf(item) > 0);
        MoveDownCommand = new RelayCommand<FileItemViewModel>(item => Move(item, +1), item => CanEditList && Files.IndexOf(item) is var i && i >= 0 && i < Files.Count - 1);
        MoveSelectedUpCommand = new RelayCommand(() => Move(SelectedFile!, -1), () => CanEditList && SelectedFile is not null && Files.IndexOf(SelectedFile) > 0);
        MoveSelectedDownCommand = new RelayCommand(() => Move(SelectedFile!, +1), () => CanEditList && SelectedFile is not null && Files.IndexOf(SelectedFile) < Files.Count - 1);
        ReorderCommand = new RelayCommand<ReorderRequest>(Reorder, _ => CanEditList && Files.Count > 1);
        MergeCommand = new AsyncRelayCommand(MergeAsync, () => CanMerge, HandleUnexpectedError);
        CancelCommand = new RelayCommand(Cancel, () => IsBusy && !IsCancelling);
        OpenResultCommand = new RelayCommand(OpenResult, () => _resultPath is not null);
        OpenResultFolderCommand = new RelayCommand(OpenResultFolder, () => _resultPath is not null);
        DismissResultCommand = new RelayCommand(DismissResult);
        ToggleThemeCommand = new RelayCommand(ToggleTheme);
        ToggleSettingsCommand = new RelayCommand(() => IsSettingsExpanded = !IsSettingsExpanded);
        OpenSourceFileCommand = new RelayCommand<FileItemViewModel>(item => OpenSource(item));
        ShowSourceInFolderCommand = new RelayCommand<FileItemViewModel>(item => ShowSourceInFolder(item));

        UpdateSummary();
    }

    // ===================== Ro'yxat =====================

    public ObservableCollection<FileItemViewModel> Files { get; } = [];

    public FileItemViewModel? SelectedFile
    {
        get => _selectedFile;
        set => SetProperty(ref _selectedFile, value);
    }

    public bool HasFiles => Files.Count > 0;

    public bool IsEmpty => Files.Count == 0;

    /// <summary>"5 ta fayl · 23 sahifa · 12,4 MB"</summary>
    public string FilesSummary { get; private set; } = string.Empty;

    public int ErrorCount { get; private set; }

    public bool IsInspecting { get; private set; }

    // ===================== Sozlamalar =====================

    public IReadOnlyList<OptionItem<PageFormat>> PageFormatOptions { get; } =
    [
        new(PageFormat.A4, "A4 (210 × 297 mm)"),
        new(PageFormat.A3, "A3 (297 × 420 mm)"),
        new(PageFormat.A5, "A5 (148 × 210 mm)"),
        new(PageFormat.Letter, "Letter (216 × 279 mm)")
    ];

    public IReadOnlyList<OptionItem<PageOrientationMode>> OrientationOptions { get; } =
    [
        new(PageOrientationMode.Auto, "Avtomatik", "Keng rasm gorizontal, tik rasm vertikal sahifaga joylanadi."),
        new(PageOrientationMode.Portrait, "Vertikal (portret)", "Barcha rasm sahifalari vertikal bo‘ladi."),
        new(PageOrientationMode.Landscape, "Gorizontal (landshaft)", "Barcha rasm sahifalari gorizontal bo‘ladi.")
    ];

    public IReadOnlyList<OptionItem<ImageFitMode>> FitModeOptions { get; } =
    [
        new(ImageFitMode.FitToPage, "Sahifaga moslash", "Rasm proporsiyasi saqlangan holda sahifaga sig‘diriladi va markazga joylanadi."),
        new(ImageFitMode.ShrinkOnly, "Asl o‘lchamda", "Kichik rasmlar kattalashtirilmaydi, kattalari sahifaga sig‘diriladi.")
    ];

    public IReadOnlyList<OptionItem<double>> MarginOptions { get; } =
    [
        new(0d, "Chekkasiz"),
        new(5d, "Kichik (5 mm)"),
        new(10d, "O‘rtacha (10 mm)"),
        new(20d, "Katta (20 mm)")
    ];

    public IReadOnlyList<OptionItem<ImageQuality>> QualityOptions { get; } =
    [
        new(ImageQuality.Original, "Original (siqishsiz)", "Rasmlar asl sifatida joylanadi, JPEG fayllar o‘zgarishsiz qo‘shiladi. Siqish qo‘llanmaydi."),
        new(ImageQuality.High, "Yuqori sifat", "300 DPI gacha, JPEG 92% — ko‘zga deyarli sezilmaydigan siqish."),
        new(ImageQuality.Medium, "O‘rtacha siqish", "200 DPI gacha, JPEG 80% — hajm va sifat o‘rtasidagi muvozanat."),
        new(ImageQuality.Strong, "Kuchli siqish", "150 DPI gacha, JPEG 65% — eng kichik fayl hajmi.")
    ];

    public PageFormat SelectedPageFormat
    {
        get => _selectedPageFormat;
        set
        {
            if (SetProperty(ref _selectedPageFormat, value))
            {
                _settingsService.Current.PageFormat = value;
                _settingsService.Save();
            }
        }
    }

    public PageOrientationMode SelectedOrientation
    {
        get => _selectedOrientation;
        set
        {
            if (SetProperty(ref _selectedOrientation, value))
            {
                _settingsService.Current.Orientation = value;
                _settingsService.Save();
                OnPropertyChanged(nameof(OrientationDescription));
            }
        }
    }

    public string OrientationDescription => OrientationOptions.First(o => o.Value == SelectedOrientation).Description;

    public ImageFitMode SelectedFitMode
    {
        get => _selectedFitMode;
        set
        {
            if (SetProperty(ref _selectedFitMode, value))
            {
                _settingsService.Current.FitMode = value;
                _settingsService.Save();
                OnPropertyChanged(nameof(FitModeDescription));
            }
        }
    }

    public string FitModeDescription => FitModeOptions.First(o => o.Value == SelectedFitMode).Description;

    public double SelectedMargin
    {
        get => _selectedMargin;
        set
        {
            if (SetProperty(ref _selectedMargin, value))
            {
                _settingsService.Current.MarginMillimeters = value;
                _settingsService.Save();
            }
        }
    }

    /// <summary>Rasm sifati. Ataylab saqlanmaydi: har ishga tushishda "Original".</summary>
    public ImageQuality SelectedQuality
    {
        get => _selectedQuality;
        set
        {
            if (SetProperty(ref _selectedQuality, value))
            {
                OnPropertyChanged(nameof(QualityDescription));
            }
        }
    }

    public string QualityDescription => QualityOptions.First(o => o.Value == SelectedQuality).Description;

    public bool AddBookmarks
    {
        get => _addBookmarks;
        set
        {
            if (SetProperty(ref _addBookmarks, value))
            {
                _settingsService.Current.AddBookmarks = value;
                _settingsService.Save();
            }
        }
    }

    /// <summary>Sozlamalar panelida ko'rsatiladigan saqlash joyi.</summary>
    public string OutputLocationText =>
        string.IsNullOrWhiteSpace(_settingsService.Current.LastOutputDirectory)
            ? "Birlashtirish tugmasi bosilganda tanlanadi"
            : _settingsService.Current.LastOutputDirectory!;

    // ===================== Holatlar =====================

    /// <summary>Birlashtirish jarayoni ketmoqda.</summary>
    public bool IsBusy
    {
        get => _isBusy;
        private set
        {
            if (SetProperty(ref _isBusy, value))
            {
                OnPropertyChanged(nameof(IsIdle));
                OnPropertyChanged(nameof(CanEditList));
                OnPropertyChanged(nameof(ShowIdleStatus));
                OnPropertyChanged(nameof(ShowResultPanel));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool IsIdle => !IsBusy;

    /// <summary>Fayllar qo'shilmoqda (papkalar ochilmoqda, formatlar aniqlanmoqda).</summary>
    public bool IsAddingFiles
    {
        get => _isAddingFiles;
        private set
        {
            if (SetProperty(ref _isAddingFiles, value))
            {
                OnPropertyChanged(nameof(CanEditList));
                UpdateSummary();
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool IsCancelling
    {
        get => _isCancelling;
        private set => SetProperty(ref _isCancelling, value);
    }

    /// <summary>
    /// Birlashtirishga tayyorgarlik (tasdiqlash va saqlash oynalari ochiq). Bu paytda ro'yxatni o'zgartirib
    /// bo'lmaydi, lekin jarayon paneli hali ko'rsatilmaydi.
    /// </summary>
    private bool IsPreparingMerge
    {
        get => _isPreparingMerge;
        set
        {
            if (SetProperty(ref _isPreparingMerge, value))
            {
                OnPropertyChanged(nameof(CanEditList));
                OnPropertyChanged(nameof(CanMerge));
                CommandManager.InvalidateRequerySuggested();
            }
        }
    }

    public bool CanEditList => !IsBusy && !IsAddingFiles && !IsPreparingMerge;

    public bool CanMerge => CanEditList && Files.Any(f => f.State != FileItemState.Error);

    public double ProgressPercent
    {
        get => _progressPercent;
        private set
        {
            if (SetProperty(ref _progressPercent, value))
            {
                OnPropertyChanged(nameof(ProgressPercentText));
            }
        }
    }

    public string ProgressPercentText => DisplayFormatter.FormatPercent(ProgressPercent);

    public bool IsProgressIndeterminate
    {
        get => _isProgressIndeterminate;
        private set => SetProperty(ref _isProgressIndeterminate, value);
    }

    public string ProgressText
    {
        get => _progressText;
        private set => SetProperty(ref _progressText, value);
    }

    /// <summary>Oxirgi natija (muvaffaqiyat, bekor qilish yoki xato) paneli ko'rsatiladimi.</summary>
    public bool HasResult
    {
        get => _hasResult;
        private set
        {
            if (SetProperty(ref _hasResult, value))
            {
                OnPropertyChanged(nameof(ShowIdleStatus));
                OnPropertyChanged(nameof(ShowResultPanel));
            }
        }
    }

    public StatusTone ResultTone
    {
        get => _resultTone;
        private set => SetProperty(ref _resultTone, value);
    }

    public string ResultTitle
    {
        get => _resultTitle;
        private set => SetProperty(ref _resultTitle, value);
    }

    public string ResultDetails
    {
        get => _resultDetails;
        private set => SetProperty(ref _resultDetails, value);
    }

    public bool HasResultFile => _resultPath is not null;

    public bool ShowIdleStatus => !IsBusy && !HasResult;

    /// <summary>Natija paneli (jarayon tugagandan keyin).</summary>
    public bool ShowResultPanel => HasResult && !IsBusy;

    public StatusTone StatusTone { get; private set; }

    public string StatusText { get; private set; } = string.Empty;

    /// <summary>Tashqi fayl oyna ustida sudralmoqda (bo'sh holatdagi drop-zona yoritiladi).</summary>
    public bool IsFileDragOver
    {
        get => _isFileDragOver;
        set => SetProperty(ref _isFileDragOver, value);
    }

    /// <summary>Tor oyna rejimi (sozlamalar ro'yxat ostida, yig'iladigan).</summary>
    public bool IsCompactLayout
    {
        get => _isCompactLayout;
        set
        {
            if (SetProperty(ref _isCompactLayout, value))
            {
                OnPropertyChanged(nameof(IsSettingsBodyVisible));
            }
        }
    }

    public bool IsSettingsExpanded
    {
        get => _isSettingsExpanded;
        set
        {
            if (SetProperty(ref _isSettingsExpanded, value))
            {
                OnPropertyChanged(nameof(IsSettingsBodyVisible));
            }
        }
    }

    public bool IsSettingsBodyVisible => !IsCompactLayout || IsSettingsExpanded;

    public bool IsDarkTheme
    {
        get => _isDarkTheme;
        private set
        {
            if (SetProperty(ref _isDarkTheme, value))
            {
                OnPropertyChanged(nameof(ThemeToggleToolTip));
            }
        }
    }

    public string ThemeToggleToolTip => IsDarkTheme ? "Yorug‘ rejimga o‘tish" : "Qorong‘i rejimga o‘tish";

    // ===================== Buyruqlar =====================

    public ICommand AddFilesCommand { get; }

    public ICommand DropFilesCommand { get; }

    public ICommand RemoveFileCommand { get; }

    public ICommand RemoveSelectedCommand { get; }

    public ICommand ClearAllCommand { get; }

    public ICommand MoveUpCommand { get; }

    public ICommand MoveDownCommand { get; }

    public ICommand MoveSelectedUpCommand { get; }

    public ICommand MoveSelectedDownCommand { get; }

    public ICommand ReorderCommand { get; }

    public ICommand MergeCommand { get; }

    public ICommand CancelCommand { get; }

    public ICommand OpenResultCommand { get; }

    public ICommand OpenResultFolderCommand { get; }

    public ICommand DismissResultCommand { get; }

    public ICommand ToggleThemeCommand { get; }

    public ICommand ToggleSettingsCommand { get; }

    public ICommand OpenSourceFileCommand { get; }

    public ICommand ShowSourceInFolderCommand { get; }

    // ===================== Fayl qo'shish =====================

    private async Task AddFilesFromDialogAsync()
    {
        var initial = _settingsService.Current.LastInputDirectory;
        if (string.IsNullOrWhiteSpace(initial))
        {
            initial = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
        }

        var files = _dialogs.PickFiles(initial);
        if (files is null || files.Count == 0)
        {
            return;
        }

        _settingsService.Current.LastInputDirectory = Path.GetDirectoryName(files[0]);
        _settingsService.Save();
        await AddPathsAsync(files);
    }

    /// <summary>Drag &amp; drop va buyruq satridan kelgan yo'llarni xavfsiz qo'shadi (xatolar logga yoziladi).</summary>
    public async Task AddPathsSafeAsync(IReadOnlyList<string> paths, int insertIndex = -1)
    {
        try
        {
            await AddPathsAsync(paths, insertIndex);
        }
        catch (Exception ex)
        {
            HandleUnexpectedError(ex);
        }
    }

    /// <summary>
    /// Fayl va papka yo'llarini ro'yxatga qo'shadi: papkalar ochiladi, formatlar aniqlanadi (fon oqimida),
    /// takroriy fayllar haqida so'raladi, qo'llab-quvvatlanmaydigan fayllar haqida xabar beriladi.
    /// </summary>
    public async Task AddPathsAsync(IReadOnlyList<string> paths, int insertIndex = -1)
    {
        if (!CanEditList || paths.Count == 0)
        {
            return;
        }

        IsAddingFiles = true;
        try
        {
            var scan = await Task.Run(() => ScanPaths(paths));

            // Ro'yxatda allaqachon bor fayllar.
            var existing = new HashSet<string>(Files.Select(f => f.FilePath), StringComparer.OrdinalIgnoreCase);
            var duplicates = scan.Accepted.Where(a => existing.Contains(a.Path)).ToList();
            var toAdd = scan.Accepted;
            if (duplicates.Count > 0)
            {
                var choice = _dialogs.Choose(
                    "Takroriy fayllar",
                    duplicates.Count == 1
                        ? "Quyidagi fayl ro‘yxatda allaqachon mavjud. Uni yana qo‘shasizmi?"
                        : $"Quyidagi {duplicates.Count} ta fayl ro‘yxatda allaqachon mavjud. Ularni yana qo‘shasizmi?",
                    "O‘tkazib yuborish",
                    "Baribir qo‘shish",
                    "Bekor qilish",
                    DialogKind.Warning,
                    FormatNameList(duplicates.Select(d => d.Path)));

                if (choice == DialogChoice.Cancel)
                {
                    return;
                }

                if (choice == DialogChoice.Primary)
                {
                    toAdd = toAdd.Where(a => !existing.Contains(a.Path)).ToList();
                }
            }

            var position = insertIndex < 0 || insertIndex > Files.Count ? Files.Count : insertIndex;
            var added = new List<FileItemViewModel>(toAdd.Count);
            foreach (var candidate in toAdd)
            {
                var item = new FileItemViewModel(candidate.Path, candidate.Format, candidate.Size);
                Files.Insert(position++, item);
                added.Add(item);
            }

            if (added.Count > 0)
            {
                DismissResult();
                SelectedFile = added[^1];
                foreach (var item in added)
                {
                    item.InspectionTask = InspectAsync(item);
                }

                _logger.Info($"{added.Count} ta fayl qo'shildi.");
            }

            ReportRejected(scan);
        }
        finally
        {
            IsAddingFiles = false;
        }
    }

    private void ReportRejected(ScanResult scan)
    {
        var parts = new List<string>();
        if (scan.Unsupported.Count > 0)
        {
            parts.Add("Qo‘llab-quvvatlanmaydigan fayllar:" + Environment.NewLine + FormatNameList(scan.Unsupported));
        }

        if (scan.Missing.Count > 0)
        {
            parts.Add("Topilmagan yoki ochib bo‘lmaydigan fayllar:" + Environment.NewLine + FormatNameList(scan.Missing));
        }

        if (parts.Count == 0)
        {
            return;
        }

        var message = scan.Unsupported.Count > 0
            ? "Ushbu fayl formati qo‘llab-quvvatlanmaydi. Faqat PDF, JPG, JPEG, PNG va WEBP fayllar qo‘shiladi. Quyidagi fayllar ro‘yxatga qo‘shilmadi."
            : "Quyidagi fayllar topilmadi yoki ularni ochib bo‘lmadi, shuning uchun ro‘yxatga qo‘shilmadi.";
        _dialogs.ShowMessage("Ayrim fayllar qo‘shilmadi", message, DialogKind.Warning, string.Join(Environment.NewLine + Environment.NewLine, parts));
    }

    /// <summary>Yo'llarni tekshiradi (fon oqimida): papkalarni ochadi, formatni kengaytma yoki mazmun bo'yicha aniqlaydi.</summary>
    private ScanResult ScanPaths(IReadOnlyList<string> paths)
    {
        var result = new ScanResult();
        var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
        var files = new List<string>();

        foreach (var raw in paths)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string fullPath;
            try
            {
                fullPath = Path.GetFullPath(raw.Trim().Trim('"'));
            }
            catch (Exception ex) when (ex is ArgumentException or NotSupportedException or PathTooLongException or System.Security.SecurityException)
            {
                result.Missing.Add(raw);
                continue;
            }

            try
            {
                if (Directory.Exists(fullPath))
                {
                    // Papka: faqat ichidagi qo'llab-quvvatlanadigan fayllar (pastki papkalarsiz).
                    var options = new EnumerationOptions { IgnoreInaccessible = true, RecurseSubdirectories = false, AttributesToSkip = FileAttributes.Hidden | FileAttributes.System };
                    var folderFiles = Directory.EnumerateFiles(fullPath, "*", options)
                        .Where(FileFormatDetector.HasSupportedExtension)
                        .Where(f => !TempFileManager.IsTempFileName(Path.GetFileName(f)))
                        .OrderBy(Path.GetFileName, NaturalStringComparer.Instance);
                    files.AddRange(folderFiles);
                }
                else if (File.Exists(fullPath))
                {
                    files.Add(fullPath);
                }
                else
                {
                    result.Missing.Add(fullPath);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                _logger.Warning($"Yo'lni o'qib bo'lmadi: {fullPath}", ex);
                result.Missing.Add(fullPath);
            }
        }

        foreach (var file in files)
        {
            if (!seen.Add(file))
            {
                continue;
            }

            try
            {
                var info = new FileInfo(file);
                var format = FileFormatDetector.FromExtension(file);
                if (format == SourceFileFormat.Unknown)
                {
                    // Kengaytma noma'lum, lekin mazmuni PDF/rasm bo'lishi mumkin (nomi o'zgartirilgan fayl).
                    format = FileFormatDetector.DetectFromFile(file);
                }

                if (format == SourceFileFormat.Unknown)
                {
                    result.Unsupported.Add(file);
                    continue;
                }

                result.Accepted.Add(new ScannedFile(file, format, info.Length));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or System.Security.SecurityException)
            {
                // Ochib bo'lmasa ham ro'yxatga qo'shamiz: tekshiruv aniq sababni (band, ruxsat yo'q) ko'rsatadi.
                _logger.Warning($"Faylni oldindan tekshirib bo'lmadi: {file}", ex);
                result.Accepted.Add(new ScannedFile(file, FileFormatDetector.FromExtension(file), 0));
            }
        }

        // Bir martada qo'shilgan fayllar Explorer kabi tabiiy tartibda (1, 2, 10) joylanadi.
        result.Accepted.Sort((a, b) => NaturalStringComparer.Instance.Compare(Path.GetFileName(a.Path), Path.GetFileName(b.Path)));
        return result;
    }

    private async Task InspectAsync(FileItemViewModel item)
    {
        var token = item.InspectionCancellation.Token;
        UpdateSummary();
        try
        {
            await _inspectionGate.WaitAsync(token);
        }
        catch (OperationCanceledException)
        {
            return;
        }

        try
        {
            var result = await _inspector.InspectAsync(item.FilePath, token);
            if (!token.IsCancellationRequested)
            {
                item.ApplyInspection(result);
                if (!result.IsValid)
                {
                    _logger.Warning($"Fayl yaroqsiz ({result.Error}): {item.FilePath}. {result.TechnicalDetails}");
                }
            }
        }
        catch (OperationCanceledException)
        {
            // Fayl ro'yxatdan olib tashlandi.
        }
        catch (Exception ex)
        {
            _logger.Error($"Faylni tekshirishda kutilmagan xato: {item.FilePath}", ex);
            item.MarkFailed(ErrorKind.Unknown, ErrorMessages.ForInput(ErrorKind.Unknown));
        }
        finally
        {
            _inspectionGate.Release();
            UpdateSummary();
            CommandManager.InvalidateRequerySuggested();
        }
    }

    // ===================== Ro'yxatni boshqarish =====================

    private void RemoveFile(FileItemViewModel item)
    {
        var index = Files.IndexOf(item);
        if (index < 0)
        {
            return;
        }

        item.InspectionCancellation.Cancel();
        Files.RemoveAt(index);
        if (Files.Count > 0)
        {
            SelectedFile = Files[Math.Min(index, Files.Count - 1)];
        }
    }

    private void ClearAll()
    {
        if (Files.Count == 0)
        {
            return;
        }

        if (Files.Count > 1 && !_dialogs.Confirm(
                "Barchasini tozalash",
                $"Ro‘yxatdagi {Files.Count} ta fayl olib tashlanadi. Asl fayllar diskdan o‘chirilmaydi.",
                "Tozalash",
                "Bekor qilish",
                DialogKind.Question))
        {
            return;
        }

        foreach (var item in Files)
        {
            item.InspectionCancellation.Cancel();
        }

        Files.Clear();
        SelectedFile = null;
        DismissResult();
    }

    private void Move(FileItemViewModel item, int delta)
    {
        var index = Files.IndexOf(item);
        var target = index + delta;
        if (index < 0 || target < 0 || target >= Files.Count)
        {
            return;
        }

        Files.Move(index, target);
        SelectedFile = item;
    }

    private void Reorder(ReorderRequest request)
    {
        if (request.Item is not FileItemViewModel item)
        {
            return;
        }

        var oldIndex = Files.IndexOf(item);
        if (oldIndex < 0)
        {
            return;
        }

        // InsertIndex element olib tashlanishidan oldingi ro'yxatga nisbatan hisoblangan.
        var newIndex = Math.Clamp(request.InsertIndex > oldIndex ? request.InsertIndex - 1 : request.InsertIndex, 0, Files.Count - 1);
        if (newIndex != oldIndex)
        {
            Files.Move(oldIndex, newIndex);
        }

        SelectedFile = item;
    }

    private void OnFilesChanged(object? sender, NotifyCollectionChangedEventArgs e)
    {
        for (var i = 0; i < Files.Count; i++)
        {
            Files[i].Index = i + 1;
        }

        if (e.OldItems is not null)
        {
            foreach (FileItemViewModel item in e.OldItems)
            {
                item.PropertyChanged -= OnItemPropertyChanged;
            }
        }

        if (e.NewItems is not null)
        {
            foreach (FileItemViewModel item in e.NewItems)
            {
                item.PropertyChanged -= OnItemPropertyChanged;
                item.PropertyChanged += OnItemPropertyChanged;
            }
        }

        if (e.Action == NotifyCollectionChangedAction.Reset)
        {
            foreach (var item in Files)
            {
                item.PropertyChanged -= OnItemPropertyChanged;
                item.PropertyChanged += OnItemPropertyChanged;
            }
        }

        OnPropertyChanged(nameof(HasFiles));
        OnPropertyChanged(nameof(IsEmpty));
        UpdateSummary();
        CommandManager.InvalidateRequerySuggested();
    }

    private void OnItemPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(FileItemViewModel.State) or nameof(FileItemViewModel.PageCount) or nameof(FileItemViewModel.SizeBytes))
        {
            UpdateSummary();
        }
    }

    /// <summary>Ro'yxat xulosasi va holat satrini qayta hisoblaydi.</summary>
    private void UpdateSummary()
    {
        var count = Files.Count;
        var pages = Files.Where(f => f.IsMergeable).Sum(f => f.PageCount);
        var size = Files.Sum(f => f.SizeBytes);
        ErrorCount = Files.Count(f => f.HasError);
        IsInspecting = Files.Any(f => f.IsLoading);

        FilesSummary = count == 0
            ? string.Empty
            : $"{DisplayFormatter.FormatFiles(count)} · {DisplayFormatter.FormatPages(pages)} · {DisplayFormatter.FormatSize(size)}";

        if (IsAddingFiles)
        {
            (StatusTone, StatusText) = (StatusTone.Info, "Fayllar qo‘shilmoqda…");
        }
        else if (count == 0)
        {
            (StatusTone, StatusText) = (StatusTone.Neutral, "Boshlash uchun PDF yoki rasm fayllarini qo‘shing");
        }
        else if (IsInspecting)
        {
            (StatusTone, StatusText) = (StatusTone.Info, "Fayllar tekshirilmoqda…");
        }
        else if (ErrorCount == count)
        {
            (StatusTone, StatusText) = (StatusTone.Error, "Ro‘yxatdagi fayllarni o‘qib bo‘lmadi");
        }
        else if (ErrorCount > 0)
        {
            (StatusTone, StatusText) = (StatusTone.Warning, $"{ErrorCount} ta faylda xatolik bor — ular birlashtirishda o‘tkazib yuboriladi");
        }
        else
        {
            (StatusTone, StatusText) = (StatusTone.Success, $"Birlashtirishga tayyor: {DisplayFormatter.FormatPages(pages)}");
        }

        OnPropertyChanged(nameof(FilesSummary));
        OnPropertyChanged(nameof(ErrorCount));
        OnPropertyChanged(nameof(IsInspecting));
        OnPropertyChanged(nameof(StatusTone));
        OnPropertyChanged(nameof(StatusText));
        OnPropertyChanged(nameof(CanMerge));
    }

    // ===================== Birlashtirish =====================

    private async Task MergeAsync()
    {
        if (!CanMerge)
        {
            if (Files.Count == 0)
            {
                _dialogs.ShowMessage(ErrorMessages.GeneralTitle, ErrorMessages.ForInput(ErrorKind.EmptyList), DialogKind.Info);
            }

            return;
        }

        DismissResult();
        IsPreparingMerge = true;
        try
        {
            // Tekshiruvi tugamagan fayllarni kutamiz (odatda bir necha soniya).
            if (Files.Any(f => f.IsLoading))
            {
                IsBusy = true;
                SetProgress("Fayllar tekshirilmoqda…", 0, indeterminate: true);
                try
                {
                    await Task.WhenAll(Files.Select(f => f.InspectionTask));
                }
                finally
                {
                    IsBusy = false;
                }
            }

            var candidates = Files.Where(f => f.IsMergeable).ToList();
            var invalid = Files.Where(f => f.HasError).ToList();
            if (candidates.Count == 0)
            {
                _dialogs.ShowMessage(
                    "Birlashtirib bo‘lmaydi",
                    "Ro‘yxatdagi fayllarning birortasini ham o‘qib bo‘lmadi. Fayllarni tekshirib, qayta qo‘shing.",
                    DialogKind.Error,
                    FormatErrorList(invalid));
                return;
            }

            if (invalid.Count > 0 && !_dialogs.Confirm(
                    "Ayrim fayllarda xatolik bor",
                    $"{invalid.Count} ta faylni o‘qib bo‘lmadi. Ular o‘tkazib yuborilib, qolgan {candidates.Count} ta fayl birlashtirilsinmi?",
                    "Ularsiz davom etish",
                    "Bekor qilish",
                    DialogKind.Warning,
                    FormatErrorList(invalid)))
            {
                return;
            }

            var outputPath = AskOutputPath(candidates);
            if (outputPath is null)
            {
                return;
            }

            IsBusy = true;
            _mergeCancellation = new CancellationTokenSource();
            _mergeTask = RunMergeLoopAsync(candidates, outputPath, invalid.Count, _mergeCancellation.Token);
            await _mergeTask;
        }
        finally
        {
            _mergeCancellation?.Dispose();
            _mergeCancellation = null;
            IsCancelling = false;
            IsBusy = false;
            IsPreparingMerge = false;
            UpdateSummary();
        }
    }

    /// <summary>
    /// Birlashtirishni bajaradi. Biror kiruvchi fayl jarayon davomida o'qilmasa (masalan, o'chirib yuborilgan),
    /// foydalanuvchidan so'rab, o'sha faylsiz davom ettiradi — butun jarayon to'xtab qolmaydi.
    /// </summary>
    private async Task RunMergeLoopAsync(List<FileItemViewModel> candidates, string outputPath, int skippedBefore, CancellationToken token)
    {
        var skipped = skippedBefore;
        var options = BuildOptions();
        var progress = new Progress<MergeProgress>(OnMergeProgress);

        while (true)
        {
            var inputs = candidates.Select(c => new MergeInput(c.FilePath, c.FileName)).ToList();
            SetProgress("Tayyorlanmoqda…", 0, indeterminate: true);
            _logger.Info($"Birlashtirish boshlandi: {inputs.Count} ta fayl → {outputPath}");

            try
            {
                var result = await _mergeService.MergeAsync(inputs, outputPath, options, progress, token);
                ShowSuccess(result, skipped);
                _logger.Info($"Birlashtirish yakunlandi: {result.PageCount} sahifa, {result.OutputSizeBytes} bayt, {result.Elapsed.TotalSeconds:0.00} s.");
                return;
            }
            catch (OperationCanceledException)
            {
                ShowResult(StatusTone.Warning, "Jarayon bekor qilindi", "Natija fayli yaratilmadi, vaqtinchalik fayllar o‘chirildi. Avvalgi fayllaringiz o‘zgarmadi.", null);
                _logger.Info("Birlashtirish foydalanuvchi tomonidan bekor qilindi.");
                return;
            }
            catch (PdfFusionException ex) when (ex.Kind == ErrorKind.Cancelled)
            {
                ShowResult(StatusTone.Warning, "Jarayon bekor qilindi", "Natija fayli yaratilmadi, vaqtinchalik fayllar o‘chirildi.", null);
                return;
            }
            catch (PdfFusionException ex) when (!ex.IsOutput && ex.FilePath is not null && candidates.Count > 1 &&
                                                candidates.FirstOrDefault(c => string.Equals(c.FilePath, ex.FilePath, StringComparison.OrdinalIgnoreCase)) is { } failed)
            {
                _logger.Warning($"Birlashtirish paytida fayl xatosi ({ex.Kind}): {ex.FilePath}", ex);
                var message = ErrorMessages.Describe(ex);
                failed.MarkFailed(ex.Kind, message);

                var proceed = _dialogs.Confirm(
                    ErrorMessages.GeneralTitle,
                    $"“{failed.FileName}” faylini qayta ishlab bo‘lmadi: {message}{Environment.NewLine}{Environment.NewLine}Ushbu faylni o‘tkazib yuborib, qolganlarini birlashtirishni davom ettirasizmi?",
                    "Davom ettirish",
                    "To‘xtatish",
                    DialogKind.Warning);

                if (!proceed)
                {
                    ShowResult(StatusTone.Error, ErrorMessages.GeneralTitle, $"{failed.FileName}: {message}", null);
                    return;
                }

                candidates.Remove(failed);
                skipped++;
            }
            catch (PdfFusionException ex)
            {
                _logger.Error($"Birlashtirish xatosi ({ex.Kind}): {ex.FilePath}", ex);
                var message = ErrorMessages.Describe(ex);
                var fileName = ex.FilePath is not null && !ex.IsOutput ? Path.GetFileName(ex.FilePath) : null;
                if (fileName is not null)
                {
                    candidates.FirstOrDefault(c => string.Equals(c.FilePath, ex.FilePath, StringComparison.OrdinalIgnoreCase))?.MarkFailed(ex.Kind, message);
                }

                var details = fileName is null ? message : $"{fileName}: {message}";
                ShowResult(StatusTone.Error, ErrorMessages.GeneralTitle, details, null);
                _dialogs.ShowMessage(ErrorMessages.GeneralTitle, message, DialogKind.Error, fileName);
                return;
            }
        }
    }

    private string? AskOutputPath(IReadOnlyList<FileItemViewModel> candidates)
    {
        var initialDirectory = _settingsService.Current.LastOutputDirectory;
        if (string.IsNullOrWhiteSpace(initialDirectory) || !Directory.Exists(initialDirectory))
        {
            initialDirectory = candidates[0].DirectoryPath;
        }

        while (true)
        {
            var path = _dialogs.PickOutputFile(initialDirectory, DefaultOutputFileName);
            if (path is null)
            {
                return null;
            }

            if (!path.EndsWith(".pdf", StringComparison.OrdinalIgnoreCase))
            {
                path += ".pdf";
            }

            string fullPath;
            try
            {
                fullPath = OutputPathValidator.Validate(path);
            }
            catch (PdfFusionException ex)
            {
                _dialogs.ShowMessage(ErrorMessages.GeneralTitle, ErrorMessages.Describe(ex), DialogKind.Error);
                continue;
            }

            if (Files.Any(f => string.Equals(f.FilePath, fullPath, StringComparison.OrdinalIgnoreCase)))
            {
                _dialogs.ShowMessage(ErrorMessages.GeneralTitle, ErrorMessages.ForOutput(ErrorKind.OutputIsInput), DialogKind.Error);
                continue;
            }

            if (File.Exists(fullPath) && !_dialogs.Confirm(
                    "Fayl allaqachon mavjud",
                    $"“{Path.GetFileName(fullPath)}” fayli bu papkada allaqachon mavjud. Uni yangi natija bilan almashtirasizmi?" +
                    Environment.NewLine + "Eski fayl faqat yangi fayl to‘liq saqlangandan keyin almashtiriladi.",
                    "Almashtirish",
                    "Bekor qilish",
                    DialogKind.Warning))
            {
                continue;
            }

            _settingsService.Current.LastOutputDirectory = Path.GetDirectoryName(fullPath);
            _settingsService.Save();
            OnPropertyChanged(nameof(OutputLocationText));
            return fullPath;
        }
    }

    private MergeOptions BuildOptions() => new()
    {
        PageFormat = SelectedPageFormat,
        Orientation = SelectedOrientation,
        FitMode = SelectedFitMode,
        MarginMillimeters = SelectedMargin,
        ImageQuality = SelectedQuality,
        AddBookmarks = AddBookmarks
    };

    private void OnMergeProgress(MergeProgress progress)
    {
        if (!IsBusy || IsCancelling)
        {
            return;
        }

        var text = progress.Stage switch
        {
            MergeStage.Preparing => "Tayyorlanmoqda…",
            MergeStage.Processing => $"Qayta ishlanmoqda ({progress.CurrentFileIndex + 1}/{progress.TotalFiles}): {progress.CurrentFileName}",
            MergeStage.Saving => "PDF fayl saqlanmoqda…",
            _ => "Yakunlanmoqda…"
        };

        SetProgress(text, progress.Percent, progress.IsIndeterminate);
    }

    private void SetProgress(string text, double percent, bool indeterminate)
    {
        ProgressText = text;
        ProgressPercent = percent;
        IsProgressIndeterminate = indeterminate;
    }

    private void Cancel()
    {
        if (_mergeCancellation is null || IsCancelling)
        {
            return;
        }

        IsCancelling = true;
        SetProgress("Bekor qilinmoqda…", ProgressPercent, indeterminate: true);
        _mergeCancellation.Cancel();
    }

    /// <summary>Oyna yopilayotganda: jarayonni bekor qilib, tugashini kutadi (vaqtinchalik fayllar o'chiriladi).</summary>
    public async Task CancelAndWaitAsync()
    {
        Cancel();
        try
        {
            await _mergeTask;
        }
        catch (Exception ex)
        {
            _logger.Warning("Yopish paytida jarayon xato bilan tugadi.", ex);
        }
    }

    private void ShowSuccess(MergeResult result, int skipped)
    {
        var details = $"{Path.GetFileName(result.OutputPath)} · {DisplayFormatter.FormatPages(result.PageCount)} · " +
                      $"{DisplayFormatter.FormatSize(result.OutputSizeBytes)} · {DisplayFormatter.FormatDuration(result.Elapsed)}";
        if (skipped > 0)
        {
            details += $" · {skipped} ta fayl o‘tkazib yuborildi";
        }

        ShowResult(StatusTone.Success, "Birlashtirish muvaffaqiyatli yakunlandi", details, result.OutputPath);
    }

    private void ShowResult(StatusTone tone, string title, string details, string? path)
    {
        ResultTone = tone;
        ResultTitle = title;
        ResultDetails = details;
        _resultPath = path;
        OnPropertyChanged(nameof(HasResultFile));
        HasResult = true;
        CommandManager.InvalidateRequerySuggested();
    }

    private void DismissResult()
    {
        if (!HasResult)
        {
            return;
        }

        HasResult = false;
        _resultPath = null;
        OnPropertyChanged(nameof(HasResultFile));
        CommandManager.InvalidateRequerySuggested();
    }

    private void OpenResult()
    {
        if (_resultPath is not null && !_shell.OpenFile(_resultPath))
        {
            _dialogs.ShowMessage(ErrorMessages.GeneralTitle,
                "PDF faylni ochib bo‘lmadi. Fayl ko‘chirilgan yoki kompyuterda PDF ko‘ruvchi dastur o‘rnatilmagan bo‘lishi mumkin.",
                DialogKind.Warning);
        }
    }

    private void OpenResultFolder()
    {
        if (_resultPath is not null && !_shell.ShowInFolder(_resultPath))
        {
            _dialogs.ShowMessage(ErrorMessages.GeneralTitle, "Papkani ochib bo‘lmadi.", DialogKind.Warning);
        }
    }

    private void OpenSource(FileItemViewModel item)
    {
        if (!_shell.OpenFile(item.FilePath))
        {
            _dialogs.ShowMessage(ErrorMessages.GeneralTitle, "Faylni ochib bo‘lmadi. U o‘chirilgan yoki ko‘chirilgan bo‘lishi mumkin.", DialogKind.Warning);
        }
    }

    private void ShowSourceInFolder(FileItemViewModel item)
    {
        if (!_shell.ShowInFolder(item.FilePath))
        {
            _dialogs.ShowMessage(ErrorMessages.GeneralTitle, "Papkani ochib bo‘lmadi.", DialogKind.Warning);
        }
    }

    // ===================== Mavzu =====================

    private void ToggleTheme()
    {
        var theme = _themeService.CurrentTheme == AppTheme.Dark ? AppTheme.Light : AppTheme.Dark;
        _themeService.Apply(theme);
        _settingsService.Current.Theme = theme;
        _settingsService.Save();
    }

    private void OnThemeChanged(object? sender, EventArgs e) => IsDarkTheme = _themeService.CurrentTheme == AppTheme.Dark;

    // ===================== Yordamchilar =====================

    /// <summary>Kutilmagan xatolar: logga yoziladi, foydalanuvchiga texnik tafsilotsiz xabar ko'rsatiladi.</summary>
    private void HandleUnexpectedError(Exception ex)
    {
        _logger.Error("Kutilmagan xato (UI buyrug'i).", ex);
        _dialogs.ShowMessage(ErrorMessages.GeneralTitle, ErrorMessages.Unexpected(), DialogKind.Error);
    }

    private static string FormatNameList(IEnumerable<string> paths)
    {
        var names = paths.Select(p => Path.GetFileName(p) is { Length: > 0 } name ? name : p).ToList();
        var lines = names.Take(MaxListedNames).Select(n => "• " + n).ToList();
        if (names.Count > MaxListedNames)
        {
            lines.Add($"… va yana {names.Count - MaxListedNames} ta");
        }

        return string.Join(Environment.NewLine, lines);
    }

    private static string FormatErrorList(IEnumerable<FileItemViewModel> items)
    {
        var list = items.ToList();
        var lines = list.Take(MaxListedNames).Select(i => $"• {i.FileName} — {i.Message}").ToList();
        if (list.Count > MaxListedNames)
        {
            lines.Add($"… va yana {list.Count - MaxListedNames} ta");
        }

        return string.Join(Environment.NewLine, lines);
    }

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _themeService.ThemeChanged -= OnThemeChanged;
        foreach (var item in Files)
        {
            item.InspectionCancellation.Cancel();
        }

        _mergeCancellation?.Cancel();
    }

    private sealed record ScannedFile(string Path, SourceFileFormat Format, long Size);

    private sealed class ScanResult
    {
        public List<ScannedFile> Accepted { get; } = [];

        public List<string> Unsupported { get; } = [];

        public List<string> Missing { get; } = [];
    }
}
