using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System.ComponentModel;
using System.Linq;
using System.Windows;
using System.Windows.Media;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public partial class HomePageViewModel : ObservableObject, IDisposable
{
    #region Home Page Dependencies & Initialization Lifecycle

    private readonly IPlaybackService _playbackService;
    private readonly ISettingsService _settingsService;
    private readonly ILibraryService _libraryService;
    private readonly IAudioVisualizerSource _visualizer;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly IPlaybackPresentationRefresher _playbackPresentationRefresher;
    private readonly HomePageModel _model;
    private bool _isActive;
    private double _availableWidth;

    public HomePageViewModel(
        HomePageModel model,
        NowPlayingViewModel player,
        PlaylistControlViewModel playlist,
        LyricsControlViewModel lyrics,
        IPlaybackService playbackService,
        ISettingsService settingsService,
        ILibraryService libraryService,
        IAudioVisualizerSource visualizer,
        IMessenger messenger,
        IUiDispatcher uiDispatcher,
        IPlaybackPresentationRefresher playbackPresentationRefresher)
    {
        _model = model;
        Player = player;
        Playlist = playlist;
        Lyrics = lyrics;
        _playbackService = playbackService;
        _settingsService = settingsService;
        _libraryService = libraryService;
        _visualizer = visualizer;
        _messenger = messenger;
        _uiDispatcher = uiDispatcher;
        _playbackPresentationRefresher = playbackPresentationRefresher;
        layout = ProjectLayout(_model.CalculateLayout(0, player.IsPlaylistVisible));
    }

    public NowPlayingViewModel Player { get; }
    public PlaylistControlViewModel Playlist { get; }
    public LyricsControlViewModel Lyrics { get; }
    public UserSettings Settings => _settingsService.Current;

    [ObservableProperty]
    private HomePageLayout layout;

    [ObservableProperty]
    private ImageSource? visualizerSource;

    [ObservableProperty]
    private Brush? accentBrush;

    [ObservableProperty]
    private Brush? readableAccentBrush;

    [ObservableProperty]
    private Brush? accentContrastBrush;

    [ObservableProperty]
    private Brush? subtleAccentBrush;

    #endregion

    #region View Activation & Visualizer Subscription

    public void Activate()
    {
        if (_isActive)
        {
            return;
        }

        _isActive = true;
        _layoutGeneration++;
        _visualizer.AddClient();
        VisualizerSource = _visualizer.ImageSource;
        Settings.PropertyChanged += SettingsOnPropertyChanged;
        _libraryService.TrackMetadataUpdated += LibraryOnTrackMetadataUpdated;
        Player.PropertyChanged += PlayerOnPropertyChanged;
        _messenger.Register<UpdateAccentColorMessage>(this, static (recipient, _) =>
        {
            ((HomePageViewModel)recipient).DispatchRefreshAccent();
        });

        _playbackPresentationRefresher.RefreshFromServices();
        RefreshAccent();
        UpdateLayout(_availableWidth);
    }

    public void Deactivate()
    {
        if (!_isActive)
        {
            return;
        }

        _isActive = false;
        _layoutGeneration++;
        _layoutQueued = false;
        Settings.PropertyChanged -= SettingsOnPropertyChanged;
        _libraryService.TrackMetadataUpdated -= LibraryOnTrackMetadataUpdated;
        Player.PropertyChanged -= PlayerOnPropertyChanged;
        _messenger.UnregisterAll(this);
        _visualizer.RemoveClient();
        VisualizerSource = null;
    }

    #endregion

    #region Accent Color Resolution & Theme Refresh

    public void RefreshAccent()
    {
        var palette = AccentColorResolver.ResolvePalette(Settings);

        if (palette.IsAccentActive)
        {
            AccentBrush = palette.AccentBrush;
            ReadableAccentBrush = palette.ReadableAccentBrush;
            AccentContrastBrush = palette.OnAccentBrush;
            SubtleAccentBrush = palette.TertiaryAccentBrush;
            Player.ApplyRepeatShuffleForegrounds(
                palette.ReadableAccentBrush,
                palette.NeutralPrimaryBrush);
        }
        else
        {
            AccentBrush = null;
            ReadableAccentBrush = null;
            AccentContrastBrush = null;
            SubtleAccentBrush = null;
            Player.ApplyRepeatShuffleForegrounds(
                palette.NeutralSecondaryBrush,
                palette.NeutralPrimaryBrush);
        }
    }

    #endregion

    #region Adaptive Layout Engine

    private bool _layoutQueued;
    private double _pendingWidth;
    private int _layoutGeneration;

    /// <summary>
    /// Updates the immutable layout description consumed by HomePage.xaml.
    /// The page only reports its available width; it never rearranges visual
    /// elements from code-behind.
    /// </summary>
    public void UpdateLayout(double availableWidth)
    {
        _pendingWidth = availableWidth;
        if (_layoutQueued)
        {
            return;
        }

        _layoutQueued = true;
        int generation = _layoutGeneration;
        _ = _uiDispatcher.InvokeAsync(() =>
        {
            _layoutQueued = false;
            if (generation != _layoutGeneration || !_isActive)
            {
                return;
            }

            ApplyLayout(_pendingWidth);
        });
    }

    private void ApplyLayout(double availableWidth)
    {
        if (availableWidth > 0)
        {
            _availableWidth = availableWidth;
        }

        var newLayout = ProjectLayout(_model.CalculateLayout(
            _availableWidth > 0 ? _availableWidth : 1200,
            Player.IsPlaylistVisible));

        if (Layout != newLayout)
        {
            Layout = newLayout;
        }
    }

    private static HomePageLayout ProjectLayout(HomePageLayoutState state) => new(
        state.IsCompact,
        state.IsPlaylistVisible,
        state.LyricsWidthRatio,
        ToGridLength(state.HomeCoverHostColumnWidth),
        ToGridLength(state.HomeLyricsHostColumnWidth),
        ToGridLength(state.HomePlaylistHostColumnWidth),
        state.MainContentColumnSpan,
        ToThickness(state.MainContentMargin),
        ToGridLength(state.NowPlayingPrimaryRowHeight),
        ToGridLength(state.NowPlayingSecondaryRowHeight),
        ToGridLength(state.NowPlayingCoverColumnWidth),
        ToGridLength(state.NowPlayingLyricsColumnWidth),
        state.CoverRow,
        state.CoverColumn,
        state.CoverColumnSpan,
        ToThickness(state.CoverMargin),
        state.LyricsRow,
        state.LyricsColumn,
        state.LyricsColumnSpan,
        ToThickness(state.LyricsMargin),
        ToThickness(state.LyricsPadding),
        state.LyricsMinHeight);

    private static GridLength ToGridLength(LayoutLength length) => length.Unit switch
    {
        LayoutLengthUnit.Star => new GridLength(length.Value, GridUnitType.Star),
        LayoutLengthUnit.Auto => GridLength.Auto,
        _ => new GridLength(length.Value)
    };

    private static Thickness ToThickness(LayoutInsets insets) =>
        new(insets.Left, insets.Top, insets.Right, insets.Bottom);

    #endregion

    #region Settings & Playback Event Handlers

    private void DispatchRefreshAccent()
    {
        _ = _uiDispatcher.InvokeAsync(RefreshAccent);
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UserSettings.MediaFlyoutBackgroundBlur))
        {
            OnPropertyChanged(nameof(Settings));
        }
    }

    private void LibraryOnTrackMetadataUpdated(object? sender, TrackModel track)
    {
        if (track.FilePath == _playbackService.CurrentTrack?.FilePath)
        {
            _uiDispatcher.Invoke(_playbackPresentationRefresher.RefreshFromServices);
        }
    }

    private void PlayerOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(NowPlayingViewModel.IsShuffleEnabled)
            or nameof(NowPlayingViewModel.RepeatMode))
        {
            DispatchRefreshAccent();
        }
        else if (e.PropertyName == nameof(NowPlayingViewModel.IsPlaylistVisible))
        {
            UpdateLayout(_availableWidth);
        }
    }

    #endregion

    #region Resource Cleanup & Disposal

    public void Dispose()
    {
        Deactivate();
    }

    #endregion
}

#region Supporting Records

public sealed record HomePageLayout(
    bool IsCompact,
    bool IsPlaylistVisible,
    double LyricsWidthRatio,
    GridLength HomeCoverHostColumnWidth,
    GridLength HomeLyricsHostColumnWidth,
    GridLength HomePlaylistHostColumnWidth,
    int MainContentColumnSpan,
    Thickness MainContentMargin,
    GridLength NowPlayingPrimaryRowHeight,
    GridLength NowPlayingSecondaryRowHeight,
    GridLength NowPlayingCoverColumnWidth,
    GridLength NowPlayingLyricsColumnWidth,
    int CoverRow,
    int CoverColumn,
    int CoverColumnSpan,
    Thickness CoverMargin,
    int LyricsRow,
    int LyricsColumn,
    int LyricsColumnSpan,
    Thickness LyricsMargin,
    Thickness LyricsPadding,
    double LyricsMinHeight);

#endregion
