// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Linq;
using FluentFlyoutWPF.Services.Audio;
using NAudio.Wave;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class DitherSampleProviderTests
{
    private sealed class ZeroSampleProvider : ISampleProvider
    {
        public WaveFormat WaveFormat { get; }

        public ZeroSampleProvider(int sampleRate = 48000, int channels = 2)
        {
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
        }

        public int Read(float[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public int Read(Span<float> buffer)
        {
            buffer.Clear();
            return buffer.Length;
        }
    }

    [Fact]
    public void Dither_GeneratesTriangularNoiseWithinLSBRange()
    {
        var zeroSource = new ZeroSampleProvider(48000, 2);
        // 16-bit dither: 1 LSB = 1 / 32768 ≈ 3.0517e-5
        var dither = new DitherSampleProvider(zeroSource, targetBitDepth: 16);

        float[] buffer = new float[4096];
        int read = dither.Read(buffer.AsSpan());

        Assert.Equal(buffer.Length, read);

        float maxLsb = 1.0f / 32768.0f;
        for (int i = 0; i < read; i++)
        {
            // TPDF is within [-1 LSB, +1 LSB]
            Assert.InRange(buffer[i], -maxLsb * 1.05f, maxLsb * 1.05f);
        }

        // Noise mean should be very close to 0 (unbiased)
        double mean = buffer.Average();
        Assert.InRange(mean, -maxLsb * 0.2, maxLsb * 0.2);
    }

    [Fact]
    public void Dither_WhenDisabled_OutputsCleanZeroes()
    {
        var zeroSource = new ZeroSampleProvider(48000, 2);
        var dither = new DitherSampleProvider(zeroSource, targetBitDepth: 24)
        {
            IsEnabled = false
        };

        float[] buffer = new float[512];
        int read = dither.Read(buffer.AsSpan());

        Assert.Equal(buffer.Length, read);
        Assert.All(buffer, s => Assert.Equal(0.0f, s));
    }
}
