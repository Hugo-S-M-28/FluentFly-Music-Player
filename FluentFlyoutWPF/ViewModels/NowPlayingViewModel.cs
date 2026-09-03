using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.ComponentModel;
using System.Linq;
using System.Threading;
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
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Services;
using Windows.Media.Control;

namespace FluentFlyoutWPF.ViewModels;

public partial class NowPlayingViewModel : ObservableObject, IDisposable, IPlaybackPresentationRefresher
{
    #region Service Dependencies, State & Initialization Lifecycle

    private bool _isUserSeeking;
    private CancellationTokenSource? _syncCts;
    private readonly IDialogService _dialogService;
    private readonly IPlaybackService _playbackService;
    private readonly IExternalMediaService _externalMediaService;
    private readonly ISettingsService _settingsService;
    private readonly ILibraryService _libraryService;
    private readonly IAppNavigationService _navigationService;
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly IMediaArtworkService _mediaArtworkService;
    private readonly IAsyncTaskRunner _asyncTaskRunner;
    private bool _disposed;

    public UserSettings Settings => _settingsService.Current;

    public NowPlayingViewModel(
        IDialogService dialogService,
        IPlaybackService playbackService,
        IExternalMediaService externalMediaService,
        ISettingsService settingsService,
        ILibraryService libraryService,
        IAppNavigationService navigationService,
        IPlaybackSourceResolver playbackSourceResolver,
        IMessenger messenger,
        IUiDispatcher uiDispatcher,
        IMediaArtworkService mediaArtworkService,
        IAsyncTaskRunner asyncTaskRunner)
    {
        _dialogService = dialogService;
        _playbackService = playbackService;
        _externalMediaService = externalMediaService;
        _settingsService = settingsService;
        _libraryService = libraryService;
        _navigationService = navigationService;
        _playbackSourceResolver = playbackSourceResolver;
        _messenger = messenger;
        _uiDispatcher = uiDispatcher;
        _mediaArtworkService = mediaArtworkService;
        _asyncTaskRunner = asyncTaskRunner;

        _playbackService.PlaybackError += OnPlaybackError;
        title = LocalizationManager.GetString("Player_NoTrack", "No track playing");
        artist = LocalizationManager.GetString("Player_SelectTrackMsg", "Select a track from the library");
        volume = _playbackService.Volume;
        playPauseSymbol = Wpf.Ui.Controls.SymbolRegular.Play24;
        playPauseCompactSymbol = Wpf.Ui.Controls.SymbolRegular.Play16;
        shuffleSymbol = Wpf.Ui.Controls.SymbolRegular.ArrowShuffleOff24;
        repeatSymbol = Wpf.Ui.Controls.SymbolRegular.ArrowRepeatAllOff24;
        playPauseOpacity = 1.0;
        transportOpacity = 1.0;
        shuffleIconOpacity = 0.5;
        repeatIconOpacity = 0.5;
        shuffleVisibility = Visibility.Visible;
        repeatVisibility = Visibility.Visible;
        backdropImage = MediaBackdropStyleService.GetFallbackImageSource();
        var initialPalette = AccentColorResolver.ResolvePalette(Settings);
        shuffleForeground = initialPalette.NeutralPrimaryBrush;
        orderForeground = initialPalette.NeutralPrimaryBrush;
        repeatForeground = initialPalette.NeutralPrimaryBrush;
        isPlaylistVisible = Settings.LibraryPlaylistVisible;

        Settings.PropertyChanged += OnSettingsPropertyChanged;

        // Auto-sync with PlaybackService
        _playbackService.TrackChanged += OnTrackChanged;
        _playbackService.PropertyChanged += OnPlaybackPropertyChanged;

        // Auto-sync with ExternalMediaService
        _externalMediaService.MediaPropertyChanged += OnExternalMediaPropertyChanged;
        _externalMediaService.PlaybackStateChanged += OnExternalPlaybackStateChanged;
        _externalMediaService.TimelinePropertyChanged += OnExternalTimelinePropertyChanged;

        _messenger.Register<UpdateAccentColorMessage>(this, (r, m) =>
        {
            _uiDispatcher.Invoke(UpdateForegrounds);
        });

        SyncWithPlayer();
    }

