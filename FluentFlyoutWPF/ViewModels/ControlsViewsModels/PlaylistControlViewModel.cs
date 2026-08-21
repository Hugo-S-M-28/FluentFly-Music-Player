using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Data;
using CommunityToolkit.Mvvm.ComponentModel;
using CommunityToolkit.Mvvm.Input;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.ViewModels.ControlsViewsModels;

public partial class PlaylistControlViewModel : ObservableObject, IDisposable, ILocalizationChangeListener
{
    #region Playlist Dependencies, State & Initialization Lifecycle

    private readonly IUiScheduler _uiScheduler;
    private IDisposable? _searchDebounceWork;
    private IDisposable? _undoBannerWork;
    private readonly IPlaybackService _playbackService;
    private readonly ILibraryService _libraryService;
    private readonly IFileDialogService _fileDialogService;
    private readonly IDialogService _dialogService;
    private readonly ISystemShellService _systemShellService;
    private readonly IAppNavigationService _navigationService;
    private readonly ISettingsService _settingsService;
    private readonly PlaylistControlModel _model;
    private readonly IDisposable _localizationSubscription;

    public UserSettings Settings => _settingsService.Current;
    public IPlaybackService Playback => _playbackService;
    public TrackModel? CurrentTrack => _playbackService.CurrentTrack;
    public bool IsPlaying => _playbackService.IsPlaying;
    public PlaylistControlModel Model => _model;
    public IMediaArtworkService ArtworkLoader { get; }
    public BulkObservableCollection<TrackModel> PlaylistItems => _model.PlaylistItems;
    public ICollectionView PlaylistView { get; }

    [ObservableProperty]
    private string searchText = string.Empty;

    [ObservableProperty]
    private string queueSummaryText = string.Empty;

    [ObservableProperty]
    private bool canUndo;

    [ObservableProperty]
    private string undoBannerText = string.Empty;

    [ObservableProperty]
    private bool isUndoBannerVisible;

    public PlaylistControlViewModel(
        PlaylistControlModel model,
        IPlaybackService playbackService,
        ILibraryService libraryService,
        IFileDialogService fileDialogService,
        IDialogService dialogService,
        ISystemShellService systemShellService,
        IAppNavigationService navigationService,
        ISettingsService settingsService,
        IUiScheduler uiScheduler,
        ILocalizationChangeService localizationChangeService,
        IMediaArtworkService artworkLoader)
    {
        _model = model;
        _playbackService = playbackService;
        _libraryService = libraryService;
        _fileDialogService = fileDialogService;
        _dialogService = dialogService;
        _systemShellService = systemShellService;
        _navigationService = navigationService;
        _settingsService = settingsService;
        _uiScheduler = uiScheduler;
        ArtworkLoader = artworkLoader;

        _playbackService.PropertyChanged += OnPlaybackPropertyChanged;

        PlaylistView = CollectionViewSource.GetDefaultView(PlaylistItems);
        PlaylistView.Filter = FilterPlaylist;

        UndoBannerText = LocalizationManager.GetString("Queue_ChangesSaved");
        _localizationSubscription = localizationChangeService.Subscribe(this);
    }

    #endregion

    #region Search Filter & Debounced Query

