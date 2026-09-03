using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Data;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public partial class LibraryPageViewModel : ObservableObject, IDisposable
{
    #region Dependencies, State & Lifetime

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();

    private static readonly IValueConverter AlphabetGroupConverter =
        new AlphabetGroupNameConverter();

    private readonly IUiScheduler _uiScheduler;
    private readonly IUiDispatcher _uiDispatcher;

    private readonly ILibraryService _libraryService;
    private readonly IPlaybackService _playbackService;
    private readonly IAppNavigationService _navigationService;
    private readonly ISystemShellService _systemShellService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IDialogService _dialogService;
    private readonly ISettingsService _settingsService;

    private readonly LibraryPageModel _layoutModel;

    private IDisposable? _searchDebounceWork;
    private IDisposable? _alphabetNotificationWork;

    private CancellationTokenSource? _albumsCts;
    private CancellationTokenSource? _artistsCts;

    private LibraryPlaybackSnapshot _visiblePlaybackSnapshot =
        LibraryPlaybackSnapshot.Empty;

    private string _normalizedSearchText = string.Empty;

    private bool _isInitialized;
    private bool _tracksViewNeedsRefresh = true;
    private bool _visiblePlaybackSnapshotNeedsRefresh = true;
    private bool _albumsViewNeedsRefresh = true;
    private bool _artistsViewNeedsRefresh = true;

    private double _availableWidth = 1200;

    public PlaylistControlViewModel Playlist { get; }

    public IMediaArtworkService ArtworkLoader { get; }

    #endregion

    #region Collections & Public View State

    public BulkObservableCollection<LibraryItemEntry> FilteredFlatAlbums { get; } = new();

    public BulkObservableCollection<LibraryItemEntry> FilteredFlatArtists { get; } = new();

    public UserSettings Settings => _settingsService.Current;

    public LibraryPageModel PageModel => _layoutModel;

    public ICollectionView TracksView { get; }

    public bool CanSortByArtist =>
        IsSortPropertyAvailable(
            "Artist",
            Settings.LibrarySelectedTab);

    public bool CanSortByAlbum =>
        IsSortPropertyAvailable(
            "Album",
            Settings.LibrarySelectedTab);

    public bool CanSortByDuration =>
        IsSortPropertyAvailable(
            "Duration",
            Settings.LibrarySelectedTab);

    public bool CanSortByPlayCount =>
        IsSortPropertyAvailable(
            "PlayCount",
            Settings.LibrarySelectedTab);

    public bool IsPlayCountSortActive =>
        Settings.LibrarySortProperty == "PlayCount";

    public bool ShowAlphabetIndex =>
        Layout.ShowAlphabetIndex &&
        UsesAlphabeticalGrouping(Settings.LibrarySortProperty);

    public IReadOnlyList<string> AlphabetIndex { get; } =
    [
        "#",
        "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L",
        "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z"
    ];

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string currentSortLabel = string.Empty;

    [ObservableProperty]
    private Wpf.Ui.Controls.SymbolRegular sortDirectionSymbol =
        Wpf.Ui.Controls.SymbolRegular.ArrowSortUp24;

    [ObservableProperty]
    private bool isShuffleEnabled;

    [ObservableProperty]
    private Wpf.Ui.Controls.SymbolRegular shuffleSymbol =
        Wpf.Ui.Controls.SymbolRegular.ArrowShuffleOff24;

    [ObservableProperty]
    private string? requestedScrollLetter;

    [ObservableProperty]
    private object? requestedScrollItem;

    [ObservableProperty]
    private string alphabetNotificationMessage = string.Empty;

    [ObservableProperty]
    private bool isAlphabetNotificationVisible;

    [ObservableProperty]
    private bool isLibraryLoading;

    [ObservableProperty]
    private LibraryPageLayout layout;

    #endregion

    #region Constructor & Initialization

    public LibraryPageViewModel(
        LibraryPageModel layoutModel,
        ILibraryService libraryService,
        IPlaybackService playbackService,
        IAppNavigationService navigationService,
        ISystemShellService systemShellService,
        IFileDialogService fileDialogService,
        IDialogService dialogService,
        PlaylistControlViewModel playlist,
        ISettingsService settingsService,
        IUiScheduler uiScheduler,
        IUiDispatcher uiDispatcher,
        IMediaArtworkService artworkLoader)
    {
        _layoutModel = layoutModel;
        _libraryService = libraryService;
        _playbackService = playbackService;
        _navigationService = navigationService;
        _systemShellService = systemShellService;
        _fileDialogService = fileDialogService;
        _dialogService = dialogService;
        _settingsService = settingsService;
        _uiScheduler = uiScheduler;
        _uiDispatcher = uiDispatcher;

        ArtworkLoader = artworkLoader;
        Playlist = playlist;

        Layout = _layoutModel.CalculateLayout(
            _availableWidth,
            Settings.LibraryPlaylistVisible);

        TracksView = CollectionViewSource.GetDefaultView(
            _libraryService.Tracks);

        TracksView.Filter = TrackFilter;
        TracksView.CollectionChanged += TracksViewOnCollectionChanged;

        SearchText = Settings.LibrarySearchText;
        _normalizedSearchText = NormalizeSearchText(SearchText);

        Settings.PropertyChanged += SettingsOnPropertyChanged;

        _playbackService.PropertyChanged +=
            PlaybackServiceOnPropertyChanged;

        _libraryService.TrackMetadataUpdated +=
            LibraryServiceOnTrackMetadataUpdated;

        _libraryService.TrackPlayCountUpdated +=
            LibraryServiceOnTrackPlayCountUpdated;

        UpdateBindings();
        SyncVisualState();
    }

    public async Task InitializeAsync()
    {
        if (_isInitialized)
        {
            return;
        }

        if (_libraryService.Tracks.Count == 0)
        {
            IsLibraryLoading = true;

            await _libraryService.InitializeAsync();

            IsLibraryLoading = false;
        }

        _isInitialized = true;

        MarkViewsDirty();
        EnsureActiveViewUpToDate();
    }

    [RelayCommand]
    private Task InitializeViewAsync()
    {
        return InitializeAsync();
    }

    #endregion

    #region Search & Filtering

    partial void OnSearchTextChanged(string value)
    {
        _normalizedSearchText = NormalizeSearchText(value);

        _searchDebounceWork?.Dispose();

        _searchDebounceWork = _uiScheduler.Schedule(
            TimeSpan.FromMilliseconds(300),
            ApplySearchFilter);
    }

    private void ApplySearchFilter()
    {
        _searchDebounceWork?.Dispose();
        _searchDebounceWork = null;

        Settings.LibrarySearchText = SearchText;

        _normalizedSearchText =
            NormalizeSearchText(SearchText);

        MarkViewsDirty();
        RefreshActiveView();
    }

    public void RefreshFilters()
    {
        MarkViewsDirty();
        RefreshActiveView();
    }

    public IReadOnlyList<TrackModel> GetVisibleTracks()
    {
        EnsureViewUpToDate(0);

        return _visiblePlaybackSnapshot.Tracks;
    }

    private bool TrackFilter(object item)
    {
        if (item is not TrackModel track)
        {
            return false;
        }

        if (Settings.LibraryLyricsFilterEnabled &&
            !track.HasLyrics)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(_normalizedSearchText))
        {
            return true;
        }

        return track.SearchIndex.Contains(
            _normalizedSearchText,
            StringComparison.Ordinal);
    }

    private void TracksViewOnCollectionChanged(
        object? sender,
        NotifyCollectionChangedEventArgs e)
    {
        RebuildVisiblePlaybackSnapshot();
    }

    private void RebuildVisiblePlaybackSnapshot()
    {
        _visiblePlaybackSnapshot =
            LibraryPlaybackSnapshot.Create(
                TracksView.Cast<TrackModel>());

        _visiblePlaybackSnapshotNeedsRefresh = false;
    }

    #endregion

    #region Sorting & Sort State

    public void ApplySortProperty(string propertyName)
    {
        if (!IsSortPropertyAvailable(
                propertyName,
                Settings.LibrarySelectedTab))
        {
            propertyName = "Title";
        }

        Settings.LibrarySortProperty = propertyName;

        Settings.LibrarySortAscending =
            propertyName is not "PlayCount" and not "Duration";

        _settingsService.Save();

        CurrentSortLabel =
            GetSortLabel(propertyName);

        OnPropertyChanged(nameof(ShowAlphabetIndex));

        UpdateBindings();
    }

    [RelayCommand]
    public void ApplySortPropertyFromMenu(string? propertyName)
    {
        if (string.IsNullOrWhiteSpace(propertyName))
        {
            return;
        }

        ApplySortProperty(propertyName);
    }

    [RelayCommand]
    public void ToggleSortDirection()
    {
        Settings.LibrarySortAscending =
            !Settings.LibrarySortAscending;

        _settingsService.Save();

        UpdateBindings();
    }

    private void NormalizeSortForSelectedTab()
    {
        if (IsSortPropertyAvailable(
                Settings.LibrarySortProperty,
                Settings.LibrarySelectedTab))
        {
            return;
        }

        Settings.LibrarySortProperty = "Title";
        Settings.LibrarySortAscending = true;

        _settingsService.Save();
    }

    public static bool IsSortPropertyAvailable(
        string propertyName,
        int tabIndex)
    {
        return tabIndex switch
        {
            1 =>
                propertyName is
                    "Title" or
                    "Artist" or
                    "Duration" or
                    "PlayCount",

            2 =>
                propertyName is
                    "Title" or
                    "Duration" or
                    "PlayCount",

            _ =>
                propertyName is
                    "Title" or
                    "Artist" or
                    "Album" or
                    "Duration" or
                    "PlayCount"
        };
    }

    public static bool UsesAlphabeticalGrouping(
        string propertyName)
    {
        return propertyName is
            "Title" or
            "Artist" or
            "Album";
    }

    private static string GetSortLabel(
        string sortProperty)
    {
        string resourceKey = sortProperty switch
        {
            "Artist" => "Lib_Sort_Artist",
            "Album" => "Lib_Sort_Album",
            "Duration" => "Lib_Sort_Duration",
            "PlayCount" => "Lib_Sort_PlayCount",
            _ => "Lib_Sort_Title"
        };

        return LocalizationManager.GetString(
            resourceKey,
            sortProperty);
    }

    #endregion

    #region Playback & Queue

    [RelayCommand]
    public void PlayVisibleTracks()
    {
        IReadOnlyList<TrackModel> tracks =
            GetVisibleTracks();

        if (tracks.Count == 0)
        {
            return;
        }

        EnsureInternalPlayerEnabled();

        _playbackService.IsShuffleEnabled = false;
        _playbackService.PlayQueue(tracks, 0);

        SyncVisualState();
    }

    [RelayCommand]
    public void PlayTrack(TrackModel? track)
    {
        if (track == null)
        {
            return;
        }

        EnsureInternalPlayerEnabled();

        if (_tracksViewNeedsRefresh ||
            _visiblePlaybackSnapshotNeedsRefresh)
        {
            EnsureViewUpToDate(0);
        }

        LibraryPlaybackSnapshot snapshot =
            _visiblePlaybackSnapshot;

        if (snapshot.TryGetIndex(
                track,
                out int index))
        {
            _playbackService.PlayQueue(
                snapshot.Tracks,
                index);

            return;
        }

        _playbackService.PlayQueue(
            [track],
            0);
    }

    [RelayCommand]
    public void AddToQueue(TrackModel? track)
    {
        if (track == null)
        {
            return;
        }

        EnsureInternalPlayerEnabled();

        _playbackService.AddToQueue(track);
    }

    [RelayCommand]
    public void PlayShuffled()
    {
        // A shuffle request always creates a fresh Fisher-Yates order.
        // Turning the active mode off first forces the service to rebuild
        // the shuffled queue from the original queue.
        if (_playbackService.IsShuffleEnabled)
        {
            _playbackService.IsShuffleEnabled = false;
        }

        SetShuffleEnabled(true);
    }

    [RelayCommand]
    public void ToggleShuffle()
    {
        PlayShuffled();
    }

    [RelayCommand]
    public void PlayInOrder()
    {
        SetShuffleEnabled(false);
    }

    [RelayCommand]
    public void ToggleLyricsFilter()
    {
        _settingsService.Save();

        RefreshFilters();
    }

    private void SetShuffleEnabled(bool enabled)
    {
        _playbackService.IsShuffleEnabled = enabled;

        SyncVisualState();
    }

    private void EnsureInternalPlayerEnabled()
    {
        if (!Settings.InternalPlayerEnabled)
        {
            Settings.InternalPlayerEnabled = true;
            _settingsService.SaveAsync();
        }
    }

    #endregion

    #region Library Navigation & Layout

    [RelayCommand]
    public void UpdateLayout(double availableWidth)
    {
        _availableWidth = double.IsFinite(availableWidth)
            ? Math.Max(0, availableWidth)
            : 0;

        Layout = _layoutModel.CalculateLayout(
            _availableWidth,
            Settings.LibraryPlaylistVisible);

        OnPropertyChanged(nameof(ShowAlphabetIndex));
    }

    public void SetSelectedTab(int index)
    {
        Settings.LibrarySelectedTab = index;

        _settingsService.Save();
    }

    [RelayCommand]
    public void SelectAlbum(object? parameter)
    {
        LibraryAlbum? album = parameter switch
        {
            LibraryAlbum value => value,
            LibraryAlbumEntry entry => entry.Album,
            _ => null
        };

        if (album == null)
        {
            return;
        }

        SearchText = album.Title;

        SetSelectedTab(0);
    }

    [RelayCommand]
    public void SelectArtist(object? parameter)
    {
        LibraryArtist? artist = parameter switch
        {
            LibraryArtist value => value,
            LibraryArtistEntry entry => entry.Artist,
            _ => null
        };

        if (artist == null)
        {
            return;
        }

        SearchText = artist.Name;

        SetSelectedTab(0);
    }

    [RelayCommand]
    public void HidePlaylist()
    {
        Settings.LibraryPlaylistVisible = false;

        _settingsService.Save();
    }

    [RelayCommand]
    public void ResetAppearance()
    {
        Settings.ResetLibraryAppearance();

        _settingsService.Save();
    }

    public void UpdateBindings()
    {
        MarkViewsDirty();
        EnsureActiveViewUpToDate();
        SyncVisualState();
    }

    #endregion

    #region Alphabet Navigation & Notification

    [RelayCommand]
    public void ScrollToLetter(string? letter)
    {
        if (string.IsNullOrWhiteSpace(letter))
        {
            return;
        }

        RequestedScrollLetter = letter;

        EnsureViewUpToDate(
            Settings.LibrarySelectedTab);

        RequestedScrollItem =
            FindFirstItemForLetter(
                letter,
                Settings.LibrarySelectedTab);

        if (RequestedScrollItem == null)
        {
            ShowEmptyAlphabetNotification(
                letter,
                Settings.LibrarySelectedTab);
        }
        else
        {
            HideAlphabetNotification();
        }
    }

    public object? FindFirstItemForLetter(
        string letter,
        int tabIndex)
    {
        if (tabIndex == 1)
        {
            foreach (LibraryItemEntry entry
                     in FilteredFlatAlbums)
            {
                if (entry is LibraryGroupHeaderEntry header &&
                    string.Equals(
                        header.Title,
                        letter,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }

                if (entry is LibraryAlbumEntry albumEntry)
                {
                    string title =
                        Settings.LibrarySortProperty == "Artist"
                            ? albumEntry.Album.Artist
                            : albumEntry.Album.Title;

                    if (!string.IsNullOrWhiteSpace(title) &&
                        (letter == "#"
                            ? !char.IsLetter(title[0])
                            : title.StartsWith(
                                letter,
                                StringComparison.OrdinalIgnoreCase)))
                    {
                        return entry;
                    }
                }
            }

            return null;
        }

        if (tabIndex == 2)
        {
            foreach (LibraryItemEntry entry
                     in FilteredFlatArtists)
            {
                if (entry is LibraryGroupHeaderEntry header &&
                    string.Equals(
                        header.Title,
                        letter,
                        StringComparison.OrdinalIgnoreCase))
                {
                    return entry;
                }

                if (entry is LibraryArtistEntry artistEntry)
                {
                    string name =
                        artistEntry.Artist.Name;

                    if (!string.IsNullOrWhiteSpace(name) &&
                        (letter == "#"
                            ? !char.IsLetter(name[0])
                            : name.StartsWith(
                                letter,
                                StringComparison.OrdinalIgnoreCase)))
                    {
                        return entry;
                    }
                }
            }

            return null;
        }

        IEnumerable<object> items =
            TracksView.Cast<object>();

        string sortProperty =
            Settings.LibrarySortProperty;

        foreach (object item in items)
        {
            if (item is not TrackModel track)
            {
                continue;
            }

            string title = sortProperty switch
            {
                "Artist" => track.Artist,
                "Album" => track.Album,
                _ => track.Title
            };

            if (string.IsNullOrWhiteSpace(title))
            {
                continue;
            }

            if (letter == "#"
                    ? !char.IsLetter(title[0])
                    : title.StartsWith(
                        letter,
                        StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }
        }

        return null;
    }

    private void ShowEmptyAlphabetNotification(
        string letter,
        int tabIndex)
    {
        string resourceKey =
            LibraryPageModel.GetEmptyAlphabetMessageKey(
                tabIndex);

        string fallback = tabIndex switch
        {
            1 => "No albums begin with \"{0}\".",
            2 => "No artists begin with \"{0}\".",
            _ => "No songs begin with \"{0}\"."
        };

        string format =
            LocalizationManager.GetString(
                resourceKey,
                fallback);

        AlphabetNotificationMessage =
            string.Format(
                CultureInfo.CurrentCulture,
                format,
                letter);

        IsAlphabetNotificationVisible = true;

        _alphabetNotificationWork?.Dispose();

        _alphabetNotificationWork =
            _uiScheduler.Schedule(
                TimeSpan.FromSeconds(
                    _layoutModel.AlphabetNotificationDurationSeconds),
                HideAlphabetNotification);
    }

    private void HideAlphabetNotification()
    {
        _alphabetNotificationWork?.Dispose();
        _alphabetNotificationWork = null;

        IsAlphabetNotificationVisible = false;
    }

    #endregion

    #region Visual State Synchronization

    public void SyncVisualState()
    {
        IsShuffleEnabled =
            _playbackService.IsShuffleEnabled;

        ShuffleSymbol =
            IsShuffleEnabled
                ? Wpf.Ui.Controls.SymbolRegular.ArrowShuffle24
                : Wpf.Ui.Controls.SymbolRegular.ArrowShuffleOff24;

        SortDirectionSymbol =
            Settings.LibrarySortAscending
                ? Wpf.Ui.Controls.SymbolRegular.ArrowSortUp24
                : Wpf.Ui.Controls.SymbolRegular.ArrowSortDown24;

        CurrentSortLabel =
            GetSortLabel(
                Settings.LibrarySortProperty);
    }

    #endregion

    #region File System & Library Commands

    [RelayCommand]
    public async Task ScanLibraryAsync()
    {
        await _libraryService.ScanLibraryAsync();
    }

    [RelayCommand]
    public void OpenLibraryFolders()
    {
        _navigationService.OpenLibraryManager();
    }

    [RelayCommand]
    public void EditTrack(TrackModel? track)
    {
        if (track != null)
        {
            _navigationService.OpenEditTrack(track);
        }
    }

    [RelayCommand]
    public void OpenTrackLocation(TrackModel? track)
    {
        if (track != null)
        {
            _systemShellService.RevealInFileExplorer(
                track.FilePath);
        }
    }

    [RelayCommand]
    public async Task SafeDeleteTrackAsync(TrackModel? track)
    {
        if (track == null || string.IsNullOrWhiteSpace(track.FilePath))
        {
            return;
        }

        string title = LocalizationManager.GetString("Lib_SafeDelete_Title");
        string format = LocalizationManager.GetString("Lib_SafeDelete_Confirm");
        string trackDisplay = !string.IsNullOrWhiteSpace(track.Title)
            ? track.Title
            : Path.GetFileName(track.FilePath);
        string confirmMessage = string.Format(format, trackDisplay);

        bool confirmed = await _dialogService.ShowConfirmAsync(title, confirmMessage);
        if (!confirmed)
        {
            return;
        }

        try
        {
            if (_playbackService.CurrentTrack?.FilePath == track.FilePath)
            {
                _playbackService.Stop();
                await Task.Delay(50);
            }

            _playbackService.RemoveFromQueue(track);

            bool audioRecycled = _systemShellService.SendToRecycleBin(track.FilePath);
            if (!audioRecycled && File.Exists(track.FilePath))
            {
                string errorFormat = LocalizationManager.GetString("Lib_SafeDelete_Error");
                string errorMsg = string.Format(errorFormat, Path.GetFileName(track.FilePath));
                await _dialogService.ShowErrorAsync(title, errorMsg);
                return;
            }

            string lrcPath = Path.ChangeExtension(track.FilePath, ".lrc");
            if (File.Exists(lrcPath))
            {
                _systemShellService.SendToRecycleBin(lrcPath);
            }

            await _libraryService.RemoveTrackAsync(track);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, "Failed to safely delete track: {FilePath}", track.FilePath);
            await _dialogService.ShowErrorAsync(
                title,
                $"{title}: {ex.Message}");
        }
    }

    #endregion

    #region Playlist File Operations

    [RelayCommand]
    public async Task LoadPlaylistAsync()
    {
        string? filePath =
            _fileDialogService.OpenFile(
                LocalizationManager.GetString(
                    "Playlist_LoadTitle"),
                LocalizationManager.GetString(
                    "Playlist_Filter"));

        if (string.IsNullOrEmpty(filePath))
        {
            return;
        }

        try
        {
            await _playbackService.ImportQueueAsync(
                filePath);
        }
        catch (Exception ex)
        {
            string errorTitle =
                LocalizationManager.GetString(
                    "Playlist_ErrorLoading");

            await _dialogService.ShowErrorAsync(
                errorTitle,
                $"{errorTitle}: {ex.Message}");
        }
    }

    [RelayCommand]
    public async Task SavePlaylistAsync()
    {
        if (_playbackService.CurrentQueue.Count == 0)
        {
            await _dialogService.ShowMessageAsync(
                LocalizationManager.GetString(
                    "Playlist_EmptyTitle"),
                LocalizationManager.GetString(
                    "Playlist_EmptyMessage"));

            return;
        }

        string? filePath =
            _fileDialogService.SaveFile(
                LocalizationManager.GetString(
                    "Playlist_SaveTitle"),
                LocalizationManager.GetString(
                    "Playlist_FilterSave"),
                LocalizationManager.GetString(
                    "Playlist_SaveTitle"));

        if (string.IsNullOrEmpty(filePath))
        {
            return;
        }

        try
        {
            _playbackService.ExportQueue(filePath);
        }
        catch (Exception ex)
        {
            string errorTitle =
                LocalizationManager.GetString(
                    "Playlist_ErrorSaving");

            await _dialogService.ShowErrorAsync(
                errorTitle,
                $"{errorTitle}: {ex.Message}");
        }
    }

    #endregion

    #region Settings & Service Event Handlers

    private void SettingsOnPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName ==
            nameof(UserSettings.LibrarySelectedTab))
        {
            HideAlphabetNotification();
            NormalizeSortForSelectedTab();

            OnPropertyChanged(nameof(CanSortByArtist));
            OnPropertyChanged(nameof(CanSortByAlbum));
            OnPropertyChanged(nameof(CanSortByDuration));
            OnPropertyChanged(nameof(CanSortByPlayCount));
            OnPropertyChanged(nameof(ShowAlphabetIndex));

            UpdateBindings();

            return;
        }

        if (e.PropertyName ==
            nameof(UserSettings.LibrarySortProperty))
        {
            OnPropertyChanged(nameof(IsPlayCountSortActive));
            OnPropertyChanged(nameof(ShowAlphabetIndex));

            return;
        }

        if (e.PropertyName ==
            nameof(UserSettings.LibraryPlaylistVisible))
        {
            UpdateLayout(_availableWidth);

            return;
        }

        if (e.PropertyName ==
            nameof(UserSettings.AppLanguage))
        {
            SyncVisualState();
        }
    }

    private void PlaybackServiceOnPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName ==
            nameof(IPlaybackService.IsShuffleEnabled))
        {
            SyncVisualState();
        }
    }

    private void LibraryServiceOnTrackMetadataUpdated(
        object? sender,
        TrackModel e)
    {
        _uiDispatcher.Invoke(() =>
        {
            e.RefreshSearchIndex();

            MarkViewsDirty();
            RefreshActiveView();
        });
    }

    private void LibraryServiceOnTrackPlayCountUpdated(
        object? sender,
        TrackModel e)
    {
        if (Settings.LibrarySortProperty !=
            "PlayCount")
        {
            return;
        }

        _uiDispatcher.Invoke(() =>
        {
            MarkViewsDirty();
            RefreshActiveView();
        });
    }

    #endregion

    #region View Projection Lifecycle

    private void MarkViewsDirty()
    {
        _tracksViewNeedsRefresh = true;
        _visiblePlaybackSnapshotNeedsRefresh = true;
        _albumsViewNeedsRefresh = true;
        _artistsViewNeedsRefresh = true;
    }

    private void EnsureActiveViewUpToDate()
    {
        EnsureViewUpToDate(
            Settings.LibrarySelectedTab);
    }

    private void RefreshActiveView()
    {
        EnsureViewUpToDate(
            Settings.LibrarySelectedTab);
    }

    private void EnsureViewUpToDate(int tabIndex)
    {
        switch (tabIndex)
        {
            case 1:
                if (_albumsViewNeedsRefresh)
                {
                    RebuildFlatAlbums();
                    _albumsViewNeedsRefresh = false;
                }

                break;

            case 2:
                if (_artistsViewNeedsRefresh)
                {
                    RebuildFlatArtists();
                    _artistsViewNeedsRefresh = false;
                }

                break;

            default:
                if (_tracksViewNeedsRefresh)
                {
                    ApplyTrackViewState();
                    _tracksViewNeedsRefresh = false;
                }

                if (_visiblePlaybackSnapshotNeedsRefresh)
                {
                    RebuildVisiblePlaybackSnapshot();
                }

                break;
        }
    }

    #endregion

    #region Track View Projection

    private void ApplyTrackViewState()
    {
        ApplyViewState(
            TracksView,
            BuildTrackSortDescriptions(
                Settings.LibrarySortProperty,
                Settings.LibrarySortAscending),
            GetTrackGroupProperty());
    }

    private string? GetTrackGroupProperty()
    {
        return Settings.LibrarySortProperty is
            "Title" or
            "Artist" or
            "Album"
                ? Settings.LibrarySortProperty
                : null;
    }

    internal static IReadOnlyList<SortDescription>
        BuildTrackSortDescriptions(
            string primaryProperty,
            bool primaryAscending)
    {
        var sortDescriptions =
            new List<SortDescription>
            {
                new(
                    primaryProperty,
                    primaryAscending
                        ? ListSortDirection.Ascending
                        : ListSortDirection.Descending)
            };

        if (primaryProperty is
            "Artist" or
            "Album" or
            "Duration" or
            "PlayCount")
        {
            sortDescriptions.Add(
                new SortDescription(
                    nameof(TrackModel.Title),
                    ListSortDirection.Ascending));
        }

        return sortDescriptions;
    }

    #endregion

    #region Album View Projection

    private void RebuildFlatAlbums()
    {
        var current =
            new CancellationTokenSource();

        CancellationTokenSource? previous =
            Interlocked.Exchange(
                ref _albumsCts,
                current);

        previous?.Cancel();
        previous?.Dispose();

        LibraryAlbumProjectionSnapshot[] sourceAlbums =
            _libraryService.Albums
                .Select(
                    album =>
                        new LibraryAlbumProjectionSnapshot(
                            album,
                            album.Title,
                            album.Artist,
                            album.SearchIndex,
                            album.Duration,
                            album.PlayCount,
                            album.HasLyrics))
                .ToArray();

        string sortProperty =
            GetSortPropertyForAlbums();

        bool ascending =
            Settings.LibrarySortAscending;

        string? groupProperty =
            GetGroupPropertyForAlbumOrArtist(
                sortProperty);

        bool lyricsFilter =
            Settings.LibraryLyricsFilterEnabled;

        string searchText =
            _normalizedSearchText;

        _ = RebuildFlatAlbumsAsync(
            sourceAlbums,
            sortProperty,
            ascending,
            groupProperty,
            lyricsFilter,
            searchText,
            current);
    }

    private async Task RebuildFlatAlbumsAsync(
        IReadOnlyList<LibraryAlbumProjectionSnapshot> sourceAlbums,
        string sortProperty,
        bool ascending,
        string? groupProperty,
        bool lyricsFilter,
        string searchText,
        CancellationTokenSource cancellation)
    {
        CancellationToken token =
            cancellation.Token;

        try
        {
            List<LibraryItemEntry> flat =
                await Task.Run(
                    () => BuildFlatAlbumEntries(
                        sourceAlbums,
                        sortProperty,
                        ascending,
                        groupProperty,
                        lyricsFilter,
                        searchText,
                        token),
                    token)
                .ConfigureAwait(false);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (!token.IsCancellationRequested &&
                    ReferenceEquals(
                        _albumsCts,
                        cancellation))
                {
                    FilteredFlatAlbums.ReplaceAll(flat);
                }
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
            when (token.IsCancellationRequested)
        {
            // A newer filter/sort projection superseded this result.
        }
        finally
        {
            if (ReferenceEquals(
                    Interlocked.CompareExchange(
                        ref _albumsCts,
                        null,
                        cancellation),
                    cancellation))
            {
                cancellation.Dispose();
            }
        }
    }

    internal static List<LibraryItemEntry>
        BuildFlatAlbumEntries(
            IReadOnlyList<LibraryAlbumProjectionSnapshot> source,
            string sortProperty,
            bool ascending,
            string? groupProperty,
            bool lyricsFilter,
            string normalizedSearchText,
            CancellationToken cancellationToken)
    {
        IEnumerable<LibraryAlbumProjectionSnapshot> filtered =
            source;

        if (lyricsFilter)
        {
            filtered = filtered.Where(
                item => item.HasLyrics);
        }

        if (!string.IsNullOrWhiteSpace(
                normalizedSearchText))
        {
            filtered = filtered.Where(
                item =>
                    item.SearchIndex.Contains(
                        normalizedSearchText,
                        StringComparison.Ordinal));
        }

        IEnumerable<LibraryAlbumProjectionSnapshot> sorted =
            sortProperty switch
            {
                "Artist" => ascending
                    ? filtered
                        .OrderBy(item => item.Artist)
                        .ThenBy(item => item.Title)
                    : filtered
                        .OrderByDescending(item => item.Artist)
                        .ThenBy(item => item.Title),

                "Duration" => ascending
                    ? filtered
                        .OrderBy(item => item.Duration)
                        .ThenBy(item => item.Title)
                    : filtered
                        .OrderByDescending(item => item.Duration)
                        .ThenBy(item => item.Title),

                "PlayCount" => ascending
                    ? filtered
                        .OrderBy(item => item.PlayCount)
                        .ThenBy(item => item.Title)
                    : filtered
                        .OrderByDescending(item => item.PlayCount)
                        .ThenBy(item => item.Title),

                _ => ascending
                    ? filtered.OrderBy(item => item.Title)
                    : filtered.OrderByDescending(item => item.Title)
            };

        var result =
            new List<LibraryItemEntry>(
                source.Count + 27);

        if (groupProperty is not null)
        {
            IEnumerable<IGrouping<string, LibraryAlbumProjectionSnapshot>>
                groups =
                    sorted.GroupBy(
                        item =>
                            LibraryPageModel.GetAlphabetGroupName(
                                groupProperty == "Artist"
                                    ? item.Artist
                                    : item.Title));

            foreach (IGrouping<string, LibraryAlbumProjectionSnapshot>
                     group in groups)
            {
                cancellationToken.ThrowIfCancellationRequested();

                result.Add(
                    new LibraryGroupHeaderEntry(
                        group.Key));

                foreach (LibraryAlbumProjectionSnapshot item
                         in group)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    result.Add(
                        new LibraryAlbumEntry(
                            item.Album));
                }
            }
        }
        else
        {
            foreach (LibraryAlbumProjectionSnapshot item
                     in sorted)
            {
                cancellationToken.ThrowIfCancellationRequested();

                result.Add(
                    new LibraryAlbumEntry(
                        item.Album));
            }
        }

        return result;
    }

    private string GetSortPropertyForAlbums()
    {
        return Settings.LibrarySortProperty is
            "Title" or
            "Artist" or
            "Duration" or
            "PlayCount"
                ? Settings.LibrarySortProperty
                : "Title";
    }

    #endregion

    #region Artist View Projection

    private void RebuildFlatArtists()
    {
        var current =
            new CancellationTokenSource();

        CancellationTokenSource? previous =
            Interlocked.Exchange(
                ref _artistsCts,
                current);

        previous?.Cancel();
        previous?.Dispose();

        LibraryArtistProjectionSnapshot[] sourceArtists =
            _libraryService.Artists
                .Select(
                    artist =>
                        new LibraryArtistProjectionSnapshot(
                            artist,
                            artist.Name,
                            artist.SearchIndex,
                            artist.Duration,
                            artist.PlayCount,
                            artist.HasLyrics))
                .ToArray();

        string sortProperty =
            GetSortPropertyForArtists();

        bool ascending =
            Settings.LibrarySortAscending;

        string? groupProperty =
            GetGroupPropertyForAlbumOrArtist(
                sortProperty);

        bool lyricsFilter =
            Settings.LibraryLyricsFilterEnabled;

        string searchText =
            _normalizedSearchText;

        _ = RebuildFlatArtistsAsync(
            sourceArtists,
            sortProperty,
            ascending,
            groupProperty,
            lyricsFilter,
            searchText,
            current);
    }

    private async Task RebuildFlatArtistsAsync(
        IReadOnlyList<LibraryArtistProjectionSnapshot> sourceArtists,
        string sortProperty,
        bool ascending,
        string? groupProperty,
        bool lyricsFilter,
        string searchText,
        CancellationTokenSource cancellation)
    {
        CancellationToken token =
            cancellation.Token;

        try
        {
            List<LibraryItemEntry> flat =
                await Task.Run(
                    () => BuildFlatArtistEntries(
                        sourceArtists,
                        sortProperty,
                        ascending,
                        groupProperty,
                        lyricsFilter,
                        searchText,
                        token),
                    token)
                .ConfigureAwait(false);

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (!token.IsCancellationRequested &&
                    ReferenceEquals(
                        _artistsCts,
                        cancellation))
                {
                    FilteredFlatArtists.ReplaceAll(flat);
                }
            }).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
            when (token.IsCancellationRequested)
        {
            // A newer filter/sort projection superseded this result.
        }
        finally
        {
            if (ReferenceEquals(
                    Interlocked.CompareExchange(
                        ref _artistsCts,
                        null,
                        cancellation),
                    cancellation))
            {
                cancellation.Dispose();
            }
        }
    }

    internal static List<LibraryItemEntry>
        BuildFlatArtistEntries(
            IReadOnlyList<LibraryArtistProjectionSnapshot> source,
            string sortProperty,
            bool ascending,
            string? groupProperty,
            bool lyricsFilter,
            string normalizedSearchText,
            CancellationToken cancellationToken)
    {
        IEnumerable<LibraryArtistProjectionSnapshot> filtered =
            source;

        if (lyricsFilter)
        {
            filtered = filtered.Where(
                item => item.HasLyrics);
        }

        if (!string.IsNullOrWhiteSpace(
                normalizedSearchText))
        {
            filtered = filtered.Where(
                item =>
                    item.SearchIndex.Contains(
                        normalizedSearchText,
                        StringComparison.Ordinal));
        }

        IEnumerable<LibraryArtistProjectionSnapshot> sorted =
            sortProperty switch
            {
                "Duration" => ascending
                    ? filtered
                        .OrderBy(item => item.Duration)
                        .ThenBy(item => item.Name)
                    : filtered
                        .OrderByDescending(item => item.Duration)
                        .ThenBy(item => item.Name),

                "PlayCount" => ascending
                    ? filtered
                        .OrderBy(item => item.PlayCount)
                        .ThenBy(item => item.Name)
                    : filtered
                        .OrderByDescending(item => item.PlayCount)
                        .ThenBy(item => item.Name),

                _ => ascending
                    ? filtered.OrderBy(item => item.Name)
                    : filtered.OrderByDescending(item => item.Name)
            };

        var result =
            new List<LibraryItemEntry>(
                source.Count + 27);

        if (groupProperty is not null)
        {
            foreach (
                IGrouping<string, LibraryArtistProjectionSnapshot> group
                in sorted.GroupBy(
                    item =>
                        LibraryPageModel.GetAlphabetGroupName(
                            item.Name)))
            {
                cancellationToken.ThrowIfCancellationRequested();

                result.Add(
                    new LibraryGroupHeaderEntry(
                        group.Key));

                foreach (LibraryArtistProjectionSnapshot item
                         in group)
                {
                    cancellationToken.ThrowIfCancellationRequested();

                    result.Add(
                        new LibraryArtistEntry(
                            item.Artist));
                }
            }
        }
        else
        {
            foreach (LibraryArtistProjectionSnapshot item
                     in sorted)
            {
                cancellationToken.ThrowIfCancellationRequested();

                result.Add(
                    new LibraryArtistEntry(
                        item.Artist));
            }
        }

        return result;
    }

    private string GetSortPropertyForArtists()
    {
        return Settings.LibrarySortProperty switch
        {
            "Duration" or
            "PlayCount"
                => Settings.LibrarySortProperty,

            _ => "Name"
        };
    }

    #endregion

    #region CollectionView Configuration

    private static string? GetGroupPropertyForAlbumOrArtist(
        string sortProperty)
    {
        return sortProperty is
            "Title" or
            "Artist" or
            "Name"
                ? sortProperty
                : null;
    }

    private static void ApplyViewState(
        ICollectionView view,
        IReadOnlyList<SortDescription> sortDescriptions,
        string? groupPropertyName = null)
    {
        bool needsSort =
            view.SortDescriptions.Count !=
            sortDescriptions.Count;

        if (!needsSort)
        {
            for (int index = 0;
                 index < sortDescriptions.Count;
                 index++)
            {
                SortDescription current =
                    view.SortDescriptions[index];

                SortDescription expected =
                    sortDescriptions[index];

                if (current.PropertyName !=
                        expected.PropertyName ||
                    current.Direction !=
                        expected.Direction)
                {
                    needsSort = true;
                    break;
                }
            }
        }

        bool needsGrouping =
            view.GroupDescriptions.Count !=
            (groupPropertyName == null ? 0 : 1);

        if (!needsGrouping &&
            groupPropertyName != null)
        {
            needsGrouping =
                view.GroupDescriptions[0]
                    is not PropertyGroupDescription currentGroup ||
                currentGroup.PropertyName !=
                    groupPropertyName ||
                !ReferenceEquals(
                    currentGroup.Converter,
                    AlphabetGroupConverter);
        }

        if (needsSort || needsGrouping)
        {
            using (view.DeferRefresh())
            {
                if (needsSort)
                {
                    view.SortDescriptions.Clear();

                    foreach (
                        SortDescription sortDescription
                        in sortDescriptions)
                    {
                        view.SortDescriptions.Add(
                            sortDescription);
                    }
                }

                if (needsGrouping)
                {
                    view.GroupDescriptions.Clear();

                    if (groupPropertyName != null)
                    {
                        view.GroupDescriptions.Add(
                            new PropertyGroupDescription(
                                groupPropertyName,
                                AlphabetGroupConverter));
                    }
                }
            }
        }
        else
        {
            view.Refresh();
        }
    }

    #endregion

    #region Settings Helpers

    private static string NormalizeSearchText(
        string? value)
    {
        return value?.Trim().ToLowerInvariant()
            ?? string.Empty;
    }

    #endregion

    #region Disposal

    public void Dispose()
    {
        CancellationTokenSource? albumsCts =
            Interlocked.Exchange(
                ref _albumsCts,
                null);

        albumsCts?.Cancel();
        albumsCts?.Dispose();

        CancellationTokenSource? artistsCts =
            Interlocked.Exchange(
                ref _artistsCts,
                null);

        artistsCts?.Cancel();
        artistsCts?.Dispose();

        _searchDebounceWork?.Dispose();
        _searchDebounceWork = null;

        _alphabetNotificationWork?.Dispose();
        _alphabetNotificationWork = null;

        Settings.PropertyChanged -=
            SettingsOnPropertyChanged;

        TracksView.CollectionChanged -=
            TracksViewOnCollectionChanged;

        _playbackService.PropertyChanged -=
            PlaybackServiceOnPropertyChanged;

        _libraryService.TrackMetadataUpdated -=
            LibraryServiceOnTrackMetadataUpdated;

        _libraryService.TrackPlayCountUpdated -=
            LibraryServiceOnTrackPlayCountUpdated;

        GC.SuppressFinalize(this);
    }

    #endregion

    #region Nested Support Types

    private sealed class AlphabetGroupNameConverter
        : IValueConverter
    {
        public object Convert(
            object? value,
            Type targetType,
            object? parameter,
            CultureInfo culture)
        {
            return LibraryPageModel.GetAlphabetGroupName(
                value?.ToString());
        }

        public object ConvertBack(
            object? value,
            Type targetType,
            object? parameter,
            CultureInfo culture)
        {
            return Binding.DoNothing;
        }
    }

    #endregion
}

