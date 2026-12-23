using System.ComponentModel;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Threading;
using PdfFusion.App.Helpers;
using PdfFusion.App.Models;
using PdfFusion.App.Services;
using PdfFusion.App.ViewModels;
using PdfFusion.Core.Interfaces;

namespace PdfFusion.App;

/// <summary>
/// Asosiy oyna. Kod-orqa faqat ko'rinishga oid ishlarni bajaradi: moslashuvchan joylashuv, oyna o'lchami,
/// oynaga tashlangan fayllar va jarayon paytida yopishni tasdiqlash. Biznes mantiq — MainViewModel'da.
/// </summary>
public partial class MainWindow : Window
{
    /// <summary>Shu kenglikdan tor oynada sozlamalar ro'yxat ostiga o'tadi.</summary>
    private const double CompactWidthThreshold = 1000;

    private readonly MainViewModel _viewModel;
    private readonly IThemeService _themeService;
    private readonly ISettingsService _settingsService;
    private readonly IDialogService _dialogs;
    private readonly IAppLogger _logger;
    private readonly DispatcherTimer _dragLeaveTimer;

    private IReadOnlyList<string> _startupPaths = [];
    private bool? _isCompact;
    private bool _closeConfirmed;
    private bool _isClosingAfterCancel;

    public MainWindow(
        MainViewModel viewModel,
        IThemeService themeService,
        ISettingsService settingsService,
        IDialogService dialogs,
        IAppLogger logger)
    {
        _viewModel = viewModel;
        _themeService = themeService;
        _settingsService = settingsService;
        _dialogs = dialogs;
        _logger = logger;

        InitializeComponent();
        DataContext = viewModel;
        RestoreWindowBounds();

        // Oyna ustidan sudrab chiqib ketilganda drop-zona yoritilishini kechiktirib o'chirish
        // (ichki elementlar orasida harakatlanganda miltillamasligi uchun).
        _dragLeaveTimer = new DispatcherTimer { Interval = TimeSpan.FromMilliseconds(120) };
        _dragLeaveTimer.Tick += (_, _) =>
        {
            _dragLeaveTimer.Stop();
            _viewModel.IsFileDragOver = false;
        };

        SourceInitialized += (_, _) => _themeService.ApplyToWindow(this);
        Loaded += OnLoaded;
        SizeChanged += (_, args) => ApplyLayout(args.NewSize.Width < CompactWidthThreshold);
        Closing += OnClosing;

        DragEnter += OnWindowDragOver;
        DragOver += OnWindowDragOver;
        DragLeave += OnWindowDragLeave;
        Drop += OnWindowDrop;
    }

    /// <summary>Buyruq satridan (yoki EXE ustiga tashlangan) fayllar — oyna yuklangach qo'shiladi.</summary>
    public void SetStartupPaths(IReadOnlyList<string> paths) => _startupPaths = paths;

    private async void OnLoaded(object sender, RoutedEventArgs e)
    {
        ApplyLayout(ActualWidth < CompactWidthThreshold);
        if (_startupPaths.Count > 0)
        {
            var paths = _startupPaths;
            _startupPaths = [];
            await _viewModel.AddPathsSafeAsync(paths);
        }
    }

