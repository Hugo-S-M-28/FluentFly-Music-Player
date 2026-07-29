using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using Windows.Media;
using Windows.Storage.Streams;
using System.Threading.Tasks;
using NAudio.Wave;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;

namespace FluentFlyoutWPF.Classes;

public enum RepeatMode
{
    None,
    One,
    All
}

public enum QueueUndoActionKind
{
    None,
    QueueUpdated,
    PlaylistLoaded,
    QueueCleared,
    TrackRemoved,
    TracksRemoved,
}

public class MusicPlayerService : ObservableObject, IDisposable
{
    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    private readonly ISettingsService _settingsService;
    private readonly LibraryManager _libraryManager;
    private readonly AppVolumeService _appVolumeService;
    private readonly EqualizerService _equalizerService;
    private readonly SmtcService _smtcService;

    private IWavePlayer? _waveOut;
    private WaveStream? _audioStream;
    private SampleAggregator? _sampleAggregator;
    private DispatcherTimer? _positionTimer;
    private readonly object _seekLock = new();
    private CancellationTokenSource? _saveVolumeCts;

    private readonly Random _random = new();
    private volatile bool _manualStop = false;

    // Lyrics
    private readonly LyricsService _lyricsService = new();
    private List<LyricLine> _currentLyrics = new();
    private LyricLine? _currentLyricLine;

    // Queue management
    private List<TrackModel> _originalQueue = new();
    private List<TrackModel> _shuffledQueue = new();
    private int _currentQueueIndex = -1;
    private bool _isShuffleEnabled;
    private RepeatMode _repeatMode = RepeatMode.None;
    private List<TrackModel> _history = new();
    private const int MAX_HISTORY = 50;

    // Undo state backup
    private List<TrackModel>? _undoOriginalQueue;
    private List<TrackModel>? _undoShuffledQueue;
    private int _undoCurrentQueueIndex = -1;
    private bool _undoIsShuffleEnabled;
    private bool _canUndo;
    private QueueUndoActionKind _undoActionKind = QueueUndoActionKind.None;

    public bool CanUndo => _canUndo;
    public QueueUndoActionKind UndoActionKind => _undoActionKind;

    public event EventHandler? TrackEnded;
    public event EventHandler? TrackChanged;
    public event EventHandler? QueueChanged;
    public event EventHandler<string>? PlaybackError;
    public event EventHandler<float[]>? FftDataAvailable;
    public event EventHandler<UpcomingTrackEventArgs>? UpcomingTrackDue;

    private string _lastFiredUpcomingTrackKey = "";

    public LyricLine? CurrentLyricLine
    {
        get => _currentLyricLine;
        private set
        {
            if (_currentLyricLine?.Text != value?.Text)
            {
                _currentLyricLine = value;
                OnPropertyChanged(nameof(CurrentLyricLine));
            }
        }
    }

    public List<LyricLine> CurrentLyrics => _currentLyrics;