internal sealed class LibraryPlaybackSnapshot
{
    #region State

    public static LibraryPlaybackSnapshot Empty { get; } =
        new([]);

    private readonly Dictionary<TrackModel, int> _indices;

    public IReadOnlyList<TrackModel> Tracks { get; }

    #endregion

    #region Construction

    private LibraryPlaybackSnapshot(
        TrackModel[] tracks)
    {
        Tracks = tracks;

        _indices =
            new Dictionary<TrackModel, int>(
                tracks.Length,
                ReferenceEqualityComparer.Instance);

        for (int index = 0;
             index < tracks.Length;
             index++)
        {
            _indices.TryAdd(
                tracks[index],
                index);
        }
    }

    public static LibraryPlaybackSnapshot Create(
        IEnumerable<TrackModel> tracks)
    {
        ArgumentNullException.ThrowIfNull(tracks);

        return new LibraryPlaybackSnapshot(
            tracks.ToArray());
    }

    #endregion

    #region Lookup

    public bool TryGetIndex(
        TrackModel track,
        out int index)
    {
        ArgumentNullException.ThrowIfNull(track);

        if (_indices.TryGetValue(
                track,
                out index))
        {
            return true;
        }

        for (int candidateIndex = 0;
             candidateIndex < Tracks.Count;
             candidateIndex++)
        {
            if (string.Equals(
                    Tracks[candidateIndex].FilePath,
                    track.FilePath,
                    StringComparison.OrdinalIgnoreCase))
            {
                index = candidateIndex;
                return true;
            }
        }

        index = -1;
        return false;
    }

    #endregion
}
