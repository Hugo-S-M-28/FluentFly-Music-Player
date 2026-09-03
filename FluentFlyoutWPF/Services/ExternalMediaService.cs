using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Linq;
using System.Threading.Tasks;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models.Messages;
using Windows.Media.Control;
using WindowsMediaController;
using static WindowsMediaController.MediaManager;

namespace FluentFlyoutWPF.Services;

public class ExternalMediaService : IExternalMediaService
{
    #region External Session State & Service Dependencies

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly ISettingsService _settingsService;
    private readonly IMessenger _messenger;
    private static readonly string _ownProcessName = Process.GetCurrentProcess().ProcessName;
    private static readonly string[] _ownSessionKeywords =
    [
        _ownProcessName,
        "FluentFlyout",
        "FluentFlyoutWPF",
        "FluentFlyoutAuthors.FluentFlyout"
    ];

    private static readonly string[] _ignoredSessionKeywords =
    [
        "ScreenSketch",
        "SnippingTool",
        "XboxGamingOverlay",
        "SearchApp",
        "SearchHost",
        "ShellExperienceHost",
        "StartMenuExperienceHost",
        "SystemSettings",
        "TextInputHost"
    ];

    private string? _lastPreferredSessionId;
    private string? _manuallySelectedSessionId;
    public MediaManager? MediaManager { get; private set; }
    private bool _isStarted;

    public event Action<MediaSession, GlobalSystemMediaTransportControlsSessionMediaProperties>? MediaPropertyChanged;
    public event Action<MediaSession, GlobalSystemMediaTransportControlsSessionPlaybackInfo?>? PlaybackStateChanged;
    public event Action<MediaSession, GlobalSystemMediaTransportControlsSessionTimelineProperties>? TimelinePropertyChanged;
    public event Action<MediaSession>? SessionOpened;
    public event Action<MediaSession>? SessionClosed;
    public event EventHandler? PreferredSessionChanged;

    internal string? SelectedSessionId => _manuallySelectedSessionId ?? _lastPreferredSessionId;
    internal bool IsManualSelectionActive => _manuallySelectedSessionId is not null;

    public ExternalMediaService(
        ISettingsService settingsService,
        IMessenger messenger)
    {
        _settingsService = settingsService;
        _messenger = messenger;
    }

    #endregion

    #region Service Lifecycle (Start, Stop, Initialize)

    public void Initialize()
    {
        UpdateStateFromSettings();
    }

    public void UpdateStateFromSettings()
    {
        if (_settingsService.Current.SystemMediaControlEnabled)
        {
            if (!_isStarted)
            {
                Start();
            }
        }
        else
        {
            if (_isStarted)
            {
                Stop();
            }

            _messenger.Send(new UpdateTaskbarMessage());
        }
    }

    public void Start()
    {
        if (_isStarted)
        {
            return;
        }

        try
        {
            MediaManager = new MediaManager();
            MediaManager.OnAnyMediaPropertyChanged += OnAnyMediaPropertyChanged;
            MediaManager.OnAnyPlaybackStateChanged += OnAnyPlaybackStateChanged;
            MediaManager.OnAnyTimelinePropertyChanged += OnAnyTimelinePropertyChanged;
            MediaManager.OnAnySessionOpened += OnAnySessionOpened;
            MediaManager.OnAnySessionClosed += OnAnySessionClosed;
            MediaManager.Start();
            _isStarted = true;
            Logger.Info("External media manager started");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to start MediaManager");
        }
    }

    public void Stop()
    {
        if (!_isStarted || MediaManager == null)
        {
            return;
        }

        try
        {
            MediaManager.OnAnyMediaPropertyChanged -= OnAnyMediaPropertyChanged;
            MediaManager.OnAnyPlaybackStateChanged -= OnAnyPlaybackStateChanged;
            MediaManager.OnAnyTimelinePropertyChanged -= OnAnyTimelinePropertyChanged;
            MediaManager.OnAnySessionOpened -= OnAnySessionOpened;
            MediaManager.OnAnySessionClosed -= OnAnySessionClosed;
            MediaManager.Dispose();
            MediaManager = null;
            _isStarted = false;
            _lastPreferredSessionId = null;
            _manuallySelectedSessionId = null;
            Logger.Info("External media manager stopped");
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Error while disposing MediaManager");
        }
    }

