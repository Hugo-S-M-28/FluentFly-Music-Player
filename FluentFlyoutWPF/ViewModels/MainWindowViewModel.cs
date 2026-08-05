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
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Storage.Streams;

namespace FluentFlyoutWPF.ViewModels;

public partial class MainWindowViewModel : ObservableObject, IDisposable
{
    private readonly IPlaybackService _playbackService;
    private readonly ISettingsService _settingsService;
    private readonly IAppShellService _appShellService;
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly IMessenger _messenger;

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
        MainWindowModel windowModel)
    {
        NowPlaying = nowPlaying;
        _playbackService = playbackService;
        _settingsService = settingsService;
        _appShellService = appShellService;
        _playbackSourceResolver = playbackSourceResolver;
        _messenger = messenger;
        WindowModel = windowModel;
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
    private bool isSeekingFromShell;

    [ObservableProperty]
    private bool mediaSessionSupportsSeekbar;

    [ObservableProperty]
    private bool isInternalPlayerActive;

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
    private void OpenLogsFolder()
    {
        _appShellService.OpenLogsFolder();
    }

    [RelayCommand]
    private void QuitApplication()
    {
        _messenger.Send(new RequestApplicationShutdownMessage());
    }

    public void NotifyAccentColorChanged() =>
        _messenger.Send(new UpdateAccentColorMessage());

    public void UpdateCloseButtonVisibility(bool alwaysDisplay, bool compactLayout)
    {
        Settings.MediaFlyoutAlwaysDisplay = alwaysDisplay;
        Settings.CompactLayout = compactLayout;
        RefreshLayoutState();
    }

    public void UpdateSeekbarVisibility(bool isVisible)
    {
        MediaSessionSupportsSeekbar = isVisible;
        Settings.SeekbarEnabled = isVisible;
        RefreshLayoutState();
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
        GC.SuppressFinalize(this);
    }
}
