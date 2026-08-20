using System.Buffers;

namespace FluentFlyoutWPF.Contracts;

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

public sealed class AlchemyFrameResult : IDisposable
{
    private uint[]? _backgroundPixels;
    private uint[]? _coverPixels;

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

    public void Dispose()
    {
        uint[]? background = Interlocked.Exchange(ref _backgroundPixels, null);
        uint[]? cover = Interlocked.Exchange(ref _coverPixels, null);
        if (background is not null)
        {
            ArrayPool<uint>.Shared.Return(background);
        }

        if (cover is not null)
        {
            ArrayPool<uint>.Shared.Return(cover);
        }
    }
}

public interface IAlchemyFrameScheduler
{
    /// <summary>
    /// Renders the latest requested frame. A null result means that the frame
    /// was deliberately dropped because its cancellation token was signaled.
    /// Expected frame replacement therefore does not use exceptions for flow control.
    /// </summary>
    Task<AlchemyFrameResult?> RenderAsync(
        AlchemyFrameRequest request,
        CancellationToken cancellationToken);
}
