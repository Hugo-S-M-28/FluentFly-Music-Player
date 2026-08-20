using System.Reflection;
using FluentFlyoutWPF;
using Microsoft.Extensions.DependencyInjection;

namespace FluentFlyout.Tests;

public sealed class ServiceCompositionTests
{
    [Fact]
    public void ConfigureServices_UsesOneSharedMediaArtworkServiceForBothContracts()
    {
        MethodInfo configureServices = typeof(App).GetMethod(
            "ConfigureServices",
            BindingFlags.NonPublic | BindingFlags.Static)
            ?? throw new InvalidOperationException("ConfigureServices was not found.");

        using ServiceProvider provider = (ServiceProvider)configureServices.Invoke(null, null)!;

        IMediaArtworkService artworkService =
            provider.GetRequiredService<IMediaArtworkService>();
        IMediaArtworkAnalysisService analysisService =
            provider.GetRequiredService<IMediaArtworkAnalysisService>();

        Assert.IsType<MediaArtworkService>(artworkService);
        Assert.Same(artworkService, analysisService);
    }
}
