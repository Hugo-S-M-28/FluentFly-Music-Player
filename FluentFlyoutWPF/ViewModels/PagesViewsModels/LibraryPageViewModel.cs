using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyout.Classes;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Data;
using System.Windows.Threading;

namespace FluentFlyoutWPF.ViewModels.PagesViewsModels;

public partial class LibraryPageViewModel : ObservableObject, IDisposable
{
    private static readonly IValueConverter AlphabetGroupConverter =
        new AlphabetGroupNameConverter();
    private readonly DispatcherTimer _searchDebounceTimer;
    private readonly DispatcherTimer _alphabetNotificationTimer;
    private readonly ILibraryService _libraryService;
    private readonly IPlaybackService _playbackService;
    private readonly IWindowService _windowService;
    private readonly ISystemShellService _systemShellService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IDialogService _dialogService;
    private readonly ISettingsService _settingsService;
    private bool _isInitialized;
    private bool _tracksViewNeedsRefresh = true;
    private bool _albumsViewNeedsRefresh = true;
    private bool _artistsViewNeedsRefresh = true;
    private string _normalizedSearchText = string.Empty;
    private readonly LibraryPageModel _layoutModel;
    private double _availableWidth = 1200;

    public PlaylistControlViewModel Playlist { get; }

    public UserSettings Settings => _settingsService.Current;
    public ICollectionView TracksView { get; }
    public ICollectionView AlbumsView { get; }
    public ICollectionView ArtistsView { get; }
    public bool CanSortByArtist => IsSortPropertyAvailable("Artist", Settings.LibrarySelectedTab);
    public bool CanSortByAlbum => IsSortPropertyAvailable("Album", Settings.LibrarySelectedTab);
    public bool CanSortByDuration => IsSortPropertyAvailable("Duration", Settings.LibrarySelectedTab);
    public bool CanSortByPlayCount => IsSortPropertyAvailable("PlayCount", Settings.LibrarySelectedTab);
    public bool ShowAlphabetIndex => Layout.ShowAlphabetIndex && UsesAlphabeticalGrouping(Settings.LibrarySortProperty);
    public IReadOnlyList<string> AlphabetIndex { get; } =
    [
        "#", "A", "B", "C", "D", "E", "F", "G", "H", "I", "J", "K", "L",
        "M", "N", "O", "P", "Q", "R", "S", "T", "U", "V", "W", "X", "Y", "Z"
    ];

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string currentSortLabel = string.Empty;

    [ObservableProperty]
    private Wpf.Ui.Controls.SymbolRegular sortDirectionSymbol = Wpf.Ui.Controls.SymbolRegular.ArrowSortUp24;

    [ObservableProperty]
    private bool isShuffleEnabled;

    [ObservableProperty]
    private Wpf.Ui.Controls.SymbolRegular shuffleSymbol = Wpf.Ui.Controls.SymbolRegular.ArrowShuffleOff24;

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

