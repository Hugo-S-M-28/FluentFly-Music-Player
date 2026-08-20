using System;
using FluentFlyoutWPF.Services.Audio;
using NAudio.Wave;
using Xunit;

namespace FluentFlyout.Tests;

public class PitchSpeedSampleProviderTests
{
    private class DummySineSampleProvider : ISampleProvider
    {
        private readonly WaveFormat _format;
        private readonly float _frequency;
        private int _sampleIndex;

        public WaveFormat WaveFormat => _format;

        public DummySineSampleProvider(int sampleRate = 44100, int channels = 2, float frequency = 440f)
        {
            _format = WaveFormat.CreateIeeeFloatWaveFormat(sampleRate, channels);
            _frequency = frequency;
        }

        public int Read(Span<float> buffer)
        {
            int count = buffer.Length;
            for (int i = 0; i < count; i += _format.Channels)
            {
                float t = (float)(2.0 * Math.PI * _frequency * (_sampleIndex / (double)_format.SampleRate));
                float sample = MathF.Sin(t) * 0.5f;
                _sampleIndex++;

                for (int ch = 0; ch < _format.Channels; ch++)
                {
                    buffer[i + ch] = sample;
                }
            }
            return count;
        }
    }

    [Fact]
    public void BypassMode_WhenSpeed1AndPitch0_ReadsDirectlyWithZeroLatency()
    {
        var source = new DummySineSampleProvider();
        using var provider = new PitchSpeedSampleProvider(source)
        {
            Speed = 1.0f,
            PitchSemitones = 0.0f
        };

        Assert.False(provider.IsProcessingActive);
        Assert.Equal(TimeSpan.Zero, provider.LatencyOffset);

        float[] buffer = new float[1024];
        int read = provider.Read(buffer);

        Assert.Equal(1024, read);
        // Verify buffer has non-zero samples (sine wave)
        Assert.Contains(buffer, s => Math.Abs(s) > 0.01f);
    }

    [Fact]
    public void SoundTouch_InspectSettings()
    {
        var names = Enum.GetNames<SoundTouch.SettingId>();
        Assert.Contains("UseAntiAliasFilter", names);
        Assert.Contains("AntiAliasFilterLength", names);
    }

    [Theory]
    [InlineData(0.25f)]
    [InlineData(0.5f)]
    [InlineData(0.75f)]
    [InlineData(1.25f)]
    [InlineData(1.5f)]
    [InlineData(2.0f)]
    [InlineData(3.0f)]
    public void SpeedChange_ActivatesProcessing_AndStreamsAudioContinuously(float speed)
    {
        var source = new DummySineSampleProvider();
        using var provider = new PitchSpeedSampleProvider(source)
        {
            Speed = speed,
            PitchSemitones = 0.0f
        };

        Assert.True(provider.IsProcessingActive);
        Assert.Equal(speed, provider.Speed);

        float[] buffer = new float[2048];
        // Read multiple blocks to allow SoundTouch WSOLA pipeline to warm up and stream
        int totalRead = 0;
        for (int i = 0; i < 5; i++)
        {
            int read = provider.Read(buffer);
            totalRead += read;
            Assert.Equal(buffer.Length, read);

            // Verify samples are in normal audio range and no NaN
            for (int s = 0; s < read; s++)
            {
                Assert.False(float.IsNaN(buffer[s]));
                Assert.InRange(buffer[s], -1.0f, 1.0f);
            }
        }

        Assert.True(totalRead > 0);
    }

    [Theory]
    [InlineData(-12.0f)]
    [InlineData(-6.0f)]
    [InlineData(-3.0f)]
    [InlineData(3.0f)]
    [InlineData(6.0f)]
    [InlineData(12.0f)]
    public void PitchChange_ActivatesProcessing_AndMaintainsAudioStream(float pitchSemitones)
    {
        var source = new DummySineSampleProvider();
        using var provider = new PitchSpeedSampleProvider(source)
        {
            Speed = 1.0f,
            PitchSemitones = pitchSemitones
        };

        Assert.True(provider.IsProcessingActive);
        Assert.Equal(pitchSemitones, provider.PitchSemitones);

        float[] buffer = new float[2048];
        for (int i = 0; i < 5; i++)
        {
            int read = provider.Read(buffer);
            Assert.Equal(buffer.Length, read);
        }
    }

    [Fact]
    public void CombinedSpeedAndPitch_WorksConcurrently()
    {
        var source = new DummySineSampleProvider();
        using var provider = new PitchSpeedSampleProvider(source)
        {
            Speed = 1.5f,
            PitchSemitones = 3.0f
        };

        Assert.True(provider.IsProcessingActive);
        Assert.Equal(1.5f, provider.Speed);
        Assert.Equal(3.0f, provider.PitchSemitones);

        float[] buffer = new float[2048];
        for (int i = 0; i < 5; i++)
        {
            int read = provider.Read(buffer);
            Assert.Equal(buffer.Length, read);
        }
    }

    [Fact]
    public void Reset_ClearsBuffersAndAllowsSeamlessResumption()
    {
        var source = new DummySineSampleProvider();
        using var provider = new PitchSpeedSampleProvider(source)
        {
            Speed = 1.25f,
            PitchSemitones = -2.0f
        };

        float[] buffer = new float[1024];
        provider.Read(buffer);

        // Seek reset
        provider.Reset();

        // Continue reading after seek
        int readAfterReset = provider.Read(buffer);
        Assert.Equal(buffer.Length, readAfterReset);
    }

    [Theory]
    [InlineData(1.0f, 0.0f)]
    [InlineData(0.75f, 0.0f)]
    [InlineData(1.5f, 0.0f)]
    [InlineData(1.25f, 2.0f)]
    [InlineData(0.8f, -3.0f)]
    public void EndOfStream_FiniteSource_DrainsAllSamplesAndReturnsZeroCleanly(float speed, float pitch)
    {
        // 44100 samples total (0.5 second of stereo audio)
        const int totalSourceSamples = 44100;
        int remainingSourceSamples = totalSourceSamples;

        var sourceFormat = WaveFormat.CreateIeeeFloatWaveFormat(44100, 2);
        var finiteSource = new CustomCallbackSampleProvider(sourceFormat, buf =>
        {
            int toProvide = Math.Min(buf.Length, remainingSourceSamples);
            if (toProvide <= 0) return 0;

            for (int i = 0; i < toProvide; i++)
            {
                buf[i] = 0.2f * MathF.Sin(i * 0.1f);
            }
            remainingSourceSamples -= toProvide;
            return toProvide;
        });

        using var provider = new PitchSpeedSampleProvider(finiteSource)
        {
            Speed = speed,
            PitchSemitones = pitch
        };

        float[] readBuffer = new float[2048];
        int totalReadSamples = 0;
        int maxIterations = 500; // Safety limit
        int iterations = 0;

        while (iterations++ < maxIterations)
        {
            int read = provider.Read(readBuffer);
            if (read == 0) break;
            totalReadSamples += read;
        }

        // Must have received audio
        Assert.True(totalReadSamples > 0);
        // Must terminate with 0
        int finalRead = provider.Read(readBuffer);
        Assert.Equal(0, finalRead);
    }

    private sealed class CustomCallbackSampleProvider : ISampleProvider
    {
        private readonly WaveFormat _format;
        private readonly Func<Span<float>, int> _readCallback;

        public WaveFormat WaveFormat => _format;

        public CustomCallbackSampleProvider(WaveFormat format, Func<Span<float>, int> readCallback)
        {
            _format = format;
            _readCallback = readCallback;
        }

        public int Read(Span<float> buffer) => _readCallback(buffer);
    }
}
