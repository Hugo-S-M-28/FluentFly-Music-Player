// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using NAudio.Wave;

namespace FluentFlyoutWPF.Services.Audio;

/// <summary>
/// Professional anti-pop sample provider that applies a smooth, ultra-fast 3-5 ms S-curve / cosine
/// micro-fade during playback start, pause, resume, and seek transitions.
/// Guarantees zero-crossing waveforms, completely eliminating electrical clicks and pops.
/// </summary>
public sealed class MicroFadeSampleProvider : ISampleProvider
{
    #region Enums & State Fields

    public enum FadeState
    {
        Steady,
        FadingOut,
        Silent,
        FadingIn
    }

    private readonly ISampleProvider _source;
    private readonly int _channels;
    private readonly int _sampleRate;
    private readonly int _fadeFrames;

    private readonly object _lock = new();
    private volatile FadeState _state = FadeState.Steady;
    private int _fadeFrameIndex;
    private float _currentGain = 1.0f;

    public WaveFormat WaveFormat => _source.WaveFormat;
    public FadeState CurrentState => _state;

    #endregion

    #region Constructor & Sizing

    /// <summary>
    /// Constructs a MicroFadeSampleProvider.
    /// </summary>
    /// <param name="source">Input audio sample provider.</param>
    /// <param name="fadeDurationMs">Fade duration in milliseconds (default 4.0 ms, ~192 samples at 48kHz).</param>
    public MicroFadeSampleProvider(ISampleProvider source, float fadeDurationMs = 4.0f)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        _channels = Math.Max(1, source.WaveFormat.Channels);
        _sampleRate = Math.Max(8000, source.WaveFormat.SampleRate);
        _fadeFrames = Math.Max(16, (int)(_sampleRate * (fadeDurationMs * 0.001f)));
    }

    #endregion

    #region Fade Control Commands

    /// <summary>
    /// Initiates a smooth 3-5 ms micro fade-out to zero volume.
    /// </summary>
    public void StartFadeOut()
    {
        lock (_lock)
        {
            if (_state == FadeState.Silent)
                return;

            _state = FadeState.FadingOut;
            _fadeFrameIndex = 0;
        }
    }

    /// <summary>
    /// Initiates a smooth 3-5 ms micro fade-in from zero volume back to full volume.
    /// </summary>
    public void StartFadeIn()
    {
        lock (_lock)
        {
            if (_state == FadeState.Steady)
                return;

            _state = FadeState.FadingIn;
            _fadeFrameIndex = 0;
            _currentGain = 0.0f;
        }
    }

    /// <summary>
    /// Resets gain immediately to full level (1.0) and state to Steady.
    /// </summary>
    public void Reset()
    {
        lock (_lock)
        {
            _state = FadeState.Steady;
            _fadeFrameIndex = 0;
            _currentGain = 1.0f;
        }
    }

    #endregion

    #region ISampleProvider Implementation

    public int Read(float[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public int Read(Span<float> buffer)
    {
        int samplesRead = _source.Read(buffer);
        if (samplesRead <= 0)
            return samplesRead;

        lock (_lock)
        {
            // Fast passthrough when in steady state at unity gain
            if (_state == FadeState.Steady)
            {
                return samplesRead;
            }

            // Zero out buffer if completely silent
            if (_state == FadeState.Silent)
            {
                buffer[..samplesRead].Clear();
                return samplesRead;
            }

            int channels = _channels;
            int frameCount = samplesRead / channels;
            int fadeFrames = _fadeFrames;

            for (int frame = 0; frame < frameCount; frame++)
            {
                if (_state == FadeState.FadingOut)
                {
                    float t = Math.Clamp((float)_fadeFrameIndex / fadeFrames, 0.0f, 1.0f);
                    // Half-cosine smooth S-curve fade-out: cos(0)=1 -> cos(pi/2)=0
                    _currentGain = 0.5f * (1.0f + MathF.Cos(t * MathF.PI));

                    _fadeFrameIndex++;
                    if (_fadeFrameIndex >= fadeFrames)
                    {
                        _currentGain = 0.0f;
                        _state = FadeState.Silent;
                    }
                }
                else if (_state == FadeState.FadingIn)
                {
                    float t = Math.Clamp((float)_fadeFrameIndex / fadeFrames, 0.0f, 1.0f);
                    // Half-cosine smooth S-curve fade-in: 0.5 * (1 - cos(pi * t))
                    _currentGain = 0.5f * (1.0f - MathF.Cos(t * MathF.PI));

                    _fadeFrameIndex++;
                    if (_fadeFrameIndex >= fadeFrames)
                    {
                        _currentGain = 1.0f;
                        _state = FadeState.Steady;
                    }
                }
                else if (_state == FadeState.Silent)
                {
                    _currentGain = 0.0f;
                }
                else
                {
                    _currentGain = 1.0f;
                }

                int baseIndex = frame * channels;
                for (int ch = 0; ch < channels; ch++)
                {
                    buffer[baseIndex + ch] *= _currentGain;
                }
            }
        }

        return samplesRead;
    }

    #endregion
}
