using FluentFlyoutWPF.Views.Pages;
using FluentFlyoutWPF.Contracts;
using Xunit;

namespace FluentFlyout.Tests;

public class NavigationPageActivationTests
{
    [Theory]
    [InlineData(typeof(HomePage))]
    [InlineData(typeof(ExternalHomePage))]
    public void HomeNavigationPages_InjectViewModelAndAlchemyDependencies(Type pageType)
    {
        Assert.Contains(
            pageType.GetConstructors(),
            constructor =>
            {
                Type[] parameterTypes = constructor.GetParameters()
                    .Select(parameter => parameter.ParameterType)
                    .ToArray();

                return parameterTypes.Length == 3 &&
                       parameterTypes[0].Name.EndsWith("ViewModel", StringComparison.Ordinal) &&
                       parameterTypes[1] == typeof(IAudioSpectrumSource) &&
                       parameterTypes[2] == typeof(IAlchemyFrameScheduler);
            });
    }

    [Theory]
    [InlineData("HomePage.xaml.cs")]
    [InlineData("ExternalHomePage.xaml.cs")]
    public void HomeNavigationPages_AssignAlchemyDependenciesToBackdropSurface(string fileName)
    {
        string source = File.ReadAllText(Path.Combine(
            FindProjectDirectory(),
            "Views",
            "Pages",
            fileName));

        Assert.Contains(
            "SetSpectrumSource(BackgroundBlurImage, spectrumSource)",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "SetFrameScheduler(BackgroundBlurImage, frameScheduler)",
            source,
            StringComparison.Ordinal);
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
