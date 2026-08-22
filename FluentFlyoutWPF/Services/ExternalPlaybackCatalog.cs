using System.Windows;
using System.Windows.Media;
using System.Runtime.InteropServices;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models.PagesModels;
using Windows.Media.Control;
using WindowsMediaController;
using static WindowsMediaController.MediaManager;

namespace FluentFlyoutWPF.Services;

public sealed class ExternalPlaybackCatalog : IExternalPlaybackCatalog
{
    #region Catalog State & Service Dependencies

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly ExternalMediaService _mediaService;
    private readonly IMediaArtworkService _artworkService;
    private bool _isActive;

    public ExternalPlaybackCatalog(
        ExternalMediaService mediaService,
        IMediaArtworkService artworkService)
    {
        _mediaService = mediaService;
        _artworkService = artworkService;
    }

    #endregion

    #region Service Lifecycle & Event Wiring

    public event EventHandler? SessionsChanged;
    public event EventHandler? SelectedSessionChanged;

    public string? SelectedSessionId => _mediaService.SelectedSessionId;
    public bool IsManualSelectionActive => _mediaService.IsManualSelectionActive;

    public void Activate()
    {
        if (_isActive)
            return;

        _mediaService.MediaPropertyChanged += OnMediaPropertyChanged;
        _mediaService.PlaybackStateChanged += OnPlaybackStateChanged;
        _mediaService.TimelinePropertyChanged += OnTimelinePropertyChanged;
        _mediaService.SessionOpened += OnSessionOpened;
        _mediaService.SessionClosed += OnSessionClosed;
        _mediaService.PreferredSessionChanged += OnPreferredSessionChanged;
        _isActive = true;
    }

    public void Deactivate()
    {
        if (!_isActive)
            return;

        _mediaService.MediaPropertyChanged -= OnMediaPropertyChanged;
        _mediaService.PlaybackStateChanged -= OnPlaybackStateChanged;
        _mediaService.TimelinePropertyChanged -= OnTimelinePropertyChanged;
        _mediaService.SessionOpened -= OnSessionOpened;
        _mediaService.SessionClosed -= OnSessionClosed;
        _mediaService.PreferredSessionChanged -= OnPreferredSessionChanged;
        _isActive = false;
    }

    #endregion

    #region Session Enumeration & SMTC Aggregation

    public Task<IReadOnlyList<ExternalPlaybackSessionInfo>> GetSessionsAsync(CancellationToken cancellationToken)
    {
        if (Application.Current?.Dispatcher is { } dispatcher && !dispatcher.CheckAccess())
        {
            return dispatcher.InvokeAsync(
                    () => GetSessionsOnUiThreadAsync(cancellationToken))
                .Task
                .Unwrap();
        }

        return GetSessionsOnUiThreadAsync(cancellationToken);
    }

