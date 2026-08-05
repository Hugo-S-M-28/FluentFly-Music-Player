using System.Windows;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using FluentFlyoutWPF.Classes.Utils;
using Xunit;
using Xunit.Abstractions;

namespace FluentFlyout.Tests;

[CollectionDefinition("MediaBackdrop", DisableParallelization = true)]
public sealed class MediaBackdropCollectionDefinition
{
}

[Collection("MediaBackdrop")]
public class MediaBackdropMemoryTests
{
    private readonly ITestOutputHelper _output;

    public MediaBackdropMemoryTests(ITestOutputHelper output)
    {
        _output = output;
    }

    [Fact]
    public void CachedPresetLookup_KeepsAllOptionsWithinTheSameAllocationBudget()
    {
        var artwork = CreateArtwork();

        for (int preset = 0; preset <= 4; preset++)
        {
            _ = MediaBackdropStyleService.CreateBackdropImageSource(
                preset,
                MediaBackdropSurface.Home,
                artwork,
                320,
                180);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int iteration = 0; iteration < 100; iteration++)
            {
                _ = MediaBackdropStyleService.CreateBackdropImageSource(
                    preset,
                    MediaBackdropSurface.Home,
                    artwork,
                    320,
                    180);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            _output.WriteLine($"Preset {preset}: {allocated} bytes / 100 cached lookups");
            Assert.InRange(allocated, 0, 4096);
        }
    }

    [Fact]
    public void ResolveSurfacePreset_DoesNotAllocatePerOption()
    {
        for (int preset = 0; preset <= 4; preset++)
        {
            _ = MediaBackdropStyleService.ResolveSurfacePreset(
                preset,
                MediaBackdropSurface.Home,
                1200,
                800);

            long before = GC.GetAllocatedBytesForCurrentThread();
            for (int iteration = 0; iteration < 100; iteration++)
            {
                _ = MediaBackdropStyleService.ResolveSurfacePreset(
                    preset,
                    MediaBackdropSurface.Home,
                    1200,
                    800);
            }
            long allocated = GC.GetAllocatedBytesForCurrentThread() - before;

            _output.WriteLine($"Preset {preset}: {allocated} bytes / 100 surface resolutions");
            Assert.InRange(allocated, 0, 1024);
        }
    }

    [Fact]
    public void ProcessedSourceCache_KeepsOneEntryPerArtworkSurfaceAndStaysBounded()
    {
        MediaBackdropStyleService.ClearProcessedSourceCache();
        var retainedSources = new List<ImageSource>();
        var releasedArtwork = CreateArtwork();
        retainedSources.Add(Assert.IsAssignableFrom<ImageSource>(
            MediaBackdropStyleService.CreateBackdropImageSource(
                1,
                MediaBackdropSurface.Home,
                releasedArtwork,
                320,
                180)));
        Assert.Equal(1, MediaBackdropStyleService.GetLiveProcessedSourceCount());

        _ = MediaBackdropStyleService.CreateBackdropImageSource(
            0,
            MediaBackdropSurface.Home,
            releasedArtwork,
            320,
            180);
        Assert.Equal(0, MediaBackdropStyleService.GetLiveProcessedSourceCount());

        for (int artworkIndex = 0; artworkIndex < 4; artworkIndex++)
        {
            var artwork = CreateArtwork();
            for (int preset = 1; preset <= 4; preset++)
            {
                ImageSource source = Assert.IsAssignableFrom<ImageSource>(
                    MediaBackdropStyleService.CreateBackdropImageSource(
                        preset,
                        MediaBackdropSurface.Home,
                        artwork,
                        320,
                        180));
                retainedSources.Add(source);
            }
        }

        Assert.InRange(
            MediaBackdropStyleService.GetLiveProcessedSourceCount(),
            1,
            MediaBackdropStyleService.ProcessedSourceCacheCapacity);

        MediaBackdropStyleService.ClearProcessedSourceCache();
        Assert.Equal(0, MediaBackdropStyleService.GetLiveProcessedSourceCount());
    }

    private static RenderTargetBitmap CreateArtwork()
    {
        var visual = new DrawingVisual();
        using (DrawingContext context = visual.RenderOpen())
        {
            context.DrawRectangle(
                Brushes.CornflowerBlue,
                null,
                new Rect(0, 0, 32, 32));
        }

        var bitmap = new RenderTargetBitmap(
            32,
            32,
            96,
            96,
            PixelFormats.Pbgra32);
        bitmap.Render(visual);
        bitmap.Freeze();
        return bitmap;
    }
}
