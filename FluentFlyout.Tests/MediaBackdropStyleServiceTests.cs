using System;
using System.Reflection;
using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Services;
using Xunit;

namespace FluentFlyout.Tests;

[Collection("MediaBackdrop")]
public class MediaBackdropStyleServiceTests
{
    [Fact]
    public void CreateBackdropImageSource_WithOptionIndexZero_ReturnsNull()
    {
        var result = MediaBackdropStyleService.CreateBackdropImageSource(
            0,
            MediaBackdropSurface.Flyout,
            null,
            200,
            200);

        Assert.Null(result);
    }

    [Fact]
    public void CreateBackdropImageSource_WithNullImageSource_ReturnsFallback()
    {
        var result = MediaBackdropStyleService.CreateBackdropImageSource(
            1,
            MediaBackdropSurface.Flyout,
            null,
            200,
            200);

        Assert.NotNull(result);
    }

    [Fact]
    public void CreateBackdropImageSource_WithDownloadingImageSource_ReturnsFallback()
    {
        var bitmapImage = new BitmapImage();
        typeof(BitmapImage)
            .GetField("_isDownloading", BindingFlags.Instance | BindingFlags.NonPublic)!
            .SetValue(bitmapImage, true);

        var result = MediaBackdropStyleService.CreateBackdropImageSource(
            1,
            MediaBackdropSurface.Flyout,
            bitmapImage,
            200,
            200);

        Assert.NotNull(result);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ResolveEffectiveBlurRadius_TaskbarBlurIsAdditiveWithoutObscuringTheSurface(int optionIndex)
    {
        double baseRadius = MediaBackdropStyleService.ResolveEffectiveBlurRadius(
            optionIndex,
            MediaBackdropSurface.Taskbar);
        double withWidgetBlur = MediaBackdropStyleService.ResolveEffectiveBlurRadius(
            optionIndex,
            MediaBackdropSurface.Taskbar,
            additionalBlurRadius: 12);

        Assert.True(withWidgetBlur > baseRadius);
        Assert.True(withWidgetBlur <= 12);
    }

    [Fact]
    public void ResolveSurfacePreset_SoftBlurRemainsVisibleOnTaskbar()
    {
        MediaBackdropSurfacePreset preset = MediaBackdropStyleService.ResolveSurfacePreset(
            3,
            MediaBackdropSurface.Taskbar);

        Assert.True(preset.Opacity >= 0.68);
        Assert.True(preset.BlurRadius <= 8);
    }

    [Fact]
    public void ResolveSurfacePreset_FiveOptionsRemainVisuallyDistinct()
    {
        MediaBackdropSurfacePreset none =
            MediaBackdropStyleService.ResolveSurfacePreset(
                0,
                MediaBackdropSurface.Home);
        MediaBackdropSurfacePreset coverGlow =
            MediaBackdropStyleService.ResolveSurfacePreset(
                1,
                MediaBackdropSurface.Home);
        MediaBackdropSurfacePreset risingGlow =
            MediaBackdropStyleService.ResolveSurfacePreset(
                2,
                MediaBackdropSurface.Home);
        MediaBackdropSurfacePreset softBlur =
            MediaBackdropStyleService.ResolveSurfacePreset(
                3,
                MediaBackdropSurface.Home);
        MediaBackdropSurfacePreset alchemy =
            MediaBackdropStyleService.ResolveSurfacePreset(
                4,
                MediaBackdropSurface.Home);

        Assert.Equal(0, none.Opacity);
        Assert.IsType<RadialGradientBrush>(coverGlow.OpacityMask);
        Assert.IsType<LinearGradientBrush>(risingGlow.OpacityMask);
        Assert.Null(softBlur.OpacityMask);
        Assert.Null(alchemy.OpacityMask);
        Assert.InRange(softBlur.BlurRadius, 14, 20);
        Assert.InRange(softBlur.Opacity, 0.80, 0.96);
        Assert.InRange(alchemy.BlurRadius, 14, 18);
        Assert.InRange(alchemy.Opacity, 0.80, 0.96);
    }

    [Fact]
    public void GetDefinition_AlchemyExposesPresetFourMetadata()
    {
        MediaBackdropStyleDefinition definition =
            MediaBackdropStyleService.GetDefinition(4);

        Assert.Equal(4, definition.Id);
        Assert.Equal("Alquimia", definition.NameEs);
        Assert.Equal(MediaBackdropMaskKind.None, definition.MaskKind);
        Assert.Equal(1.01, definition.Scale);
    }

    [Fact]
    public void CreateBackdropImageSource_SoftBlurBuildsTaskbarSurfaceInsteadOfUsingThinCoverCrop()
    {
        var source = new RenderTargetBitmap(16, 16, 96, 96, PixelFormats.Pbgra32);

        ImageSource? result = MediaBackdropStyleService.CreateBackdropImageSource(
            3,
            MediaBackdropSurface.Taskbar,
            source,
            240,
            40);

        Assert.NotNull(result);
        Assert.IsType<RenderTargetBitmap>(result);
        Assert.NotSame(source, result);
    }

    [Theory]
    [InlineData(MediaBackdropSurface.Flyout)]
    [InlineData(MediaBackdropSurface.Taskbar)]
    public void CreateBackdropImageSource_StandardSurfaceCentersArtworkContent(
        MediaBackdropSurface surface)
    {
        WriteableBitmap source = CreateHorizontalBandArtwork();
        var result = Assert.IsType<RenderTargetBitmap>(
            MediaBackdropStyleService.CreateBackdropImageSource(
                3,
                surface,
                source,
                240,
                40));
        byte[] pixels = new byte[result.PixelWidth * result.PixelHeight * 4];
        result.CopyPixels(pixels, result.PixelWidth * 4, 0);

        (byte topB, byte topG, byte topR) = ReadPixel(
            pixels,
            result.PixelWidth,
            result.PixelWidth / 2,
            2);
        (byte bottomB, byte bottomG, byte bottomR) = ReadPixel(
            pixels,
            result.PixelWidth,
            result.PixelWidth / 2,
            result.PixelHeight - 3);

        Assert.True(topG > topR && topG > topB);
        Assert.True(bottomG > bottomR && bottomG > bottomB);
    }

    [Fact]
    public void CreateBackdropImageSource_SoftBlurPreservesArtworkSpatialContrast()
    {
        var source = CreateSplitArtwork();

        var result = Assert.IsType<RenderTargetBitmap>(
            MediaBackdropStyleService.CreateBackdropImageSource(
                3,
                MediaBackdropSurface.Home,
                source,
                160,
                90));
        byte[] pixels = new byte[result.PixelWidth * result.PixelHeight * 4];
        result.CopyPixels(
            pixels,
            result.PixelWidth * 4,
            0);

        (double leftR, double leftG, double leftB) =
            AverageHalf(pixels, result.PixelWidth, result.PixelHeight, left: true);
        (double rightR, double rightG, double rightB) =
            AverageHalf(pixels, result.PixelWidth, result.PixelHeight, left: false);
        double colorDistance = Math.Sqrt(
            Math.Pow(leftR - rightR, 2) +
            Math.Pow(leftG - rightG, 2) +
            Math.Pow(leftB - rightB, 2));

        Assert.True(colorDistance > 80);
    }

    [Fact]
    public void HomeBackdrop_UsesExactSurfaceSizeAndACenteredFillArtworkBrush()
    {
        var artwork = new RenderTargetBitmap(320, 320, 96, 96, PixelFormats.Pbgra32);

        var result = Assert.IsType<RenderTargetBitmap>(
            MediaBackdropStyleService.CreateBackdropImageSource(
                3,
                MediaBackdropSurface.Home,
                artwork,
                511,
                894));
        ImageBrush brush = PageBackdropPositionService.CreateCenteredFillBrush(artwork);

        Assert.Equal(511, result.PixelWidth);
        Assert.Equal(894, result.PixelHeight);
        Assert.Equal(Stretch.UniformToFill, brush.Stretch);
        Assert.Equal(AlignmentX.Center, brush.AlignmentX);
        Assert.Equal(AlignmentY.Center, brush.AlignmentY);
        Assert.True(brush.IsFrozen);
    }

    [Theory]
    [InlineData(512, 704, 0, 96, 512)]
    [InlineData(1500, 1330, 85, 0, 1330)]
    public void CalculateCenteredArtworkRect_KeepsSquareArtworkCenteredOnHomeSurface(
        double targetWidth,
        double targetHeight,
        double expectedX,
        double expectedY,
        double expectedSize)
    {
        var result = PageBackdropPositionService.CalculateCenteredArtworkRect(
            320,
            320,
            new System.Windows.Rect(0, 0, targetWidth, targetHeight));

        Assert.Equal(expectedX, result.X, precision: 6);
        Assert.Equal(expectedY, result.Y, precision: 6);
        Assert.Equal(expectedSize, result.Width, precision: 6);
        Assert.Equal(expectedSize, result.Height, precision: 6);
        Assert.Equal(targetWidth * 0.5, result.X + (result.Width * 0.5), precision: 6);
        Assert.Equal(targetHeight * 0.5, result.Y + (result.Height * 0.5), precision: 6);
    }

    [Fact]
    public void CalculateCenteredArtworkRect_ReducedScaleShowsTheCompleteCoverWithBreathingRoom()
    {
        var result = PageBackdropPositionService.CalculateCenteredArtworkRect(
            320,
            320,
            new System.Windows.Rect(0, 0, 1500, 900),
            containedScale: 0.86);

        Assert.Equal(774, result.Width, precision: 6);
        Assert.Equal(774, result.Height, precision: 6);
        Assert.Equal(363, result.X, precision: 6);
        Assert.Equal(63, result.Y, precision: 6);
    }

    [Theory]
    [InlineData(1, 0.85)]
    [InlineData(2, 0.85)]
    [InlineData(3, 0.85)]
    public void HomeArtworkStyles_UseContainedCoverWithoutZoomCrop(
        int optionIndex,
        double expectedOpacity)
    {
        BackdropArtworkComposition composition =
            MediaBackdropStyleService.ResolveArtworkComposition(
                optionIndex,
                MediaBackdropSurface.Home);

        Assert.Equal(0.82, composition.ContainedScale);
        Assert.Equal(expectedOpacity, composition.ContainedOpacity);
        Assert.True(composition.FillOpacity > 0);
        Assert.True(composition.ContainedOpacity > composition.FillOpacity);
    }

    [Theory]
    [InlineData(512, 704, true)]
    [InlineData(560, 1024, true)]
    [InlineData(1266, 875, false)]
    [InlineData(0, 704, false)]
    public void ShouldUseContainedHomeArtwork_OnlyUsesTheNonCroppingTreatmentOnTallSurfaces(
        double width,
        double height,
        bool expected)
    {
        Assert.Equal(
            expected,
            PageBackdropPositionService.ShouldUseContainedArtwork(width, height));
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ResolveSurfacePreset_HomeDoesNotScaleTheCompletedBackdrop(int optionIndex)
    {
        MediaBackdropSurfacePreset preset =
            MediaBackdropStyleService.ResolveSurfacePreset(
                optionIndex,
                MediaBackdropSurface.Home);

        Assert.Equal(1.0, preset.Scale);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ResolveSurfacePreset_FlyoutAvoidsExcessiveArtworkOverscan(int optionIndex)
    {
        MediaBackdropSurfacePreset preset =
            MediaBackdropStyleService.ResolveSurfacePreset(
                optionIndex,
                MediaBackdropSurface.Flyout);

        Assert.InRange(preset.Scale, 1.0, 1.02);
    }

    [Fact]
    public void ResolveSurfacePreset_SoftBlurKeepsArtworkRecognizableOnHome()
    {
        MediaBackdropSurfacePreset preset =
            MediaBackdropStyleService.ResolveSurfacePreset(
                3,
                MediaBackdropSurface.Home);

        Assert.InRange(preset.BlurRadius, 14, 20);
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    [InlineData(4)]
    public void ResolveSurfacePreset_TaskbarKeepsBackdropOverscanMinimal(int optionIndex)
    {
        MediaBackdropSurfacePreset preset =
            MediaBackdropStyleService.ResolveSurfacePreset(
                optionIndex,
                MediaBackdropSurface.Taskbar);

        Assert.InRange(preset.Scale, 1.0, 1.03);
    }

    [Fact]
    public void CreateBackdropImageSource_AlchemyBuildsHybridCompositeImageSource()
    {
        var source = CreateSplitArtwork();

        var result = Assert.IsType<DrawingImage>(
            MediaBackdropStyleService.CreateBackdropImageSource(
                4,
                MediaBackdropSurface.Home,
                source,
                160,
                90));

        Assert.NotSame(source, result);
        var root = Assert.IsType<DrawingGroup>(result.Drawing);
        Assert.Equal(4, root.Children.Count);

        ImageSource? cached =
            MediaBackdropStyleService.CreateBackdropImageSource(
                4,
                MediaBackdropSurface.Home,
                source,
                160,
                90);
        Assert.Same(result, cached);

        MediaBackdropStyleService.CreateBackdropImageSource(
            0,
            MediaBackdropSurface.Home,
            source,
            160,
            90);
        ImageSource? recreated =
            MediaBackdropStyleService.CreateBackdropImageSource(
                4,
                MediaBackdropSurface.Home,
                source,
                160,
                90);
        Assert.NotSame(result, recreated);
    }

    [Fact]
    public void CreateBackdropImageSource_AlchemyOnUltrawideScreen_UsesCanonicalBoundedCoordinates()
    {
        var source = CreateSplitArtwork();

        var result = Assert.IsType<DrawingImage>(
            MediaBackdropStyleService.CreateBackdropImageSource(
                4,
                MediaBackdropSurface.Home,
                source,
                3440,
                1440));

        var root = Assert.IsType<DrawingGroup>(result.Drawing);
        Assert.NotNull(root.ClipGeometry);
        Rect bounds = root.ClipGeometry.Bounds;

        // Bounded to canonical dimension (<= 720) while preserving aspect ratio (~2.388)
        Assert.InRange(bounds.Width, 700, 725);
        Assert.InRange(bounds.Height, 290, 310);
        Assert.Equal(3440.0 / 1440.0, bounds.Width / bounds.Height, precision: 1);
    }

    [Fact]
    public void CreateBackdropImageSource_AlchemyOn4KScreen_PreservesExactAspectRatioAndCanonicalDimensions()
    {
        var source = CreateSplitArtwork();

        var result = Assert.IsType<DrawingImage>(
            MediaBackdropStyleService.CreateBackdropImageSource(
                4,
                MediaBackdropSurface.Home,
                source,
                3840,
                2160));

        var root = Assert.IsType<DrawingGroup>(result.Drawing);
        Assert.NotNull(root.ClipGeometry);
        Rect bounds = root.ClipGeometry.Bounds;

        // 16:9 aspect ratio in canonical space is 720 x 405
        Assert.Equal(720, bounds.Width);
        Assert.Equal(405, bounds.Height);
    }

    [Fact]
    public void ResolveEffectiveBlurRadius_NoBackgroundRemainsDisabled()
    {
        double radius = MediaBackdropStyleService.ResolveEffectiveBlurRadius(
            0,
            MediaBackdropSurface.Taskbar,
            additionalBlurRadius: 12);

        Assert.Equal(0, radius);
    }

    [Theory]
    [InlineData(0, MediaBackdropSurface.Home, false, 0.0)]
    [InlineData(1, MediaBackdropSurface.Home, true, 0.88)]
    [InlineData(1, MediaBackdropSurface.Flyout, true, 0.85)]
    [InlineData(2, MediaBackdropSurface.Home, true, 0.88)]
    [InlineData(2, MediaBackdropSurface.Flyout, true, 0.85)]
    [InlineData(3, MediaBackdropSurface.Home, true, 0.88)]
    [InlineData(3, MediaBackdropSurface.Flyout, true, 0.85)]
    [InlineData(4, MediaBackdropSurface.Home, false, 0.0)]
    [InlineData(4, MediaBackdropSurface.Flyout, false, 0.0)]
    [InlineData(1, MediaBackdropSurface.Taskbar, false, 0.0)]
    [InlineData(2, MediaBackdropSurface.Taskbar, false, 0.0)]
    [InlineData(3, MediaBackdropSurface.Taskbar, false, 0.0)]
    public void ResolveForegroundCoverPreset_AppliesCorrectVisibilityAndOpacity(
        int optionIndex,
        MediaBackdropSurface surface,
        bool expectedVisible,
        double expectedOpacity)
    {
        MediaForegroundCoverPreset preset =
            MediaBackdropStyleService.ResolveForegroundCoverPreset(optionIndex, surface);

        Assert.Equal(expectedVisible, preset.IsVisible);
        Assert.Equal(expectedOpacity, preset.Opacity);
    }

    [Fact]
    public void ApplyForegroundCoverPresetToImageStyle_AlchemyAndNoneCollapseTarget()
    {
        RunOnSTA(() =>
        {
            var image = new System.Windows.Controls.Image();
            MediaBackdropStyleService.ApplyForegroundCoverPresetToImageStyle(image, 4, MediaBackdropSurface.Home);
            Assert.Equal(System.Windows.Visibility.Collapsed, image.Visibility);
            Assert.Equal(0.0, image.Opacity);
            Assert.Null(image.Effect);

            MediaBackdropStyleService.ApplyForegroundCoverPresetToImageStyle(image, 0, MediaBackdropSurface.Home);
            Assert.Equal(System.Windows.Visibility.Collapsed, image.Visibility);
            Assert.Equal(0.0, image.Opacity);
            Assert.Null(image.Effect);
        });
    }

    [Theory]
    [InlineData(1)]
    [InlineData(2)]
    [InlineData(3)]
    public void ApplyForegroundCoverPresetToImageStyle_GlowAndSoftBlurProvideCrispCoverWithoutBlurEffect(int optionIndex)
    {
        RunOnSTA(() =>
        {
            var image = new System.Windows.Controls.Image();
            MediaBackdropStyleService.ApplyForegroundCoverPresetToImageStyle(image, optionIndex, MediaBackdropSurface.Home);

            Assert.Equal(System.Windows.Visibility.Visible, image.Visibility);
            Assert.True(image.Opacity >= 0.80);
            Assert.Null(image.Effect);
            Assert.Equal(System.Windows.Media.Stretch.Uniform, image.Stretch);
            Assert.Equal(System.Windows.HorizontalAlignment.Center, image.HorizontalAlignment);
            Assert.Equal(System.Windows.VerticalAlignment.Center, image.VerticalAlignment);
        });
    }

    private static void RunOnSTA(Action action)
    {
        Exception? caught = null;
        var thread = new System.Threading.Thread(() =>
        {
            try
            {
                action();
            }
            catch (Exception ex)
            {
                caught = ex;
            }
        });
        thread.SetApartmentState(System.Threading.ApartmentState.STA);
        thread.Start();
        thread.Join();

        if (caught != null)
        {
            System.Runtime.ExceptionServices.ExceptionDispatchInfo.Capture(caught).Throw();
        }
    }

    private static WriteableBitmap CreateSplitArtwork()
    {
        const int width = 32;
        const int height = 32;
        var source = new WriteableBitmap(
            width,
            height,
            96,
            96,
            PixelFormats.Bgra32,
            null);
        byte[] pixels = new byte[width * height * 4];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int index = ((y * width) + x) * 4;
                bool isLeft = x < width / 2;
                pixels[index] = isLeft ? (byte)24 : (byte)220;
                pixels[index + 1] = isLeft ? (byte)190 : (byte)34;
                pixels[index + 2] = isLeft ? (byte)240 : (byte)30;
                pixels[index + 3] = 255;
            }
        }

        source.WritePixels(
            new System.Windows.Int32Rect(0, 0, width, height),
            pixels,
            width * 4,
            0);
        source.Freeze();
        return source;
    }

    private static WriteableBitmap CreateHorizontalBandArtwork()
    {
        const int width = 24;
        const int height = 24;
        var source = new WriteableBitmap(
            width,
            height,
            96,
            96,
            PixelFormats.Bgra32,
            null);
        byte[] pixels = new byte[width * height * 4];

        for (int y = 0; y < height; y++)
        {
            for (int x = 0; x < width; x++)
            {
                int index = ((y * width) + x) * 4;
                if (y < height / 3)
                {
                    pixels[index + 2] = 240;
                }
                else if (y < (height * 2) / 3)
                {
                    pixels[index + 1] = 240;
                }
                else
                {
                    pixels[index] = 240;
                }
                pixels[index + 3] = 255;
            }
        }

        source.WritePixels(
            new System.Windows.Int32Rect(0, 0, width, height),
            pixels,
            width * 4,
            0);
        source.Freeze();
        return source;
    }

    private static (byte B, byte G, byte R) ReadPixel(
        byte[] pixels,
        int width,
        int x,
        int y)
    {
        int index = ((y * width) + x) * 4;
        return (pixels[index], pixels[index + 1], pixels[index + 2]);
    }

    private static (double R, double G, double B) AverageHalf(
        byte[] pixels,
        int width,
        int height,
        bool left)
    {
        long red = 0;
        long green = 0;
        long blue = 0;
        long count = 0;
        int startX = left ? 0 : width / 2;
        int endX = left ? width / 2 : width;

        for (int y = 0; y < height; y += 2)
        {
            for (int x = startX; x < endX; x += 2)
            {
                int index = ((y * width) + x) * 4;
                blue += pixels[index];
                green += pixels[index + 1];
                red += pixels[index + 2];
                count++;
            }
        }

        return (
            red / (double)count,
            green / (double)count,
            blue / (double)count);
    }
}