    #endregion

    #region Preferred Session Selection & Scoring Logic

    public MediaSession? GetPreferredSession()
    {
        if (MediaManager == null || !_isStarted)
        {
            return null;
        }

        if (!_settingsService.Current.SystemMediaControlEnabled)
        {
            return null;
        }

        IReadOnlyList<MediaSession> candidates = GetExternalSessions();
        if (candidates.Count == 0)
        {
            Logger.Debug("GetPreferredSession: no external session candidates available.");
            TrackPreferredSession(null);
            return null;
        }

        if (_manuallySelectedSessionId is not null)
        {
            MediaSession? manuallySelected = candidates.FirstOrDefault(session =>
                string.Equals(session.Id, _manuallySelectedSessionId, StringComparison.OrdinalIgnoreCase));
            if (manuallySelected is not null)
            {
                TrackPreferredSession(manuallySelected);
                return manuallySelected;
            }

            _manuallySelectedSessionId = null;
            PreferredSessionChanged?.Invoke(this, EventArgs.Empty);
        }

        MediaSession? focusedSession = null;
        try
        {
            focusedSession = MediaManager.GetFocusedSession();
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Failed to read focused session");
        }

        MediaSession? bestSession = null;
        int bestScore = int.MinValue;

        foreach (MediaSession session in candidates)
        {
            var playbackInfo = session.ControlSession.SafeGetPlaybackInfo();
            bool isFocused = focusedSession != null && string.Equals(session.Id, focusedSession.Id, StringComparison.OrdinalIgnoreCase);
            int score = CalculateSessionScore(
                session.Id,
                isFocused,
                playbackInfo?.PlaybackStatus ?? GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed,
                playbackInfo?.Controls?.IsPauseEnabled ?? false,
                playbackInfo?.Controls?.IsPlayEnabled ?? false,
                playbackInfo?.Controls?.IsNextEnabled ?? false,
                playbackInfo?.Controls?.IsPreviousEnabled ?? false);

            Logger.Debug(
                "External session candidate: {SessionId}; Score={Score}; Focused={Focused}; Status={Status}; Controls=[Play:{Play}, Pause:{Pause}, Next:{Next}, Previous:{Previous}]",
                session.Id,
                score,
                isFocused,
                playbackInfo?.PlaybackStatus,
                playbackInfo?.Controls?.IsPlayEnabled ?? false,
                playbackInfo?.Controls?.IsPauseEnabled ?? false,
                playbackInfo?.Controls?.IsNextEnabled ?? false,
                playbackInfo?.Controls?.IsPreviousEnabled ?? false);

            if (score > bestScore)
            {
                bestScore = score;
                bestSession = session;
            }
        }

        TrackPreferredSession(bestSession);
        return bestSession;
    }

    internal bool SelectPreferredSession(string sessionId)
    {
        MediaSession? session = GetExternalSessions().FirstOrDefault(candidate =>
            string.Equals(candidate.Id, sessionId, StringComparison.OrdinalIgnoreCase));
        if (session is null)
            return false;

        bool changed = !string.Equals(_manuallySelectedSessionId, session.Id, StringComparison.OrdinalIgnoreCase);
        _manuallySelectedSessionId = session.Id;
        TrackPreferredSession(session);
        if (changed)
            PreferredSessionChanged?.Invoke(this, EventArgs.Empty);
        return true;
    }

    internal void ClearPreferredSessionSelection()
    {
        if (_manuallySelectedSessionId is null)
            return;

        _manuallySelectedSessionId = null;
        PreferredSessionChanged?.Invoke(this, EventArgs.Empty);
    }

