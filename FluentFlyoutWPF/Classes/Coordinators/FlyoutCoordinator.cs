using FluentFlyout.Classes;
using FluentFlyout.Classes.Utils;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using MicaWPF.Core.Extensions;
using System.Windows;
using Windows.Media.Control;

namespace FluentFlyoutWPF.Classes.Coordinators;

public sealed class MediaFlyoutCoordinator : IDisposable
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly IPlaybackService _playbackService;
    private readonly ISettingsService _settingsService;
    private readonly NextUpCoordinator _nextUpCoordinator;
    private readonly TimeProvider _timeProvider;
    private readonly IFlyoutAnimationService _animationService;
    private CancellationTokenSource? _lifetimeCts;
    private MainWindow? _window;
    private MainWindowViewModel? _viewModel;
    private Func<Task>? _refreshMediaState;
    private Action<GlobalSystemMediaTransportControlsSessionPlaybackStatus?>? _setPlaybackState;
    private long _lastShowTimestamp;
    private bool _isHiding = true;

    public MediaFlyoutCoordinator(
        IPlaybackSourceResolver playbackSourceResolver,
        IPlaybackService playbackService,
        ISettingsService settingsService,
        NextUpCoordinator nextUpCoordinator,
        TimeProvider timeProvider,
        IFlyoutAnimationService animationService)
    {
        _playbackSourceResolver = playbackSourceResolver;
        _playbackService = playbackService;
        _settingsService = settingsService;
        _nextUpCoordinator = nextUpCoordinator;
        _timeProvider = timeProvider;
        _animationService = animationService;
    }

    public void Attach(
        MainWindow window,
        MainWindowViewModel viewModel,
        Func<Task> refreshMediaState,
        Action<GlobalSystemMediaTransportControlsSessionPlaybackStatus?> setPlaybackState)
    {
        _window = window;
        _viewModel = viewModel;
        _refreshMediaState = refreshMediaState;
        _setPlaybackState = setPlaybackState;
    }

    public bool TryShowDebounced()
    {
        long current = _timeProvider.GetTimestamp();
        if (_lastShowTimestamp != 0 &&
            _timeProvider.GetElapsedTime(_lastShowTimestamp, current) < TimeSpan.FromMilliseconds(200))
        {
            return false;
        }

        _lastShowTimestamp = current;
        _ = ShowAsync();
        return true;
    }

    public async Task ShowAsync(bool toggleMode = false, bool forceShow = false)
    {
        if (_window is null || _viewModel is null || _refreshMediaState is null)
        {
            return;
        }

        if (toggleMode && _window.Visibility == Visibility.Visible && !_isHiding)
        {
            _isHiding = true;
            _animationService.Close(_window);
            CancelLifetime();
            await Task.Delay(
                TimeSpan.FromMilliseconds(_animationService.GetDuration()),
                _timeProvider);
            if (_isHiding)
            {
                _window.Hide();
                if (_settingsService.Current.SeekbarEnabled)
                {
                    _setPlaybackState?.Invoke(
                        GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused);
                }
                _isHiding = false;
            }
            return;
        }

        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.None)
        {
            return;
        }

        if (!forceShow && !_settingsService.Current.MediaFlyoutEnabled)
        {
            Logger.Debug("Media flyout suppressed because it is disabled.");
            return;
        }

        if (FullscreenDetector.IsFullscreenApplicationRunning(
                _settingsService.Current.DisableIfFullscreen))
        {
            Logger.Debug("Media flyout suppressed because a fullscreen application is running.");
            return;
        }

        await _refreshMediaState();

        if (_settingsService.Current.SeekbarEnabled)
        {
            var status = resolved.Kind == PlaybackSourceKind.External
                ? resolved.ExternalSession?.ControlSession.GetPlaybackInfo().PlaybackStatus
                : _playbackService.IsPlaying
                    ? GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                    : GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused;
            _setPlaybackState?.Invoke(status);
        }

        _nextUpCoordinator.CloseIfOpen(ignoreSafeguard: true);

        bool needsAnimation = _window.Visibility != Visibility.Visible || _isHiding;
        _window.Visibility = Visibility.Visible;
        if (needsAnimation)
        {
            _isHiding = false;
            _animationService.Open(_window);
        }

        CancelLifetime();
        _lifetimeCts = new CancellationTokenSource();
        WindowHelper.SetTopmost(_window);
        _window.EnableBackdrop();
        _ = RunAutoCloseLoopAsync(_lifetimeCts.Token);
    }

    private async Task RunAutoCloseLoopAsync(CancellationToken token)
    {
        if (_window is null)
        {
            return;
        }

        while (!token.IsCancellationRequested)
        {
            if (!await WaitForDelayAsync(TimeSpan.FromMilliseconds(100), token))
            {
                return;
            }

            if (_window.IsMouseOver || _settingsService.Current.MediaFlyoutAlwaysDisplay)
            {
                continue;
            }

            if (!await WaitForDelayAsync(
                    TimeSpan.FromMilliseconds(_settingsService.Current.Duration),
                    token))
            {
                return;
            }

            if (_window.IsMouseOver)
            {
                continue;
            }

            _isHiding = true;
            _animationService.Close(_window);
            if (!await WaitForDelayAsync(
                    TimeSpan.FromMilliseconds(_animationService.GetDuration()),
                    token))
            {
                return;
            }

            if (!_isHiding)
            {
                return;
            }

            _window.Hide();
            if (_settingsService.Current.SeekbarEnabled)
            {
                _setPlaybackState?.Invoke(
                    GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused);
            }
            return;
        }
    }

    private async Task<bool> WaitForDelayAsync(TimeSpan delay, CancellationToken token)
    {
        if (token.IsCancellationRequested)
        {
            return false;
        }

        TaskCompletionSource<object?> cancellationCompletion = new(
            TaskCreationOptions.RunContinuationsAsynchronously);
        using CancellationTokenRegistration registration = token.Register(
            static state => ((TaskCompletionSource<object?>)state!).TrySetResult(null),
            cancellationCompletion);

        Task delayTask = Task.Delay(delay, _timeProvider);
        Task completedTask = await Task.WhenAny(delayTask, cancellationCompletion.Task);
        return ReferenceEquals(completedTask, delayTask) && !token.IsCancellationRequested;
    }

    private void CancelLifetime()
    {
        _lifetimeCts?.Cancel();
        _lifetimeCts?.Dispose();
        _lifetimeCts = null;
    }

    public void Dispose()
    {
        CancelLifetime();
        _window = null;
        _viewModel = null;
        _refreshMediaState = null;
        _setPlaybackState = null;
    }
}
