using System;
using System.Threading;
using System.Windows;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using MicaWPF.Core.Extensions;
using Windows.Media.Control;

namespace FluentFlyoutWPF.Services.Coordinators;

public sealed class MediaFlyoutCoordinator : IDisposable
{
    #region Flyout Coordinator State & Dependencies

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly IPlaybackService _playbackService;
    private readonly ISettingsService _settingsService;
    private readonly NextUpCoordinator _nextUpCoordinator;
    private readonly TimeProvider _timeProvider;
    private readonly IFlyoutAnimationService _animationService;
    private CancellationTokenSource? _lifetimeCts;
    private IMainWindowHost? _host;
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

    #endregion

    #region Window Attachment & Binding

    public void Attach(
        IMainWindowHost host,
        MainWindowViewModel viewModel,
        Func<Task> refreshMediaState,
        Action<GlobalSystemMediaTransportControlsSessionPlaybackStatus?> setPlaybackState)
    {
        _host = host;
        _viewModel = viewModel;
        _refreshMediaState = refreshMediaState;
        _setPlaybackState = setPlaybackState;
    }

    #endregion

    #region Show & Toggle Flyout Logic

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
        if (_host is null || _viewModel is null || _refreshMediaState is null)
        {
            return;
        }

        if (toggleMode && _host.IsVisible && !_isHiding)
        {
            _isHiding = true;
            _host.CloseAnimated();
            CancelLifetime();
            await Task.Delay(
                TimeSpan.FromMilliseconds(_animationService.GetDuration()),
                _timeProvider);
            if (_isHiding)
            {
                _host.Hide();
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

        bool needsAnimation = !_host.IsVisible || _isHiding;
        _host.SetVisible();
        if (needsAnimation)
        {
            _isHiding = false;
            _host.OpenAnimated();
        }

        CancelLifetime();
        _lifetimeCts = new CancellationTokenSource();
        _host.EnsureTopmost();
        _host.EnableBackdrop();
        _ = RunAutoCloseLoopAsync(_lifetimeCts.Token);
    }

    #endregion

    #region Auto-Close Loop & Delay Helpers

    private async Task RunAutoCloseLoopAsync(CancellationToken token)
    {
        if (_host is null)
        {
            return;
        }

        while (!token.IsCancellationRequested)
        {
            if (!await WaitForDelayAsync(TimeSpan.FromMilliseconds(100), token))
            {
                return;
            }

            if (_host.IsPointerOver || _settingsService.Current.MediaFlyoutAlwaysDisplay)
            {
                continue;
            }

            if (!await WaitForDelayAsync(
                    TimeSpan.FromMilliseconds(_settingsService.Current.Duration),
                    token))
            {
                return;
            }

            if (_host.IsPointerOver)
            {
                continue;
            }

            _isHiding = true;
            _host.CloseAnimated();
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

            _host.Hide();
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

    #endregion

    #region Lifetime Cancellation & Coordinator Teardown

    private void CancelLifetime()
    {
        _lifetimeCts?.Cancel();
        _lifetimeCts?.Dispose();
        _lifetimeCts = null;
    }

    public void Dispose()
    {
        CancelLifetime();
        _host = null;
        _viewModel = null;
        _refreshMediaState = null;
        _setPlaybackState = null;
    }

    #endregion
}