    #endregion

    #region Track & Metadata Properties

    [ObservableProperty]
    private string title;

    [ObservableProperty]
    private string artist;

    [ObservableProperty]
    private TrackModel? currentTrack;

    [ObservableProperty]
    private bool hasTrack;

    [ObservableProperty]
    private BitmapImage? coverImage;

    [ObservableProperty]
    private ImageSource? backdropImage;

    [ObservableProperty]
    private string coverUrl = string.Empty;

    #endregion

    #region Playback State & Transport Properties

    [ObservableProperty]
    private bool isPlaying;

    [ObservableProperty]
    private double volume = 0.8;

    [ObservableProperty]
    private bool isPlayPauseEnabled = true;

    [ObservableProperty]
    private bool areTransportControlsEnabled = true;

    [ObservableProperty]
    private double playPauseOpacity;

    [ObservableProperty]
    private double transportOpacity = 1.0;

    [ObservableProperty]
    private Wpf.Ui.Controls.SymbolRegular playPauseSymbol;

    [ObservableProperty]
    private Wpf.Ui.Controls.SymbolRegular playPauseCompactSymbol;

    partial void OnVolumeChanged(double value)
    {
        if (Math.Abs(_playbackService.Volume - value) > 0.001)
        {
            _playbackService.Volume = (float)value;
        }
    }

    #endregion

    #region Position & Timeline Management

    [ObservableProperty]
    private string currentTime = "0:00";

    [ObservableProperty]
    private string totalTime = "0:00";

    [ObservableProperty]
    private TimeSpan currentPositionTimeSpan;

    [ObservableProperty]
    private double seekValue;

    [ObservableProperty]
    private double seekMaximum = 100;

