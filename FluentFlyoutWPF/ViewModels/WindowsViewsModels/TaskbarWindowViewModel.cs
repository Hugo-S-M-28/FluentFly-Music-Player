using System;
using System.ComponentModel;
using System.Linq;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyout.Classes.Utils;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Classes.Messages;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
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
    private readonly object _autoHideSync = new();
    private CancellationTokenSource? _positionPollingCts;
    private CancellationTokenSource? _autoHideCts;
    private bool _isDisposed;

    public TaskbarWidgetControlViewModel Widget { get; }
    public TaskbarVisualizerControlViewModel Visualizer { get; }
    public UserSettings Settings => _settingsService.Current;

    [ObservableProperty]
    private ImageSource? backdropImage;

    public bool TaskbarWidgetEnabled => Settings.TaskbarWidgetEnabled;
    public bool TaskbarWidgetPadding => Settings.TaskbarWidgetPadding;
    public int TaskbarWidgetManualPadding => Settings.TaskbarWidgetManualPadding;
    public int TaskbarWidgetPosition => Settings.TaskbarWidgetPosition;
    public int TaskbarWidgetSelectedMonitor => Settings.TaskbarWidgetSelectedMonitor;
    public bool TaskbarVisualizerEnabled => Settings.TaskbarVisualizerEnabled;
    public int TaskbarVisualizerPosition => Settings.TaskbarVisualizerPosition;
    public bool LegacyTaskbarWidthEnabled => Settings.LegacyTaskbarWidthEnabled;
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
        TaskbarWindowModel windowModel)
    {
        _settingsService = settingsService;
        _monitorService = monitorService;
        Widget = widget;
        Visualizer = visualizer;
        _timeProvider = timeProvider;
        _messenger = messenger;
        WindowModel = windowModel;
        Settings.PropertyChanged += OnSettingsPropertyChanged;
    }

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

    public void ActivateWindowMessaging()
    {
        _messenger.Register<ApplyTaskbarWidgetThemeMessage>(
            this,
            static (recipient, _) =>
            {
                var viewModel = (TaskbarWindowViewModel)recipient;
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
        }
    }

    public void Dispose()
    {
        StopPositionPolling();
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

}
