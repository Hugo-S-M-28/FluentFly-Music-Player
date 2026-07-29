using WindowsMediaController;
using static WindowsMediaController.MediaManager;

namespace FluentFlyoutWPF.Classes;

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

    public ResolvedPlaybackSource(PlaybackSourceKind kind, MediaSession? externalSession = null)
    {
        Kind = kind;
        ExternalSession = externalSession;
    }
}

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
