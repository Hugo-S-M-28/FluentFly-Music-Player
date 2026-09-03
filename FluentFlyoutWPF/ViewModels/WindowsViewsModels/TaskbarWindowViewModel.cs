using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using Windows.Media.Control;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.ViewModels.WindowsViewsModels;

public sealed record TaskbarPlaybackVisualEventArgs(
    BitmapImage? Icon,
    bool TrackChanged);

public sealed partial class TaskbarWindowViewModel : ObservableObject, IDisposable
{
    private readonly ISettingsService _settingsService;
    private readonly IMonitorService _monitorService;
    private readonly TimeProvider _timeProvider;
    private readonly IMessenger _messenger;
    private readonly IPlaybackSourceResolver? _playbackSourceResolver;
    private readonly IPlaybackService? _playbackService;
    private readonly IDisposable? _progressWork;
    private readonly object _autoHideSync = new();
    private CancellationTokenSource? _positionPollingCts;
    private CancellationTokenSource? _autoHideCts;
    private bool _isDisposed;

    public TaskbarWidgetControlViewModel Widget { get; }
    public TaskbarVisualizerControlViewModel Visualizer { get; }
    #region Taskbar View Properties & Observable Settings Bindings

    public UserSettings Settings => _settingsService.Current;

    [ObservableProperty]
    private ImageSource? backdropImage;

    [ObservableProperty]
    private double progressRatio;

    [ObservableProperty]
    private Visibility progressVisibility = Visibility.Collapsed;

    [ObservableProperty]
    private Brush progressForeground = ThemeResourceHelper.GetSecondaryTextSolidBrush();

    public bool TaskbarWidgetEnabled => Settings.TaskbarWidgetEnabled;
    public bool TaskbarWidgetPadding => Settings.TaskbarWidgetPadding;
    public int TaskbarWidgetManualPadding => Settings.TaskbarWidgetManualPadding;
    public int TaskbarWidgetPosition => Settings.TaskbarWidgetPosition;
    public int TaskbarWidgetSelectedMonitor => Settings.TaskbarWidgetSelectedMonitor;
    public bool TaskbarVisualizerEnabled => Settings.TaskbarVisualizerEnabled;
    public int TaskbarVisualizerPosition => Settings.TaskbarVisualizerPosition;

    public string SelectedMonitorDeviceId =>
        _monitorService.GetSelectedMonitor(TaskbarWidgetSelectedMonitor).deviceId;
    public int MonitorCount => _monitorService.GetMonitors().Count;
    [ObservableProperty]
    private bool isExplorerRestarting;

    public event EventHandler? PositionRefreshRequested;
    public event EventHandler? ThemeRefreshRequested;
    public event EventHandler<TaskbarPlaybackVisualEventArgs>? PlaybackVisualRefreshRequested;
    public event EventHandler<bool>? VisibilityRequested;

    public TaskbarWindowModel WindowModel { get; }

    public TaskbarWindowViewModel(
        ISettingsService settingsService,
        IMonitorService monitorService,
        TaskbarWidgetControlViewModel widget,
        TaskbarVisualizerControlViewModel visualizer,
        TimeProvider timeProvider,
        IMessenger messenger,
        TaskbarWindowModel windowModel,
        IPlaybackSourceResolver? playbackSourceResolver = null,
        IPlaybackService? playbackService = null,
        IUiScheduler? uiScheduler = null)
    {
        _settingsService = settingsService;
        _monitorService = monitorService;
        Widget = widget;
        Visualizer = visualizer;
        _timeProvider = timeProvider;
        _messenger = messenger;
        WindowModel = windowModel;
        _playbackSourceResolver = playbackSourceResolver;
        _playbackService = playbackService;
        Settings.PropertyChanged += OnSettingsPropertyChanged;

        UpdateAccentColors();

        _messenger.Register<UpdateAccentColorMessage>(this, static (recipient, _) =>
        {
            var viewModel = (TaskbarWindowViewModel)recipient;
            viewModel.UpdateAccentColors();
        });

        if (uiScheduler != null && _playbackSourceResolver != null && _playbackService != null)
        {
            _progressWork = uiScheduler.SchedulePeriodic(
                TimeSpan.FromMilliseconds(250),
                RefreshProgressFromPlaybackSource);
        }
    }

