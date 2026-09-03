using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using Xunit;

namespace FluentFlyout.Tests;

public class SafeDeleteTrackTests
{
    private sealed class FakePlaybackService : IPlaybackService
    {
        public TrackModel? CurrentTrack { get; set; }
        public bool IsPlaying { get; set; }
        public TimeSpan CurrentPosition { get; set; } = TimeSpan.Zero;
        public TimeSpan TotalDuration { get; set; } = TimeSpan.FromMinutes(3);
        public float Volume { get; set; } = 1.0f;
        public bool IsShuffleEnabled { get; set; }
        public RepeatMode RepeatMode { get; set; }
        public List<TrackModel> QueueItems { get; } = new();
        public IReadOnlyList<TrackModel> CurrentQueue => QueueItems;
        public int CurrentQueueIndex { get; set; } = -1;
        public bool CanUndo => false;
        public QueueUndoActionKind UndoActionKind => QueueUndoActionKind.None;
        public bool CanGoNext => true;
        public bool CanGoPrevious => true;
        public LyricLine? CurrentLyricLine => null;
        public int CurrentLyricIndex => -1;
        public List<LyricLine> CurrentLyrics { get; set; } = [];

        public bool StopCalled { get; private set; }
        public TrackModel? RemovedFromQueueTrack { get; private set; }

        public event PropertyChangedEventHandler? PropertyChanged { add { } remove { } }
        public event EventHandler? QueueChanged { add { } remove { } }
        public event EventHandler? TrackChanged { add { } remove { } }
        public event EventHandler<UpcomingTrackEventArgs>? UpcomingTrackDue { add { } remove { } }
        public event EventHandler<string>? PlaybackError { add { } remove { } }

        public void AddToQueue(TrackModel track) => QueueItems.Add(track);
        public void ClearQueuePreservingCurrent() => QueueItems.Clear();
        public Task ImportQueueAsync(string filePath) => Task.CompletedTask;
        public void ExportQueue(string filePath) { }
        public void MoveTrack(int oldIndex, int newIndex) { }
        public void MoveTracks(IReadOnlyList<int> oldIndices, int newIndex) { }
        public void Play(TrackModel track)
        {
            CurrentTrack = track;
            IsPlaying = true;
        }
        public void PlayAtIndex(int index) { }
        public void PlayQueue(IReadOnlyList<TrackModel> tracks, int startIndex) { }
        public void RemoveFromQueue(TrackModel track)
        {
            RemovedFromQueueTrack = track;
            QueueItems.Remove(track);
        }
        public void Undo() { }
        public void Play() => IsPlaying = true;
        public void Pause() => IsPlaying = false;
        public void Stop()
        {
            StopCalled = true;
            IsPlaying = false;
        }
        public bool PlayNext() => true;
        public bool PlayPrevious() => true;
        public void TogglePlayPause() { }
        public void Seek(TimeSpan position) { }
    }

    private sealed class FakeDialogService : IDialogService
    {
        public bool ConfirmResponse { get; set; } = true;
        public string? LastConfirmTitle { get; private set; }
        public string? LastConfirmMessage { get; private set; }
        public string? LastErrorTitle { get; private set; }
        public string? LastErrorMessage { get; private set; }

        public Task ShowErrorAsync(string title, string message)
        {
            LastErrorTitle = title;
            LastErrorMessage = message;
            return Task.CompletedTask;
        }

        public Task ShowMessageAsync(string title, string message) => Task.CompletedTask;

        public Task<bool> ShowConfirmAsync(string title, string message)
        {
            LastConfirmTitle = title;
            LastConfirmMessage = message;
            return Task.FromResult(ConfirmResponse);
        }
    }

    private sealed class FakeSystemShellService : ISystemShellService
    {
        public List<string> RecycledPaths { get; } = new();
        public bool RecycleSuccess { get; set; } = true;

        public void RevealInFileExplorer(string filePath) { }
        public void OpenUrl(string url) { }
        public bool SendToRecycleBin(string filePath)
        {
            RecycledPaths.Add(filePath);
            return RecycleSuccess;
        }
    }

    private sealed class FakeLibraryService : ILibraryService
    {
        public BulkObservableCollection<TrackModel> TracksList { get; } = new();
        public IReadOnlyList<TrackModel> Tracks => TracksList;
        public IReadOnlyList<LibraryAlbum> Albums => Array.Empty<LibraryAlbum>();
        public IReadOnlyList<LibraryArtist> Artists => Array.Empty<LibraryArtist>();

        public TrackModel? RemovedTrack { get; private set; }

        public event EventHandler<TrackModel>? TrackMetadataUpdated { add { } remove { } }
        public event EventHandler<TrackModel>? TrackLyricsUpdated { add { } remove { } }
        public event EventHandler<TrackModel>? TrackPlayCountUpdated { add { } remove { } }

        public Task InitializeAsync() => Task.CompletedTask;
        public Task ScanLibraryAsync() => Task.CompletedTask;
        public TrackModel ExtractMetadata(string filePath) => new TrackModel { FilePath = filePath };
        public void RecordPlayback(TrackModel track) { }
        public BitmapImage? GetAlbumArt(TrackModel? track, int decodeWidth = 0) => null;

        public Task<bool> RemoveTrackAsync(TrackModel track)
        {
            RemovedTrack = track;
            TracksList.Remove(track);
            return Task.FromResult(true);
        }
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public UserSettings Current { get; } = new();
        public void Save() { }
        public void Reset() { }
    }

