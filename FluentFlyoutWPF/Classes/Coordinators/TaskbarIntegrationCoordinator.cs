using System;
using System.Linq;
using System.Runtime.InteropServices;
using System.Threading.Tasks;
using System.Windows.Media;
using Windows.Media.Control;
using FluentFlyoutWPF.Classes;
using FluentFlyout.Classes.Utils;
using FluentFlyoutWPF.Services;
using FluentFlyout.Windows;
using FluentFlyout.Controls;

namespace FluentFlyoutWPF.Classes.Coordinators;

public class TaskbarIntegrationCoordinator : IDisposable
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    private readonly IWindowManager _windowManager;
    private readonly IPlaybackService _playbackService;
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly ILibraryService _libraryService;
    private readonly PlaybackAccentColorService _accentColorService;
    private TaskbarWindow? _taskbarWindow;
    private Action<SolidColorBrush?, bool> _applyAccent = static (_, _) => { };

    public TaskbarWindow? TaskbarWindow => _taskbarWindow;

    public TaskbarIntegrationCoordinator(
        IWindowManager windowManager,
        IPlaybackService playbackService,
        IPlaybackSourceResolver playbackSourceResolver,
        ILibraryService libraryService,
        PlaybackAccentColorService accentColorService)
    {
        _windowManager = windowManager;
        _playbackService = playbackService;
        _playbackSourceResolver = playbackSourceResolver;
        _libraryService = libraryService;
        _accentColorService = accentColorService;
    }

    public void AttachAccentSink(Action<SolidColorBrush?, bool> applyAccent)
    {
        _applyAccent = applyAccent;
    }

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

    public void UpdateTaskbar()
    {
        _ = UpdateTaskbarAsync();
    }

    public void SetExplorerRestarting(bool isRestarting)
    {
        if (_taskbarWindow is not null)
        {
            _taskbarWindow.ViewModel.IsExplorerRestarting = isRestarting;
        }
    }

    public Task UpdateTaskbarAsync()
    {
        TaskbarWindow? taskbarWindow = _taskbarWindow;
        if (taskbarWindow is null)
        {
            return Task.CompletedTask;
        }

        if (!taskbarWindow.Dispatcher.CheckAccess())
        {
            return taskbarWindow.Dispatcher.InvokeAsync(
                    () => UpdateTaskbarOnUiThreadAsync(taskbarWindow))
                .Task
                .Unwrap();
        }

        return UpdateTaskbarOnUiThreadAsync(taskbarWindow);
    }

    private async Task UpdateTaskbarOnUiThreadAsync(TaskbarWindow taskbarWindow)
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
                
                if (track.AlbumArt == null && !string.IsNullOrEmpty(track.AlbumArtPath))
                    track.AlbumArt = _libraryService.GetAlbumArt(track, 400);

                var colorResult = await _accentColorService.ProcessPlaybackAccentColorAsync(
                    PlaybackSourceKind.Internal,
                    "InternalPlayer",
                    track.Title,
                    track.Artist ?? string.Empty,
                    null,
                    track.AlbumArt);

                if (!colorResult.IsCurrent)
                    return;

                _applyAccent(colorResult.AccentBrush, true);
                
                await taskbarWindow.ViewModel.UpdatePlaybackAsync(
                    track.Title,
                    track.FullArtistDisplay,
                    track.AlbumArt,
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

                var thumbnail = await BitmapHelper.GetThumbnailAsync(songInfo.Thumbnail);
                _applyAccent(colorResult.AccentBrush, true);
                await taskbarWindow.ViewModel.UpdatePlaybackAsync(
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
        await taskbarWindow.ViewModel.UpdatePlaybackAsync(
            "-",
            "-",
            null,
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Closed);
    }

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
}
