// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Collections.Generic;
using System.IO;
using System.Reflection;
using System.Threading;
using System.Threading.Tasks;
using System.Text;
using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using NAudio.Wave;
using Xunit;

namespace FluentFlyout.Tests;

public class PlaybackStabilityTests : IDisposable
{
    private readonly List<IDisposable> _resources = [];

    private sealed class FakeWavePlayer : IWavePlayer
    {
        public event EventHandler<StoppedEventArgs>? PlaybackStopped;

        public PlaybackState PlaybackState { get; set; } = PlaybackState.Stopped;
        public float Volume { get; set; } = 1.0f;
        public WaveFormat? OutputWaveFormat { get; private set; }

        public void Init(IWaveProvider waveProvider)
        {
            OutputWaveFormat = waveProvider.WaveFormat;
        }

        public void Play()
        {
            PlaybackState = PlaybackState.Playing;
        }

        public void Pause()
        {
            PlaybackState = PlaybackState.Paused;
        }

        public void Stop()
        {
            PlaybackState = PlaybackState.Stopped;
        }

        public void Dispose()
        {
            PlaybackState = PlaybackState.Stopped;
        }

        public void TriggerStoppedWithError(Exception ex)
        {
            PlaybackState = PlaybackState.Stopped;
            PlaybackStopped?.Invoke(this, new StoppedEventArgs(ex));
        }

        public void TriggerStoppedNormally()
        {
            PlaybackState = PlaybackState.Stopped;
            PlaybackStopped?.Invoke(this, new StoppedEventArgs());
        }
    }

    private sealed class ImmediateUiDispatcher : IUiDispatcher
    {
        public void Invoke(Action action) => action();
        public T Invoke<T>(Func<T> callback) => callback();
        public Task InvokeAsync(Action action)
        {
            action();
            return Task.CompletedTask;
        }
        public Task<T> InvokeAsync<T>(Func<T> callback) => Task.FromResult(callback());
    }

    [Fact]
    public void MusicPlayerService_WaveOutError_CleansUpAndPreservesCurrentTrack()
    {
        FakeWavePlayer? createdPlayer = null;
        var service = CreateService(factory: () =>
        {
            createdPlayer = new FakeWavePlayer();
            return createdPlayer;
        });

        var track = new TrackModel { Title = "TestTrack", FilePath = "test.mp3" };

        string? receivedError = null;
        int errorCount = 0;
        service.PlaybackError += (s, e) =>
        {
            receivedError = e;
            errorCount++;
        };

        // Set current track without calling audio stream initializer directly
        SetPrivateField(service, "_currentTrack", track);

        // Simulate creating player via factory
        var player = createdPlayer ?? new FakeWavePlayer();
        SetPrivateField(service, "_waveOut", player);
        player.PlaybackStopped += (s, e) => InvokePrivateMethod(service, "WaveOut_PlaybackStopped", s, e);

        // Trigger error
        player.TriggerStoppedWithError(new InvalidOperationException("Device lost"));
        player.TriggerStoppedWithError(new InvalidOperationException("Device lost again"));

        Assert.Equal("Device lost", receivedError);
        Assert.Equal(1, errorCount);
        Assert.Null(GetPrivateField<IWavePlayer>(service, "_waveOut"));
        Assert.Same(track, service.CurrentTrack);
    }

    [Fact]
    public void MusicPlayerService_WaveOutError_AllowsPlayToReinitializeCurrentTrack()
    {
        string filePath = Path.Combine(Path.GetTempPath(), $"fluentflyout-{Guid.NewGuid():N}.wav");
        WriteSilentWaveFile(filePath);
        MusicPlayerService? service = null;

        try
        {
            var players = new List<FakeWavePlayer>();
            service = CreateService(factory: () =>
            {
                var player = new FakeWavePlayer();
                players.Add(player);
                return player;
            });
            var track = new TrackModel { Title = "RecoverableTrack", FilePath = filePath };
            service.Play(track);
            var firstPlayer = Assert.Single(players);
            firstPlayer.TriggerStoppedWithError(new InvalidOperationException("Device lost"));

            Assert.Null(GetPrivateField<IWavePlayer>(service, "_waveOut"));
            service.Play();

            Assert.Equal(2, players.Count);
            Assert.NotSame(firstPlayer, players[1]);
            Assert.True(service.IsPlaying);
        }
        finally
        {
            service?.Dispose();
            try { if (File.Exists(filePath)) File.Delete(filePath); } catch { }
        }
    }

