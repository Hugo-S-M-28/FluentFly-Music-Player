using FluentFlyout.Windows;
using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using FluentFlyoutWPF.Windows;
using System.Windows;
using System.Windows.Media;
using Windows.Media.Control;
using Xunit;
using CommunityToolkit.Mvvm.Messaging;

namespace FluentFlyout.Tests;

[CollectionDefinition("TaskbarViewModels", DisableParallelization = true)]
public sealed class TaskbarViewModelsCollectionDefinition
{
}

[Collection("TaskbarViewModels")]
public class TaskbarWidgetViewModelTests
{
    [Fact]
    public void ControlLayout_PlacesEnabledControlsWithoutViewCalculations()
    {
        var model = new TaskbarWidgetControlModel();

        TaskbarWidgetControlLayoutState left = model.CalculateControlLayout(true, 0);
        TaskbarWidgetControlLayoutState right = model.CalculateControlLayout(true, 1);

        Assert.Equal(0, left.ControlsColumn);
        Assert.Equal(96, left.LeftControlsWidth);
        Assert.Equal(0, left.RightControlsWidth);
        Assert.Equal(6, right.ControlsColumn);
        Assert.Equal(0, right.LeftControlsWidth);
        Assert.Equal(96, right.RightControlsWidth);
    }

    [Fact]
    public void ClearPlayback_ResetsBindableState()
    {
        var viewModel = CreateWidgetViewModel();

        viewModel.UpdatePlayback("Song", "Artist", null, GlobalSystemMediaTransportControlsSessionPlaybackStatus.Playing);
        viewModel.UpdateProgress(50, 100);
        viewModel.ClearPlayback();

        Assert.False(viewModel.HasMedia);
        Assert.Equal(string.Empty, viewModel.Title);
        Assert.Equal(string.Empty, viewModel.Artist);
        Assert.Equal(Visibility.Collapsed, viewModel.SongInfoVisibility);
        Assert.Equal(Visibility.Collapsed, viewModel.ProgressVisibility);
        Assert.False(viewModel.CanPrevious);
        Assert.False(viewModel.CanPlayPause);
        Assert.False(viewModel.CanNext);
        Assert.Equal(0, viewModel.ProgressRatio);
    }

    [Fact]
    public void UpdatePlayback_ControlsDisabled_DisablesTransportAndSetsMetadata()
    {
        var settingsService = new FakeSettingsService
        {
            Current = { TaskbarWidgetControlsEnabled = false }
        };
        var viewModel = CreateWidgetViewModel(settingsService: settingsService);

        bool changed = viewModel.UpdatePlayback(
            "Song",
            "Artist",
            null,
            GlobalSystemMediaTransportControlsSessionPlaybackStatus.Paused);

        Assert.True(changed);
        Assert.True(viewModel.HasMedia);
        Assert.True(viewModel.IsPaused);
        Assert.Equal("Song", viewModel.Title);
        Assert.Equal("Artist", viewModel.Artist);
        Assert.Equal("Song\n\nArtist", viewModel.TooltipText);
        Assert.Equal(Visibility.Visible, viewModel.SongInfoVisibility);
        Assert.Equal(Visibility.Visible, viewModel.ArtistVisibility);
        Assert.False(viewModel.CanPlayPause);
        Assert.Equal(0.5, viewModel.PlayPauseOpacity);
    }

    [Theory]
    [InlineData(50, 100, 0.5, Visibility.Visible)]
    [InlineData(150, 100, 1.0, Visibility.Visible)]
    [InlineData(-10, 100, 0.0, Visibility.Visible)]
    [InlineData(10, 0, 0.0, Visibility.Collapsed)]
    public void UpdateProgress_ClampsRatioAndVisibility(double current, double total, double expectedRatio, Visibility expectedVisibility)
    {
        var viewModel = CreateWidgetViewModel();

        viewModel.UpdateProgress(current, total);

        Assert.Equal(expectedRatio, viewModel.ProgressRatio, precision: 3);
        Assert.Equal(expectedVisibility, viewModel.ProgressVisibility);
    }

