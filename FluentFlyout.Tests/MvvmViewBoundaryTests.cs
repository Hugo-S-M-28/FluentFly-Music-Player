using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System.Text.RegularExpressions;
using System.Windows.Media;
using Xunit;

namespace FluentFlyout.Tests;

public class MvvmViewBoundaryTests
{
    private static readonly string[] ForbiddenDependencies =
    [
        "SettingsManager",
        "SettingsService",
        "ServiceLocator",
        "SimpleServiceContainer",
        "App.GetRequiredService",
        "App.Services",
        "GetRequiredService",
        "NavigationPageActivator",
        "BitmapHelper",
        "LocalizationManager",
        "FlyoutAnimationService",
        "ApplicationThemeManager",
        "WeakReferenceMessenger.Default",
        "WeakReferenceMessenger",
        "Classes.Coordinators",
        "WindowBlurHelper",
        "NowPlayingViewModel",
        ".Instance",
        "new Timer(",
        "new DispatcherTimer",
        "new PeriodicTimer",
        "new UserSettings",
        "using FluentFlyoutWPF.Services",
        "using FluentFlyout.Classes.Settings"
    ];

    [Fact]
    public void AllViewCodeBehindFiles_DoNotReferenceBusinessDependencies()
    {
        string projectDirectory = FindProjectDirectory();
        var violations = new List<string>();

        string viewsDirectory = Path.Combine(projectDirectory, "Views");
        foreach (string path in Directory.EnumerateFiles(
                     viewsDirectory,
                     "*.xaml.cs",
                     SearchOption.AllDirectories))
        {
            string relativePath = Path.GetRelativePath(projectDirectory, path)
                .Replace(Path.DirectorySeparatorChar, '/');
            string source = File.ReadAllText(path);
            foreach (string dependency in ForbiddenDependencies)
            {
                if (source.Contains(dependency, StringComparison.Ordinal))
                {
                    violations.Add($"{relativePath}: {dependency}");
                }
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void ViewCodeBehind_DoesNotCreateRuntimeViewModels()
    {
        string projectDirectory = FindProjectDirectory();
        string viewsDirectory = Path.Combine(projectDirectory, "Views");
        var runtimeViewModelConstruction = new Regex(
            @"(?:new\s+[A-Za-z_][A-Za-z0-9_.]*ViewModel\s*\(|ViewModel\w*\s*=\s*new\s*\()",
            RegexOptions.CultureInvariant);

        string[] violations = Directory
            .EnumerateFiles(
                viewsDirectory,
                "*.xaml.cs",
                SearchOption.AllDirectories)
            .Where(path =>
                runtimeViewModelConstruction.IsMatch(File.ReadAllText(path)))
            .Select(path => Path.GetRelativePath(projectDirectory, path)
                .Replace(Path.DirectorySeparatorChar, '/'))
            .ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void EveryStatefulXamlView_HasMatchingCodeBehindViewModelAndModelFiles()
    {
        string projectDirectory = FindProjectDirectory();
        string viewsDirectory = Path.Combine(projectDirectory, "Views");
        var violations = new List<string>();

        foreach (string xamlPath in Directory.EnumerateFiles(
                     viewsDirectory,
                     "*.xaml",
                     SearchOption.AllDirectories))
        {
            string relativeViewPath = Path.GetRelativePath(viewsDirectory, xamlPath);
            string? category = Path.GetDirectoryName(relativeViewPath);
            string viewName = Path.GetFileNameWithoutExtension(xamlPath);
            string viewModelDirectory = category switch
            {
                "Pages" => Path.Combine(projectDirectory, "ViewModels", "PagesViewsModels"),
                "Controls" => Path.Combine(projectDirectory, "ViewModels", "ControlsViewsModels"),
                "Windows" => Path.Combine(projectDirectory, "ViewModels", "WindowsViewsModels"),
                _ => Path.Combine(projectDirectory, "ViewModels")
            };
            string modelDirectory = category switch
            {
                "Pages" => Path.Combine(projectDirectory, "Models", "PagesModels"),
                "Controls" => Path.Combine(projectDirectory, "Models", "ControlsModels"),
                "Windows" => Path.Combine(projectDirectory, "Models", "WindowsModels"),
                _ => Path.Combine(projectDirectory, "Models")
            };

            AssertArchitectureFile(
                xamlPath + ".cs",
                viewName,
                "code-behind",
                violations);
            AssertArchitectureFile(
                Path.Combine(viewModelDirectory, $"{viewName}ViewModel.cs"),
                $"{viewName}ViewModel",
                "ViewModel",
                violations);
            AssertArchitectureFile(
                Path.Combine(modelDirectory, $"{viewName}Model.cs"),
                $"{viewName}Model",
                "Model",
                violations);

            string markup = File.ReadAllText(xamlPath);
            if (!markup.Contains(
                    $":{viewName}ViewModel",
                    StringComparison.Ordinal))
            {
                violations.Add(
                    $"{relativeViewPath}: d:DataContext must use {viewName}ViewModel.");
            }
        }

        Assert.True(violations.Count == 0, string.Join(Environment.NewLine, violations));
    }

    [Fact]
    public void ServiceContracts_AreLocatedInServicesContractsDirectory()
    {
        string projectDirectory = FindProjectDirectory();
        string expectedDirectory = Path.GetFullPath(Path.Combine(
            projectDirectory,
            "Services",
            "Contracts"));
        string[] misplacedContracts = Directory
            .EnumerateFiles(
                projectDirectory,
                "I*Service.cs",
                SearchOption.AllDirectories)
            .Where(path =>
                !string.Equals(
                    Path.GetFullPath(Path.GetDirectoryName(path)!),
                    expectedDirectory,
                    StringComparison.OrdinalIgnoreCase))
            .Select(path => Path.GetRelativePath(projectDirectory, path)
                .Replace(Path.DirectorySeparatorChar, '/'))
            .ToArray();

        Assert.Empty(misplacedContracts);
    }

    [Fact]
    public void TaskbarVisualizer_PreservesParentDataContextForViewModelBinding()
    {
        string projectDirectory = FindProjectDirectory();
        string xamlPath = Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "TaskbarVisualizerControl.xaml");
        var document = System.Xml.Linq.XDocument.Load(xamlPath);
        var root = Assert.IsType<System.Xml.Linq.XElement>(document.Root);
        System.Xml.Linq.XNamespace presentation =
            "http://schemas.microsoft.com/winfx/2006/xaml/presentation";

        Assert.Null(root.Attribute("DataContext"));

        var contentGrid = Assert.Single(root.Elements(presentation + "Grid"));
        Assert.Equal(
            "{Binding ViewModel, ElementName=RootControl}",
            contentGrid.Attribute("DataContext")?.Value);
    }

    [Fact]
    public void WindowAnimationService_IsNotCalledByLockOrNextUpViews()
    {
        string projectDirectory = FindProjectDirectory();
        foreach (string relativePath in new[]
                 {
                     "Views/Windows/LockWindow.xaml.cs",
                     "Views/Windows/NextUpWindow.xaml.cs"
                 })
        {
            string source = File.ReadAllText(Path.Combine(
                projectDirectory,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
            Assert.DoesNotContain("FlyoutAnimationService", source, StringComparison.Ordinal);
        }

        string coordinator = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Classes",
            "Coordinators",
            "LockKeyFlyoutCoordinator.cs"));
        string lockWindow = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Windows",
            "LockWindow.xaml.cs"));

        Assert.DoesNotContain(
            "_window.ApplyVisualState",
            coordinator,
            StringComparison.Ordinal);
        Assert.DoesNotContain(
            "public void ApplyVisualState",
            lockWindow,
            StringComparison.Ordinal);
    }

    [Fact]
    public void TransientControlViews_UseInjectedViewModelsAndDetachableLifecycles()
    {
        string projectDirectory = FindProjectDirectory();
        string colorPicker = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "ColorPickerControl.xaml.cs"));
        string widget = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "TaskbarWidgetControl.xaml.cs"));
        string visualizer = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "TaskbarVisualizerControl.xaml.cs"));
        string systemPage = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "SystemPage.xaml"));

        Assert.Contains(
            "ViewModel=\"{Binding DataContext.ColorPicker, ElementName=PageRoot}\"",
            systemPage,
            StringComparison.Ordinal);
        Assert.Contains(
            "ConfirmRequested -= ViewModelOnConfirmRequested",
            colorPicker,
            StringComparison.Ordinal);
        Assert.Contains(
            "CancelRequested -= ViewModelOnCancelRequested",
            colorPicker,
            StringComparison.Ordinal);
        Assert.DoesNotContain("_designViewModel", widget, StringComparison.Ordinal);
        Assert.DoesNotContain("_fallbackViewModel", visualizer, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsWindow_CancelsVisualWorkAndDetachesViewModelEvents()
    {
        string projectDirectory = FindProjectDirectory();
        string settingsWindow = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "SettingsWindow.xaml.cs"));

        Assert.Contains("CancelVisualWork();", settingsWindow, StringComparison.Ordinal);
        Assert.Contains("DetachViewModelEvents();", settingsWindow, StringComparison.Ordinal);
        Assert.Contains(
            "ViewModel.NavigationRequested -= OnNavigationRequested",
            settingsWindow,
            StringComparison.Ordinal);
        Assert.Contains(
            "ViewModel.ThemeRefreshRequested -= OnThemeRefreshRequested",
            settingsWindow,
            StringComparison.Ordinal);
    }

    [Fact]
    public void LibraryPage_ResponsivePlacementIsDeclaredInXaml()
    {
        string projectDirectory = FindProjectDirectory();
        string codeBehind = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "LibraryPage.xaml.cs"));
        string xaml = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "LibraryPage.xaml"));

        Assert.DoesNotContain("Grid.Set", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain(".Margin =", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("PlayTrackCommand", codeBehind, StringComparison.Ordinal);
        Assert.Contains(
            "DataTrigger Binding=\"{Binding Layout.IsCompact}\"",
            xaml,
            StringComparison.Ordinal);
        Assert.Contains(
            "MouseAction=\"LeftDoubleClick\"",
            xaml,
            StringComparison.Ordinal);
        Assert.Contains(
            "Data.PlayTrackCommand",
            xaml,
            StringComparison.Ordinal);
    }

    [Fact]
    public void ColorPicker_HsvRoundTripPreservesPrimaryColors()
    {
        foreach (Color color in new[] { Colors.Red, Colors.Lime, Colors.Blue })
        {
            ColorPickerControlViewModel.RgbToHsv(color, out double hue, out double saturation, out double value);
            Color result = ColorPickerControlViewModel.ColorFromHsv(hue, saturation, value);
            Assert.Equal(color, result);
        }
    }

    [Fact]
    public void ColorPicker_NormalizedInteractionsClampAndUpdateHex()
    {
        var viewModel = new ColorPickerControlViewModel();
        viewModel.Load("#FF0000");

        viewModel.SetSaturationValue(2, -1);
        viewModel.SetAlpha(1);

        Assert.Equal(1, viewModel.Saturation);
        Assert.Equal(1, viewModel.Value);
        Assert.Equal(0, viewModel.A);
        Assert.StartsWith("#00", viewModel.LocalColorHex, StringComparison.Ordinal);
    }

    private static void AssertArchitectureFile(
        string path,
        string expectedTypeName,
        string role,
        ICollection<string> violations)
    {
        if (!File.Exists(path))
        {
            violations.Add(
                $"{expectedTypeName}: missing {role} file at " +
                Path.GetFullPath(path));
            return;
        }

        string source = File.ReadAllText(path);
        if (!source.Contains(expectedTypeName, StringComparison.Ordinal))
        {
            violations.Add(
                $"{expectedTypeName}: {role} file does not declare or reference its matching type.");
        }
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

        throw new DirectoryNotFoundException("Could not locate the FluentFlyoutWPF project directory.");
    }
}
