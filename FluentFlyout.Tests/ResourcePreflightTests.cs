using System;
using System.IO;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class ResourcePreflightTests
{
    [Fact]
    public void MarketingImages_ArePackResourcesAndMappedToTheCorrectPages()
    {
        string root = FindRepositoryRoot();
        string project = File.ReadAllText(Path.Combine(root, "FluentFlyoutWPF", "FluentFlyout.csproj"));
        string imageResources = File.ReadAllText(Path.Combine(root, "FluentFlyoutWPF", "Resources", "StaticImageResources.xaml"));

        Assert.Contains("Resources\\FluentFlyoutDemo3.1.png", project, StringComparison.Ordinal);
        Assert.Contains("Resources\\FluentFlyoutDemo5.1.png", project, StringComparison.Ordinal);
        Assert.Contains("Resources\\FluentFlyoutTaskbar-NoTitle-Zoomed.png", project, StringComparison.Ordinal);
        Assert.Contains("CacheOption=\"OnLoad\"", imageResources, StringComparison.Ordinal);
        Assert.Contains("DecodePixelWidth=\"320\"", imageResources, StringComparison.Ordinal);
        Assert.Contains("DecodePixelWidth=\"720\"", imageResources, StringComparison.Ordinal);

        AssertPageUsesResource(root, "MediaFlyoutPage.xaml", "MediaFlyoutDemoImage");
        AssertPageUsesResource(root, "LockKeysPage.xaml", "LockKeysDemoImage");
        AssertPageUsesResource(root, "TaskbarVisualizerPage.xaml", "TaskbarVisualizerDemoImage");
    }

    [Fact]
    public void RequiredPackImagesExistOnDisk()
    {
        string root = FindRepositoryRoot();
        string resources = Path.Combine(root, "FluentFlyoutWPF", "Resources");

        Assert.True(File.Exists(Path.Combine(resources, "FluentFlyoutDemo3.1.png")));
        Assert.True(File.Exists(Path.Combine(resources, "FluentFlyoutDemo5.1.png")));
        Assert.True(File.Exists(Path.Combine(resources, "FluentFlyoutTaskbar-NoTitle-Zoomed.png")));
    }

    private static void AssertPageUsesResource(string root, string pageName, string resourceKey)
    {
        string page = File.ReadAllText(Path.Combine(root, "FluentFlyoutWPF", "Views", "Pages", pageName));
        Assert.Contains($"StaticResource {resourceKey}", page, StringComparison.Ordinal);
    }

    private static string FindRepositoryRoot()
    {
        DirectoryInfo? directory = new(AppContext.BaseDirectory);
        while (directory is not null)
        {
            if (File.Exists(Path.Combine(directory.FullName, "FluentFlyoutWPF", "FluentFlyout.csproj")))
            {
                return directory.FullName;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate the FluentFlyout repository root.");
    }
}
