using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.ViewModels;

/// <summary>
/// ViewModel principal de la ventana del flyout de medios.
/// Coordina el estado de reproducción (interno o externo), el layout,
/// los comandos de transporte y la sincronización de configuración.
/// </summary>
public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    #region Root ViewModel Dependencies & Initialization Lifecycle

    private readonly IPlaybackService _playbackService;
    private readonly ISettingsService _settingsService;
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly IMessenger _messenger;
    private readonly IMediaArtworkAnalysisService _artworkAnalysisService;

    public MainWindowModel WindowModel { get; }
    public UserSettings Settings => _settingsService.Current;
    public NowPlayingViewModel NowPlaying { get; }

    public MainWindowViewModel(
        NowPlayingViewModel nowPlaying,
        IPlaybackService playbackService,
        ISettingsService settingsService,
        IPlaybackSourceResolver playbackSourceResolver,
        IMessenger messenger,
        MainWindowModel windowModel,
        IMediaArtworkAnalysisService artworkAnalysisService)
    {
        NowPlaying = nowPlaying;
        _playbackService = playbackService;
        _settingsService = settingsService;
        _playbackSourceResolver = playbackSourceResolver;
        _messenger = messenger;
        _artworkAnalysisService = artworkAnalysisService;
        WindowModel = windowModel;
        Settings.PropertyChanged += OnSettingsPropertyChanged;
        RefreshLayoutState();
    }

    #endregion

    #region Layout State Management

    private double _actualTitleHeight = 18;

    [ObservableProperty]
    private MainWindowLayoutState layoutState = new(
        IsCompact: false,
        CenterTitleArtist: false,
        WindowWidth: 460,
        BodyWidth: 248,
        WindowHeight: 112,
        SongInfoMaxWidth: 160,
        ExtraHeight: 0,
        IsSeekbarVisible: false,
        AlwaysDisplay: false,
        Options: FlyoutLayoutOptions.Normal(false, false, false));

    /// <summary>
    /// Ancho del flyout espejado desde el estado de layout para enlaces directos.
    /// </summary>
    public double WindowWidth => LayoutState.WindowWidth;

    /// <summary>
    /// Altura del flyout espejada desde el estado de layout.
    /// </summary>
    public double WindowHeight => LayoutState.WindowHeight;

    public bool IsPrimaryCloseVisible => LayoutState.IsPrimaryCloseVisible;
    public bool IsCompactCloseVisible => LayoutState.IsCompactCloseVisible;
    public bool IsSeekbarVisible => LayoutState.IsSeekbarVisible;
    public bool IsRepeatButtonVisible => LayoutState.Options.ShowRepeatButton;
    public bool IsShuffleButtonVisible => LayoutState.Options.ShowShuffleButton;

    partial void OnLayoutStateChanged(MainWindowLayoutState value)
    {
        OnPropertyChanged(nameof(WindowWidth));
        OnPropertyChanged(nameof(WindowHeight));
        OnPropertyChanged(nameof(IsPrimaryCloseVisible));
        OnPropertyChanged(nameof(IsCompactCloseVisible));
        OnPropertyChanged(nameof(IsSeekbarVisible));
        OnPropertyChanged(nameof(IsRepeatButtonVisible));
        OnPropertyChanged(nameof(IsShuffleButtonVisible));
        OnPropertyChanged(nameof(IsMediaIdVisible));
    }

    /// <summary>
    /// Actualiza la altura real del título y refresca el layout si cambió significativamente.
    /// </summary>
    public void UpdateTitleActualHeight(double height)
    {
        if (Math.Abs(_actualTitleHeight - height) > 0.5)
        {
            _actualTitleHeight = height;
            RefreshLayoutState();
        }
    }

    /// <summary>
    /// Recalcula y devuelve el estado de layout actual basado en la configuración y estado de reproducción.
    /// </summary>
    public MainWindowLayoutState RefreshLayoutState()
    {
        LayoutState = WindowModel.CalculateLayoutState(
            Settings.CompactLayout,
            Settings.RepeatEnabled,
            Settings.ShuffleEnabled,
            Settings.PlayerInfoEnabled,
            Settings.CenterTitleArtist,
            Settings.SeekbarEnabled,
            MediaSessionSupportsSeekbar,
            IsInternalPlayerActive,
            Settings.MediaFlyoutAlwaysDisplay,
            _actualTitleHeight);

        return LayoutState;
    }

    #endregion

    #region Playback Transport Commands

    // ────────────────────────────────
    // Comandos de reproducción/pausa/saltar
    // ────────────────────────────────

    [RelayCommand]
    private async Task PlayPause()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.TogglePlayPause();
            return;
        }

        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var session = resolved.ExternalSession;
            var status = session.ControlSession.SafeGetPlaybackInfo()?.PlaybackStatus;
            if (status == global::Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            {
                await session.ControlSession.SafeTryPauseAsync();
            }
            else
            {
                await session.ControlSession.SafeTryPlayAsync();
            }
        }
    }

    [RelayCommand]
    private async Task SkipNext()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.PlayNext();
            return;
        }

        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var session = resolved.ExternalSession;
            await session.ControlSession.SafeTrySkipNextAsync();
        }
    }

    [RelayCommand]
    private async Task SkipPrevious()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.PlayPrevious();
            return;
        }

        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var session = resolved.ExternalSession;
            await session.ControlSession.SafeTrySkipPreviousAsync();
        }
    }

    // ────────────────────────────────
    // Comandos de repetición y aleatorio
    // ────────────────────────────────

    [RelayCommand]
    private async Task ToggleRepeat()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            var current = _playbackService.RepeatMode;
            _playbackService.RepeatMode = current switch
            {
                RepeatMode.None => RepeatMode.All,
                RepeatMode.All => RepeatMode.One,
                RepeatMode.One => RepeatMode.None,
                _ => RepeatMode.None
            };
        }
        else if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var session = resolved.ExternalSession;
            var playbackInfo = session.ControlSession.SafeGetPlaybackInfo();
            if (playbackInfo is null || playbackInfo.AutoRepeatMode == global::Windows.Media.MediaPlaybackAutoRepeatMode.None)
            {
                await session.ControlSession.SafeTryChangeAutoRepeatModeAsync(global::Windows.Media.MediaPlaybackAutoRepeatMode.List);
            }
            else if (playbackInfo.AutoRepeatMode == global::Windows.Media.MediaPlaybackAutoRepeatMode.List)
            {
                await session.ControlSession.SafeTryChangeAutoRepeatModeAsync(global::Windows.Media.MediaPlaybackAutoRepeatMode.Track);
            }
            else if (playbackInfo.AutoRepeatMode == global::Windows.Media.MediaPlaybackAutoRepeatMode.Track)
            {
                await session.ControlSession.SafeTryChangeAutoRepeatModeAsync(global::Windows.Media.MediaPlaybackAutoRepeatMode.None);
            }
        }
    }

    [RelayCommand]
    private async Task ToggleShuffle()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var session = resolved.ExternalSession;
            bool current = session.ControlSession.SafeGetPlaybackInfo()?.IsShuffleActive ?? false;
            await session.ControlSession.SafeTryChangeShuffleActiveAsync(!current);
        }
        else if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.IsShuffleEnabled = !_playbackService.IsShuffleEnabled;
        }
    }

    #endregion

    #region Seekbar & Shell Interaction

    [ObservableProperty]
    private bool isSeekingFromShell;

    [ObservableProperty]
    private bool mediaSessionSupportsSeekbar;

    [ObservableProperty]
    private bool isInternalPlayerActive;

    partial void OnMediaSessionSupportsSeekbarChanged(bool value) =>
        RefreshLayoutState();

    partial void OnIsInternalPlayerActiveChanged(bool value) =>
        RefreshLayoutState();

    /// <summary>
    /// Comienza la interacción de búsqueda desde la barra de tareas o shell.
    /// </summary>
    [RelayCommand]
    public void BeginSeekFromShell()
    {
        IsSeekingFromShell = true;
        NowPlaying.BeginSeekInteraction();
    }

    /// <summary>
    /// Actualiza la vista previa durante la búsqueda desde shell.
    /// </summary>
    [RelayCommand]
    public void PreviewSeekFromShell(double seconds)
    {
        NowPlaying.UpdateSeekPreview(seconds);
    }

    /// <summary>
    /// Realiza la búsqueda final en la fuente activa.
    /// </summary>
    public void Seek(double seekPositionSeconds)
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            var seekPosition = TimeSpan.FromSeconds(seekPositionSeconds);
            _playbackService.Seek(seekPosition);
        }
        else if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var seekPosition = TimeSpan.FromSeconds(seekPositionSeconds);
            _ = resolved.ExternalSession.ControlSession.SafeTryChangePlaybackPositionAsync(seekPosition.Ticks);
        }
    }

    /// <summary>
    /// Confirma la búsqueda desde shell y finaliza la interacción.
    /// </summary>
    [RelayCommand]
    public async Task CommitSeekFromShellAsync(double seconds)
    {
        var seekPosition = TimeSpan.FromSeconds(seconds);
        var resolved = _playbackSourceResolver.Resolve();

        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var session = resolved.ExternalSession;
            await session.ControlSession.SafeTryChangePlaybackPositionAsync(seekPosition.Ticks);
        }
        else if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.Seek(seekPosition);
        }

        NowPlaying.EndSeekInteraction();
        IsSeekingFromShell = false;
    }

    /// <summary>
    /// Actualiza la visibilidad de la barra de búsqueda según soporte de la sesión activa.
    /// No modifica la configuración del usuario.
    /// </summary>
    public void UpdateSeekbarVisibility(bool isVisible)
    {
        MediaSessionSupportsSeekbar = isVisible;
        RefreshLayoutState();
    }

    #endregion

    #region Media Identity & Source Display

    [ObservableProperty]
    private string mediaIdText = string.Empty;

    [ObservableProperty]
    private ImageSource? mediaIdIcon;

    private bool _hasMediaIdentity;

    public bool IsMediaIdVisible =>
        LayoutState.Options.ShowPlayerName && _hasMediaIdentity;

    /// <summary>
    /// Establece la identidad del reproductor (nombre/icono) para mostrar en el flyout.
    /// </summary>
    public void SetMediaIdentity(string text, ImageSource? icon)
    {
        MediaIdText = text;
        MediaIdIcon = icon;
        _hasMediaIdentity = !string.IsNullOrWhiteSpace(text) || icon != null;
        OnPropertyChanged(nameof(IsMediaIdVisible));
    }

    /// <summary>
    /// Limpia la identidad del reproductor.
    /// </summary>
    public void ClearMediaIdentity()
    {
        MediaIdText = string.Empty;
        MediaIdIcon = null;
        _hasMediaIdentity = false;
        OnPropertyChanged(nameof(IsMediaIdVisible));
    }

    /// <summary>
    /// Refresca la identidad del reproductor según la fuente externa activa.
    /// </summary>
    public void RefreshMediaIdentity()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            (string title, ImageSource? icon) = MediaPlayerData.getMediaPlayerData(resolved.ExternalSession.Id);
            SetMediaIdentity(title, icon);
        }
    }

    #endregion

    #region Application Control Commands

    [RelayCommand]
    private void CloseFlyout()
    {
        _messenger.Send(new ShowMediaFlyoutMessage(toggleMode: true));
    }

    #endregion

    #region Theme & Accent Color Integration

    /// <summary>
    /// Notifica que el color de acento ha cambiado.
    /// </summary>
    public void NotifyAccentColorChanged() =>
        _messenger.Send(new UpdateAccentColorMessage());

    /// <summary>
    /// Obtiene el pincel de acento guardado de la carátula.
    /// </summary>
    public SolidColorBrush? GetSavedAccentBrush()
    {
        return AccentColorState.AlbumArtAccentBrush;
    }

    /// <summary>
    /// Establece la imagen actual para el análisis de color.
    /// </summary>
    public void SetCurrentArtwork(BitmapImage? image)
    {
        _artworkAnalysisService.SetCurrent(image);
    }

    /// <summary>
    /// Obtiene el color dominante de la imagen actual.
    /// </summary>
    public SolidColorBrush? RefreshDominantAccent()
    {
        return _artworkAnalysisService.GetCurrentDominantColors(1).FirstOrDefault();
    }

    #endregion

    #region Settings & Layout Sync Handlers

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(UserSettings.CompactLayout) or
            nameof(UserSettings.RepeatEnabled) or
            nameof(UserSettings.ShuffleEnabled) or
            nameof(UserSettings.PlayerInfoEnabled) or
            nameof(UserSettings.CenterTitleArtist) or
            nameof(UserSettings.SeekbarEnabled) or
            nameof(UserSettings.MediaFlyoutAlwaysDisplay))
        {
            if (e.PropertyName == nameof(UserSettings.PlayerInfoEnabled) && Settings.PlayerInfoEnabled && !_hasMediaIdentity)
            {
                RefreshMediaIdentity();
            }

            RefreshLayoutState();
        }
    }

    /// <summary>
    /// Actualiza la configuración de visibilidad de botones de cierre y refresca el layout.
    /// </summary>
    public void UpdateCloseButtonVisibility(bool alwaysDisplay, bool compactLayout)
    {
        Settings.MediaFlyoutAlwaysDisplay = alwaysDisplay;
        Settings.CompactLayout = compactLayout;
        RefreshLayoutState();
    }

    #endregion

    #region Localization & Updates

    public void ApplyLocalization()
    {
        LocalizationManager.ApplyLocalization(Settings);
    }

    public void ShowFirstOrUpdateNotification(string previousVersion, string currentVersion)
    {
        Notifications.ShowFirstOrUpdateNotification(previousVersion, currentVersion);
    }

    public async Task CheckForUpdatesOnStartupAsync()
    {
        try
        {
            var result = await UpdateChecker.CheckForUpdatesAsync(Settings.LastKnownVersion);
            if (!result.Success)
            {
                return;
            }

            if (result.IsUpdateAvailable)
            {
                Notifications.ShowUpdateAvailableNotification(
                    result.NewestVersion,
                    result.UpdateUrl,
                    Settings);
            }
        }
        catch
        {
            // Ignorar errores al verificar actualizaciones en segundo plano al iniciar
        }
    }

    #endregion

    #region Resource Cleanup & ViewModel Teardown

    public void Dispose()
    {
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        GC.SuppressFinalize(this);
    }

    #endregion
}
