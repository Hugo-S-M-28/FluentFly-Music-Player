using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Threading;
using CommunityToolkit.Mvvm.ComponentModel;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Services.Audio;
using NAudio.Wave;
using Windows.Media;
using Windows.Storage.Streams;

namespace FluentFlyoutWPF.Services;

#region Domain Enums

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

#endregion

public class MusicPlayerService : ObservableObject, IPlaybackService, IDisposable
{
    #region Service Dependencies, Internal State & Initialization Lifecycle

    private static readonly NLog.Logger Logger = NLog.LogManager.GetCurrentClassLogger();
    internal static DispatcherPriority PositionTimerPriority => DispatcherPriority.DataBind;

    private readonly ISettingsService _settingsService;
    private readonly ILibraryService _libraryManager;
    private readonly AppVolumeService _appVolumeService;
    private readonly AudioEffectsService _audioEffectsService;
    private readonly SmtcService _smtcService;
    private readonly IUiDispatcher _uiDispatcher;
    private readonly ILyricsContentService _lyricsContentService;
    private readonly AudioDeviceMonitor? _deviceMonitor;

    private readonly Func<IWavePlayer> _wavePlayerFactory;
    private readonly object _playbackLifecycleLock = new();
    private IWavePlayer? _waveOut;
    private WaveStream? _audioStream;
    private PitchSpeedSampleProvider? _pitchSpeedProvider;
    private MicroFadeSampleProvider? _microFadeProvider;
    private DitherSampleProvider? _ditherProvider;
    private TimeSpan _waveOutLatency = TimeSpan.Zero;
    private IWavePlayer? _pendingPlaybackErrorPlayer;
    private DispatcherTimer? _positionTimer;
    private readonly object _seekLock = new();
    private CancellationTokenSource? _saveVolumeCts;

    private readonly Random _random = new();
    private volatile bool _manualStop = false;

    // Gapless pre-buffering state
    private Task<AudioReaderFactory.ReaderSelection?>? _preloadedReaderTask;
    private string? _preloadedFilePath;
    private readonly object _preloadLock = new();

    // Lyrics
    private List<LyricLine> _currentLyrics = new();
    private LyricLine? _currentLyricLine;
    private int _currentLyricIndex = -1;
    private CancellationTokenSource? _loadLyricsCts;

    // Queue management
    private IReadOnlyList<TrackModel> _originalQueue = Array.Empty<TrackModel>();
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

    // Stall and progress tracking
    private long _lastPosition;
    private DateTime _playbackActivatedUtc = DateTime.MinValue;
    private DateTime _lastPlaybackProgressUtc = DateTime.MinValue;
    private DateTime _lastTimerTickUtc = DateTime.MinValue;
    private DateTime _lastSmtcUpdateUtc = DateTime.MinValue;
    private static readonly TimeSpan PlaybackStartupGracePeriod = TimeSpan.FromSeconds(3);
    private static readonly TimeSpan PlaybackStallThreshold = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan PositionTimerLagThreshold = TimeSpan.FromMilliseconds(1500);
    private static readonly TimeSpan SmtcTimelineThrottleInterval = TimeSpan.FromSeconds(1);

    private string _lastFiredUpcomingTrackKey = "";

    // Public Events
    public event EventHandler? TrackEnded;
    public event EventHandler? TrackChanged;
    public event EventHandler? QueueChanged;
    public event EventHandler<string>? PlaybackError;
    public event EventHandler<UpcomingTrackEventArgs>? UpcomingTrackDue;

    public MusicPlayerService(
        ISettingsService settingsService,
        ILibraryService libraryManager,
        AppVolumeService appVolumeService,
        AudioEffectsService audioEffectsService,
        SmtcService smtcService,
        IUiDispatcher uiDispatcher,
        ILyricsContentService lyricsContentService,
        Func<IWavePlayer>? wavePlayerFactory = null,
        AudioDeviceMonitor? deviceMonitor = null)
    {
        _settingsService = settingsService;
        _libraryManager = libraryManager;
        _appVolumeService = appVolumeService;
        _audioEffectsService = audioEffectsService;
        _smtcService = smtcService;
        _uiDispatcher = uiDispatcher;
        _lyricsContentService = lyricsContentService;
        _deviceMonitor = deviceMonitor;
        _wavePlayerFactory = wavePlayerFactory ?? CreateDefaultWavePlayer;
        _positionTimer = new DispatcherTimer(PositionTimerPriority)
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

        // Listen for real-time speed/pitch changes from AudioEffectsService
        _audioEffectsService.PropertyChanged += OnAudioEffectsServicePropertyChanged;

        // Monitor hardware audio endpoint changes for WASAPI
        if (_deviceMonitor != null)
        {
            _deviceMonitor.DefaultDeviceChanged += OnDefaultDeviceChanged;
        }
    }

    #endregion

