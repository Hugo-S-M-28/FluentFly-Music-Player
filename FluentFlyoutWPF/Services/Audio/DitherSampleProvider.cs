// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using NAudio.Wave;

namespace FluentFlyoutWPF.Services.Audio;

/// <summary>
/// High-performance TPDF (Triangular Probability Density Function) dither sample provider.
/// Eliminates quantization distortion by decorrelating truncation errors with uncolored,
/// inaudible white noise below -96 dBFS (16-bit) or -144 dBFS (24-bit).
/// Uses a lock-free XorShift PRNG for zero-latency real-time processing.
/// </summary>
public sealed class DitherSampleProvider : ISampleProvider
{
    #region PRNG State & Dither Parameters

    private readonly ISampleProvider _source;
    private readonly float _ditherScale;
    private uint _rngState1 = 0x853c49e6;
    private uint _rngState2 = 0xb3f52a71;

    public WaveFormat WaveFormat => _source.WaveFormat;
    public bool IsEnabled { get; set; } = true;

    #endregion

    #region Constructor

    /// <summary>
    /// Constructs a DitherSampleProvider.
    /// </summary>
    /// <param name="source">Input sample provider.</param>
    /// <param name="targetBitDepth">Target bit depth (16, 24, or 32 bits). Default is 24 bits.</param>
    public DitherSampleProvider(ISampleProvider source, int targetBitDepth = 24)
    {
        _source = source ?? throw new ArgumentNullException(nameof(source));
        
        // 1 LSB amplitude in normalized float [-1.0, 1.0]
        int bits = Math.Clamp(targetBitDepth, 16, 32);
        _ditherScale = 1.0f / MathF.Pow(2.0f, bits - 1);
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
        if (samplesRead <= 0 || !IsEnabled || _ditherScale <= 0.0f)
            return samplesRead;

        float scale = _ditherScale;
        uint s1 = _rngState1;
        uint s2 = _rngState2;

        for (int i = 0; i < samplesRead; i++)
        {
            // Two fast XorShift PRNG steps
            s1 ^= s1 << 13;
            s1 ^= s1 >> 17;
            s1 ^= s1 << 5;

            s2 ^= s2 << 13;
            s2 ^= s2 >> 17;
            s2 ^= s2 << 5;

            // Normalize each random uint to [-0.5, 0.5]
            float r1 = (s1 * (1.0f / 4294967296.0f)) - 0.5f;
            float r2 = (s2 * (1.0f / 4294967296.0f)) - 0.5f;

            // Triangular PDF: sum of two uniform random variables -> TPDF in [-1.0, 1.0] * scale
            float tpdf = (r1 + r2) * scale;

            buffer[i] += tpdf;
        }

        _rngState1 = s1;
        _rngState2 = s2;

        return samplesRead;
    }

    #endregion
}
