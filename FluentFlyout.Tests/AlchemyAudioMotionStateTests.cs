using System;
using System.Windows.Media;
using FluentFlyoutWPF.Behaviors;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Services;
using Xunit;

namespace FluentFlyout.Tests;

public class AlchemyAudioMotionStateTests
{
    [Fact]
    public async Task FrameScheduler_RendersOwnedBuffersAndPreservesGeneration()
    {
        using var scheduler = new AlchemyFrameScheduler();
        AlchemyFrameRequest request = CreateRequest(64, 36, generation: 19);

        using AlchemyFrameResult? result = await scheduler.RenderAsync(
            request,
            TestContext.Current.CancellationToken);

        Assert.NotNull(result);
        Assert.Equal(19, result.Generation);
        Assert.Equal(64 * 36, result.BackgroundLength);
        Assert.Equal(64 * 36, result.CoverLength);
        Assert.Contains(result.BackgroundPixels!, pixel => pixel != 0);
        Assert.Contains(result.CoverPixels!, pixel => pixel != 0);
    }

    [Fact]
    public async Task FrameScheduler_ConcurrentSurfaces_SharesComputedFrameFromCache()
    {
        using var scheduler = new AlchemyFrameScheduler();
        uint[] artwork = Enumerable.Repeat(0xFF336699u, 16 * 16).ToArray();

        var request1 = new AlchemyFrameRequest(
            64, 36, 64, 36, artwork, 16, 16, 1.25, 45.0, 0.5f, 0.4f, 0.3f, 8, 12, Generation: 101);
        var request2 = new AlchemyFrameRequest(
            64, 36, 64, 36, artwork, 16, 16, 1.25, 45.0, 0.5f, 0.4f, 0.3f, 8, 12, Generation: 202);

        // Disparar ambas solicitudes casi simultáneamente simulando HomePage y TaskbarWindow
        Task<AlchemyFrameResult?> task1 = scheduler.RenderAsync(request1, TestContext.Current.CancellationToken);
        Task<AlchemyFrameResult?> task2 = scheduler.RenderAsync(request2, TestContext.Current.CancellationToken);

        AlchemyFrameResult?[] results = await Task.WhenAll(task1, task2);

        using var result1 = results[0];
        using var result2 = results[1];

        Assert.NotNull(result1);
        Assert.NotNull(result2);
        Assert.Equal(101, result1.Generation);
        Assert.Equal(202, result2.Generation);
        Assert.Equal(result1.BackgroundLength, result2.BackgroundLength);
        Assert.Equal(result1.CoverLength, result2.CoverLength);
        Assert.True(result1.BackgroundPixels.AsSpan(0, result1.BackgroundLength).SequenceEqual(result2.BackgroundPixels.AsSpan(0, result2.BackgroundLength)));
        Assert.True(result1.CoverPixels.AsSpan(0, result1.CoverLength).SequenceEqual(result2.CoverPixels.AsSpan(0, result2.CoverLength)));
    }

    [Fact]
    public async Task FrameScheduler_CancelsRequestWaitingForGlobalLease()
    {
        using var scheduler = new AlchemyFrameScheduler(1);
        await scheduler.GateForTests.WaitAsync(TestContext.Current.CancellationToken);
        using var cancellation = new CancellationTokenSource();

        try
        {
            Task<AlchemyFrameResult?> render = scheduler.RenderAsync(
                CreateRequest(64, 36),
                cancellation.Token);
            cancellation.Cancel();

            Assert.Null(await render);
        }
        finally
        {
            scheduler.GateForTests.Release();
        }
    }

    [Fact]
    public async Task FrameScheduler_CancelsActiveKernel()
    {
        using var scheduler = new AlchemyFrameScheduler();
        using var cancellation = new CancellationTokenSource();
        Task<AlchemyFrameResult?> render = scheduler.RenderAsync(
            CreateRequest(2048, 1152),
            cancellation.Token);

        await Task.Delay(10, TestContext.Current.CancellationToken);
        cancellation.Cancel();

        Assert.Null(await render);
    }

