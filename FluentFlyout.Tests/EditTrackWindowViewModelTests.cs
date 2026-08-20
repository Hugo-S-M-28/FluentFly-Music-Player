using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.WindowsModels;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using Windows.Storage.Streams;
using Xunit;

namespace FluentFlyout.Tests;

public class EditTrackWindowViewModelTests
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
        public IReadOnlyList<TrackModel> CurrentQueue { get; set; } = Array.Empty<TrackModel>();
        public int CurrentQueueIndex { get; set; } = -1;
        public bool CanUndo => false;
        public QueueUndoActionKind UndoActionKind => QueueUndoActionKind.None;
        public bool CanGoNext => true;
        public bool CanGoPrevious => true;
        public LyricLine? CurrentLyricLine => null;
        public int CurrentLyricIndex => -1;
        public List<LyricLine> CurrentLyrics { get; set; } = [];

        public event PropertyChangedEventHandler? PropertyChanged { add { } remove { } }
        public event EventHandler? QueueChanged { add { } remove { } }
        public event EventHandler? TrackChanged { add { } remove { } }
        public event EventHandler<UpcomingTrackEventArgs>? UpcomingTrackDue { add { } remove { } }
        public event EventHandler<string>? PlaybackError { add { } remove { } }

        public void AddToQueue(TrackModel track) { }
        public void ClearQueuePreservingCurrent() { }
        public Task ImportQueueAsync(string filePath) => Task.CompletedTask;
        public void ExportQueue(string filePath) { }
        public void MoveTrack(int oldIndex, int newIndex) { }
        public void MoveTracks(IReadOnlyList<int> oldIndices, int newIndex) { }
        public void Play(TrackModel track) { }
        public void PlayAtIndex(int index) { }
        public void PlayQueue(IReadOnlyList<TrackModel> tracks, int startIndex) { }
        public void RemoveFromQueue(TrackModel track) { }
        public void Undo() { }
        public void Play() { }
        public void Pause() { }
        public void Stop() { }
        public bool PlayNext() => true;
        public bool PlayPrevious() => true;
        public void TogglePlayPause() { }
        public void Seek(TimeSpan position) { }
    }

    private sealed class FakeFileDialogService : IFileDialogService
    {
        public string? OpenFileResult { get; set; }
        public string? SaveFileResult { get; set; }
        public string? LastSaveTitle { get; private set; }
        public string? LastSaveFilter { get; private set; }
        public string? LastSaveDefaultFileName { get; private set; }

        public string? OpenFile(string title, string filter) => OpenFileResult;

        public string? SaveFile(string title, string filter, string defaultFileName = "")
        {
            LastSaveTitle = title;
            LastSaveFilter = filter;
            LastSaveDefaultFileName = defaultFileName;
            return SaveFileResult;
        }
    }

    private sealed class FakeDialogService : IDialogService
    {
        public string? LastErrorTitle { get; private set; }
        public string? LastErrorMessage { get; private set; }
        public string? LastMessageTitle { get; private set; }
        public string? LastMessageContent { get; private set; }

        public Task ShowErrorAsync(string title, string message)
        {
            LastErrorTitle = title;
            LastErrorMessage = message;
            return Task.CompletedTask;
        }

        public Task ShowMessageAsync(string title, string message)
        {
            LastMessageTitle = title;
            LastMessageContent = message;
            return Task.CompletedTask;
        }

        public Task<bool> ShowConfirmAsync(string title, string message) => Task.FromResult(true);
    }

    private sealed class FakeSystemShellService : ISystemShellService
    {
        public string? RevealedPath { get; private set; }
        public void RevealInFileExplorer(string filePath) => RevealedPath = filePath;
        public void OpenUrl(string url) { }
    }

    private sealed class FakeLibraryService : ILibraryService
    {
        public IReadOnlyList<TrackModel> Tracks => Array.Empty<TrackModel>();
        public IReadOnlyList<LibraryAlbum> Albums => Array.Empty<LibraryAlbum>();
        public IReadOnlyList<LibraryArtist> Artists => Array.Empty<LibraryArtist>();

        public event EventHandler<TrackModel>? TrackMetadataUpdated { add { } remove { } }
        public event EventHandler<TrackModel>? TrackLyricsUpdated { add { } remove { } }
        public event EventHandler<TrackModel>? TrackPlayCountUpdated { add { } remove { } }

        public Task InitializeAsync() => Task.CompletedTask;
        public Task ScanLibraryAsync() => Task.CompletedTask;
        public TrackModel ExtractMetadata(string filePath) => new TrackModel { FilePath = filePath };
        public void RecordPlayback(TrackModel track) { }
        public BitmapImage? GetAlbumArt(TrackModel? track, int decodeWidth = 0) => null;
        public Task<bool> UpdateTrackMetadataAsync(TrackModel track, string newTitle, string newArtist, string newCollaborators, string newAlbum, string newGenre, int newTrackNumber = 0, string? newAlbumArtPath = null) => Task.FromResult(true);
        public Task<bool> UpdateTrackLyricsAsync(TrackModel track, string lyrics) => Task.FromResult(true);
    }

    private sealed class FakeLyricsContentService : ILyricsContentService
    {
        public string LoadText(TrackModel track) => "";
        public string LoadTextFile(string path) => "";
        public Task<string> LoadTextAsync(TrackModel track, CancellationToken cancellationToken = default) => Task.FromResult("");
        public string? FindLrcFile(string audioFilePath) => null;
        public List<LyricLine> ParseLrc(string filePath) => new();
        public List<LyricLine> ParseLrcText(string lrcText) => new();
    }

    private sealed class FakeMediaArtworkService : IMediaArtworkService
    {
        public BitmapImage? ReturnImage { get; set; }

        public Task<MediaArtworkResult> LoadPathAsync(string? path, int decodeWidth, CancellationToken cancellationToken)
        {
            return Task.FromResult(new MediaArtworkResult(ReturnImage, ReturnImage != null ? 12345 : 0));
        }

        public Task<MediaArtworkResult> LoadThumbnailAsync(IRandomAccessStreamReference? source, int decodeWidth, CancellationToken cancellationToken)
        {
            return Task.FromResult(new MediaArtworkResult(null, 0));
        }

        public void Invalidate(string path) { }
    }

    private sealed class FakeTrackAudioAnalysisService : ITrackAudioAnalysisService
    {
        public Task<double> DetectFirstVocalOnsetAsync(string filePath, CancellationToken cancellationToken = default) => Task.FromResult(1000.0);
    }

    [Fact]
    public void HasAlbumArt_InitiallyFalseWhenNoArt_UpdatesWhenImageSet()
    {
        var track = new TrackModel { Title = "Song", Artist = "Artist", FilePath = "test.mp3" };
        var artworkService = new FakeMediaArtworkService();
        var fileDialog = new FakeFileDialogService();
        var dialogService = new FakeDialogService();

        using var viewModel = new EditTrackWindowViewModel(
            track,
            new FakePlaybackService(),
            fileDialog,
            dialogService,
            new FakeSystemShellService(),
            new FakeLibraryService(),
            new WeakReferenceMessenger(),
            new TestUiDispatcher(),
            new FakeLyricsContentService(),
            artworkService,
            new FakeTrackAudioAnalysisService(),
            new EditTrackWindowModel()
        );

        Assert.False(viewModel.HasAlbumArt);

        // Setting an album art image updates HasAlbumArt to true
        var bitmap = new BitmapImage();
        viewModel.AlbumArtImage = bitmap;

        Assert.True(viewModel.HasAlbumArt);

        // Setting back to null updates HasAlbumArt to false
        viewModel.AlbumArtImage = null;
        Assert.False(viewModel.HasAlbumArt);
    }

    [Fact]
    public async Task SaveAlbumArt_WhenNoArtworkAvailable_ShowsError()
    {
        var track = new TrackModel { Title = "Song", Artist = "Artist", FilePath = "test.mp3" };
        var dialogService = new FakeDialogService();
        var fileDialog = new FakeFileDialogService();

        using var viewModel = new EditTrackWindowViewModel(
            track,
            new FakePlaybackService(),
            fileDialog,
            dialogService,
            new FakeSystemShellService(),
            new FakeLibraryService(),
            new WeakReferenceMessenger(),
            new TestUiDispatcher(),
            new FakeLyricsContentService(),
            new FakeMediaArtworkService(),
            new FakeTrackAudioAnalysisService(),
            new EditTrackWindowModel()
        );

        await viewModel.SaveAlbumArtAsync();

        Assert.NotNull(dialogService.LastErrorTitle);
        Assert.Null(fileDialog.LastSaveTitle);
    }

    [Fact]
    public async Task CopyAlbumArt_WhenNoArtworkAvailable_ShowsError()
    {
        var track = new TrackModel { Title = "Song", Artist = "Artist", FilePath = "test.mp3" };
        var dialogService = new FakeDialogService();

        using var viewModel = new EditTrackWindowViewModel(
            track,
            new FakePlaybackService(),
            new FakeFileDialogService(),
            dialogService,
            new FakeSystemShellService(),
            new FakeLibraryService(),
            new WeakReferenceMessenger(),
            new TestUiDispatcher(),
            new FakeLyricsContentService(),
            new FakeMediaArtworkService(),
            new FakeTrackAudioAnalysisService(),
            new EditTrackWindowModel()
        );

        await viewModel.CopyAlbumArtAsync();

        Assert.NotNull(dialogService.LastErrorTitle);
    }
}
