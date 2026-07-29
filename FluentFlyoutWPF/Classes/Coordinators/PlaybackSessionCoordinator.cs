using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using System.Runtime.InteropServices;
using System.Windows.Media;
using Windows.Media.Control;
using static WindowsMediaController.MediaManager;

namespace FluentFlyoutWPF.Classes.Coordinators;

public sealed class PlaybackSessionCoordinator : IDisposable
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly IPlaybackService _playbackService;
    private readonly IExternalMediaService _externalMediaService;
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly ILibraryService _libraryService;
    private readonly ISettingsService _settingsService;
    private readonly TaskbarIntegrationCoordinator _taskbarCoordinator;
    private readonly NextUpCoordinator _nextUpCoordinator;
    private readonly PlaybackTimelineCoordinator _timelineCoordinator;
    private readonly MediaFlyoutCoordinator _mediaFlyoutCoordinator;
    private MainWindow? _window;
    private MainWindowViewModel? _viewModel;
    private string _lastTrackId = string.Empty;
    private string _previousMediaProperty = string.Empty;
    private int _previousMediaPropertyThumbnail;
    private bool _isInitialized;

    public PlaybackSessionCoordinator(
        IPlaybackService playbackService,
        IExternalMediaService externalMediaService,
        IPlaybackSourceResolver playbackSourceResolver,
        ILibraryService libraryService,
        ISettingsService settingsService,
        TaskbarIntegrationCoordinator taskbarCoordinator,
        NextUpCoordinator nextUpCoordinator,
        PlaybackTimelineCoordinator timelineCoordinator,
        MediaFlyoutCoordinator mediaFlyoutCoordinator)
    {
        _playbackService = playbackService;
        _externalMediaService = externalMediaService;
        _playbackSourceResolver = playbackSourceResolver;
        _libraryService = libraryService;
        _settingsService = settingsService;
        _taskbarCoordinator = taskbarCoordinator;
        _nextUpCoordinator = nextUpCoordinator;
        _timelineCoordinator = timelineCoordinator;
        _mediaFlyoutCoordinator = mediaFlyoutCoordinator;
    }

    public void Attach(MainWindow window, MainWindowViewModel viewModel)
    {
        _window = window;
        _viewModel = viewModel;
    }

    public void Initialize()
    {
        if (_isInitialized)
        {
            return;
        }

        _externalMediaService.MediaPropertyChanged += OnExternalMediaPropertyChanged;
        _externalMediaService.PlaybackStateChanged += OnExternalPlaybackStateChanged;
        _externalMediaService.TimelinePropertyChanged += OnExternalTimelinePropertyChanged;
        _externalMediaService.SessionClosed += OnExternalSessionClosed;
        _externalMediaService.Initialize();

        _playbackService.TrackChanged += OnInternalTrackChanged;
        _playbackService.UpcomingTrackDue += OnInternalUpcomingTrackDue;
        _playbackService.PropertyChanged += OnInternalPropertyChanged;
        _isInitialized = true;
    }

    public async Task RefreshMediaStateAsync()
    {
        if (_window is null || _viewModel is null)
        {
            return;
        }

        _viewModel.UpdateCloseButtonVisibility(
            _settingsService.Current.MediaFlyoutAlwaysDisplay,
            _settingsService.Current.CompactLayout);

        var resolved = _playbackSourceResolver.Resolve();
        _viewModel.IsInternalPlayerActive = resolved.Kind == PlaybackSourceKind.Internal;

        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            var track = _playbackService.CurrentTrack;
            if (track is not null)
            {
                string trackId = track.FilePath + track.Title;
                if (!string.Equals(_lastTrackId, trackId, StringComparison.Ordinal))
                {
                    if (track.AlbumArt is null && !string.IsNullOrEmpty(track.AlbumArtPath))
                    {
                        track.AlbumArt = _libraryService.GetAlbumArt(track, 400);
                    }

                    _viewModel.SetCurrentArtwork(track.AlbumArt);
                    _viewModel.RefreshDominantAccent();
                    _window.ApplyAccentColor(_viewModel.GetSavedAccentBrush());
                    _lastTrackId = trackId;
                }

                bool seekbarChanged = !_viewModel.MediaSessionSupportsSeekbar;
                _viewModel.MediaSessionSupportsSeekbar = true;
                _viewModel.ClearMediaIdentity();
                if (seekbarChanged)
                {
                    _window.UpdateUILayout();
                }
                return;
            }
        }

        if (resolved.Kind != PlaybackSourceKind.External || resolved.ExternalSession is null)
        {
            _lastTrackId = string.Empty;
            _viewModel.IsInternalPlayerActive = false;
            _viewModel.ClearMediaIdentity();
            return;
        }

        var session = resolved.ExternalSession;
        var songInfo = await TryGetMediaPropertiesAsync(session.ControlSession);
        if (songInfo is null)
        {
            return;
        }

        var playbackInfo = session.ControlSession.GetPlaybackInfo();
        string externalTrackId = (songInfo.Title ?? string.Empty) + (songInfo.Artist ?? string.Empty);
        if (!string.Equals(_lastTrackId, externalTrackId, StringComparison.Ordinal))
        {
            _viewModel.GetThumbnail(songInfo.Thumbnail);
            _lastTrackId = externalTrackId;
        }

        if (_settingsService.Current.SeekbarEnabled)
        {
            bool supportsSeekbar =
                session.ControlSession.GetTimelineProperties().MaxSeekTime.TotalSeconds >= 1;
            if (_viewModel.MediaSessionSupportsSeekbar != supportsSeekbar)
            {
                _viewModel.MediaSessionSupportsSeekbar = supportsSeekbar;
                _window.UpdateUILayout();
                _ = _mediaFlyoutCoordinator.ShowAsync(forceShow: true);
            }
        }

        if (_settingsService.Current.PlayerInfoEnabled &&
            !_settingsService.Current.CompactLayout)
        {
            (string title, ImageSource? icon) =
                FluentFlyout.Classes.Utils.MediaPlayerData.getMediaPlayerData(session.Id);
            _viewModel.SetMediaIdentity(title, icon);
        }
        else
        {
            _viewModel.ClearMediaIdentity();
        }
    }

    private void OnInternalTrackChanged(object? sender, EventArgs e)
    {
        if (!_settingsService.Current.InternalPlayerEnabled)
        {
            return;
        }

        Dispatch(async () =>
        {
            _taskbarCoordinator.UpdateTaskbar();
            _nextUpCoordinator.CloseIfOpen();
            if (_window?.IsVisible == true)
            {
                await RefreshMediaStateAsync();
                SetInternalPlaybackState();
            }
        });
    }

    private void OnInternalUpcomingTrackDue(object? sender, UpcomingTrackEventArgs e)
    {
        if (e.UpcomingTrack is not null)
        {
            _nextUpCoordinator.ShowInternalPreview(e.UpcomingTrack);
        }
    }

    private void OnInternalPropertyChanged(
        object? sender,
        System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (e.PropertyName is not nameof(IPlaybackService.IsPlaying) and
            not nameof(IPlaybackService.CurrentTrack))
        {
            return;
        }

        Dispatch(async () =>
        {
            _taskbarCoordinator.UpdateTaskbar();
            if (_window?.IsVisible == true)
            {
                SetInternalPlaybackState();
                await RefreshMediaStateAsync();
            }
        });
    }

    private async void OnExternalPlaybackStateChanged(
        MediaSession mediaSession,
        GlobalSystemMediaTransportControlsSessionPlaybackInfo? playbackInfo = null)
    {
        if (!ShouldHandleExternalSession(mediaSession))
        {
            return;
        }

        PauseOtherSessionsIfNeeded(mediaSession);
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _taskbarCoordinator.UpdateTaskbar();
            if (_window?.IsVisible == true)
            {
                SetInternalPlaybackState();
                await RefreshMediaStateAsync();
            }
            return;
        }

        if (resolved.Kind != PlaybackSourceKind.External || resolved.ExternalSession is null)
        {
            _taskbarCoordinator.UpdateTaskbar();
            return;
        }

        var selected = resolved.ExternalSession;
        var songInfo = await TryGetMediaPropertiesAsync(selected.ControlSession);
        if (songInfo is null)
        {
            return;
        }

        var selectedPlaybackInfo = selected.ControlSession.GetPlaybackInfo();
        var thumbnail = _viewModel?.GetThumbnail(songInfo.Thumbnail);
        _taskbarCoordinator.UpdateTaskbar();
        _nextUpCoordinator.RetryPendingExternal(
            selected.Id,
            songInfo.Title,
            songInfo.Artist,
            thumbnail,
            selectedPlaybackInfo?.PlaybackStatus ??
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed);

        if (_window?.IsVisible == true)
        {
            _timelineCoordinator.SetPlaybackState(selectedPlaybackInfo?.PlaybackStatus);
            await RefreshMediaStateAsync();
        }
    }

    private async void OnExternalMediaPropertyChanged(
        MediaSession mediaSession,
        GlobalSystemMediaTransportControlsSessionMediaProperties mediaProperties)
    {
        if (!ShouldHandleExternalSession(mediaSession))
        {
            return;
        }

        _nextUpCoordinator.ClearPendingForSession(mediaSession.Id);
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _taskbarCoordinator.UpdateTaskbar();
            if (_window?.IsVisible == true)
            {
                SetInternalPlaybackState();
                await RefreshMediaStateAsync();
            }
            return;
        }

        if (resolved.Kind != PlaybackSourceKind.External || resolved.ExternalSession is null)
        {
            _taskbarCoordinator.UpdateTaskbar();
            return;
        }

        var selected = resolved.ExternalSession;
        var songInfo = await TryGetMediaPropertiesAsync(selected.ControlSession);
        if (songInfo is null || _viewModel is null)
        {
            return;
        }

        var playbackInfo = selected.ControlSession.GetPlaybackInfo();
        string fingerprint =
            $"External_{selected.Id}_{songInfo.Title}_{songInfo.Artist}_{playbackInfo.PlaybackStatus}";
        int thumbnailHash = _viewModel.GetStableThumbnailHash(songInfo.Thumbnail);
        if (_previousMediaProperty == fingerprint &&
            _previousMediaPropertyThumbnail == thumbnailHash)
        {
            return;
        }

        _previousMediaProperty = fingerprint;
        _previousMediaPropertyThumbnail = thumbnailHash;
        var thumbnail = _viewModel.GetThumbnail(songInfo.Thumbnail);
        _taskbarCoordinator.UpdateTaskbar();
        PauseOtherSessionsIfNeeded(selected);
        _nextUpCoordinator.ShowExternalNowPlaying(
            selected.Id,
            songInfo.Title,
            songInfo.Artist,
            thumbnail,
            playbackInfo.PlaybackStatus,
            allowPending: true);

        if (_window?.IsVisible == true)
        {
            _timelineCoordinator.SetPlaybackState(playbackInfo.PlaybackStatus);
            await RefreshMediaStateAsync();
        }
    }

    private void OnExternalTimelinePropertyChanged(
        MediaSession mediaSession,
        GlobalSystemMediaTransportControlsSessionTimelineProperties timelineProperties)
    {
        if (ShouldHandleExternalSession(mediaSession))
        {
            _timelineCoordinator.NotifyTimelineChanged();
        }
    }

    private async void OnExternalSessionClosed(MediaSession mediaSession)
    {
        if (!ShouldHandleExternalSession(mediaSession))
        {
            return;
        }

        _taskbarCoordinator.UpdateTaskbar();
        if (_window?.IsVisible == true)
        {
            await RefreshMediaStateAsync();
        }
    }

    private bool ShouldHandleExternalSession(MediaSession mediaSession) =>
        !_externalMediaService.IsInternalSession(mediaSession) &&
        _settingsService.Current.SystemMediaControlEnabled;

    private void PauseOtherSessionsIfNeeded(MediaSession mediaSession)
    {
        if (_settingsService.Current.PauseOtherSessionsEnabled &&
            mediaSession.ControlSession.GetPlaybackInfo().PlaybackStatus ==
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
        {
            _ = _externalMediaService.PauseOtherSessions(mediaSession);
        }
    }

    private void SetInternalPlaybackState()
    {
        _timelineCoordinator.SetPlaybackState(
            _playbackService.IsPlaying
                ? GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                : GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused);
    }

    private void Dispatch(Func<Task> action)
    {
        var dispatcher = _window?.Dispatcher;
        if (dispatcher is null)
        {
            return;
        }
        _ = dispatcher.InvokeAsync(action);
    }

    private static async Task<GlobalSystemMediaTransportControlsSessionMediaProperties?>
        TryGetMediaPropertiesAsync(GlobalSystemMediaTransportControlsSession controlSession)
    {
        try
        {
            return await controlSession.TryGetMediaPropertiesAsync().AsTask().ConfigureAwait(false);
        }
        catch (COMException ex)
        {
            Logger.Error(ex, "Failed to retrieve media properties.");
            return null;
        }
    }

    public void Dispose()
    {
        if (_isInitialized)
        {
            _externalMediaService.MediaPropertyChanged -= OnExternalMediaPropertyChanged;
            _externalMediaService.PlaybackStateChanged -= OnExternalPlaybackStateChanged;
            _externalMediaService.TimelinePropertyChanged -= OnExternalTimelinePropertyChanged;
            _externalMediaService.SessionClosed -= OnExternalSessionClosed;
            _playbackService.TrackChanged -= OnInternalTrackChanged;
            _playbackService.UpcomingTrackDue -= OnInternalUpcomingTrackDue;
            _playbackService.PropertyChanged -= OnInternalPropertyChanged;
            _isInitialized = false;
        }

        _window = null;
        _viewModel = null;
    }
}
