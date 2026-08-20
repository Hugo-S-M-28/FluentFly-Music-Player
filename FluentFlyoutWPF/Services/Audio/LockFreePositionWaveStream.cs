// Copyright © 2024-2026 The FluentFlyout Authors
// SPDX-License-Identifier: GPL-3.0-or-later

using System;
using System.Threading;
using NAudio.Wave;

namespace FluentFlyoutWPF.Services.Audio;

/// <summary>
/// A WaveStream wrapper that maintains a lock-free position snapshot updated on audio read cycles.
/// Allows the UI thread to query Position and CurrentTime instantly in 0ns without acquiring decoder locks.
/// </summary>
public sealed class LockFreePositionWaveStream : WaveStream
{
    private readonly WaveStream _sourceStream;
    private long _positionBytes;

    public LockFreePositionWaveStream(WaveStream sourceStream)
    {
        _sourceStream = sourceStream ?? throw new ArgumentNullException(nameof(sourceStream));
        _positionBytes = sourceStream.Position;
    }

    public WaveStream SourceStream => _sourceStream;

    public override WaveFormat WaveFormat => _sourceStream.WaveFormat;

    public override long Length => _sourceStream.Length;

    public override long Position
    {
        get => Volatile.Read(ref _positionBytes);
        set
        {
            _sourceStream.Position = value;
            Volatile.Write(ref _positionBytes, _sourceStream.Position);
        }
    }

    public override int Read(byte[] buffer, int offset, int count)
    {
        int bytesRead = _sourceStream.Read(buffer, offset, count);
        if (bytesRead > 0)
        {
            Volatile.Write(ref _positionBytes, _sourceStream.Position);
        }
        return bytesRead;
    }

    public override int Read(Span<byte> buffer)
    {
        int bytesRead = _sourceStream.Read(buffer);
        if (bytesRead > 0)
        {
            Volatile.Write(ref _positionBytes, _sourceStream.Position);
        }
        return bytesRead;
    }

    protected override void Dispose(bool disposing)
    {
        if (disposing)
        {
            _sourceStream.Dispose();
        }
        base.Dispose(disposing);
    }
}
