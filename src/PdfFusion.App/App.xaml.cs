using System.Windows;
using System.Windows.Threading;
using Microsoft.Extensions.DependencyInjection;
using PdfFusion.App.Models;
using PdfFusion.App.Services;
using PdfFusion.App.ViewModels;
using PdfFusion.Core.Interfaces;
using PdfFusion.Core.Services;

namespace PdfFusion.App;

/// <summary>
/// Dastur kirish nuqtasi: logger, DI konteyner, global xato ishlovchilar, mavzu va asosiy oyna.
/// Dastur to'liq lokal ishlaydi: tarmoq so'rovlari va telemetriya yo'q.
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _services;
    private IAppLogger _logger = NullLogger.Instance;
    private int _isShowingError;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);

        _logger = new FileLogger(AppPaths.LogDirectory);
        RegisterGlobalExceptionHandlers();
        _logger.Info($"PDF Fusion ishga tushdi. Versiya: {typeof(App).Assembly.GetName().Version}, OS: {Environment.OSVersion}");

        _services = ConfigureServices(_logger);

        // Avvalgi seanslardan qolgan (masalan, kompyuter o'chib qolganda) vaqtinchalik fayllarni fon oqimida tozalash.
        var tempFiles = _services.GetRequiredService<ITempFileManager>();
        _ = Task.Run(() =>
        {
            try
            {
                var removed = tempFiles.CleanupStaleFiles();
                if (removed > 0)
                {
                    _logger.Info($"Eski vaqtinchalik fayllar tozalandi: {removed} ta.");
                }
            }
            catch (Exception ex)
            {
                _logger.Warning("Eski vaqtinchalik fayllarni tozalab bo'lmadi.", ex);
            }
        });

        var settings = _services.GetRequiredService<ISettingsService>().Load();
        var themeService = _services.GetRequiredService<IThemeService>();
        themeService.Apply(settings.Theme ?? themeService.GetSystemTheme());

        var window = _services.GetRequiredService<MainWindow>();
        MainWindow = window;
        window.SetStartupPaths(e.Args);
        window.Show();
    }

    protected override void OnSessionEnding(SessionEndingCancelEventArgs e)
    {
        CleanupTempFiles();
        base.OnSessionEnding(e);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        try
        {
            _services?.GetService<MainViewModel>()?.Dispose();
            CleanupTempFiles();
            _services?.Dispose();
            _logger.Info("PDF Fusion yopildi.");
        }
        finally
        {
            base.OnExit(e);
        }
    }

    private static ServiceProvider ConfigureServices(IAppLogger logger)
    {
        var services = new ServiceCollection();

        // Core (PDF/rasm bilan ishlash — UI'dan mustaqil)
        services.AddSingleton(logger);
        services.AddSingleton<ITempFileManager>(sp => new TempFileManager(AppPaths.TempJournalDirectory, sp.GetRequiredService<IAppLogger>()));
        services.AddSingleton<IFileInspector>(sp => new FileInspector(sp.GetRequiredService<IAppLogger>()));
        services.AddSingleton<IPdfMergeService>(sp => new PdfMergeService(sp.GetRequiredService<ITempFileManager>(), sp.GetRequiredService<IAppLogger>()));

        // UI xizmatlari
        services.AddSingleton<ISettingsService>(sp => new SettingsService(sp.GetRequiredService<IAppLogger>()));
        services.AddSingleton<IThemeService, ThemeService>();
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IShellService, ShellService>();

        // ViewModel va oynalar
        services.AddSingleton<MainViewModel>();
        services.AddSingleton<MainWindow>();

        return services.BuildServiceProvider(new ServiceProviderOptions { ValidateOnBuild = true, ValidateScopes = true });
    }

    private void CleanupTempFiles()
    {
        try
        {
            _services?.GetService<ITempFileManager>()?.CleanupAll();
        }
        catch (Exception ex)
        {
            _logger.Warning("Vaqtinchalik fayllarni tozalashda xato.", ex);
        }
    }

    private void RegisterGlobalExceptionHandlers()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;

        AppDomain.CurrentDomain.UnhandledException += (_, args) =>
            _logger.Error("Qayta ishlanmagan jiddiy xato (AppDomain).", args.ExceptionObject as Exception);

        TaskScheduler.UnobservedTaskException += (_, args) =>
        {
            _logger.Error("Kuzatilmagan fon vazifasi xatosi.", args.Exception);
            args.SetObserved();
        };
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        _logger.Error("Qayta ishlanmagan UI xatosi.", e.Exception);
        e.Handled = true;

        // Xato oynasi ko'rsatilayotganda yana xato bo'lsa — takroriy oynalar ochilmaydi.
        if (Interlocked.Exchange(ref _isShowingError, 1) != 0)
        {
            return;
        }

        try
        {
            var dialogs = _services?.GetService<IDialogService>();
            if (dialogs is not null)
            {
                dialogs.ShowMessage(ErrorMessages.GeneralTitle, ErrorMessages.Unexpected(), DialogKind.Error);
            }
            else
            {
                MessageBox.Show(ErrorMessages.Unexpected(), ErrorMessages.GeneralTitle, MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
        catch (Exception ex)
        {
            _logger.Error("Xato oynasini ko'rsatib bo'lmadi.", ex);
        }
        finally
        {
            Interlocked.Exchange(ref _isShowingError, 0);
        }
    }
}
