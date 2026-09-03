using System.Buffers;
using System.Diagnostics;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Contracts;

namespace FluentFlyoutWPF.Services;

public sealed class AlchemyFrameScheduler : IAlchemyFrameScheduler, IDisposable
{
    #region Frame Rate Throttle State & Gate Infrastructure

    private static readonly TimeSpan GateCancellationPollInterval =
        TimeSpan.FromMilliseconds(16);
    private readonly SemaphoreSlim _gate;
    private readonly object _cacheLock = new();

    private sealed class CachedFrameEntry
    {
        public uint[]? BackgroundPixels { get; set; }
        public int BackgroundLength { get; set; }
        public uint[]? CoverPixels { get; set; }
        public int CoverLength { get; set; }
        public TimeSpan Duration { get; set; }
        public long Generation { get; set; }
        public double Time { get; set; }
        public int BackgroundWidth { get; set; }
        public int BackgroundHeight { get; set; }
        public int CoverWidth { get; set; }
        public int CoverHeight { get; set; }
        public int BackgroundSegments { get; set; }
        public int CoverSegments { get; set; }
        public uint[]? ArtworkPixelsRef { get; set; }
        public long ComputedTimestamp { get; set; }
    }

    private CachedFrameEntry? _lastFrame;

    #endregion

    #region Scheduler Initialization & Gate Access

    public AlchemyFrameScheduler()
        : this(1)
    {
    }

    internal AlchemyFrameScheduler(int maximumConcurrency)
    {
        _gate = new SemaphoreSlim(maximumConcurrency, maximumConcurrency);
    }

    internal SemaphoreSlim GateForTests => _gate;

    #endregion

    #region Render Scheduling Pipeline

    public async Task<AlchemyFrameResult?> RenderAsync(
        AlchemyFrameRequest request,
        CancellationToken cancellationToken)
    {
        // 1. Verificar si un frame compatible ya fue computado recientemente (< 25ms)
        lock (_cacheLock)
        {
            if (_lastFrame != null &&
                IsRequestMatchingCache(request, _lastFrame) &&
                Stopwatch.GetElapsedTime(_lastFrame.ComputedTimestamp) < TimeSpan.FromMilliseconds(25))
            {
                return CloneFromCache(_lastFrame, request.Generation);
            }
        }

        while (!await _gate.WaitAsync(GateCancellationPollInterval).ConfigureAwait(false))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            // Comprobar la caché mientras se espera el semáforo por si otra superficie acaba de renderizarlo
            lock (_cacheLock)
            {
                if (_lastFrame != null &&
                    IsRequestMatchingCache(request, _lastFrame) &&
                    Stopwatch.GetElapsedTime(_lastFrame.ComputedTimestamp) < TimeSpan.FromMilliseconds(30))
                {
                    return CloneFromCache(_lastFrame, request.Generation);
                }
            }
        }

        try
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            lock (_cacheLock)
            {
                if (_lastFrame != null &&
                    IsRequestMatchingCache(request, _lastFrame) &&
                    Stopwatch.GetElapsedTime(_lastFrame.ComputedTimestamp) < TimeSpan.FromMilliseconds(30))
                {
                    return CloneFromCache(_lastFrame, request.Generation);
                }
            }

            AlchemyFrameResult? result = await Task.Run(
                () => RenderCore(request, cancellationToken)).ConfigureAwait(false);

            if (result is not null && !cancellationToken.IsCancellationRequested)
            {
                lock (_cacheLock)
                {
                    UpdateCache(request, result);
                }
            }

