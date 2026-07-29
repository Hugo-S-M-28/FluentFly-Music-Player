using FluentFlyout.Classes;
using FluentFlyout.Windows;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Classes.Messages;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Classes.Coordinators;
using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Windows;
using FluentFlyoutWPF.Pages;
using Microsoft.Toolkit.Uwp.Notifications;
using Microsoft.Extensions.DependencyInjection;
using CommunityToolkit.Mvvm.Messaging;
using System;
using System.Windows;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF;

/// <summary>
/// Interaction logic for App.xaml
/// </summary>
public partial class App : Application
{
    private ServiceProvider? _services;
    private IMessenger? _messenger;
    private ISettingsService? _settingsService;

    protected override void OnStartup(StartupEventArgs e)
    {
        // log unhandled exceptions before crashing
        AppDomain.CurrentDomain.UnhandledException += (sender, args) =>
        {
            NLog.LogManager.GetCurrentClassLogger().Error(args.ExceptionObject as Exception, "Unhandled exception occurred");
            NLog.LogManager.Flush(); // Ensure logs are written before application dies
        };

        // Register toast notification activation
        ToastNotificationManagerCompat.OnActivated += Notifications.HandleNotificationActivation;
        
        _services = ConfigureServices();
        var settingsService = _services.GetRequiredService<ISettingsService>();
        _settingsService = settingsService;
        settingsService.Load();
        LocalizationManager.ApplyLocalization(settingsService.Current);
        
        base.OnStartup(e);

        AccentResourceHelper.RefreshAccentResources(settingsService.Current);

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

        _services.GetRequiredService<SettingsChangeCoordinator>().Start();
        MainWindow = _services.GetRequiredService<MainWindow>();
        MainWindow.Show();
    }

    protected override void OnExit(ExitEventArgs e)
    {
        ToastNotificationManagerCompat.OnActivated -= Notifications.HandleNotificationActivation;
        _messenger?.UnregisterAll(this);
        _services?.Dispose();
        _services = null;
        _settingsService = null;
        NLog.LogManager.Shutdown();
        base.OnExit(e);
    }

