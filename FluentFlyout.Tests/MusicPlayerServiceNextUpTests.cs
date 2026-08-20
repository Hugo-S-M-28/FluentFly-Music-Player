using System.Reflection;
using System.Text.Json;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using NAudio.Wave;
using Xunit;

namespace FluentFlyout.Tests;

[CollectionDefinition("MusicPlayerServiceNextUp", DisableParallelization = true)]
public sealed class MusicPlayerServiceNextUpCollectionDefinition
{
}

[Collection("MusicPlayerServiceNextUp")]
public class MusicPlayerServiceNextUpTests : IDisposable
{
    private readonly List<IDisposable> _resources = [];
    private sealed class FakeWaveStream : WaveStream
    {
        private readonly WaveFormat _waveFormat = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
        private long _position;

        public FakeWaveStream(TimeSpan duration, TimeSpan position)
        {
            Length = (long)(duration.TotalSeconds * _waveFormat.AverageBytesPerSecond);
            Position = (long)(position.TotalSeconds * _waveFormat.AverageBytesPerSecond);
        }

        public override WaveFormat WaveFormat => _waveFormat;
        public override long Length { get; }

        public override long Position
        {
            get => _position;
            set => _position = Math.Clamp(value, 0, Length);
        }

        public override int Read(byte[] buffer, int offset, int count) => 0;
    }

    [Fact]
    public void GetNextTrackPreview_ReturnsNextTrackInQueue()
    {
        var service = CreateService();
        var first = Track("First", "A", "first.mp3");
        var second = Track("Second", "A", "second.mp3");
        ConfigureQueue(service, [first, second], [], currentIndex: 0, shuffle: false, repeatMode: RepeatMode.None);

        Assert.Same(second, service.GetNextTrackPreview());
    }

    [Fact]
    public void GetNextTrackPreview_UsesShuffledQueueWhenShuffleIsEnabled()
    {
        var service = CreateService();
        var first = Track("First", "A", "first.mp3");
        var second = Track("Second", "A", "second.mp3");
        var third = Track("Third", "A", "third.mp3");
        ConfigureQueue(service, [first, second, third], [third, first, second], currentIndex: 1, shuffle: true, repeatMode: RepeatMode.None);

        Assert.Same(second, service.GetNextTrackPreview());
    }

    [Fact]
    public void PlayQueue_SharesReadOnlySnapshotUntilQueueIsMutated()
    {
        var service = CreateService();
        var first = Track("First", "A", "first.mp3");
        var second = Track("Second", "A", "second.mp3");
        var third = Track("Third", "A", "third.mp3");
        TrackModel[] snapshot = [first, second, third];

        service.PlayQueue(snapshot, 1);

        Assert.Same(
            snapshot,
            GetPrivateField<IReadOnlyList<TrackModel>>(service, "_originalQueue"));
        Assert.Equal(1, service.CurrentQueueIndex);

        service.MoveTrack(0, 2);

        Assert.Equal([first, second, third], snapshot);
        Assert.Equal([second, third, first], service.CurrentQueue);
        Assert.NotSame(
            snapshot,
            GetPrivateField<IReadOnlyList<TrackModel>>(service, "_originalQueue"));
        Assert.Equal(0, service.CurrentQueueIndex);
    }

    [Fact]
    public void QueueMutations_DoNotChangeTheReadOnlyLibrarySnapshot()
    {
        var service = CreateService();
        var first = Track("First", "A", "first.mp3");
        var second = Track("Second", "A", "second.mp3");
        var third = Track("Third", "A", "third.mp3");
        TrackModel[] snapshot = [first, second];

        service.PlayQueue(snapshot, 0);
        service.AddToQueue(third);
        Assert.Equal([first, second], snapshot);
        Assert.Equal([first, second, third], service.CurrentQueue);

        service.PlayQueue(snapshot, 0);
        service.RemoveFromQueue(first);
        Assert.Equal([first, second], snapshot);
        Assert.Equal([second], service.CurrentQueue);

        service.PlayQueue(snapshot, 0);
        service.ClearQueuePreservingCurrent();
        Assert.Equal([first, second], snapshot);
        Assert.Empty(service.CurrentQueue);
    }

