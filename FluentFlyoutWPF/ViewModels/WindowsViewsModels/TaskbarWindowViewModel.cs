using System;
using System.ComponentModel;
using System.Linq;
using System.Windows;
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
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using Windows.Media.Control;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.ViewModels.WindowsViewsModels;

public readonly record struct TaskbarLayoutInput(
    int TaskbarWidth,
    int TaskbarHeight,
    double DpiScale,
    double WidgetLogicalWidth,
    double WidgetLogicalHeight,
    double VisualizerLogicalWidth,
    double VisualizerLogicalHeight,
    Rect? NativeWidgetBounds,
    Rect? TrayBounds);

public readonly record struct TaskbarLayoutPlan(
    Rect WidgetBounds,
    Rect VisualizerBounds);

public sealed record TaskbarPlaybackVisualEventArgs(
    BitmapImage? Icon,
    bool TrackChanged);

// Alias for backwards compatibility during migration
public sealed partial class TaskbarWindowViewModel : ObservableObject, IDisposable
{
    private const double VisualizerGap = 4;
    private const int DefaultEdgePadding = 20;
    private const int NativeWidgetsFallbackPadding = 216;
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

    public TaskbarWindowViewModel(
        ISettingsService settingsService,
        IMonitorService monitorService,
        TaskbarWidgetControlViewModel widget,
        TaskbarVisualizerControlViewModel visualizer,
        TimeProvider timeProvider,
        IMessenger messenger)
    {
        _settingsService = settingsService;
        _monitorService = monitorService;
        _timeProvider = timeProvider;
        _messenger = messenger;
        Widget = widget;
        Visualizer = visualizer;
        Settings.PropertyChanged += OnSettingsPropertyChanged;
    }

