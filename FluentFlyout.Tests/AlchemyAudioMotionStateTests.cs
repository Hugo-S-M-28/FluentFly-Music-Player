using System;
using System.Windows.Media;
using FluentFlyoutWPF.Classes.Behaviors;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Services;
using Xunit;

namespace FluentFlyout.Tests;

public class AlchemyAudioMotionStateTests
{
    [Fact]
    public void ShouldAnimateFrame_AllowsSixtyHertzTransforms()
    {
        var state = new AlchemyAudioMotionState();

        Assert.True(state.ShouldAnimateFrame(TimeSpan.Zero));
        Assert.False(state.ShouldAnimateFrame(TimeSpan.FromMilliseconds(8)));
        Assert.True(state.ShouldAnimateFrame(TimeSpan.FromMilliseconds(17)));
    }

    [Fact]
    public void ShouldRenderFrame_ThrottlesHomeAlchemyToThirtyFramesPerSecond()
    {
        var state = new AlchemyAudioMotionState();

        Assert.True(state.ShouldRenderFrame(
            TimeSpan.Zero,
            MediaBackdropSurface.Home));
        Assert.False(state.ShouldRenderFrame(
            TimeSpan.FromMilliseconds(16),
            MediaBackdropSurface.Home));
        Assert.True(state.ShouldRenderFrame(
            TimeSpan.FromMilliseconds(34),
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
            TimeSpan.FromMilliseconds(42),
            MediaBackdropSurface.Taskbar));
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
}