    [Fact]
    public void InvalidMove_DoesNotDetachTheReadOnlySnapshot()
    {
        var service = CreateService();
        TrackModel[] snapshot =
        [
            Track("First", "A", "first.mp3"),
            Track("Second", "A", "second.mp3")
        ];
        service.PlayQueue(snapshot, 0);

        service.MoveTrack(-1, 1);

        Assert.Same(
            snapshot,
            GetPrivateField<IReadOnlyList<TrackModel>>(service, "_originalQueue"));
    }

    [Fact]
    public void MoveTracks_SingleTrackUsesTheDropInsertionIndex()
    {
        var service = CreateService();
        var first = Track("First", "A", "first.mp3");
        var second = Track("Second", "A", "second.mp3");
        var third = Track("Third", "A", "third.mp3");
        var fourth = Track("Fourth", "A", "fourth.mp3");
        service.PlayQueue([first, second, third, fourth], 1);

        service.MoveTracks([0], 3);

        Assert.Equal([second, third, first, fourth], service.CurrentQueue);
    }

    [Fact]
    public async Task ImportAndUndo_RestoreQueueWithoutMutatingPriorSnapshot()
    {
        var service = CreateService();
        var original = Track("Original", "A", "original.mp3");
        TrackModel[] snapshot = [original];
        service.PlayQueue(snapshot, 0);

        string playlistPath = Path.Combine(
            Path.GetTempPath(),
            $"fluentflyout-{Guid.NewGuid():N}.json");
        try
        {
            TrackModel[] imported =
            [
                Track("Imported 1", "B", "imported-1.mp3"),
                Track("Imported 2", "B", "imported-2.mp3")
            ];
            await File.WriteAllTextAsync(playlistPath, JsonSerializer.Serialize(imported), TestContext.Current.CancellationToken);

            await service.ImportQueueAsync(playlistPath);

            Assert.Equal(["Imported 1", "Imported 2"], service.CurrentQueue.Select(t => t.Title));
            Assert.Equal([original], snapshot);

            service.Undo();

            Assert.Equal([original], service.CurrentQueue);
            Assert.Equal([original], snapshot);
        }
        finally
        {
            File.Delete(playlistPath);
        }
    }

    [Fact]
    public void ExplicitQueueModes_SelectShuffledAndOriginalQueuesWithoutToggling()
    {
        var service = CreateService();
        var first = Track("First", "A", "first.mp3");
        var current = Track("Current", "A", "current.mp3");
        var third = Track("Third", "A", "third.mp3");
        ConfigureQueue(
            service,
            [first, current, third],
            [],
            currentIndex: 1,
            shuffle: false,
            repeatMode: RepeatMode.None);
        SetPrivateField(service, "_currentTrack", current);

        int queueChangedCount = 0;
        service.QueueChanged += (_, _) => queueChangedCount++;

        service.IsShuffleEnabled = true;

        Assert.True(service.IsShuffleEnabled);
        Assert.Same(current, service.CurrentQueue[0]);
        Assert.Equal(0, service.CurrentQueueIndex);
        Assert.Equal(1, queueChangedCount);
        TrackModel[] shuffledOrder = service.CurrentQueue.ToArray();

        service.IsShuffleEnabled = true;

        Assert.Equal(1, queueChangedCount);
        Assert.Equal(shuffledOrder, service.CurrentQueue);

        service.IsShuffleEnabled = false;

        Assert.False(service.IsShuffleEnabled);
        Assert.Equal([first, current, third], service.CurrentQueue);
        Assert.Equal(1, service.CurrentQueueIndex);
        Assert.Equal(2, queueChangedCount);
    }

    [Fact]
    public void GetNextTrackPreview_RepeatAllWrapsToFirstTrack()
    {
        var service = CreateService();
        var first = Track("First", "A", "first.mp3");
        var second = Track("Second", "A", "second.mp3");
        ConfigureQueue(service, [first, second], [], currentIndex: 1, shuffle: false, repeatMode: RepeatMode.All);

        Assert.Same(first, service.GetNextTrackPreview());
    }

