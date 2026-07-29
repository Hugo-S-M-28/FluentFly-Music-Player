using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyout.Classes.Utils;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Classes.Messages;
using FluentFlyoutWPF.Classes.Utils;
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
    private readonly IPlaybackService _playbackService;
    private readonly ISettingsService _settingsService;
    private readonly ILibraryService _libraryService;
    private readonly Visualizer _visualizer;
    private readonly IMessenger _messenger;
    private readonly HomePageModel _model;
    private bool _isActive;
    private double _availableWidth;

    public HomePageViewModel(
        HomePageModel model,
        NowPlayingViewModel player,
        PlaylistControlViewModel playlist,
        IPlaybackService playbackService,
        ISettingsService settingsService,
        ILibraryService libraryService,
        Visualizer visualizer,
        IMessenger messenger)
    {
        _model = model;
        Player = player;
        Playlist = playlist;
        _playbackService = playbackService;
        _settingsService = settingsService;
        _libraryService = libraryService;
        _visualizer = visualizer;
        _messenger = messenger;
        layout = _model.CalculateLayout(0, false);
    }

    public NowPlayingViewModel Player { get; }
    public PlaylistControlViewModel Playlist { get; }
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

    public void Activate()
    {
        if (_isActive)
        {
            return;
        }

        _isActive = true;
        _visualizer.AddClient();
        VisualizerSource = _visualizer.Bitmap;
        Settings.PropertyChanged += SettingsOnPropertyChanged;
        _libraryService.TrackMetadataUpdated += LibraryOnTrackMetadataUpdated;
        Player.PropertyChanged += PlayerOnPropertyChanged;
        _messenger.Register<UpdateAccentColorMessage>(this, static (recipient, _) =>
        {
            ((HomePageViewModel)recipient).DispatchRefreshAccent();
        });

        Player.RefreshFromServices();
        RefreshAccent();
    }

    public void Deactivate()
    {
        if (!_isActive)
        {
            return;
        }

        _isActive = false;
        Settings.PropertyChanged -= SettingsOnPropertyChanged;
        _libraryService.TrackMetadataUpdated -= LibraryOnTrackMetadataUpdated;
        Player.PropertyChanged -= PlayerOnPropertyChanged;
        _messenger.UnregisterAll(this);
        _visualizer.RemoveClient();
        VisualizerSource = null;
    }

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

    /// <summary>
    /// Updates the immutable layout description consumed by HomePage.xaml.
    /// The page only reports its available width; it never rearranges visual
    /// elements from code-behind.
    /// </summary>
    public void UpdateLayout(double availableWidth)
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher is not null && !dispatcher.CheckAccess())
        {
            _ = dispatcher.InvokeAsync(() => ApplyLayout(availableWidth));
            return;
        }

        ApplyLayout(availableWidth);
    }

    private void ApplyLayout(double availableWidth)
    {
        _availableWidth = availableWidth;
        Layout = _model.CalculateLayout(_availableWidth, Player.IsPlaylistVisible);
    }

    private void DispatchRefreshAccent()
    {
        var dispatcher = Application.Current?.Dispatcher;
        if (dispatcher == null || dispatcher.CheckAccess())
        {
            RefreshAccent();
        }
        else
        {
            _ = dispatcher.InvokeAsync(RefreshAccent);
        }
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
            Application.Current?.Dispatcher?.Invoke(Player.RefreshFromServices);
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

    public void Dispose()
    {
        Deactivate();
    }
}
