using System;
using FluentFlyoutWPF.Services.Audio;
using NAudio.Wave;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class AudioMetricsTests
{
    private sealed class SignalSampleProvider : ISampleProvider
    {
        private readonly float[] _buffer;
        private int _position;

        public WaveFormat WaveFormat { get; }

        public SignalSampleProvider(int sampleRate, int channels, float[] samples)
        {
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
            _buffer = samples;
        }

        public int Read(float[] buffer, int offset, int count)
        {
            return Read(buffer.AsSpan(offset, count));
        }

        public int Read(Span<float> buffer)
        {
            int toCopy = Math.Min(buffer.Length, _buffer.Length - _position);
            if (toCopy <= 0) return 0;

            _buffer.AsSpan(_position, toCopy).CopyTo(buffer);
            _position += toCopy;
            return toCopy;
        }
    }

    [Fact]
    public void AudioMetrics_FullScaleSineWave_MeasuresAccuratePeakAndRms()
    {
        int sampleRate = 48000;
        int channels = 2;
        int length = sampleRate; // 1 second
        float[] signal = new float[length * channels];

        // 1 kHz sine wave at 0 dBFS (amplitude 1.0)
        for (int i = 0; i < length; i++)
        {
            float val = MathF.Sin(2.0f * MathF.PI * 1000.0f * i / sampleRate);
            signal[i * 2] = val;
            signal[i * 2 + 1] = val;
        }

        var source = new SignalSampleProvider(sampleRate, channels, signal);
        var metrics = new AudioMetricsSampleProvider(source, windowMs: 200.0f);

        float[] buffer = new float[4096];
        while (metrics.Read(buffer.AsSpan()) > 0) { }

        var current = metrics.CurrentMetrics;

        // Peak of pure 1.0 sine wave is 0 dBFS (within 0.1 dB)
        Assert.InRange(current.PeakLeftDb, -0.2f, 0.1f);
        Assert.InRange(current.PeakRightDb, -0.2f, 0.1f);

        // RMS of pure sine wave is 1/sqrt(2) ≈ -3.01 dBFS (within 0.3 dB)
        Assert.InRange(current.RmsLeftDb, -3.3f, -2.8f);
        Assert.InRange(current.RmsRightDb, -3.3f, -2.8f);

        // LUFS should be a realistic finite reading (typically -3 to 0 LUFS for full-scale 1kHz)
        Assert.False(float.IsNaN(current.MomentaryLufs));
        Assert.InRange(current.MomentaryLufs, -6.0f, 2.0f);
    }

    [Fact]
    public void AudioMetrics_Silence_MeasuresMutedLevels()
    {
        int sampleRate = 44100;
        int channels = 2;
        float[] signal = new float[sampleRate * channels]; // all zeros

        var source = new SignalSampleProvider(sampleRate, channels, signal);
        var metrics = new AudioMetricsSampleProvider(source, windowMs: 200.0f);

        float[] buffer = new float[4096];
        while (metrics.Read(buffer.AsSpan()) > 0) { }

        var current = metrics.CurrentMetrics;

        Assert.Equal(-96.0f, current.PeakLeftDb);
        Assert.Equal(-96.0f, current.PeakRightDb);
        Assert.Equal(-96.0f, current.RmsLeftDb);
        Assert.Equal(-96.0f, current.RmsRightDb);
        Assert.Equal(-96.0f, current.MomentaryLufs);
    }
}
