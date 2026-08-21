using System;
using NAudio.Wave;

namespace FluentFlyoutWPF.Services.Audio;

#region Types & Enums

/// <summary>
/// Crossfade curve interpolation shape.
/// </summary>
public enum CrossfadeCurve
{
    /// <summary>
    /// Equal-Power curve (cos / sin) maintaining constant perceived acoustic energy.
    /// </summary>
    EqualPower = 0,

    /// <summary>
    /// Linear crossfade curve.
    /// </summary>
    Linear = 1
}

#endregion

/// <summary>
/// Professional dual-stream crossfade and gapless mixing sample provider.
/// Smoothly transitions from primary track to incoming track without clicks or power dips.
/// </summary>
public sealed class CrossfadeSampleProvider : ISampleProvider
{
    #region Crossfade Buffer State & Stream Mixing Dependencies

    private ISampleProvider _currentSource;
    private ISampleProvider? _incomingSource;

    private readonly int _channels;
    private readonly float _sampleRate;

    private int _crossfadeTotalFrames;
    private int _crossfadeProgressFrames;
    private bool _isCrossfading;
    private CrossfadeCurve _curve = CrossfadeCurve.EqualPower;

    private float[]? _incomingBuffer;

    public WaveFormat WaveFormat => _currentSource.WaveFormat;

    public bool IsCrossfading => _isCrossfading;

    public CrossfadeCurve Curve
    {
        get => _curve;
        set => _curve = value;
    }

    public CrossfadeSampleProvider(ISampleProvider initialSource)
    {
        _currentSource = initialSource ?? throw new ArgumentNullException(nameof(initialSource));
        _channels = Math.Max(1, initialSource.WaveFormat.Channels);
        _sampleRate = Math.Max(8000f, initialSource.WaveFormat.SampleRate);
    }

    #endregion

    #region Crossfade Transition Initiation & Immediate Switching

    /// <summary>
    /// Initiates a crossfade transition to a new incoming audio source over the given duration.
    /// </summary>
    public void StartCrossfade(ISampleProvider nextSource, float durationSeconds = 3.0f)
    {
        if (nextSource == null) throw new ArgumentNullException(nameof(nextSource));

        _incomingSource = nextSource;
        _crossfadeTotalFrames = Math.Max(128, (int)(_sampleRate * Math.Clamp(durationSeconds, 0.1f, 15.0f)));
        _crossfadeProgressFrames = 0;
        _isCrossfading = true;
    }

    /// <summary>
    /// Immediately switches source without crossfade (e.g. for track stop or seek).
    /// </summary>
    public void SetSourceImmediate(ISampleProvider newSource)
    {
        _currentSource = newSource ?? throw new ArgumentNullException(nameof(newSource));
        _incomingSource = null;
        _isCrossfading = false;
        _crossfadeProgressFrames = 0;
    }

    #endregion

    #region ISampleProvider Implementation & Dual-Stream Mixing

    public int Read(float[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public int Read(Span<float> buffer)
    {
        if (!_isCrossfading || _incomingSource == null)
        {
            return _currentSource.Read(buffer);
        }

        int requestedSamples = buffer.Length;
        if (_incomingBuffer == null || _incomingBuffer.Length < requestedSamples)
        {
            _incomingBuffer = new float[requestedSamples];
        }

        int currentRead = _currentSource.Read(buffer);
        int incomingRead = _incomingSource.Read(_incomingBuffer.AsSpan(0, requestedSamples));

        // If either stream ended, finish crossfade
        int maxRead = Math.Max(currentRead, incomingRead);
        if (maxRead == 0)
        {
            _isCrossfading = false;
            return 0;
        }

        // Fill remaining with zeros if one source read less
        if (currentRead < maxRead)
        {
            buffer.Slice(currentRead, maxRead - currentRead).Clear();
        }
        if (incomingRead < maxRead)
        {
            _incomingBuffer.AsSpan(incomingRead, maxRead - incomingRead).Clear();
        }

        int channels = _channels;
        int frames = maxRead / channels;

        for (int f = 0; f < frames; f++)
        {
            float t = (float)_crossfadeProgressFrames / _crossfadeTotalFrames;
            t = Math.Clamp(t, 0.0f, 1.0f);

            float gainCurrent;
            float gainIncoming;

            if (_curve == CrossfadeCurve.EqualPower)
            {
                // Equal-power: cos(t * pi/2), sin(t * pi/2)
                float angle = t * (MathF.PI * 0.5f);
                gainCurrent = MathF.Cos(angle);
                gainIncoming = MathF.Sin(angle);
            }
            else
            {
                gainCurrent = 1.0f - t;
                gainIncoming = t;
            }

            int baseIdx = f * channels;
            for (int ch = 0; ch < channels; ch++)
            {
                float sCurrent = buffer[baseIdx + ch] * gainCurrent;
                float sIncoming = _incomingBuffer[baseIdx + ch] * gainIncoming;
                buffer[baseIdx + ch] = sCurrent + sIncoming;
            }

            _crossfadeProgressFrames++;
            if (_crossfadeProgressFrames >= _crossfadeTotalFrames)
            {
                // Crossfade complete: promote incoming source to current source
                _currentSource = _incomingSource;
                _incomingSource = null;
                _isCrossfading = false;
                break;
            }
        }

        return maxRead;
    }

    #endregion
}