    #region Playback State Properties & Observable Accessors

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
                OnPropertyChanged(nameof(CurrentTrack));
                _ = _smtcService.UpdateMetadataAsync(value, CurrentPosition, TotalDuration);
                _ = LoadLyricsAsync(value);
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
        get
        {
            if (_audioStream == null) return TimeSpan.Zero;
            var streamTime = _audioStream.CurrentTime;

            // Compensate for the audio pipeline latency:
            // 1. DSP (PitchSpeed) buffer lead time when processing is active.
            // 2. WaveOut driver buffer (pre-filled before first audible sample).
            TimeSpan totalLatency;
            if (_pitchSpeedProvider != null && _pitchSpeedProvider.IsProcessingActive)
            {
                totalLatency = _pitchSpeedProvider.LatencyOffset + _waveOutLatency;
            }
            else
            {
                totalLatency = _waveOutLatency;
            }

            if (totalLatency > TimeSpan.Zero)
            {
                return streamTime > totalLatency ? streamTime - totalLatency : TimeSpan.Zero;
            }
            return streamTime;
        }
        set
        {
            if (_audioStream != null)
            {
                _audioStream.CurrentTime = NormalizeSeekPosition(value);
                _pitchSpeedProvider?.Reset();
                UpdateCurrentLyricLine(CurrentPosition);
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
                        int idx = FindTrackIndexByPath(_originalQueue, CurrentTrack.FilePath);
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

    #endregion

    #region Playback Transport & Stream Control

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
        IReadOnlyList<TrackModel> activeQueue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        bool indexAlreadyCorrect = _currentQueueIndex >= 0 && 
                                 _currentQueueIndex < activeQueue.Count && 
                                 ReferenceEquals(activeQueue[_currentQueueIndex], track);

        if (!indexAlreadyCorrect)
        {
            // Use reference equality first, then fall back to FilePath
            _currentQueueIndex = FindTrackIndex(activeQueue, track);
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

        Stopwatch startupTimer = Stopwatch.StartNew();

        // Stop current playback
        StopInternal();
        long stopElapsedMilliseconds = startupTimer.ElapsedMilliseconds;

        try
        {
            CurrentTrack = track;
            long presentationElapsedMilliseconds = startupTimer.ElapsedMilliseconds;
            InitializePlayback(track.FilePath);
            long decoderElapsedMilliseconds = startupTimer.ElapsedMilliseconds;

            _manualStop = false;
            _waveOut?.Play();
            long audioStartedElapsedMilliseconds = startupTimer.ElapsedMilliseconds;
            IsPlaying = true;
            ResetStallDetection();
            _positionTimer?.Start();

            // The audio session is created by the output device. Refresh it only
            // after playback has started and never let session enumeration delay the
            // first audible buffer.
            _appVolumeService.RefreshSession();
            _appVolumeService.SetVolume(Volume);

            // Register the play in the canonical library item so the count is
            // persisted and album/artist aggregates update as one operation.
            _libraryManager.RecordPlayback(track);
            AddToHistory(track);

            Logger.Info($"Playing [{_currentQueueIndex}]: {track.Title} - {track.Artist}");
            Logger.Debug(
                "Playback startup timings for {FilePath}: stop={StopMs} ms, presentation={PresentationMs} ms, decoder={DecoderMs} ms, total={TotalMs} ms",
                track.FilePath,
                stopElapsedMilliseconds,
                presentationElapsedMilliseconds - stopElapsedMilliseconds,
                decoderElapsedMilliseconds - presentationElapsedMilliseconds,
                startupTimer.ElapsedMilliseconds);
            Logger.Debug(
                "Playback startup phases for {FilePath}: audioStart={AudioStartMs} ms, postStart={PostStartMs} ms",
                track.FilePath,
                audioStartedElapsedMilliseconds,
                startupTimer.ElapsedMilliseconds - audioStartedElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, $"Failed to play track: {track.FilePath}");
            _currentQueueIndex = -1; // Reset on failure
            ReleasePlaybackResources();
        }
    }

    /// <summary>
    /// Play a queue of tracks starting from a specific index
    /// </summary>
    public void PlayQueue(IReadOnlyList<TrackModel> tracks, int startIndex = 0)
    {
        if (tracks == null || tracks.Count == 0 || startIndex < 0 || startIndex >= tracks.Count)
        {
            Logger.Warn("Invalid queue or start index");
            return;
        }

        Stopwatch queueTimer = Stopwatch.StartNew();
        _originalQueue = tracks is List<TrackModel>
            ? tracks.ToArray()
            : tracks;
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
        Logger.Debug(
            "Playback queue prepared: count={QueueCount}, startIndex={StartIndex}, shuffle={ShuffleEnabled}, elapsed={ElapsedMs} ms",
            tracks.Count,
            startIndex,
            _isShuffleEnabled,
            queueTimer.ElapsedMilliseconds);

        if (trackToPlay != null)
        {
            PlayTrackDirectly(trackToPlay);
        }
    }

    /// <summary>
    /// Pause playback
    /// </summary>
    public void Pause()
    {
        if (_waveOut != null && _waveOut.PlaybackState == PlaybackState.Playing)
        {
            _microFadeProvider?.StartFadeOut();
            _waveOut.Pause();
            IsPlaying = false;
            ResetStallDetection();
            _positionTimer?.Stop();
            UpdateSmtcTimeline(DateTime.UtcNow, force: true);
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
            _microFadeProvider?.StartFadeIn();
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
        _manualStop = true;
        _lastFiredUpcomingTrackKey = ""; // Reset upcoming tracking key
        CancelAndDisposePreloadInternal();
        ReleasePlaybackResources();
    }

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
                CancelAndDisposePreloadInternal();
                _microFadeProvider?.StartFadeOut();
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
                _pitchSpeedProvider?.Reset();
                _microFadeProvider?.StartFadeIn();
                UpdateCurrentLyricLine(CurrentPosition);
                OnPropertyChanged(nameof(CurrentPosition));

                UpdateSmtcTimeline(DateTime.UtcNow, force: true);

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

    #endregion

    #region Audio Engine, Stream Decoders & DSP Sample Routing

    private void InitializePlayback(string filePath)
    {
        Stopwatch initializationTimer = Stopwatch.StartNew();
        try
        {
            AudioReaderFactory.ReaderSelection readerSelection;
            lock (_preloadLock)
            {
                if (_preloadedFilePath == filePath && _preloadedReaderTask != null)
                {
                    try
                    {
                        if (_preloadedReaderTask.Wait(500) && _preloadedReaderTask.Result != null)
                        {
                            readerSelection = _preloadedReaderTask.Result;
                            _preloadedReaderTask = null;
                            _preloadedFilePath = null;
                            Logger.Debug("Reused preloaded reader for {FilePath}", filePath);
                        }
                        else
                        {
                            CancelAndDisposePreloadInternal();
                            readerSelection = AudioReaderFactory.CreateReader(filePath);
                        }
                    }
                    catch
                    {
                        CancelAndDisposePreloadInternal();
                        readerSelection = AudioReaderFactory.CreateReader(filePath);
                    }
                }
                else
                {
                    CancelAndDisposePreloadInternal();
                    readerSelection = AudioReaderFactory.CreateReader(filePath);
                }
            }

            long readerElapsedMilliseconds = initializationTimer.ElapsedMilliseconds;
            WaveStream readerStream = readerSelection.Reader;
            Logger.Info("Decoder selected for {FilePath}: {FormatName} ({DecoderKind})",
                filePath,
                readerSelection.FormatName,
                readerSelection.DecoderKind);

            _audioStream = new LockFreePositionWaveStream(readerStream);
            ISampleProvider sampleProvider = _audioStream.ToSampleProvider();

            // Apply speed and pitch processing (bypass path when speed=1.0 and pitch=0)
            _pitchSpeedProvider = new PitchSpeedSampleProvider(sampleProvider)
            {
                Speed = _audioEffectsService.PlaybackSpeed,
                PitchSemitones = _audioEffectsService.PitchSemitones
            };
            AdjustPositionTimerInterval();

            // Apply equalizer processing (64-bit double precision Direct Form II Transposed)
            var equalized = new AudioEffectsEqualizerSampleProvider(_pitchSpeedProvider, _audioEffectsService);

            // Apply True-Peak dynamic limiter (4x oversampled peak detection, -0.1 dBFS ceiling with 64-bit precision)
            var limited = new TruePeakLimiterSampleProvider(equalized, ceilingDb: -0.1f);

            // Apply zero-crossing Micro-Fade anti-pop protection (3-5 ms S-curve)
            _microFadeProvider = new MicroFadeSampleProvider(limited, fadeDurationMs: 4.0f);

            // Apply TPDF Dithering for 24-bit high-resolution output
            _ditherProvider = new DitherSampleProvider(_microFadeProvider, targetBitDepth: 24);

            _waveOut = _wavePlayerFactory();
            _waveOut.Init(_ditherProvider);
            // Capture the WaveOut driver buffer latency so CurrentPosition can compensate.
            // WaveOut BufferMilliseconds * NumberOfBuffers is the pre-filled buffer time.
            // This offset is constant per session — once Play() starts, the driver always
            // stays this many milliseconds ahead of what is audible.
#pragma warning disable CS0618
            _waveOutLatency = _waveOut is NAudio.Wave.WaveOut wo
                ? TimeSpan.FromMilliseconds(wo.BufferMilliseconds * wo.NumberOfBuffers)
                : (_waveOut is NAudio.Wave.WasapiOut
                    ? TimeSpan.FromMilliseconds(100)
                    : TimeSpan.Zero);
            long waveOutInitElapsedMilliseconds = initializationTimer.ElapsedMilliseconds;
            _waveOut.PlaybackStopped += WaveOut_PlaybackStopped;

            Logger.Debug(
                "Playback initialization phases for {FilePath}: reader={ReaderMs} ms, waveOutInit={WaveOutInitMs} ms, total={TotalMs} ms",
                filePath,
                readerElapsedMilliseconds,
                waveOutInitElapsedMilliseconds - readerElapsedMilliseconds,
                initializationTimer.ElapsedMilliseconds);
        }
        catch (Exception ex)
        {
            Logger.Error(ex, $"Failed to initialize playback for {filePath}");
            ReleasePlaybackResources();
            throw; // Re-throw to be caught by the caller (like UpdateTrackMetadataAsync)
        }
    }

    private IWavePlayer CreateDefaultWavePlayer()
    {
        var driver = _settingsService.Current.AudioOutputDriver;
        try
        {
            switch (driver)
            {
                case AudioOutputDriverKind.WasapiExclusive:
                    try
                    {
                        var mmDevice = _deviceMonitor?.GetDefaultRenderDevice();
                        if (mmDevice != null)
                        {
                            Logger.Info("Initializing WASAPI Exclusive bit-perfect output player for {Device}", mmDevice.FriendlyName);
                            return new NAudio.Wave.WasapiOut(mmDevice, NAudio.CoreAudioApi.AudioClientShareMode.Exclusive, false, 100);
                        }
                        Logger.Info("Initializing WASAPI Exclusive default bit-perfect output player");
                        return new NAudio.Wave.WasapiOut(NAudio.CoreAudioApi.AudioClientShareMode.Exclusive, 100);
                    }
                    catch (Exception ex)
                    {
                        Logger.Warn(ex, "WASAPI Exclusive mode unavailable (busy or unsupported format); falling back to WASAPI Shared");
                        return new NAudio.Wave.WasapiOut(NAudio.CoreAudioApi.AudioClientShareMode.Shared, 100);
                    }

                case AudioOutputDriverKind.WasapiShared:
                    Logger.Info("Initializing WASAPI Shared output player");
                    return new NAudio.Wave.WasapiOut(NAudio.CoreAudioApi.AudioClientShareMode.Shared, 100);

                case AudioOutputDriverKind.StandardWaveOut:
                default:
                    return new WaveOut();
            }
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to initialize requested audio player {Driver}; falling back to standard WaveOut", driver);
            return new WaveOut();
        }
    }
#pragma warning restore CS0618

    private void OnDefaultDeviceChanged(object? sender, NAudio.CoreAudioApi.DefaultDeviceChangedEventArgs e)
    {
        Logger.Info("Default audio endpoint changed: {DeviceId}", e.DeviceId);
        if (IsPlaying && _settingsService.Current.AudioOutputDriver != AudioOutputDriverKind.StandardWaveOut)
        {
            _ = _uiDispatcher.InvokeAsync(() =>
            {
                if (IsPlaying && CurrentTrack != null)
                {
                    var pos = CurrentPosition;
                    PlayTrackDirectly(CurrentTrack);
                    Seek(pos);
                }
            });
        }
    }

    private void ReleasePlaybackResources()
    {
        lock (_playbackLifecycleLock)
        {
            _pendingPlaybackErrorPlayer = null;
            _positionTimer?.Stop();
            IsPlaying = false;

            IWavePlayer? waveOut = _waveOut;
            WaveStream? audioStream = _audioStream;
            _waveOut = null;
            _audioStream = null;
            _pitchSpeedProvider = null;
            _microFadeProvider = null;
            _ditherProvider = null;
            _waveOutLatency = TimeSpan.Zero;

            if (waveOut is not null)
            {
                try
                {
                    waveOut.PlaybackStopped -= WaveOut_PlaybackStopped;
                    waveOut.Stop();
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Error stopping waveOut player");
                }

                try
                {
                    waveOut.Dispose();
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Error disposing waveOut player");
                }
            }

            if (audioStream is not null)
            {
                try
                {
                    audioStream.Dispose();
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Error disposing audioStream");
                }
            }
        }
    }

    private void WaveOut_PlaybackStopped(object? sender, StoppedEventArgs e)
    {
        var callbackPlayer = sender as IWavePlayer;
        lock (_playbackLifecycleLock)
        {
            // A driver may deliver a late callback after the player was stopped
            // and a different track was already initialized. Never let that
            // callback tear down the new playback session.
            if (callbackPlayer is not null && !ReferenceEquals(_waveOut, callbackPlayer))
            {
                Logger.Debug("Ignoring stale PlaybackStopped callback from an obsolete player.");
                return;
            }

            if (e.Exception is not null)
            {
                // Some drivers can report the same failure more than once
                // before the dispatcher processes the first notification.
                if (ReferenceEquals(_pendingPlaybackErrorPlayer, callbackPlayer))
                {
                    return;
                }

                _pendingPlaybackErrorPlayer = callbackPlayer;
            }
        }

        if (e.Exception != null)
        {
            Logger.Error(e.Exception, "Playback stopped due to error for track {TrackTitle} ({FilePath})",
                CurrentTrack?.Title, CurrentTrack?.FilePath);
            var playbackException = e.Exception;
            _ = _uiDispatcher.InvokeAsync(() =>
            {
                lock (_playbackLifecycleLock)
                {
                    if (callbackPlayer is not null && !ReferenceEquals(_waveOut, callbackPlayer))
                    {
                        if (ReferenceEquals(_pendingPlaybackErrorPlayer, callbackPlayer))
                        {
                            _pendingPlaybackErrorPlayer = null;
                        }

                        return;
                    }

                    _pendingPlaybackErrorPlayer = null;
                }

                ReleasePlaybackResources();
                PlaybackError?.Invoke(this, playbackException.Message);
            });
            return;
        }

        if (!_manualStop)
        {
            _ = _uiDispatcher.InvokeAsync(() =>
            {
                lock (_playbackLifecycleLock)
                {
                    if (callbackPlayer is not null && !ReferenceEquals(_waveOut, callbackPlayer))
                    {
                        return;
                    }
                }

                if (_manualStop) return;

                ReleasePlaybackResources();
                TrackEnded?.Invoke(this, EventArgs.Empty);
                HandleTrackEnded();
            });
        }
        else
        {
            _manualStop = false;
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
                    ReleasePlaybackResources();
                    CurrentTrack = null;
                }
                break;
        }
    }

    #endregion

    #region High-Precision Position Tracking & Clock Dispatcher

    private void PositionTimer_Tick(object? sender, EventArgs e)
    {
        var stream = _audioStream;
        if (IsPlaying && stream != null)
        {
            var nowUtc = DateTime.UtcNow;
            var currentPosition = CurrentPosition;

            // A delayed DispatcherTimer tick means the UI was not observing
            // playback during that interval. Do not count that UI delay as a
            // decoder stall when the dispatcher starts responding again.
            if (IsPositionTimerDelayed(_lastTimerTickUtc, nowUtc))
            {
                _lastPlaybackProgressUtc = nowUtc;
            }
            _lastTimerTickUtc = nowUtc;

            // Keep the lyric selection current before publishing the position.
            // The DataBind-priority timer is intentionally above WPF rendering:
            // Alchemy performs synchronous drawing work on CompositionTarget.Rendering.
            UpdateCurrentLyricLine(currentPosition);
            OnPropertyChanged(nameof(CurrentPosition));

            // Update SMTC Timeline occasionally (throttled to 1Hz to reduce UI thread CPU overhead).
            UpdateSmtcTimeline(nowUtc, force: false);

            // Check if upcoming track is due (anticipation flyout)
            CheckUpcomingTrackDue();

            // Stall detection should tolerate decoder startup/buffering and UI thread lag, and only
            // treat a lack of forward progress as an error after a real timeout.
            // When the stream has reached the end of the file (stream.Position >= stream.Length),
            // forward progress stops naturally while output buffers drain; this must NOT trigger stall detection.
            bool isEndOfStream = stream.Length > 0 && stream.Position >= stream.Length;
            if (stream.Position == _lastPosition && IsPlaying && !isEndOfStream)
            {
                bool startupGraceElapsed = _playbackActivatedUtc != DateTime.MinValue &&
                    nowUtc - _playbackActivatedUtc >= PlaybackStartupGracePeriod;
                bool progressTimedOut = _lastPlaybackProgressUtc != DateTime.MinValue &&
                    nowUtc - _lastPlaybackProgressUtc >= PlaybackStallThreshold;

                if (startupGraceElapsed && progressTimedOut)
                {
                    Logger.Warn("Playback stall detected after {StallDuration} without progress", nowUtc - _lastPlaybackProgressUtc);
                    PlaybackError?.Invoke(this, "Playback stall detected. The audio file might be corrupted or format is unsupported.");
                    Stop();
                }
            }
            else
            {
                _lastPosition = stream.Position;
                _lastPlaybackProgressUtc = nowUtc;
            }
        }
    }

    internal static bool IsPositionTimerDelayed(DateTime previousTickUtc, DateTime nowUtc) =>
        previousTickUtc != DateTime.MinValue && nowUtc - previousTickUtc > PositionTimerLagThreshold;

    private void ResetStallDetection()
    {
        long streamPosition = _audioStream?.Position ?? 0;
        _lastPosition = streamPosition;

        DateTime nowUtc = DateTime.UtcNow;
        _playbackActivatedUtc = nowUtc;
        _lastPlaybackProgressUtc = nowUtc;
        _lastTimerTickUtc = DateTime.MinValue;
    }

    private void AdjustPositionTimerInterval()
    {
        if (_positionTimer is null) return;
        float speed = _pitchSpeedProvider?.Speed ?? 1.0f;
        float effectiveRatio = Math.Clamp(speed, 0.1f, 8.0f);

        int ms = (int)Math.Clamp(100.0 / Math.Max(1.0, effectiveRatio), 25.0, 100.0);
        _positionTimer.Interval = TimeSpan.FromMilliseconds(ms);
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
                // Trigger asynchronous background pre-buffering for Gapless playback
                PreloadNextTrackForGapless(upcomingTrack);

                string triggerKey = $"{currentTrack.FilePath}|{upcomingTrack.FilePath}";
                if (_lastFiredUpcomingTrackKey != triggerKey)
                {
                    _lastFiredUpcomingTrackKey = triggerKey;
                    UpcomingTrackDue?.Invoke(this, new UpcomingTrackEventArgs(currentTrack, upcomingTrack, remaining));
                }
            }
        }
    }

