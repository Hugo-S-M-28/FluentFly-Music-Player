using System;
using System.IO;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using Xunit;

namespace FluentFlyout.Tests;

public class MemoryOptimizationTests
{
    [Fact]
    public void ThemeResourceHelper_AnalyzeColor_ReturnsAccurateChromaAndLightness()
    {
        // Pure Red: R=255, G=0, B=0 -> max=1, min=0 -> Chroma = 1, Lightness = 0.5
        var redMetrics = ThemeResourceHelper.AnalyzeColor(255, 0, 0);
        Assert.Equal(1.0f, redMetrics.Chroma, 3);
        Assert.Equal(0.5f, redMetrics.Lightness, 3);

        // Mid Gray: R=128, G=128, B=128 -> max=0.5019, min=0.5019 -> Chroma = 0, Lightness ~0.5
        var grayMetrics = ThemeResourceHelper.AnalyzeColor(128, 128, 128);
        Assert.Equal(0.0f, grayMetrics.Chroma, 3);
        Assert.InRange(grayMetrics.Lightness, 0.49f, 0.51f);
    }

    [Fact]
    public void BitmapHelper_LargeBitmapExtraction_DownsamplesAndExtractsAccurately()
    {
        int width = 800;
        int height = 800;
        int stride = width * 4;
        byte[] pixels = new byte[height * stride];

        // Fill 800x800 bitmap with vibrant purple (BGRA: B=200, G=30, R=180, A=255)
        for (int i = 0; i < pixels.Length; i += 4)
        {
            pixels[i] = 200;     // B
            pixels[i + 1] = 30;  // G
            pixels[i + 2] = 180; // R
            pixels[i + 3] = 255; // A
        }

        var largeBitmap = BitmapSource.Create(
            width, height, 96, 96, PixelFormats.Bgra32, null, pixels, stride);
        largeBitmap.Freeze();

        int hash = BitmapHelper.GetBitmapContentHash(largeBitmap);
        Assert.NotEqual(0, hash);

        var colors = BitmapHelper.GetDominantColors(largeBitmap, 1, "large_purple_test_" + Guid.NewGuid());
        Assert.NotEmpty(colors);

        var accent = colors[0].Color;
        Assert.True(accent.B > accent.G);
        Assert.True(accent.R > accent.G);
    }

    [Fact]
    public void MemoryManagementService_ExecutesSafelyWithoutExceptions()
    {
        // Verify LOH compaction and working set trimming execute cleanly
        MemoryManagementService.CompactLargeObjectHeapAndCollect();
        MemoryManagementService.TrimProcessWorkingSet();
    }
}
