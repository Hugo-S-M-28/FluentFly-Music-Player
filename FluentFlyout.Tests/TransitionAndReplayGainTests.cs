using System;
using FluentFlyoutWPF.Services.Audio;
using NAudio.Wave;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class TransitionAndReplayGainTests
{
    private sealed class ConstantSampleProvider : ISampleProvider
    {
        private readonly float _value;
        public WaveFormat WaveFormat { get; }

        public ConstantSampleProvider(int sampleRate, int channels, float value)
        {
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
            _value = value;
        }

        public int Read(float[] buffer, int offset, int count)
        {
            return Read(buffer.AsSpan(offset, count));
        }

        public int Read(Span<float> buffer)
        {
            buffer.Fill(_value);
            return buffer.Length;
        }
    }

    [Fact]
    public void ReplayGain_AppliesTrackGainAndAntiClipping()
    {
        var source = new ConstantSampleProvider(48000, 2, 0.5f);
        var rgProvider = new ReplayGainSampleProvider(source);

        // +6 dB boost on track with peak 1.0 -> effective gain ~ 2.0, but capped at 1.0 / peak = 1.0 if anti-clipping
        rgProvider.SetTrackGain(6.0f, peakLinear: 1.0f);
        rgProvider.PreventClipping = true;

        float[] buffer = new float[1024];
        rgProvider.Read(buffer.AsSpan());

        // Since peak is 1.0, max safe gain is 1.0, so 0.5 * 1.0 = 0.5
        Assert.InRange(buffer[500], 0.49f, 0.51f);

        // Disable anti-clipping: should ramp to full +6 dB (factor ~1.995 -> 0.5 * 1.995 ≈ 1.0)
        rgProvider.PreventClipping = false;
        rgProvider.Read(buffer.AsSpan()); // Ramp buffer
        rgProvider.Read(buffer.AsSpan()); // Steady state buffer
        Assert.InRange(buffer[500], 0.98f, 1.02f);
    }

    [Fact]
    public void Crossfade_EqualPower_PreservesTotalEnergy()
    {
        int sampleRate = 48000;
        int channels = 2;
        var sourceA = new ConstantSampleProvider(sampleRate, channels, 1.0f);
        var sourceB = new ConstantSampleProvider(sampleRate, channels, 1.0f);

        var crossfade = new CrossfadeSampleProvider(sourceA)
        {
            Curve = CrossfadeCurve.EqualPower
        };

        crossfade.StartCrossfade(sourceB, durationSeconds: 0.1f); // 4800 frames
        Assert.True(crossfade.IsCrossfading);

        float[] buffer = new float[4800 * channels];
        int read = crossfade.Read(buffer.AsSpan());

        Assert.Equal(buffer.Length, read);

        // At midpoint of equal-power crossfade (t = 0.5, angle = pi/4):
        // gainA = cos(pi/4) ≈ 0.7071, gainB = sin(pi/4) ≈ 0.7071
        // sample = 1.0 * 0.7071 + 1.0 * 0.7071 ≈ 1.4142
        // energy = gainA^2 + gainB^2 = 0.5 + 0.5 = 1.0 (constant acoustic power)
        int midIdx = (buffer.Length / 2);
        Assert.InRange(buffer[midIdx], 1.35f, 1.45f);

        // After completion, source should be sourceB
        Assert.False(crossfade.IsCrossfading);
    }
}