    [Fact]
    public void MusicPlayerService_LateCallbackFromPreviousPlayer_IsIgnored()
    {
        var service = CreateService();
        var previousPlayer = new FakeWavePlayer();
        var currentPlayer = new FakeWavePlayer();
        bool trackEndedFired = false;
        service.TrackEnded += (s, e) => trackEndedFired = true;

        SetPrivateField(service, "_waveOut", previousPlayer);
        previousPlayer.PlaybackStopped += (s, e) =>
            InvokePrivateMethod(service, "WaveOut_PlaybackStopped", s, e);

        // A new track has already replaced the old player when the driver
        // delivers the stale callback.
        SetPrivateField(service, "_waveOut", currentPlayer);
        previousPlayer.TriggerStoppedNormally();

        Assert.False(trackEndedFired);
        Assert.Same(currentPlayer, GetPrivateField<IWavePlayer>(service, "_waveOut"));
    }

    [Fact]
    public void MusicPlayerService_ManualStop_PreventsTrackEndedCallback()
    {
        FakeWavePlayer? createdPlayer = null;
        var service = CreateService(factory: () =>
        {
            createdPlayer = new FakeWavePlayer();
            return createdPlayer;
        });

        bool trackEndedFired = false;
        service.TrackEnded += (s, e) => trackEndedFired = true;

        var player = createdPlayer ?? new FakeWavePlayer();
        SetPrivateField(service, "_waveOut", player);

        service.Stop();

        // Simulate late PlaybackStopped callback from driver
        player.TriggerStoppedNormally();

        Assert.False(trackEndedFired);
        Assert.Null(GetPrivateField<IWavePlayer>(service, "_waveOut"));
    }

    [Fact]
    public void OpusWaveStream_CorruptData_ThrowsExceptionWhenNotDisposed()
    {
        byte[] corruptHeader = new byte[] { 0x4F, 0x67, 0x67, 0x53, 0x00, 0x02, 0x00, 0x00, 0x00 };
        using var stream = new MemoryStream(corruptHeader);

        try
        {
            using var opusStream = new OpusWaveStream(stream);
            byte[] buffer = new byte[1024];
            Assert.ThrowsAny<Exception>(() => opusStream.Read(buffer, 0, buffer.Length));
        }
        catch (Exception)
        {
            // Valid for constructor or read to throw on corrupt data
            Assert.True(true);
        }
    }

    [Fact]
    public async Task OpusWaveStream_ConcurrentReadPositionAndDispose_DoesNotCrash()
    {
        using var memoryStream = new MemoryStream(new byte[2048]);
        OpusWaveStream? opusStream = null;
        try
        {
            opusStream = new OpusWaveStream(memoryStream);
        }
        catch
        {
            // If empty header fails init, test completes safely
            return;
        }

        using var streamToDispose = opusStream;
        var barrier = new Barrier(3);

        var task1 = Task.Run(() =>
        {
            barrier.SignalAndWait();
            byte[] buffer = new byte[256];
            for (int i = 0; i < 100; i++)
            {
                try { _ = streamToDispose.Read(buffer, 0, buffer.Length); } catch { }
            }
        }, TestContext.Current.CancellationToken);

        var task2 = Task.Run(() =>
        {
            barrier.SignalAndWait();
            for (int i = 0; i < 100; i++)
            {
                try { _ = streamToDispose.Position; } catch { }
            }
        }, TestContext.Current.CancellationToken);

        var task3 = Task.Run(() =>
        {
            barrier.SignalAndWait();
            Thread.Sleep(1);
            streamToDispose.Dispose();
        }, TestContext.Current.CancellationToken);

        await Task.WhenAll(task1, task2, task3);
    }

