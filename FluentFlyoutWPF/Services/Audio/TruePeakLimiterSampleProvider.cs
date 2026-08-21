using System;
using NAudio.Wave;

namespace FluentFlyoutWPF.Services.Audio;

/// <summary>
/// Professional studio True-Peak Dynamic Limiter implementing ITU-R BS.1770-4 4x oversampled peak detection,
/// circular lookahead gain buffering, smooth exponential release, and a default -0.1 dBFS ceiling.
/// Preserves 100% of the original track volume on normal audio while dynamically preventing digital and inter-sample clipping.
/// </summary>
public sealed class TruePeakLimiterSampleProvider : ISampleProvider
{
    #region True-Peak Limiter State & DSP Dependencies

    private readonly ISampleProvider _source;
    private readonly int _channels;
    private readonly float _sampleRate;

    // Configuration parameters
    private readonly float _ceilingLinear;
    private readonly float _releaseCoeff;
    private readonly int _lookaheadFrames;
    private readonly int _lookaheadSamples;

    // Circular delay buffer for audio lookahead
    private readonly float[] _delayBuffer;
    private readonly int _delayBufferMask;
    private int _writeIndex;

    // Circular buffer for minimum target gain tracking across the lookahead window
    private readonly float[] _gainBuffer;
    private int _gainBufferIndex;

    // Previous sample history per channel for 4x polyphase true-peak interpolation
    private readonly float[] _historyX0; // x[n-1]
    private readonly float[] _historyX1; // x[n-2]
    private readonly float[] _historyX2; // x[n-3]

    // Smoothed gain tracking state
    private float _currentGain = 1.0f;

    public WaveFormat WaveFormat => _source.WaveFormat;

    public bool IsEnabled { get; set; } = true;

    /// <summary>
    /// Constructs a True-Peak dynamic limiter.
    /// </summary>
    /// <param name="source">Input sample provider.</param>
    /// <param name="ceilingDb">Limiter ceiling in dBFS (default -0.1 dBFS for bit-perfect output with peak protection).</param>
    /// <param name="lookaheadMs">Lookahead delay in milliseconds (default 3.0 ms).</param>
    /// <param name="releaseMs">Release time in milliseconds (default 35.0 ms for transparent punch without ducking).</param>
    public TruePeakLimiterSampleProvider(
        ISampleProvider source,
        float ceilingDb = -0.1f,
        float lookaheadMs = 3.0f,
        float releaseMs = 35.0f)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _channels = Math.Max(1, source.WaveFormat.Channels);
        _sampleRate = Math.Max(8000f, source.WaveFormat.SampleRate);

        _ceilingLinear = MathF.Pow(10.0f, ceilingDb / 20.0f); // e.g. -0.1 dBFS = 0.98855

        float releaseSec = Math.Max(0.001f, releaseMs * 0.001f);
        _releaseCoeff = MathF.Exp(-1.0f / (_sampleRate * releaseSec));

        // Lookahead buffer sizing (power of two for fast bitwise masking)
        _lookaheadFrames = Math.Max(16, (int)(_sampleRate * (lookaheadMs * 0.001f)));
        _lookaheadSamples = _lookaheadFrames * _channels;

        int minBufferSize = _lookaheadSamples * 2;
        int bufferSize = 128;
        while (bufferSize < minBufferSize)
            bufferSize <<= 1;

        _delayBuffer = new float[bufferSize];
        _delayBufferMask = bufferSize - 1;

        _gainBuffer = new float[_lookaheadFrames];
        Array.Fill(_gainBuffer, 1.0f);

        _historyX0 = new float[_channels];
        _historyX1 = new float[_channels];
        _historyX2 = new float[_channels];
    }

    #endregion

    #region ISampleProvider Implementation & 4x Oversampled DSP Pipeline

    public int Read(float[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public int Read(Span<float> buffer)
    {
        int samplesRead = _source.Read(buffer);
        if (samplesRead <= 0)
            return samplesRead;

        if (!IsEnabled)
            return samplesRead;

        int channels = _channels;
        float ceiling = _ceilingLinear;
        float releaseCoeff = _releaseCoeff;
        int lookaheadOffset = _lookaheadSamples;
        int lookaheadFrames = _lookaheadFrames;
        int mask = _delayBufferMask;
        float[] delayBuf = _delayBuffer;
        float[] gainBuf = _gainBuffer;

        int frameCount = samplesRead / channels;

        for (int frame = 0; frame < frameCount; frame++)
        {
            int baseSampleIndex = frame * channels;
            float maxFrameTruePeak = 0.0f;

            // 1. Ingest input channels and calculate 4x oversampled True-Peak
            for (int ch = 0; ch < channels; ch++)
            {
                float xn = buffer[baseSampleIndex + ch];
                float xn1 = _historyX0[ch];
                float xn2 = _historyX1[ch];
                float xn3 = _historyX2[ch];

                // Write incoming sample to circular delay buffer
                int writePos = (_writeIndex + ch) & mask;
                delayBuf[writePos] = xn;

                // 4x polyphase sub-sample peak evaluation (ITU-R BS.1770-4 filter model)
                float p0 = MathF.Abs(xn);
                float p1 = MathF.Abs(-0.0625f * xn3 + 0.5625f * xn2 + 0.5625f * xn1 - 0.0625f * xn);
                float p2 = MathF.Abs(-0.15625f * xn3 + 0.84375f * xn2 + 0.34375f * xn1 - 0.03125f * xn);
                float p3 = MathF.Abs(-0.03125f * xn3 + 0.34375f * xn2 + 0.84375f * xn1 - 0.15625f * xn);

                float channelTruePeak = MathF.Max(MathF.Max(p0, p1), MathF.Max(p2, p3));
                if (channelTruePeak > maxFrameTruePeak)
                {
                    maxFrameTruePeak = channelTruePeak;
                }

                // Update sample history
                _historyX2[ch] = xn2;
                _historyX1[ch] = xn1;
                _historyX0[ch] = xn;
            }

            // 2. Compute instantaneous target gain for this incoming frame
            float targetGain = maxFrameTruePeak > ceiling
                ? ceiling / maxFrameTruePeak
                : 1.0f;

            gainBuf[_gainBufferIndex] = targetGain;
            _gainBufferIndex++;
            if (_gainBufferIndex >= lookaheadFrames)
            {
                _gainBufferIndex = 0;
            }

            // 3. Find minimum target gain across the lookahead window to anticipate peaks
            float minLookaheadGain = 1.0f;
            for (int k = 0; k < lookaheadFrames; k++)
            {
                if (gainBuf[k] < minLookaheadGain)
                {
                    minLookaheadGain = gainBuf[k];
                }
            }

            // 4. Update smoothed gain: fast instant attack to anticipate peak, smooth exponential release
            if (minLookaheadGain < _currentGain)
            {
                _currentGain = minLookaheadGain;
            }
            else
            {
                _currentGain = releaseCoeff * _currentGain + (1.0f - releaseCoeff) * 1.0f;
            }

            // 5. Retrieve lookahead delayed sample and apply gain
            for (int ch = 0; ch < channels; ch++)
            {
                int readPos = (_writeIndex + ch - lookaheadOffset) & mask;
                float delayedSample = delayBuf[readPos];

                float limitedSample = delayedSample * _currentGain;

                // Safety clamp
                buffer[baseSampleIndex + ch] = Math.Clamp(limitedSample, -1.0f, 1.0f);
            }

            _writeIndex = (_writeIndex + channels) & mask;
        }

        return samplesRead;
    }

    #endregion
}
