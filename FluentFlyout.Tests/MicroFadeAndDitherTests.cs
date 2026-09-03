// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using FluentFlyoutWPF.Services.Audio;
using NAudio.Wave;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class MicroFadeAndDitherTests
{
    private sealed class ConstantSampleProvider : ISampleProvider
    {
        private readonly float _value;
        public WaveFormat WaveFormat { get; }

        public ConstantSampleProvider(float value = 1.0f, int sampleRate = 48000, int channels = 2)
        {
            _value = value;
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
        }

        public int Read(float[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public int Read(Span<float> buffer)
        {
            buffer.Fill(_value);
            return buffer.Length;
        }
    }

    [Fact]
    public void MicroFade_FadeOut_RampsSmoothlyToZeroWithoutDiscontinuities()
    {
        var source = new ConstantSampleProvider(value: 1.0f, sampleRate: 48000, channels: 2);
        var microFade = new MicroFadeSampleProvider(source, fadeDurationMs: 4.0f);

        // Pass 1: Steady
        float[] buffer = new float[384]; // 192 stereo frames
        int read1 = microFade.Read(buffer);
        Assert.Equal(buffer.Length, read1);
        Assert.Equal(1.0f, buffer[0]);

        // Trigger Fade Out
        microFade.StartFadeOut();
        int read2 = microFade.Read(buffer);
        Assert.Equal(buffer.Length, read2);

        // Ensure monotonicity and smooth decrease to zero
        for (int i = 0; i < buffer.Length - 2; i += 2)
        {
            Assert.True(buffer[i] >= buffer[i + 2], $"Discontinuity at sample {i}: {buffer[i]} < {buffer[i + 2]}");
            Assert.InRange(buffer[i], 0.0f, 1.0f);
        }

        // End of fade should be 0.0
        Assert.Equal(0.0f, buffer[^1]);
        Assert.Equal(MicroFadeSampleProvider.FadeState.Silent, microFade.CurrentState);
    }

    [Fact]
    public void MicroFade_FadeIn_RampsSmoothlyFromZeroToFullScale()
    {
        var source = new ConstantSampleProvider(value: 1.0f, sampleRate: 48000, channels: 2);
        var microFade = new MicroFadeSampleProvider(source, fadeDurationMs: 4.0f);

        // First fade out to silent
        microFade.StartFadeOut();
        float[] buffer = new float[384];
        microFade.Read(buffer);
        Assert.Equal(MicroFadeSampleProvider.FadeState.Silent, microFade.CurrentState);

        // Trigger Fade In
        microFade.StartFadeIn();
        int read = microFade.Read(buffer);
        Assert.Equal(buffer.Length, read);

        // Ensure monotonicity and smooth increase to 1.0
        for (int i = 0; i < buffer.Length - 2; i += 2)
        {
            Assert.True(buffer[i] <= buffer[i + 2], $"Discontinuity at sample {i}: {buffer[i]} > {buffer[i + 2]}");
            Assert.InRange(buffer[i], 0.0f, 1.0f);
        }

        // End of fade should be 1.0
        Assert.Equal(1.0f, buffer[^1]);
        Assert.Equal(MicroFadeSampleProvider.FadeState.Steady, microFade.CurrentState);
    }

    [Fact]
    public void Dither_GeneratesTriangularDistribution_WithinAmplitudeBounds()
    {
        var silence = new ConstantSampleProvider(value: 0.0f, sampleRate: 48000, channels: 2);
        var dither = new DitherSampleProvider(silence, targetBitDepth: 16);

        float[] buffer = new float[4096];
        int read = dither.Read(buffer);
        Assert.Equal(buffer.Length, read);

        float maxLsb = 1.0f / MathF.Pow(2.0f, 15); // 1 LSB for 16-bit
        float maxObserved = 0f;
        double sum = 0;

        for (int i = 0; i < buffer.Length; i++)
        {
            float abs = Math.Abs(buffer[i]);
            if (abs > maxObserved) maxObserved = abs;
            sum += buffer[i];

            // TPDF dither is strictly bounded by [-1 LSB, +1 LSB]
            Assert.InRange(buffer[i], -maxLsb * 1.05f, maxLsb * 1.05f);
        }

        // DC offset of dither should be approximately 0.0
        double mean = sum / buffer.Length;
        Assert.InRange(mean, -maxLsb * 0.1f, maxLsb * 0.1f);
    }
}