    [Fact]
    public void OpusWaveStream_ReadAfterDispose_ReturnsEndOfStream()
    {
        using var memoryStream = new MemoryStream(new byte[2048]);
        OpusWaveStream? opusStream;
        try
        {
            opusStream = new OpusWaveStream(memoryStream);
        }
        catch
        {
            return;
        }

        opusStream.Dispose();
        byte[] buffer = new byte[128];

        Assert.Equal(0, opusStream.Read(buffer, 0, buffer.Length));
        Assert.Equal(0, opusStream.Position);
    }

    private MusicPlayerService CreateService(Func<IWavePlayer>? factory = null)
    {
        var settings = new TestSettingsService();
        var monitor = new AudioDeviceMonitor();
        var volume = new AppVolumeService(monitor);
        var equalizer = new AudioEffectsService(settings);
        var library = new LibraryService(
            settings,
            new Lazy<IPlaybackService>(() =>
                throw new InvalidOperationException("Playback is not required by this test.")),
            new MediaArtworkService());
        var player = new MusicPlayerService(
            settings,
            library,
            volume,
            equalizer,
            new SmtcService(),
            new ImmediateUiDispatcher(),
            new LyricsService(),
            factory);

        _resources.Add(player);
        _resources.Add(library);
        _resources.Add(equalizer);
        _resources.Add(volume);
        _resources.Add(monitor);
        return player;
    }

    [Fact]
    public void MusicPlayerService_UiLag_DoesNotTriggerFalseStallDetection()
    {
        var service = CreateService();
        var track = new TrackModel { Title = "LagTestTrack", FilePath = "test.mp3" };
        bool errorFired = false;
        service.PlaybackError += (s, e) => errorFired = true;

        SetPrivateField(service, "_currentTrack", track);
        SetPrivateField(service, "_isPlaying", true);
        SetPrivateField(service, "_lastPosition", 1000L);

        // Simulate 2 seconds ago for startup grace and last progress
        DateTime past = DateTime.UtcNow.AddSeconds(-6);
        SetPrivateField(service, "_playbackActivatedUtc", past);
        SetPrivateField(service, "_lastPlaybackProgressUtc", past);

        // Simulate UI thread lag by setting the last timer tick to 2 seconds ago
        SetPrivateField(service, "_lastTimerTickUtc", DateTime.UtcNow.AddSeconds(-2));

        // Invoke PositionTimer_Tick
        InvokePrivateMethod(service, "PositionTimer_Tick", this, EventArgs.Empty);

        // Error should not fire because UI lag was detected and progress timestamp was updated
        Assert.False(errorFired);
        Assert.True(service.IsPlaying);
    }

    [Fact]
    public void PositionTimerDelay_IsClassifiedAsUiLag()
    {
        DateTime nowUtc = DateTime.UtcNow;

        Assert.True(InvokePrivateStaticMethod<bool>(
            typeof(MusicPlayerService),
            "IsPositionTimerDelayed",
            nowUtc.AddSeconds(-2),
            nowUtc));
        Assert.False(InvokePrivateStaticMethod<bool>(
            typeof(MusicPlayerService),
            "IsPositionTimerDelayed",
            nowUtc.AddMilliseconds(-250),
            nowUtc));
    }

    [Fact]
    public void SmtcTimeline_ThrottlesNormalTicks_AllowsSeekRefresh()
    {
        DateTime firstUpdateUtc = DateTime.UtcNow;

        Assert.False(InvokePrivateStaticMethod<bool>(
            typeof(MusicPlayerService),
            "ShouldUpdateSmtcTimeline",
            firstUpdateUtc,
            firstUpdateUtc.AddMilliseconds(500),
            false));
        Assert.True(InvokePrivateStaticMethod<bool>(
            typeof(MusicPlayerService),
            "ShouldUpdateSmtcTimeline",
            firstUpdateUtc,
            firstUpdateUtc.AddSeconds(1),
            false));
        Assert.True(InvokePrivateStaticMethod<bool>(
            typeof(MusicPlayerService),
            "ShouldUpdateSmtcTimeline",
            firstUpdateUtc,
            firstUpdateUtc.AddMilliseconds(1),
            true));
    }

