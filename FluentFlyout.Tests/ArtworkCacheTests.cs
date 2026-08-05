using FluentFlyoutWPF.Services;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class ArtworkCacheTests
{
    private static readonly byte[] OnePixelPng = Convert.FromBase64String(
        "iVBORw0KGgoAAAANSUhEUgAAAAEAAAABCAQAAAC1HAwCAAAAC0lEQVR42mNk+A8AAQUBAScY42YAAAAASUVORK5CYII=");

    [Fact]
    public void Cache_IsSharedPerKeyAndNeverExceedsByteBudget()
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

            var cache = new ArtworkCache(8);
            var first = cache.GetFromFile(paths[0], 0);
            var same = cache.GetFromFile(paths[0], 0);
            cache.GetFromFile(paths[1], 0);
            cache.GetFromFile(paths[2], 0);

            Assert.NotNull(first);
            Assert.Same(first, same);
            Assert.True(cache.RetainedBytes <= cache.BudgetBytes);
            Assert.True(cache.Count <= 2);
        }
        finally
        {
            Directory.Delete(directory, recursive: true);
        }
    }
}