    private sealed class FakeAppNavigationService : IAppNavigationService
    {
        public void OpenSettings(SettingsSection section = SettingsSection.Home) { }
        public void OpenEditTrack(TrackModel track, EditTrackMode mode = EditTrackMode.Full) { }
        public void OpenEqualizer() { }
        public void OpenLibraryManager() { }
    }

    private sealed class FakeFileDialogService : IFileDialogService
    {
        public string? OpenFile(string title, string filter) => null;
        public string? SaveFile(string title, string filter, string defaultFileName = "") => null;
    }

    private sealed class FakeMediaArtworkService : IMediaArtworkService
    {
        public Task<MediaArtworkResult> LoadPathAsync(string? path, int decodeWidth, CancellationToken cancellationToken)
            => Task.FromResult(new MediaArtworkResult(null, 0));

        public Task<MediaArtworkResult> LoadThumbnailAsync(Windows.Storage.Streams.IRandomAccessStreamReference? source, int decodeWidth, CancellationToken cancellationToken)
            => Task.FromResult(new MediaArtworkResult(null, 0));

        public void Invalidate(string path) { }
    }

    private static LibraryPageViewModel CreateViewModel(
        ILibraryService library,
        IPlaybackService playback,
        ISystemShellService shell,
        IDialogService dialog)
    {
        return new LibraryPageViewModel(
            new LibraryPageModel(),
            library,
            playback,
            new FakeAppNavigationService(),
            shell,
            new FakeFileDialogService(),
            dialog,
            null!, // Playlist is not accessed by safe delete
            new FakeSettingsService(),
            new TestUiScheduler(),
            new TestUiDispatcher(),
            new FakeMediaArtworkService());
    }

    [Fact]
    public void SystemShellService_SendToRecycleBin_ReturnsFalseForNonExistentFile()
    {
        var shellService = new SystemShellService();
        bool result = shellService.SendToRecycleBin(@"C:\NonExistent_Track_12345.mp3");
        Assert.False(result);
    }

    [Fact]
    public void SystemShellService_SendToRecycleBin_ReturnsFalseForEmptyPath()
    {
        var shellService = new SystemShellService();
        bool result = shellService.SendToRecycleBin("");
        Assert.False(result);
    }

    [Fact]
    public async Task SafeDeleteTrack_WhenUserCancels_DoesNotRecycleOrRemoveTrack()
    {
        var shell = new FakeSystemShellService();
        var dialog = new FakeDialogService { ConfirmResponse = false };
        var library = new FakeLibraryService();
        var playback = new FakePlaybackService();

        var track = new TrackModel
        {
            Title = "Test Song",
            FilePath = @"C:\Music\TestSong.mp3"
        };
        library.TracksList.Add(track);

        var vm = CreateViewModel(library, playback, shell, dialog);

        await vm.SafeDeleteTrackCommand.ExecuteAsync(track);

        Assert.NotNull(dialog.LastConfirmTitle);
        Assert.Empty(shell.RecycledPaths);
        Assert.Null(library.RemovedTrack);
        Assert.Single(library.TracksList);
        Assert.False(playback.StopCalled);
    }

    [Fact]
    public async Task SafeDeleteTrack_WhenUserConfirms_StopsPlaybackAndRecyclesTrackAndLrc()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "FluentFlyout_SafeDelete_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            string audioPath = Path.Combine(tempDir, "Song.mp3");
            string lrcPath = Path.Combine(tempDir, "Song.lrc");
            File.WriteAllText(audioPath, "fake audio content");
            File.WriteAllText(lrcPath, "[00:01.00] lyrics");

            var shell = new FakeSystemShellService { RecycleSuccess = true };
            var dialog = new FakeDialogService { ConfirmResponse = true };
            var library = new FakeLibraryService();
            var playback = new FakePlaybackService();

            var track = new TrackModel
            {
                Title = "Song",
                FilePath = audioPath
            };
            library.TracksList.Add(track);
            playback.CurrentTrack = track;
            playback.IsPlaying = true;
            playback.QueueItems.Add(track);

            var vm = CreateViewModel(library, playback, shell, dialog);

            await vm.SafeDeleteTrackCommand.ExecuteAsync(track);

            Assert.True(playback.StopCalled);
            Assert.Equal(track, playback.RemovedFromQueueTrack);
            Assert.Contains(audioPath, shell.RecycledPaths);
            Assert.Contains(lrcPath, shell.RecycledPaths);
            Assert.Equal(track, library.RemovedTrack);
            Assert.Empty(library.TracksList);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
    }

    [Fact]
    public async Task SafeDeleteTrack_WhenRecycleFails_ShowsErrorDialogAndDoesNotRemoveFromLibrary()
    {
        string tempDir = Path.Combine(Path.GetTempPath(), "FluentFlyout_SafeDelete_" + Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(tempDir);

        try
        {
            string audioPath = Path.Combine(tempDir, "LockedSong.mp3");
            File.WriteAllText(audioPath, "locked audio content");

            var shell = new FakeSystemShellService { RecycleSuccess = false };
            var dialog = new FakeDialogService { ConfirmResponse = true };
            var library = new FakeLibraryService();
            var playback = new FakePlaybackService();

            var track = new TrackModel
            {
                Title = "Locked Song",
                FilePath = audioPath
            };
            library.TracksList.Add(track);

            var vm = CreateViewModel(library, playback, shell, dialog);

            await vm.SafeDeleteTrackCommand.ExecuteAsync(track);

            Assert.NotNull(dialog.LastErrorTitle);
            Assert.NotNull(dialog.LastErrorMessage);
            Assert.Null(library.RemovedTrack);
            Assert.Single(library.TracksList);
        }
        finally
        {
            if (Directory.Exists(tempDir))
            {
                Directory.Delete(tempDir, true);
            }
        }
    }
}