    private static ServiceProvider ConfigureServices()
    {
        var services = new ServiceCollection();

        services.AddSingleton<IDialogService, DialogService>();
        services.AddSingleton<IFileDialogService, FileDialogService>();
        services.AddSingleton<IFolderPickerService, FolderPickerService>();
        services.AddSingleton<ISystemShellService, SystemShellService>();
        services.AddSingleton<IMonitorService, MonitorService>();
        services.AddSingleton<AudioDeviceMonitor>();
        services.AddSingleton<AppVolumeService>();
        services.AddSingleton<EqualizerService>();
        services.AddSingleton<LibraryManager>();
        services.AddSingleton<MusicPlayerService>();
        services.AddSingleton<Lazy<IPlaybackService>>(sp =>
            new Lazy<IPlaybackService>(sp.GetRequiredService<IPlaybackService>));
        services.AddSingleton<ILibraryService, LibraryService>();
        services.AddSingleton<IPlaybackService, PlaybackService>();
        services.AddSingleton<IWindowManager, WindowManager>();
        services.AddSingleton<IWindowService, WindowService>();
        services.AddSingleton<IAppShellService, AppShellService>();
        services.AddSingleton<FluentFlyoutWPF.Classes.ExternalMediaService>();
        services.AddSingleton<IExternalMediaService>(sp =>
            sp.GetRequiredService<FluentFlyoutWPF.Classes.ExternalMediaService>());
        services.AddSingleton<ISettingsService, SettingsService>();
        services.AddSingleton<IPlaybackSourceResolver, PlaybackSourceResolverService>();
        services.AddSingleton<IExternalPlaybackCatalog, ExternalPlaybackCatalog>();
        services.AddSingleton<IUiDispatcher, WpfUiDispatcher>();
        services.AddSingleton<IFlyoutAnimationService, FlyoutAnimationService>();
        services.AddSingleton<IMessenger, WeakReferenceMessenger>();
        services.AddSingleton<IThemeService, ThemeManager>();
        services.AddSingleton<PlaybackAccentColorService>();
        services.AddSingleton<SmtcService>();
        services.AddSingleton<HotKeyService>();
        services.AddSingleton(TimeProvider.System);
        services.AddSingleton<FluentFlyoutWPF.Classes.Visualizer>();
        services.AddSingleton<HomePageModel>();
        services.AddSingleton<LibraryPageModel>();
        services.AddSingleton<ExternalHomePageModel>();
        services.AddSingleton<PlaylistControlModel>();
        services.AddSingleton<NextUpWindowModel>();
        services.AddScoped<TaskbarWidgetControlModel>();
        services.AddSingleton<TaskbarIntegrationCoordinator>();
        services.AddSingleton<TrayIconCoordinator>();
        services.AddSingleton<NextUpCoordinator>();
        services.AddSingleton<LockKeyFlyoutCoordinator>();
        services.AddSingleton<MediaFlyoutCoordinator>();
        services.AddSingleton<PlaybackTimelineCoordinator>();
        services.AddSingleton<PlaybackSessionCoordinator>();
        services.AddSingleton<SystemIntegrationCoordinator>();
        services.AddSingleton<SettingsChangeCoordinator>();

        // ViewModels - WindowsViewsModels
        services.AddSingleton<MainWindowViewModel>();
        services.AddScoped<SettingsWindowViewModel, SettingsShellViewModel>();
        services.AddScoped<SettingsShellViewModel>(sp => (SettingsShellViewModel)sp.GetRequiredService<SettingsWindowViewModel>());

        services.AddScoped<EqualizerWindowViewModel, EqualizerViewModel>();
        services.AddScoped<EqualizerViewModel>(sp => (EqualizerViewModel)sp.GetRequiredService<EqualizerWindowViewModel>());

        services.AddScoped<ManageLibraryWindowViewModel, ManageLibraryViewModel>();
        services.AddScoped<ManageLibraryViewModel>(sp => (ManageLibraryViewModel)sp.GetRequiredService<ManageLibraryWindowViewModel>());

        services.AddScoped<TaskbarWidgetControlViewModel>();
        services.AddScoped<TaskbarWindowViewModel>();

        services.AddScoped<LockWindowViewModel>();
        services.AddScoped<NextUpWindowViewModel>();

        // ViewModels - PagesViewsModels
        services.AddSingleton<LibraryPageViewModel, LibraryViewModel>();
        services.AddSingleton<LibraryViewModel>(sp => (LibraryViewModel)sp.GetRequiredService<LibraryPageViewModel>());

        services.AddSingleton<HomePageViewModel>();
        services.AddScoped<AdvancedPageViewModel>();
        services.AddScoped<ExternalHomePageViewModel>();
        services.AddScoped<LockKeysPageViewModel>();
        services.AddScoped<MediaFlyoutPageViewModel>();
        services.AddScoped<NextUpPageViewModel>();
        services.AddScoped<SystemPageViewModel>();
        services.AddScoped<TaskbarVisualizerPageViewModel>();
        services.AddScoped<TaskbarWidgetPageViewModel>();

        // ViewModels - ControlsViewsModels
        services.AddSingleton<PlaylistControlViewModel, PlaylistViewModel>();
        services.AddSingleton<PlaylistViewModel>(sp => (PlaylistViewModel)sp.GetRequiredService<PlaylistControlViewModel>());

        services.AddScoped<TaskbarVisualizerControlViewModel, TaskbarVisualizerViewModel>();
        services.AddScoped<TaskbarVisualizerViewModel>(sp => (TaskbarVisualizerViewModel)sp.GetRequiredService<TaskbarVisualizerControlViewModel>());

        services.AddScoped<ColorPickerControlViewModel>();

        // Shared ViewModels
        services.AddSingleton<NowPlayingViewModel>();

        // Views
        services.AddSingleton<MainWindow>();
        services.AddScoped(serviceProvider =>
        {
            var window = new SettingsWindow(
                serviceProvider.GetRequiredService<SettingsWindowViewModel>());
            window.RootNavigation.SetServiceProvider(serviceProvider);
            return window;
        });
        services.AddScoped<ManageLibraryWindow>();
        services.AddScoped<TaskbarWindow>();
        services.AddScoped<EqualizerWindow>();
        services.AddScoped<LockWindow>();
        services.AddScoped<NextUpWindow>();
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
}