    private static TaskbarWidgetControlViewModel CreateWidgetViewModel(
        FakePlaybackService? playbackService = null,
        FakePlaybackSourceResolver? playbackSourceResolver = null,
        FakeSettingsService? settingsService = null)
    {
        playbackService ??= new FakePlaybackService();
        playbackSourceResolver ??= new FakePlaybackSourceResolver();
        settingsService ??= new FakeSettingsService();

        return new TaskbarWidgetControlViewModel(
            playbackService,
            playbackSourceResolver,
            settingsService,
            new StrongReferenceMessenger(),
            new TestUiScheduler(),
            new TestUiDispatcher(),
            new TestFlyoutAnimationService(),
            new TaskbarWidgetControlModel());
    }
}

[Collection("TaskbarViewModels")]
public class TaskbarVisualizerViewModelTests
{
    [Fact]
    public void UpdateBackground_StoresBindableImage()
    {
        var viewModel = new TaskbarVisualizerControlViewModel(
            new FakeNavigationService(),
            new FakeSettingsService(),
            new StrongReferenceMessenger(),
            new TaskbarVisualizerControlModel());
        var image = new DrawingImage();

        viewModel.UpdateBackground(image);

        Assert.Same(image, viewModel.BackdropImage);
    }

    [Fact]
    public void OpenSettingsCommand_NavigatesToVisualizerPageWhenClickable()
    {
        var settingsService = new FakeSettingsService
        {
            Current =
            {
                TaskbarVisualizerClickable = true,
                TaskbarVisualizerHasContent = true
            }
        };
        var navigationService = new FakeNavigationService();
        var viewModel = new TaskbarVisualizerControlViewModel(
            navigationService,
            settingsService,
            new StrongReferenceMessenger(),
            new TaskbarVisualizerControlModel());

        viewModel.OpenSettingsCommand.Execute(null);

        Assert.Equal(SettingsSection.TaskbarVisualizer, navigationService.LastSettingsSection);
    }

    private sealed class FakeNavigationService : IAppNavigationService
    {
        public SettingsSection? LastSettingsSection { get; private set; }
        public void OpenSettings(SettingsSection section = SettingsSection.Home) => LastSettingsSection = section;
        public void OpenEditTrack(TrackModel track, EditTrackMode mode = EditTrackMode.Full) { }
        public void OpenEqualizer() { }
        public void OpenLibraryManager() { }
    }
}

internal sealed class FakeSettingsService : ISettingsService
{
    public UserSettings Current { get; } = new();
    public void Save() { }
}

internal sealed class FakePlaybackSourceResolver : IPlaybackSourceResolver
{
    public ResolvedPlaybackSource Source { get; set; } = new(PlaybackSourceKind.None);
    public ResolvedPlaybackSource Resolve() => Source;
}

internal sealed class FakePlaybackService : IPlaybackService
{
    public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged { add { } remove { } }
    public event EventHandler? QueueChanged { add { } remove { } }
    public event EventHandler? TrackChanged { add { } remove { } }
    public event EventHandler<UpcomingTrackEventArgs>? UpcomingTrackDue { add { } remove { } }
    public event EventHandler<string>? PlaybackError { add { } remove { } }

    public IReadOnlyList<TrackModel> CurrentQueue => [];
    public TrackModel? CurrentTrack { get; set; }
    public int CurrentQueueIndex => 0;
    public bool CanUndo => false;
    public QueueUndoActionKind UndoActionKind => QueueUndoActionKind.None;
    public bool IsShuffleEnabled { get; set; }
    public bool IsPlaying { get; set; }
    public TimeSpan CurrentPosition { get; set; }
    public TimeSpan TotalDuration { get; set; }
    public float Volume { get; set; }
    public RepeatMode RepeatMode { get; set; }
    public bool CanGoNext { get; set; }
    public bool CanGoPrevious { get; set; }
    public LyricLine? CurrentLyricLine => null;
    public List<LyricLine> CurrentLyrics => [];
    public int PlayNextCalls { get; private set; }
    public int PlayPreviousCalls { get; private set; }
    public int TogglePlayPauseCalls { get; private set; }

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
    public bool PlayNext() { PlayNextCalls++; return true; }
    public bool PlayPrevious() { PlayPreviousCalls++; return true; }
    public void TogglePlayPause() { TogglePlayPauseCalls++; }
    public void Seek(TimeSpan position) { CurrentPosition = position; }
}
