using FluentFlyoutWPF.Services;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class MediaArtworkServiceTests
{
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [Fact]
    public async Task PathLoading_IsFrozenCoalescedSizedAndInvalidatable()
    {
        string directory = Path.Combine(Path.GetTempPath(), $"FluentFlyout-Artwork-{Guid.NewGuid():N}");
        Directory.CreateDirectory(directory);
        try
        {
            string[] paths = Enumerable.Range(0, 3)
                .Select(index => Path.Combine(directory, $"{index}.png"))
                .ToArray();
            foreach (string path in paths)
            {
                File.WriteAllBytes(path, OnePixelPng);
            }

            var service = new MediaArtworkService(8);
            Task<FluentFlyoutWPF.Contracts.MediaArtworkResult> firstTask =
                service.LoadPathAsync(paths[0], 40, CancellationToken.None);
            Task<FluentFlyoutWPF.Contracts.MediaArtworkResult> sameTask =
                service.LoadPathAsync(paths[0], 40, CancellationToken.None);
            var first = await firstTask;
            var same = await sameTask;
            var differentSize = await service.LoadPathAsync(paths[0], 80, CancellationToken.None);
            await service.LoadPathAsync(paths[1], 40, CancellationToken.None);
            await service.LoadPathAsync(paths[2], 40, CancellationToken.None);

            Assert.NotNull(first.Image);
            Assert.True(first.Image.IsFrozen);
            Assert.Same(first.Image, same.Image);
            Assert.NotSame(first.Image, differentSize.Image);
            Assert.True(service.RetainedBytes <= service.BudgetBytes);

            File.SetLastWriteTimeUtc(paths[0], DateTime.UtcNow.AddSeconds(2));
            var afterVersionChange = await service.LoadPathAsync(paths[0], 40, CancellationToken.None);
            Assert.NotSame(first.Image, afterVersionChange.Image);

            service.Invalidate(paths[0]);
            var afterInvalidation = await service.LoadPathAsync(paths[0], 40, CancellationToken.None);
            Assert.NotSame(afterVersionChange.Image, afterInvalidation.Image);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }

    [Fact]
    public async Task PathLoading_CallerCancellationReturnsEmptyResult()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var service = new MediaArtworkService();

        var result = await service.LoadPathAsync("unused.png", 80, cancellation.Token);

        Assert.Null(result.Image);
        Assert.Equal(0, result.ContentHash);
    }
}
