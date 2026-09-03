using Xunit;

namespace FluentFlyout.Tests;

public class InjectedMediaArchitectureTests
{
    [Fact]
    public void AlchemyHosts_AssignInjectedSpectrumAndScheduler()
    {
        string projectDirectory = FindProjectDirectory();
        string mainWindow = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "MainWindow.xaml.cs"));
        string homePage = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views", "Pages",
            "HomePage.xaml.cs"));
        string externalHomePage = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views", "Pages",
            "ExternalHomePage.xaml.cs"));
        string app = File.ReadAllText(Path.Combine(projectDirectory, "App.xaml.cs"));

        Assert.Contains("SetSpectrumSource(this, spectrumSource)", mainWindow, StringComparison.Ordinal);
        Assert.Contains("SetFrameScheduler(this, frameScheduler)", mainWindow, StringComparison.Ordinal);
        Assert.Contains("SetSpectrumSource(BackgroundBlurImage, spectrumSource)", homePage, StringComparison.Ordinal);
        Assert.Contains("SetFrameScheduler(BackgroundBlurImage, frameScheduler)", homePage, StringComparison.Ordinal);
        Assert.Contains("SetSpectrumSource(BackgroundBlurImage, spectrumSource)", externalHomePage, StringComparison.Ordinal);
        Assert.Contains("SetFrameScheduler(BackgroundBlurImage, frameScheduler)", externalHomePage, StringComparison.Ordinal);
        Assert.Contains("AddSingleton<IAlchemyFrameScheduler, AlchemyFrameScheduler>", app, StringComparison.Ordinal);
    }

    [Fact]
    public void ArtworkBehavior_CancelsLoadsWhenImageLeavesVisualTree()
    {
        string projectDirectory = FindProjectDirectory();
        string behavior = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Behaviors",
            "AsyncArtworkBehavior.cs"));

        Assert.Contains("image.Unloaded += OnUnloaded", behavior, StringComparison.Ordinal);
        Assert.Contains("state.Cancel(clearImage: true)", behavior, StringComparison.Ordinal);
        Assert.Contains("LoadPathAsync", behavior, StringComparison.Ordinal);
        Assert.DoesNotContain("GetAwaiter().GetResult()", behavior, StringComparison.Ordinal);
    }

    [Fact]
    public void NowPlayingSync_ObservesCanceledArtworkLoads()
    {
        string projectDirectory = FindProjectDirectory();
        string viewModel = File.ReadAllText(Path.Combine(
            projectDirectory,
            "ViewModels",
            "NowPlayingViewModel.cs"));

        Assert.Contains("_asyncTaskRunner.Run(", viewModel, StringComparison.Ordinal);
        Assert.Contains("SyncWithPlayerAsync,", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("_ = SyncWithPlayerAsync", viewModel, StringComparison.Ordinal);
    }

    [Fact]
    public void MediaBackdrop_Pages_BindModeConditionedIsEnabled()
    {
        string projectDirectory = FindProjectDirectory();
        string homePageXaml = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views", "Pages",
            "HomePage.xaml"));
        string externalHomePageXaml = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views", "Pages",
            "ExternalHomePage.xaml"));

        Assert.Contains("behaviors:MediaBackdropBehavior.IsEnabled=\"{Binding Settings.IsInternalPlayerMode}\"", homePageXaml, StringComparison.Ordinal);
        Assert.Contains("behaviors:MediaBackdropBehavior.IsEnabled=\"{Binding Player.Settings.IsExternalMediaControlMode}\"", externalHomePageXaml, StringComparison.Ordinal);
    }

    private static string FindProjectDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory != null)
        {
            string candidate = Path.Combine(directory.FullName, "FluentFlyoutWPF");
            if (Directory.Exists(candidate))
            {
                return candidate;
            }

            directory = directory.Parent;
        }

        throw new DirectoryNotFoundException("Could not locate FluentFlyoutWPF.");
    }
}
