using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using Microsoft.Win32;
using System.Diagnostics;
using System.Reflection;
using System.Windows;
using static FluentFlyoutWPF.Helpers.Native.NativeMethods;

namespace FluentFlyoutWPF.Services.Coordinators;

public sealed class SystemIntegrationCoordinator : IDisposable
{
    #region Coordinator Dependencies, State & Initialization Lifecycle

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly IWindowManager _windowManager;
    private readonly ISettingsService _settingsService;
    private readonly IExternalMediaService _externalMediaService;
    private readonly IPlaybackService _playbackService;
    private readonly ILibraryService _libraryService;
    private readonly TaskbarIntegrationCoordinator _taskbarCoordinator;
    private readonly NextUpCoordinator _nextUpCoordinator;
    private readonly LockKeyFlyoutCoordinator _lockKeyFlyoutCoordinator;
    private readonly MediaFlyoutCoordinator _mediaFlyoutCoordinator;
    private readonly PlaybackTimelineCoordinator _timelineCoordinator;
    private readonly PlaybackSessionCoordinator _playbackSessionCoordinator;
    private readonly SystemHookService _systemHookService = new();
    private readonly TrayIconCoordinator _trayIconCoordinator;
    private readonly IMessenger _messenger;
    private readonly IThemeService _themeService;
    private readonly SmtcService _smtcService;
    private readonly HotKeyService _hotKeyService;
    private readonly IFlyoutAnimationService _animationService;
    private readonly IAsyncTaskRunner _asyncTaskRunner;
    private readonly CancellationTokenSource _settingsListenerCts = new();
    private Mutex? _singleInstanceMutex;
    private IMainWindowHost? _host;
    private MainWindowViewModel? _viewModel;
    private bool _disposed;

    public SystemIntegrationCoordinator(
        IWindowManager windowManager,
        ISettingsService settingsService,
        IExternalMediaService externalMediaService,
        IPlaybackService playbackService,
        ILibraryService libraryService,
        TaskbarIntegrationCoordinator taskbarCoordinator,
        NextUpCoordinator nextUpCoordinator,
        LockKeyFlyoutCoordinator lockKeyFlyoutCoordinator,
        MediaFlyoutCoordinator mediaFlyoutCoordinator,
        PlaybackTimelineCoordinator timelineCoordinator,
        PlaybackSessionCoordinator playbackSessionCoordinator,
        TrayIconCoordinator trayIconCoordinator,
        IMessenger messenger,
        IThemeService themeService,
        SmtcService smtcService,
        HotKeyService hotKeyService,
        IFlyoutAnimationService animationService,
        IAsyncTaskRunner asyncTaskRunner)
    {
        _windowManager = windowManager;
        _settingsService = settingsService;
        _externalMediaService = externalMediaService;
        _playbackService = playbackService;
        _libraryService = libraryService;
        _taskbarCoordinator = taskbarCoordinator;
        _nextUpCoordinator = nextUpCoordinator;
        _lockKeyFlyoutCoordinator = lockKeyFlyoutCoordinator;
        _mediaFlyoutCoordinator = mediaFlyoutCoordinator;
        _timelineCoordinator = timelineCoordinator;
        _playbackSessionCoordinator = playbackSessionCoordinator;
        _trayIconCoordinator = trayIconCoordinator;
        _messenger = messenger;
        _themeService = themeService;
        _smtcService = smtcService;
        _hotKeyService = hotKeyService;
        _animationService = animationService;
        _asyncTaskRunner = asyncTaskRunner;
    }

    #endregion

    #region Host Window Attachment & Sub-Coordinator Wiring

    public void Attach(MainWindow window, MainWindowViewModel viewModel)
    {
        _viewModel = viewModel;
        _host = new MainWindowHost(
            window,
            _settingsService.Current,
            viewModel.NotifyAccentColorChanged,
            viewModel.NowPlaying.UpdateForegrounds,
            _animationService,
            _systemHookService,
            _trayIconCoordinator);
        _taskbarCoordinator.AttachAccentSink(ApplyAccentColor);
        _nextUpCoordinator.AttachMediaFlyoutVisibility(() => _host?.IsVisible == true);
        _timelineCoordinator.Attach(viewModel, () => _host?.IsVisible == true);
        _playbackSessionCoordinator.Attach(_host, viewModel, ApplyAccentColor);
        _mediaFlyoutCoordinator.Attach(
            _host,
            viewModel,
            _playbackSessionCoordinator.RefreshMediaStateAsync,
            _timelineCoordinator.SetPlaybackState);

        _host.Loaded += OnMainWindowLoaded;
        _host.PointerEntered += OnMainWindowPointerEntered;
        _host.Closed += OnMainWindowClosed;
        _host.TrayLeftClicked += OnTrayLeftClicked;
    }