    public void UpdatePosition()
    {
        if (_isUserSeeking || _playbackSourceResolver == null)
        {
            return;
        }

        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            var pos = _playbackService.CurrentPosition;
            SeekValue = pos.TotalSeconds;
            CurrentTime = pos.ToString(@"mm\:ss");
            CurrentPositionTimeSpan = pos;
            if (ActiveLyricIndex != _playbackService.CurrentLyricIndex)
            {
                ActiveLyricIndex = _playbackService.CurrentLyricIndex;
            }
        }
        else if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var session = resolved.ExternalSession;
            var timeline = session.ControlSession.SafeGetTimelineProperties();
            var playbackInfo = session.ControlSession.SafeGetPlaybackInfo();
            if (timeline != null)
            {
                bool isPlaying = playbackInfo?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                TimeSpan duration = ExternalHomePageModel.CalculateDuration(
                    timeline.StartTime,
                    timeline.EndTime,
                    timeline.MaxSeekTime);
                TimeSpan position = ExternalHomePageModel.CalculatePosition(
                    timeline.Position,
                    timeline.StartTime,
                    timeline.EndTime,
                    timeline.MaxSeekTime,
                    timeline.LastUpdatedTime,
                    isPlaying,
                    DateTimeOffset.Now);

                if (!_isUserSeeking)
                {
                    SeekValue = position.TotalSeconds;
                    CurrentPositionTimeSpan = position;
                    CurrentTime = ExternalHomePageModel.FormatTime(position, duration);
                }

                if (duration > TimeSpan.Zero)
                {
                    SeekMaximum = duration.TotalSeconds;
                    TotalTime = ExternalHomePageModel.FormatTime(duration, duration);
                }
            }
            else
            {
                if (!_isUserSeeking)
                {
                    SeekValue = 0;
                    CurrentTime = "0:00";
                    CurrentPositionTimeSpan = TimeSpan.Zero;
                }
                SeekMaximum = 100;
                TotalTime = "0:00";
            }
        }
    }

    public void UpdateTimeline(TimeSpan position, TimeSpan maximum)
    {
        if (!_isUserSeeking)
        {
            SeekValue = position.TotalSeconds;
            CurrentPositionTimeSpan = position;
            CurrentTime = position.ToString(position.Hours > 0 ? @"hh\:mm\:ss" : @"mm\:ss");
        }

        SeekMaximum = maximum.TotalSeconds;
        TotalTime = maximum.ToString(maximum.Hours > 0 ? @"hh\:mm\:ss" : @"mm\:ss");
    }

    #endregion

    #region Seek Interaction

    public bool IsUserSeeking => _isUserSeeking;

    [RelayCommand]
    public void BeginSeek()
    {
        _isUserSeeking = true;
    }

    [RelayCommand]
    public void PreviewSeek(object? parameter)
    {
        if (parameter is double seconds)
        {
            UpdateSeekPreview(seconds);
        }
        else if (parameter is float fSeconds)
        {
            UpdateSeekPreview(fSeconds);
        }
    }

    [RelayCommand]
    public void CommitSeek(object? parameter)
    {
        if (parameter is double seconds)
        {
            SeekValue = seconds;
        }
        CommitSeek();
        EndSeekInteraction();
    }

    public void BeginSeekInteraction()
    {
        _isUserSeeking = true;
    }

    public void UpdateSeekPreview(double seekValue)
    {
        SeekValue = seekValue;
        CurrentPositionTimeSpan = TimeSpan.FromSeconds(seekValue);
        CurrentTime = CurrentPositionTimeSpan.ToString(CurrentPositionTimeSpan.Hours > 0 ? @"hh\:mm\:ss" : @"mm\:ss");
    }

    public void EndSeekInteraction()
    {
        _isUserSeeking = false;
    }

    public void CommitSeek()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            if (_playbackService.CurrentTrack != null)
            {
                _playbackService.Seek(TimeSpan.FromSeconds(SeekValue));
            }
        }
        else if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var seekPosition = TimeSpan.FromSeconds(SeekValue);
            _ = resolved.ExternalSession.ControlSession.SafeTryChangePlaybackPositionAsync(seekPosition.Ticks);
        }
    }

    public void SeekFromLyricsTarget(object? target)
    {
        switch (target)
        {
            case LyricLine line:
                _playbackService.Seek(line.Time);
                break;
            case LyricWord word:
                _playbackService.Seek(word.Time);
                break;
        }
    }

    #endregion

    #region Playback Commands

    [RelayCommand]
    private async Task PlayPause()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.TogglePlayPause();
        }
        else if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var session = resolved.ExternalSession;
            var status = session.ControlSession.SafeGetPlaybackInfo()?.PlaybackStatus;
            if (status == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing)
                await session.ControlSession.SafeTryPauseAsync();
            else
                await session.ControlSession.SafeTryPlayAsync();
        }
    }

    [RelayCommand]
    private async Task SkipNext()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.PlayNext();
        }
        else if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            await resolved.ExternalSession.ControlSession.SafeTrySkipNextAsync();
        }
    }

    [RelayCommand]
    private async Task SkipPrevious()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.PlayPrevious();
        }
        else if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            await resolved.ExternalSession.ControlSession.SafeTrySkipPreviousAsync();
        }
    }

    #endregion

    #region Shuffle & Repeat Control

    [ObservableProperty]
    private bool isShuffleEnabled;

    [ObservableProperty]
    private RepeatMode repeatMode = RepeatMode.None;

    [ObservableProperty]
    private Wpf.Ui.Controls.SymbolRegular shuffleSymbol;

    [ObservableProperty]
    private Wpf.Ui.Controls.SymbolRegular repeatSymbol;

    [ObservableProperty]
    private double shuffleIconOpacity;

    [ObservableProperty]
    private double repeatIconOpacity;

    [ObservableProperty]
    private Visibility shuffleVisibility = Visibility.Visible;

    [ObservableProperty]
    private Visibility repeatVisibility = Visibility.Visible;

    [ObservableProperty]
    private Brush shuffleForeground;

    [ObservableProperty]
    private Brush orderForeground;

    [ObservableProperty]
    private Brush repeatForeground;

    [RelayCommand]
    private async Task ToggleShuffle()
    {
        var resolved = _playbackSourceResolver.Resolve();
        bool isShuffleEnabled = resolved.Kind == PlaybackSourceKind.Internal
            ? _playbackService.IsShuffleEnabled
            : resolved.ExternalSession?.ControlSession.SafeGetPlaybackInfo()?.IsShuffleActive ?? false;

        await SetShuffleEnabledAsync(!isShuffleEnabled);
    }

    [RelayCommand]
    private async Task PlayShuffledAsync()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal && _playbackService.IsShuffleEnabled)
        {
            // IsShuffleEnabled is intentionally idempotent. Reset it first so
            // every press produces a newly shuffled copy of the original queue.
            _playbackService.IsShuffleEnabled = false;
        }

        await SetShuffleEnabledAsync(true);
    }

    [RelayCommand]
    private Task PlayInOrderAsync() => SetShuffleEnabledAsync(false);

    private async Task SetShuffleEnabledAsync(bool enabled)
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.IsShuffleEnabled = enabled;
            IsShuffleEnabled = enabled;
        }
        else if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            await resolved.ExternalSession.ControlSession.SafeTryChangeShuffleActiveAsync(enabled);
        }
    }

    [RelayCommand]
    private async Task ToggleRepeat()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            var mode = _playbackService.RepeatMode;
            _playbackService.RepeatMode = mode switch
            {
                RepeatMode.None => RepeatMode.All,
                RepeatMode.All => RepeatMode.One,
                RepeatMode.One => RepeatMode.None,
                _ => RepeatMode.None
            };
            RepeatMode = _playbackService.RepeatMode;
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

    public void UpdateShuffleRepeatState(bool showShuffle, bool isShuffle, bool showRepeat, RepeatMode repeatMode)
    {
        ShuffleVisibility = showShuffle ? Visibility.Visible : Visibility.Collapsed;
        RepeatVisibility = showRepeat ? Visibility.Visible : Visibility.Collapsed;

        IsShuffleEnabled = isShuffle;
        RepeatMode = repeatMode;

        ShuffleSymbol = isShuffle
            ? Wpf.Ui.Controls.SymbolRegular.ArrowShuffle24
            : Wpf.Ui.Controls.SymbolRegular.ArrowShuffleOff24;
        ShuffleIconOpacity = isShuffle ? 1.0 : 0.4;

        switch (repeatMode)
        {
            case RepeatMode.One:
                RepeatSymbol = Wpf.Ui.Controls.SymbolRegular.ArrowRepeat124;
                RepeatIconOpacity = 1.0;
                break;
            case RepeatMode.All:
                RepeatSymbol = Wpf.Ui.Controls.SymbolRegular.ArrowRepeatAll24;
                RepeatIconOpacity = 1.0;
                break;
            default:
                RepeatSymbol = Wpf.Ui.Controls.SymbolRegular.ArrowRepeatAllOff24;
                RepeatIconOpacity = 0.4;
                break;
        }

        UpdateForegrounds();
    }

    #endregion

    #region Visual Presentation & Theming

    [ObservableProperty]
    private Brush pressedForeground = ThemeResourceHelper.GetPrimaryTextSolidBrush();

    public void SetCompactTransportState(bool canPlayPause, bool isPlaying, bool canSkip)
    {
        PlayPauseCompactSymbol = canPlayPause
            ? (isPlaying ? Wpf.Ui.Controls.SymbolRegular.Pause16 : Wpf.Ui.Controls.SymbolRegular.Play16)
            : Wpf.Ui.Controls.SymbolRegular.Stop16;
        IsPlayPauseEnabled = canPlayPause;
        PlayPauseOpacity = canPlayPause ? 1.0 : 0.35;
        AreTransportControlsEnabled = canSkip;
        TransportOpacity = canSkip ? 1.0 : 0.35;
    }

    public void UpdateForegrounds()
    {
        var palette = AccentColorResolver.ResolvePalette(Settings);
        var activeBrush = palette.IsAccentActive
            ? palette.ReadableAccentBrush
            : palette.NeutralSecondaryBrush;
        var defaultBrush = palette.NeutralPrimaryBrush;

        ShuffleForeground = IsShuffleEnabled ? activeBrush : defaultBrush;
        OrderForeground = IsShuffleEnabled ? defaultBrush : activeBrush;
        RepeatForeground = RepeatMode == RepeatMode.None ? defaultBrush : activeBrush;
    }

    public void ApplyRepeatShuffleForegrounds(Brush activeBrush, Brush inactiveBrush)
    {
        ShuffleForeground = IsShuffleEnabled ? activeBrush : inactiveBrush;
        OrderForeground = IsShuffleEnabled ? inactiveBrush : activeBrush;
        RepeatForeground = RepeatMode == RepeatMode.None ? inactiveBrush : activeBrush;
    }

    private void UpdatePlaybackVisualState(bool isPlaying, bool canPlayPause = true)
    {
        PlayPauseSymbol = isPlaying
            ? Wpf.Ui.Controls.SymbolRegular.Pause24
            : Wpf.Ui.Controls.SymbolRegular.Play24;
        SetCompactTransportState(canPlayPause, isPlaying, canPlayPause);
    }

    #endregion

    #region Lyrics Management

    [ObservableProperty]
    private BulkObservableCollection<LyricLine> lyricLines = new();

    [ObservableProperty]
    private int activeLyricIndex = -1;

    [ObservableProperty]
    private LyricLine? activeLyricLine;

    [ObservableProperty]
    private bool hasLyrics;

    [ObservableProperty]
    private bool canResumeLyricsSync;

    partial void OnActiveLyricIndexChanged(int oldValue, int newValue)
    {
        if (oldValue >= 0 && oldValue < LyricLines.Count)
        {
            LyricLines[oldValue].IsActive = false;
        }

        if (newValue >= 0 && newValue < LyricLines.Count)
        {
            LyricLines[newValue].IsActive = true;
            ActiveLyricLine = LyricLines[newValue];
        }
        else
        {
            ActiveLyricLine = null;
        }
    }

    [RelayCommand]
    private void ResumeLyricsSync()
    {
        CanResumeLyricsSync = false;
    }

    [RelayCommand]
    private void EditLyrics()
    {
        if (_playbackService.CurrentTrack != null)
        {
            _navigationService.OpenEditTrack(_playbackService.CurrentTrack, EditTrackMode.Lyrics);
        }
    }

    private bool SyncLyricsCollection(IReadOnlyList<LyricLine> source)
    {
        if (source.Count == 0 && LyricLines.Count == 0)
        {
            return false;
        }

        if (!LyricLines.SequenceEqual(source))
        {
            LyricLines.ReplaceAll(source);
        }

        return source.Count > 0;
    }

    #endregion

    #region Playback Synchronization

    public void RefreshFromServices()
    {
        SyncWithPlayer();
    }

    private void SyncWithPlayer()
    {
        _syncCts?.Cancel();
        _syncCts = new CancellationTokenSource();
        _asyncTaskRunner.Run(
            SyncWithPlayerAsync,
            _syncCts.Token,
            nameof(SyncWithPlayerAsync));
    }

    private async Task SyncWithPlayerAsync(CancellationToken ct)
    {
        await Task.Yield();
        if (ct.IsCancellationRequested) return;

        var resolved = _playbackSourceResolver.Resolve();

        if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            var track = _playbackService.CurrentTrack;
            if (track != null)
            {
                if (ct.IsCancellationRequested) return;
                Title = track.Title;
                Artist = track.FullArtistDisplay;
                HasTrack = true;
                CurrentTrack = track;
                CoverImage = _libraryService.GetAlbumArt(track, FluentFlyoutWPF.Contracts.MediaArtworkSize.MainCover);
                CoverUrl = track.CoverUrl;
                BackdropImage = CoverImage ?? MediaBackdropStyleService.GetFallbackImageSource();
                IsPlaying = _playbackService.IsPlaying;
                TotalTime = track.Duration.ToString(@"mm\:ss");
                SeekMaximum = track.Duration.TotalSeconds;
                HasLyrics = SyncLyricsCollection(_playbackService.CurrentLyrics);
                ActiveLyricIndex = _playbackService.CurrentLyricIndex;
                UpdatePosition();
                UpdatePlaybackVisualState(IsPlaying);
                UpdateShuffleRepeatState(
                    Settings.ShuffleEnabled || IsShuffleEnabled,
                    _playbackService.IsShuffleEnabled,
                    Settings.RepeatEnabled || RepeatMode != RepeatMode.None,
                    _playbackService.RepeatMode);
                UpdateForegrounds();
                return;
            }
        }
        else if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            var session = resolved.ExternalSession;
            var props = session.ControlSession.SafeGetPlaybackInfo();
            if (ct.IsCancellationRequested) return;
            var mediaProps = await session.ControlSession.SafeTryGetMediaPropertiesAsync().ConfigureAwait(true);
            if (ct.IsCancellationRequested) return;
            
            if (mediaProps != null)
            {
                Title = mediaProps.Title;
                Artist = mediaProps.Artist;
                HasTrack = true;
                CoverImage = (await _mediaArtworkService.LoadThumbnailAsync(
                    mediaProps.Thumbnail,
                    400,
                    ct).ConfigureAwait(true)).Image;
                if (ct.IsCancellationRequested) return;
                CoverUrl = string.Empty;
                BackdropImage = CoverImage ?? MediaBackdropStyleService.GetFallbackImageSource();
                IsPlaying = props?.PlaybackStatus == GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
                
                var timeline = session.ControlSession.SafeGetTimelineProperties();
                if (timeline != null)
                {
                    TimeSpan duration = ExternalHomePageModel.CalculateDuration(
                        timeline.StartTime,
                        timeline.EndTime,
                        timeline.MaxSeekTime);
                    if (duration > TimeSpan.Zero)
                    {
                        TotalTime = ExternalHomePageModel.FormatTime(duration, duration);
                        SeekMaximum = duration.TotalSeconds;
                    }
                    else
                    {
                        TotalTime = "0:00";
                        SeekMaximum = 100;
                    }
                }
                else
                {
                    TotalTime = "0:00";
                    SeekMaximum = 100;
                }
                HasLyrics = SyncLyricsCollection([]);
                ActiveLyricIndex = -1;
                UpdatePosition();
                UpdatePlaybackVisualState(IsPlaying);
                UpdateShuffleRepeatState(
                    Settings.ShuffleEnabled,
                    props?.IsShuffleActive ?? false,
                    Settings.RepeatEnabled,
                    props?.AutoRepeatMode == global::Windows.Media.MediaPlaybackAutoRepeatMode.Track
                        ? RepeatMode.One
                        : props?.AutoRepeatMode == global::Windows.Media.MediaPlaybackAutoRepeatMode.List
                            ? RepeatMode.All
                            : RepeatMode.None);
                UpdateForegrounds();
                return;
            }
        }

        // 3. Default state
        Title = LocalizationManager.GetString("Player_NoTrack", "No track playing");
        Artist = LocalizationManager.GetString("Player_SelectTrackMsg", "Select a track from the library");
        HasTrack = false;
        CurrentTrack = null;
        CoverImage = null;
        CoverUrl = string.Empty;
        BackdropImage = MediaBackdropStyleService.GetFallbackImageSource();
        IsPlaying = false;
        CurrentTime = "0:00";
        TotalTime = "0:00";
        SeekValue = 0;
        SeekMaximum = 100;
        HasLyrics = SyncLyricsCollection([]);
        ActiveLyricIndex = -1;
        UpdatePlaybackVisualState(false, false);
        UpdateShuffleRepeatState(Settings.ShuffleEnabled, false, Settings.RepeatEnabled, RepeatMode.None);
        UpdateForegrounds();
    }

    private void OnTrackChanged(object? sender, EventArgs e) => SyncWithPlayer();

    private void OnPlaybackPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(IPlaybackService.IsPlaying)
            or nameof(IPlaybackService.CurrentTrack)
            or nameof(IPlaybackService.IsShuffleEnabled)
            or nameof(IPlaybackService.RepeatMode))
        {
            SyncWithPlayer();
        }
        else if (e.PropertyName == nameof(IPlaybackService.CurrentPosition))
        {
            UpdatePosition();
        }
        else if (e.PropertyName == nameof(IPlaybackService.CurrentLyrics))
        {
            HasLyrics = SyncLyricsCollection(_playbackService.CurrentLyrics);
            ActiveLyricIndex = _playbackService.CurrentLyricIndex;
        }
        else if (e.PropertyName is nameof(IPlaybackService.CurrentLyricIndex) or nameof(IPlaybackService.CurrentLyricLine))
        {
            ActiveLyricIndex = _playbackService.CurrentLyricIndex;
        }
        else if (e.PropertyName == nameof(IPlaybackService.Volume))
        {
            Volume = _playbackService.Volume;
        }
    }

    private void OnExternalMediaPropertyChanged(
        global::WindowsMediaController.MediaManager.MediaSession session,
        GlobalSystemMediaTransportControlsSessionMediaProperties properties) => SyncWithPlayer();

    private void OnExternalPlaybackStateChanged(
        global::WindowsMediaController.MediaManager.MediaSession session,
        GlobalSystemMediaTransportControlsSessionPlaybackInfo? playbackInfo) => SyncWithPlayer();

    private void OnExternalTimelinePropertyChanged(
        global::WindowsMediaController.MediaManager.MediaSession session,
        GlobalSystemMediaTransportControlsSessionTimelineProperties properties) => UpdatePosition();

    private void OnPlaybackError(object? sender, string message) =>
        _asyncTaskRunner.Run(
            _ => ShowPlaybackErrorAsync(message),
            CancellationToken.None,
            nameof(OnPlaybackError));

    private async Task ShowPlaybackErrorAsync(string message)
    {
        var titleText = LocalizationManager.GetString("Edit_ErrorTitle", "Error");
        await _dialogService.ShowErrorAsync(titleText, message);
    }

    #endregion

    #region Settings & Navigation Handlers

    [ObservableProperty]
    private bool isPlaylistVisible;

    partial void OnIsPlaylistVisibleChanged(bool value)
    {
        if (Settings.LibraryPlaylistVisible != value)
        {
            Settings.LibraryPlaylistVisible = value;
        }
        _settingsService.Save();
    }

    private void OnSettingsPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UserSettings.LibraryPlaylistVisible))
        {
            if (IsPlaylistVisible != Settings.LibraryPlaylistVisible)
            {
                IsPlaylistVisible = Settings.LibraryPlaylistVisible;
            }
        }
    }

    [RelayCommand]
    private void HidePlaylist()
    {
        IsPlaylistVisible = false;
    }

    [RelayCommand]
    private void OpenEqualizer()
    {
        _navigationService.OpenEqualizer();
    }

    #endregion

    #region Resource Cleanup & Service Teardown

    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;
        _syncCts?.Cancel();
        _syncCts?.Dispose();
        _syncCts = null;
        _playbackService.PlaybackError -= OnPlaybackError;
        _playbackService.TrackChanged -= OnTrackChanged;
        _playbackService.PropertyChanged -= OnPlaybackPropertyChanged;
        _externalMediaService.MediaPropertyChanged -= OnExternalMediaPropertyChanged;
        _externalMediaService.PlaybackStateChanged -= OnExternalPlaybackStateChanged;
        _externalMediaService.TimelinePropertyChanged -= OnExternalTimelinePropertyChanged;
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        _messenger.UnregisterAll(this);
        BackdropImage = null;
    }

    #endregion
}
