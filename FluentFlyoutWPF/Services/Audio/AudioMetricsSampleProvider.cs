using System;
using System.Threading;
using NAudio.Wave;

namespace FluentFlyoutWPF.Services.Audio;

#region Supporting Types & Metric Frames

/// <summary>
/// Snapshot struct containing real-time channel metrics (Peak, RMS, and LUFS).
/// </summary>
public readonly record struct AudioMetricsFrame(
    float PeakLeftDb,
    float PeakRightDb,
    float RmsLeftDb,
    float RmsRightDb,
    float MomentaryLufs,
    long TimestampUtcTicks);

#endregion

/// <summary>
/// Lock-free, zero-allocation sample provider that measures real-time audio metrics:
/// - Peak Level L/R (dBFS)
/// - RMS Windowed Level L/R (dBFS)
/// - ITU-R BS.1770 / EBU R128 Momentary Loudness (LUFS) with K-weighting filter.
/// </summary>
public sealed class AudioMetricsSampleProvider : ISampleProvider
{
    #region Audio Metrics State & K-Weighting DSP Dependencies

    private readonly ISampleProvider _source;
    private readonly int _channels;
    private readonly float _sampleRate;

    // K-weighting BiQuad filters for ITU-R BS.1770 LUFS calculation
    private BiQuadCoefficients _kWeightStage1Coeffs; // High-pass pre-filter
    private BiQuadCoefficients _kWeightStage2Coeffs; // High-shelf RLB weighting
    private BiQuadChannelState[] _kWeightStage1States;
    private BiQuadChannelState[] _kWeightStage2States;

    // Measurement windows and accumulators
    private readonly int _windowFrames;
    private int _frameCounter;

    private float _peakLeftAccum;
    private float _peakRightAccum;
    private float _sumSquareLeft;
    private float _sumSquareRight;
    private float _sumSquareKWeighted;

    // Atomic storage of latest metrics
    private int _peakLeftBits;
    private int _peakRightBits;
    private int _rmsLeftBits;
    private int _rmsRightBits;
    private int _momentaryLufsBits;
    private long _timestampUtcTicks;

    public WaveFormat WaveFormat => _source.WaveFormat;