            return result;
        }
        finally
        {
            _gate.Release();
        }
    }

    private static bool IsRequestMatchingCache(AlchemyFrameRequest request, CachedFrameEntry cache)
    {
        return cache.BackgroundWidth == request.BackgroundWidth &&
               cache.BackgroundHeight == request.BackgroundHeight &&
               cache.CoverWidth == request.CoverWidth &&
               cache.CoverHeight == request.CoverHeight &&
               cache.BackgroundSegments == request.BackgroundSegments &&
               cache.CoverSegments == request.CoverSegments &&
               ReferenceEquals(cache.ArtworkPixelsRef, request.ArtworkPixels) &&
               Math.Abs(cache.Time - request.Time) < 0.04;
    }

    private void UpdateCache(AlchemyFrameRequest request, AlchemyFrameResult result)
    {
        _lastFrame ??= new CachedFrameEntry();

        int bgLen = result.BackgroundLength;
        int cvLen = result.CoverLength;

        if (result.BackgroundPixels != null && bgLen > 0)
        {
            if (_lastFrame.BackgroundPixels == null || _lastFrame.BackgroundPixels.Length < bgLen)
            {
                _lastFrame.BackgroundPixels = new uint[bgLen];
            }
            Array.Copy(result.BackgroundPixels, _lastFrame.BackgroundPixels, bgLen);
        }

        if (result.CoverPixels != null && cvLen > 0)
        {
            if (_lastFrame.CoverPixels == null || _lastFrame.CoverPixels.Length < cvLen)
            {
                _lastFrame.CoverPixels = new uint[cvLen];
            }
            Array.Copy(result.CoverPixels, _lastFrame.CoverPixels, cvLen);
        }

        _lastFrame.BackgroundLength = bgLen;
        _lastFrame.CoverLength = cvLen;
        _lastFrame.BackgroundWidth = request.BackgroundWidth;
        _lastFrame.BackgroundHeight = request.BackgroundHeight;
        _lastFrame.CoverWidth = request.CoverWidth;
        _lastFrame.CoverHeight = request.CoverHeight;
        _lastFrame.BackgroundSegments = request.BackgroundSegments;
        _lastFrame.CoverSegments = request.CoverSegments;
        _lastFrame.ArtworkPixelsRef = request.ArtworkPixels;
        _lastFrame.Time = request.Time;
        _lastFrame.Duration = result.Duration;
        _lastFrame.Generation = result.Generation;
        _lastFrame.ComputedTimestamp = Stopwatch.GetTimestamp();
    }

    private static AlchemyFrameResult? CloneFromCache(CachedFrameEntry cache, long generation)
    {
        uint[]? bg = null;
        uint[]? cv = null;

        if (cache.BackgroundLength > 0 && cache.BackgroundPixels != null)
        {
            bg = ArrayPool<uint>.Shared.Rent(cache.BackgroundLength);
            Array.Copy(cache.BackgroundPixels, bg, cache.BackgroundLength);
        }

        if (cache.CoverLength > 0 && cache.CoverPixels != null)
        {
            cv = ArrayPool<uint>.Shared.Rent(cache.CoverLength);
            Array.Copy(cache.CoverPixels, cv, cache.CoverLength);
        }

        return new AlchemyFrameResult(
            bg,
            cache.BackgroundLength,
            cv,
            cache.CoverLength,
            cache.Duration,
            generation);
    }

    #endregion

    #region Core Fractal Processing & Memory Pooling

    private static AlchemyFrameResult? RenderCore(
        AlchemyFrameRequest request,
        CancellationToken cancellationToken)
    {
        if (cancellationToken.IsCancellationRequested)
        {
            return null;
        }

        int backgroundLength = checked(request.BackgroundWidth * request.BackgroundHeight);
        int coverLength = checked(request.CoverWidth * request.CoverHeight);
        uint[]? background = backgroundLength > 0
            ? ArrayPool<uint>.Shared.Rent(backgroundLength)
            : null;
        uint[]? cover = coverLength > 0
            ? ArrayPool<uint>.Shared.Rent(coverLength)
            : null;

        try
        {
            long started = Stopwatch.GetTimestamp();

            if (background is not null)
            {
                MediaBackdropStyleService.ComputeCoverArtJuliaFractalTunnelFrame(
                    request.BackgroundWidth,
                    request.BackgroundHeight,
                    request.ArtworkPixels,
                    request.ArtworkWidth,
                    request.ArtworkHeight,
                    request.Time,
                    request.Rotation,
                    request.Bass,
                    request.Mid,
                    request.Treble,
                    request.BackgroundSegments,
                    background,
                    cancellationToken);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            if (cover is not null)
            {
                MediaBackdropStyleService.ComputeCoverArtJuliaFractalFrame(
                    request.CoverWidth,
                    request.CoverHeight,
                    request.ArtworkPixels,
                    request.ArtworkWidth,
                    request.ArtworkHeight,
                    request.Time,
                    request.Rotation,
                    request.Bass,
                    request.Mid,
                    request.Treble,
                    request.CoverSegments,
                    cover,
                    cancellationToken);
            }

            if (cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            var result = new AlchemyFrameResult(
                background,
                backgroundLength,
                cover,
                coverLength,
                Stopwatch.GetElapsedTime(started),
                request.Generation);
            background = null;
            cover = null;
            return result;
        }
        finally
        {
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

    #endregion

    #region Resource Cleanup & Gate Teardown

    public void Dispose()
    {
        _gate.Dispose();
        lock (_cacheLock)
        {
            _lastFrame = null;
        }
    }

    #endregion
}
