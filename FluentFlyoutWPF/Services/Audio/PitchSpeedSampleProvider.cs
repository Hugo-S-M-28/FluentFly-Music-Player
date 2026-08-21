using System;
using NAudio.Wave;
using SoundTouch;

namespace FluentFlyoutWPF.Services.Audio;

/// <summary>
/// ISampleProvider that applies real-time WSOLA time-stretching (0.1x to 3.0x tempo)
/// and pitch shifting (-12 to +12 semitones) to the audio stream using SoundTouch.Net.
///
/// - Speed changes the tempo WITHOUT altering pitch (voices/instruments remain natural).
/// - PitchSemitones shifts the musical key WITHOUT altering tempo/speed.
/// - When Speed == 1.0f and PitchSemitones == 0.0f the provider bypasses DSP processing
///   and reads directly from the source with zero latency and zero overhead.
/// </summary>
public class PitchSpeedSampleProvider : ISampleProvider, IDisposable
{
    #region State Fields, Buffer Allocation & SoundTouch Initialization

    private readonly ISampleProvider _source;
    private readonly int _channels;
    private readonly int _sampleRate;

    private readonly SoundTouchProcessor _soundTouch;
    private readonly object _lock = new();

    private volatile float _speed = 1.0f;
    private volatile float _pitchSemitones = 0.0f;
    private volatile bool _wasProcessingActive = false;

    // Buffers for feeding and receiving samples from SoundTouch
    private readonly float[] _sourceBuffer;
    private readonly float[] _receiveBuffer;
    private bool _endOfStream;
    private bool _hasFlushed;

    public PitchSpeedSampleProvider(ISampleProvider source)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _channels = Math.Max(1, source.WaveFormat.Channels);
        _sampleRate = Math.Max(8000, source.WaveFormat.SampleRate);

        _soundTouch = new SoundTouchProcessor
        {
            Channels = _channels,
            SampleRate = _sampleRate,
            Tempo = 1.0f,
            PitchSemiTones = 0.0f,
            Rate = 1.0f
        };

        // Configure SoundTouch for maximum audio fidelity with music material:
        // Set dynamic adaptive windowing (0 = auto-calculate based on tempo/samplerate)
        // to prevent rhythmic echo / stutter artifacts at slow speeds (0.25x - 0.5x).
        _soundTouch.SetSetting(SettingId.UseAntiAliasFilter, 1);
        _soundTouch.SetSetting(SettingId.AntiAliasFilterLength, 64);
        _soundTouch.SetSetting(SettingId.UseQuickSeek, 0);
        _soundTouch.SetSetting(SettingId.SequenceDurationMs, 0);
        _soundTouch.SetSetting(SettingId.SeekWindowDurationMs, 0);
        _soundTouch.SetSetting(SettingId.OverlapDurationMs, 0);

