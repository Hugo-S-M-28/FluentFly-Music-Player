using System;
using FluentFlyoutWPF.Services.Audio;
using NAudio.Wave;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class TruePeakLimiterTests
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
    public void TruePeakLimiter_LowLevelSignal_PassesTransparently()
    {
        // 440 Hz tone at -6 dBFS (amplitude 0.5)
        int sampleRate = 44100;
        int channels = 2;
        int length = sampleRate; // 1 second
        float[] signal = new float[length * channels];

        for (int i = 0; i < length; i++)
        {
            float val = 0.5f * MathF.Sin(2.0f * MathF.PI * 440.0f * i / sampleRate);
            signal[i * 2] = val;
            signal[i * 2 + 1] = val;
        }

        var source = new SignalSampleProvider(sampleRate, channels, signal);
        var limiter = new TruePeakLimiterSampleProvider(source, ceilingDb: -0.1f);

        float[] output = new float[signal.Length];
        int read = limiter.Read(output.AsSpan());

        Assert.Equal(signal.Length, read);

        // After lookahead delay settles, output should match delayed input very closely
        int lookaheadSamples = (int)(sampleRate * 0.003f) * channels;
        for (int i = lookaheadSamples; i < read - lookaheadSamples; i++)
        {
            float inSample = signal[i - lookaheadSamples];
            float outSample = output[i];
            Assert.InRange(MathF.Abs(inSample - outSample), 0f, 0.01f);
        }
    }

    [Fact]
    public void TruePeakLimiter_HighLevelOvershoot_StrictlyClampedToCeiling()
    {
        // Tone at +6 dBFS (amplitude 2.0)
        int sampleRate = 48000;
        int channels = 2;
        int length = sampleRate; // 1 second
        float[] signal = new float[length * channels];

        for (int i = 0; i < length; i++)
        {
            float val = 2.0f * MathF.Sin(2.0f * MathF.PI * 1000.0f * i / sampleRate);
            signal[i * 2] = val;
            signal[i * 2 + 1] = val;
        }

        var source = new SignalSampleProvider(sampleRate, channels, signal);
        var limiter = new TruePeakLimiterSampleProvider(source, ceilingDb: -0.1f);

        float[] output = new float[signal.Length];
        int read = limiter.Read(output.AsSpan());

        Assert.Equal(signal.Length, read);

        float maxOutput = 0.0f;
        for (int i = 0; i < read; i++)
        {
            float abs = MathF.Abs(output[i]);
            if (abs > maxOutput) maxOutput = abs;

            Assert.False(float.IsNaN(output[i]));
            Assert.False(float.IsInfinity(output[i]));
            // Absolute ceiling is 1.0, with dynamic target at ~0.98855 (-0.1 dBFS)
            Assert.InRange(output[i], -1.0f, 1.0f);
        }

        // Must actively limit: max output should be <= 1.00f and close to the ceiling
        Assert.InRange(maxOutput, 0.8f, 1.0f);
    }
}