    public void UpdateAccentColors()
    {
        var palette = AccentColorResolver.ResolvePalette(Settings);
        ProgressForeground = palette.IsAccentActive
            ? palette.ReadableAccentBrush
            : palette.NeutralSecondaryBrush;
    }

    #endregion

    #region Polling Taskbar Position Engine (PeriodicTimer)

    public void StartPositionPolling()
    {
        StopPositionPolling();
        _positionPollingCts = new CancellationTokenSource();
        _ = RunPositionPollingAsync(_positionPollingCts.Token);
    }

    public void StopPositionPolling()
    {
        _positionPollingCts?.Cancel();
        _positionPollingCts?.Dispose();
        _positionPollingCts = null;
    }

    private async Task RunPositionPollingAsync(CancellationToken token)
    {
        using var timer = new PeriodicTimer(
            TimeSpan.FromMilliseconds(1500),
            _timeProvider);

        // Disposing a PeriodicTimer makes WaitForNextTickAsync return false.
        // This avoids using the cancellation-token overload, which throws an
        // OperationCanceledException during normal window shutdown.
        using CancellationTokenRegistration cancellationRegistration = token.Register(
            static state => ((PeriodicTimer)state!).Dispose(),
            timer);

        while (await timer.WaitForNextTickAsync())
        {
            if (token.IsCancellationRequested)
            {
                break;
            }

            PositionRefreshRequested?.Invoke(this, EventArgs.Empty);
        }
    }

    #endregion

    #region Auto-Hide Win32 Taskbar Visibility Detection

    public async Task<bool?> GetAutoHideVisibilityAsync(
        GlobalSystemMediaTransportControlsSessionPlaybackStatus? playbackStatus)
    {
        CancellationTokenSource currentCts = new();
        CancellationToken token = currentCts.Token;
        CancellationTokenSource? previousCts;

        lock (_autoHideSync)
        {
            if (_isDisposed)
            {
                currentCts.Dispose();
                return null;
            }

            previousCts = _autoHideCts;
            _autoHideCts = currentCts;
            previousCts?.Cancel();
        }

        try
        {
            if (!Settings.TaskbarWidgetAutoHide ||
                playbackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            {
                return true;
            }

            await Task.Delay(
                TimeSpan.FromMilliseconds(750),
                _timeProvider,
                token);
            return false;
        }
        catch (OperationCanceledException)
        {
            return null;
        }
        finally
        {
            lock (_autoHideSync)
            {
                if (ReferenceEquals(_autoHideCts, currentCts))
                {
                    _autoHideCts = null;
                }
            }

            currentCts.Dispose();
        }
    }

    #endregion

    #region Playback Presentation Visuals & Layout Plan Calculation

    public async Task UpdatePlaybackAsync(
        string title,
        string artist,
        BitmapImage? icon,
        GlobalSystemMediaTransportControlsSessionPlaybackStatus? playbackStatus,
        GlobalSystemMediaTransportControlsSessionPlaybackControls? playbackControls = null)
    {
        if (!TaskbarWidgetEnabled)
        {
            StopPositionPolling();
            VisibilityRequested?.Invoke(this, false);
            return;
        }

        StartPositionPolling();
        bool trackChanged;
        if (title == "-" && artist == "-")
        {
            Widget.ClearPlayback();
            UpdateProgress(0, 0);
            trackChanged = false;
        }
        else
        {
            trackChanged = Widget.UpdatePlayback(
                title,
                artist,
                icon,
                playbackStatus,
                playbackControls);
        }

        // The background belongs to the window surface, so expose it directly
        // instead of making the View bind through the child widget ViewModel.
        BackdropImage = icon;
        Widget.BackdropImage = icon;
        Visualizer.UpdateBackground(icon);
        PlaybackVisualRefreshRequested?.Invoke(
            this,
            new TaskbarPlaybackVisualEventArgs(icon, trackChanged));
        VisibilityRequested?.Invoke(this, true);

        bool? shouldShow = await GetAutoHideVisibilityAsync(playbackStatus);
        if (shouldShow.HasValue)
        {
            VisibilityRequested?.Invoke(this, shouldShow.Value);
        }
    }

    #endregion

    #region Progress & Timeline Presentation

    public void UpdateProgress(double currentSeconds, double totalSeconds)
    {
        var state = TaskbarWindowModel.CalculateProgress(currentSeconds, totalSeconds);
        ProgressRatio = state.Ratio;
        ProgressVisibility = state.IsVisible ? Visibility.Visible : Visibility.Collapsed;
    }

    public void RefreshProgressFromPlaybackSource()
    {
        if (!Widget.HasMedia)
        {
            UpdateProgress(0, 0);
            return;
        }

        if (_playbackSourceResolver == null || _playbackService == null)
        {
            return;
        }

        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var preferredSession = resolved.ExternalSession;
            var timeline = preferredSession.ControlSession.SafeGetTimelineProperties();
            if (timeline == null)
            {
                UpdateProgress(0, 0);
                return;
            }

            var playbackInfo = preferredSession.ControlSession.SafeGetPlaybackInfo();
            var currentPosition = timeline.Position;

            if (playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            {
                currentPosition += DateTime.Now - timeline.LastUpdatedTime.DateTime;
            }

            var totalDuration = timeline.MaxSeekTime.TotalSeconds > 0
                ? timeline.MaxSeekTime
                : timeline.EndTime;

            if (totalDuration <= TimeSpan.Zero)
            {
                UpdateProgress(0, 0);
                return;
            }

            if (currentPosition > totalDuration)
            {
                currentPosition = totalDuration;
            }

            UpdateProgress(currentPosition.TotalSeconds, totalDuration.TotalSeconds);
            return;
        }

        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            UpdateProgress(
                _playbackService.CurrentPosition.TotalSeconds,
                _playbackService.TotalDuration.TotalSeconds);
            return;
        }

        UpdateProgress(0, 0);
    }