    public LibraryPageViewModel(
        LibraryPageModel layoutModel,
        ILibraryService libraryService,
        IPlaybackService playbackService,
        IWindowService windowService,
        ISystemShellService systemShellService,
        IFileDialogService fileDialogService,
        IDialogService dialogService,
        PlaylistControlViewModel playlist,
        ISettingsService settingsService)
    {
        _layoutModel = layoutModel;
        _libraryService = libraryService;
        _playbackService = playbackService;
        _windowService = windowService;
        _systemShellService = systemShellService;
        _fileDialogService = fileDialogService;
        _dialogService = dialogService;
        _settingsService = settingsService;
        Playlist = playlist;
        Layout = _layoutModel.CalculateLayout(_availableWidth, Settings.LibraryPlaylistVisible);

        TracksView = CollectionViewSource.GetDefaultView(_libraryService.Tracks);
        AlbumsView = CollectionViewSource.GetDefaultView(_libraryService.Albums);
        ArtistsView = CollectionViewSource.GetDefaultView(_libraryService.Artists);

        TracksView.Filter = TrackFilter;
        AlbumsView.Filter = AlbumFilter;
        ArtistsView.Filter = ArtistFilter;

        _searchDebounceTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(300)
        };
        _searchDebounceTimer.Tick += SearchDebounceTimerOnTick;
        _alphabetNotificationTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromSeconds(_layoutModel.AlphabetNotificationDurationSeconds)
        };
        _alphabetNotificationTimer.Tick += AlphabetNotificationTimerOnTick;

        SearchText = Settings.LibrarySearchText;
        _normalizedSearchText = NormalizeSearchText(SearchText);

        Settings.PropertyChanged += SettingsOnPropertyChanged;

        _playbackService.PropertyChanged += PlaybackServiceOnPropertyChanged;
        _libraryService.TrackMetadataUpdated += LibraryServiceOnTrackMetadataUpdated;

        UpdateBindings();
        SyncVisualState();
    }

    private void SearchDebounceTimerOnTick(object? sender, EventArgs e)
    {
        _searchDebounceTimer.Stop();
        Settings.LibrarySearchText = SearchText;
        _normalizedSearchText = NormalizeSearchText(SearchText);
        MarkViewsDirty();
        RefreshActiveView();
    }

    private void SettingsOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(UserSettings.LibrarySelectedTab))
        {
            HideAlphabetNotification();
            NormalizeSortForSelectedTab();
            OnPropertyChanged(nameof(CanSortByArtist));
            OnPropertyChanged(nameof(CanSortByAlbum));
            OnPropertyChanged(nameof(CanSortByDuration));
            OnPropertyChanged(nameof(CanSortByPlayCount));
            OnPropertyChanged(nameof(ShowAlphabetIndex));
            UpdateBindings();
        }
        else if (e.PropertyName == nameof(UserSettings.LibrarySortProperty))
        {
            OnPropertyChanged(nameof(ShowAlphabetIndex));
        }
        else if (e.PropertyName == nameof(UserSettings.LibraryPlaylistVisible))
        {
            UpdateLayout(_availableWidth);
        }
        else if (e.PropertyName == nameof(UserSettings.AppLanguage))
        {
            SyncVisualState();
        }
    }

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

    public async Task InitializeAsync()
    {
        if (_isInitialized)
        {
            return;
        }

        if (_libraryService.Tracks.Count == 0 && !_libraryService.Tracks.Any())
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

    partial void OnSearchTextChanged(string value)
    {
        _normalizedSearchText = NormalizeSearchText(value);
        _searchDebounceTimer.Stop();
        _searchDebounceTimer.Start();
    }

    public void UpdateBindings()
    {
        MarkViewsDirty();
        EnsureActiveViewUpToDate();
        SyncVisualState();
    }

    public void RefreshFilters()
    {
        MarkViewsDirty();
        RefreshActiveView();
    }

    public IReadOnlyList<TrackModel> GetVisibleTracks()
    {
        EnsureViewUpToDate(0);
        return TracksView.Cast<TrackModel>().ToList();
    }

    public void ApplySortProperty(string propertyName)
    {
        if (!IsSortPropertyAvailable(propertyName, Settings.LibrarySelectedTab))
        {
            propertyName = "Title";
        }

        Settings.LibrarySortProperty = propertyName;
        Settings.LibrarySortAscending = propertyName is "PlayCount" or "Duration" ? false : true;
        _settingsService.Save();
        CurrentSortLabel = GetSortLabel(propertyName);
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
        Settings.LibrarySortAscending = !Settings.LibrarySortAscending;
        _settingsService.Save();
        UpdateBindings();
    }

    [RelayCommand]
    public void ToggleLyricsFilter()
    {
        _settingsService.Save();
        RefreshFilters();
    }

    [RelayCommand]
    public void ResetAppearance()
    {
        Settings.LibraryGridItemSize = 160.0;
        Settings.LibraryTrackIconSize = 40.0;
        _settingsService.Save();
    }

    [RelayCommand]
    public void PlayVisibleTracks()
    {
        var tracks = GetVisibleTracks().ToList();
        if (tracks.Count == 0)
        {
            return;
        }

        Settings.InternalPlayerEnabled = true;
        _settingsService.Save();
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

        Settings.InternalPlayerEnabled = true;
        _settingsService.Save();
        _playbackService.PlaySingle(track, GetVisibleTracks().ToList());
    }

    [RelayCommand]
    public void AddToQueue(TrackModel? track)
    {
        if (track == null)
        {
            return;
        }

        Settings.InternalPlayerEnabled = true;
        _settingsService.Save();
        _playbackService.AddToQueue(track);
    }

    [RelayCommand]
    public void PlayShuffled()
    {
        // A shuffle request always creates a fresh Fisher-Yates order.  Turning
        // the active mode off first makes the service rebuild _shuffledQueue
        // from _originalQueue even when shuffle was already enabled.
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

    private void SetShuffleEnabled(bool enabled)
    {
        _playbackService.IsShuffleEnabled = enabled;
        SyncVisualState();
    }

    public void SetSelectedTab(int index)
    {
        Settings.LibrarySelectedTab = index;
        _settingsService.Save();
    }

    private void NormalizeSortForSelectedTab()
    {
        if (IsSortPropertyAvailable(Settings.LibrarySortProperty, Settings.LibrarySelectedTab))
        {
            return;
        }

        Settings.LibrarySortProperty = "Title";
        Settings.LibrarySortAscending = true;
        _settingsService.Save();
    }

    [RelayCommand]
    public void SelectAlbum(LibraryAlbum? album)
    {
        if (album == null)
        {
            return;
        }

        SearchText = album.Title;
        SetSelectedTab(0);
    }

    [RelayCommand]
    public void SelectArtist(LibraryArtist? artist)
    {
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
    public void SelectTab(object? parameter)
    {
        int index = parameter switch
        {
            int value => value,
            string text when int.TryParse(text, out int parsed) => parsed,
            _ => Settings.LibrarySelectedTab
        };

        SetSelectedTab(index);
        EnsureActiveViewUpToDate();
    }

    [RelayCommand]
    public void ScrollToLetter(string? letter)
    {
        if (string.IsNullOrWhiteSpace(letter))
        {
            return;
        }

        RequestedScrollLetter = letter;
        EnsureViewUpToDate(Settings.LibrarySelectedTab);
        RequestedScrollItem = FindFirstItemForLetter(letter, Settings.LibrarySelectedTab);

        if (RequestedScrollItem == null)
        {
            ShowEmptyAlphabetNotification(letter, Settings.LibrarySelectedTab);
        }
        else
        {
            HideAlphabetNotification();
        }
    }

    private void ShowEmptyAlphabetNotification(string letter, int tabIndex)
    {
        string resourceKey = LibraryPageModel.GetEmptyAlphabetMessageKey(tabIndex);
        string fallback = tabIndex switch
        {
            1 => "No albums begin with “{0}”.",
            2 => "No artists begin with “{0}”.",
            _ => "No songs begin with “{0}”."
        };
        string format = LocalizationManager.GetString(resourceKey, fallback);

        AlphabetNotificationMessage = string.Format(
            CultureInfo.CurrentCulture,
            format,
            letter);
        IsAlphabetNotificationVisible = true;
        _alphabetNotificationTimer.Stop();
        _alphabetNotificationTimer.Start();
    }

    private void HideAlphabetNotification()
    {
        _alphabetNotificationTimer.Stop();
        IsAlphabetNotificationVisible = false;
    }

    private void AlphabetNotificationTimerOnTick(object? sender, EventArgs e)
    {
        HideAlphabetNotification();
    }

    public object? FindFirstItemForLetter(string letter, int tabIndex)
    {
        var items = tabIndex switch
        {
            1 => AlbumsView.Cast<object>(),
            2 => ArtistsView.Cast<object>(),
            _ => TracksView.Cast<object>()
        };

        string sortProperty = Settings.LibrarySortProperty;

        foreach (var item in items)
        {
            string title = item switch
            {
                TrackModel track when sortProperty == "Artist" => track.Artist,
                TrackModel track when sortProperty == "Album" => track.Album,
                TrackModel track => track.Title,
                LibraryAlbum album when sortProperty == "Artist" => album.Artist,
                LibraryAlbum album => album.Title,
                LibraryArtist artist => artist.Name,
                _ => string.Empty
            };

            if (string.IsNullOrWhiteSpace(title))
            {
                continue;
            }

            if (letter == "#" ? !char.IsLetter(title[0]) : title.StartsWith(letter, StringComparison.OrdinalIgnoreCase))
            {
                return item;
            }
        }

        return null;
    }

    public void SyncVisualState()
    {
        IsShuffleEnabled = _playbackService.IsShuffleEnabled;
        ShuffleSymbol = IsShuffleEnabled
            ? Wpf.Ui.Controls.SymbolRegular.ArrowShuffle24
            : Wpf.Ui.Controls.SymbolRegular.ArrowShuffleOff24;
        SortDirectionSymbol = Settings.LibrarySortAscending
            ? Wpf.Ui.Controls.SymbolRegular.ArrowSortUp24
            : Wpf.Ui.Controls.SymbolRegular.ArrowSortDown24;
        CurrentSortLabel = GetSortLabel(Settings.LibrarySortProperty);
    }

    [RelayCommand]
    public async Task ScanLibraryAsync()
    {
        await _libraryService.ScanLibraryAsync();
    }

    [RelayCommand]
    public void OpenLibraryFolders()
    {
        _windowService.ShowManageLibrary();
    }

    [RelayCommand]
    public void EditTrack(TrackModel? track)
    {
        if (track != null)
        {
            _windowService.ShowEditTrack(track);
        }
    }

    [RelayCommand]
    public void OpenTrackLocation(TrackModel? track)
    {
        if (track != null)
        {
            _systemShellService.RevealInFileExplorer(track.FilePath);
        }
    }

    private bool TrackFilter(object item)
    {
        if (item is not TrackModel track)
        {
            return false;
        }

        if (Settings.LibraryLyricsFilterEnabled && !track.HasLyrics)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(_normalizedSearchText))
        {
            return true;
        }

        return track.SearchIndex.Contains(_normalizedSearchText, StringComparison.Ordinal);
    }

    private bool AlbumFilter(object item)
    {
        if (item is not LibraryAlbum album)
        {
            return false;
        }

        if (Settings.LibraryLyricsFilterEnabled && !album.HasLyrics)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(_normalizedSearchText))
        {
            return true;
        }

        return album.SearchIndex.Contains(_normalizedSearchText, StringComparison.Ordinal);
    }

    private bool ArtistFilter(object item)
    {
        if (item is not LibraryArtist artist)
        {
            return false;
        }

        if (Settings.LibraryLyricsFilterEnabled && !artist.HasLyrics)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(_normalizedSearchText))
        {
            return true;
        }

        return artist.SearchIndex.Contains(_normalizedSearchText, StringComparison.Ordinal);
    }

    private static string GetSortLabel(string sortProperty)
    {
        string resourceKey = sortProperty switch
        {
            "Artist" => "Lib_Sort_Artist",
            "Album" => "Lib_Sort_Album",
            "Duration" => "Lib_Sort_Duration",
            "PlayCount" => "Lib_Sort_PlayCount",
            _ => "Lib_Sort_Title"
        };

        if (System.Windows.Application.Current?.TryFindResource(resourceKey) is string localized)
        {
            return localized;
        }

        return sortProperty;
    }

    [RelayCommand]
    public async Task LoadPlaylistAsync()
    {
        var filePath = _fileDialogService.OpenFile(
            LocalizationManager.GetString("Playlist_LoadTitle"),
            LocalizationManager.GetString("Playlist_Filter"));

        if (!string.IsNullOrEmpty(filePath))
        {
            try
            {
                await _playbackService.ImportQueueAsync(filePath);
            }
            catch (Exception ex)
            {
                var errorTitle = LocalizationManager.GetString("Playlist_ErrorLoading");
                await _dialogService.ShowErrorAsync(errorTitle, $"{errorTitle}: {ex.Message}");
            }
        }
    }

    [RelayCommand]
    public async Task SavePlaylistAsync()
    {
        if (_playbackService.CurrentQueue.Count == 0)
        {
            await _dialogService.ShowMessageAsync(
                LocalizationManager.GetString("Playlist_EmptyTitle"),
                LocalizationManager.GetString("Playlist_EmptyMessage"));
            return;
        }

        var filePath = _fileDialogService.SaveFile(
            LocalizationManager.GetString("Playlist_SaveTitle"),
            LocalizationManager.GetString("Playlist_FilterSave"),
            LocalizationManager.GetString("Playlist_SaveTitle"));

        if (!string.IsNullOrEmpty(filePath))
        {
            try
            {
                _playbackService.ExportQueue(filePath);
            }
            catch (Exception ex)
            {
                var errorTitle = LocalizationManager.GetString("Playlist_ErrorSaving");
                await _dialogService.ShowErrorAsync(errorTitle, $"{errorTitle}: {ex.Message}");
            }
        }
    }

    private void PlaybackServiceOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IPlaybackService.IsShuffleEnabled))
        {
            SyncVisualState();
        }
    }

    private void LibraryServiceOnTrackMetadataUpdated(object? sender, TrackModel e)
    {
        e.RefreshSearchIndex();
        MarkViewsDirty();
        RefreshActiveView();
    }

    private void MarkViewsDirty()
    {
        _tracksViewNeedsRefresh = true;
        _albumsViewNeedsRefresh = true;
        _artistsViewNeedsRefresh = true;
    }

    private void EnsureActiveViewUpToDate()
    {
        EnsureViewUpToDate(Settings.LibrarySelectedTab);
    }

    private void RefreshActiveView()
    {
        EnsureViewUpToDate(Settings.LibrarySelectedTab);
    }

    private void EnsureViewUpToDate(int tabIndex)
    {
        switch (tabIndex)
        {
            case 1:
                if (_albumsViewNeedsRefresh)
                {
                    string albumProperty = GetSortPropertyForAlbums();
                    ApplyViewState(
                        AlbumsView,
                        [new SortDescription(albumProperty, GetSortDirection())],
                        GetGroupPropertyForAlbumOrArtist(albumProperty));
                    _albumsViewNeedsRefresh = false;
                }
                break;
            case 2:
                if (_artistsViewNeedsRefresh)
                {
                    string artistProperty = GetSortPropertyForArtists();
                    ApplyViewState(
                        ArtistsView,
                        [new SortDescription(artistProperty, GetSortDirection())],
                        GetGroupPropertyForAlbumOrArtist(artistProperty));
                    _artistsViewNeedsRefresh = false;
                }
                break;
            default:
                if (_tracksViewNeedsRefresh)
                {
                    ApplyTrackViewState();
                    _tracksViewNeedsRefresh = false;
                }
                break;
        }
    }

    private ListSortDirection GetSortDirection()
        => Settings.LibrarySortAscending ? ListSortDirection.Ascending : ListSortDirection.Descending;

    private string GetSortPropertyForAlbums()
    {
        return Settings.LibrarySortProperty is "Title" or "Artist" or "Duration" or "PlayCount"
            ? Settings.LibrarySortProperty
            : "Title";
    }

    private string GetSortPropertyForArtists()
    {
        return Settings.LibrarySortProperty switch
        {
            "Duration" or "PlayCount" => Settings.LibrarySortProperty,
            _ => "Name"
        };
    }

    private static string? GetGroupPropertyForAlbumOrArtist(string sortProperty)
        => sortProperty is "Title" or "Artist" or "Name" ? sortProperty : null;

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
        return Settings.LibrarySortProperty is "Title" or "Artist" or "Album"
            ? Settings.LibrarySortProperty
            : null;
    }

    internal static bool IsSortPropertyAvailable(string propertyName, int tabIndex)
    {
        return tabIndex switch
        {
            1 => propertyName is "Title" or "Artist" or "Duration" or "PlayCount",
            2 => propertyName is "Title" or "Duration" or "PlayCount",
            _ => propertyName is "Title" or "Artist" or "Album" or "Duration" or "PlayCount"
        };
    }

    internal static bool UsesAlphabeticalGrouping(string propertyName)
        => propertyName is "Title" or "Artist" or "Album";

    internal static IReadOnlyList<SortDescription> BuildTrackSortDescriptions(
        string primaryProperty,
        bool primaryAscending)
    {
        var sortDescriptions = new List<SortDescription>
        {
            new(
                primaryProperty,
                primaryAscending
                    ? ListSortDirection.Ascending
                    : ListSortDirection.Descending)
        };

        if (primaryProperty is "Artist" or "Album")
        {
            sortDescriptions.Add(new SortDescription(
                nameof(TrackModel.Title),
                ListSortDirection.Ascending));
        }

        return sortDescriptions;
    }

    private static void ApplyViewState(ICollectionView view, string propertyName, ListSortDirection direction)
        => ApplyViewState(view, [new SortDescription(propertyName, direction)]);

    private static void ApplyViewState(
        ICollectionView view,
        IReadOnlyList<SortDescription> sortDescriptions,
        string? groupPropertyName = null)
    {
        bool needsSort = view.SortDescriptions.Count != sortDescriptions.Count;
        if (!needsSort)
        {
            for (int index = 0; index < sortDescriptions.Count; index++)
            {
                SortDescription current = view.SortDescriptions[index];
                SortDescription expected = sortDescriptions[index];
                if (current.PropertyName != expected.PropertyName ||
                    current.Direction != expected.Direction)
                {
                    needsSort = true;
                    break;
                }
            }
        }

        bool needsGrouping = view.GroupDescriptions.Count != (groupPropertyName == null ? 0 : 1);
        if (!needsGrouping && groupPropertyName != null)
        {
            needsGrouping =
                view.GroupDescriptions[0] is not PropertyGroupDescription currentGroup ||
                currentGroup.PropertyName != groupPropertyName ||
                !ReferenceEquals(currentGroup.Converter, AlphabetGroupConverter);
        }

        if (needsSort || needsGrouping)
        {
            using (view.DeferRefresh())
            {
                if (needsSort)
                {
                    view.SortDescriptions.Clear();
                    foreach (SortDescription sortDescription in sortDescriptions)
                    {
                        view.SortDescriptions.Add(sortDescription);
                    }
                }

                if (needsGrouping)
                {
                    view.GroupDescriptions.Clear();
                    if (groupPropertyName != null)
                    {
                        view.GroupDescriptions.Add(new PropertyGroupDescription(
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

    private sealed class AlphabetGroupNameConverter : IValueConverter
    {
        public object Convert(
            object? value,
            Type targetType,
            object? parameter,
            CultureInfo culture)
            => LibraryPageModel.GetAlphabetGroupName(value?.ToString());

        public object ConvertBack(
            object? value,
            Type targetType,
            object? parameter,
            CultureInfo culture)
            => Binding.DoNothing;
    }

    private static string NormalizeSearchText(string? value)
        => value?.Trim().ToLowerInvariant() ?? string.Empty;

    public void Dispose()
    {
        _searchDebounceTimer.Stop();
        _searchDebounceTimer.Tick -= SearchDebounceTimerOnTick;
        _alphabetNotificationTimer.Stop();
        _alphabetNotificationTimer.Tick -= AlphabetNotificationTimerOnTick;
        Settings.PropertyChanged -= SettingsOnPropertyChanged;
        _playbackService.PropertyChanged -= PlaybackServiceOnPropertyChanged;
        _libraryService.TrackMetadataUpdated -= LibraryServiceOnTrackMetadataUpdated;
        GC.SuppressFinalize(this);
    }

}

// Alias for backwards compatibility during migration
public class LibraryViewModel : LibraryPageViewModel
{
    public LibraryViewModel(
        LibraryPageModel layoutModel,
        ILibraryService libraryService,
        IPlaybackService playbackService,
        IWindowService windowService,
        ISystemShellService systemShellService,
        IFileDialogService fileDialogService,
        IDialogService dialogService,
        PlaylistControlViewModel playlist,
        ISettingsService settingsService)
        : base(
            layoutModel,
            libraryService,
            playbackService,
            windowService,
            systemShellService,
            fileDialogService,
            dialogService,
            playlist,
            settingsService)
    {
    }
}
