using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Media;
using Windows.Media.Control;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Views.Windows;
using FluentFlyoutWPF.Views.Controls;

namespace FluentFlyoutWPF.Services.Coordinators;

public class TaskbarIntegrationCoordinator : IDisposable
{
    #region Taskbar Coordinator State & Dependencies

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    private readonly IWindowManager _windowManager;
    private readonly IPlaybackService _playbackService;
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly ILibraryService _libraryService;
    private readonly IMediaArtworkService _mediaArtworkService;
    private readonly PlaybackAccentColorService _accentColorService;
    private ITaskbarWindowHost? _taskbarWindow;
    private Action<SolidColorBrush?, bool> _applyAccent = static (_, _) => { };

    public ITaskbarWindowHost? TaskbarWindow => _taskbarWindow;

    public TaskbarIntegrationCoordinator(
        IWindowManager windowManager,
        IPlaybackService playbackService,
        IPlaybackSourceResolver playbackSourceResolver,
        ILibraryService libraryService,
        IMediaArtworkService mediaArtworkService,
        PlaybackAccentColorService accentColorService)
    {
        _windowManager = windowManager;
        _playbackService = playbackService;
        _playbackSourceResolver = playbackSourceResolver;
        _libraryService = libraryService;
        _mediaArtworkService = mediaArtworkService;
        _accentColorService = accentColorService;
    }

    public void AttachAccentSink(Action<SolidColorBrush?, bool> applyAccent)
    {
        _applyAccent = applyAccent;
    }

    #endregion

    #region Taskbar Window Lifecycle & Re-anchoring

    public void Initialize()
    {
        _taskbarWindow = _windowManager.ShowTaskbarWindow();
        UpdateTaskbar();
    }

    public void RecreateTaskbarWindow()
    {
        try
        {
            Logger.Info("Recreating Taskbar Widget window");

            if (_taskbarWindow != null)
            {
                try
                {
                    _taskbarWindow.Close();
                }
                catch (Exception ex)
                {
                    Logger.Debug(ex, "Ignored error during TaskbarWindow close");
                }
                _taskbarWindow = null;
            }

            _taskbarWindow = _windowManager.RecreateTaskbarWindow();
            UpdateTaskbar();

            Logger.Info("Taskbar Widget window recreated successfully");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to recreate Taskbar Widget window");
        }
    }

    #endregion

    #region Explorer Restart State

    public void SetExplorerRestarting(bool isRestarting)
    {
        if (_taskbarWindow is not null)
        {
            _taskbarWindow.SetExplorerRestarting(isRestarting);
        }
    }

    #endregion

    #region Playback Presentation & Accent Synchronization

    public void UpdateTaskbar()
    {
        _ = UpdateTaskbarAsync();
    }

    public Task UpdateTaskbarAsync()
    {
        ITaskbarWindowHost? taskbarWindow = _taskbarWindow;
        if (taskbarWindow is null)
        {
            return Task.CompletedTask;
        }

        if (!taskbarWindow.HasThreadAccess())
        {
            return taskbarWindow.InvokeAsync(
                () => UpdateTaskbarOnUiThreadAsync(taskbarWindow));
        }

        return UpdateTaskbarOnUiThreadAsync(taskbarWindow);
    }

    private async Task UpdateTaskbarOnUiThreadAsync(ITaskbarWindowHost taskbarWindow)
    {
        if (!ReferenceEquals(_taskbarWindow, taskbarWindow))
        {
            return;
        }

        var resolved = _playbackSourceResolver.Resolve();

        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            var track = _playbackService.CurrentTrack;
            if (track != null)
            {
                var playbackStatus = _playbackService.IsPlaying ? 
                    GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing : 
                    GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused;
                
                BitmapImage? artwork = _libraryService.GetAlbumArt(track, FluentFlyoutWPF.Contracts.MediaArtworkSize.MainCover);

                var colorResult = await _accentColorService.ProcessPlaybackAccentColorAsync(
                    PlaybackSourceKind.Internal,
                    "InternalPlayer",
                    track.Title,
                    track.Artist ?? string.Empty,
                    null,
                    artwork);

                if (!colorResult.IsCurrent)
                    return;

                _applyAccent(colorResult.AccentBrush, true);
                
                await taskbarWindow.UpdatePlaybackAsync(
                    track.Title,
                    track.FullArtistDisplay,
                    artwork,
                    playbackStatus,
                    null);
                return;
            }
        }
        else if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var focusedSession = resolved.ExternalSession;
            try
            {
                var songInfo = await focusedSession.ControlSession.SafeTryGetMediaPropertiesAsync();
                if (songInfo is null)
                {
                    return;
                }

                var playbackInfo = focusedSession.ControlSession.SafeGetPlaybackInfo();
                if (playbackInfo is null)
                {
                    return;
                }

                var colorResult = await _accentColorService.ProcessPlaybackAccentColorAsync(
                    PlaybackSourceKind.External,
                    focusedSession.Id,
                    songInfo.Title,
                    songInfo.Artist,
                    songInfo.Thumbnail,
                    null);

                if (!colorResult.IsCurrent)
                    return;

                var thumbnail = (await _mediaArtworkService.LoadThumbnailAsync(
                    songInfo.Thumbnail,
                    400,
                    CancellationToken.None)).Image;
                _applyAccent(colorResult.AccentBrush, true);
                await taskbarWindow.UpdatePlaybackAsync(
                    songInfo.Title,
                    songInfo.Artist,
                    thumbnail,
                    playbackInfo.PlaybackStatus,
                    playbackInfo.Controls);
                return;
            }
            catch (Exception ex) when (SmtcExtensions.IsTransientMediaSessionException(ex))
            {
                Logger.Debug(ex, "External media session ended during taskbar refresh.");
            }
        }

        // If no media is found, clear the taskbar widget
        await taskbarWindow.UpdatePlaybackAsync(
            "-",
            "-",
            null,
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed);
    }

    #endregion

    #region Resource Cleanup & Coordinator Teardown

    public void Dispose()
    {
        try
        {
            if (_taskbarWindow?.IsLoaded == true)
            {
                _taskbarWindow.Close();
            }
        }
        catch (Exception ex)
        {
            Logger.Debug(ex, "Ignored error during TaskbarWindow dispose");
        }
    }

    #endregion
}