    #endregion

    #region Flyout Display Commands & System Media Control Facade

    public bool Initialize()
    {
        if (_host is null || _viewModel is null)
        {
            throw new InvalidOperationException("Attach must be called before initialization.");
        }

        _singleInstanceMutex = new Mutex(true, "FluentFlyout");
        if (!_singleInstanceMutex.WaitOne(TimeSpan.Zero, true))
        {
            SignalExistingInstance();
            return false;
        }

        StartSettingsSignalListener();
        EnsureStartupRegistration();
        _playbackSessionCoordinator.Initialize();
        _hotKeyService.HotKeyPressed += OnHotKeyPressed;

        _systemHookService.MediaOrVolumeCommandReceived += OnMediaOrVolumeCommandReceived;
        _systemHookService.ExplorerRestarted += OnExplorerRestarted;
        _systemHookService.ThemeChanged += OnThemeChanged;
        _host.InitializePlatformHooks();

        RegisterMessages();
        InitializeApplicationState();
        return true;
    }

    public bool TryShowMediaFlyoutDebounced() =>
        _mediaFlyoutCoordinator.TryShowDebounced();

    public Task ShowMediaFlyoutAsync(bool toggleMode = false, bool forceShow = false) =>
        _mediaFlyoutCoordinator.ShowAsync(toggleMode, forceShow);

    public Task RefreshMediaStateAsync() =>
        _playbackSessionCoordinator.RefreshMediaStateAsync();

    public void UpdateTaskbar() => _taskbarCoordinator.UpdateTaskbar();

    public void RecreateTaskbarWindow() => _taskbarCoordinator.RecreateTaskbarWindow();

    public void UpdateTimeline(TimeSpan position) =>
        _timelineCoordinator.UpdateTimeline(position);

    public void SetPlaybackState(
        global::Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus? status) =>
        _timelineCoordinator.SetPlaybackState(status);

    public async Task OnWindowLoadedAsync()
    {
        if (_host is null)
        {
            return;
        }

        _themeService.ApplyTheme(_settingsService.Current.AppTheme);
        if (_viewModel is not null)
        {
            ApplyAccentColor(_viewModel.RefreshDominantAccent(), true);
        }
        _taskbarCoordinator.Initialize();

        try
        {
            _smtcService.Initialize(_host.Handle);
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to initialize SMTC.");
        }

        await RecreateTrayIconAsync();
    }

    public void HandleTrayLeftClick()
    {
        if (_settingsService.Current.NIconLeftClick == 0)
        {
            _windowManager.ShowSettings();
        }
        else if (_settingsService.Current.NIconLeftClick == 1)
        {
            _ = _mediaFlyoutCoordinator.ShowAsync();
        }
    }

    public bool IsAcrylicWindowEnabled =>
        _settingsService.Current.MediaFlyoutAcrylicWindowEnabled;

    public void ShutdownApplication()
    {
        Dispose();
        Application.Current.Shutdown();
    }

    #endregion

    #region Messenger Event Subscriptions & Global State Relays

    private void RegisterMessages()
    {
        _messenger.Register<ShowMediaFlyoutMessage>(this, static (recipient, message) =>
        {
            var coordinator = (SystemIntegrationCoordinator)recipient;
            coordinator.Dispatch(() => _ = coordinator.ShowMediaFlyoutAsync(
                message.ToggleMode,
                message.ForceShow));
        });
        _messenger.Register<RecreateTaskbarWindowMessage>(this, static (recipient, _) =>
        {
            var coordinator = (SystemIntegrationCoordinator)recipient;
            coordinator.Dispatch(coordinator.RecreateTaskbarWindow);
        });
        _messenger.Register<RecreateTrayIconMessage>(this, static (recipient, message) =>
        {
            var coordinator = (SystemIntegrationCoordinator)recipient;
            coordinator.Dispatch(() => _ = coordinator.RecreateTrayIconAsync());
        });
        _messenger.Register<RequestApplicationShutdownMessage>(this, static (recipient, _) =>
        {
            var coordinator = (SystemIntegrationCoordinator)recipient;
            coordinator.Dispatch(coordinator.ShutdownApplication);
        });
        _messenger.Register<UpdateTaskbarMessage>(this, static (recipient, _) =>
        {
            var coordinator = (SystemIntegrationCoordinator)recipient;
            coordinator.Dispatch(coordinator.UpdateTaskbar);
        });
        _messenger.Register<TrayIconStateMessage>(this, static (recipient, message) =>
        {
            var coordinator = (SystemIntegrationCoordinator)recipient;
            coordinator.Dispatch(() => _ = coordinator.RecreateTrayIconAsync());
        });
        _messenger.Register<UpdateAccentColorMessage>(this, static (recipient, _) =>
        {
            var coordinator = (SystemIntegrationCoordinator)recipient;
            coordinator.Dispatch(() =>
            {
                if (coordinator._host is not null && coordinator._viewModel is not null)
                {
                    coordinator.ApplyAccentColor(
                        coordinator._viewModel.GetSavedAccentBrush(),
                        false);
                }
            });
        });
    }

