using System;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Views.Windows;
using Windows.Media.Control;

namespace FluentFlyoutWPF.Services.Coordinators;

public sealed class NextUpCoordinator : IDisposable
{
    #region Coordinator Dependencies, State & Initialization Lifecycle

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    private readonly IWindowManager _windowManager;
    private readonly ILibraryService _libraryService;
    private readonly ISettingsService _settingsService;
    private readonly IUiDispatcher _dispatcher;
    private Func<bool> _isMediaFlyoutVisible = static () => false;
    private readonly TimeProvider _timeProvider;
    private readonly IFlyoutAnimationService _animationService;

    private NextUpWindow? _window;
    private CancellationTokenSource? _closeCts;
    private long _openedTimestamp;
    private bool _isClosing;
    private string _currentKey = string.Empty;
    private string _pendingKey = string.Empty;
    private BitmapImage? _pendingThumbnail;

    public NextUpCoordinator(
        IWindowManager windowManager,
        ILibraryService libraryService,
        ISettingsService settingsService,
        IUiDispatcher dispatcher,
        TimeProvider timeProvider,
        IFlyoutAnimationService animationService)
    {
        _windowManager = windowManager;
        _libraryService = libraryService;
        _settingsService = settingsService;
        _dispatcher = dispatcher;
        _timeProvider = timeProvider;
        _animationService = animationService;
    }

    #endregion

    #region Media Flyout Visibility Guard & Dismissal Interface

    public void AttachMediaFlyoutVisibility(Func<bool> isMediaFlyoutVisible)
    {
        _isMediaFlyoutVisible = isMediaFlyoutVisible;
    }

    public void CloseIfOpen(bool ignoreSafeguard = false)
    {
        if (_window == null)
        {
            return;
        }

        try
        {
            _ = CloseWindowAsync(ignoreSafeguard);
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Ignored error while closing NextUpWindow");
        }
    }

    #endregion

    #region Internal Track Preview & Upcoming Trigger

    public void ShowInternalPreview(TrackModel upcomingTrack)
    {
        if (!CanShow())
        {
            return;
        }

        var thumbnail = _libraryService.GetAlbumArt(upcomingTrack, MediaArtworkSize.FullResolution);

        string key = BuildKey("Internal", "Internal", upcomingTrack.Title, upcomingTrack.Artist, upcomingTrack.FilePath);

        _dispatcher.Invoke(() =>
        {
            ShowOrUpdate(key, upcomingTrack.Title, upcomingTrack.Artist, thumbnail, NextUpDisplayMode.UpNext, autoClose: true);
        });
    }

    #endregion

    #region External SMTC Session Now Playing Trigger

