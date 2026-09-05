using FluentFlyoutWPF.ViewModels;
using FluentFlyoutWPF.ViewModels.WindowsViewsModels;
using System.Runtime.CompilerServices;
using System.Windows.Media;
using Xunit;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Models;
using CommunityToolkit.Mvvm.Messaging;

namespace FluentFlyout.Tests;

public class MainWindowViewModelBindingStateTests
{
    [Theory]
    [InlineData(false, 0, 18, 112)]
    [InlineData(false, 36, 18, 148)]
    [InlineData(false, 36, 36, 166)]
    [InlineData(true, 36, 18, 100)]
    public void MainWindowModel_CombinesPlaybackLayoutAndMeasuredTitle(
        bool isCompact,
        int extraHeight,
        double actualTitleHeight,
        double expectedHeight)
    {
        bool showSeekbar = extraHeight > 0;
        MainWindowLayoutState result = new MainWindowModel().CalculateLayoutState(
            isCompact,
            repeatEnabled: false,
            shuffleEnabled: false,
            playerInfoEnabled: false,
            centerTitleArtist: false,
            seekbarEnabled: true,
            mediaSessionSupportsSeekbar: showSeekbar,
            isInternalPlayerActive: false,
            alwaysDisplay: false,
            actualTitleHeight: actualTitleHeight);

        Assert.Equal(expectedHeight, result.WindowHeight);
        Assert.Equal(showSeekbar, result.IsSeekbarVisible);
    }

    [Theory]
    [InlineData(-10, 100, 10, 200, 0)]
    [InlineData(50, 100, 0, 200, 100)]
    [InlineData(200, 100, 10, 200, 200)]
    public void MainWindowModel_CalculatesAndClampsSeekTarget(
        double pointerX,
        double width,
        double thumbWidth,
        double maximum,
        double expected)
    {
        double result = MainWindowModel.CalculateSeekTarget(
            pointerX,
            width,
            thumbWidth,
            maximum);

        Assert.Equal(expected, result, precision: 3);
    }

