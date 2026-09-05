using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.Helpers.Utils;
using System.Runtime.InteropServices;
using System.Windows.Media;
using Windows.Media.Control;
using static WindowsMediaController.MediaManager;

namespace FluentFlyoutWPF.Services.Coordinators;

/// <summary>
/// Coordina la sincronización entre el reproductor interno y las sesiones externas de SMTC.
/// Gestiona el cambio de pista, la actualización del arte, el color de acento y la visibilidad del flyout.
/// </summary>
public sealed class PlaybackSessionCoordinator : IDisposable
{
    #region Coordinator Dependencies, State & Initialization Lifecycle

    private readonly IPlaybackService _playbackService;
    private readonly IExternalMediaService _externalMediaService;
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly ILibraryService _libraryService;
    private readonly IMediaArtworkService _mediaArtworkService;
    private readonly IAsyncTaskRunner _asyncTaskRunner;
    private readonly ISettingsService _settingsService;
    private readonly TaskbarIntegrationCoordinator _taskbarCoordinator;
    private readonly NextUpCoordinator _nextUpCoordinator;
    private readonly PlaybackTimelineCoordinator _timelineCoordinator;
    private readonly MediaFlyoutCoordinator _mediaFlyoutCoordinator;
    private readonly PlaybackAccentColorService _accentColorService;
    private IMainWindowHost? _host;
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
        IMediaArtworkService mediaArtworkService,
        IAsyncTaskRunner asyncTaskRunner,
        ISettingsService settingsService,
        TaskbarIntegrationCoordinator taskbarCoordinator,
        NextUpCoordinator nextUpCoordinator,
        PlaybackTimelineCoordinator timelineCoordinator,
        MediaFlyoutCoordinator mediaFlyoutCoordinator,
        PlaybackAccentColorService accentColorService)
    {
        _playbackService = playbackService;
        _externalMediaService = externalMediaService;
        _playbackSourceResolver = playbackSourceResolver;
        _libraryService = libraryService;
        _mediaArtworkService = mediaArtworkService;
        _asyncTaskRunner = asyncTaskRunner;
        _settingsService = settingsService;
        _taskbarCoordinator = taskbarCoordinator;
        _nextUpCoordinator = nextUpCoordinator;
        _timelineCoordinator = timelineCoordinator;
        _mediaFlyoutCoordinator = mediaFlyoutCoordinator;
        _accentColorService = accentColorService;
    }

    #endregion

    #region Host & Accent Binding Attachment

    /// <summary>
    /// Vincula el coordinador con el host de la ventana y el ViewModel principal.
    /// </summary>
    public void Attach(
        IMainWindowHost host,
        MainWindowViewModel viewModel)
    {
        _host = host;
        _viewModel = viewModel;
    }

    /// <summary>
    /// Restablece el seguimiento de sesión y limpia el color de acento.
    /// </summary>
    public void ResetSessionTrackingAndClearAccent()
    {
        _lastTrackId = string.Empty;
        _previousMediaProperty = string.Empty;
        _previousMediaPropertyThumbnail = 0;
        _viewModel?.SetCurrentArtwork(null);
        _accentColorService.ClearAccentColor();
    }

    /// <summary>
    /// Inicializa el coordinador suscribiéndose a los eventos de reproducción internos y externos.
    /// </summary>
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

    #endregion

    #region Internal vs External Unified Playback State Synchronization

    /// <summary>
    /// Refresca completamente el estado de medios en la interfaz de usuario,
    /// determinando la fuente activa (interna o externa) y actualizando el arte,
    /// el color de acento y la barra de progreso.
    /// </summary>
    public async Task RefreshMediaStateAsync()
    {
        if (_host is null || _viewModel is null)
        {
            return;
        }

        // Actualizar visibilidad de botones de cierre según configuración.
        _viewModel.UpdateCloseButtonVisibility(
            _settingsService.Current.MediaFlyoutAlwaysDisplay,
            _settingsService.Current.CompactLayout);

        var resolved = _playbackSourceResolver.Resolve();
        _viewModel.IsInternalPlayerActive = resolved.Kind == PlaybackSourceKind.Internal;

        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            await RefreshInternalMediaStateAsync(resolved);
            return;
        }

        if (resolved.Kind != PlaybackSourceKind.External || resolved.ExternalSession is null)
        {
            // No hay fuente válida: limpiar estado.
            _lastTrackId = string.Empty;
            _viewModel.IsInternalPlayerActive = false;
            _viewModel.SetCurrentArtwork(null);
            _accentColorService.ClearAccentColor();
            _viewModel.ClearMediaIdentity();
            return;
        }

        await RefreshExternalMediaStateAsync(resolved.ExternalSession);
    }

    /// <summary>
    /// Maneja el estado interno cuando el reproductor es la fuente activa.
    /// </summary>
    private async Task RefreshInternalMediaStateAsync(ResolvedPlaybackSource resolved)
    {
        var track = _playbackService.CurrentTrack;
        if (track is not null)
        {
            string trackId = track.FilePath + track.Title;
            if (!string.Equals(_lastTrackId, trackId, StringComparison.Ordinal))
            {
                BitmapImage? artwork = _libraryService.GetAlbumArt(track, MediaArtworkSize.MainCover);
                _viewModel?.SetCurrentArtwork(artwork);
                var colorResult = await _accentColorService.ProcessPlaybackAccentColorAsync(
                    PlaybackSourceKind.Internal,
                    "InternalPlayer",
                    track.Title,
                    track.Artist ?? string.Empty,
                    null,
                    artwork).ConfigureAwait(true);

                _lastTrackId = trackId;
            }

            _viewModel!.MediaSessionSupportsSeekbar = true;
            _viewModel.ClearMediaIdentity();
            return;
        }

        // No hay pista actual en reproductor interno.
        _lastTrackId = string.Empty;
        _viewModel?.SetCurrentArtwork(null);
        _accentColorService.ClearAccentColor();
        _viewModel!.MediaSessionSupportsSeekbar = true;
        _viewModel.ClearMediaIdentity();
    }

    /// <summary>
    /// Maneja el estado externo cuando una sesión SMTC es la fuente activa.
    /// </summary>
    private async Task RefreshExternalMediaStateAsync(MediaSession session)
    {
        var songInfo = await TryGetMediaPropertiesAsync(session.ControlSession);
        if (songInfo is null)
        {
            _lastTrackId = string.Empty;
            _viewModel?.SetCurrentArtwork(null);
            _accentColorService.ClearAccentColor();
            return;
        }

        var playbackInfo = session.ControlSession.SafeGetPlaybackInfo();
        string externalTrackId = (songInfo.Title ?? string.Empty) + (songInfo.Artist ?? string.Empty);
        if (!string.Equals(_lastTrackId, externalTrackId, StringComparison.Ordinal))
        {
            var thumbResult = await _mediaArtworkService.LoadThumbnailAsync(
                songInfo.Thumbnail,
                400,
                CancellationToken.None).ConfigureAwait(true);

            if (thumbResult.Image is BitmapImage bmp)
            {
                _viewModel?.SetCurrentArtwork(bmp);
            }

            var colorResult = await _accentColorService.ProcessPlaybackAccentColorAsync(
                PlaybackSourceKind.External,
                session.Id,
                songInfo.Title ?? string.Empty,
                songInfo.Artist ?? string.Empty,
                songInfo.Thumbnail,
                null).ConfigureAwait(true);

            _lastTrackId = externalTrackId;
        }

        var timeline = session.ControlSession.SafeGetTimelineProperties();
        bool supportsSeekbar =
            timeline is not null && timeline.MaxSeekTime.TotalSeconds >= 1;
        if (_viewModel!.MediaSessionSupportsSeekbar != supportsSeekbar)
        {
            _viewModel.MediaSessionSupportsSeekbar = supportsSeekbar;
            if (_settingsService.Current.SeekbarEnabled)
            {
                _ = _mediaFlyoutCoordinator.ShowAsync(forceShow: true);
            }
        }

        (string title, ImageSource? icon) =
            MediaPlayerData.getMediaPlayerData(session.Id);
        _viewModel.SetMediaIdentity(title, icon);
    }

    #endregion

    #region Internal Playback Engine Event Handlers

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
            // Iniciar/detener el temporizador de línea de tiempo independientemente de la visibilidad del flyout
            // para que la barra de progreso de la barra de tareas siempre refleje el estado real.
            SetInternalPlaybackState();
            if (_host?.IsVisible == true)
            {
                await RefreshMediaStateAsync();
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
            // Activar/desactivar el temporizador de línea de tiempo independientemente de la visibilidad del flyout
            // para que el widget de la barra de tareas siempre siga el estado de reproducción.
            SetInternalPlaybackState();
            if (_host?.IsVisible == true)
            {
                await RefreshMediaStateAsync();
            }
        });
    }

    #endregion

    #region External SMTC Session Event Handlers & Media Processing

    private void OnExternalPlaybackStateChanged(
        MediaSession mediaSession,
        GlobalSystemMediaTransportControlsSessionPlaybackInfo? playbackInfo = null) =>
        _asyncTaskRunner.Run(
            _ => OnExternalPlaybackStateChangedAsync(mediaSession, playbackInfo),
            CancellationToken.None,
            nameof(OnExternalPlaybackStateChanged));

    private async Task OnExternalPlaybackStateChangedAsync(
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
            if (_host?.IsVisible == true)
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

        var selectedPlaybackInfo = selected.ControlSession.SafeGetPlaybackInfo();
        var thumbnail = (await _mediaArtworkService.LoadThumbnailAsync(
            songInfo.Thumbnail,
            400,
            CancellationToken.None)).Image;
        _taskbarCoordinator.UpdateTaskbar();
        _nextUpCoordinator.RetryPendingExternal(
            selected.Id,
            songInfo.Title,
            songInfo.Artist,
            thumbnail,
            selectedPlaybackInfo?.PlaybackStatus ??
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed);

        // Activar/desactivar el temporizador de sondeo de línea de tiempo independientemente de la visibilidad del flyout.
        _timelineCoordinator.SetPlaybackState(selectedPlaybackInfo?.PlaybackStatus);
        if (_host?.IsVisible == true)
        {
            await RefreshMediaStateAsync();
        }
    }

    private void OnExternalMediaPropertyChanged(
        MediaSession mediaSession,
        GlobalSystemMediaTransportControlsSessionMediaProperties mediaProperties) =>
        _asyncTaskRunner.Run(
            _ => OnExternalMediaPropertyChangedAsync(mediaSession, mediaProperties),
            CancellationToken.None,
            nameof(OnExternalMediaPropertyChanged));

    private async Task OnExternalMediaPropertyChangedAsync(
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
            if (_host?.IsVisible == true)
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

        var playbackInfo = selected.ControlSession.SafeGetPlaybackInfo();
        if (playbackInfo is null)
        {
            return;
        }

        string fingerprint =
            $"External_{selected.Id}_{songInfo.Title}_{songInfo.Artist}_{playbackInfo.PlaybackStatus}";
        int thumbnailHash = songInfo.Thumbnail?.GetHashCode() ?? 0;
        if (_previousMediaProperty == fingerprint &&
            _previousMediaPropertyThumbnail == thumbnailHash)
        {
            return;
        }

        _previousMediaProperty = fingerprint;
        _previousMediaPropertyThumbnail = thumbnailHash;
        var thumbnail = (await _mediaArtworkService.LoadThumbnailAsync(
            songInfo.Thumbnail,
            400,
            CancellationToken.None)).Image;
        _taskbarCoordinator.UpdateTaskbar();
        PauseOtherSessionsIfNeeded(selected);
        _nextUpCoordinator.ShowExternalNowPlaying(
            selected.Id,
            songInfo.Title,
            songInfo.Artist,
            thumbnail,
            playbackInfo.PlaybackStatus,
            allowPending: true);

        // Sincronizar temporizador de línea de tiempo con el estado de reproducción real.
        _timelineCoordinator.SetPlaybackState(playbackInfo.PlaybackStatus);
        if (_host?.IsVisible == true)
        {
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

    private void OnExternalSessionClosed(MediaSession mediaSession) =>
        _asyncTaskRunner.Run(
            _ => OnExternalSessionClosedAsync(mediaSession),
            CancellationToken.None,
            nameof(OnExternalSessionClosed));

    private async Task OnExternalSessionClosedAsync(MediaSession mediaSession)
    {
        if (!ShouldHandleExternalSession(mediaSession))
        {
            return;
        }

        _taskbarCoordinator.UpdateTaskbar();
        if (_host?.IsVisible == true)
        {
            await RefreshMediaStateAsync();
        }
    }

    #endregion

    #region Session Arbitration, Multi-Session Concurrency & Filtering

    /// <summary>
    /// Determina si se debe manejar una sesión externa en función de la configuración.
    /// </summary>
    private bool ShouldHandleExternalSession(MediaSession mediaSession) =>
        !_externalMediaService.IsInternalSession(mediaSession) &&
        _settingsService.Current.SystemMediaControlEnabled;

    /// <summary>
    /// Pausa otras sesiones si la configuración lo permite y la sesión actual está reproduciendo.
    /// </summary>
    private void PauseOtherSessionsIfNeeded(MediaSession mediaSession)
    {
        if (_settingsService.Current.PauseOtherSessionsEnabled &&
            mediaSession.ControlSession.SafeGetPlaybackInfo()?.PlaybackStatus ==
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
        {
            _ = _externalMediaService.PauseOtherSessions(mediaSession);
        }
    }

    /// <summary>
    /// Establece el estado de reproducción del coordinador de línea de tiempo basado en el reproductor interno.
    /// </summary>
    private void SetInternalPlaybackState()
    {
        _timelineCoordinator.SetPlaybackState(
            _playbackService.IsPlaying
                ? GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
                : GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused);
    }

    #endregion

    #region Async Execution & Dispatcher Helpers

    /// <summary>
    /// Encola una acción asíncrona en el dispatcher de la ventana.
    /// </summary>
    private void Dispatch(Func<Task> action)
    {
        if (_host is null)
        {
            return;
        }
        _host.InvokeAsync(action);
    }

    /// <summary>
    /// Obtiene de forma segura las propiedades multimedia de una sesión SMTC.
    /// </summary>
    private static async Task<GlobalSystemMediaTransportControlsSessionMediaProperties?>
        TryGetMediaPropertiesAsync(GlobalSystemMediaTransportControlsSession? controlSession)
    {
        return await controlSession.SafeTryGetMediaPropertiesAsync().ConfigureAwait(false);
    }

    #endregion

    #region Resource Cleanup & Event Teardown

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

        _host = null;
        _viewModel = null;
    }
    #endregion
}
