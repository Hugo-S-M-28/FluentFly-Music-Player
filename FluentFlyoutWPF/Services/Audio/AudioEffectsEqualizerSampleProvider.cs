using System;
using System.Runtime.CompilerServices;
using NAudio.Wave;

namespace FluentFlyoutWPF.Services.Audio;

/// <summary>
/// ISampleProvider that applies a 10-band parametric equalizer with continuous coefficient smoothing (anti-click),
/// Direct Form II Transposed filtering, dynamic composite frequency response headroom compensation,
/// and transparent limiter protection without digital clipping.
/// </summary>
public class AudioEffectsEqualizerSampleProvider : ISampleProvider
{
    #region BiQuad Filter Coefficients, Bands & Sample Provider Initialization

    private const int DefaultBandCount = 10;
    private const float DefaultSmoothingDurationSec = 0.020f; // 20 ms smoothing window

    private readonly ISampleProvider _source;
    private readonly AudioEffectsService _eqService;
    private readonly int _channels;
    private readonly float _sampleRate;
    private readonly int _smoothingTotalSamples;

    // Filter coefficients and channel states
    private readonly BiQuadCoefficients[] _currentCoeffs;
    private readonly BiQuadCoefficients[] _targetCoeffs;
    private readonly BiQuadChannelState[,] _states; // [band, channel]

    // Headroom / Preamp tracking
    private float _currentPreampLinear = 1.0f;
    private float _targetPreampLinear = 1.0f;

    private int _smoothingSamplesRemaining;
    private AudioPipelineConfig? _lastAppliedConfig;

    public WaveFormat WaveFormat => _source.WaveFormat;

    public AudioEffectsEqualizerSampleProvider(
        ISampleProvider source,
        AudioEffectsService audioEffectsService)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _eqService = audioEffectsService ?? throw new ArgumentNullException(nameof(audioEffectsService));
        _channels = Math.Max(1, source.WaveFormat.Channels);
        _sampleRate = source.WaveFormat.SampleRate;

        _smoothingTotalSamples = Math.Max(128, (int)(_sampleRate * DefaultSmoothingDurationSec));

        _currentCoeffs = new BiQuadCoefficients[DefaultBandCount];
        _targetCoeffs = new BiQuadCoefficients[DefaultBandCount];
        _states = new BiQuadChannelState[DefaultBandCount, _channels];

        // Initialize with flat identity filters
        for (int i = 0; i < DefaultBandCount; i++)
        {
            _currentCoeffs[i] = BiQuadCoefficients.Identity;
            _targetCoeffs[i] = BiQuadCoefficients.Identity;
        }

        // Apply initial config snapshot
        var initialConfig = _eqService.GetPipelineConfig();
        ApplyConfig(initialConfig, immediate: true);
    }

    #endregion

    #region ISampleProvider Implementation & Multi-Band Filter Pipeline

    public int Read(float[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public int Read(Span<float> buffer)
    {
        int samplesRead = _source.Read(buffer);
        if (samplesRead <= 0)
            return samplesRead;

        // Fetch the latest immutable config snapshot
        var config = _eqService.GetPipelineConfig();
        if (!ReferenceEquals(config, _lastAppliedConfig))
        {
            ApplyConfig(config, immediate: false);
        }

        // Fast bypass path when EQ is disabled, preamp is neutral and no smoothing is active
        if (!config.EqualizerEnabled &&
            _smoothingSamplesRemaining <= 0 &&
            Math.Abs(_currentPreampLinear - 1.0f) < 0.001f &&
            Math.Abs(_targetPreampLinear - 1.0f) < 0.001f)
        {
            return samplesRead;
        }

        // Preamp interpolation across the buffer
        float preamp = _currentPreampLinear;
        float targetPreamp = _targetPreampLinear;
        float preampStep = (targetPreamp - preamp) / samplesRead;

        int bandCount = Math.Min(DefaultBandCount, _currentCoeffs.Length);

        // Process audio sample by sample
        for (int n = 0; n < samplesRead; n++)
        {
            preamp += preampStep;
            int ch = n % _channels;
            float sample = buffer[n] * preamp;

            // Apply coefficient smoothing sample-by-sample for channel 0 (once per frame)
            if (ch == 0 && _smoothingSamplesRemaining > 0)
            {
                double step = 1.0 / _smoothingSamplesRemaining;
                for (int b = 0; b < bandCount; b++)
                {
                    ref var curr = ref _currentCoeffs[b];
                    ref readonly var tgt = ref _targetCoeffs[b];

                    curr.B0 += (tgt.B0 - curr.B0) * step;
                    curr.B1 += (tgt.B1 - curr.B1) * step;
                    curr.B2 += (tgt.B2 - curr.B2) * step;
                    curr.A1 += (tgt.A1 - curr.A1) * step;
                    curr.A2 += (tgt.A2 - curr.A2) * step;
                }
                _smoothingSamplesRemaining--;

                if (_smoothingSamplesRemaining == 0)
                {
                    for (int b = 0; b < bandCount; b++)
                    {
                        _currentCoeffs[b] = _targetCoeffs[b];
                    }
                }
            }

            // Cascade through all 10 bands using Direct Form II Transposed filtering
            for (int b = 0; b < bandCount; b++)
            {
                ref readonly var coeffs = ref _currentCoeffs[b];
                sample = _states[b, ch].Transform(sample, in coeffs);
            }

            // Full 32-bit float headroom passed to downstream TruePeakLimiter
            buffer[n] = sample;
        }

        _currentPreampLinear = targetPreamp;
        return samplesRead;
    }

    #endregion

    #region Dynamic Headroom & Coefficient Synchronization

    /// <summary>
    /// Applies an updated pipeline configuration snapshot and recomputes target coefficients.
    /// </summary>
    private void ApplyConfig(AudioPipelineConfig config, bool immediate)
    {
        _lastAppliedConfig = config;
        _targetPreampLinear = config.EqualizerEnabled ? config.EffectivePreampLinear : 1.0f;

        int bandCount = Math.Min(DefaultBandCount, config.Bands.Length);
        float nyquist = _sampleRate * 0.5f;

        for (int b = 0; b < bandCount; b++)
        {
            var band = config.Bands[b];
            if (config.EqualizerEnabled && band.IsEnabled && band.Frequency > 0f && band.Frequency < nyquist && Math.Abs(band.GainDb) > 0.001f)
            {
                float q = band.Q > 0.001f ? band.Q : (band.Bandwidth > 0 ? 1.0f / (band.Bandwidth * 0.707f) : EqBandConfig.DefaultQ);
                _targetCoeffs[b] = BiQuadCoefficients.CreatePeakingEq(_sampleRate, band.Frequency, q, band.GainDb);
            }
            else
            {
                _targetCoeffs[b] = BiQuadCoefficients.Identity;
            }

            if (immediate)
            {
                _currentCoeffs[b] = _targetCoeffs[b];
            }
        }

        if (immediate)
        {
            _currentPreampLinear = _targetPreampLinear;
            _smoothingSamplesRemaining = 0;
        }
        else
        {
            _smoothingSamplesRemaining = _smoothingTotalSamples;
        }
    }

    #endregion
}