    [Fact]
    public void GetNextTrackPreview_RepeatNoneAtQueueEndReturnsNull()
    {
        var service = CreateService();
        var first = Track("First", "A", "first.mp3");
        ConfigureQueue(service, [first], [], currentIndex: 0, shuffle: false, repeatMode: RepeatMode.None);

        Assert.Null(service.GetNextTrackPreview());
    }

    [Fact]
    public void GetNextTrackPreview_RepeatOneReturnsNull()
    {
        var service = CreateService();
        var first = Track("First", "A", "first.mp3");
        var second = Track("Second", "A", "second.mp3");
        ConfigureQueue(service, [first, second], [], currentIndex: 0, shuffle: false, repeatMode: RepeatMode.One);

        Assert.Null(service.GetNextTrackPreview());
    }

    [Fact]
    public void UpcomingTrackDue_FiresOnceInsideThreeSecondWindow()
    {
        var service = CreateService();
        var first = Track("First", "A", "first.mp3");
        var second = Track("Second", "A", "second.mp3");
        ConfigureQueue(service, [first, second], [], currentIndex: 0, shuffle: false, repeatMode: RepeatMode.None);
        SetPrivateField(service, "_currentTrack", first);
        SetPrivateField(service, "_isPlaying", true);
        SetPrivateField(service, "_audioStream", new FakeWaveStream(TimeSpan.FromSeconds(60), TimeSpan.FromSeconds(58)));
        SetPrivateField(service, "_lastFiredUpcomingTrackKey", string.Empty);

        int fireCount = 0;
        UpcomingTrackEventArgs? lastArgs = null;
        void Handler(object? sender, UpcomingTrackEventArgs args)
        {
            fireCount++;
            lastArgs = args;
        }

        service.UpcomingTrackDue += Handler;
        try
        {
            InvokePrivateMethod(service, "CheckUpcomingTrackDue");
            InvokePrivateMethod(service, "CheckUpcomingTrackDue");
        }
        finally
        {
            service.UpcomingTrackDue -= Handler;
            SetPrivateField<WaveStream?>(service, "_audioStream", null);
            SetPrivateField(service, "_isPlaying", false);
        }

        Assert.Equal(1, fireCount);
        Assert.Same(first, lastArgs?.CurrentTrack);
        Assert.Same(second, lastArgs?.UpcomingTrack);
    }

    [Fact]
    public void Seek_UpdatesActiveLyricBeforePublishingPosition()
    {
        var service = CreateService();
        var first = new LyricLine
        {
            Time = TimeSpan.FromSeconds(2),
            Text = "First"
        };
        var second = new LyricLine
        {
            Time = TimeSpan.FromSeconds(7),
            Text = "Second"
        };
        SetPrivateField(
            service,
            "_audioStream",
            new FakeWaveStream(TimeSpan.FromSeconds(60), TimeSpan.Zero));
        SetPrivateField(service, "_currentLyrics", new List<LyricLine> { first, second });
        var notifications = new List<string>();
        service.PropertyChanged += (_, args) =>
        {
            if (args.PropertyName is nameof(MusicPlayerService.CurrentLyricLine)
                or nameof(MusicPlayerService.CurrentPosition))
            {
                notifications.Add(args.PropertyName);
            }
        };

        service.Seek(TimeSpan.FromSeconds(8));

        Assert.Same(second, service.CurrentLyricLine);
        Assert.Equal(
            [
                nameof(MusicPlayerService.CurrentLyricLine),
                nameof(MusicPlayerService.CurrentPosition)
            ],
            notifications);
    }