    /// <summary>Keng oynada sozlamalar o'ngda; tor oynada ro'yxat ostida va yig'iladigan.</summary>
    private void ApplyLayout(bool compact)
    {
        if (_isCompact == compact)
        {
            return;
        }

        _isCompact = compact;
        ContentGrid.ColumnDefinitions.Clear();
        ContentGrid.RowDefinitions.Clear();

        if (compact)
        {
            ContentGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(1, GridUnitType.Star), MinHeight = 240 });
            ContentGrid.RowDefinitions.Add(new RowDefinition { Height = new GridLength(14) });
            ContentGrid.RowDefinitions.Add(new RowDefinition { Height = GridLength.Auto });
            Grid.SetColumn(SettingsCard, 0);
            Grid.SetRow(SettingsCard, 2);
            SettingsScroll.MaxHeight = 200;
        }
        else
        {
            ContentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(1, GridUnitType.Star) });
            ContentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(18) });
            ContentGrid.ColumnDefinitions.Add(new ColumnDefinition { Width = new GridLength(350) });
            Grid.SetRow(SettingsCard, 0);
            Grid.SetColumn(SettingsCard, 2);
            SettingsScroll.ClearValue(MaxHeightProperty);
        }

        Grid.SetRow(FilesCard, 0);
        Grid.SetColumn(FilesCard, 0);
        _viewModel.IsCompactLayout = compact;
    }

    /// <summary>Oxirgi oyna o'lchamini tiklaydi (ekran ishchi maydonidan oshmasligi kafolatlanadi).</summary>
    private void RestoreWindowBounds()
    {
        var settings = _settingsService.Current;
        var workArea = SystemParameters.WorkArea;

        var width = settings.WindowWidth >= MinWidth ? settings.WindowWidth : Width;
        var height = settings.WindowHeight >= MinHeight ? settings.WindowHeight : Height;
        Width = Math.Max(MinWidth, Math.Min(width, workArea.Width * 0.96));
        Height = Math.Max(MinHeight, Math.Min(height, workArea.Height * 0.96));

        if (settings.WindowMaximized)
        {
            WindowState = WindowState.Maximized;
        }
    }

    private void SaveWindowBounds()
    {
        var settings = _settingsService.Current;
        var bounds = WindowState == WindowState.Normal ? new Rect(Left, Top, ActualWidth, ActualHeight) : RestoreBounds;
        if (!bounds.IsEmpty && bounds.Width > 0 && bounds.Height > 0)
        {
            settings.WindowWidth = Math.Round(bounds.Width);
            settings.WindowHeight = Math.Round(bounds.Height);
        }

        settings.WindowMaximized = WindowState == WindowState.Maximized;
        _settingsService.Save();
    }

    private async void OnClosing(object? sender, CancelEventArgs e)
    {
        if (_viewModel.IsBusy && !_closeConfirmed)
        {
            e.Cancel = true;
            if (_isClosingAfterCancel)
            {
                return;
            }

            var confirmed = _dialogs.Confirm(
                "Jarayon davom etmoqda",
                "PDF birlashtirish hali tugamadi. Jarayonni bekor qilib, dasturdan chiqasizmi? Yaratilayotgan fayl saqlanmaydi.",
                "Bekor qilib chiqish",
                "Davom ettirish",
                DialogKind.Warning);

            if (!confirmed)
            {
                return;
            }

            _isClosingAfterCancel = true;
            try
            {
                await _viewModel.CancelAndWaitAsync();
            }
            catch (Exception ex)
            {
                _logger.Warning("Yopishdan oldin jarayonni to'xtatishda xato.", ex);
            }

            _closeConfirmed = true;
            Close();
            return;
        }

        SaveWindowBounds();
    }

    // ---------- Oynaga tashlangan fayllar (ro'yxatdan tashqari joy) ----------

    private void OnWindowDragOver(object sender, DragEventArgs e)
    {
        e.Effects = DragDropEffects.None;
        if (ListBoxReorderBehavior.TryGetFiles(e.Data, out var files) &&
            _viewModel.DropFilesCommand.CanExecute(new FileDropRequest(files, -1)))
        {
            e.Effects = DragDropEffects.Copy;
            _dragLeaveTimer.Stop();
            _viewModel.IsFileDragOver = true;
        }

        e.Handled = true;
    }

    private void OnWindowDragLeave(object sender, DragEventArgs e)
    {
        _dragLeaveTimer.Stop();
        _dragLeaveTimer.Start();
    }

    private void OnWindowDrop(object sender, DragEventArgs e)
    {
        _dragLeaveTimer.Stop();
        _viewModel.IsFileDragOver = false;
        e.Handled = true;

        if (!ListBoxReorderBehavior.TryGetFiles(e.Data, out var files))
        {
            return;
        }

        var request = new FileDropRequest(files, -1);
        if (_viewModel.DropFilesCommand.CanExecute(request))
        {
            _viewModel.DropFilesCommand.Execute(request);
        }
    }
}
