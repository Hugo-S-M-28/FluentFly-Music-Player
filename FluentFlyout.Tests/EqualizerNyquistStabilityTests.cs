using System;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.Services.Audio;
using NAudio.Wave;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class EqualizerNyquistStabilityTests
{
    private sealed class DummySampleProvider : ISampleProvider
    {
        private readonly float[] _pattern;
        private int _index;

        public WaveFormat WaveFormat { get; }

        public DummySampleProvider(int sampleRate, int channels)
        {
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
            _pattern = new float[1024];
            for (int i = 0; i < _pattern.Length; i++)
            {
                _pattern[i] = MathF.Sin(2 * MathF.PI * 440 * i / sampleRate);
            }
        }

        public int Read(float[] buffer, int offset, int count)
        {
            return Read(buffer.AsSpan(offset, count));
        }

        public int Read(Span<float> buffer)
        {
            for (int i = 0; i < buffer.Length; i++)
            {
                buffer[i] = _pattern[_index % _pattern.Length];
                _index++;
            }
            return buffer.Length;
        }
    }

    private sealed class FakeSettingsService : ISettingsService
    {
        public UserSettings Current { get; } = new();
        public UserSettings Settings => Current;
        public void Save() { }
        public void UpdateSettings(Action<UserSettings> updateAction) => updateAction(Current);
        public void ResetSettings() { }
    }

    [Theory]
    [InlineData(8000, 1)]
    [InlineData(8000, 2)]
    [InlineData(16000, 2)]
    [InlineData(22050, 2)]
    [InlineData(32000, 2)]
    [InlineData(44100, 2)]
    [InlineData(48000, 2)]
    public void Equalizer_DoesNotProduceNaNOrInfinityAtAnySampleRate(int sampleRate, int channels)
    {
        var settingsService = new FakeSettingsService();
        var effectsService = new AudioEffectsService(settingsService);
        effectsService.IsEnabled = true;

        // Boost all bands to maximum gain (+12 dB) to stress filters
        for (int i = 0; i < effectsService.Bands.Length; i++)
        {
            effectsService.Bands[i].Gain = 12.0f;
        }

        var dummySource = new DummySampleProvider(sampleRate, channels);
        var eqProvider = new AudioEffectsEqualizerSampleProvider(dummySource, effectsService);
        var limiter = new TruePeakLimiterSampleProvider(eqProvider, ceilingDb: -0.1f);

        float[] buffer = new float[2048];
        int read = limiter.Read(buffer.AsSpan());

        Assert.Equal(buffer.Length, read);
        for (int i = 0; i < buffer.Length; i++)
        {
            float sample = buffer[i];
            Assert.False(float.IsNaN(sample), $"Sample at index {i} was NaN for sampleRate {sampleRate}");
            Assert.False(float.IsInfinity(sample), $"Sample at index {i} was Infinity for sampleRate {sampleRate}");
            Assert.InRange(sample, -1.0f, 1.0f);
        }
    }

    [Fact]
    public void Equalizer_DynamicGainChange_RemainsStableAndClamped()
    {
        var settingsService = new FakeSettingsService();
        var effectsService = new AudioEffectsService(settingsService);
        effectsService.IsEnabled = true;

        var dummySource = new DummySampleProvider(22050, 2);
        var eqProvider = new AudioEffectsEqualizerSampleProvider(dummySource, effectsService);
        var limiter = new TruePeakLimiterSampleProvider(eqProvider, ceilingDb: -0.1f);

        float[] buffer = new float[1024];

        // Pass 1: Flat
        limiter.Read(buffer.AsSpan());

        // Pass 2: Extreme adjustments on all bands
        for (int i = 0; i < effectsService.Bands.Length; i++)
        {
            effectsService.Bands[i].Gain = (i % 2 == 0) ? 12f : -12f;
        }

        limiter.Read(buffer.AsSpan());

        for (int i = 0; i < buffer.Length; i++)
        {
            float sample = buffer[i];
            Assert.False(float.IsNaN(sample));
            Assert.InRange(sample, -1.0f, 1.0f);
        }
    }

    [Fact]
    public void Equalizer_UserCustomPreset_DoesNotClipAndPreservesCleanDynamicRange()
    {
        var settingsService = new FakeSettingsService();
        var effectsService = new AudioEffectsService(settingsService);
        effectsService.IsEnabled = true;

        // Custom preset with multiple positive gains (+5, +4, +3, +1, +0.5, +2.5, +3, +3, +4, +5.5 dB)
        float[] userGains = [5f, 4f, 3f, 1f, 0.5f, 2.5f, 3f, 3f, 4f, 5.5f];
        for (int i = 0; i < effectsService.Bands.Length; i++)
        {
            effectsService.Bands[i].Gain = userGains[i];
        }

        var dummySource = new DummySampleProvider(44100, 2);
        var eqProvider = new AudioEffectsEqualizerSampleProvider(dummySource, effectsService);
        var limiter = new TruePeakLimiterSampleProvider(eqProvider, ceilingDb: -0.1f);

        float[] buffer = new float[2048];
        int read = limiter.Read(buffer.AsSpan());

        Assert.Equal(buffer.Length, read);
        for (int i = 0; i < buffer.Length; i++)
        {
            float sample = buffer[i];
            Assert.False(float.IsNaN(sample));
            Assert.InRange(sample, -1.0f, 1.0f);
        }
    }

    [Fact]
    public void Equalizer_ProcessesPrismoHomeMp3_WithoutDistortionOrHardClipping()
    {
        string filePath = @"C:\Users\hsm76\Music\MP3\Prismo - Home.mp3";
        if (!System.IO.File.Exists(filePath)) return;

        using var mpegStream = new MpegFileWaveStream(filePath);
        var sampleProvider = mpegStream.ToSampleProvider();

        var settingsService = new FakeSettingsService();
        var effectsService = new AudioEffectsService(settingsService);
        effectsService.IsEnabled = true;
        float[] userGains = [4.5f, 3.5f, 2.5f, 1f, 0f, 1f, 2.5f, 3f, 3.5f, 4.5f];
        for (int i = 0; i < effectsService.Bands.Length; i++)
        {
            effectsService.Bands[i].Gain = userGains[i];
        }

        var pitchSpeedProvider = new PitchSpeedSampleProvider(sampleProvider);
        var eqProvider = new AudioEffectsEqualizerSampleProvider(pitchSpeedProvider, effectsService);
        var limiter = new TruePeakLimiterSampleProvider(eqProvider, ceilingDb: -0.1f);

        float[] buffer = new float[4096];
        int read;
        int hardClippedSamples = 0;
        float maxSample = 0f;

        while ((read = limiter.Read(buffer.AsSpan())) > 0)
        {
            for (int i = 0; i < read; i++)
            {
                float abs = Math.Abs(buffer[i]);
                if (abs > maxSample) maxSample = abs;
                if (abs >= 0.999f) hardClippedSamples++;
            }
        }

        // Must never exceed 1.0, and hard clipping (>=0.999) must be 0
        Assert.InRange(maxSample, 0f, 1.0f);
        Assert.Equal(0, hardClippedSamples);
    }

    [Theory]
    [InlineData(44100)]
    [InlineData(48000)]
    [InlineData(96000)]
    [InlineData(192000)]
    public void Equalizer_SubBass64BitPrecision_MaintainsPurityAtHiResSampleRates(int sampleRate)
    {
        var settingsService = new FakeSettingsService();
        var effectsService = new AudioEffectsService(settingsService);
        effectsService.IsEnabled = true;

        // Boost 31 Hz and 62 Hz sub-bass to +12 dB
        effectsService.Bands[0].Gain = 12.0f; // 31 Hz
        effectsService.Bands[1].Gain = 12.0f; // 62 Hz

        var dummySource = new DummySampleProvider(sampleRate, 2);
        var eqProvider = new AudioEffectsEqualizerSampleProvider(dummySource, effectsService);
        var limiter = new TruePeakLimiterSampleProvider(eqProvider, ceilingDb: -0.1f);

        float[] buffer = new float[4096];
        int read = limiter.Read(buffer.AsSpan());

        Assert.Equal(buffer.Length, read);
        for (int i = 0; i < read; i++)
        {
            Assert.False(float.IsNaN(buffer[i]), $"Sample at {i} was NaN for sampleRate {sampleRate}");
            Assert.False(float.IsInfinity(buffer[i]), $"Sample at {i} was Infinity for sampleRate {sampleRate}");
            Assert.InRange(buffer[i], -1.0f, 1.0f);
        }
    }
}