    private void OnPlaybackPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(IPlaybackService.CurrentTrack))
        {
            OnPropertyChanged(nameof(CurrentTrack));
        }
        else if (e.PropertyName == nameof(IPlaybackService.IsPlaying))
        {
            OnPropertyChanged(nameof(IsPlaying));
        }
    }

    partial void OnSearchTextChanged(string value)
    {
        _searchDebounceWork?.Dispose();
        _searchDebounceWork = _uiScheduler.Schedule(
            TimeSpan.FromMilliseconds(250),
            ApplySearchFilter);
    }

    private void ApplySearchFilter()
    {
        _searchDebounceWork?.Dispose();
        _searchDebounceWork = null;
        PlaylistView.Refresh();
    }

    public void SyncQueue(IReadOnlyList<TrackModel> source)
    {
        if (source == null)
        {
            return;
        }

        if (PlaylistItems.Count == source.Count)
        {
            bool identical = true;
            for (int i = 0; i < source.Count; i++)
            {
                if (!ReferenceEquals(PlaylistItems[i], source[i]))
                {
                    identical = false;
                    break;
                }
            }

            if (identical)
            {
                for (int i = 0; i < PlaylistItems.Count; i++)
                {
                    if (PlaylistItems[i].DisplayIndex != i + 1)
                    {
                        PlaylistItems[i].DisplayIndex = i + 1;
                    }
                }

                UpdateQueueSummary();
                return;
            }
        }

        if (PlaylistItems.Count == 0 || source.Count == 0 || Math.Abs(PlaylistItems.Count - source.Count) > 20)
        {
            for (int i = 0; i < source.Count; i++)
            {
                source[i].DisplayIndex = i + 1;
            }

            PlaylistItems.ReplaceAll(source);
            UpdateQueueSummary();
            return;
        }

        int differences = 0;
        const int maxDifferencesAllowed = 10;
        int checkLimit = Math.Min(PlaylistItems.Count, source.Count);
        for (int i = 0; i < checkLimit; i++)
        {
            if (!ReferenceEquals(PlaylistItems[i], source[i]))
            {
                differences++;
                if (differences > maxDifferencesAllowed)
                {
                    break;
                }
            }
        }

        if (differences > maxDifferencesAllowed)
        {
            for (int i = 0; i < source.Count; i++)
            {
                source[i].DisplayIndex = i + 1;
            }

            PlaylistItems.ReplaceAll(source);
            UpdateQueueSummary();
            return;
        }

        var sourceSet = new HashSet<TrackModel>(source, TrackReferenceEqualityComparer.Instance);

        for (int i = PlaylistItems.Count - 1; i >= 0; i--)
        {
            if (!sourceSet.Contains(PlaylistItems[i]))
            {
                PlaylistItems.RemoveAt(i);
            }
        }

        for (int i = 0; i < source.Count; i++)
        {
            var expected = source[i];

            if (i < PlaylistItems.Count)
            {
                if (ReferenceEquals(PlaylistItems[i], expected))
                {
                    continue;
                }

                int existingIndex = -1;
                for (int j = i + 1; j < PlaylistItems.Count; j++)
                {
                    if (ReferenceEquals(PlaylistItems[j], expected))
                    {
                        existingIndex = j;
                        break;
                    }
                }

                if (existingIndex >= 0)
                {
                    PlaylistItems.Move(existingIndex, i);
                }
                else
                {
                    PlaylistItems.Insert(i, expected);
                }
            }
            else
            {
                PlaylistItems.Add(expected);
            }
        }

        while (PlaylistItems.Count > source.Count)
        {
            PlaylistItems.RemoveAt(PlaylistItems.Count - 1);
        }

        for (int i = 0; i < PlaylistItems.Count; i++)
        {
            if (PlaylistItems[i].DisplayIndex != i + 1)
            {
                PlaylistItems[i].DisplayIndex = i + 1;
            }
        }

        UpdateQueueSummary();
    }

    #endregion

    #region Undo/Redo Engine & Change Banner

    public void UpdateUndoState()
    {
        CanUndo = _playbackService.CanUndo;
        var undoActionKind = _playbackService.UndoActionKind;

        if (CanUndo)
        {
            UndoBannerText = LocalizeUndoAction(undoActionKind);
            IsUndoBannerVisible = true;

            _undoBannerWork?.Dispose();
            _undoBannerWork = _uiScheduler.Schedule(
                TimeSpan.FromSeconds(6),
                HideUndoBanner);
        }
        else
        {
            HideUndoBanner();
        }
    }

    private void HideUndoBanner()
    {
        _undoBannerWork?.Dispose();
        _undoBannerWork = null;
        IsUndoBannerVisible = false;
    }

    public void Dispose()
    {
        _playbackService.PropertyChanged -= OnPlaybackPropertyChanged;
        _localizationSubscription.Dispose();
        _searchDebounceWork?.Dispose();
        _searchDebounceWork = null;
        _undoBannerWork?.Dispose();
        _undoBannerWork = null;
    }

    #endregion

    #region Queue Summary & Filter Predicate

    public void UpdateQueueSummary()
    {
        int count = PlaylistItems.Count;
        double totalSecs = 0;

        foreach (var item in PlaylistItems)
        {
            totalSecs += item.Duration.TotalSeconds;
        }

        var totalDuration = TimeSpan.FromSeconds(totalSecs);
        string durationStr = totalDuration.TotalHours >= 1
                ? string.Format(
                LocalizationManager.GetString("Playlist_DurationHoursMinutesFormat"),
                (int)totalDuration.TotalHours,
                totalDuration.Minutes)
            : string.Format(
                LocalizationManager.GetString("Playlist_DurationMinutesSecondsFormat"),
                totalDuration.Minutes,
                totalDuration.Seconds);

        string summaryFormat = count == 1
            ? LocalizationManager.GetString("Playlist_SummarySingleFormat")
            : LocalizationManager.GetString("Playlist_SummaryPluralFormat");

        QueueSummaryText = string.Format(summaryFormat, count, durationStr);
    }

    private bool FilterPlaylist(object item)
    {
        if (item is not TrackModel track)
        {
            return false;
        }

        if (string.IsNullOrWhiteSpace(SearchText))
        {
            return true;
        }

        return (track.Title?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) == true) ||
               (track.Artist?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) == true) ||
               (track.Album?.Contains(SearchText, StringComparison.OrdinalIgnoreCase) == true);
    }

    #endregion

    #region Drag & Drop Payload Processing

    [RelayCommand]
    public void ProcessDrop(DropPayload payload)
    {
        if (payload.Files != null)
        {
            int targetIndex = payload.TargetIndex ?? _playbackService.CurrentQueue.Count;
            foreach (var path in payload.Files)
            {
                var track = _libraryService.Tracks.FirstOrDefault(t => t.FilePath == path);
                if (track == null)
                {
                    continue;
                }

                _playbackService.AddToQueue(track);
                int addedIndex = _playbackService.CurrentQueue.Count - 1;
                if (addedIndex != targetIndex && addedIndex > 0)
                {
                    _playbackService.MoveTrack(addedIndex, targetIndex);
                    targetIndex++;
                }
            }

            return;
        }

        if (payload.MovedIndices != null)
        {
            int insertionIndex = Math.Clamp(
                payload.TargetIndex ?? 0,
                0,
                _playbackService.CurrentQueue.Count);
            _playbackService.MoveTracks(payload.MovedIndices, insertionIndex);
        }
    }

    #endregion

    #region Playlist File Storage (Load & Save)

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
        if (PlaylistItems.Count == 0)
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

    #endregion

    #region Queue Track Actions (Play, Remove, Play Next, View Info)

    [RelayCommand]
    public void ClearQueue()
    {
        _playbackService.ClearQueuePreservingCurrent();
    }

    [RelayCommand]
    public void Undo()
    {
        if (_playbackService.CanUndo)
        {
            _playbackService.Undo();
        }
    }

    [RelayCommand]
    public void PlayTrack(TrackModel? track)
    {
        if (track == null)
        {
            return;
        }

        var queue = _playbackService.CurrentQueue;
        for (int i = 0; i < queue.Count; i++)
        {
            if (ReferenceEquals(queue[i], track) || queue[i].FilePath == track.FilePath)
            {
                _playbackService.PlayAtIndex(i);
                return;
            }
        }

        _playbackService.Play(track);
    }

    [RelayCommand]
    public void PlayNext(TrackModel? track)
    {
        if (track == null)
        {
            return;
        }

        int currentIndex = _playbackService.CurrentQueueIndex;
        if (currentIndex < 0)
        {
            return;
        }

        int trackIndex = PlaylistItems.IndexOf(track);
        if (trackIndex >= 0 && trackIndex != currentIndex + 1)
        {
            _playbackService.MoveTrack(trackIndex, currentIndex + 1);
        }
    }

    [RelayCommand]
    public void RemoveFromQueue(TrackModel? track)
    {
        if (track != null)
        {
            _playbackService.RemoveFromQueue(track);
        }
    }

    [RelayCommand]
    public void OpenLocation(TrackModel? track)
    {
        if (track != null)
        {
            _systemShellService.RevealInFileExplorer(track.FilePath);
        }
    }

    [RelayCommand]
    public void ViewInfo(TrackModel? track)
    {
        if (track != null)
        {
            _navigationService.OpenEditTrack(track);
        }
    }

    public void OnLocalizationChanged()
    {
        if (!CanUndo)
        {
            UndoBannerText = LocalizationManager.GetString("Queue_ChangesSaved");
        }
        else
        {
            UndoBannerText = LocalizeUndoAction(_playbackService.UndoActionKind);
        }

        UpdateQueueSummary();
    }

    private static string LocalizeUndoAction(QueueUndoActionKind actionKind)
    {
        return actionKind switch
        {
            QueueUndoActionKind.PlaylistLoaded => LocalizationManager.GetString("Queue_PlaylistLoaded"),
            QueueUndoActionKind.QueueCleared => LocalizationManager.GetString("Queue_Cleared"),
            QueueUndoActionKind.TrackRemoved => LocalizationManager.GetString("Queue_TrackRemoved"),
            QueueUndoActionKind.TracksRemoved => LocalizationManager.GetString("Queue_TracksRemoved"),
            _ => LocalizationManager.GetString("Queue_ChangesSaved"),
        };
    }

    #endregion
}
