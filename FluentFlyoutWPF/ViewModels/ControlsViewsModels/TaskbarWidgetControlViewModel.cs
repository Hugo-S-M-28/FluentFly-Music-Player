using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Models.Messages;
using FluentFlyoutWPF.Services;
using System;
using System.ComponentModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using Windows.Media.Control;
using Wpf.Ui.Controls;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

#region Taskbar Widget Control ViewModel

public partial class TaskbarWidgetControlViewModel : ObservableObject, IDisposable
{
    #region Dependencies & Lifetime

    private readonly IPlaybackService _playbackService;
    private readonly IPlaybackSourceResolver _playbackSourceResolver;
    private readonly ISettingsService _settingsService;
    private readonly IFlyoutAnimationService _animationService;
    private readonly IMessenger _messenger;
    private readonly IUiDispatcher _uiDispatcher;

    public TaskbarWidgetControlModel ControlModel { get; }

    #endregion

    #region Public Observables

    [ObservableProperty]
    private Brush titleForeground = ThemeResourceHelper.GetPrimaryTextSolidBrush();

    [ObservableProperty]
    private Brush secondaryForeground = ThemeResourceHelper.GetSecondaryTextSolidBrush();

    [ObservableProperty]
    private Brush controlsForeground = ThemeResourceHelper.GetSecondaryTextSolidBrush();

    [ObservableProperty]
    private string title = string.Empty;

    [ObservableProperty]
    private string artist = string.Empty;

    [ObservableProperty]
    private ImageSource? coverImage;