    private void InitializeApplicationState()
    {
        if (_host is null || _viewModel is null)
        {
            return;
        }

        _viewModel.ApplyLocalization();
        string previousVersion = _settingsService.Current.LastKnownVersion;
        if (string.IsNullOrEmpty(previousVersion))
        {
            _windowManager.ShowSettings();
        }

        Version? assemblyVersion = Assembly.GetExecutingAssembly().GetName().Version;
        _settingsService.Current.LastKnownVersion = assemblyVersion is not null
            ? $"v{assemblyVersion.Major}.{assemblyVersion.Minor}.{assemblyVersion.Build}"
            : "debug";
        _viewModel.ShowFirstOrUpdateNotification(
            previousVersion,
            _settingsService.Current.LastKnownVersion);
        _ = _viewModel.CheckForUpdatesOnStartupAsync();
        ApplyAccentColor(_viewModel.GetSavedAccentBrush(), false);
    }

    private void ApplyAccentColor(SolidColorBrush? brush, bool notifyOthers) =>
        _host?.ApplyAccentColor(brush, notifyOthers);

    #endregion

    #region Window Event Handlers & Tray Interaction

    private void OnMainWindowLoaded(object? sender, EventArgs e)
    {
        if (_host is null)
        {
            return;
        }

        _host.Hide();
        _asyncTaskRunner.Run(
            _ => OnWindowLoadedAsync(),
            CancellationToken.None,
            nameof(OnWindowLoadedAsync));
    }

    private void OnMainWindowPointerEntered(object? sender, EventArgs e) =>
        TryShowMediaFlyoutDebounced();

    private void OnTrayLeftClicked(object? sender, EventArgs e) =>
        HandleTrayLeftClick();

    private void OnMainWindowClosed(object? sender, EventArgs e) => Dispose();

    #endregion

    #region Windows Shell Startup & Single-Instance IPC Listener

