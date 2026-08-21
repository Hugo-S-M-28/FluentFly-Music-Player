using System;
using System.Runtime.CompilerServices;
using NAudio.Wave;

namespace FluentFlyoutWPF.Services.Audio;

#region Types & Modes

/// <summary>
/// Mode for ReplayGain calculation.
/// </summary>
public enum ReplayGainMode
{
    Disabled = 0,
    Track = 1,
    Album = 2
}

#endregion

/// <summary>
/// SampleProvider that applies ReplayGain loudness normalization with configurable preamp and anti-clipping protection.
/// </summary>
public sealed class ReplayGainSampleProvider : ISampleProvider
{
    #region ReplayGain Target State & Smoothing Dependencies

    private readonly ISampleProvider _source;

    private float _trackGainDb;
    private float _trackPeakLinear = 1.0f;
    private float _albumGainDb;
    private float _albumPeakLinear = 1.0f;
    private float _preampDb;
    private bool _preventClipping = true;
    private ReplayGainMode _mode = ReplayGainMode.Track;

    private float _currentGainLinear = 1.0f;
    private float _targetGainLinear = 1.0f;

    public WaveFormat WaveFormat => _source.WaveFormat;

    public ReplayGainSampleProvider(ISampleProvider source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        UpdateTargetGain();
        _currentGainLinear = _targetGainLinear;
    }

    #endregion

    #region Gain Target Configuration (Track & Album)

    public ReplayGainMode Mode
    {
        get => _mode;
        set
        {
            if (_mode != value)
            {
                _mode = value;
                UpdateTargetGain();
            }
        }
    }

    public float PreampDb
    {
        get => _preampDb;
        set
        {
            if (Math.Abs(_preampDb - value) > 0.01f)
            {
                _preampDb = value;
                UpdateTargetGain();
            }
        }
    }

    public bool PreventClipping
    {
        get => _preventClipping;
        set
        {
            if (_preventClipping != value)
            {
                _preventClipping = value;
                UpdateTargetGain();
            }
        }
    }

    public void SetTrackGain(float gainDb, float peakLinear = 1.0f)
    {
        _trackGainDb = gainDb;
        _trackPeakLinear = peakLinear > 0.0001f ? peakLinear : 1.0f;
        UpdateTargetGain();
    }

    public void SetAlbumGain(float gainDb, float peakLinear = 1.0f)
    {
        _albumGainDb = gainDb;
        _albumPeakLinear = peakLinear > 0.0001f ? peakLinear : 1.0f;
        UpdateTargetGain();
    }

    #endregion

    #region Anti-Clipping Preamp Calculation

    private void UpdateTargetGain()
    {
        if (_mode == ReplayGainMode.Disabled)
        {
            _targetGainLinear = 1.0f;
            return;
        }

        float baseGainDb = _mode == ReplayGainMode.Album ? _albumGainDb : _trackGainDb;
        float peak = _mode == ReplayGainMode.Album ? _albumPeakLinear : _trackPeakLinear;

        float effectiveDb = baseGainDb + _preampDb;
        float linear = MathF.Pow(10.0f, effectiveDb / 20.0f);

        if (_preventClipping && peak > 0.001f)
        {
            float maxSafeGain = 1.0f / peak;
            linear = MathF.Min(linear, maxSafeGain);
        }

        _targetGainLinear = Math.Clamp(linear, 0.01f, 10.0f);
    }

    #endregion

    #region ISampleProvider Implementation & Gain Smoothing

    public int Read(float[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public int Read(Span<float> buffer)
    {
        int samplesRead = _source.Read(buffer);
        if (samplesRead <= 0)
            return samplesRead;

        if (Math.Abs(_currentGainLinear - 1.0f) < 0.001f && Math.Abs(_targetGainLinear - 1.0f) < 0.001f)
            return samplesRead;

        float gain = _currentGainLinear;
        float target = _targetGainLinear;
        float step = (target - gain) / samplesRead;

        for (int i = 0; i < samplesRead; i++)
        {
            gain += step;
            buffer[i] *= gain;
        }

        _currentGainLinear = target;
        return samplesRead;
    }

    #endregion
}