    public void ShowExternalNowPlaying(
        string sessionId,
        string title,
        string artist,
        BitmapImage? thumbnail,
        GlobalSystemMediaTransportControlsSessionPlaybackStatus playbackStatus,
        bool allowPending)
    {
        if (!CanShow())
        {
            ClearPending();
            return;
        }

        string key = BuildKey("External", sessionId, title, artist);

        if (playbackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
        {
            if (allowPending)
            {
                _pendingKey = key;
                _pendingThumbnail = thumbnail;
                Logger.Debug($"NextUp: saved pending external now-playing request for {_pendingKey}.");
            }

            return;
        }

        _dispatcher.Invoke(() =>
        {
            ShowOrUpdate(key, title, artist, thumbnail, NextUpDisplayMode.NowPlaying, autoClose: true);
            ClearPending();
        });
    }

    public void RetryPendingExternal(
        string sessionId,
        string title,
        string artist,
        BitmapImage? thumbnail,
        GlobalSystemMediaTransportControlsSessionPlaybackStatus playbackStatus)
    {
        string key = BuildKey("External", sessionId, title, artist);
        if (string.IsNullOrEmpty(_pendingKey) || _pendingKey != key)
        {
            return;
        }

        ShowExternalNowPlaying(sessionId, title, artist, thumbnail ?? _pendingThumbnail, playbackStatus, allowPending: false);
    }

    public void ClearPendingForSession(string sessionId)
    {
        if (!string.IsNullOrEmpty(_pendingKey) &&
            _pendingKey.StartsWith($"External|{sessionId}|", StringComparison.Ordinal))
        {
            ClearPending();
        }
    }

    #endregion

    #region Window Presentation, Update & Visual Animation Engine

    private bool CanShow()
    {
        return _settingsService.Current.NextUpEnabled &&
               !FullscreenDetector.IsFullscreenApplicationRunning(
                   _settingsService.Current.DisableIfFullscreen) &&
               !_isMediaFlyoutVisible();
    }

    private void ShowOrUpdate(
        string key,
        string title,
        string artist,
        BitmapImage? thumbnail,
        NextUpDisplayMode displayMode,
        bool autoClose)
    {
        bool isDifferentTrack = _currentKey != key;

        if (_window == null && isDifferentTrack)
        {
            _window = CreateAndOpenWindow(title, artist, thumbnail, displayMode, autoClose);
            _currentKey = key;
        }
        else if (_window != null && isDifferentTrack)
        {
            _closeCts?.Cancel();
            WindowHelper.SetVisibility(_window, false);
            _window.Close();
            _window = CreateAndOpenWindow(title, artist, thumbnail, displayMode, autoClose);
            _currentKey = key;
        }
        else if (_window != null)
        {
            _window.ViewModel.UpdateThumbnail(thumbnail);
        }
    }

    private NextUpWindow CreateAndOpenWindow(
        string title,
        string artist,
        BitmapImage? thumbnail,
        NextUpDisplayMode displayMode,
        bool autoClose)
    {
        string resourceKey = displayMode == NextUpDisplayMode.NowPlaying
            ? "NextUpWindow_NowPlayingText"
            : "NextUpWindow_UpNextText";
        string fallback = displayMode == NextUpDisplayMode.NowPlaying ? "Now playing:" : "Up next:";
        string header = Application.Current.TryFindResource(resourceKey)?.ToString() ?? fallback;
        var presentation = new NextUpPresentation(
            title,
            artist,
            thumbnail,
            displayMode,
            header,
            AccentColorState.AlbumArtAccentBrush);
        var window = _windowManager.CreateNextUp(presentation);
        window.Closed += (_, _) =>
        {
            if (ReferenceEquals(_window, window))
            {
                _window = null;
            }
        };

        WindowBlurHelper.ApplyWindowBackdrop(window, _settingsService.Current);
        window.Show();
        _animationService.Open(window);
        _openedTimestamp = _timeProvider.GetTimestamp();
        _isClosing = false;

        _closeCts?.Cancel();
        _closeCts?.Dispose();
        _closeCts = new CancellationTokenSource();
        if (autoClose)
        {
            _ = AutoCloseAsync(_closeCts.Token);
        }

        return window;
    }

    #endregion

    #region Auto-Close Timer Loop & Dismissal Safeguards

    private async Task AutoCloseAsync(CancellationToken token)
    {
        if (!await WaitForDelayAsync(
                TimeSpan.FromMilliseconds(_settingsService.Current.NextUpDuration),
                token))
        {
            return;
        }

        await CloseWindowAsync(ignoreSafeguard: true, token);
    }

    private async Task<bool> WaitForDelayAsync(TimeSpan delay, CancellationToken token)
    {
        if (!token.CanBeCanceled)
        {
            await Task.Delay(delay, _timeProvider);
            return true;
        }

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

    private async Task CloseWindowAsync(bool ignoreSafeguard, CancellationToken token = default)
    {
        var window = _window;
        if (window == null || _isClosing)
        {
            return;
        }

        _isClosing = true;
        try
        {
            if (!ignoreSafeguard)
            {
                TimeSpan elapsed = _timeProvider.GetElapsedTime(_openedTimestamp);
                TimeSpan minimum = TimeSpan.FromMilliseconds(_settingsService.Current.NextUpDuration);
                if (elapsed < minimum)
                {
                    if (!await WaitForDelayAsync(minimum - elapsed, token))
                    {
                        _isClosing = false;
                        return;
                    }
                }
            }

            await _dispatcher.InvokeAsync(() => _animationService.Close(window));
            if (!await WaitForDelayAsync(
                    TimeSpan.FromMilliseconds(_animationService.GetDuration()),
                    token))
            {
                _isClosing = false;
                return;
            }

            await _dispatcher.InvokeAsync(window.Close);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Error while closing NextUpWindow");
            await _dispatcher.InvokeAsync(window.Close);
        }
    }

    #endregion

    #region State Deduplication, Pending Session Cache & Key Math

    private void ClearPending()
    {
        _pendingKey = string.Empty;
        _pendingThumbnail = null;
    }

    private static string BuildKey(string source, string sessionId, string title, string artist, string uniqueId = "")
        => string.Join("|", source, sessionId, title, artist, uniqueId);

    #endregion

    #region Resource Cleanup & Cancellation Disposal

    public void Dispose()
    {
        _closeCts?.Cancel();
        _closeCts?.Dispose();
        CloseIfOpen(ignoreSafeguard: true);
        ClearPending();
    }
    #endregion
}
