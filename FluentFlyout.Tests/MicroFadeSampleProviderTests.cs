// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using FluentFlyoutWPF.Services.Audio;
using NAudio.Wave;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class MicroFadeSampleProviderTests
{
    private sealed class ConstantSampleProvider : ISampleProvider
    {
        private readonly float _value;
        public WaveFormat WaveFormat { get; }

        public ConstantSampleProvider(int sampleRate = 48000, int channels = 2, float value = 1.0f)
        {
            WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
            _value = value;
        }

        public int Read(float[] buffer, int offset, int count) => Read(buffer.AsSpan(offset, count));

        public int Read(Span<float> buffer)
        {
            buffer.Fill(_value);
            return buffer.Length;
        }
    }

    [Fact]
    public void SteadyState_PassesSamplesUnchanged()
    {
        var source = new ConstantSampleProvider(48000, 2, 0.75f);
        var fader = new MicroFadeSampleProvider(source, fadeDurationMs: 4.0f);

        Assert.Equal(MicroFadeSampleProvider.FadeState.Steady, fader.CurrentState);

        float[] buffer = new float[512];
        int read = fader.Read(buffer.AsSpan());

        Assert.Equal(buffer.Length, read);
        for (int i = 0; i < read; i++)
        {
            Assert.Equal(0.75f, buffer[i]);
        }
    }

    [Fact]
    public void FadeOut_RampsSmoothlyToZeroAndSilencesOutput()
    {
        var source = new ConstantSampleProvider(48000, 2, 1.0f);
        var fader = new MicroFadeSampleProvider(source, fadeDurationMs: 4.0f); // 192 frames = 384 samples

        fader.StartFadeOut();
        Assert.Equal(MicroFadeSampleProvider.FadeState.FadingOut, fader.CurrentState);

        float[] buffer = new float[384]; // exactly fade duration
        int read = fader.Read(buffer.AsSpan());

        Assert.Equal(buffer.Length, read);

        // First sample should be close to 1.0
        Assert.InRange(buffer[0], 0.95f, 1.0f);
        // Middle sample should be around 0.5 (half-cosine curve)
        Assert.InRange(buffer[192], 0.40f, 0.60f);
        // Last sample of fade should reach 0.0
        Assert.InRange(buffer[382], 0.0f, 0.05f);

        // Next read must be completely silent
        float[] silentBuffer = new float[128];
        fader.Read(silentBuffer.AsSpan());
        Assert.All(silentBuffer, s => Assert.Equal(0.0f, s));
        Assert.Equal(MicroFadeSampleProvider.FadeState.Silent, fader.CurrentState);
    }

    [Fact]
    public void FadeIn_RampsSmoothlyFromZeroToUnityGain()
    {
        var source = new ConstantSampleProvider(48000, 2, 1.0f);
        var fader = new MicroFadeSampleProvider(source, fadeDurationMs: 4.0f);

        // Start in silent / fade-in
        fader.StartFadeOut();
        float[] drain = new float[512];
        fader.Read(drain.AsSpan());
        Assert.Equal(MicroFadeSampleProvider.FadeState.Silent, fader.CurrentState);

        fader.StartFadeIn();
        Assert.Equal(MicroFadeSampleProvider.FadeState.FadingIn, fader.CurrentState);

        float[] buffer = new float[384];
        int read = fader.Read(buffer.AsSpan());

        Assert.Equal(buffer.Length, read);
        // First sample should start at or near 0
        Assert.InRange(buffer[0], 0.0f, 0.05f);
        // Middle sample around 0.5
        Assert.InRange(buffer[192], 0.40f, 0.60f);
        // End of fade reaches 1.0
        Assert.InRange(buffer[382], 0.95f, 1.0f);

        // Afterwards, state is Steady
        Assert.Equal(MicroFadeSampleProvider.FadeState.Steady, fader.CurrentState);
    }

    [Fact]
    public void Reset_RestoresImmediateFullGain()
    {
        var source = new ConstantSampleProvider(48000, 2, 0.8f);
        var fader = new MicroFadeSampleProvider(source, fadeDurationMs: 4.0f);

        fader.StartFadeOut();
        float[] buffer = new float[100];
        fader.Read(buffer.AsSpan());

        fader.Reset();
        Assert.Equal(MicroFadeSampleProvider.FadeState.Steady, fader.CurrentState);

        float[] readBuffer = new float[100];
        fader.Read(readBuffer.AsSpan());
        Assert.All(readBuffer, s => Assert.Equal(0.8f, s));
    }
}
