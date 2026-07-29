using FluentFlyout.Windows;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Windows;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Messaging;

namespace FluentFlyoutWPF.ViewModels;

internal static class DesignTimeViewModelFactory
{
    private static readonly IFileDialogService FileDialog = new DesignTimeFileDialogService();
    private static readonly IDialogService Dialog = new DesignTimeDialogService();
    private static readonly ISystemShellService Shell = new DesignTimeSystemShellService();
    private static readonly IAppShellService AppShell = new DesignTimeAppShellService();
    private static readonly IWindowManager WindowManager = new DesignTimeWindowManager();
    private static readonly IWindowService WindowService = new WindowService(WindowManager);
    private static readonly IMonitorService MonitorService = new MonitorService();
    private static readonly ILibraryService LibraryService = new DesignTimeLibraryService();
    private static readonly IPlaybackService PlaybackService = new DesignTimePlaybackService();
    private static readonly IExternalMediaService ExternalMediaService = new DesignTimeExternalMediaService();
    private static readonly ISettingsService SettingsService = new DesignTimeSettingsService();
    private static readonly IPlaybackSourceResolver PlaybackSourceResolver = new PlaybackSourceResolverService(SettingsService, PlaybackService, ExternalMediaService);

    public static SettingsWindowViewModel CreateSettingsShellViewModel()
    {
        return new SettingsWindowViewModel(
            FileDialog,
            Dialog,
            Shell,
            AppShell,
            WindowManager,
            MonitorService,
            SettingsService,
            new StrongReferenceMessenger());
    }

    public static LibraryPageViewModel CreateLibraryViewModel()
    {
        return new LibraryPageViewModel(
            new LibraryPageModel(),
            LibraryService,
            PlaybackService,
            WindowService,
            Shell,
            FileDialog,
            Dialog,
            CreatePlaylistViewModel(),
            SettingsService);
    }

    public static PlaylistControlViewModel CreatePlaylistViewModel()
    {
        return new PlaylistControlViewModel(
            new PlaylistControlModel(),
            PlaybackService,
            LibraryService,
            FileDialog,
            Dialog,
            Shell,
            WindowService,
            SettingsService);
    }

    public static NowPlayingViewModel CreateNowPlayingViewModel()
    {
        return new NowPlayingViewModel(
            Dialog,
            PlaybackService,
            ExternalMediaService,
            SettingsService,
            LibraryService,
            WindowService,
            PlaybackSourceResolver,
            new StrongReferenceMessenger());
    }

    private sealed class DesignTimeDialogService : IDialogService
    {
        public Task ShowErrorAsync(string title, string message) => Task.CompletedTask;
        public Task ShowMessageAsync(string title, string message) => Task.CompletedTask;
        public Task<bool> ShowConfirmAsync(string title, string message) => Task.FromResult(false);
    }

    private sealed class DesignTimeLibraryService : ILibraryService
    {
        public IReadOnlyList<TrackModel> Tracks { get; } = [];
        public IReadOnlyList<LibraryAlbum> Albums { get; } = [];
        public IReadOnlyList<LibraryArtist> Artists { get; } = [];
        public event EventHandler<TrackModel>? TrackMetadataUpdated
        {
            add { }
            remove { }
        }
        public Task InitializeAsync() => Task.CompletedTask;
        public Task ScanLibraryAsync() => Task.CompletedTask;
        public BitmapImage? GetAlbumArt(TrackModel track, int size) => null;
    }