    [Fact]
    public void RenderingSuspensionState_CanPauseAndResumeWithoutDroppingSpectrum()
    {
        var state = new AlchemyAudioMotionState();
        var frame = new AudioSpectrumFrame(0.3f, 0.4f, 0.5f, 2, DateTime.UtcNow.Ticks);

        state.UpdateSpectrum(frame);
        state.SetRenderingSuspended(true);
        Assert.True(state.IsRenderingSuspended);
        Assert.Equal(frame, state.CurrentSpectrum);

        state.SetRenderingSuspended(false);
        Assert.False(state.IsRenderingSuspended);
        Assert.Equal(frame, state.CurrentSpectrum);
    }

    [Fact]
    public async Task PixelKernels_RenderIntoWorkerOwnedBuffersWithoutWpfBitmapAccess()
    {
        uint[] artwork = Enumerable.Repeat(0xFFFF6600u, 16 * 16).ToArray();
        uint[] background = new uint[32 * 18];
        uint[] cover = new uint[32 * 18];

        await Task.Run(() =>
        {
            MediaBackdropStyleService.ComputeCoverArtJuliaFractalTunnelFrame(
                32, 18, artwork, 16, 16, 0.25, 10, 0.5f, 0.3f, 0.2f, 8, background);
            MediaBackdropStyleService.ComputeCoverArtJuliaFractalFrame(
                32, 18, artwork, 16, 16, 0.25, 10, 0.5f, 0.3f, 0.2f, 12, cover);
        }, TestContext.Current.CancellationToken);

        Assert.Contains(background, pixel => pixel != 0);
        Assert.Contains(cover, pixel => pixel != 0);
    }

    [Fact]
    public void ShouldAnimateFrame_AllowsSixtyHertzTransforms()
    {
        var state = new AlchemyAudioMotionState();

        Assert.True(state.ShouldAnimateFrame(TimeSpan.Zero));
        Assert.False(state.ShouldAnimateFrame(TimeSpan.FromMilliseconds(8)));
        Assert.True(state.ShouldAnimateFrame(TimeSpan.FromMilliseconds(17)));
    }

    [Fact]
    public void ShouldRenderFrame_UsesBalancedTwentyFourFramesPerSecondByDefault()
    {
        var state = new AlchemyAudioMotionState();

        Assert.True(state.ShouldRenderFrame(
            TimeSpan.Zero,
            MediaBackdropSurface.Home));
        Assert.False(state.ShouldRenderFrame(
            TimeSpan.FromMilliseconds(16),
            MediaBackdropSurface.Home));
        Assert.False(state.ShouldRenderFrame(
            TimeSpan.FromMilliseconds(34),
            MediaBackdropSurface.Home));
        Assert.True(state.ShouldRenderFrame(
            TimeSpan.FromMilliseconds(42),
            MediaBackdropSurface.Home));
    }

    [Fact]
    public void ShouldRenderFrame_UsesLowerCadenceForTaskbarSurface()
    {
        var state = new AlchemyAudioMotionState();

        Assert.True(state.ShouldRenderFrame(
            TimeSpan.Zero,
            MediaBackdropSurface.Taskbar));
        Assert.False(state.ShouldRenderFrame(
            TimeSpan.FromMilliseconds(34),
            MediaBackdropSurface.Taskbar));
        Assert.True(state.ShouldRenderFrame(
            TimeSpan.FromMilliseconds(50),
            MediaBackdropSurface.Taskbar));
    }

    [Fact]
    public void RecordRenderDuration_DegradesCadenceAfterRepeatedOverBudgetFrames()
    {
        var state = new AlchemyAudioMotionState();

        for (int frame = 0; frame < 5; frame++)
        {
            state.RecordRenderDuration(TimeSpan.FromMilliseconds(80), MediaBackdropSurface.Home);
        }

        Assert.Equal(TimeSpan.FromSeconds(1.0 / 15.0),
            state.ResolveFrameInterval(MediaBackdropSurface.Home));
    }

    [Fact]
    public void RecordRenderDuration_NeverRaisesTaskbarAboveTwentyFramesPerSecond()
    {
        var state = new AlchemyAudioMotionState();

        for (int frame = 0; frame < 150; frame++)
        {
            state.RecordRenderDuration(TimeSpan.FromMilliseconds(1), MediaBackdropSurface.Taskbar);
        }

        Assert.Equal(TimeSpan.FromSeconds(1.0 / 20.0),
            state.ResolveFrameInterval(MediaBackdropSurface.Taskbar));
    }