    internal static int CalculateSessionScore(
        string sessionId,
        bool isFocused,
        GlobalSystemMediaTransportControlsSessionPlaybackStatus playbackStatus,
        bool canPause,
        bool canPlay,
        bool canNext,
        bool canPrevious)
    {
        int score = playbackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing ? 1000 : 0;

        if (canPause)
        {
            score += 20;
        }

        if (canPlay)
        {
            score += 20;
        }

        if (canNext)
        {
            score += 10;
        }

        if (canPrevious)
        {
            score += 10;
        }

        if (isFocused)
        {
            score += 100;
        }

        if (string.IsNullOrWhiteSpace(sessionId))
        {
            score -= 50;
        }

        return score;
    }

    private void TrackPreferredSession(MediaSession? session)
    {
        string? sessionId = session?.Id;
        if (string.Equals(_lastPreferredSessionId, sessionId, StringComparison.OrdinalIgnoreCase))
        {
            return;
        }

        _lastPreferredSessionId = sessionId;
        PreferredSessionChanged?.Invoke(this, EventArgs.Empty);

        if (sessionId == null)
        {
            Logger.Info("Active external session changed: none");
        }
        else
        {
            Logger.Info("Active external session changed: {SessionId}", sessionId);
        }
    }

    #endregion

    #region Session Queries & Playback Controls

    public bool IsInternalSession(MediaSession session)
    {
        return IsOwnSessionId(session.Id);
    }

    public bool IsSessionPlaying(MediaSession? session)
    {
        if (session == null)
        {
            return false;
        }

        try
        {
            return session.ControlSession.SafeGetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Failed to inspect external session playback status for {SessionId}", session.Id);
            return false;
        }
    }

    public async Task PauseOtherSessions(MediaSession currentMediaSession)
    {
        if (MediaManager == null || !_settingsService.Current.PauseOtherSessionsEnabled)
        {
            return;
        }

        var tasks = MediaManager.CurrentMediaSessions.Values
            .Where(session => session.Id != currentMediaSession.Id &&
                              !IsInternalSession(session) &&
                              session.ControlSession.SafeGetPlaybackInfo()?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            .Select(session => session.ControlSession.SafeTryPauseAsync());

        await Task.WhenAll(tasks);
    }

    internal IReadOnlyList<MediaSession> GetExternalSessions()
    {
        if (MediaManager == null || !_isStarted)
        {
            return Array.Empty<MediaSession>();
        }

        return MediaManager.CurrentMediaSessions.Values
            .Where(session => !IsIgnoredSessionId(session.Id))
            .ToList();
    }

    internal static bool IsOwnSessionId(string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return false;
        }

        return _ownSessionKeywords.Any(keyword => sessionId.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    internal static bool IsIgnoredSessionId(string? sessionId)
    {
        if (string.IsNullOrWhiteSpace(sessionId))
        {
            return true;
        }

        if (IsOwnSessionId(sessionId))
        {
            return true;
        }

        return _ignoredSessionKeywords.Any(keyword => sessionId.Contains(keyword, StringComparison.OrdinalIgnoreCase));
    }

    #endregion

    #region MediaManager Event Relays

    private void OnAnyMediaPropertyChanged(
        MediaSession session,
        GlobalSystemMediaTransportControlsSessionMediaProperties properties) =>
        MediaPropertyChanged?.Invoke(session, properties);

    private void OnAnyPlaybackStateChanged(
        MediaSession session,
        GlobalSystemMediaTransportControlsSessionPlaybackInfo? playbackInfo) =>
        PlaybackStateChanged?.Invoke(session, playbackInfo);

    private void OnAnyTimelinePropertyChanged(
        MediaSession session,
        GlobalSystemMediaTransportControlsSessionTimelineProperties properties) =>
        TimelinePropertyChanged?.Invoke(session, properties);

    private void OnAnySessionOpened(MediaSession session) =>
        SessionOpened?.Invoke(session);

    private void OnAnySessionClosed(MediaSession session) =>
        SessionClosed?.Invoke(session);

    #endregion

    #region Resource Cleanup & MediaManager Teardown

    public void Dispose()
    {
        Stop();
    }

    #endregion
}
