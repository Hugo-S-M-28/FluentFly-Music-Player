using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using System;
using System.Threading;
using System.Windows;
using Windows.Media.Control;

namespace FluentFlyoutWPF.Services.Coordinators;

#region Playback Timeline Coordinator

public sealed class PlaybackTimelineCoordinator : IDisposable
{
    #region Dependencies & Coordinator State

    private readonly IPlaybackService _playbackService;
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly ISettingsService _settingsService;
    private readonly TaskbarIntegrationCoordinator _taskbarCoordinator;
    private readonly TimeProvider _timeProvider;

    private ITimer? _timer;
    private MainWindowViewModel? _viewModel;
    private Func<bool>? _isFlyoutVisible;
    private DateTimeOffset _lastPushedUpdate = DateTimeOffset.MinValue;
    private bool _isActive;

    #endregion

    #region Constructor & Initialization

    public PlaybackTimelineCoordinator(
        IPlaybackService playbackService,
        IPlaybackSourceResolver playbackSourceResolver,
        ISettingsService settingsService,
        TaskbarIntegrationCoordinator taskbarCoordinator,
        TimeProvider timeProvider)
    {
        _playbackService = playbackService;
        _playbackSourceResolver = playbackSourceResolver;
        _settingsService = settingsService;
        _taskbarCoordinator = taskbarCoordinator;
        _timeProvider = timeProvider;
    }

    #endregion

    #region View Model Attachment & Timer Setup

    public void Attach(
        MainWindowViewModel viewModel,
        Func<bool> isFlyoutVisible)
    {
        _viewModel = viewModel;
        _isFlyoutVisible = isFlyoutVisible;

        _timer = _timeProvider.CreateTimer(
            static state => ((PlaybackTimelineCoordinator)state!).RefreshInterpolatedTimeline(),
            this,
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);

        RefreshCurrentTimeline();
    }

    #endregion

    #region Playback State & Polling Loop

    public void SetPlaybackState(
        GlobalSystemMediaTransportControlsSessionPlaybackStatus? status)
    {
        if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
        {
            if (_isActive)
            {
                return;
            }

            _isActive = true;
            _timer?.Change(
                TimeSpan.Zero,
                TimeSpan.FromMilliseconds(300));

            return;
        }

        if (!_isActive)
        {
            return;
        }

        _isActive = false;
        _timer?.Change(
            Timeout.InfiniteTimeSpan,
            Timeout.InfiniteTimeSpan);
    }

    public void NotifyTimelineChanged()
    {
        _lastPushedUpdate = _timeProvider.GetUtcNow();
        RefreshCurrentTimeline();
    }

    #endregion

    #region Timeline Position Dispatching

    public void UpdateTimeline(
        TimeSpan position)
    {
        if (_viewModel is null)
        {
            return;
        }

        void Apply()
        {
            var maximum =
                TimeSpan.FromSeconds(_viewModel.NowPlaying.SeekMaximum);

            _viewModel.NowPlaying.UpdateTimeline(
                position,
                maximum);

            _taskbarCoordinator.TaskbarWindow?.UpdateProgress(
                position.TotalSeconds,
                _viewModel.NowPlaying.SeekMaximum);
        }

        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is null || dispatcher.CheckAccess())
        {
            Apply();
        }
        else
        {
            dispatcher.Invoke(Apply);
        }
    }

    #endregion

    #region Timeline Interpolation & Source Resolution

    private void RefreshInterpolatedTimeline()
    {
        if (_timeProvider.GetUtcNow() - _lastPushedUpdate < TimeSpan.FromSeconds(1.5))
        {
            return;
        }

        RefreshCurrentTimeline();
    }

    private void RefreshCurrentTimeline()
    {
        if (_viewModel is null ||
            !_settingsService.Current.SeekbarEnabled ||
            _isFlyoutVisible?.Invoke() != true ||
            _viewModel.IsSeekingFromShell)
        {
            return;
        }

        var resolved = _playbackSourceResolver.Resolve();

        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            UpdateTimeline(_playbackService.CurrentPosition);

            if (_playbackService.TotalDuration > TimeSpan.Zero &&
                _playbackService.CurrentPosition >= _playbackService.TotalDuration)
            {
                SetPlaybackState(
                    GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed);
            }

            return;
        }

        if (resolved.Kind != PlaybackSourceKind.External ||
            resolved.ExternalSession is null)
        {
            return;
        }

        var controlSession =
            resolved.ExternalSession.ControlSession;

        if (controlSession is null)
        {
            return;
        }

        var timeline =
            controlSession.SafeGetTimelineProperties();

        if (timeline is null)
        {
            return;
        }

        var position = timeline.Position;

        var playbackInfo = controlSession.SafeGetPlaybackInfo();
        if (playbackInfo?.PlaybackStatus ==
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
        {
            position +=
                _timeProvider.GetUtcNow().LocalDateTime -
                timeline.LastUpdatedTime.DateTime;
        }

        if (position > timeline.EndTime)
        {
            SetPlaybackState(
                GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed);

            return;
        }

        UpdateTimeline(position);
    }

    #endregion

    #region Coordinator Disposal

    public void Dispose()
    {
        _timer?.Dispose();
        _timer = null;
        _viewModel = null;
        _isFlyoutVisible = null;
    }

    #endregion
}

#endregion
