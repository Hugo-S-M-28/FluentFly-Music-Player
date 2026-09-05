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

/// <summary>
/// Coordina la integración con la barra de tareas, gestionando la ventana del widget,
/// la actualización de la información de reproducción y la sincronización del color de acento.
/// </summary>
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

    #endregion

    #region Taskbar Window Lifecycle & Re-anchoring

    /// <summary>
    /// Inicializa el widget de la barra de tareas mostrando su ventana y actualizando la información.
    /// </summary>
    public void Initialize()
    {
        _taskbarWindow = _windowManager.ShowTaskbarWindow();
        UpdateTaskbar();
    }

    /// <summary>
    /// Recrea la ventana del widget de la barra de tareas, cerrándola primero si existe.
    /// </summary>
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

    /// <summary>
    /// Establece el estado de reinicio del Explorador en la ventana del widget.
    /// </summary>
    public void SetExplorerRestarting(bool isRestarting)
    {
        if (_taskbarWindow is not null)
        {
            _taskbarWindow.SetExplorerRestarting(isRestarting);
        }
    }

    #endregion

    #region Playback Presentation & Accent Synchronization

    /// <summary>
    /// Solicita la actualización asíncrona de la información de reproducción en la barra de tareas.
    /// </summary>
    public void UpdateTaskbar()
    {
        _ = UpdateTaskbarAsync();
    }

    /// <summary>
    /// Actualiza de forma asíncrona el widget de la barra de tareas, manejando
    /// correctamente el cambio de hilo si es necesario.
    /// </summary>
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

    /// <summary>
    /// Ejecuta la actualización en el hilo de la interfaz de usuario,
    /// decidiendo la fuente de reproducción y delegando en el método adecuado.
    /// </summary>
    private async Task UpdateTaskbarOnUiThreadAsync(ITaskbarWindowHost taskbarWindow)
    {
        // Si la ventana ha cambiado desde que se inició la operación, no actualizar.
        if (!ReferenceEquals(_taskbarWindow, taskbarWindow))
        {
            return;
        }

        var resolved = _playbackSourceResolver.Resolve();

        switch (resolved.Kind)
        {
            case PlaybackSourceKind.Internal:
                await UpdateInternalTaskbarAsync(taskbarWindow);
                break;

            case PlaybackSourceKind.External when resolved.ExternalSession != null:
                await UpdateExternalTaskbarAsync(taskbarWindow, resolved.ExternalSession);
                break;

            default:
                // Si no hay medios, limpiar el widget.
                await ClearTaskbarWidgetAsync(taskbarWindow);
                break;
        }
    }
    
    /// <summary>
    /// Actualiza el widget con la información del reproductor interno.
    /// </summary>
    private async Task UpdateInternalTaskbarAsync(ITaskbarWindowHost taskbarWindow)
    {
        var track = _playbackService.CurrentTrack;
        if (track is null)
        {
            await ClearTaskbarWidgetAsync(taskbarWindow);
            return;
        }

        var playbackStatus = _playbackService.IsPlaying
            ? GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing
            : GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused;

        BitmapImage? artwork = _libraryService.GetAlbumArt(
            track,
            FluentFlyoutWPF.Contracts.MediaArtworkSize.MainCover);

        var colorResult = await _accentColorService.ProcessPlaybackAccentColorAsync(
            PlaybackSourceKind.Internal,
            "InternalPlayer",
            track.Title,
            track.Artist ?? string.Empty,
            null,
            artwork);

        // Si el resultado ya no es actual, no aplicar.
        if (!colorResult.IsCurrent)
            return;

        await taskbarWindow.UpdatePlaybackAsync(
            track.Title,
            track.FullArtistDisplay,
            artwork,
            playbackStatus,
            null);
    }

    /// <summary>
    /// Actualiza el widget con la información de una sesión externa SMTC.
    /// </summary>
    private async Task UpdateExternalTaskbarAsync(
        ITaskbarWindowHost taskbarWindow,
        MediaSession focusedSession)
    {
        try
        {
            var songInfo = await focusedSession.ControlSession.SafeTryGetMediaPropertiesAsync();
            if (songInfo is null)
                return;

            var playbackInfo = focusedSession.ControlSession.SafeGetPlaybackInfo();
            if (playbackInfo is null)
                return;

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

            await taskbarWindow.UpdatePlaybackAsync(
                songInfo.Title,
                songInfo.Artist,
                thumbnail,
                playbackInfo.PlaybackStatus,
                playbackInfo.Controls);
        }
        catch (Exception ex) when (SmtcExtensions.IsTransientMediaSessionException(ex))
        {
            Logger.Debug(ex, "External media session ended during taskbar refresh.");
        }
    }

    /// <summary>
    /// Limpia la información mostrada en el widget de la barra de tareas.
    /// </summary>
    private async Task ClearTaskbarWidgetAsync(ITaskbarWindowHost taskbarWindow)
    {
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
