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
        while (!await _gate.WaitAsync(GateCancellationPollInterval).ConfigureAwait(false))
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return null;
            }
        }

        try
        {
            if (cancellationToken.IsCancellationRequested)
            {
                return null;
            }

            return await Task.Run(
                () => RenderCore(request, cancellationToken)).ConfigureAwait(false);
        }
        finally
        {
            _gate.Release();
        }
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

    public void Dispose() => _gate.Dispose();

    #endregion
}
