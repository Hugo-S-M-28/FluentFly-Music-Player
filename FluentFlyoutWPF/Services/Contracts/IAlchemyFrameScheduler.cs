using System;
using System.Buffers;
using System.Threading;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Contracts;

#region Alchemy Frame Request Definition

public sealed record AlchemyFrameRequest(
    int BackgroundWidth,
    int BackgroundHeight,
    int CoverWidth,
    int CoverHeight,
    uint[] ArtworkPixels,
    int ArtworkWidth,
    int ArtworkHeight,
    double Time,
    double Rotation,
    float Bass,
    float Mid,
    float Treble,
    int BackgroundSegments,
    int CoverSegments,
    long Generation);

#endregion

#region Alchemy Frame Result Definition

public sealed class AlchemyFrameResult : IDisposable
{
    #region Result State & Buffers

    private uint[]? _backgroundPixels;
    private uint[]? _coverPixels;

    #endregion

    #region Constructor & Metrics

    internal AlchemyFrameResult(
        uint[]? backgroundPixels,
        int backgroundLength,
        uint[]? coverPixels,
        int coverLength,
        TimeSpan duration,
        long generation)
    {
        _backgroundPixels = backgroundPixels;
        BackgroundLength = backgroundLength;
        _coverPixels = coverPixels;
        CoverLength = coverLength;
        Duration = duration;
        Generation = generation;
    }

    public uint[]? BackgroundPixels => _backgroundPixels;
    public int BackgroundLength { get; }
    public uint[]? CoverPixels => _coverPixels;
    public int CoverLength { get; }
    public TimeSpan Duration { get; }
    public long Generation { get; }

    #endregion

    #region Result Disposal

    public void Dispose()
    {
        uint[]? background =
            Interlocked.Exchange(ref _backgroundPixels, null);

        uint[]? cover =
            Interlocked.Exchange(ref _coverPixels, null);

        if (background is not null)
        {
            ArrayPool<uint>.Shared.Return(background);
        }

        if (cover is not null)
        {
            ArrayPool<uint>.Shared.Return(cover);
        }
    }

    #endregion
}

#endregion

#region Alchemy Frame Scheduler Contract

public interface IAlchemyFrameScheduler
{
    #region Rendering Operations

    /// <summary>
    /// Renders the latest requested frame. A null result means that the frame
    /// was deliberately dropped because its cancellation token was signaled.
    /// Expected frame replacement therefore does not use exceptions for flow control.
    /// </summary>
    Task<AlchemyFrameResult?> RenderAsync(
        AlchemyFrameRequest request,
        CancellationToken cancellationToken);

    #endregion
}

#endregion
