// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyout.Classes;
using FluentFlyout.Classes.Utils;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Classes.Messages;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using System;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Storage.Streams;
using FluentFlyoutWPF.Classes.Coordinators;
using Wpf.Ui.Tray.Controls;

namespace FluentFlyoutWPF.ViewModels;

public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly IPlaybackService _playbackService;
    private readonly ISettingsService _settingsService;
    private readonly IAppShellService _appShellService;
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly IMessenger _messenger;
    private readonly SystemIntegrationCoordinator? _runtime;

    public UserSettings Settings => _settingsService.Current;
    public NowPlayingViewModel NowPlaying { get; }

    public MainWindowViewModel(
        NowPlayingViewModel nowPlaying,
        IPlaybackService playbackService,
        ISettingsService settingsService,
        IAppShellService appShellService,
        IPlaybackSourceResolver playbackSourceResolver,
        IMessenger messenger,
        SystemIntegrationCoordinator? runtime = null)
    {
        NowPlaying = nowPlaying;
        _playbackService = playbackService;
        _settingsService = settingsService;
        _appShellService = appShellService;
        _playbackSourceResolver = playbackSourceResolver;
        _messenger = messenger;
        _runtime = runtime;
        Settings.PropertyChanged += OnSettingsPropertyChanged;
        RefreshLayoutState();
    }

    [ObservableProperty]
    private string mediaIdText = string.Empty;

    [ObservableProperty]
    private ImageSource? mediaIdIcon;

    [ObservableProperty]
    private bool isMediaIdVisible;

    [ObservableProperty]
    private bool isPlaceholderVisible = true;

    [ObservableProperty]
    private bool isPrimaryCloseVisible;

    [ObservableProperty]
    private bool isCompactCloseVisible;

    [ObservableProperty]
    private bool isSeekbarVisible;

    [ObservableProperty]
    private bool isSeekingFromShell;

    [ObservableProperty]
    private bool mediaSessionSupportsSeekbar;

    [ObservableProperty]
    private bool isInternalPlayerActive;

    [ObservableProperty]
    private MainWindowLayoutState layoutState;

    public MainWindowLayoutState RefreshLayoutState()
    {
        bool compact = Settings.CompactLayout;
        bool showRepeat = Settings.RepeatEnabled && !compact;
        bool showShuffle = Settings.ShuffleEnabled && !compact;
        bool showPlayerInfo = Settings.PlayerInfoEnabled && !compact;
        int compactWindowWidth = 48 + 12 + 156 + 140 + 36;
        int compactBodyWidth = compactWindowWidth - 96;
        int normalBodyWidth = CalculateNormalBodyWidth(
            showRepeat,
            showShuffle,
            showPlayerInfo);
        int extraHeight =
            (Settings.SeekbarEnabled && MediaSessionSupportsSeekbar) ||
            IsInternalPlayerActive
                ? 36
                : 0;

        LayoutState = new MainWindowLayoutState(
            compact,
            Settings.CenterTitleArtist,
            compact ? compactWindowWidth : normalBodyWidth + 126,
            compact ? compactBodyWidth : normalBodyWidth,
            compact ? 64 + extraHeight : 112 + extraHeight,
            compact ? 152 : Math.Max(160, normalBodyWidth - 12),
            extraHeight,
            (Settings.SeekbarEnabled && MediaSessionSupportsSeekbar) ||
            IsInternalPlayerActive);

        IsSeekbarVisible = LayoutState.IsSeekbarVisible;
        UpdateCloseButtonVisibility(Settings.MediaFlyoutAlwaysDisplay, compact);
        return LayoutState;
    }

    private static int CalculateNormalBodyWidth(
        bool showRepeat,
        bool showShuffle,
        bool showPlayerInfo)
    {
        int controlsWidth = 126;
        if (showRepeat)
        {
            controlsWidth += 40;
        }
        if (showShuffle)
        {
            controlsWidth += 40;
        }
        if (showPlayerInfo)
        {
            controlsWidth += 72;
        }

        return Math.Max(248, Math.Max(180, controlsWidth));
    }

    partial void OnMediaSessionSupportsSeekbarChanged(bool value) =>
        RefreshLayoutState();

    partial void OnIsInternalPlayerActiveChanged(bool value) =>
        RefreshLayoutState();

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
            RefreshLayoutState();
        }
    }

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
            var status = session.ControlSession.GetPlaybackInfo().PlaybackStatus;
            if (status == global::Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
            {
                await session.ControlSession.TryPauseAsync();
            }
            else
            {
                await session.ControlSession.TryPlayAsync();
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
            await session.ControlSession.TrySkipNextAsync();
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
            await session.ControlSession.TrySkipPreviousAsync();
        }
    }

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
            var playbackInfo = session.ControlSession.GetPlaybackInfo();
            if (playbackInfo.AutoRepeatMode == global::Windows.Media.MediaPlaybackAutoRepeatMode.None)
            {
                await session.ControlSession.TryChangeAutoRepeatModeAsync(global::Windows.Media.MediaPlaybackAutoRepeatMode.List);
            }
            else if (playbackInfo.AutoRepeatMode == global::Windows.Media.MediaPlaybackAutoRepeatMode.List)
            {
                await session.ControlSession.TryChangeAutoRepeatModeAsync(global::Windows.Media.MediaPlaybackAutoRepeatMode.Track);
            }
            else if (playbackInfo.AutoRepeatMode == global::Windows.Media.MediaPlaybackAutoRepeatMode.Track)
            {
                await session.ControlSession.TryChangeAutoRepeatModeAsync(global::Windows.Media.MediaPlaybackAutoRepeatMode.None);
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
            bool current = session.ControlSession.GetPlaybackInfo().IsShuffleActive ?? false;
            await session.ControlSession.TryChangeShuffleActiveAsync(!current);
        }
        else if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.IsShuffleEnabled = !_playbackService.IsShuffleEnabled;
        }
    }

    [RelayCommand]
    private void CloseFlyout()
    {
        _messenger.Send(new ShowMediaFlyoutMessage(toggleMode: true));
    }

    [RelayCommand]
    private void OpenSettings()
    {
        _appShellService.OpenSettings();
    }

    [RelayCommand]
    private void OpenRepository()
    {
        _appShellService.OpenRepository();
    }

    [RelayCommand]
    private void OpenLogsFolder()
    {
        _appShellService.OpenLogsFolder();
    }

    [RelayCommand]
    private void ReportBug()
    {
        _appShellService.ReportBug();
    }

    [RelayCommand]
    private void QuitApplication()
    {
        _messenger.Send(new RequestApplicationShutdownMessage());
    }

    public void NotifyAccentColorChanged() =>
        _messenger.Send(new UpdateAccentColorMessage());

    public bool InitializePresentation(MainWindow window)
    {
        if (_runtime is null)
        {
            return true;
        }

        _runtime.Attach(window, this);
        return _runtime.Initialize();
    }

    public bool TryShowMediaFlyoutDebounced() =>
        _runtime?.TryShowMediaFlyoutDebounced() ?? false;

    public Task ShowMediaFlyoutAsync(bool toggleMode = false, bool forceShow = false) =>
        _runtime?.ShowMediaFlyoutAsync(toggleMode, forceShow) ?? Task.CompletedTask;

    public Task RefreshMediaStateAsync() =>
        _runtime?.RefreshMediaStateAsync() ?? Task.CompletedTask;

    public Task OnPresentationLoadedAsync(NotifyIcon notifyIcon, IntPtr windowHandle) =>
        _runtime?.OnWindowLoadedAsync(notifyIcon, windowHandle) ?? Task.CompletedTask;

    public bool IsAcrylicWindowEnabled => _runtime?.IsAcrylicWindowEnabled ?? false;

    public void UpdateTaskbar() => _runtime?.UpdateTaskbar();
    public void RecreateTaskbarWindow() => _runtime?.RecreateTaskbarWindow();
    public void HandleTrayLeftClick() => _runtime?.HandleTrayLeftClick();
    public void ShutdownApplication() => _runtime?.ShutdownApplication();

    public void ApplyBackdropState(MainWindow window)
    {
        if (IsAcrylicWindowEnabled)
        {
            WindowBlurHelper.EnableBlur(window);
        }
        else
        {
            WindowBlurHelper.DisableBlur(window);
        }
    }

    public void UpdateCloseButtonVisibility(bool alwaysDisplay, bool compactLayout)
    {
        IsPrimaryCloseVisible = alwaysDisplay && !compactLayout;
        IsCompactCloseVisible = alwaysDisplay && compactLayout;
    }

    public void UpdateSeekbarVisibility(bool isVisible)
    {
        IsSeekbarVisible = isVisible;
    }

    public void SetPlaceholderVisibility(bool isVisible)
    {
        IsPlaceholderVisible = isVisible;
    }

    public void SetMediaIdentity(string text, ImageSource? icon)
    {
        MediaIdText = text;
        MediaIdIcon = icon;
        IsMediaIdVisible = true;
    }

    public void ClearMediaIdentity()
    {
        MediaIdText = string.Empty;
        MediaIdIcon = null;
        IsMediaIdVisible = false;
    }

    public void BeginSeekFromShell()
    {
        IsSeekingFromShell = true;
        NowPlaying.BeginSeekInteraction();
    }

    public void PreviewSeekFromShell(double seconds)
    {
        NowPlaying.UpdateSeekPreview(seconds);
    }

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
            long ticks = seekPosition.Ticks > 0 ? seekPosition.Ticks : 1;
            _ = resolved.ExternalSession.ControlSession.TryChangePlaybackPositionAsync(ticks);
        }
    }

    public async Task CommitSeekFromShellAsync(double seconds)
    {
        var seekPosition = TimeSpan.FromSeconds(seconds);
        var resolved = _playbackSourceResolver.Resolve();

        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var session = resolved.ExternalSession;
            long ticks = seekPosition.Ticks > 0 ? seekPosition.Ticks : 1;
            await session.ControlSession.TryChangePlaybackPositionAsync(ticks);
        }
        else if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.Seek(seekPosition);
        }

        NowPlaying.EndSeekInteraction();
        IsSeekingFromShell = false;
    }

    public void CancelSeekFromShell()
    {
        NowPlaying.EndSeekInteraction();
        IsSeekingFromShell = false;
    }

    public SolidColorBrush? GetSavedAccentBrush()
    {
        return AccentColorState.AlbumArtAccentBrush;
    }

    public void SetCurrentArtwork(BitmapImage? image)
    {
        BitmapHelper.SetCurrentBitmap(image);
    }

    public SolidColorBrush? RefreshDominantAccent()
    {
        return BitmapHelper.GetDominantColors(1).FirstOrDefault();
    }

    public BitmapImage? GetThumbnail(IRandomAccessStreamReference? thumbnail)
    {
        return BitmapHelper.GetThumbnail(thumbnail);
    }

    public int GetStableThumbnailHash(IRandomAccessStreamReference thumbnail)
    {
        return BitmapHelper.GetStableThumbnailHash(thumbnail);
    }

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
        var result = await UpdateChecker.CheckForUpdatesAsync(Settings.LastKnownVersion);
        if (!result.Success)
        {
            return;
        }

        UpdateState.Current.IsUpdateAvailable = result.IsUpdateAvailable;
        UpdateState.Current.NewestVersion = result.NewestVersion;
        UpdateState.Current.UpdateUrl = result.UpdateUrl;
        UpdateState.Current.LastUpdateCheck = result.CheckedAt;
        if (result.IsUpdateAvailable)
        {
            Notifications.ShowUpdateAvailableNotification(
                result.NewestVersion,
                result.UpdateUrl,
                Settings);
        }
    }

    public void Dispose()
    {
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        _runtime?.Dispose();
        GC.SuppressFinalize(this);
    }
}