    private TrackModel? _currentTrack;
    public TrackModel? CurrentTrack
    {
        get => _currentTrack;
        set
        {
            if (_currentTrack != value)
            {
                _currentTrack = value;
                _lastFiredUpcomingTrackKey = ""; // Reset upcoming tracking key
                if (value != null && value.AlbumArt == null)
                {
                    value.AlbumArt = _libraryManager.GetAlbumArt(value, 400);
                }
                OnPropertyChanged(nameof(CurrentTrack));
                _ = _smtcService.UpdateMetadataAsync(value, CurrentPosition, TotalDuration);
                LoadLyrics(value);
                OnPropertyChanged(nameof(CurrentLyricLine)); // Notify lyrics cleared/changed
                TrackChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    private bool _isPlaying;
    public bool IsPlaying
    {
        get => _isPlaying;
        set
        {
            if (_isPlaying != value)
            {
                _isPlaying = value;
                
                if (_isPlaying)
                {
                    Volume = _settingsService.Current.Volume;
                }

                OnPropertyChanged(nameof(IsPlaying));
                _smtcService.UpdatePlaybackStatus(value);
            }
        }
    }

    public TimeSpan CurrentPosition
    {
        get => _audioStream?.CurrentTime ?? TimeSpan.Zero;
        set
        {
            if (_audioStream != null)
            {
                _audioStream.CurrentTime = NormalizeSeekPosition(value);
                OnPropertyChanged(nameof(CurrentPosition));
            }
        }
    }

    public TimeSpan TotalDuration => _audioStream?.TotalTime ?? TimeSpan.Zero;

    private float _volume = 1.0f;
    public float Volume
    {
        get => _volume;
        set
        {
            float clamped = Math.Clamp(value, 0f, 1f);
            if (Math.Abs(_volume - clamped) < 0.001f) return;

            _volume = clamped;
            OnPropertyChanged(nameof(Volume));

            _appVolumeService.SetVolume(_volume);

            _settingsService.Current.Volume = _volume;
            QueueVolumeSettingsSave();
        }
    }

    public bool CanGoNext => _currentQueueIndex < (_isShuffleEnabled ? _shuffledQueue.Count : _originalQueue.Count) - 1 || _repeatMode != RepeatMode.None;
    public bool CanGoPrevious => _history.Count > 0 || _currentQueueIndex > 0;

    public bool IsShuffleEnabled
    {
        get => _isShuffleEnabled;
        set
        {
            if (_isShuffleEnabled != value)
            {
                _isShuffleEnabled = value;
                _lastFiredUpcomingTrackKey = ""; // Reset upcoming tracking key
                if (value)
                {
                    CreateShuffledQueue();
                }
                else
                {
                    if (CurrentTrack != null)
                    {
                        var idx = _originalQueue.FindIndex(t => t.FilePath == CurrentTrack.FilePath);
                        if (idx >= 0) _currentQueueIndex = idx;
                    }
                }
                OnPropertyChanged(nameof(IsShuffleEnabled));
                UpdateSmtcShuffleRepeat();
                QueueChanged?.Invoke(this, EventArgs.Empty);
            }
        }
    }

    public RepeatMode RepeatMode
    {
        get => _repeatMode;
        set
        {
            if (_repeatMode != value)
            {
                _repeatMode = value;
                _lastFiredUpcomingTrackKey = ""; // Reset upcoming tracking key
                OnPropertyChanged(nameof(RepeatMode));
                UpdateSmtcShuffleRepeat();
            }
        }
    }

    public IReadOnlyList<TrackModel> CurrentQueue => _isShuffleEnabled ? _shuffledQueue : _originalQueue;
    public int CurrentQueueIndex => _currentQueueIndex;

    // ═══════════════════════════════════════════
    // Undo Support
    // ═══════════════════════════════════════════

    public void SaveUndoState(QueueUndoActionKind actionKind)
    {
        _undoOriginalQueue = new List<TrackModel>(_originalQueue);
        _undoShuffledQueue = new List<TrackModel>(_shuffledQueue);
        _undoCurrentQueueIndex = _currentQueueIndex;
        _undoIsShuffleEnabled = _isShuffleEnabled;
        _undoActionKind = actionKind;
        _canUndo = true;
        
        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(UndoActionKind));
    }

    public void Undo()
    {
        if (!_canUndo || _undoOriginalQueue == null || _undoShuffledQueue == null) return;

        _originalQueue = new List<TrackModel>(_undoOriginalQueue);
        _shuffledQueue = new List<TrackModel>(_undoShuffledQueue);
        _currentQueueIndex = _undoCurrentQueueIndex;
        _isShuffleEnabled = _undoIsShuffleEnabled;
        _canUndo = false;
        _undoActionKind = QueueUndoActionKind.None;

        var queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        if (CurrentTrack == null && _currentQueueIndex >= 0 && _currentQueueIndex < queue.Count)
        {
            PlayTrackDirectly(queue[_currentQueueIndex]);
        }
        else
        {
            OnPropertyChanged(nameof(CurrentQueue));
            QueueChanged?.Invoke(this, EventArgs.Empty);
        }

        OnPropertyChanged(nameof(CanUndo));
        OnPropertyChanged(nameof(UndoActionKind));
    }

    // ═══════════════════════════════════════════
    // Bulk Operations
    // ═══════════════════════════════════════════

    public void RemoveTracksFromQueue(IEnumerable<TrackModel> tracks)
    {
        var tracksList = tracks.ToList();
        if (tracksList.Count == 0) return;

        SaveUndoState(tracksList.Count == 1 ? QueueUndoActionKind.TrackRemoved : QueueUndoActionKind.TracksRemoved);

        var currentTrackRef = CurrentTrack;
        bool isCurrentTrackRemoved = false;
        if (currentTrackRef != null)
        {
            isCurrentTrackRemoved = tracksList.Any(t => ReferenceEquals(t, currentTrackRef) || t.FilePath == currentTrackRef.FilePath);
        }

        foreach (var track in tracksList)
        {
            _originalQueue.RemoveAll(t => ReferenceEquals(t, track) || t.FilePath == track.FilePath);
            _shuffledQueue.RemoveAll(t => ReferenceEquals(t, track) || t.FilePath == track.FilePath);
        }

        var activeQueue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;

        if (isCurrentTrackRemoved)
        {
            if (_currentQueueIndex >= activeQueue.Count)
                _currentQueueIndex = activeQueue.Count - 1;

            if (_currentQueueIndex >= 0 && activeQueue.Count > 0)
            {
                QueueChanged?.Invoke(this, EventArgs.Empty);
                PlayTrackDirectly(activeQueue[_currentQueueIndex]);
            }
            else
            {
                Stop();
                CurrentTrack = null;
                QueueChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        else
        {
            if (currentTrackRef != null)
            {
                int newIndex = activeQueue.FindIndex(t => ReferenceEquals(t, currentTrackRef));
                if (newIndex >= 0)
                {
                    _currentQueueIndex = newIndex;
                }
                else
                {
                    _currentQueueIndex = activeQueue.FindIndex(t => t.FilePath == currentTrackRef.FilePath);
                }
            }
            QueueChanged?.Invoke(this, EventArgs.Empty);
        }
    }

    public void MoveTracks(List<int> oldIndices, int newIndex)
    {
        if (oldIndices == null || oldIndices.Count == 0) return;
        
        var queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        
        var sortedOldIndices = oldIndices.Distinct().Where(idx => idx >= 0 && idx < queue.Count).OrderBy(idx => idx).ToList();
        if (sortedOldIndices.Count == 0) return;

        var currentTrackRef = CurrentTrack;
        var tracksToMove = sortedOldIndices.Select(idx => queue[idx]).ToList();

        if (newIndex < 0) newIndex = 0;
        if (newIndex > queue.Count) newIndex = queue.Count;

        int itemsBeforeTarget = sortedOldIndices.Count(idx => idx < newIndex);
        int insertIndex = newIndex - itemsBeforeTarget;
        if (insertIndex < 0) insertIndex = 0;

        for (int i = sortedOldIndices.Count - 1; i >= 0; i--)
        {
            queue.RemoveAt(sortedOldIndices[i]);
        }

        for (int i = 0; i < tracksToMove.Count; i++)
        {
            queue.Insert(insertIndex + i, tracksToMove[i]);
        }

        if (currentTrackRef != null)
        {
            int foundIndex = queue.FindIndex(t => ReferenceEquals(t, currentTrackRef));
            if (foundIndex >= 0)
            {
                _currentQueueIndex = foundIndex;
            }
            else
            {
                _currentQueueIndex = queue.FindIndex(t => t.FilePath == currentTrackRef.FilePath);
            }
        }

        QueueChanged?.Invoke(this, EventArgs.Empty);
    }

    // ═══════════════════════════════════════════
    // Export & Import Queue
    // ═══════════════════════════════════════════

    public void ExportQueue(string filePath)
    {
        try
        {
            var queue = CurrentQueue.ToList();
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext == ".json")
            {
                var options = new System.Text.Json.JsonSerializerOptions { WriteIndented = true };
                var json = System.Text.Json.JsonSerializer.Serialize(queue, options);
                File.WriteAllText(filePath, json, System.Text.Encoding.UTF8);
            }
            else
            {
                using var writer = new StreamWriter(filePath, false, System.Text.Encoding.UTF8);
                writer.WriteLine("#EXTM3U");
                foreach (var track in queue)
                {
                    writer.WriteLine($"#EXTINF:{(int)track.Duration.TotalSeconds},{track.Artist} - {track.Title}");
                    writer.WriteLine(track.FilePath);
                }
            }
            Logger.Info($"Exported playlist queue to {filePath}");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, $"Failed to export playlist to {filePath}");
            throw;
        }
    }

    public async Task ImportQueueAsync(string filePath)
    {
        try
        {
            var importedTracks = new List<TrackModel>();
            string ext = Path.GetExtension(filePath).ToLowerInvariant();
            if (ext == ".json")
            {
                var json = await File.ReadAllTextAsync(filePath);
                var tracks = System.Text.Json.JsonSerializer.Deserialize<List<TrackModel>>(json);
                if (tracks != null)
                {
                    importedTracks = tracks;
                }
            }
            else
            {
                var lines = await File.ReadAllLinesAsync(filePath, System.Text.Encoding.UTF8);
                foreach (var line in lines)
                {
                    var trimmed = line.Trim();
                    if (string.IsNullOrEmpty(trimmed) || trimmed.StartsWith("#")) continue;
                    
                    string trackPath = trimmed;
                    if (!Path.IsPathRooted(trackPath))
                    {
                        string? playlistDir = Path.GetDirectoryName(filePath);
                        if (playlistDir != null)
                        {
                            trackPath = Path.GetFullPath(Path.Combine(playlistDir, trackPath));
                        }
                    }

                    if (File.Exists(trackPath))
                    {
                        var existing = _libraryManager.Tracks.FirstOrDefault(t => t.FilePath == trackPath);
                        if (existing != null)
                        {
                            importedTracks.Add(existing);
                        }
                        else
                        {
                            var newTrack = _libraryManager.ExtractMetadata(trackPath);
                            importedTracks.Add(newTrack);
                        }
                    }
                }
            }

            if (importedTracks.Count > 0)
            {
                SaveUndoState(QueueUndoActionKind.PlaylistLoaded);
                
                _originalQueue = new List<TrackModel>(importedTracks);
                if (_isShuffleEnabled)
                {
                    CreateShuffledQueue();
                }
                else
                {
                    _shuffledQueue.Clear();
                }
                
                _currentQueueIndex = 0;
                QueueChanged?.Invoke(this, EventArgs.Empty);
                
                var activeQueue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
                PlayTrackDirectly(activeQueue[0]);
            }
        }
        catch (Exception ex)
        {
            Logger.Error(ex, $"Failed to import playlist from {filePath}");
            throw;
        }
    }

    /// <summary>
    /// Move a track from one position to another in the active queue.
    /// Adjusts the current playback index so the playing track is not disrupted.
    /// </summary>
    public void MoveTrack(int oldIndex, int newIndex)
    {
        var queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;

        if (oldIndex < 0 || oldIndex >= queue.Count || newIndex < 0 || newIndex >= queue.Count || oldIndex == newIndex)
            return;

        var track = queue[oldIndex];
        queue.RemoveAt(oldIndex);
        queue.Insert(newIndex, track);

        // Adjust _currentQueueIndex to follow the currently playing track
        if (_currentQueueIndex == oldIndex)
        {
            // The playing track was the one moved
            _currentQueueIndex = newIndex;
        }
        else if (oldIndex < _currentQueueIndex && newIndex >= _currentQueueIndex)
        {
            // Moved a track from before the current to after — current shifts down
            _currentQueueIndex--;
        }
        else if (oldIndex > _currentQueueIndex && newIndex <= _currentQueueIndex)
        {
            // Moved a track from after the current to before — current shifts up
            _currentQueueIndex++;
        }

        QueueChanged?.Invoke(this, EventArgs.Empty);
    }

    public MusicPlayerService(
        ISettingsService settingsService,
        LibraryManager libraryManager,
        AppVolumeService appVolumeService,
        EqualizerService equalizerService,
        SmtcService smtcService)
    {
        _settingsService = settingsService;
        _libraryManager = libraryManager;
        _appVolumeService = appVolumeService;
        _equalizerService = equalizerService;
        _smtcService = smtcService;
        _positionTimer = new DispatcherTimer
        {
            Interval = TimeSpan.FromMilliseconds(100)
        };
        _positionTimer.Tick += PositionTimer_Tick;

        // Reset upcoming tracking key on queue changes
        QueueChanged += OnQueueChanged;

        // Restore volume from settings
        _volume = _settingsService.Current.Volume;

        // Setup SMTC events
        _smtcService.PlayRequested += OnSmtcPlayRequested;
        _smtcService.PauseRequested += OnSmtcPauseRequested;
        _smtcService.NextRequested += OnSmtcNextRequested;
        _smtcService.PreviousRequested += OnSmtcPreviousRequested;
        _smtcService.PositionChangeRequested += OnSmtcPositionChangeRequested;
        _smtcService.ShuffleChangeRequested += OnSmtcShuffleChangeRequested;
        _smtcService.RepeatModeChangeRequested += OnSmtcRepeatModeChangeRequested;

        // Listen for metadata updates from external editing windows
        _libraryManager.TrackMetadataUpdated += OnTrackMetadataUpdated;
        _libraryManager.TrackLyricsUpdated += OnTrackLyricsUpdated;

        // Two-way sync with Windows Volume Mixer
        _appVolumeService.VolumeChanged += OnAppVolumeChanged;
    }

    private void OnQueueChanged(object? sender, EventArgs e) =>
        _lastFiredUpcomingTrackKey = "";

    private void OnSmtcPlayRequested(object? sender, EventArgs e) =>
        System.Windows.Application.Current.Dispatcher.Invoke(Play);

    private void OnSmtcPauseRequested(object? sender, EventArgs e) =>
        System.Windows.Application.Current.Dispatcher.Invoke(Pause);

    private void OnSmtcNextRequested(object? sender, EventArgs e) =>
        System.Windows.Application.Current.Dispatcher.Invoke(() => PlayNext());

    private void OnSmtcPreviousRequested(object? sender, EventArgs e) =>
        System.Windows.Application.Current.Dispatcher.Invoke(() => PlayPrevious());

    private void OnSmtcPositionChangeRequested(object? sender, TimeSpan position) =>
        System.Windows.Application.Current.Dispatcher.Invoke(() => Seek(position));

    private void OnSmtcShuffleChangeRequested(object? sender, bool shuffle) =>
        System.Windows.Application.Current.Dispatcher.Invoke(() => IsShuffleEnabled = shuffle);

    private void OnSmtcRepeatModeChangeRequested(
        object? sender,
        MediaPlaybackAutoRepeatMode mode) =>
        System.Windows.Application.Current.Dispatcher.Invoke(() =>
        {
            RepeatMode = mode switch
            {
                MediaPlaybackAutoRepeatMode.Track => RepeatMode.One,
                MediaPlaybackAutoRepeatMode.List => RepeatMode.All,
                _ => RepeatMode.None
            };
        });

    private void OnTrackMetadataUpdated(object? sender, TrackModel track)
    {
        if (CurrentTrack?.FilePath != track.FilePath)
        {
            return;
        }

        _ = _smtcService.UpdateMetadataAsync(track, CurrentPosition, TotalDuration);
        OnPropertyChanged(nameof(CurrentTrack));
        TrackChanged?.Invoke(this, EventArgs.Empty);
    }

    private void OnTrackLyricsUpdated(object? sender, TrackModel track)
    {
        if (CurrentTrack?.FilePath == track.FilePath)
        {
            LoadLyrics(track);
            OnPropertyChanged(nameof(CurrentLyricLine));
        }
    }

    private void OnAppVolumeChanged(object? sender, float volume)
    {
        if (Math.Abs(_volume - volume) <= 0.01f)
        {
            return;
        }

        _volume = volume;
        OnPropertyChanged(nameof(Volume));
        _settingsService.Current.Volume = _volume;
        QueueVolumeSettingsSave();
    }

    private void QueueVolumeSettingsSave(int delayMilliseconds = 250)
    {
        _saveVolumeCts?.Cancel();
        _saveVolumeCts?.Dispose();
        _saveVolumeCts = new CancellationTokenSource();
        var token = _saveVolumeCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delayMilliseconds, token);
                if (!token.IsCancellationRequested)
                {
                    _settingsService.Save();
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to save debounced volume setting");
            }
        }, token);
    }

    private void UpdateSmtcShuffleRepeat()
    {
        if (!_settingsService.Current.SystemMediaControlEnabled) return;
        
        var smtcRepeat = _repeatMode switch
        {
            RepeatMode.One => MediaPlaybackAutoRepeatMode.Track,
            RepeatMode.All => MediaPlaybackAutoRepeatMode.List,
            _ => MediaPlaybackAutoRepeatMode.None
        };
        _smtcService.UpdateShuffleRepeat(_isShuffleEnabled, smtcRepeat);
    }



    private void LoadLyrics(TrackModel? track)
    {
        _currentLyricLine = null;
        _currentLyrics.Clear();
        if (track == null) return;

        // Try to find external .lrc file first
        var lrcPath = _lyricsService.FindLrcFile(track.FilePath);
        if (lrcPath != null)
        {
            _currentLyrics = _lyricsService.ParseLrc(lrcPath);
        }
        
        // If no external lyrics, try to parse internal lyrics from metadata
        if (_currentLyrics.Count == 0 && !string.IsNullOrWhiteSpace(track.Lyrics))
        {
            _currentLyrics = _lyricsService.ParseLrcText(track.Lyrics);
            
            // If still no lines (maybe it was plain text), create a single line at 0:00
            if (_currentLyrics.Count == 0 && !string.IsNullOrWhiteSpace(track.Lyrics))
            {
                _currentLyrics.Add(new LyricLine { Time = TimeSpan.Zero, Text = track.Lyrics });
            }
        }
    }





    private long _lastPosition;
    private int _stallCount;
    private DateTime _playbackActivatedUtc = DateTime.MinValue;
    private DateTime _lastPlaybackProgressUtc = DateTime.MinValue;
    private static readonly TimeSpan PlaybackStartupGracePeriod = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan PlaybackStallThreshold = TimeSpan.FromSeconds(5);

    private void PositionTimer_Tick(object? sender, EventArgs e)
    {
        var stream = _audioStream;
        if (IsPlaying && stream != null)
        {
            var nowUtc = DateTime.UtcNow;
            OnPropertyChanged(nameof(CurrentPosition));

            // Update Lyrics
            UpdateCurrentLyricLine();

            // Update SMTC Timeline occasionally
            if (_settingsService.Current.SystemMediaControlEnabled)
            {
                _smtcService.UpdateTimeline(CurrentPosition, TotalDuration);
            }

            // Check if upcoming track is due (anticipation flyout)
            CheckUpcomingTrackDue();

            // Stall detection should tolerate decoder startup/buffering and only
            // treat a lack of forward progress as an error after a real timeout.
            if (stream.Position == _lastPosition && IsPlaying)
            {
                _stallCount++;
                bool startupGraceElapsed = _playbackActivatedUtc != DateTime.MinValue &&
                    nowUtc - _playbackActivatedUtc >= PlaybackStartupGracePeriod;
                bool progressTimedOut = _lastPlaybackProgressUtc != DateTime.MinValue &&
                    nowUtc - _lastPlaybackProgressUtc >= PlaybackStallThreshold;

                if (startupGraceElapsed && progressTimedOut)
                {
                    Logger.Warn("Playback stall detected after {StallDuration} without progress", nowUtc - _lastPlaybackProgressUtc);
                    PlaybackError?.Invoke(this, "Playback stall detected. The audio file might be corrupted or format is unsupported.");
                    Stop();
                    _stallCount = 0;
                }
            }
            else
            {
                _lastPosition = stream.Position;
                _stallCount = 0;
                _lastPlaybackProgressUtc = nowUtc;
            }
        }
    }

    private void UpdateCurrentLyricLine()
    {
        if (_currentLyrics.Count == 0) return;

        var currentTime = CurrentPosition;
        var line = _currentLyrics.LastOrDefault(l => l.Time <= currentTime);
        CurrentLyricLine = line.Text != null ? line : null;
    }

    /// <summary>
    /// Play a single track (resolves queue index by FilePath for external callers)
    /// </summary>
    public void Play(TrackModel track)
    {
        if (track == null || !File.Exists(track.FilePath))
        {
            Logger.Warn("Cannot play track: file not found or track is null");
            return;
        }

        if (!_settingsService.Current.InternalPlayerEnabled)
        {
            Logger.Warn("Internal player is disabled in settings. Ignoring play request.");
            return;
        }

        // Update queue index to match the track being played
        var activeQueue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        bool indexAlreadyCorrect = _currentQueueIndex >= 0 && 
                                 _currentQueueIndex < activeQueue.Count && 
                                 ReferenceEquals(activeQueue[_currentQueueIndex], track);

        if (!indexAlreadyCorrect)
        {
            // Use reference equality first, then fall back to FilePath
            _currentQueueIndex = activeQueue.FindIndex(t => ReferenceEquals(t, track));
            if (_currentQueueIndex < 0)
            {
                _currentQueueIndex = activeQueue.FindIndex(t => t.FilePath == track.FilePath);
            }
        }

        PlayTrackDirectly(track);
    }

    /// <summary>
    /// Play a track at a specific index in the current active queue.
    /// Use this when the caller already knows the exact position.
    /// </summary>
    public void PlayAtIndex(int index)
    {
        var queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        if (index < 0 || index >= queue.Count)
        {
            Logger.Warn($"PlayAtIndex: index {index} out of range (queue size: {queue.Count})");
            return;
        }

        _currentQueueIndex = index;
        PlayTrackDirectly(queue[index]);
    }

    /// <summary>
    /// Core playback method. Plays the given track WITHOUT modifying _currentQueueIndex.
    /// The caller is responsible for setting the index before calling this.
    /// </summary>
    private void PlayTrackDirectly(TrackModel track)
    {
        if (track == null || !File.Exists(track.FilePath))
        {
            Logger.Warn("Cannot play track: file not found or track is null");
            return;
        }

        if (!_settingsService.Current.InternalPlayerEnabled)
        {
            Logger.Warn("Internal player is disabled in settings. Ignoring play request.");
            return;
        }

        // Stop current playback
        StopInternal();

        try
        {
            CurrentTrack = track;
            InitializePlayback(track.FilePath);

            _manualStop = false;
            _waveOut?.Play();
            IsPlaying = true;
            ResetStallDetection();
            _positionTimer?.Start();

            // Add to history and increment play count
            track.PlayCount++;
            AddToHistory(track);

            Logger.Info($"Playing [{_currentQueueIndex}]: {track.Title} - {track.Artist}");
        }
        catch (Exception ex)
        {
            Logger.Error(ex, $"Failed to play track: {track.FilePath}");
            _currentQueueIndex = -1; // Reset on failure
            CleanupPlayback();
        }
    }

    /// <summary>
    /// Play a queue of tracks starting from a specific index
    /// </summary>
    public void PlayQueue(List<TrackModel> tracks, int startIndex = 0)
    {
        if (tracks == null || tracks.Count == 0 || startIndex < 0 || startIndex >= tracks.Count)
        {
            Logger.Warn("Invalid queue or start index");
            return;
        }

        _originalQueue = new List<TrackModel>(tracks);
        _currentQueueIndex = startIndex;

        if (_isShuffleEnabled)
        {
            CreateShuffledQueue();
            // Find the start track in shuffled queue using reference equality
            var startTrack = _originalQueue[startIndex];
            _currentQueueIndex = _shuffledQueue.FindIndex(t => ReferenceEquals(t, startTrack));
            if (_currentQueueIndex < 0) _currentQueueIndex = 0;
        }

        var trackToPlay = GetCurrentTrackFromQueue();
        QueueChanged?.Invoke(this, EventArgs.Empty);

        if (trackToPlay != null)
        {
            PlayTrackDirectly(trackToPlay);
        }
    }

    /// <summary>
    /// Play a single track and set the queue context.
    /// The allTracks list is always stored as the original (unshuffled) queue.
    /// </summary>
    public void PlaySingle(TrackModel track, List<TrackModel>? allTracks = null)
    {
        if (allTracks != null)
        {
            _originalQueue = new List<TrackModel>(allTracks);
            // Use reference equality first, then fall back to FilePath
            _currentQueueIndex = _originalQueue.FindIndex(t => ReferenceEquals(t, track));
            if (_currentQueueIndex < 0)
            {
                _currentQueueIndex = _originalQueue.FindIndex(t => t.FilePath == track.FilePath);
            }
            if (_currentQueueIndex < 0)
            {
                _originalQueue.Clear();
                _originalQueue.Add(track);
                _currentQueueIndex = 0;
            }

            if (_isShuffleEnabled)
            {
                CreateShuffledQueue();
            }
            else
            {
                _shuffledQueue.Clear();
            }
        }
        else
        {
            _originalQueue = new List<TrackModel> { track };
            _shuffledQueue = new List<TrackModel> { track };
            _currentQueueIndex = 0;
        }

        QueueChanged?.Invoke(this, EventArgs.Empty);
        PlayTrackDirectly(track);
    }

    /// <summary>
    /// Adds a track to the end of the current queue without interrupting playback.
    /// If nothing is playing, starts playback of this track.
    /// </summary>
    public void AddToQueue(TrackModel track)
    {
        if (track == null) return;

        if (_originalQueue.Count == 0)
        {
            // Nothing in queue, just play it
            PlaySingle(track);
            return;
        }

        _originalQueue.Add(track);

        if (_isShuffleEnabled)
        {
            _shuffledQueue.Add(track);
        }

        QueueChanged?.Invoke(this, EventArgs.Empty);
        Logger.Info($"Added to queue: {track.Title} - {track.Artist}");
    }

    /// <summary>
    /// Removes a track from the queue without interrupting playback.
    /// If the removed track is the currently playing one, advances to the next track.
    /// Adjusts _currentQueueIndex so the playing track is not disrupted.
    /// </summary>
    public void RemoveFromQueue(TrackModel track)
    {
        if (track == null) return;
        SaveUndoState(QueueUndoActionKind.TrackRemoved);

        var queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        int removeIndex = queue.IndexOf(track);
        if (removeIndex < 0) return;

        bool isCurrentTrack = removeIndex == _currentQueueIndex;

        // Remove from both queues
        _originalQueue.Remove(track);
        if (_isShuffleEnabled)
            _shuffledQueue.Remove(track);

        // Refresh removeIndex after removal from active queue
        // Adjust _currentQueueIndex
        if (isCurrentTrack)
        {
            // The playing track was removed — play the next one
            // After removal, the track at _currentQueueIndex is already the "next" one
            // unless we were at the end
            var activeQueue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
            if (_currentQueueIndex >= activeQueue.Count)
                _currentQueueIndex = activeQueue.Count - 1;

            if (_currentQueueIndex >= 0)
            {
                QueueChanged?.Invoke(this, EventArgs.Empty);
                PlayTrackDirectly(activeQueue[_currentQueueIndex]);
            }
            else
            {
                // Queue is now empty
                Stop();
                CurrentTrack = null;
                QueueChanged?.Invoke(this, EventArgs.Empty);
            }
        }
        else
        {
            // Recalculate index: if we removed something before the current, shift down
            if (removeIndex < _currentQueueIndex)
                _currentQueueIndex--;

            QueueChanged?.Invoke(this, EventArgs.Empty);
        }

        Logger.Info($"Removed from queue: {track.Title} - {track.Artist}");
    }

    /// <summary>
    /// Clears all tracks from the queue except the one that is currently playing.
    /// If no track is playing, the queue is cleared completely.
    /// </summary>
    public void ClearQueuePreservingCurrent()
    {
        SaveUndoState(QueueUndoActionKind.QueueCleared);
        if (CurrentTrack != null)
        {
            var current = CurrentTrack;
            _originalQueue.Clear();
            _originalQueue.Add(current);
            
            _shuffledQueue.Clear();
            if (_isShuffleEnabled)
            {
                _shuffledQueue.Add(current);
            }
            
            _currentQueueIndex = 0;
            Logger.Info("Cleared queue preserving current track");
        }
        else
        {
            _originalQueue.Clear();
            _shuffledQueue.Clear();
            _currentQueueIndex = -1;
            Logger.Info("Cleared queue completely (no current track)");
        }

        QueueChanged?.Invoke(this, EventArgs.Empty);
    }

    private void InitializePlayback(string filePath)
    {
        try
        {
            ISampleProvider sampleProvider;
            var readerSelection = AudioReaderFactory.CreateReader(filePath);
            WaveStream readerStream = readerSelection.Reader;
            Logger.Info("Decoder selected for {FilePath}: {FormatName} ({DecoderKind})",
                filePath,
                readerSelection.FormatName,
                readerSelection.DecoderKind);

            _audioStream = readerStream;
            sampleProvider = readerStream.ToSampleProvider();

            // Apply equalizer processing
            var equalized = new EqualizerSampleProvider(sampleProvider, _equalizerService);

            // Wrap with aggregator for FFT (after EQ so visualizer shows equalized output)
            _sampleAggregator = new SampleAggregator(equalized);
            _sampleAggregator.FftCalculated += OnFftCalculated;

            _waveOut = new WaveOutEvent();
            _waveOut.Init(_sampleAggregator);
            _waveOut.PlaybackStopped += WaveOut_PlaybackStopped;

            _smtcService.UpdatePlaybackStatus(true);
            
            // Refresh session to ensure AppVolumeService binds to the new audio stream
            _appVolumeService.RefreshSession();
            _appVolumeService.SetVolume(Volume);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, $"Failed to initialize playback for {filePath}");
            CleanupPlayback();
            throw; // Re-throw to be caught by the caller (like UpdateTrackMetadataAsync)
        }
    }

    private void WaveOut_PlaybackStopped(object? sender, StoppedEventArgs e)
    {
        if (e.Exception != null)
        {
            Logger.Error(e.Exception, "Playback stopped due to error");
            System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
            {
                IsPlaying = false;
                _positionTimer?.Stop();
                CleanupPlayback();
            });
            return;
        }

        // Check if track ended naturally — marshal to the UI thread so that
        // HandleTrackEnded (which modifies _currentQueueIndex and calls PlayNext)
        // is serialized with UI-thread button clicks (Next / Previous).
        // This eliminates the race condition that caused random songs to play.
        if (!_manualStop)
        {
            System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
            {
                // Re-check _manualStop on the UI thread: a button click may have
                // set it between the time the callback was queued and now.
                if (_manualStop) return;

                IsPlaying = false;
                _positionTimer?.Stop();
                TrackEnded?.Invoke(this, EventArgs.Empty);
                HandleTrackEnded();
            });
        }
        else
        {
            System.Windows.Application.Current.Dispatcher.BeginInvoke(() =>
            {
                IsPlaying = false;
                _positionTimer?.Stop();
            });
        }
    }

    private void HandleTrackEnded()
    {
        switch (_repeatMode)
        {
            case RepeatMode.One:
                // Repeat current track
                if (CurrentTrack != null)
                {
                    Seek(TimeSpan.Zero);
                    Play();
                }
                break;

            case RepeatMode.All:
                // Play next or restart queue
                if (!PlayNext())
                {
                    // End of queue, restart
                    _currentQueueIndex = -1;
                    PlayNext();
                }
                break;

            case RepeatMode.None:
            default:
                // Play next if available
                if (!PlayNext())
                {
                    // End of playback
                    CleanupPlayback();
                    CurrentTrack = null;
                }
                break;
        }
    }

    private TrackModel? GetCurrentTrackFromQueue()
    {
        var queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        if (_currentQueueIndex >= 0 && _currentQueueIndex < queue.Count)
        {
            return queue[_currentQueueIndex];
        }
        return null;
    }

    private void CreateShuffledQueue()
    {
        _shuffledQueue = new List<TrackModel>(_originalQueue);
        // Fisher-Yates shuffle
        int n = _shuffledQueue.Count;
        while (n > 1)
        {
            n--;
            int k = _random.Next(n + 1);
            (_shuffledQueue[k], _shuffledQueue[n]) = (_shuffledQueue[n], _shuffledQueue[k]);
        }

        // If we have a current track, move it to the very first position (index 0)
        // This ensures the current song stays playing but is now the start of the shuffled queue
        if (CurrentTrack != null)
        {
            int currentInShuffled = _shuffledQueue.FindIndex(t => t.FilePath == CurrentTrack.FilePath);
            if (currentInShuffled >= 0)
            {
                var track = _shuffledQueue[currentInShuffled];
                _shuffledQueue.RemoveAt(currentInShuffled);
                _shuffledQueue.Insert(0, track);
                _currentQueueIndex = 0;
            }
        }
    }

    private void AddToHistory(TrackModel track)
    {
        _history.Remove(track); // Remove if exists to avoid duplicates
        _history.Insert(0, track);
        if (_history.Count > MAX_HISTORY)
        {
            _history.RemoveAt(_history.Count - 1);
        }
    }

    /// <summary>
    /// Pause playback
    /// </summary>
    public void Pause()
    {
        if (_waveOut != null && _waveOut.PlaybackState == PlaybackState.Playing)
        {
            _waveOut.Pause();
            IsPlaying = false;
            ResetStallDetection();
            _positionTimer?.Stop();
            _smtcService.UpdateTimeline(CurrentPosition, TotalDuration);
            Logger.Debug("Playback paused");
        }
    }

    /// <summary>
    /// Resume playback
    /// </summary>
    public void Play()
    {
        if (_waveOut != null && _waveOut.PlaybackState == PlaybackState.Paused)
        {
            _manualStop = false;
            _waveOut.Play();
            IsPlaying = true;
            ResetStallDetection();
            _positionTimer?.Start();
            Logger.Debug("Playback resumed");
        }
        else if (CurrentTrack != null && _waveOut == null)
        {
            // Re-initialize if needed
            Play(CurrentTrack);
        }
    }

    /// <summary>
    /// Toggle play/pause
    /// </summary>
    public void TogglePlayPause()
    {
        if (IsPlaying)
        {
            Pause();
        }
        else
        {
            Play();
        }
    }

    /// <summary>
    /// Stop playback completely
    /// </summary>
    public void Stop()
    {
        StopInternal();
        CurrentTrack = null;
        _currentQueueIndex = -1;
        _smtcService.UpdatePlaybackStatus(false);
        Logger.Info("Playback stopped");
    }

    private void StopInternal()
    {
        IsPlaying = false;
        _positionTimer?.Stop();
        _lastFiredUpcomingTrackKey = ""; // Reset upcoming tracking key

        if (_waveOut != null)
        {
            try
            {
                _manualStop = true;
                // Unsubscribe BEFORE Stop() so the natural-end callback
                // cannot fire and race with the new track setup.
                _waveOut.PlaybackStopped -= WaveOut_PlaybackStopped;
                _waveOut.Stop();
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Error stopping waveOut");
            }
            finally
            {
                _waveOut?.Dispose();
                _waveOut = null;
            }
        }

        CleanupPlayback();
    }

    private void CleanupPlayback()
    {
        if (_sampleAggregator is not null)
        {
            _sampleAggregator.FftCalculated -= OnFftCalculated;
            _sampleAggregator = null;
        }

        if (_audioStream != null)
        {
            try
            {
                _audioStream.Dispose();
            }
            catch (Exception ex)
            {
                Logger.Warn(ex, "Error disposing audioStream");
            }
            finally
            {
                _audioStream = null;
            }
        }
    }

    private void OnFftCalculated(object? sender, float[] data) =>
        FftDataAvailable?.Invoke(this, data);

    /// <summary>
    /// Play next track in queue.
    /// Sets the index directly and uses PlayTrackDirectly to avoid index re-search.
    /// </summary>
    /// <returns>True if a next track was found and played</returns>
    public bool PlayNext()
    {
        var queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;

        if (queue.Count == 0)
        {
            return false;
        }

        int nextIndex = _currentQueueIndex + 1;

        if (nextIndex >= queue.Count)
        {
            if (_repeatMode == RepeatMode.All)
            {
                nextIndex = 0;
            }
            else
            {
                return false;
            }
        }

        _currentQueueIndex = nextIndex;
        var nextTrack = queue[_currentQueueIndex];

        if (nextTrack != null && File.Exists(nextTrack.FilePath))
        {
            Logger.Debug($"PlayNext: index {_currentQueueIndex} -> {nextTrack.Title}");
            PlayTrackDirectly(nextTrack);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Play previous track in queue.
    /// Sets the index directly and uses PlayTrackDirectly to avoid index re-search.
    /// </summary>
    /// <returns>True if a previous track was found and played</returns>
    public bool PlayPrevious()
    {
        // 1. If we are playing and more than 3 seconds have passed, just restart the song
        // This is a standard behavior in most music players.
        if (CurrentPosition > TimeSpan.FromSeconds(3))
        {
            Seek(TimeSpan.Zero);
            return true;
        }

        // 2. Follow the natural order of the queue
        var queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        if (queue.Count == 0) return false;

        int prevIndex = _currentQueueIndex - 1;

        if (prevIndex < 0)
        {
            if (_repeatMode == RepeatMode.All)
            {
                // Wrap around to the last track
                prevIndex = queue.Count - 1;
            }
            else
            {
                // Already at the beginning, just restart the first song
                Seek(TimeSpan.Zero);
                return true;
            }
        }

        _currentQueueIndex = prevIndex;
        var previousTrack = queue[_currentQueueIndex];

        if (previousTrack != null && File.Exists(previousTrack.FilePath))
        {
            Logger.Debug($"PlayPrevious: index {_currentQueueIndex} -> {previousTrack.Title}");
            PlayTrackDirectly(previousTrack);
            return true;
        }

        return false;
    }

    /// <summary>
    /// Seek to a specific position in the current track
    /// </summary>
    public void Seek(TimeSpan position)
    {
        if (_audioStream == null)
        {
            return;
        }

        lock (_seekLock)
        {
            bool resumePlayback = _waveOut?.PlaybackState == PlaybackState.Playing;
            TimeSpan normalizedPosition = NormalizeSeekPosition(position);

            try
            {
                if (resumePlayback)
                {
                    _waveOut?.Pause();
                }

                _audioStream.CurrentTime = normalizedPosition;
            }
            catch (ArgumentOutOfRangeException ex)
            {
                var fallbackPosition = GetFallbackSeekPosition(normalizedPosition);
                Logger.Warn(ex, "Seek failed at {RequestedPosition}; retrying at safer position {FallbackPosition}", normalizedPosition, fallbackPosition);
                _audioStream.CurrentTime = fallbackPosition;
            }
            finally
            {
                ResetStallDetection();
                OnPropertyChanged(nameof(CurrentPosition));

                if (_settingsService.Current.SystemMediaControlEnabled)
                {
                    _smtcService.UpdateTimeline(CurrentPosition, TotalDuration);
                }

                if (resumePlayback)
                {
                    _waveOut?.Play();
                }
            }
        }
    }

    private TimeSpan NormalizeSeekPosition(TimeSpan position)
    {
        if (_audioStream == null)
        {
            return TimeSpan.Zero;
        }

        TimeSpan duration = TotalDuration;
        if (duration <= TimeSpan.Zero)
        {
            return TimeSpan.Zero;
        }

        TimeSpan clampedPosition = position < TimeSpan.Zero
            ? TimeSpan.Zero
            : position > duration
                ? duration
                : position;

        TimeSpan safeEndMargin = GetSeekSafetyMargin();
        if (clampedPosition >= duration && safeEndMargin > TimeSpan.Zero)
        {
            return duration > safeEndMargin ? duration - safeEndMargin : TimeSpan.Zero;
        }

        return clampedPosition;
    }

    private TimeSpan GetFallbackSeekPosition(TimeSpan position)
    {
        TimeSpan fallbackStep = GetSeekSafetyMargin() + TimeSpan.FromMilliseconds(50);
        TimeSpan fallback = position - fallbackStep;
        return fallback > TimeSpan.Zero ? fallback : TimeSpan.Zero;
    }

    private TimeSpan GetSeekSafetyMargin()
    {
        if (_audioStream == null)
        {
            return TimeSpan.Zero;
        }

        int averageBytesPerSecond = Math.Max(1, _audioStream.WaveFormat.AverageBytesPerSecond);
        int blockAlign = Math.Max(1, _audioStream.WaveFormat.BlockAlign);
        double frameSeconds = (double)blockAlign / averageBytesPerSecond;
        return TimeSpan.FromSeconds(Math.Max(frameSeconds, 0.05d));
    }

    private void ResetStallDetection()
    {
        long streamPosition = _audioStream?.Position ?? 0;
        _lastPosition = streamPosition;
        _stallCount = 0;

        DateTime nowUtc = DateTime.UtcNow;
        _playbackActivatedUtc = nowUtc;
        _lastPlaybackProgressUtc = nowUtc;
    }

    /// <summary>
    /// Get tracks from current queue after current position
    /// </summary>
    public List<TrackModel> GetUpcomingTracks(int count = 10)
    {
        var queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        var result = new List<TrackModel>();

        for (int i = _currentQueueIndex + 1; i < queue.Count && result.Count < count; i++)
        {
            result.Add(queue[i]);
        }

        return result;
    }

    public void Dispose()
    {
        QueueChanged -= OnQueueChanged;
        _libraryManager.TrackMetadataUpdated -= OnTrackMetadataUpdated;
        _libraryManager.TrackLyricsUpdated -= OnTrackLyricsUpdated;
        _appVolumeService.VolumeChanged -= OnAppVolumeChanged;
        _smtcService.PlayRequested -= OnSmtcPlayRequested;
        _smtcService.PauseRequested -= OnSmtcPauseRequested;
        _smtcService.NextRequested -= OnSmtcNextRequested;
        _smtcService.PreviousRequested -= OnSmtcPreviousRequested;
        _smtcService.PositionChangeRequested -= OnSmtcPositionChangeRequested;
        _smtcService.ShuffleChangeRequested -= OnSmtcShuffleChangeRequested;
        _smtcService.RepeatModeChangeRequested -= OnSmtcRepeatModeChangeRequested;
        _saveVolumeCts?.Cancel();
        _saveVolumeCts?.Dispose();
        _positionTimer?.Stop();
        StopInternal();
        _positionTimer = null;
        GC.SuppressFinalize(this);
    }

    public TrackModel? GetNextTrackPreview()
    {
        var queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        if (queue.Count == 0)
        {
            return null;
        }

        if (_repeatMode == RepeatMode.One)
        {
            // For RepeatMode.One, we don't show next up by default to avoid announcing the same track
            return null;
        }

        int nextIndex = _currentQueueIndex + 1;
        if (nextIndex >= queue.Count)
        {
            if (_repeatMode == RepeatMode.All)
            {
                nextIndex = 0;
            }
            else
            {
                return null;
            }
        }

        if (nextIndex >= 0 && nextIndex < queue.Count)
        {
            return queue[nextIndex];
        }

        return null;
    }

    private void CheckUpcomingTrackDue()
    {
        if (!IsPlaying || _audioStream == null) return;

        var total = TotalDuration;
        var current = CurrentPosition;
        if (total.TotalSeconds <= 0) return;

        var remaining = total - current;
        if (remaining.TotalSeconds <= 3.0 && remaining.TotalSeconds > 0)
        {
            var currentTrack = CurrentTrack;
            var upcomingTrack = GetNextTrackPreview();
            if (currentTrack != null && upcomingTrack != null)
            {
                string triggerKey = $"{currentTrack.FilePath}|{upcomingTrack.FilePath}";
                if (_lastFiredUpcomingTrackKey != triggerKey)
                {
                    _lastFiredUpcomingTrackKey = triggerKey;
                    UpcomingTrackDue?.Invoke(this, new UpcomingTrackEventArgs(currentTrack, upcomingTrack, remaining));
                }
            }
        }
    }
}

public class UpcomingTrackEventArgs : EventArgs
{
    public TrackModel? CurrentTrack { get; }
    public TrackModel? UpcomingTrack { get; }
    public TimeSpan RemainingTime { get; }

    public UpcomingTrackEventArgs(TrackModel? currentTrack, TrackModel? upcomingTrack, TimeSpan remainingTime)
    {
        CurrentTrack = currentTrack;
        UpcomingTrack = upcomingTrack;
        RemainingTime = remainingTime;
    }
}