    private void PreloadNextTrackForGapless(TrackModel? nextTrack)
    {
        if (!_settingsService.Current.GaplessPlaybackEnabled || nextTrack == null || string.IsNullOrEmpty(nextTrack.FilePath))
        {
            return;
        }

        lock (_preloadLock)
        {
            if (_preloadedFilePath == nextTrack.FilePath && _preloadedReaderTask != null)
            {
                return; // Already preloaded or preloading
            }

            CancelAndDisposePreloadInternal();

            string path = nextTrack.FilePath;
            _preloadedFilePath = path;
            _preloadedReaderTask = Task.Run(() =>
            {
                try
                {
                    if (!File.Exists(path)) return null;
                    return AudioReaderFactory.CreateReader(path);
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Gapless pre-buffering decoder failed for {FilePath}", path);
                    return null;
                }
            });
        }
    }

    private void CancelAndDisposePreloadInternal()
    {
        lock (_preloadLock)
        {
            var task = _preloadedReaderTask;
            _preloadedReaderTask = null;
            _preloadedFilePath = null;

            if (task != null && task.IsCompletedSuccessfully && task.Result != null)
            {
                try
                {
                    task.Result.Reader.Dispose();
                }
                catch (Exception ex)
                {
                    Logger.Warn(ex, "Error disposing unused preloaded reader");
                }
            }
        }
    }