    [Fact]
    public void UpdateSpectrum_TransfersThePublishedBandSnapshot()
    {
        var state = new AlchemyAudioMotionState();
        var frame = new AudioSpectrumFrame(
            Bass: 0.2f,
            Mid: 0.5f,
            Treble: 0.8f,
            Sequence: 7,
            TimestampUtcTicks: 1234);

        state.UpdateSpectrum(frame);

        Assert.Equal(frame, state.CurrentSpectrum);
    }

    [Fact]
    public void Advance_BassExpandsArtworkAndMidRaisesOpacitySmoothly()
    {
        var state = new AlchemyAudioMotionState();
        const double baseScale = 1.05;
        const double baseOpacity = 0.82;

        double opacity = state.Advance(
            bass: 1f,
            mid: 1f,
            treble: 0f,
            renderingTime: TimeSpan.FromSeconds(1.0 / 60.0),
            isTaskbar: false,
            baseScale,
            baseOpacity);

        var scale = Assert.IsType<ScaleTransform>(state.Transform.Children[0]);
        Assert.Single(state.Transform.Children);
        Assert.InRange(state.Bass, 0f, 1f);
        Assert.True(scale.ScaleX > baseScale);
        Assert.Equal(scale.ScaleX, scale.ScaleY);
        Assert.InRange(opacity, baseOpacity * 0.92, baseOpacity * 1.0);
    }

    [Fact]
    public void Advance_TrebleAddsMicroScaleModulationWithoutRotatingContainer()
    {
        var lowTreble = new AlchemyAudioMotionState();
        var highTreble = new AlchemyAudioMotionState();

        var lowImage = CreateMockDrawingImage(out _, out var lowScale, out _);
        var highImage = CreateMockDrawingImage(out _, out var highScale, out _);

        for (int frame = 1; frame <= 60; frame++)
        {
            TimeSpan renderingTime = TimeSpan.FromSeconds(frame / 60.0);
            lowTreble.Advance(0f, 0f, 0f, renderingTime, false, 1.05, 0.82, lowImage);
            highTreble.Advance(0f, 0f, 1f, renderingTime, false, 1.05, 0.82, highImage);
        }

        Assert.Single(lowTreble.Transform.Children);
        Assert.Single(highTreble.Transform.Children);
        Assert.True(highScale.ScaleX > lowScale.ScaleX);
        Assert.InRange(highTreble.Treble, 0f, 1f);
    }

    [Fact]
    public void Advance_WithoutAudioEnergyKeepsAlchemyStill()
    {
        var state = new AlchemyAudioMotionState();

        for (int frame = 1; frame <= 120; frame++)
        {
            state.Advance(
                0f,
                0f,
                0f,
                TimeSpan.FromSeconds(frame / 60.0),
                false,
                1.05,
                0.82);
        }

        var scale = Assert.IsType<ScaleTransform>(Assert.Single(
            state.Transform.Children));
        Assert.Equal(1.05, scale.ScaleX);
        Assert.Equal(1.05, scale.ScaleY);
        Assert.Equal(0, state.Treble);
        Assert.Equal(0.0, state.Time);
        Assert.Equal(0.0, state.RotationAngle);
        Assert.True(state.IsSettledAtRest);
    }

    [Fact]
    public void Advance_WithoutAudioEnergy_FreezesTimeAndRotation()
    {
        var state = new AlchemyAudioMotionState();

        for (int frame = 1; frame <= 60; frame++)
        {
            state.Advance(
                bass: 0f,
                mid: 0f,
                treble: 0f,
                renderingTime: TimeSpan.FromSeconds(frame / 60.0),
                isTaskbar: false,
                baseScale: 1.05,
                baseOpacity: 0.82);
        }

        Assert.Equal(0.0, state.Time);
        Assert.Equal(0.0, state.RotationAngle);
        Assert.True(state.IsSettledAtRest);
        Assert.True(state.HasSettledFrameRendered);
    }