    [Theory]
    [InlineData(true, false, true, false)]
    [InlineData(true, true, false, true)]
    [InlineData(false, false, false, false)]
    [InlineData(false, true, false, false)]
    public void UpdateCloseButtonVisibility_MapsSettingsToPrimaryAndCompactButtons(
        bool alwaysDisplay,
        bool compactLayout,
        bool expectedPrimary,
        bool expectedCompact)
    {
        var viewModel = CreateViewModel();

        viewModel.UpdateCloseButtonVisibility(alwaysDisplay, compactLayout);

        Assert.Equal(expectedPrimary, viewModel.IsPrimaryCloseVisible);
        Assert.Equal(expectedCompact, viewModel.IsCompactCloseVisible);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void UpdateSeekbarVisibility_UpdatesBindableState(bool isVisible)
    {
        var viewModel = CreateViewModel();

        viewModel.UpdateSeekbarVisibility(isVisible);

        Assert.Equal(isVisible, viewModel.IsSeekbarVisible);
    }

    [Fact]
    public void SetAndClearMediaIdentity_UpdateBindableState()
    {
        var viewModel = CreateViewModel();
        var icon = new DrawingImage();

        viewModel.SetMediaIdentity("Spotify", icon);

        Assert.True(viewModel.IsMediaIdVisible);
        Assert.Equal("Spotify", viewModel.MediaIdText);
        Assert.Same(icon, viewModel.MediaIdIcon);

        viewModel.ClearMediaIdentity();

        Assert.False(viewModel.IsMediaIdVisible);
        Assert.Equal(string.Empty, viewModel.MediaIdText);
        Assert.Null(viewModel.MediaIdIcon);
    }

    [Theory]
    [InlineData(false, false, System.Windows.HorizontalAlignment.Right, System.Windows.HorizontalAlignment.Left, System.Windows.TextAlignment.Left)]
    [InlineData(false, true, System.Windows.HorizontalAlignment.Right, System.Windows.HorizontalAlignment.Stretch, System.Windows.TextAlignment.Center)]
    [InlineData(true, false, System.Windows.HorizontalAlignment.Stretch, System.Windows.HorizontalAlignment.Left, System.Windows.TextAlignment.Left)]
    [InlineData(true, true, System.Windows.HorizontalAlignment.Stretch, System.Windows.HorizontalAlignment.Stretch, System.Windows.TextAlignment.Center)]
    public void MainWindowModel_CenterTitleArtist_UpdatesAlignments(
        bool isCompact,
        bool centerTitleArtist,
        System.Windows.HorizontalAlignment expectedControlsAlign,
        System.Windows.HorizontalAlignment expectedSongInfoAlign,
        System.Windows.TextAlignment expectedSongInfoText)
    {
        var model = new MainWindowModel();
        var layout = model.CalculateLayoutState(
            isCompact: isCompact,
            repeatEnabled: false,
            shuffleEnabled: false,
            playerInfoEnabled: false,
            centerTitleArtist: centerTitleArtist,
            seekbarEnabled: false,
            mediaSessionSupportsSeekbar: false,
            isInternalPlayerActive: false);

        Assert.Equal(expectedControlsAlign, layout.ControlsHorizontalAlignment);
        Assert.Equal(expectedSongInfoAlign, layout.SongInfoHorizontalAlignment);
        Assert.Equal(expectedSongInfoText, layout.SongInfoTextAlignment);
    }

    [Fact]
    public void MainWindowModel_AlwaysDisplay_AdjustsSongInfoMaxWidthForCloseButton()
    {
        var model = new MainWindowModel();
        var withoutClose = model.CalculateLayoutState(
            isCompact: false,
            repeatEnabled: false,
            shuffleEnabled: false,
            playerInfoEnabled: false,
            centerTitleArtist: true,
            seekbarEnabled: false,
            mediaSessionSupportsSeekbar: false,
            isInternalPlayerActive: false,
            alwaysDisplay: false);

        var withClose = model.CalculateLayoutState(
            isCompact: false,
            repeatEnabled: false,
            shuffleEnabled: false,
            playerInfoEnabled: false,
            centerTitleArtist: true,
            seekbarEnabled: false,
            mediaSessionSupportsSeekbar: false,
            isInternalPlayerActive: false,
            alwaysDisplay: true);

        Assert.True(withClose.SongInfoMaxWidth < withoutClose.SongInfoMaxWidth);
        Assert.Equal(28, withoutClose.SongInfoMaxWidth - withClose.SongInfoMaxWidth);
    }

    [Fact]
    public void Settings_RepeatAndShuffleToggles_UpdateViewModelButtonVisibility()
    {
        var viewModel = CreateViewModel();

        viewModel.Settings.RepeatEnabled = false;
        Assert.False(viewModel.IsRepeatButtonVisible);

        viewModel.Settings.RepeatEnabled = true;
        Assert.True(viewModel.IsRepeatButtonVisible);

        viewModel.Settings.ShuffleEnabled = false;
        Assert.False(viewModel.IsShuffleButtonVisible);

        viewModel.Settings.ShuffleEnabled = true;
        Assert.True(viewModel.IsShuffleButtonVisible);

        var icon = new DrawingImage();
        viewModel.SetMediaIdentity("Spotify", icon);
        Assert.True(viewModel.IsMediaIdVisible);

        viewModel.Settings.PlayerInfoEnabled = false;
        Assert.False(viewModel.IsMediaIdVisible);

        viewModel.Settings.PlayerInfoEnabled = true;
        Assert.True(viewModel.IsMediaIdVisible);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, false)]
    [InlineData(false, false, false)]
    public void MainWindowModel_SeekbarVisibility_RequiresSeekbarEnabledSetting(
        bool seekbarEnabled,
        bool isInternalPlayerActive,
        bool expectedVisible)
    {
        var model = new MainWindowModel();
        var layout = model.CalculateLayoutState(
            isCompact: false,
            repeatEnabled: false,
            shuffleEnabled: false,
            playerInfoEnabled: false,
            centerTitleArtist: false,
            seekbarEnabled: seekbarEnabled,
            mediaSessionSupportsSeekbar: false,
            isInternalPlayerActive: isInternalPlayerActive);

        Assert.Equal(expectedVisible, layout.IsSeekbarVisible);
    }