    #endregion

    #region View Messaging & Resource Disposal

    public void ActivateWindowMessaging()
    {
        _messenger.Register<ApplyTaskbarWidgetThemeMessage>(
            this,
            static (recipient, _) =>
            {
                var viewModel = (TaskbarWindowViewModel)recipient;
                viewModel.UpdateAccentColors();
                viewModel.ThemeRefreshRequested?.Invoke(viewModel, EventArgs.Empty);
            });
    }

    public void DeactivateWindowMessaging()
    {
        _messenger.Unregister<ApplyTaskbarWidgetThemeMessage>(this);
    }

    public void RequestWindowRecreation()
    {
        _messenger.Send(new RecreateTaskbarWindowMessage());
    }

    public TaskbarLayoutPlan CalculateLayout(TaskbarLayoutInput input)
        => WindowModel.CalculateLayout(
            input,
            new TaskbarLayoutOptions(
                TaskbarWidgetEnabled,
                TaskbarWidgetPadding,
                TaskbarWidgetManualPadding,
                TaskbarWidgetPosition,
                TaskbarVisualizerEnabled,
                TaskbarVisualizerPosition));

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (!string.IsNullOrEmpty(e.PropertyName))
        {
            OnPropertyChanged(e.PropertyName);
            if (e.PropertyName == nameof(UserSettings.TaskbarWidgetSelectedMonitor))
            {
                OnPropertyChanged(nameof(SelectedMonitorDeviceId));
            }
            if (e.PropertyName is nameof(UserSettings.UseAlbumArtAsAccentColor) or
                nameof(UserSettings.UseCustomAccentColor) or
                nameof(UserSettings.CustomAccentColorHex))
            {
                UpdateAccentColors();
            }
        }
    }

    public void Dispose()
    {
        StopPositionPolling();
        _progressWork?.Dispose();
        lock (_autoHideSync)
        {
            _isDisposed = true;
            _autoHideCts?.Cancel();
            _autoHideCts = null;
        }
        DeactivateWindowMessaging();
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        Widget.Dispose();
        Visualizer.Dispose();
        _messenger.UnregisterAll(this);
    }

    #endregion
}