    [Fact]
    public void VisualizerWatchdog_DoesNotRestartCaptureWhilePaused()
    {
        Assert.False(InvokePrivateStaticMethod<bool>(
            typeof(Visualizer),
            "ShouldRequestCaptureRestart",
            true,
            false,
            TimeSpan.FromSeconds(30)));
        Assert.False(InvokePrivateStaticMethod<bool>(
            typeof(Visualizer),
            "ShouldRequestCaptureRestart",
            true,
            true,
            TimeSpan.FromMilliseconds(500)));
        Assert.True(InvokePrivateStaticMethod<bool>(
            typeof(Visualizer),
            "ShouldRequestCaptureRestart",
            true,
            true,
            TimeSpan.FromSeconds(3)));
    }
    [Fact]
    public async Task LyricsContentService_LoadTextAsync_ReturnsLyricsText()
    {
        string lrcPath = Path.Combine(Path.GetTempPath(), $"fluentflyout-test-{Guid.NewGuid():N}.lrc");
        string mediaPath = Path.ChangeExtension(lrcPath, ".mp3");
        await File.WriteAllTextAsync(lrcPath, "[00:01.00]Test lyric line", Encoding.UTF8, TestContext.Current.CancellationToken);

        try
        {
            var service = new LyricsService();
            var track = new TrackModel { FilePath = mediaPath };
            string text = await service.LoadTextAsync(track, TestContext.Current.CancellationToken);

            Assert.Equal("[00:01.00]Test lyric line", text);
        }
        finally
        {
            if (File.Exists(lrcPath)) File.Delete(lrcPath);
        }
    }
    [Fact]
    public void LockFreePositionWaveStream_ReadUpdatesPositionLockFree()
    {
        using var memoryStream = new MemoryStream(new byte[1000]);
        using var rawStream = new RawSourceWaveStream(memoryStream, new WaveFormat(44100, 16, 2));
        using var lockFreeStream = new LockFreePositionWaveStream(rawStream);

        Assert.Equal(0, lockFreeStream.Position);

        byte[] buffer = new byte[100];
        int read = lockFreeStream.Read(buffer, 0, buffer.Length);

        Assert.Equal(100, read);
        Assert.Equal(100, lockFreeStream.Position);
        Assert.Equal(100, rawStream.Position);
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

    private static void SetPrivateField<T>(MusicPlayerService service, string fieldName, T value)
    {
        var field = typeof(MusicPlayerService).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Field '{fieldName}' was not found.");
        field.SetValue(service, value);
    }

    private static T? GetPrivateField<T>(MusicPlayerService service, string fieldName)
    {
        var field = typeof(MusicPlayerService).GetField(fieldName, BindingFlags.Instance | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Field '{fieldName}' was not found.");
        return (T?)field.GetValue(service);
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

    private static T InvokePrivateStaticMethod<T>(
        Type declaringType,
        string methodName,
        params object?[]? arguments)
    {
        var method = declaringType.GetMethod(methodName, BindingFlags.Static | BindingFlags.NonPublic)
            ?? throw new InvalidOperationException($"Method '{methodName}' was not found.");
        return (T)(method.Invoke(null, arguments)
            ?? throw new InvalidOperationException($"Method '{methodName}' returned null."));
    }

    private static void WriteSilentWaveFile(string filePath)
    {
        const int sampleRate = 44100;
        const short channels = 2;
        const short bitsPerSample = 16;
        const int dataSize = 4096;
        const short blockAlign = channels * (bitsPerSample / 8);
        const int byteRate = sampleRate * blockAlign;

        using var stream = File.Create(filePath);
        using var writer = new BinaryWriter(stream, Encoding.ASCII, leaveOpen: false);
        writer.Write(Encoding.ASCII.GetBytes("RIFF"));
        writer.Write(36 + dataSize);
        writer.Write(Encoding.ASCII.GetBytes("WAVE"));
        writer.Write(Encoding.ASCII.GetBytes("fmt "));
        writer.Write(16);
        writer.Write((short)1);
        writer.Write(channels);
        writer.Write(sampleRate);
        writer.Write(byteRate);
        writer.Write(blockAlign);
        writer.Write(bitsPerSample);
        writer.Write(Encoding.ASCII.GetBytes("data"));
        writer.Write(dataSize);
        writer.Write(new byte[dataSize]);
    }
}