    #endregion

    #region Queue Lifecycle, Shuffle Engine & Dynamic Order

    public IReadOnlyList<TrackModel> CurrentQueue => _isShuffleEnabled ? _shuffledQueue : _originalQueue;
    public int CurrentQueueIndex => _currentQueueIndex;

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
            PlayQueue([track], 0);
            return;
        }

        GetMutableOriginalQueue().Add(track);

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

        IReadOnlyList<TrackModel> queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        int removeIndex = FindTrackIndex(queue, track);
        if (removeIndex < 0) return;

        TrackModel queuedTrack = queue[removeIndex];
        bool isCurrentTrack = removeIndex == _currentQueueIndex;

        // Remove from both queues
        List<TrackModel> originalQueue = GetMutableOriginalQueue();
        int originalRemoveIndex = FindTrackIndex(originalQueue, queuedTrack);
        if (originalRemoveIndex >= 0)
        {
            originalQueue.RemoveAt(originalRemoveIndex);
        }
        if (_isShuffleEnabled)
            _shuffledQueue.Remove(queuedTrack);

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
            List<TrackModel> originalQueue = GetMutableOriginalQueue();
            originalQueue.Clear();
            originalQueue.Add(current);
            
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
            GetMutableOriginalQueue().Clear();
            _shuffledQueue.Clear();
            _currentQueueIndex = -1;
            Logger.Info("Cleared queue completely (no current track)");
        }

        QueueChanged?.Invoke(this, EventArgs.Empty);
    }

    /// <summary>
    /// Move a track from one position to another in the active queue.
    /// Adjusts the current playback index so the playing track is not disrupted.
    /// </summary>
    public void MoveTrack(int oldIndex, int newIndex)
    {
        IReadOnlyList<TrackModel> currentQueue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;

        if (oldIndex < 0 || oldIndex >= currentQueue.Count || newIndex < 0 || newIndex >= currentQueue.Count || oldIndex == newIndex)
            return;

        List<TrackModel> queue = GetMutableActiveQueue();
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

    public void MoveTracks(IReadOnlyList<int> oldIndices, int newIndex)
    {
        if (oldIndices == null || oldIndices.Count == 0) return;

        IReadOnlyList<TrackModel> currentQueue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
        var sortedOldIndices = oldIndices.Distinct().Where(idx => idx >= 0 && idx < currentQueue.Count).OrderBy(idx => idx).ToList();
        if (sortedOldIndices.Count == 0) return;

        List<TrackModel> queue = GetMutableActiveQueue();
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

    private List<TrackModel> GetMutableOriginalQueue()
    {
        if (_originalQueue is List<TrackModel> mutableQueue)
        {
            return mutableQueue;
        }

        mutableQueue = new List<TrackModel>(_originalQueue);
        _originalQueue = mutableQueue;
        return mutableQueue;
    }

    private List<TrackModel> GetMutableActiveQueue()
        => _isShuffleEnabled ? _shuffledQueue : GetMutableOriginalQueue();

    private static int FindTrackIndex(
        IReadOnlyList<TrackModel> tracks,
        TrackModel track)
    {
        for (int index = 0; index < tracks.Count; index++)
        {
            if (ReferenceEquals(tracks[index], track))
            {
                return index;
            }
        }

        return FindTrackIndexByPath(tracks, track.FilePath);
    }

    private static int FindTrackIndexByPath(
        IReadOnlyList<TrackModel> tracks,
        string filePath)
    {
        for (int index = 0; index < tracks.Count; index++)
        {
            if (string.Equals(
                    tracks[index].FilePath,
                    filePath,
                    StringComparison.OrdinalIgnoreCase))
            {
                return index;
            }
        }

        return -1;
    }

    private void OnQueueChanged(object? sender, EventArgs e)
    {
        _lastFiredUpcomingTrackKey = "";
        CancelAndDisposePreloadInternal();
    }

    #endregion

    #region Queue Mutation Undo & Redo History

    public bool CanUndo => _canUndo;
    public QueueUndoActionKind UndoActionKind => _undoActionKind;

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

        IReadOnlyList<TrackModel> queue = _isShuffleEnabled ? _shuffledQueue : _originalQueue;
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

    #endregion

    #region Playlist & Queue File Storage (Load & Save)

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

    #endregion

    #region Real-Time Lyrics Synchronization & Provider Integration

    public int CurrentLyricIndex => _currentLyricIndex;

    public LyricLine? CurrentLyricLine
    {
        get => _currentLyricLine;
        private set
        {
            if (!ReferenceEquals(_currentLyricLine, value))
            {
                _currentLyricLine = value;
                OnPropertyChanged(nameof(CurrentLyricLine));
            }
        }
    }

    public List<LyricLine> CurrentLyrics => _currentLyrics;

    private Task LoadLyricsAsync(TrackModel? track)
    {
        if (_loadLyricsCts != null)
        {
            try { _loadLyricsCts.Cancel(); } catch { }
            _loadLyricsCts.Dispose();
            _loadLyricsCts = null;
        }

        _currentLyricIndex = -1;
        _currentLyricLine = null;
        _currentLyrics = new List<LyricLine>();
        OnPropertyChanged(nameof(CurrentLyrics));
        OnPropertyChanged(nameof(CurrentLyricIndex));
        OnPropertyChanged(nameof(CurrentLyricLine));
        if (track == null) return Task.CompletedTask;

        _loadLyricsCts = new CancellationTokenSource();
        var token = _loadLyricsCts.Token;

        return FetchAndParseLyricsAsync(track, token);
    }

    private async Task FetchAndParseLyricsAsync(TrackModel track, CancellationToken token)
    {
        try
        {
            List<LyricLine> parsedLyrics = await Task.Run(() =>
            {
                if (token.IsCancellationRequested) return new List<LyricLine>();

                var lrcPath = _lyricsContentService.FindLrcFile(track.FilePath);
                List<LyricLine> lyrics = new();

                if (lrcPath != null)
                {
                    lyrics = _lyricsContentService.ParseLrc(lrcPath);
                }

                if (lyrics.Count == 0)
                {
                    string lyricsText = _lyricsContentService.LoadText(track);
                    if (token.IsCancellationRequested) return new List<LyricLine>();

                    lyrics = _lyricsContentService.ParseLrcText(lyricsText);
                    if (lyrics.Count == 0 && !string.IsNullOrWhiteSpace(lyricsText))
                    {
                        lyrics.Add(new LyricLine { Time = TimeSpan.Zero, Text = lyricsText });
                    }
                }

                return lyrics;
            }, token);

            if (token.IsCancellationRequested) return;

            await _uiDispatcher.InvokeAsync(() =>
            {
                if (token.IsCancellationRequested || CurrentTrack?.FilePath != track.FilePath) return;

                _currentLyrics = parsedLyrics;
                UpdateCurrentLyricLine(CurrentPosition);
                OnPropertyChanged(nameof(CurrentLyrics));
                OnPropertyChanged(nameof(CurrentLyricIndex));
                OnPropertyChanged(nameof(CurrentLyricLine));
            });
        }
        catch (OperationCanceledException)
        {
        }
        catch (Exception ex)
        {
            Logger.Warn(ex, "Failed to load lyrics asynchronously for {FilePath}", track.FilePath);
        }
    }

    private void UpdateCurrentLyricLine(TimeSpan currentPosition)
    {
        if (_currentLyrics.Count == 0)
        {
            if (_currentLyricIndex != -1)
            {
                _currentLyricIndex = -1;
                CurrentLyricLine = null;
                OnPropertyChanged(nameof(CurrentLyricIndex));
            }
            return;
        }

        int newIndex = LyricsTimelineModel.ResolveActiveLineIndex(
            _currentLyrics,
            currentPosition);

        if (newIndex != _currentLyricIndex)
        {
            _currentLyricIndex = newIndex;
            CurrentLyricLine = (newIndex >= 0 && newIndex < _currentLyrics.Count)
                ? _currentLyrics[newIndex]
                : null;
            OnPropertyChanged(nameof(CurrentLyricIndex));
        }
    }

    #endregion

    #region Windows SMTC & System Media Transport Integration

    private void OnSmtcPlayRequested(object? sender, EventArgs e) =>
        _uiDispatcher.Invoke(Play);

    private void OnSmtcPauseRequested(object? sender, EventArgs e) =>
        _uiDispatcher.Invoke(Pause);

    private void OnSmtcNextRequested(object? sender, EventArgs e) =>
        _uiDispatcher.Invoke(() => PlayNext());

    private void OnSmtcPreviousRequested(object? sender, EventArgs e) =>
        _uiDispatcher.Invoke(() => PlayPrevious());

    private void OnSmtcPositionChangeRequested(object? sender, TimeSpan position) =>
        _uiDispatcher.Invoke(() => Seek(position));

    private void OnSmtcShuffleChangeRequested(object? sender, bool shuffle) =>
        _uiDispatcher.Invoke(() => IsShuffleEnabled = shuffle);

    private void OnSmtcRepeatModeChangeRequested(
        object? sender,
        MediaPlaybackAutoRepeatMode mode) =>
        _uiDispatcher.Invoke(() =>
        {
            RepeatMode = mode switch
            {
                MediaPlaybackAutoRepeatMode.Track => RepeatMode.One,
                MediaPlaybackAutoRepeatMode.List => RepeatMode.All,
                _ => RepeatMode.None
            };
        });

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

    private void UpdateSmtcTimeline(DateTime nowUtc, bool force)
    {
        if (!_settingsService.Current.SystemMediaControlEnabled ||
            !ShouldUpdateSmtcTimeline(_lastSmtcUpdateUtc, nowUtc, force))
        {
            return;
        }

        _lastSmtcUpdateUtc = nowUtc;
        _smtcService.UpdateTimeline(CurrentPosition, TotalDuration);
    }

    internal static bool ShouldUpdateSmtcTimeline(
        DateTime lastUpdateUtc,
        DateTime nowUtc,
        bool force) =>
        force || lastUpdateUtc == DateTime.MinValue || nowUtc - lastUpdateUtc >= SmtcTimelineThrottleInterval;

    #endregion

    #region External Volume & Audio Effects Synchronization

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
            _ = LoadLyricsAsync(track);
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

    private void OnAudioEffectsServicePropertyChanged(object? sender, System.ComponentModel.PropertyChangedEventArgs e)
    {
        if (_pitchSpeedProvider is null) return;

        if (e.PropertyName == nameof(AudioEffectsService.PlaybackSpeed))
        {
            _pitchSpeedProvider.Speed = _audioEffectsService.PlaybackSpeed;
            AdjustPositionTimerInterval();
            UpdateCurrentLyricLine(CurrentPosition);
            OnPropertyChanged(nameof(CurrentPosition));
        }
        else if (e.PropertyName == nameof(AudioEffectsService.PitchSemitones))
        {
            _pitchSpeedProvider.PitchSemitones = _audioEffectsService.PitchSemitones;
            AdjustPositionTimerInterval();
            UpdateCurrentLyricLine(CurrentPosition);
            OnPropertyChanged(nameof(CurrentPosition));
        }
    }

    #endregion

    #region State Persistence & Volume Settings Synchronization

    private void QueueVolumeSettingsSave(int delayMilliseconds = 250)
    {
        if (_saveVolumeCts != null)
        {
            try { _saveVolumeCts.Cancel(); } catch { }
            _saveVolumeCts.Dispose();
            _saveVolumeCts = null;
        }

        _saveVolumeCts = new CancellationTokenSource();
        var token = _saveVolumeCts.Token;

        _ = Task.Run(async () =>
        {
            try
            {
                await Task.Delay(delayMilliseconds);
                if (!token.IsCancellationRequested)
                {
                    await _settingsService.SaveAsync();
                }
            }
            catch (OperationCanceledException)
            {
            }
            catch (Exception ex)
            {
                Logger.Error(ex, "Failed to save debounced volume setting");
            }
        });
    }

    #endregion

    #region Playback History Stack

    private void AddToHistory(TrackModel track)
    {
        _history.Remove(track); // Remove if exists to avoid duplicates
        _history.Insert(0, track);
        if (_history.Count > MAX_HISTORY)
        {
            _history.RemoveAt(_history.Count - 1);
        }
    }

    #endregion

    #region Resource Cleanup & Deterministic Stream Teardown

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
        _audioEffectsService.PropertyChanged -= OnAudioEffectsServicePropertyChanged;
        if (_positionTimer != null)
        {
            _positionTimer.Tick -= PositionTimer_Tick;
            _positionTimer.Stop();
            _positionTimer = null;
        }
        if (_saveVolumeCts != null)
        {
            try { _saveVolumeCts.Cancel(); } catch { }
            _saveVolumeCts.Dispose();
            _saveVolumeCts = null;
        }

        if (_loadLyricsCts != null)
        {
            try { _loadLyricsCts.Cancel(); } catch { }
            _loadLyricsCts.Dispose();
            _loadLyricsCts = null;
        }

        if (_deviceMonitor != null)
        {
            _deviceMonitor.DefaultDeviceChanged -= OnDefaultDeviceChanged;
        }

        StopInternal();
        GC.SuppressFinalize(this);
    }

    #endregion
}

#region Supporting Event Arguments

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

#endregion