    [Fact]
    public void Advance_TransitionFromAudioToRest_SmoothlySettles()
    {
        var state = new AlchemyAudioMotionState();

        // 1. Audio active
        for (int frame = 1; frame <= 30; frame++)
        {
            state.Advance(
                bass: 0.8f,
                mid: 0.5f,
                treble: 0.7f,
                renderingTime: TimeSpan.FromSeconds(frame / 60.0),
                isTaskbar: false,
                baseScale: 1.05,
                baseOpacity: 0.82);
        }

        Assert.False(state.IsSettledAtRest);
        Assert.True(state.Time > 0.0);
        Assert.True(state.RotationAngle > 0.0);

        // 2. Audio stops - smooth decay
        for (int frame = 31; frame <= 120; frame++)
        {
            state.Advance(
                bass: 0f,
                mid: 0f,
                treble: 0f,
                renderingTime: TimeSpan.FromSeconds(frame / 60.0),
                isTaskbar: false,
                baseScale: 1.05,
                baseOpacity: 0.82);
        }

        Assert.True(state.IsSettledAtRest);
        Assert.True(state.HasSettledFrameRendered);
        double frozenTime = state.Time;
        double frozenRotation = state.RotationAngle;

        // 3. Further idle frames don't advance time or rotation
        for (int frame = 121; frame <= 180; frame++)
        {
            state.Advance(
                bass: 0f,
                mid: 0f,
                treble: 0f,
                renderingTime: TimeSpan.FromSeconds(frame / 60.0),
                isTaskbar: false,
                baseScale: 1.05,
                baseOpacity: 0.82);
        }

        Assert.Equal(frozenTime, state.Time);
        Assert.Equal(frozenRotation, state.RotationAngle);
    }

    [Fact]
    public void Advance_WithAudioActive_ResumesMovement()
    {
        var state = new AlchemyAudioMotionState();

        // Start settled
        state.Advance(0f, 0f, 0f, TimeSpan.FromSeconds(1.0 / 60.0), false, 1.05, 0.82);
        Assert.True(state.IsSettledAtRest);

        // Resume audio
        state.Advance(0.9f, 0.6f, 0.8f, TimeSpan.FromSeconds(2.0 / 60.0), false, 1.05, 0.82);
        Assert.False(state.IsSettledAtRest);
        Assert.False(state.HasSettledFrameRendered);
        Assert.True(state.Time > 0.0);
        Assert.True(state.RotationAngle > 0.0);
    }

    [Fact]
    public void RenderAsync_NotScheduledWhenSettledAtRest()
    {
        var state = new AlchemyAudioMotionState();
        var scheduler = new FakeAlchemyFrameScheduler();
        var drawingImage = CreateMockDrawingImageWithWriteableBitmap(out var fractalBitmap);

        // Advance while settled
        state.Advance(
            bass: 0f,
            mid: 0f,
            treble: 0f,
            renderingTime: TimeSpan.FromSeconds(1.0 / 30.0),
            isTaskbar: false,
            baseScale: 1.05,
            baseOpacity: 0.82,
            backdropSource: drawingImage,
            renderPixels: true,
            scheduler: scheduler);

        int initialRequests = scheduler.RequestCount;

        // Subsequent idle frames while settled at rest must NOT schedule further frames
        for (int frame = 2; frame <= 30; frame++)
        {
            state.Advance(
                bass: 0f,
                mid: 0f,
                treble: 0f,
                renderingTime: TimeSpan.FromSeconds(frame / 30.0),
                isTaskbar: false,
                baseScale: 1.05,
                baseOpacity: 0.82,
                backdropSource: drawingImage,
                renderPixels: true,
                scheduler: scheduler);
        }

        Assert.Equal(initialRequests, scheduler.RequestCount);
    }

    [Fact]
    public void Advance_TaskbarUsesARestrictedBassScaleRange()
    {
        var home = new AlchemyAudioMotionState();
        var taskbar = new AlchemyAudioMotionState();

        for (int frame = 1; frame <= 30; frame++)
        {
            TimeSpan renderingTime = TimeSpan.FromSeconds(frame / 60.0);
            home.Advance(1f, 0f, 0f, renderingTime, false, 1.05, 0.82);
            taskbar.Advance(1f, 0f, 0f, renderingTime, true, 1.05, 0.82);
        }

        var homeScale = Assert.IsType<ScaleTransform>(home.Transform.Children[0]);
        var taskbarScale = Assert.IsType<ScaleTransform>(taskbar.Transform.Children[0]);
        Assert.True(homeScale.ScaleX > taskbarScale.ScaleX);
    }