    private sealed class DesignTimePlaybackService : IPlaybackService
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged
        {
            add { }
            remove { }
        }
        public event EventHandler? QueueChanged { add { } remove { } }
        public event EventHandler? TrackChanged { add { } remove { } }
        public event EventHandler<UpcomingTrackEventArgs>? UpcomingTrackDue { add { } remove { } }
        public event EventHandler<string>? PlaybackError { add { } remove { } }
        public IReadOnlyList<TrackModel> CurrentQueue => [];
        public TrackModel? CurrentTrack => null;
        public int CurrentQueueIndex => -1;
        public bool CanUndo => false;
        public QueueUndoActionKind UndoActionKind => QueueUndoActionKind.None;
        public bool IsShuffleEnabled { get; set; }
        public bool IsPlaying { get; set; }
        public TimeSpan CurrentPosition { get; set; }
        public TimeSpan TotalDuration => TimeSpan.Zero;
        public float Volume { get; set; } = 1;
        public RepeatMode RepeatMode { get; set; }
        public bool CanGoNext => false;
        public bool CanGoPrevious => false;
        public LyricLine? CurrentLyricLine => null;
        public List<LyricLine> CurrentLyrics => [];
        public void AddToQueue(TrackModel track) { }
        public void ClearQueuePreservingCurrent() { }
        public Task ImportQueueAsync(string filePath) => Task.CompletedTask;
        public void ExportQueue(string filePath) { }
        public void MoveTrack(int oldIndex, int newIndex) { }
        public void MoveTracks(IReadOnlyList<int> oldIndices, int newIndex) { }
        public void Play(TrackModel track) { }
        public void PlayAtIndex(int index) { }
        public void PlayQueue(IReadOnlyList<TrackModel> tracks, int startIndex) { }
        public void PlaySingle(TrackModel track, IReadOnlyList<TrackModel> visibleTracks) { }
        public void RemoveFromQueue(TrackModel track) { }
        public void Undo() { }
        public void Play() { }
        public void Pause() { }
        public void Stop() { }
        public bool PlayNext() => false;
        public bool PlayPrevious() => false;
        public void TogglePlayPause() { }
        public void Seek(TimeSpan position) => CurrentPosition = position;
    }

    private sealed class DesignTimeFileDialogService : IFileDialogService
    {
        public string? OpenFile(string title, string filter) => null;
        public string? SaveFile(string title, string filter, string defaultFileName = "") => null;
    }

    private sealed class DesignTimeSystemShellService : ISystemShellService
    {
        public void OpenUrl(string url) { }
        public void RevealInFileExplorer(string filePath) { }
    }

    private sealed class DesignTimeAppShellService : IAppShellService
    {
        public void OpenLogsFolder() { }
        public void OpenRepository() { }
        public void OpenSettings() { }
        public void ReportBug() { }
    }

    private sealed class DesignTimeWindowManager : IWindowManager
    {
        public LockWindow GetOrCreateLockWindow() => throw new NotSupportedException();
        public void NavigateSettings(Type pageType) { }
        public TaskbarWindow RecreateTaskbarWindow() => throw new NotSupportedException();
        public void ShowEditTrack(TrackModel track, bool lyricsOnly = false) { }
        public void ShowEqualizer() { }
        public void ShowManageLibrary() { }
        public NextUpWindow CreateNextUp(FluentFlyoutWPF.Models.WindowsModels.NextUpPresentation presentation) => throw new NotSupportedException();
        public void ShowSettings(string? navigationPage = null) { }
        public TaskbarWindow ShowTaskbarWindow() => throw new NotSupportedException();
    }

    private sealed class DesignTimeExternalMediaService : IExternalMediaService
    {
        public global::WindowsMediaController.MediaManager? MediaManager => null;

        private Action<global::WindowsMediaController.MediaManager.MediaSession, global::Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties>? _mediaPropertyChanged;
        public event Action<global::WindowsMediaController.MediaManager.MediaSession, global::Windows.Media.Control.GlobalSystemMediaTransportControlsSessionMediaProperties>? MediaPropertyChanged
        {
            add { _mediaPropertyChanged += value; }
            remove { _mediaPropertyChanged -= value; }
        }

        private Action<global::WindowsMediaController.MediaManager.MediaSession, global::Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackInfo?>? _playbackStateChanged;
        public event Action<global::WindowsMediaController.MediaManager.MediaSession, global::Windows.Media.Control.GlobalSystemMediaTransportControlsSessionPlaybackInfo?>? PlaybackStateChanged
        {
            add { _playbackStateChanged += value; }
            remove { _playbackStateChanged -= value; }
        }

        private Action<global::WindowsMediaController.MediaManager.MediaSession, global::Windows.Media.Control.GlobalSystemMediaTransportControlsSessionTimelineProperties>? _timelinePropertyChanged;
        public event Action<global::WindowsMediaController.MediaManager.MediaSession, global::Windows.Media.Control.GlobalSystemMediaTransportControlsSessionTimelineProperties>? TimelinePropertyChanged
        {
            add { _timelinePropertyChanged += value; }
            remove { _timelinePropertyChanged -= value; }
        }

        private Action<global::WindowsMediaController.MediaManager.MediaSession>? _sessionClosed;
        public event Action<global::WindowsMediaController.MediaManager.MediaSession>? SessionClosed
        {
            add { _sessionClosed += value; }
            remove { _sessionClosed -= value; }
        }

        public void Initialize() { }
        public void UpdateStateFromSettings() { }
        public void Start() { }
        public void Stop() { }
        public global::WindowsMediaController.MediaManager.MediaSession? GetPreferredSession() => null;
        public bool IsInternalSession(global::WindowsMediaController.MediaManager.MediaSession session) => false;
        public bool IsSessionPlaying(global::WindowsMediaController.MediaManager.MediaSession? session) => false;
        public Task PauseOtherSessions(global::WindowsMediaController.MediaManager.MediaSession currentMediaSession) => Task.CompletedTask;
        public void Dispose() { }
    }

    private sealed class DesignTimeSettingsService : ISettingsService
    {
        public UserSettings Current { get; } = new UserSettings();
        public void Save() { }
    }
}
