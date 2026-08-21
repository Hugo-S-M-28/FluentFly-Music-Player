using System;
using System.Threading;

namespace FluentFlyoutWPF.Services.Audio;

#region Types & Frame Records

/// <summary>
/// Source tap mode for spectrum visualization and DSP analysis.
/// </summary>
public enum SpectrumSourceMode
{
    PostEq = 0,
    PreEq = 1
}

public readonly record struct AudioSpectrumFrame(
    float Bass,
    float Mid,
    float Treble,
    long Sequence,
    long TimestampUtcTicks);

#endregion

public sealed class AudioSpectrumService : Contracts.IAudioSpectrumSource
{
    #region Audio Spectrum State & FFT Sample Properties

    private int _bassBits;
    private int _midBits;
    private int _trebleBits;
    private int _clientCount;
    private long _sequence;
    private long _timestampUtcTicks;

    private SpectrumSourceMode _sourceMode = SpectrumSourceMode.PostEq;

    public event Action<AudioSpectrumFrame>? SpectrumUpdated;

    public event Action<bool>? ClientActivityChanged;

    public bool HasClients => Volatile.Read(ref _clientCount) > 0;

    public SpectrumSourceMode SourceMode
    {
        get => _sourceMode;
        set => _sourceMode = value;
    }

    public AudioSpectrumFrame Current => new(
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _bassBits)),
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _midBits)),
        BitConverter.Int32BitsToSingle(Volatile.Read(ref _trebleBits)),
        Volatile.Read(ref _sequence),
        Volatile.Read(ref _timestampUtcTicks));

    #endregion

    #region Multi-Client Lease Acquisition & Ref Counting

    public IDisposable AcquireClient()
    {
        if (Interlocked.Increment(ref _clientCount) == 1)
        {
            ClientActivityChanged?.Invoke(true);
        }

        return new ClientLease(this);
    }

    private void ReleaseClient()
    {
        int remaining = Interlocked.Decrement(ref _clientCount);
        if (remaining <= 0)
        {
            if (remaining < 0)
            {
                Interlocked.Exchange(ref _clientCount, 0);
            }

            ClientActivityChanged?.Invoke(false);
        }
    }

    #endregion

    #region Spectrum Level Publishing & Reset

    internal void Publish(float bass, float mid, float treble)
    {
        bass = Math.Clamp(bass, 0f, 1f);
        mid = Math.Clamp(mid, 0f, 1f);
        treble = Math.Clamp(treble, 0f, 1f);

        Volatile.Write(ref _bassBits, BitConverter.SingleToInt32Bits(bass));
        Volatile.Write(ref _midBits, BitConverter.SingleToInt32Bits(mid));
        Volatile.Write(ref _trebleBits, BitConverter.SingleToInt32Bits(treble));
        long timestampUtcTicks = DateTime.UtcNow.Ticks;
        Volatile.Write(ref _timestampUtcTicks, timestampUtcTicks);
        long sequence = Interlocked.Increment(ref _sequence);

        SpectrumUpdated?.Invoke(new AudioSpectrumFrame(
            bass,
            mid,
            treble,
            sequence,
            timestampUtcTicks));
    }

    internal void Reset() => Publish(0f, 0f, 0f);

    #endregion

    #region Nested ClientLease Class

    private sealed class ClientLease : IDisposable
    {
        private AudioSpectrumService? _owner;

        public ClientLease(AudioSpectrumService owner)
        {
            _owner = owner;
        }

        public void Dispose()
        {
            Interlocked.Exchange(ref _owner, null)?.ReleaseClient();
        }
    }

    #endregion
}