    private async Task<IReadOnlyList<ExternalPlaybackSessionInfo>> GetSessionsOnUiThreadAsync(
        CancellationToken cancellationToken)
    {
        IReadOnlyList<MediaSession> sessions;
        try
        {
            sessions = _mediaService.GetExternalSessions();
        }
        catch (COMException ex) when (IsTransientMediaSessionException(ex))
        {
            Logger.Debug(ex,
                "External media session catalog is temporarily unavailable. HResult=0x{HResult:X8}",
                ex.HResult);
            throw new ExternalPlaybackCatalogUnavailableException(
                "The Windows media session catalog is temporarily unavailable.",
                ex);
        }

        // Reading the preferred session can enumerate and inspect every SMTC
        // session again. Use the already tracked identifier so one stale
        // session cannot invalidate the entire catalog refresh.
        string? selectedSessionId = _mediaService.SelectedSessionId;
        var result = new List<ExternalPlaybackSessionInfo>(sessions.Count);

        foreach (MediaSession session in sessions)
        {
            if (cancellationToken.IsCancellationRequested)
                return result;

            try
            {
                GlobalSystemMediaTransportControlsSessionMediaProperties? media =
                    await session.ControlSession
                        .TryGetMediaPropertiesAsync()
                        // Do not forward the refresh token into the WinRT
                        // operation. SMTC events arrive in bursts and routinely
                        // supersede a refresh; canceling the underlying COM
                        // task turns that normal coalescing into a visible
                        // TaskCanceledException. The result is discarded by
                        // the token checks immediately before and after this
                        // await instead.
                        .AsTask();
                if (cancellationToken.IsCancellationRequested)
                    return result;

                GlobalSystemMediaTransportControlsSessionPlaybackInfo playback =
                    session.ControlSession.GetPlaybackInfo();
                GlobalSystemMediaTransportControlsSessionTimelineProperties timeline =
                    session.ControlSession.GetTimelineProperties();
                GlobalSystemMediaTransportControlsSessionPlaybackControls controls = playback.Controls;
                var artwork = (await _artworkService.LoadThumbnailAsync(
                    media?.Thumbnail,
                    MediaArtworkSize.FullResolution,
                    cancellationToken).ConfigureAwait(true)).Image;
                if (cancellationToken.IsCancellationRequested)
                    return result;

                bool hasMediaInfo = media is not null &&
                    (!string.IsNullOrWhiteSpace(media.Title) ||
                     !string.IsNullOrWhiteSpace(media.Artist) ||
                     !string.IsNullOrWhiteSpace(media.AlbumTitle));

                bool hasPlaybackControls = controls.IsPlayEnabled ||
                    controls.IsPauseEnabled ||
                    controls.IsNextEnabled ||
                    controls.IsPreviousEnabled;

                bool isPlaying = playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;

                if (!hasMediaInfo && !hasPlaybackControls && !isPlaying)
                {
                    continue;
                }

                TimeSpan duration = ExternalHomePageModel.CalculateDuration(
                    timeline.StartTime,
                    timeline.EndTime,
                    timeline.MaxSeekTime);
                TimeSpan position = ExternalHomePageModel.CalculatePosition(
                    timeline.Position,
                    timeline.StartTime,
                    timeline.EndTime,
                    timeline.MaxSeekTime,
                    timeline.LastUpdatedTime,
                    isPlaying,
                    DateTimeOffset.Now);
                PackageApplicationMetadata? packageMetadata =
                    await PackageDisplayNameResolver
                        .TryResolveMetadataAsync(session.Id)
                        .ConfigureAwait(true);
                if (cancellationToken.IsCancellationRequested)
                    return result;

                var (appTitle, processIcon) = MediaPlayerData.getMediaPlayerData(session.Id);
                ImageSource? applicationIcon = ShouldPreferPackageIcon(
                    session.Id,
                    hasProcessIcon: processIcon is not null,
                    hasPackageIcon: packageMetadata?.Icon is not null)
                        ? packageMetadata!.Icon
                        : processIcon ?? packageMetadata?.Icon;
                string appName = packageMetadata?.DisplayName
                    ?? GetApplicationName(session.Id);
                if ((string.Equals(appName, session.Id, StringComparison.OrdinalIgnoreCase) ||
                     appName.Contains('_')) &&
                    !string.IsNullOrWhiteSpace(appTitle) &&
                    !string.Equals(appTitle, session.Id, StringComparison.OrdinalIgnoreCase))
                {
                    appName = appTitle;
                }

                result.Add(new ExternalPlaybackSessionInfo(
                    session.Id,
                    appName,
                    media?.Title ?? string.Empty,
                    media?.Artist ?? string.Empty,
                    media?.AlbumTitle ?? string.Empty,
                    ApplicationIcon: applicationIcon,
                    Artwork: artwork,
                    new ExternalPlaybackState(
                        HasMedia: media is not null,
                        IsPlaying: playback.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing,
                        CanNext: controls.IsNextEnabled,
                        CanPrevious: controls.IsPreviousEnabled,
                        Position: position,
                        Duration: duration),
                    CanSeek: controls.IsPlaybackPositionEnabled,
                    CanShuffle: controls.IsShuffleEnabled,
                    CanRepeat: controls.IsRepeatEnabled,
                    IsSelected: string.Equals(session.Id, selectedSessionId, StringComparison.OrdinalIgnoreCase)));
            }
            catch (OperationCanceledException ex) when (!cancellationToken.IsCancellationRequested)
            {
                // Windows can cancel one stale SMTC session independently of
                // the page refresh. Keep enumerating the remaining sessions so
                // the interface does not briefly appear empty.
                Logger.Debug(ex,
                    "Skipping canceled external media session {SessionId}.",
                    session.Id);
            }
            catch (OperationCanceledException)
            {
                // A newer page refresh superseded this catalog request.
                return result;
            }
            catch (COMException ex) when (IsTransientMediaSessionException(ex))
            {
                // Windows may retain a session briefly after its application,
                // audio device, or remote endpoint disappears. Skip only that
                // session and keep the rest of the catalog usable.
                Logger.Debug(ex,
                    "Skipping unavailable external media session {SessionId}. HResult=0x{HResult:X8}",
                    session.Id,
                    ex.HResult);
            }
            catch (Exception ex)
            {
                Logger.Debug(ex,
                    "Skipping external media session {SessionId} because its metadata could not be read.",
                    session.Id);
            }
        }

        return result;
    }

