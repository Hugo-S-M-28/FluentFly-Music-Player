using System;
using System.Threading.Tasks;
using Windows.Media.Control;
using WindowsMediaController;
using static WindowsMediaController.MediaManager;

namespace FluentFlyoutWPF.Contracts;

#region External Media Service Contract

public interface IExternalMediaService : IDisposable
{
    #region Manager State

    MediaManager? MediaManager { get; }

    #endregion

    #region Media Session Events

    event Action<MediaSession, GlobalSystemMediaTransportControlsSessionMediaProperties>? MediaPropertyChanged;
    event Action<MediaSession, GlobalSystemMediaTransportControlsSessionPlaybackInfo?>? PlaybackStateChanged;
    event Action<MediaSession, GlobalSystemMediaTransportControlsSessionTimelineProperties>? TimelinePropertyChanged;
    event Action<MediaSession>? SessionClosed;

    #endregion

    #region Service Lifecycle Operations

    void Initialize();
    void UpdateStateFromSettings();
    void Start();
    void Stop();

    #endregion

    #region Session Queries & Coordination

    MediaSession? GetPreferredSession();
    bool IsInternalSession(MediaSession session);
    bool IsSessionPlaying(MediaSession? session);
    Task PauseOtherSessions(MediaSession currentMediaSession);

    #endregion
}

#endregion
