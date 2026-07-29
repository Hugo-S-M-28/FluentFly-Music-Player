using System.Xml.Linq;
using Xunit;

namespace FluentFlyout.Tests;

public class ColorConfigurationContractTests
{
    [Fact]
    public void SystemPage_ColorSettingsAreBoundTwoWay()
    {
        string projectDirectory = FindProjectDirectory();
        var document = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "SystemPage.xaml"));

        AssertBinding(
            document,
            "ToggleSwitch",
            "IsChecked",
            "UseAlbumArtAsAccentColor",
            "Mode=TwoWay");
        AssertBinding(
            document,
            "ToggleSwitch",
            "IsChecked",
            "UseCustomAccentColor",
            "Mode=TwoWay");
        AssertBinding(
            document,
            "TextBox",
            "Text",
            "CustomAccentColorHex",
            "Mode=TwoWay",
            "UpdateSourceTrigger=PropertyChanged");
        AssertBinding(
            document,
            "ColorPickerControl",
            "SelectedColorHex",
            "CustomAccentColorHex",
            "Mode=TwoWay",
            "UpdateSourceTrigger=PropertyChanged");
        AssertBinding(
            document,
            "ComboBox",
            "SelectedIndex",
            "AppTheme",
            "Mode=TwoWay");
    }

    [Fact]
    public void App_RefreshesAccentResourcesForAccentAndThemeMessages()
    {
        string projectDirectory = FindProjectDirectory();
        string source = File.ReadAllText(Path.Combine(projectDirectory, "App.xaml.cs"));

        Assert.Contains(
            "Register<UpdateAccentColorMessage>",
            source,
            StringComparison.Ordinal);
        Assert.Contains(
            "Register<ThemeChangedMessage>",
            source,
            StringComparison.Ordinal);

        int refreshCalls = CountOccurrences(
            source,
            "AccentResourceHelper.RefreshAccentResources");
        Assert.True(
            refreshCalls >= 3,
            $"Expected startup, accent-change, and theme-change refreshes; found {refreshCalls}.");
    }

    [Fact]
    public void ColorSystem_UsesOneResolvedPaletteAcrossUiConsumers()
    {
        string projectDirectory = FindProjectDirectory();
        string palettePath = Path.Combine(
            projectDirectory,
            "Models",
            "ColorModels",
            "AccentColorPalette.cs");
        Assert.True(File.Exists(palettePath));

        foreach (string relativePath in new[]
                 {
                     "ViewModels/PagesViewsModels/HomePageViewModel.cs",
                     "ViewModels/NowPlayingViewModel.cs",
                     "ViewModels/ControlsViewsModels/TaskbarWidgetControlViewModel.State.cs",
                     "ViewModels/WindowsViewsModels/NextUpWindowViewModel.cs",
                     "Classes/Utils/MainWindowAccentColorApplier.cs",
                     "Classes/Visualizer.cs"
                 })
        {
            string source = File.ReadAllText(Path.Combine(
                projectDirectory,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
            Assert.Contains(
                "AccentColorResolver.ResolvePalette",
                source,
                StringComparison.Ordinal);
        }

        foreach (string relativePath in new[]
                 {
                     "ViewModels/PagesViewsModels/HomePageViewModel.cs",
                     "ViewModels/ControlsViewsModels/TaskbarWidgetControlViewModel.State.cs"
                 })
        {
            string source = File.ReadAllText(Path.Combine(
                projectDirectory,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
            Assert.DoesNotContain(
                "BitmapHelper.SavedDominantColors",
                source,
                StringComparison.Ordinal);
            Assert.DoesNotContain(
                "new SolidColorBrush",
                source,
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void SystemPage_UsesItsViewModelAndThemeCriticalColorResource()
    {
        string projectDirectory = FindProjectDirectory();
        var document = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "SystemPage.xaml"));
        var root = Assert.IsType<XElement>(document.Root);

        Assert.Contains(
            "SystemPageViewModel",
            root.Attributes()
                .Single(attribute => attribute.Name.LocalName == "DataContext")
                .Value,
            StringComparison.Ordinal);

        string markup = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "SystemPage.xaml"));
        Assert.DoesNotContain("#C42B1C", markup, StringComparison.OrdinalIgnoreCase);
        Assert.Contains(
            "SystemFillColorCriticalBrush",
            markup,
            StringComparison.Ordinal);
    }

    [Fact]
    public void AlbumArtAccentState_IsSeparatedFromBitmapExtraction()
    {
        string projectDirectory = FindProjectDirectory();
        string statePath = Path.Combine(
            projectDirectory,
            "Services",
            "AccentColorState.cs");
        Assert.True(File.Exists(statePath));

        string bitmapHelper = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Classes",
            "Utils",
            "BitmapHelper.cs"));
        Assert.DoesNotContain("SavedDominantColors", bitmapHelper, StringComparison.Ordinal);
        Assert.DoesNotContain("SetHasAlbumArt", bitmapHelper, StringComparison.Ordinal);

        string playbackService = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Services",
            "PlaybackAccentColorService.cs"));
        Assert.Contains(
            "AccentColorState.SetAlbumArtAccent",
            playbackService,
            StringComparison.Ordinal);
    }

    [Fact]
    public void SemanticUiColors_UseThemeResources()
    {
        string projectDirectory = FindProjectDirectory();
        var expectations = new Dictionary<string, string[]>
        {
            ["Views/Windows/ManageLibraryWindow.xaml"] =
                ["SystemFillColorCriticalBrush"],
            ["Views/Pages/TaskbarVisualizerPage.xaml"] =
                ["SystemFillColorSuccessBrush", "SystemFillColorCriticalBrush"],
            ["ViewModels/WindowsViewsModels/LockWindowViewModel.cs"] =
                ["ThemeResourceHelper.GetPrimaryTextBrush"]
        };

        foreach (var (relativePath, resourceNames) in expectations)
        {
            string source = File.ReadAllText(Path.Combine(
                projectDirectory,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
            foreach (string resourceName in resourceNames)
            {
                Assert.Contains(resourceName, source, StringComparison.Ordinal);
            }
        }
    }

    [Fact]
    public void WindowResources_DoNotUseCompiledDictionaryOnlySharedDirective()
    {
        string projectDirectory = FindProjectDirectory();
        string windowsDirectory = Path.Combine(projectDirectory, "Views", "Windows");

        foreach (string xamlPath in Directory.EnumerateFiles(
                     windowsDirectory,
                     "*.xaml",
                     SearchOption.AllDirectories))
        {
            string markup = File.ReadAllText(xamlPath);
            Assert.DoesNotContain(
                "x:Shared=",
                markup,
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ThemeAndConverterDictionaries_AreLoadedOnlyAtApplicationScope()
    {
        string projectDirectory = FindProjectDirectory();
        string appMarkup = File.ReadAllText(Path.Combine(projectDirectory, "App.xaml"));
        string sharedThemeMarkup = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Resources",
            "SharedThemeResources.xaml"));

        Assert.Contains("SharedThemeResources.xaml", appMarkup, StringComparison.Ordinal);
        Assert.Contains("PlayerThemeResources.xaml", appMarkup, StringComparison.Ordinal);
        Assert.Contains("Resources/Converters.xaml", sharedThemeMarkup, StringComparison.Ordinal);

        string viewsDirectory = Path.Combine(projectDirectory, "Views");
        foreach (string xamlPath in Directory.EnumerateFiles(
                     viewsDirectory,
                     "*.xaml",
                     SearchOption.AllDirectories))
        {
            string markup = File.ReadAllText(xamlPath);
            Assert.DoesNotContain(
                "SharedThemeResources.xaml",
                markup,
                StringComparison.Ordinal);
            Assert.DoesNotContain(
                "PlayerThemeResources.xaml",
                markup,
                StringComparison.Ordinal);
            Assert.DoesNotContain(
                "Resources/Converters.xaml",
                markup,
                StringComparison.Ordinal);
        }
    }

    [Fact]
    public void ColorRefresh_UpdatesApplicationResourcesWithoutLocalCopies()
    {
        string projectDirectory = FindProjectDirectory();
        string accentHelper = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Classes",
            "Utils",
            "AccentResourceHelper.cs"));
        string themeManager = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Classes",
            "ThemeManager.cs"));

        Assert.Contains(
            "ApplyPaletteResources(Application.Current.Resources, palette)",
            accentHelper,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "Application.Current.Windows",
            accentHelper,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "ApplyResolvedAccentResources",
            accentHelper,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "ApplyThemeToTree",
            themeManager,
            StringComparison.Ordinal);
    }

    private static void AssertBinding(
        XDocument document,
        string elementName,
        string attributeName,
        params string[] requiredTokens)
    {
        string? binding = document
            .Descendants()
            .Where(element => element.Name.LocalName == elementName)
            .SelectMany(element => element.Attributes())
            .Where(attribute => attribute.Name.LocalName == attributeName)
            .Select(attribute => attribute.Value)
            .FirstOrDefault(value => requiredTokens.All(
                token => value.Contains(token, StringComparison.Ordinal)));

        Assert.True(
            binding is not null,
            $"{elementName}.{attributeName} must contain: {string.Join(", ", requiredTokens)}.");
    }

    private static int CountOccurrences(string source, string value)
    {
        int count = 0;
        int index = 0;

        while ((index = source.IndexOf(value, index, StringComparison.Ordinal)) >= 0)
        {
            count++;
            index += value.Length;
        }

        return count;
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

        throw new DirectoryNotFoundException(
            "Could not locate the FluentFlyoutWPF project directory.");
    }
}