    public AudioMetricsFrame CurrentMetrics => new(
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _peakLeftBits)),
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _peakRightBits)),
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _rmsLeftBits)),
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _rmsRightBits)),
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _momentaryLufsBits)),
        Volatile.Read(ref _timestampUtcTicks));

    public AudioMetricsSampleProvider(ISampleProvider source, float windowMs = 300.0f)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _channels = Math.Max(1, source.WaveFormat.Channels);
        _sampleRate = Math.Max(8000f, source.WaveFormat.SampleRate);

        _windowFrames = Math.Max(128, (int)(_sampleRate * (windowMs * 0.001f)));

        _kWeightStage1States = new BiQuadChannelState[_channels];
        _kWeightStage2States = new BiQuadChannelState[_channels];

        InitKWeightingFilters();
        Reset();
    }

    #endregion

    #region K-Weighting Filter Initialization

    private void InitKWeightingFilters()
    {
        // ITU-R BS.1770 Stage 1: High-pass filter (~38 Hz, Q = 0.5)
        float f0 = 38.13547f;
        float q1 = 0.5f;
        float w0 = 2.0f * MathF.PI * f0 / _sampleRate;
        float cosW0 = MathF.Cos(w0);
        float sinW0 = MathF.Sin(w0);
        float alpha = sinW0 / (2.0f * q1);

        float b0_1 = (1.0f + cosW0) * 0.5f;
        float b1_1 = -(1.0f + cosW0);
        float b2_1 = (1.0f + cosW0) * 0.5f;
        float a0_1 = 1.0f + alpha;
        float a1_1 = -2.0f * cosW0;
        float a2_1 = 1.0f - alpha;

        float invA0_1 = 1.0f / a0_1;
        _kWeightStage1Coeffs = new BiQuadCoefficients
        {
            B0 = b0_1 * invA0_1,
            B1 = b1_1 * invA0_1,
            B2 = b2_1 * invA0_1,
            A1 = a1_1 * invA0_1,
            A2 = a2_1 * invA0_1
        };

        // ITU-R BS.1770 Stage 2: High-shelf filter (+4 dB at 1.5 kHz)
        float f_shelf = 1681.974f;
        float gainDb = 3.99984f;
        float a = MathF.Pow(10.0f, gainDb / 40.0f);
        float w_s = 2.0f * MathF.PI * f_shelf / _sampleRate;
        float cosWs = MathF.Cos(w_s);
        float sinWs = MathF.Sin(w_s);
        float alpha_s = sinWs * 0.5f * MathF.Sqrt((a + 1.0f / a) * (1.0f / 0.7071f - 1.0f) + 2.0f);
        float twoSqrtAAlpha = 2.0f * MathF.Sqrt(a) * alpha_s;

        float b0_2 = a * ((a + 1.0f) + (a - 1.0f) * cosWs + twoSqrtAAlpha);
        float b1_2 = -2.0f * a * ((a - 1.0f) + (a + 1.0f) * cosWs);
        float b2_2 = a * ((a + 1.0f) + (a - 1.0f) * cosWs - twoSqrtAAlpha);
        float a0_2 = (a + 1.0f) - (a - 1.0f) * cosWs + twoSqrtAAlpha;
        float a1_2 = 2.0f * ((a - 1.0f) - (a + 1.0f) * cosWs);
        float a2_2 = (a + 1.0f) - (a - 1.0f) * cosWs - twoSqrtAAlpha;

        float invA0_2 = 1.0f / a0_2;
        _kWeightStage2Coeffs = new BiQuadCoefficients
        {
            B0 = b0_2 * invA0_2,
            B1 = b1_2 * invA0_2,
            B2 = b2_2 * invA0_2,
            A1 = a1_2 * invA0_2,
            A2 = a2_2 * invA0_2
        };
    }

    #endregion

    #region ISampleProvider Pipeline & Read Processing

    public void Reset()
    {
        _peakLeftAccum = 0f;
        _peakRightAccum = 0f;
        _sumSquareLeft = 0f;
        _sumSquareRight = 0f;
        _sumSquareKWeighted = 0f;
        _frameCounter = 0;

        Volatile.Write(ref _peakLeftBits, BitConverter.SingleToInt32Bits(-96.0f));
        Volatile.Write(ref _peakRightBits, BitConverter.SingleToInt32Bits(-96.0f));
        Volatile.Write(ref _rmsLeftBits, BitConverter.SingleToInt32Bits(-96.0f));
        Volatile.Write(ref _rmsRightBits, BitConverter.SingleToInt32Bits(-96.0f));
        Volatile.Write(ref _momentaryLufsBits, BitConverter.SingleToInt32Bits(-96.0f));
        Volatile.Write(ref _timestampUtcTicks, DateTime.UtcNow.Ticks);
    }

    public int Read(float[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public int Read(Span<float> buffer)
    {
        int samplesRead = _source.Read(buffer);
        if (samplesRead <= 0)
            return samplesRead;

        int channels = _channels;
        int frameCount = samplesRead / channels;

        for (int f = 0; f < frameCount; f++)
        {
            int baseIdx = f * channels;
            float left = buffer[baseIdx];
            float right = channels > 1 ? buffer[baseIdx + 1] : left;

            float absLeft = MathF.Abs(left);
            float absRight = MathF.Abs(right);

            if (absLeft > _peakLeftAccum) _peakLeftAccum = absLeft;
            if (absRight > _peakRightAccum) _peakRightAccum = absRight;

            _sumSquareLeft += left * left;
            _sumSquareRight += right * right;

            // Compute K-weighted audio for LUFS calculation
            for (int ch = 0; ch < channels; ch++)
            {
                float s = buffer[baseIdx + ch];
                s = _kWeightStage1States[ch].Transform(s, in _kWeightStage1Coeffs);
                s = _kWeightStage2States[ch].Transform(s, in _kWeightStage2Coeffs);
                _sumSquareKWeighted += s * s;
            }

            _frameCounter++;
            if (_frameCounter >= _windowFrames)
            {
                PublishMetrics();
            }
        }

        return samplesRead;
    }

    #endregion

    #region Metrics Snapshot Publishing & Math Helpers

    private void PublishMetrics()
    {
        float invFrames = 1.0f / Math.Max(1, _frameCounter);

        float peakLeftDb = LinearToDb(_peakLeftAccum);
        float peakRightDb = LinearToDb(_peakRightAccum);

        float rmsLeft = MathF.Sqrt(_sumSquareLeft * invFrames);
        float rmsRight = MathF.Sqrt(_sumSquareRight * invFrames);
        float rmsLeftDb = LinearToDb(rmsLeft);
        float rmsRightDb = LinearToDb(rmsRight);

        // ITU-R BS.1770 LUFS calculation: LUFS = -0.691 + 10 * log10(mean(sum(z_i)))
        float meanSquareK = _sumSquareKWeighted * invFrames / _channels;
        float momentaryLufs = meanSquareK > 1e-12f
            ? -0.691f + 10.0f * MathF.Log10(meanSquareK)
            : -96.0f;

        Volatile.Write(ref _peakLeftBits, BitConverter.SingleToInt32Bits(peakLeftDb));
        Volatile.Write(ref _peakRightBits, BitConverter.SingleToInt32Bits(peakRightDb));
        Volatile.Write(ref _rmsLeftBits, BitConverter.SingleToInt32Bits(rmsLeftDb));
        Volatile.Write(ref _rmsRightBits, BitConverter.SingleToInt32Bits(rmsRightDb));
        Volatile.Write(ref _momentaryLufsBits, BitConverter.SingleToInt32Bits(momentaryLufs));
        Volatile.Write(ref _timestampUtcTicks, DateTime.UtcNow.Ticks);

        // Reset accumulators for next measurement window
        _peakLeftAccum = 0f;
        _peakRightAccum = 0f;
        _sumSquareLeft = 0f;
        _sumSquareRight = 0f;
        _sumSquareKWeighted = 0f;
        _frameCounter = 0;
    }

    private static float LinearToDb(float linear)
    {
        return linear > 1e-5f
            ? 20.0f * MathF.Log10(linear)
            : -96.0f;
    }

    #endregion
}
