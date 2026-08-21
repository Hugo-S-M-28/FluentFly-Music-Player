// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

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

public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    #region Root ViewModel Dependencies & Initialization Lifecycle

    private readonly IPlaybackService _playbackService;
    private readonly ISettingsService _settingsService;
    private readonly IAppShellService _appShellService;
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
        IAppShellService appShellService,
        IPlaybackSourceResolver playbackSourceResolver,
        IMessenger messenger,
        MainWindowModel windowModel,
        IMediaArtworkAnalysisService artworkAnalysisService)
    {
        NowPlaying = nowPlaying;
        _playbackService = playbackService;
        _settingsService = settingsService;
        _appShellService = appShellService;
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
    /// Flyout width mirrored from the latest layout state so the view can
    /// bind directly without relying on the nested LayoutState path.
    /// </summary>
    public double WindowWidth => LayoutState.WindowWidth;

    /// <summary>
    /// Flyout height mirrored from the latest layout state.
    /// </summary>
    public double WindowHeight => LayoutState.WindowHeight;

    public bool IsPrimaryCloseVisible => LayoutState.IsPrimaryCloseVisible;
    public bool IsCompactCloseVisible => LayoutState.IsCompactCloseVisible;
    public bool IsSeekbarVisible => LayoutState.IsSeekbarVisible;

    partial void OnLayoutStateChanged(MainWindowLayoutState value)
    {
        OnPropertyChanged(nameof(WindowWidth));
        OnPropertyChanged(nameof(WindowHeight));
        OnPropertyChanged(nameof(IsPrimaryCloseVisible));
        OnPropertyChanged(nameof(IsCompactCloseVisible));
        OnPropertyChanged(nameof(IsSeekbarVisible));
    }

    public void UpdateTitleActualHeight(double height)
    {
        if (Math.Abs(_actualTitleHeight - height) > 0.5)
        {
            _actualTitleHeight = height;
            RefreshLayoutState();
        }
    }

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

    [RelayCommand]
    public void BeginSeekFromShell()
    {
        IsSeekingFromShell = true;
        NowPlaying.BeginSeekInteraction();
    }

    [RelayCommand]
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

    [RelayCommand]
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

    public void UpdateSeekbarVisibility(bool isVisible)
    {
        MediaSessionSupportsSeekbar = isVisible;
        Settings.SeekbarEnabled = isVisible;
        RefreshLayoutState();
    }

    #endregion

    #region Media Identity & Source Display

    [ObservableProperty]
    private string mediaIdText = string.Empty;

    [ObservableProperty]
    private ImageSource? mediaIdIcon;

    [ObservableProperty]
    private bool isMediaIdVisible;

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

    #endregion

    #region Application Control Commands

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
    private void OpenLogsFolder()
    {
        _appShellService.OpenLogsFolder();
    }

    [RelayCommand]
    private void QuitApplication()
    {
        _messenger.Send(new RequestApplicationShutdownMessage());
    }

    #endregion

    #region Theme & Accent Color Integration

    public void NotifyAccentColorChanged() =>
        _messenger.Send(new UpdateAccentColorMessage());

    public SolidColorBrush? GetSavedAccentBrush()
    {
        return AccentColorState.AlbumArtAccentBrush;
    }

    public void SetCurrentArtwork(BitmapImage? image)
    {
        _artworkAnalysisService.SetCurrent(image);
    }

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
            RefreshLayoutState();
        }
    }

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

    #endregion

    #region Resource Cleanup & ViewModel Teardown

    public void Dispose()
    {
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        GC.SuppressFinalize(this);
    }

    #endregion
}