    [Fact]
    public void Advance_AnimatesInternalDrawingImagePatternTransformsWhenAudioIsActive()
    {
        var state = new AlchemyAudioMotionState();
        var drawingImage = CreateMockDrawingImage(out _, out var patternScale, out var patternRotate);

        // Advance with active audio energy
        state.Advance(
            bass: 0.8f,
            mid: 0.5f,
            treble: 0.9f,
            renderingTime: TimeSpan.FromSeconds(1.0 / 30.0),
            isTaskbar: false,
            baseScale: 1.05,
            baseOpacity: 0.82,
            backdropSource: drawingImage);

        Assert.True(patternRotate.Angle > 0);
        Assert.True(patternScale.ScaleX > 1.0);
        Assert.True(state.RotationAngle > 0);

        // Let energy decay to 0 over multiple idle frames
        for (int frame = 2; frame <= 60; frame++)
        {
            state.Advance(
                bass: 0f,
                mid: 0f,
                treble: 0f,
                renderingTime: TimeSpan.FromSeconds(frame / 30.0),
                isTaskbar: false,
                baseScale: 1.05,
                baseOpacity: 0.82,
                backdropSource: drawingImage);
        }

        double staticAngle = patternRotate.Angle;

        // One more idle frame
        state.Advance(
            bass: 0f,
            mid: 0f,
            treble: 0f,
            renderingTime: TimeSpan.FromSeconds(61.0 / 30.0),
            isTaskbar: false,
            baseScale: 1.05,
            baseOpacity: 0.82,
            backdropSource: drawingImage);

        // Angle should stay static when audio energy has decayed to 0
        Assert.Equal(staticAngle, patternRotate.Angle);
    }

    private static DrawingImage CreateMockDrawingImage(
        out DrawingGroup animatedPattern,
        out ScaleTransform patternScale,
        out RotateTransform patternRotate)
    {
        var clip = new RectangleGeometry(new System.Windows.Rect(0, 0, 100, 100));
        var root = new DrawingGroup();
        root.Children.Add(new DrawingGroup()); // Layer 0: fractalLayer
        root.Children.Add(new DrawingGroup()); // Layer 1: ambientLayer

        var patternTransform = new TransformGroup();
        patternScale = new ScaleTransform(1.0, 1.0, 50, 50);
        patternRotate = new RotateTransform(0.0, 50, 50);
        patternTransform.Children.Add(patternScale);
        patternTransform.Children.Add(patternRotate);

        animatedPattern = new DrawingGroup
        {
            ClipGeometry = clip,
            Transform = patternTransform
        };
        root.Children.Add(animatedPattern); // Layer 2: animatedPattern
        root.Children.Add(new DrawingGroup()); // Layer 3: ribbonParticleLayer
        root.Children.Add(new DrawingGroup()); // Layer 4: readabilityLayer

        return new DrawingImage(root);
    }

    private static DrawingImage CreateMockDrawingImageWithWriteableBitmap(out System.Windows.Media.Imaging.WriteableBitmap fractalBitmap)
    {
        fractalBitmap = new System.Windows.Media.Imaging.WriteableBitmap(64, 36, 96, 96, PixelFormats.Bgra32, null);
        var fractalLayer = new DrawingGroup();
        using (var dc = fractalLayer.Open())
        {
            dc.DrawImage(fractalBitmap, new System.Windows.Rect(0, 0, 64, 36));
        }

        var root = new DrawingGroup();
        root.Children.Add(fractalLayer); // Layer 0
        root.Children.Add(new DrawingGroup()); // Layer 1
        root.Children.Add(new DrawingGroup()); // Layer 2
        root.Children.Add(new DrawingGroup()); // Layer 3

        return new DrawingImage(root);
    }

    private sealed class FakeAlchemyFrameScheduler : IAlchemyFrameScheduler
    {
        public int RequestCount { get; private set; }

        public Task<AlchemyFrameResult?> RenderAsync(AlchemyFrameRequest request, CancellationToken cancellationToken)
        {
            RequestCount++;
            return Task.FromResult<AlchemyFrameResult?>(null);
        }
    }

    private static AlchemyFrameRequest CreateRequest(
        int width,
        int height,
        long generation = 1)
    {
        uint[] artwork = Enumerable.Repeat(0xFFFF6600u, 16 * 16).ToArray();
        return new AlchemyFrameRequest(
            width,
            height,
            width,
            height,
            artwork,
            16,
            16,
            0.25,
            10,
            0.5f,
            0.3f,
            0.2f,
            8,
            12,
            generation);
    }
}
