using System;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Animation;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Diagnostics;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Services.Audio;
using FluentFlyoutWPF.Services.Coordinators;
using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using FluentFlyoutWPF.Views.Controls;
using FluentFlyoutWPF.Views.Pages;
using FluentFlyoutWPF.Views.Windows;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Toolkit.Uwp.Notifications;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    #region Application Properties & Container Access

    private ServiceProvider? _services;
    private IMessenger? _messenger;
    private ISettingsService? _settingsService;

    public IServiceProvider? Services => _services;
    public ISettingsService? SettingsService => _settingsService;

    #endregion

    #region Application Lifecycle & Single Instance Bootstrapping

    protected override void OnStartup(StartupEventArgs e)
    {
        // ── Inicialización de bajo nivel y diagnóstico ──
        RenderOptions.ProcessRenderMode = System.Windows.Interop.RenderMode.Default; // Asegura aceleración por hardware

        DiagnosticSession.Initialize();
        MessageBoxCompatibilityHelper.EnsureRegistered();
        AppDomain.CurrentDomain.UnhandledException += OnUnhandledException;
        DispatcherUnhandledException += OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException += OnUnobservedTaskException;

        // ── Registro de activación de notificaciones ──
        ToastNotificationManagerCompat.OnActivated += Notifications.HandleNotificationActivation;

        // ── Configuración de servicios y carga de ajustes ──
        _services = ConfigureServices();
        var settingsService = _services.GetRequiredService<ISettingsService>();
        _settingsService = settingsService;

        // Adjuntar el target de memoria y desactivar salida verbose antes de cargar ajustes.
        _services.GetRequiredService<LoggingService>();
        settingsService.Load();
        LocalizationManager.ApplyLocalization(settingsService.Current);

        // ── Registro diferido de información del sistema ──
        Dispatcher.BeginInvoke(() =>
        {
            var sysInfoProvider = _services.GetRequiredService<SystemInfoProvider>();
            sysInfoProvider.LogStartupInfo();
        }, DispatcherPriority.Background);

        _services.GetRequiredService<Visualizer>(); // Inicialización temprana del visualizador

        base.OnStartup(e);

        // ── Actualización inicial de recursos de acento ──
        AccentResourceHelper.RefreshAccentResources(settingsService.Current);

        // ── Configuración del Messenger y suscripción a mensajes ──
        _messenger = _services.GetRequiredService<IMessenger>();
        _messenger.Register<UpdateAccentColorMessage>(this, static (recipient, _) =>
        {
            if (recipient is App app)
            {
                app.Dispatcher.InvokeAsync(() =>
                    AccentResourceHelper.RefreshAccentResources(app._settingsService!.Current));
            }
        });
        _messenger.Register<ThemeChangedMessage>(this, static (recipient, _) =>
        {
            if (recipient is App app)
            {
                app.Dispatcher.InvokeAsync(() =>
                    AccentResourceHelper.RefreshAccentResources(app._settingsService!.Current));
            }
        });

        // ── Inicio de coordinadores de cambios de configuración ──
        _services.GetRequiredService<SettingsChangeCoordinator>().Start();
        var trayControl = _services.GetRequiredService<TrayIconControl>();
        var trayCoordinator = _services.GetRequiredService<TrayIconCoordinator>();
        trayCoordinator.Attach(trayControl);

        // ── Inicialización de la ventana principal y del integrador del sistema ──
        var mainWindow = _services.GetRequiredService<MainWindow>();
        var mainViewModel = _services.GetRequiredService<MainWindowViewModel>();
        var runtime = _services.GetRequiredService<SystemIntegrationCoordinator>();
        runtime.Attach(mainWindow, mainViewModel);

        if (!runtime.Initialize())
        {
            mainWindow.Close();
            Shutdown();
            return;
        }

        MainWindow = mainWindow;
        MainWindow.Show();

        // ── Sesión de medición de rendimiento ──
        var performanceSession = _services.GetRequiredService<PerformanceMeasurementSession>();
        performanceSession.AttachPlayback(_services.GetRequiredService<IPlaybackService>());
        Dispatcher.BeginInvoke(
            performanceSession.MarkStartupStable,
            DispatcherPriority.ApplicationIdle);
    }

    protected override void OnExit(ExitEventArgs e)
    {
        // ── Limpieza de suscripciones y recursos ──
        AppDomain.CurrentDomain.UnhandledException -= OnUnhandledException;
        DispatcherUnhandledException -= OnDispatcherUnhandledException;
        TaskScheduler.UnobservedTaskException -= OnUnobservedTaskException;

        ToastNotificationManagerCompat.OnActivated -= Notifications.HandleNotificationActivation;
        _messenger?.UnregisterAll(this);

        // ── Descarga de logs y liberación del contenedor de servicios ──
        NLog.LogManager.Flush(TimeSpan.FromSeconds(2));
        _services?.Dispose();
        _services = null;
        _settingsService = null;
        NLog.LogManager.Shutdown();

        base.OnExit(e);
    }

    #endregion

    #region Global Exception Handlers & Crash Reporting

    private static void OnUnhandledException(object sender, UnhandledExceptionEventArgs args)
    {
        var ex = args.ExceptionObject as Exception;
        NLog.LogManager.GetCurrentClassLogger().Fatal(
            ex,
            "Unhandled AppDomain exception. IsTerminating={IsTerminating}, ThreadId={ThreadId}, ExceptionObject={ExceptionObject}",
            args.IsTerminating,
            Environment.CurrentManagedThreadId,
            args.ExceptionObject);
        NLog.LogManager.Flush();
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs args)
    {
        var ex = args.Exception;
        NLog.LogManager.GetCurrentClassLogger().Error(
            ex,
            "Unhandled Dispatcher UI exception. ThreadId={ThreadId}, HasShutdownStarted={HasShutdownStarted}",
            Environment.CurrentManagedThreadId,
            args.Dispatcher.HasShutdownStarted);

        // Si el modo desarrollador está activo y la excepción es una de prueba, se maneja silenciosamente.
        if (DeveloperModePolicy.IsAvailable &&
            DiagnosticTestException.IsContainedIn(ex) &&
            _settingsService?.Current.DeveloperModeEnabled == true)
        {
            args.Handled = true;
        }
    }

    private static void OnUnobservedTaskException(object? sender, UnobservedTaskExceptionEventArgs args)
    {
        NLog.LogManager.GetCurrentClassLogger().Error(
            args.Exception,
            "Unobserved Task exception. ThreadId={ThreadId}",
            Environment.CurrentManagedThreadId);
        args.SetObserved();
    }

    #endregion

    #region Dependency Injection Service Container Configuration

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        // ── Infraestructura y diagnóstico ──
        services.AddSingleton<MemoryLogService>();
        services.AddSingleton<PerformanceMeasurementSession>();
        services.AddSingleton<LoggingService>();
        services.AddSingleton<SystemInfoProvider>();
        services.AddSingleton<DiagnosticExportService>();
        services.AddSingleton<LogViewerController>();
        services.AddSingleton<Lazy<LogViewerController>>(sp =>
            new Lazy<LogViewerController>(sp.GetRequiredService<LogViewerController>));

        // ── Servicios de diálogo y shell ──
        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IFileDialogService, FileDialogService>();
        services.AddSingleton<IFolderPickerService, FolderPickerService>();
        services.AddSingleton<ISystemShellService, SystemShellService>();
        services.AddSingleton<IAcrylicSupportService, AcrylicSupportService>();
        services.AddSingleton<IMonitorService, MonitorService>();
        services.AddSingleton<IWindowManager, WindowManager>();
        services.AddSingleton<IAppNavigationService, AppNavigationService>();
        services.AddSingleton<IAppShellService, AppShellService>();
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IUiDispatcher, WpfUiDispatcher>();
        services.AddSingleton<IUiScheduler, UiScheduler>();
        services.AddSingleton<IAsyncTaskRunner, AsyncTaskRunner>();
        services.AddSingleton<ILocalizationChangeService, LocalizationChangeService>();
        services.AddSingleton<IFlyoutAnimationService, FlyoutAnimationService>();
        services.AddSingleton<IMessenger, WeakReferenceMessenger>();
        services.AddSingleton<IThemeService, ThemeManager>();
        services.AddSingleton(TimeProvider.System);

        // ── Servicios de audio y reproducción ──
        services.AddSingleton<ITrackAudioAnalysisService, TrackAudioAnalysisService>();
        services.AddSingleton<AudioDeviceMonitor>();
        services.AddSingleton<AppVolumeService>();
        services.AddSingleton<AudioEffectsService>();
        services.AddSingleton<LibraryService>();
        services.AddSingleton<ILibraryService>(sp => sp.GetRequiredService<LibraryService>());
        services.AddSingleton<MusicPlayerService>();
        services.AddSingleton<Lazy<IPlaybackService>>(sp =>
            new Lazy<IPlaybackService>(sp.GetRequiredService<IPlaybackService>));
        services.AddSingleton<IPlaybackService>(sp => sp.GetRequiredService<MusicPlayerService>());
        services.AddSingleton<ExternalMediaService>();
        services.AddSingleton<IExternalMediaService>(sp =>
            sp.GetRequiredService<ExternalMediaService>());
        services.AddSingleton<IPlaybackSourceResolver, PlaybackSourceResolverService>();
        services.AddSingleton<IExternalPlaybackCatalog, ExternalPlaybackCatalog>();
        services.AddSingleton<MediaArtworkService>();
        services.AddSingleton<IMediaArtworkService>(sp =>
            sp.GetRequiredService<MediaArtworkService>());
        services.AddSingleton<IMediaArtworkAnalysisService>(sp =>
            sp.GetRequiredService<MediaArtworkService>());
        services.AddSingleton<ILyricsContentService, LyricsService>();
        services.AddSingleton<PlaybackAccentColorService>();
        services.AddSingleton<SmtcService>();
        services.AddSingleton<HotKeyService>();
        services.AddSingleton<AudioSpectrumService>();
        services.AddSingleton<IAudioSpectrumSource>(sp =>
            sp.GetRequiredService<AudioSpectrumService>());
        services.AddSingleton<IAlchemyFrameScheduler, AlchemyFrameScheduler>();
        services.AddSingleton<Visualizer>();
        services.AddSingleton<IAudioVisualizerSource>(sp =>
            sp.GetRequiredService<Visualizer>());

        // ── Modelos de presentación y dominio ──
        services.AddSingleton<MainWindowModel>();
        services.AddSingleton<SettingsWindowModel>();
        services.AddSingleton<HomePageModel>();
        services.AddSingleton<LibraryPageModel>();
        services.AddSingleton<ExternalHomePageModel>();
        services.AddSingleton<AdvancedPageModel>();
        services.AddSingleton<LockKeysPageModel>();
        services.AddSingleton<MediaFlyoutPageModel>();
        services.AddSingleton<NextUpPageModel>();
        services.AddSingleton<SystemPageModel>();
        services.AddSingleton<TaskbarVisualizerPageModel>();
        services.AddSingleton<TaskbarWidgetPageModel>();
        services.AddSingleton<LyricsControlModel>();
        services.AddSingleton<PlaylistControlModel>();
        services.AddSingleton<NextUpWindowModel>();
        services.AddSingleton<EditTrackWindowModel>();
        services.AddSingleton<AudioEffectsSettingsWindowModel>();
        services.AddSingleton<LockWindowModel>();
        services.AddSingleton<LogViewerWindowModel>();
        services.AddSingleton<ManageLibraryWindowModel>();
        services.AddSingleton<TaskbarWindowModel>();
        services.AddSingleton<ColorPickerControlModel>();
        services.AddSingleton<LibraryAppearanceControlModel>();
        services.AddSingleton<LibrarySongsControlModel>();
        services.AddSingleton<LibraryCardsControlModel>();
        services.AddSingleton<TrayIconControlModel>();
        services.AddScoped<TaskbarVisualizerControlModel>();
        services.AddScoped<TaskbarWidgetControlModel>();

        // ── Coordinadores y flujos de trabajo ──
        services.AddSingleton<TaskbarIntegrationCoordinator>();
        services.AddSingleton<TrayIconCoordinator>();
        services.AddSingleton<NextUpCoordinator>();
        services.AddSingleton<LockKeyFlyoutCoordinator>();
        services.AddSingleton<MediaFlyoutCoordinator>();
        services.AddSingleton<PlaybackTimelineCoordinator>();
        services.AddSingleton<PlaybackSessionCoordinator>();
        services.AddSingleton<SystemIntegrationCoordinator>();
        services.AddSingleton<SettingsChangeCoordinator>();

        // ── ViewModels: Ventanas ──
        services.AddSingleton<MainWindowViewModel>();
        services.AddScoped<SettingsWindowViewModel>();
        services.AddScoped<AudioEffectsSettingsWindowViewModel>();
        services.AddScoped<ManageLibraryWindowViewModel>();
        services.AddScoped<TaskbarWidgetControlViewModel>();
        services.AddScoped<TaskbarWindowViewModel>();
        services.AddScoped<LockWindowViewModel>();
        services.AddScoped<NextUpWindowViewModel>();
        services.AddScoped<LogViewerWindowViewModel>();

        // ── ViewModels: Páginas ──
        services.AddSingleton<LibraryPageViewModel>();
        services.AddSingleton<HomePageViewModel>();
        services.AddScoped<AdvancedPageViewModel>();
        services.AddScoped<ExternalHomePageViewModel>();
        services.AddScoped<LockKeysPageViewModel>();
        services.AddScoped<MediaFlyoutPageViewModel>();
        services.AddScoped<NextUpPageViewModel>();
        services.AddScoped<SystemPageViewModel>();
        services.AddScoped<TaskbarVisualizerPageViewModel>();
        services.AddScoped<TaskbarWidgetPageViewModel>();

        // ── ViewModels: Controles ──
        services.AddSingleton<PlaylistControlViewModel>();
        services.AddSingleton<LyricsControlViewModel>();
        services.AddSingleton<TrayIconControlViewModel>();
        services.AddScoped<TaskbarVisualizerControlViewModel>();
        services.AddScoped<ColorPickerControlViewModel>();
        services.AddScoped<LibraryAppearanceControlViewModel>();
        services.AddScoped<LibrarySongsControlViewModel>();
        services.AddScoped<LibraryCardsControlViewModel>();

        // ── ViewModels: Compartidos ──
        services.AddSingleton<NowPlayingViewModel>();
        services.AddSingleton<IPlaybackPresentationRefresher>(sp =>
            sp.GetRequiredService<NowPlayingViewModel>());

        // ── Vistas y ventanas ──
        services.AddSingleton<MainWindow>();
        services.AddSingleton<TrayIconControl>();
        services.AddScoped(serviceProvider =>
        {
            var window = new SettingsWindow(
                serviceProvider.GetRequiredService<SettingsWindowViewModel>());
            window.RootNavigation.SetServiceProvider(serviceProvider);
            return window;
        });
        services.AddScoped<ManageLibraryWindow>();
        services.AddScoped<TaskbarWindow>();
        services.AddScoped<AudioEffectsSettingsWindow>();
        services.AddScoped<LockWindow>();
        services.AddScoped<NextUpWindow>();
        services.AddScoped<LogViewerWindow>();
        services.AddScoped<HomePage>();
        services.AddScoped<ExternalHomePage>();
        services.AddScoped<LibraryPage>();
        services.AddScoped<AdvancedPage>();
        services.AddScoped<LockKeysPage>();
        services.AddScoped<MediaFlyoutPage>();
        services.AddScoped<NextUpPage>();
        services.AddScoped<SystemPage>();
        services.AddScoped<TaskbarVisualizerPage>();
        services.AddScoped<TaskbarWidgetPage>();

        return services.BuildServiceProvider(new ServiceProviderOptions
        {
            ValidateOnBuild = true,
            ValidateScopes = true
        });
    }

    #endregion
}
