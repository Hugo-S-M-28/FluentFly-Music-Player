// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.IO;
using System.Runtime.InteropServices;
using NAudio.Wave;
using NVorbis;

namespace FluentFlyoutWPF.Services.Audio;

/// <summary>
/// A WaveStream wrapper around NVorbis's VorbisReader to natively decode Ogg Vorbis files.
/// </summary>
public class VorbisWaveStream : WaveStream
{
    #region Decoder Initialization & Stream Metadata

    private readonly VorbisReader _reader;
    private readonly WaveFormat _waveFormat;
    private readonly long _length;

    public VorbisWaveStream(string filePath)
    {
        _reader = new VorbisReader(filePath);
        _waveFormat = WaveFormat.CreateIeeeFloatWaveFormat(_reader.SampleRate, _reader.Channels);
        _length = CalculateAlignedLength();
    }

    public VorbisWaveStream(Stream stream)
    {
        _reader = new VorbisReader(stream);
        _waveFormat = WaveFormat.CreateIeeeFloatWaveFormat(_reader.SampleRate, _reader.Channels);
        _length = CalculateAlignedLength();
    }

    public override WaveFormat WaveFormat => _waveFormat;

    public override long Length => _length;

    #endregion

    #region WaveStream Timeline Position & Seeking Logic

    public override long Position
    {
        get
        {
            try
            {
                return (long)(_reader.TimePosition.TotalSeconds * _waveFormat.AverageBytesPerSecond);
            }
            catch
            {
                return 0;
            }
        }
        set
        {
            lock (this)
            {
                try
                {
                    long safeValue = AlignToBlock(Math.Clamp(value, 0, Length));
                    double targetSeconds = (double)safeValue / _waveFormat.AverageBytesPerSecond;
                    _reader.TimePosition = TimeSpan.FromSeconds(targetSeconds);
                }
                catch
                {
                }
            }
        }
    }

    #endregion

    #region Sample Decoding & Float-to-Byte Marshalling

    public override int Read(byte[] buffer, int offset, int count)
    {
        return Read(buffer.AsSpan(offset, count));
    }

    public override int Read(Span<byte> buffer)
    {
        lock (this)
        {
            int floatCount = buffer.Length / 4;
            if (floatCount <= 0) return 0;

            float[] floatBuffer = new float[floatCount];
            int readSamples = _reader.ReadSamples(floatBuffer, 0, floatCount);
            if (readSamples <= 0) return 0;

            var floatBytes = MemoryMarshal.AsBytes<float>(floatBuffer.AsSpan(0, readSamples));
            floatBytes.CopyTo(buffer);
            return floatBytes.Length;
        }
    }

    #endregion

    #region Stream Length Calculation & Alignment Math

    private long CalculateAlignedLength()
    {
        long estimatedLength = (long)Math.Round(_reader.TotalTime.TotalSeconds * _waveFormat.AverageBytesPerSecond);
        return AlignToBlock(Math.Max(0, estimatedLength));
    }

    private long AlignToBlock(long value)
    {
        int blockAlign = Math.Max(1, _waveFormat.BlockAlign);
        return value - (value % blockAlign);
    }

    #endregion

    #region Resource Disposal & Stream Teardown

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _reader.Dispose();
        }
        base.Dispose(disposing);
    }

    #endregion
}