    internal static bool IsTransientMediaSessionException(COMException exception) =>
        exception.HResult is
            unchecked((int)0x80070015) or // ERROR_NOT_READY
            unchecked((int)0x80070490) or // ERROR_NOT_FOUND
            unchecked((int)0x800706BA) or // RPC_S_SERVER_UNAVAILABLE
            unchecked((int)0x800706BE) or // RPC_S_CALL_FAILED
            unchecked((int)0x80010108) or // RPC_E_DISCONNECTED
            unchecked((int)0x8001010E);   // RPC_E_WRONG_THREAD

    #endregion

    #region Application Metadata & Icon Resolution

    internal static bool ShouldPreferPackageIcon(
        string sessionId,
        bool hasProcessIcon,
        bool hasPackageIcon)
    {
        if (!hasPackageIcon)
            return false;

        if (!hasProcessIcon)
            return true;

        string? packageFamilyName =
            PackageDisplayNameResolver.GetPackageFamilyName(sessionId);

        // Microsoft inbox applications often expose a generic process icon
        // through SMTC, while their package manifest contains the correct
        // product icon. Third-party applications such as Spotify already
        // provide a better process icon, so preserve it when available.
        return packageFamilyName?.StartsWith(
            "Microsoft.",
            StringComparison.OrdinalIgnoreCase) == true;
    }

    internal static string GetApplicationName(string sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
            return string.Empty;

        string value = sessionId;
        int packageSeparator = value.IndexOf('!');
        if (packageSeparator > 0)
            value = value[..packageSeparator];

        int pathSeparator = Math.Max(value.LastIndexOf('\\'), value.LastIndexOf('/'));
        if (pathSeparator >= 0 && pathSeparator < value.Length - 1)
            value = value[(pathSeparator + 1)..];

        value = value.EndsWith(".exe", StringComparison.OrdinalIgnoreCase)
            ? value[..^4]
            : value;

        if (value.StartsWith("SpotifyAB.SpotifyMusic", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("Spotify", StringComparison.OrdinalIgnoreCase))
        {
            return "Spotify";
        }

        if (value.Equals("wmplayer", StringComparison.OrdinalIgnoreCase))
        {
            return "Windows Media Player Legacy";
        }

        if (value.StartsWith("Microsoft.ZuneMusic", StringComparison.OrdinalIgnoreCase) ||
            value.StartsWith("Microsoft.Windows.MediaPlayer", StringComparison.OrdinalIgnoreCase) ||
            value.Equals("ZuneMusic", StringComparison.OrdinalIgnoreCase))
        {
            return "Windows Media Player";
        }

        if (value.StartsWith("Microsoft.ZuneVideo", StringComparison.OrdinalIgnoreCase))
        {
            return "Movies & TV";
        }

        if (value.StartsWith("Microsoft.ScreenSketch", StringComparison.OrdinalIgnoreCase))
        {
            return "Snipping Tool";
        }

        return value.Equals("MSEdge", StringComparison.OrdinalIgnoreCase) ||
               value.StartsWith("Microsoft.MicrosoftEdge", StringComparison.OrdinalIgnoreCase)
            ? "Microsoft Edge"
            : value;
    }

    #endregion

    #region Session Selection & Management

    public bool SelectSession(string sessionId)
    {
        bool selected = _mediaService.SelectPreferredSession(sessionId);
        if (selected)
            SelectedSessionChanged?.Invoke(this, EventArgs.Empty);
        return selected;
    }

    public void ClearSelection()
    {
        _mediaService.ClearPreferredSessionSelection();
        SelectedSessionChanged?.Invoke(this, EventArgs.Empty);
    }

    #endregion

    #region Global Media Session Reactive Event Handlers

    private void OnMediaPropertyChanged(MediaSession _, GlobalSystemMediaTransportControlsSessionMediaProperties __) =>
        SessionsChanged?.Invoke(this, EventArgs.Empty);

    private void OnPlaybackStateChanged(MediaSession _, GlobalSystemMediaTransportControlsSessionPlaybackInfo? __) =>
        SessionsChanged?.Invoke(this, EventArgs.Empty);

    private void OnTimelinePropertyChanged(MediaSession _, GlobalSystemMediaTransportControlsSessionTimelineProperties __) =>
        SessionsChanged?.Invoke(this, EventArgs.Empty);

    private void OnSessionOpened(MediaSession _) => SessionsChanged?.Invoke(this, EventArgs.Empty);

    private void OnSessionClosed(MediaSession _) => SessionsChanged?.Invoke(this, EventArgs.Empty);

    private void OnPreferredSessionChanged(object? sender, EventArgs args) =>
        SelectedSessionChanged?.Invoke(this, EventArgs.Empty);

    #endregion
}

#region Custom Domain Exceptions & Diagnostics

public sealed class ExternalPlaybackCatalogUnavailableException : Exception
{
    public ExternalPlaybackCatalogUnavailableException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}

#endregion