    [ObservableProperty]
    private ImageSource? backdropImage;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(WidgetVisibility))]
    private bool hasMedia;

    [ObservableProperty]
    private bool isPaused = true;

    [ObservableProperty]
    private string tooltipText = string.Empty;

    [ObservableProperty]
    private SymbolRegular playPauseSymbol = SymbolRegular.Pause24;

    [ObservableProperty]
    private SymbolRegular placeholderSymbol = SymbolRegular.MusicNote220;

    [ObservableProperty]
    private Visibility placeholderVisibility = Visibility.Visible;

    [ObservableProperty]
    private Visibility songInfoVisibility = Visibility.Collapsed;

    [ObservableProperty]
    private Visibility artistVisibility = Visibility.Collapsed;

    [ObservableProperty]
    private Visibility controlsVisibility = Visibility.Collapsed;

    [ObservableProperty]
    private double coverOpacity = 1;

    [ObservableProperty]
    private bool canPrevious;

    [ObservableProperty]
    private bool canPlayPause;

    [ObservableProperty]
    private bool canNext;

    [ObservableProperty]
    private double previousOpacity = 0.5;

    [ObservableProperty]
    private double playPauseOpacity = 0.5;

    [ObservableProperty]
    private double nextOpacity = 0.5;

    #endregion

    #region Constructor & Initialization

    public TaskbarWidgetControlViewModel(
        IPlaybackService playbackService,
        IPlaybackSourceResolver playbackSourceResolver,
        ISettingsService settingsService,
        IMessenger messenger,
        IUiDispatcher uiDispatcher,
        IFlyoutAnimationService animationService,
        TaskbarWidgetControlModel controlModel)
    {
        _playbackService = playbackService;
        _playbackSourceResolver = playbackSourceResolver;
        _settingsService = settingsService;
        _messenger = messenger;
        _uiDispatcher = uiDispatcher;
        _animationService = animationService;
        ControlModel = controlModel;
        Settings.PropertyChanged += OnSettingsPropertyChanged;

        UpdateAccentColors();

        _messenger.Register<UpdateAccentColorMessage>(this, static (recipient, _) =>
        {
            var viewModel = (TaskbarWidgetControlViewModel)recipient;
            viewModel._uiDispatcher.Invoke(viewModel.UpdateAccentColors);
        });
    }

    #endregion

    #region Accent Colors

    public void UpdateAccentColors()
    {
        var palette =
            AccentColorResolver.ResolvePalette(Settings);

        TitleForeground =
            palette.IsAccentActive
                ? palette.ReadableAccentBrush
                : palette.NeutralPrimaryBrush;

        SecondaryForeground =
            palette.IsAccentActive
                ? palette.ReadableSecondaryBrush
                : palette.NeutralSecondaryBrush;

        ControlsForeground =
            palette.IsAccentActive
                ? palette.ReadableAccentBrush
                : palette.NeutralSecondaryBrush;
    }

    #endregion

    #region Settings & Layout Synchronization

    public UserSettings Settings => _settingsService.Current;
    public bool TaskbarWidgetAnimated => Settings.TaskbarWidgetAnimated;
    public bool TaskbarWidgetControlsEnabled => Settings.TaskbarWidgetControlsEnabled;
    public bool CoverArtGlowEnabled => Settings.CoverArtGlowEnabled;
    public int TaskbarWidgetControlsPosition => Settings.TaskbarWidgetControlsPosition;

    public TaskbarWidgetControlLayout ControlLayout
    {
        get
        {
            TaskbarWidgetControlLayoutState state =
                ControlModel.CalculateControlLayout(
                    Settings.TaskbarWidgetControlsEnabled,
                    Settings.TaskbarWidgetControlsPosition);

            return new TaskbarWidgetControlLayout(
                state.ControlsColumn,
                new GridLength(state.LeftControlsWidth),
                new GridLength(state.LeftControlsGapWidth),
                new GridLength(state.RightControlsWidth),
                new GridLength(state.TextControlsGapWidth));
        }
    }

    public bool TaskbarWidgetHideCompletely => Settings.TaskbarWidgetHideCompletely;

    public Visibility WidgetVisibility =>
        HasMedia || !Settings.TaskbarWidgetHideCompletely
            ? Visibility.Visible
            : Visibility.Collapsed;

    public int AnimationDuration => _animationService.GetDuration();

    private void OnSettingsPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (!string.IsNullOrEmpty(e.PropertyName))
        {
            OnPropertyChanged(e.PropertyName);

            if (e.PropertyName is nameof(UserSettings.UseAlbumArtAsAccentColor) or
                nameof(UserSettings.UseCustomAccentColor) or
                nameof(UserSettings.CustomAccentColorHex) or
                nameof(UserSettings.TaskbarWidgetControlsEnabled))
            {
                UpdateAccentColors();
            }

            if (e.PropertyName is nameof(UserSettings.CoverArtGlowEnabled))
            {
                OnPropertyChanged(nameof(CoverArtGlowEnabled));
            }

            if (e.PropertyName is nameof(UserSettings.TaskbarWidgetControlsEnabled) or
                nameof(UserSettings.TaskbarWidgetControlsPosition))
            {
                OnPropertyChanged(nameof(ControlLayout));
            }

            if (e.PropertyName == nameof(UserSettings.TaskbarWidgetHideCompletely))
            {
                OnPropertyChanged(nameof(WidgetVisibility));
            }
        }
    }

    public (double LogicalWidth, double LogicalHeight, double AvailableTextWidth) CalculateWidgetSize()
    {
        if (!string.Equals(Title, ControlModel.CachedTitleText, StringComparison.Ordinal))
        {
            ControlModel.CachedTitleWidth = StringWidth.GetStringWidth(Title, 12);
            ControlModel.CachedTitleText = Title;
        }

        if (!string.Equals(Artist, ControlModel.CachedArtistText, StringComparison.Ordinal))
        {
            ControlModel.CachedArtistWidth = StringWidth.GetStringWidth(Artist, 12);
            ControlModel.CachedArtistText = Artist;
        }

        bool controlsEnabled =
            Settings.TaskbarWidgetControlsEnabled &&
            ControlsVisibility == Visibility.Visible;

        TaskbarWidgetLayout layout =
            ControlModel.CalculateLayout(controlsEnabled);

        return (layout.LogicalWidth, layout.LogicalHeight, layout.AvailableTextWidth);
    }

    #endregion

    #region Playback Commands

    [RelayCommand]
    private async Task Previous()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            await resolved.ExternalSession.ControlSession.SafeTrySkipPreviousAsync();
        }
        else if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.PlayPrevious();
        }
    }

    [RelayCommand]
    private async Task PlayPause()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            if (IsPaused)
            {
                await resolved.ExternalSession.ControlSession.SafeTryPlayAsync();
            }
            else
            {
                await resolved.ExternalSession.ControlSession.SafeTryPauseAsync();
            }
        }
        else if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.TogglePlayPause();
        }
    }

    [RelayCommand]
    private async Task Next()
    {
        var resolved = _playbackSourceResolver.Resolve();
        if (resolved.Kind == PlaybackSourceKind.External && resolved.ExternalSession != null)
        {
            await resolved.ExternalSession.ControlSession.SafeTrySkipNextAsync();
        }
        else if (resolved.Kind == PlaybackSourceKind.Internal)
        {
            _playbackService.PlayNext();
        }
    }

    [RelayCommand]
    private void OpenFlyout()
    {
        _messenger.Send(new ShowMediaFlyoutMessage(toggleMode: true, forceShow: true));
    }

    #endregion

    #region Playback State Updates

    public bool UpdatePlayback(
        string title,
        string artist,
        BitmapImage? icon,
        GlobalSystemMediaTransportControlsSessionPlaybackStatus? playbackStatus,
        GlobalSystemMediaTransportControlsSessionPlaybackControls? playbackControls = null)
    {
        if (title == "-" && artist == "-")
        {
            ClearPlayback();
            return false;
        }

        string normalizedTitle = !string.IsNullOrEmpty(title) ? title : "-";
        string normalizedArtist = !string.IsNullOrEmpty(artist) ? artist : "-";
        bool trackChanged =
            !string.Equals(Title, normalizedTitle, StringComparison.Ordinal) ||
            !string.Equals(Artist, normalizedArtist, StringComparison.Ordinal);

        Title = normalizedTitle;
        Artist = normalizedArtist;
        TooltipText = BuildTooltip(title, artist);
        HasMedia = true;
        IsPaused = playbackStatus != GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing;
        PlayPauseSymbol = IsPaused ? SymbolRegular.Play24 : SymbolRegular.Pause24;
        SongInfoVisibility = Visibility.Visible;
        ArtistVisibility = !string.IsNullOrEmpty(artist) ? Visibility.Visible : Visibility.Collapsed;
        ControlsVisibility = Settings.TaskbarWidgetControlsEnabled ? Visibility.Visible : Visibility.Collapsed;

        UpdateCoverState(icon);
        UpdateControlState(playbackControls);

        return trackChanged;
    }

    public void ClearPlayback()
    {
        HasMedia = false;
        IsPaused = true;
        Title = string.Empty;
        Artist = string.Empty;
        TooltipText = string.Empty;
        CoverImage = null;
        CoverOpacity = 1;
        PlaceholderSymbol = SymbolRegular.MusicNote220;
        PlaceholderVisibility = Visibility.Visible;
        SongInfoVisibility = Visibility.Collapsed;
        ArtistVisibility = Visibility.Collapsed;
        ControlsVisibility = Visibility.Collapsed;
        CanPrevious = false;
        CanPlayPause = false;
        CanNext = false;
        PreviousOpacity = 0.5;
        PlayPauseOpacity = 0.5;
        NextOpacity = 0.5;
    }

    #endregion

    #region Cover & Controls Presentation

    private void UpdateCoverState(
        BitmapImage? icon)
    {
        CoverImage = icon;

        if (icon == null)
        {
            PlaceholderSymbol = SymbolRegular.MusicNote220;
            PlaceholderVisibility = Visibility.Visible;
            CoverOpacity = 1;
            return;
        }

        if (IsPaused)
        {
            PlaceholderSymbol = SymbolRegular.Pause24;
            PlaceholderVisibility = Visibility.Visible;
            CoverOpacity = 0.4;
        }
        else
        {
            PlaceholderVisibility = Visibility.Collapsed;
            CoverOpacity = 1;
        }
    }

    private void UpdateControlState(
        GlobalSystemMediaTransportControlsSessionPlaybackControls? playbackControls)
    {
        if (Settings.TaskbarWidgetControlsEnabled && playbackControls != null)
        {
            SetControlState(
                playbackControls.IsPreviousEnabled,
                playbackControls.IsPauseEnabled || playbackControls.IsPlayEnabled,
                playbackControls.IsNextEnabled);
        }
        else if (Settings.TaskbarWidgetControlsEnabled)
        {
            SetControlState(
                _playbackService.CanGoPrevious,
                canPlayPause: true,
                _playbackService.CanGoNext);
        }
        else
        {
            SetControlState(false, false, false);
        }
    }

    private void SetControlState(
        bool canPrevious,
        bool canPlayPause,
        bool canNext)
    {
        CanPrevious = canPrevious;
        CanPlayPause = canPlayPause;
        CanNext = canNext;
        PreviousOpacity = canPrevious ? 1 : 0.5;
        PlayPauseOpacity = canPlayPause ? 1 : 0.5;
        NextOpacity = canNext ? 1 : 0.5;
    }

    private static string BuildTooltip(
        string title,
        string artist)
    {
        var tooltip = !string.IsNullOrEmpty(title) ? title : string.Empty;
        tooltip += !string.IsNullOrEmpty(artist) ? "\n\n" + artist : string.Empty;
        return tooltip;
    }

    #endregion

    #region Disposal

    public void Dispose()
    {
        Settings.PropertyChanged -= OnSettingsPropertyChanged;
        _messenger.UnregisterAll(this);
    }

    #endregion
}

#endregion

#region Taskbar Widget Control Layout Struct

public readonly record struct TaskbarWidgetControlLayout(
    int ControlsColumn,
    GridLength LeftControlsWidth,
    GridLength LeftControlsGapWidth,
    GridLength RightControlsWidth,
    GridLength TextControlsGapWidth);

#endregion