    [Fact]
    public async Task LyricsUpdate_ForCurrentTrackPublishesTheNewCollectionAndActiveLine()
    {
        var service = CreateService();
        string audioPath = Path.Combine(
            Path.GetTempPath(),
            $"fluentflyout-lyrics-{Guid.NewGuid():N}.mp3");
        string lyricsPath = Path.ChangeExtension(audioPath, ".lrc");
        var track = Track("Lyrics", "A", Path.GetFileName(audioPath));
        File.WriteAllText(lyricsPath, "[00:00.00]Updated lyrics");

        try
        {
            SetPrivateField(service, "_currentTrack", track);
            var notifications = new List<string>();
            service.PropertyChanged += (_, args) =>
            {
                if (args.PropertyName is nameof(MusicPlayerService.CurrentLyrics)
                    or nameof(MusicPlayerService.CurrentLyricLine))
                {
                    notifications.Add(args.PropertyName);
                }
            };

            InvokePrivateMethod(service, "OnTrackLyricsUpdated", null, track);
            await Task.Delay(100, TestContext.Current.CancellationToken);

            LyricLine line = Assert.Single(service.CurrentLyrics);
            Assert.Equal("Updated lyrics", line.Text);
            Assert.Same(line, service.CurrentLyricLine);
            Assert.Contains(nameof(MusicPlayerService.CurrentLyrics), notifications);
            Assert.Contains(nameof(MusicPlayerService.CurrentLyricLine), notifications);
        }
        finally
        {
            File.Delete(lyricsPath);
        }
    }

    private static TrackModel Track(string title, string artist, string fileName)
        => new()
        {
            Title = title,
            Artist = artist,
            FilePath = Path.Combine(Path.GetTempPath(), fileName)
        };

    private MusicPlayerService CreateService()
    {
        var settings = new TestSettingsService();
        var monitor = new AudioDeviceMonitor();
        var volume = new AppVolumeService(monitor);
        var equalizer = new AudioEffectsService(settings);
        var library = new LibraryService(
            settings,
            new Lazy<IPlaybackService>(() =>
                throw new InvalidOperationException("Playback is not required by this test.")),
            new MediaArtworkService(1024 * 1024));
        var player = new MusicPlayerService(
            settings,
            library,
            volume,
            equalizer,
            new SmtcService(),
            new WpfUiDispatcher(),
            new LyricsService());
        _resources.Add(player);
        _resources.Add(library);
        _resources.Add(equalizer);
        _resources.Add(volume);
        _resources.Add(monitor);
        return player;
    }

    public void Dispose()
    {
        foreach (IDisposable resource in _resources)
        {
            resource.Dispose();
        }
        _resources.Clear();
    }

    private sealed class TestSettingsService : ISettingsService
    {
        public UserSettings Current { get; } = new();
        public void Save() { }
    }

    private static void ConfigureQueue(
        MusicPlayerService service,
        List<TrackModel> originalQueue,
        List<TrackModel> shuffledQueue,
        int currentIndex,
        bool shuffle,
        RepeatMode repeatMode)
    {
        SetPrivateField(service, "_originalQueue", originalQueue);
        SetPrivateField(service, "_shuffledQueue", shuffledQueue);
        SetPrivateField(service, "_currentQueueIndex", currentIndex);
        SetPrivateField(service, "_isShuffleEnabled", shuffle);
        SetPrivateField(service, "_repeatMode", repeatMode);
        SetPrivateField(service, "_lastFiredUpcomingTrackKey", string.Empty);
    }

    private static void SetPrivateField<T>(MusicPlayerService service, string fieldName, T value)
    {
        var field = typeof(MusicPlayerService).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Field '{fieldName}' was not found.");
        field.SetValue(service, value);
    }

    private static T GetPrivateField<T>(MusicPlayerService service, string fieldName)
    {
        var field = typeof(MusicPlayerService).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Field '{fieldName}' was not found.");
        return (T)(field.GetValue(service)
            ?? throw new InvalidOperationException($"Field '{fieldName}' was null."));
    }

    private static void InvokePrivateMethod(
        MusicPlayerService service,
        string methodName,
        params object?[]? arguments)
    {
        var method = typeof(MusicPlayerService).GetMethod(methodName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Method '{methodName}' was not found.");
        method.Invoke(service, arguments);
    }
}