    public TaskbarWindowViewModel()
        : this(
            new WindowDesignSettingsService(),
            new WindowDesignMonitorService(),
            new TaskbarWidgetControlViewModel(),
            new TaskbarVisualizerControlViewModel(),
            TimeProvider.System,
            new StrongReferenceMessenger())
    {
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
    {
        int widgetWidth = (int)Math.Round(input.WidgetLogicalWidth * input.DpiScale);
        int widgetHeight = input.TaskbarHeight;
        int widgetTop = 0;
        int visualizerWidth = (int)Math.Round(input.VisualizerLogicalWidth * input.DpiScale);
        int visualizerHeight = input.TaskbarHeight;
        int gap = (int)Math.Round(VisualizerGap * input.DpiScale);

        int widgetLeft = TaskbarWidgetPosition switch
        {
            1 => (input.TaskbarWidth - widgetWidth) / 2,
            2 => input.TaskbarWidth - widgetWidth - DefaultEdgePadding,
            _ => DefaultEdgePadding
        };

        if (TaskbarWidgetPosition == 0)
        {
            if (TaskbarVisualizerEnabled && TaskbarVisualizerPosition == 0)
            {
                widgetLeft += visualizerWidth + gap;
            }
            if (TaskbarWidgetPadding)
            {
                widgetLeft = input.NativeWidgetBounds is { } nativeWidget &&
                             nativeWidget.Right < input.TaskbarWidth / 2d
                    ? (int)Math.Round(nativeWidget.Right) + 2
                    : widgetLeft + NativeWidgetsFallbackPadding + 2;
            }
        }
        else if (TaskbarWidgetPosition == 1)
        {
            if (TaskbarVisualizerEnabled)
            {
                int offset = (visualizerWidth + gap) / 2;
                widgetLeft += TaskbarVisualizerPosition == 0 ? offset : -offset;
            }
            if (TaskbarWidgetPadding)
            {
                widgetLeft = ApplyCenterPadding(
                    widgetLeft,
                    widgetTop,
                    widgetWidth,
                    widgetHeight,
                    visualizerWidth,
                    gap,
                    input.TaskbarWidth,
                    input.NativeWidgetBounds,
                    input.TrayBounds);
            }
        }
        else
        {
            if (TaskbarWidgetPadding &&
                input.NativeWidgetBounds is { } nativeWidget &&
                nativeWidget.Left > input.TaskbarWidth / 2d)
            {
                widgetLeft = (int)Math.Round(nativeWidget.Left) - 1 - widgetWidth;
            }
            else if (input.TrayBounds is { } tray)
            {
                widgetLeft = (int)Math.Round(tray.Left) - widgetWidth - 1;
            }
            if (TaskbarVisualizerEnabled && TaskbarVisualizerPosition == 1)
            {
                widgetLeft -= visualizerWidth + gap;
            }
        }

        widgetLeft += (int)Math.Round(TaskbarWidgetManualPadding * input.DpiScale);
        Rect widgetBounds = TaskbarWidgetEnabled
            ? new Rect(widgetLeft, widgetTop, widgetWidth, widgetHeight)
            : Rect.Empty;
        Rect visualizerBounds = TaskbarVisualizerEnabled
            ? new Rect(
                TaskbarVisualizerPosition == 0
                    ? widgetLeft - visualizerWidth - gap
                    : widgetLeft + widgetWidth + gap,
                0,
                visualizerWidth,
                visualizerHeight)
            : Rect.Empty;
        return new TaskbarLayoutPlan(widgetBounds, visualizerBounds);
    }

    private int ApplyCenterPadding(
        int widgetLeft,
        int widgetTop,
        int widgetWidth,
        int widgetHeight,
        int visualizerWidth,
        int gap,
        int taskbarWidth,
        Rect? nativeWidgetBounds,
        Rect? trayBounds)
    {
        Rect group = GetGroupBounds(
            widgetLeft,
            widgetTop,
            widgetWidth,
            widgetHeight,
            visualizerWidth,
            gap);
        Rect? leftReserved =
            nativeWidgetBounds is { } leftWidget &&
            leftWidget.Right < taskbarWidth / 2d
                ? leftWidget
                : null;
        Rect? rightReserved = trayBounds ??
            (nativeWidgetBounds is { } rightWidget &&
             rightWidget.Left > taskbarWidth / 2d
                ? rightWidget
                : null);

        if (leftReserved is { } left && OverlapsHorizontally(group, left))
        {
            widgetLeft += (int)Math.Ceiling(left.Right + 2 - group.Left);
            group = GetGroupBounds(
                widgetLeft,
                widgetTop,
                widgetWidth,
                widgetHeight,
                visualizerWidth,
                gap);
        }
        if (rightReserved is { } right && OverlapsHorizontally(group, right))
        {
            widgetLeft -= (int)Math.Ceiling(group.Right - (right.Left - 1));
            group = GetGroupBounds(
                widgetLeft,
                widgetTop,
                widgetWidth,
                widgetHeight,
                visualizerWidth,
                gap);
        }
        if (group.Left < 0)
        {
            widgetLeft += (int)Math.Ceiling(-group.Left);
            group = GetGroupBounds(
                widgetLeft,
                widgetTop,
                widgetWidth,
                widgetHeight,
                visualizerWidth,
                gap);
        }
        if (group.Right > taskbarWidth)
        {
            widgetLeft -= (int)Math.Ceiling(group.Right - taskbarWidth);
        }
        return widgetLeft;
    }

    private Rect GetGroupBounds(
        int widgetLeft,
        int widgetTop,
        int widgetWidth,
        int widgetHeight,
        int visualizerWidth,
        int gap)
    {
        double left = widgetLeft;
        double right = widgetLeft + widgetWidth;
        if (TaskbarVisualizerEnabled)
        {
            if (TaskbarVisualizerPosition == 0)
            {
                left -= visualizerWidth + gap;
            }
            else
            {
                right += visualizerWidth + gap;
            }
        }
        return new Rect(left, widgetTop, Math.Max(0, right - left), widgetHeight);
    }

    private static bool OverlapsHorizontally(Rect first, Rect second) =>
        first.Left < second.Right && first.Right > second.Left;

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
        lock (_autoHideSync)
        {
            if (_isDisposed)
            {
                return;
            }

            _isDisposed = true;
            _autoHideCts?.Cancel();
            _autoHideCts = null;
        }
        StopPositionPolling();
        DeactivateWindowMessaging();
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        Widget.Dispose();
        Visualizer.Dispose();
        _messenger.UnregisterAll(this);
    }

    private sealed class WindowDesignSettingsService : ISettingsService
    {
        public UserSettings Current { get; } = new();
        public void Save()
        {
        }
    }

    private sealed class WindowDesignMonitorService : IMonitorService
    {
        private static readonly MonitorUtil.MonitorInfo Monitor = new()
        {
            deviceId = "DesignMonitor",
            deviceName = "Design monitor",
            isPrimary = true,
            dpiX = 96,
            dpiY = 96
        };

        public IReadOnlyList<MonitorOption> GetMonitorOptions() => [];
        public IReadOnlyList<MonitorUtil.MonitorInfo> GetMonitors() => [Monitor];
        public MonitorUtil.MonitorInfo GetSelectedMonitor(int index) => Monitor;
    }
}
