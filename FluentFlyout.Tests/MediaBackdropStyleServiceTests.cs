using System;
using System.Reflection;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Classes.Utils;
using Xunit;

namespace FluentFlyout.Tests;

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
    public void ResolveSurfacePreset_FourOptionsRemainVisuallyDistinct()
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

        Assert.Equal(0, none.Opacity);
        Assert.IsType<RadialGradientBrush>(coverGlow.OpacityMask);
        Assert.IsType<LinearGradientBrush>(risingGlow.OpacityMask);
        Assert.Null(softBlur.OpacityMask);
        Assert.InRange(softBlur.BlurRadius, 18, 30);
        Assert.InRange(softBlur.Opacity, 0.70, 0.90);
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
    public void ResolveEffectiveBlurRadius_NoBackgroundRemainsDisabled()
    {
        double radius = MediaBackdropStyleService.ResolveEffectiveBlurRadius(
            0,
            MediaBackdropSurface.Taskbar,
            additionalBlurRadius: 12);

        Assert.Equal(0, radius);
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