    private static MainWindowViewModel CreateViewModel()
    {
        var nowPlaying = (NowPlayingViewModel)RuntimeHelpers.GetUninitializedObject(typeof(NowPlayingViewModel));
        return new MainWindowViewModel(
            nowPlaying,
            new MockPlaybackService(),
            new MockSettingsService(),
            new MockPlaybackSourceResolver(),
            new StrongReferenceMessenger(),
            new MainWindowModel(),
            new MediaArtworkService());
    }

    private class MockPlaybackService : IPlaybackService
    {
        public event System.ComponentModel.PropertyChangedEventHandler? PropertyChanged { add { } remove { } }
        public event System.EventHandler? QueueChanged { add { } remove { } }
        public event System.EventHandler? TrackChanged { add { } remove { } }
        public event System.EventHandler<UpcomingTrackEventArgs>? UpcomingTrackDue { add { } remove { } }
        public event System.EventHandler<string>? PlaybackError { add { } remove { } }
        public System.Collections.Generic.IReadOnlyList<TrackModel> CurrentQueue => null!;
        public TrackModel? CurrentTrack => null;
        public int CurrentQueueIndex => 0;
        public bool CanUndo => false;
        public QueueUndoActionKind UndoActionKind => QueueUndoActionKind.None;
        public bool IsShuffleEnabled { get; set; }
        public bool IsPlaying { get; set; }
        public System.TimeSpan CurrentPosition { get; set; }
        public System.TimeSpan TotalDuration => System.TimeSpan.Zero;
        public float Volume { get; set; }
        public RepeatMode RepeatMode { get; set; }
        public bool CanGoNext => false;
        public bool CanGoPrevious => false;
        public LyricLine? CurrentLyricLine => null;
        public int CurrentLyricIndex => -1;
        public System.Collections.Generic.List<LyricLine> CurrentLyrics => null!;
        public void AddToQueue(TrackModel track) {}
        public void ClearQueuePreservingCurrent() {}
        public System.Threading.Tasks.Task ImportQueueAsync(string filePath) => System.Threading.Tasks.Task.CompletedTask;
        public void ExportQueue(string filePath) {}
        public void MoveTrack(int oldIndex, int newIndex) {}
        public void MoveTracks(System.Collections.Generic.IReadOnlyList<int> oldIndices, int newIndex) {}
        public void Play(TrackModel track) {}
        public void PlayAtIndex(int index) {}
        public void PlayQueue(System.Collections.Generic.IReadOnlyList<TrackModel> tracks, int startIndex) {}
        public void RemoveFromQueue(TrackModel track) {}
        public void Undo() {}
        public void Play() {}
        public void Pause() {}
        public void Stop() {}
        public bool PlayNext() => false;
        public bool PlayPrevious() => false;
        public void TogglePlayPause() {}
        public void Seek(System.TimeSpan position) {}
    }

    private class MockSettingsService : ISettingsService
    {
        public UserSettings Current { get; } = new UserSettings();
        public void Save() {}
    }

    private class MockAppShellService : IAppShellService
    {
        public void OpenSettings() {}
        public void OpenLogsFolder() {}
        public void SetStartupBehavior(bool enable) {}
        public void RestartApplication() {}
    }

    private class MockPlaybackSourceResolver : IPlaybackSourceResolver
    {
        public ResolvedPlaybackSource Resolve() => new(PlaybackSourceKind.None);
    }
}
