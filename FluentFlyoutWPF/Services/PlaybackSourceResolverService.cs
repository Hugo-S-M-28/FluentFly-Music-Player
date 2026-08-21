using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using static WindowsMediaController.MediaManager;

namespace FluentFlyoutWPF.Services;

#region Playback Source Kind & Resolution Results

public enum PlaybackSourceKind
{
    None,
    Internal,
    External
}

public sealed class ResolvedPlaybackSource
{
    public PlaybackSourceKind Kind { get; }
    public MediaSession? ExternalSession { get; }

    public ResolvedPlaybackSource(
        PlaybackSourceKind kind,
        MediaSession? externalSession = null)
    {
        Kind = kind;
        ExternalSession = externalSession;
    }
}

#endregion

#region Functional Resolution Logic

public static class PlaybackSourceResolver
{
    internal static PlaybackSourceKind ResolveKind(
        bool internalEnabled,
        bool internalIsPlaying,
        bool internalHasTrack,
        bool externalExists,
        bool externalIsPlaying)
    {
        if (internalEnabled && internalIsPlaying)
        {
            return PlaybackSourceKind.Internal;
        }

        if (externalExists && externalIsPlaying)
        {
            return PlaybackSourceKind.External;
        }

        if (internalEnabled && internalHasTrack)
        {
            return PlaybackSourceKind.Internal;
        }

        if (externalExists)
        {
            return PlaybackSourceKind.External;
        }

        return PlaybackSourceKind.None;
    }
}

#endregion

#region Playback Source Resolver Service Implementation

public sealed class PlaybackSourceResolverService : IPlaybackSourceResolver
{
    #region Dependencies & Lifetime

    private readonly ISettingsService _settingsService;
    private readonly IPlaybackService _playbackService;
    private readonly IExternalMediaService _externalMediaService;

    #endregion

    #region Constructor & Initialization

    public PlaybackSourceResolverService(
        ISettingsService settingsService,
        IPlaybackService playbackService,
        IExternalMediaService externalMediaService)
    {
        _settingsService = settingsService;
        _playbackService = playbackService;
        _externalMediaService = externalMediaService;
    }

    #endregion

    #region Source Resolution

    public ResolvedPlaybackSource Resolve()
    {
        bool internalEnabled =
            _settingsService.Current.InternalPlayerEnabled;

        bool internalIsPlaying =
            internalEnabled && _playbackService.IsPlaying;

        bool internalHasTrack =
            internalEnabled && _playbackService.CurrentTrack != null;

        MediaSession? externalSession =
            _externalMediaService.GetPreferredSession();

        bool externalExists =
            externalSession != null;

        bool externalIsPlaying =
            _externalMediaService.IsSessionPlaying(externalSession);

        PlaybackSourceKind kind =
            PlaybackSourceResolver.ResolveKind(
                internalEnabled,
                internalIsPlaying,
                internalHasTrack,
                externalExists,
                externalIsPlaying);

        return kind == PlaybackSourceKind.External
            ? new ResolvedPlaybackSource(kind, externalSession)
            : new ResolvedPlaybackSource(kind);
    }

    #endregion
}

#endregion