    private void EnsureStartupRegistration()
    {
        if (!_settingsService.Current.Startup)
        {
            return;
        }

        using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
            @"SOFTWARE\Microsoft\Windows\CurrentVersion\Run",
            writable: true);
        if (Environment.ProcessPath is { } executablePath)
        {
            key?.SetValue("FluentFlyout", executablePath);
        }
    }

    private void StartSettingsSignalListener()
    {
        _ = Task.Run(() =>
        {
            try
            {
                using var settingsEvent = new EventWaitHandle(
                    false,
                    EventResetMode.AutoReset,
                    "FluentFlyout_OpenSettings");
                WaitHandle[] handles = [settingsEvent, _settingsListenerCts.Token.WaitHandle];
                while (!_settingsListenerCts.IsCancellationRequested)
                {
                    if (WaitHandle.WaitAny(handles, 100) == 0)
                    {
                        Dispatch(() => _windowManager.ShowSettings());
                    }
                }
            }
            catch (OperationCanceledException)
            {
                // Normal shutdown.
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Settings event listener failed.");
            }
        }, _settingsListenerCts.Token);
    }

    private static void SignalExistingInstance()
    {
        _ = Task.Run(() =>
        {
            try
            {
                using var settingsEvent = new EventWaitHandle(
                    false,
                    EventResetMode.AutoReset,
                    "FluentFlyout_OpenSettings");
                settingsEvent.Set();
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to signal the existing instance.");
            }
        });
    }

    #endregion

    #region Global Hotkeys & Hardware Media Key Processing

    private void OnHotKeyPressed(object? sender, HotKeyEventArgs e) =>
        _asyncTaskRunner.Run(
            _ => HandleHotKeyAsync(e),
            CancellationToken.None,
            nameof(HandleHotKeyAsync));

    private async Task HandleHotKeyAsync(HotKeyEventArgs e)
    {
        bool mediaKey = e.VkCode is 0xB0 or 0xB1 or 0xB2 or 0xB3;
        bool volumeKey = e.VkCode is 0xAD or 0xAE or 0xAF;
        if (e.IsKeyDown &&
            (mediaKey ||
             (!_settingsService.Current.MediaFlyoutVolumeKeysExcluded && volumeKey)))
        {
            _mediaFlyoutCoordinator.TryShowDebounced();
        }

        await _lockKeyFlyoutCoordinator.HandleHotKeyAsync(e.VkCode, e.IsKeyDown);
    }

    private void OnMediaOrVolumeCommandReceived(object? sender, bool isVolume)
    {
        if (!isVolume || !_settingsService.Current.MediaFlyoutVolumeKeysExcluded)
        {
            _mediaFlyoutCoordinator.TryShowDebounced();
        }
    }

    #endregion

    #region Windows Explorer Restart & System Hook Resiliency

    private void OnThemeChanged(object? sender, EventArgs e) =>
        _themeService.RefreshTaskbarWidget();

    private void OnExplorerRestarted(object? sender, EventArgs e)
    {
        _taskbarCoordinator.SetExplorerRestarting(true);
        Dispatch(async () =>
        {
            if (await WaitForExplorerReadyAsync())
            {
                _taskbarCoordinator.SetExplorerRestarting(false);
                await RecreateTrayIconAsync();
            }
        });
    }

    private static async Task<bool> WaitForExplorerReadyAsync(int timeoutMs = 60000)
    {
        var stopwatch = Stopwatch.StartNew();
        while (stopwatch.ElapsedMilliseconds < timeoutMs)
        {
            IntPtr taskbar = FindWindow("Shell_TrayWnd", null);
            if (taskbar != IntPtr.Zero &&
                GetWindowRect(taskbar, out NativeMethods.RECT rect) &&
                rect.Right > rect.Left &&
                rect.Bottom > rect.Top)
            {
                return true;
            }
            await Task.Delay(200);
        }
        return false;
    }

    private Task RecreateTrayIconAsync(int maxAttempts = 3, int delayMs = 500) =>
        _host is null
            ? Task.CompletedTask
            : _host.RecreateTrayIconAsync(maxAttempts, delayMs);

    #endregion

    #region UI Thread Dispatching Helpers

    private void Dispatch(Action action)
    {
        if (_host is null)
        {
            return;
        }
        _host.Invoke(action);
    }

    private void Dispatch(Func<Task> action)
    {
        if (_host is null)
        {
            return;
        }
        _host.InvokeAsync(action);
    }

    #endregion

    #region Resource Cleanup & Coordinator Teardown

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }
        _disposed = true;

        _settingsListenerCts.Cancel();
        if (_host is not null)
        {
            _host.Loaded -= OnMainWindowLoaded;
            _host.PointerEntered -= OnMainWindowPointerEntered;
            _host.Closed -= OnMainWindowClosed;
            _host.TrayLeftClicked -= OnTrayLeftClicked;
            _host.Dispose();
        }
        _hotKeyService.HotKeyPressed -= OnHotKeyPressed;
        _systemHookService.MediaOrVolumeCommandReceived -= OnMediaOrVolumeCommandReceived;
        _systemHookService.ExplorerRestarted -= OnExplorerRestarted;
        _systemHookService.ThemeChanged -= OnThemeChanged;
        _systemHookService.Dispose();
        _messenger.UnregisterAll(this);

        _playbackSessionCoordinator.Dispose();
        _timelineCoordinator.Dispose();
        _mediaFlyoutCoordinator.Dispose();
        _lockKeyFlyoutCoordinator.Dispose();
        _nextUpCoordinator.Dispose();
        _taskbarCoordinator.Dispose();
        _externalMediaService.Stop();
        (_playbackService as IDisposable)?.Dispose();
        (_libraryService as IDisposable)?.Dispose();
        _singleInstanceMutex?.Dispose();
        _singleInstanceMutex = null;
        _host = null;
        _viewModel?.Dispose();
        _viewModel = null;
        NLog.LogManager.Shutdown();
    }
    #endregion
}