        // Source buffer (frames * channels)
        _sourceBuffer = new float[_channels * 2048];
        _receiveBuffer = new float[_channels * 2048];
        _wasProcessingActive = false;
    }

    #endregion

    #region Playback Tempo & Pitch Shift Parameters

    public WaveFormat WaveFormat => _source.WaveFormat;

    /// <summary>
    /// Playback speed multiplier (tempo). 1.0 = normal, 0.5 = half speed, 2.0 = double speed.
    /// Range: 0.25 to 3.0. Pitch is preserved (no chipmunk / grave distortion).
    /// </summary>
    public float Speed
    {
        get => _speed;
        set
        {
            float clamped = Math.Clamp(value, 0.25f, 3.0f);
            _speed = clamped;
            lock (_lock)
            {
                _soundTouch.Tempo = clamped;
            }
        }
    }

    /// <summary>
    /// Pitch offset in semitones. 0 = original pitch.
    /// Range: -12 to +12 (one octave down to one octave up).
    /// Positive values raise the pitch (agudo). Negative values lower the pitch (grave).
    /// Tempo/speed is unaffected.
    /// </summary>
    public float PitchSemitones
    {
        get => _pitchSemitones;
        set
        {
            float clamped = Math.Clamp(value, -12.0f, 12.0f);
            _pitchSemitones = clamped;
            lock (_lock)
            {
                _soundTouch.PitchSemiTones = clamped;
            }
        }
    }

    /// <summary>
    /// Whether any DSP processing is currently active.
    /// Returns false when both Speed is 1.0 and PitchSemitones is 0 (bypass mode).
    /// </summary>
    public bool IsProcessingActive =>
        Math.Abs(_speed - 1.0f) > 0.001f || Math.Abs(_pitchSemitones) > 0.01f;

    /// <summary>
    /// Calculates the stream time offset (lead) between the underlying reader stream position
    /// and the actual audio sample currently being rendered to output.
    /// Used by playback and lyrics services to keep real-time visuals and lyrics synchronized.
    /// </summary>
    public TimeSpan LatencyOffset
    {
        get
        {
            if (!IsProcessingActive || _sampleRate <= 0 || _channels <= 0)
                return TimeSpan.Zero;

            // WSOLA overlap-add window pipeline latency is typically around 50-70ms, scaled by tempo
            float effectiveTempo = Math.Max(0.25f, _speed);
            double latencySeconds = 0.050 / effectiveTempo;
            return TimeSpan.FromSeconds(latencySeconds);
        }
    }

    #endregion

    #region WSOLA DSP Pipeline & Sample Transformation Engine

    public int Read(Span<float> buffer)
    {
        int count = buffer.Length;

        // ── Bypass path: direct read, zero overhead, 0ms latency ─────────────
        if (!IsProcessingActive)
        {
            if (_wasProcessingActive)
            {
                lock (_lock)
                {
                    _soundTouch.Clear();
                }
                _wasProcessingActive = false;
                _endOfStream = false;
                _hasFlushed = false;
            }
            return _source.Read(buffer);
        }

        // ── Transition to active DSP path ────────────────────────────────────
        if (!_wasProcessingActive)
        {
            lock (_lock)
            {
                _soundTouch.Clear();
                _soundTouch.Tempo = _speed;
                _soundTouch.PitchSemiTones = _pitchSemitones;
            }
            _wasProcessingActive = true;
            _endOfStream = false;
            _hasFlushed = false;
        }

        int totalSamplesRead = 0;
        int framesNeeded = count / _channels;

        lock (_lock)
        {
            while (totalSamplesRead < count)
            {
                int currentFramesNeeded = (count - totalSamplesRead) / _channels;
                if (currentFramesNeeded <= 0) break;

                // Try to receive processed samples from SoundTouch
                int maxFramesToReceive = Math.Min(currentFramesNeeded, _receiveBuffer.Length / _channels);
                int framesReceived = _soundTouch.ReceiveSamples(_receiveBuffer, maxFramesToReceive);

                if (framesReceived > 0)
                {
                    int samplesToCopy = Math.Min(framesReceived * _channels, count - totalSamplesRead);
                    if (samplesToCopy > 0)
                    {
                        _receiveBuffer.AsSpan(0, samplesToCopy).CopyTo(buffer.Slice(totalSamplesRead, samplesToCopy));
                        totalSamplesRead += samplesToCopy;
                    }
                    continue;
                }

                // If no samples available and stream has ended, we're done
                if (_endOfStream)
                {
                    // Flush any remaining samples in SoundTouch once
                    if (!_hasFlushed)
                    {
                        _hasFlushed = true;
                        _soundTouch.Flush();
                        framesReceived = _soundTouch.ReceiveSamples(_receiveBuffer, maxFramesToReceive);
                        if (framesReceived > 0)
                        {
                            int samplesToCopy = Math.Min(framesReceived * _channels, count - totalSamplesRead);
                            if (samplesToCopy > 0)
                            {
                                _receiveBuffer.AsSpan(0, samplesToCopy).CopyTo(buffer.Slice(totalSamplesRead, samplesToCopy));
                                totalSamplesRead += samplesToCopy;
                            }
                        }
                    }
                    break;
                }

                // Feed more samples from source to SoundTouch
                int sourceSamplesRead = _source.Read(_sourceBuffer);
                if (sourceSamplesRead <= 0)
                {
                    _endOfStream = true;
                    if (!_hasFlushed)
                    {
                        _hasFlushed = true;
                        _soundTouch.Flush();
                    }
                }
                else
                {
                    int sourceFramesRead = sourceSamplesRead / _channels;
                    _soundTouch.PutSamples(_sourceBuffer, sourceFramesRead);
                }
            }
        }

        // Soft limit output to prevent WSOLA overlap peaks from clipping
        for (int i = 0; i < totalSamplesRead; i++)
        {
            buffer[i] = SoftLimit(buffer[i]);
        }

        // If we reached end-of-stream and couldn't fill the entire buffer, zero-fill the rest
        if (totalSamplesRead < count)
        {
            buffer.Slice(totalSamplesRead, count - totalSamplesRead).Clear();
        }

        return totalSamplesRead;
    }

    #endregion

    #region Soft-Limiter Anti-Clipping Guard & Mathematical Helpers

    [System.Runtime.CompilerServices.MethodImpl(System.Runtime.CompilerServices.MethodImplOptions.AggressiveInlining)]
    private static float SoftLimit(float x)
    {
        const float Threshold = 0.98f;
        const float Margin = 1.0f - Threshold; // 0.02f

        if (x <= Threshold && x >= -Threshold)
            return x;

        if (x > Threshold)
        {
            float excess = x - Threshold;
            return Math.Min(1.0f, Threshold + Margin * MathF.Tanh(excess / Margin));
        }
        else
        {
            float excess = -x - Threshold;
            return Math.Max(-1.0f, -(Threshold + Margin * MathF.Tanh(excess / Margin)));
        }
    }

    #endregion

    #region State Reset & Resource Teardown

    /// <summary>Resets the DSP processor state. Call when seeking or changing track.</summary>
    public void Reset()
    {
        lock (_lock)
        {
            _soundTouch.Clear();
            _endOfStream = false;
            _hasFlushed = false;
            _wasProcessingActive = false;
        }
    }

    public void Dispose()
    {
        lock (_lock)
        {
            _soundTouch.Clear();
        }
    }

    #endregion
}
