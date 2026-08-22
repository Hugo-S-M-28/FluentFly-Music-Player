using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Media;
using Windows.Media.Control;
using FluentFlyoutWPF.Contracts;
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
                
                BitmapImage? artwork = _libraryService.GetAlbumArt(track, MediaArtworkSize.FullResolution);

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
                var songInfo = await TryGetMediaPropertiesAsync(focusedSession.ControlSession);
                if (songInfo is null)
                {
                    return;
                }

                var playbackInfo = focusedSession.ControlSession.GetPlaybackInfo();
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
            catch (COMException ex) when (IsTransientMediaSessionException(ex))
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

    #region WinRT Media Helpers & Transient COM Handling

    private static async Task<GlobalSystemMediaTransportControlsSessionMediaProperties?> TryGetMediaPropertiesAsync(GlobalSystemMediaTransportControlsSession controlSession)
    {
        try
        {
            return await controlSession.TryGetMediaPropertiesAsync().AsTask();
        }
        catch (COMException ex) when (IsTransientMediaSessionException(ex))
        {
            Logger.Debug(ex, "External media session is unavailable during taskbar refresh.");
            return null;
        }
    }

    private static bool IsTransientMediaSessionException(COMException exception) =>
        exception.HResult is unchecked((int)0x800706BE) or unchecked((int)0x8001010E);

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
