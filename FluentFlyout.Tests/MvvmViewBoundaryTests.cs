using FluentFlyoutWPF.ViewModels.ControlsViewsModels;
using System.Windows.Media;
using CommunityToolkit.Mvvm.Messaging;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Contracts;
using FluentFlyoutWPF.Services;
using System.Runtime.CompilerServices;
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
        "using FluentFlyout.Classes.Settings",
        "NLog"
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
    public void ViewModels_DoNotReferenceConcretePresentationRuntime()
    {
        string projectDirectory = FindProjectDirectory();
        string viewModelsDirectory = Path.Combine(projectDirectory, "ViewModels");
        string[] forbidden =
        [
            "IWindowManager",
            "Classes.Coordinators",
            "Application.Current",
            "DispatcherTimer",
            "Dispatcher.CurrentDispatcher",
            "System.Windows.Threading",
            "WindowBlurHelper",
            "FluentFlyoutWPF.Pages"
        ];
        var violations = new List<string>();

        foreach (string path in Directory.EnumerateFiles(
                     viewModelsDirectory,
                     "*.cs",
                     SearchOption.AllDirectories))
        {
            string source = File.ReadAllText(path);
            foreach (string dependency in forbidden)
            {
                if (source.Contains(dependency, StringComparison.Ordinal))
                {
                    violations.Add($"{Path.GetRelativePath(projectDirectory, path)}: {dependency}");
                }
            }

            foreach (string typeName in new[] { "MainWindow", "Window", "NotifyIcon", "FrameworkElement" })
            {
                if (System.Text.RegularExpressions.Regex.IsMatch(
                        source,
                        $@"\b{typeName}\b"))
                {
                    violations.Add($"{Path.GetRelativePath(projectDirectory, path)}: {typeName}");
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void Views_DoNotConstructRuntimeViewModels()
    {
        string projectDirectory = FindProjectDirectory();
        string viewsDirectory = Path.Combine(projectDirectory, "Views");
        string[] violations = Directory
            .EnumerateFiles(viewsDirectory, "*.xaml.cs", SearchOption.AllDirectories)
            .Where(path => File.ReadAllText(path).Contains("new ", StringComparison.Ordinal) &&
                           System.Text.RegularExpressions.Regex.IsMatch(
                               File.ReadAllText(path),
                               @"new\s+[A-Za-z0-9_.]*ViewModel\s*\("))
            .Select(path => Path.GetRelativePath(projectDirectory, path))
            .ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void Models_DoNotRetainVisualResourcesOrStaticLocalizationHandlers()
    {
        string projectDirectory = FindProjectDirectory();
        string modelsDirectory = Path.Combine(projectDirectory, "Models");
        string[] forbidden =
        [
            "BitmapImage",
            "ImageSource",
            "SolidColorBrush",
            "System.Windows.Media.Brush",
            "System.Windows.Media.Geometry",
            "LocalizationChanged +=",
            "Application.Current",
            "DispatcherTimer",
            "System.IO.File",
            "System.IO.Directory",
            "using System.Windows",
            "Wpf.Ui.",
            "NLog."
        ];
        var violations = new List<string>();

        foreach (string path in Directory.EnumerateFiles(
                     modelsDirectory,
                     "*.cs",
                     SearchOption.AllDirectories))
        {
            string source = File.ReadAllText(path);
            foreach (string dependency in forbidden)
            {
                if (source.Contains(dependency, StringComparison.Ordinal))
                {
                    violations.Add(
                        $"{Path.GetRelativePath(projectDirectory, path)}: {dependency}");
                }
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void LocalizationProjection_DoesNotStronglyRetainViewModelListener()
    {
        var service = new LocalizationChangeService();
        (WeakReference weakListener, IDisposable subscription) = CreateWeakLocalizationSubscription(service);

        GC.Collect();
        GC.WaitForPendingFinalizers();
        GC.Collect();

        Assert.False(weakListener.IsAlive);
        subscription.Dispose();
    }

    [MethodImpl(MethodImplOptions.NoInlining)]
    private static (WeakReference, IDisposable) CreateWeakLocalizationSubscription(
        ILocalizationChangeService service)
    {
        var listener = new TestLocalizationListener();
        return (new WeakReference(listener), service.Subscribe(listener));
    }

    [Fact]
    public void PlatformCoordinators_DependOnWindowHostsInsteadOfConcreteWindows()
    {
        string projectDirectory = FindProjectDirectory();
        foreach (string relativePath in new[]
                 {
                     "Classes/Coordinators/SystemIntegrationCoordinator.cs",
                     "Classes/Coordinators/PlaybackSessionCoordinator.cs",
                     "Classes/Coordinators/FlyoutCoordinator.cs",
                     "Classes/Coordinators/TaskbarIntegrationCoordinator.cs"
                 })
        {
            string source = File.ReadAllText(Path.Combine(
                projectDirectory,
                relativePath.Replace('/', Path.DirectorySeparatorChar)));
            Assert.DoesNotMatch(@"private\s+(?:readonly\s+)?MainWindow\b", source);
            Assert.DoesNotMatch(@"private\s+(?:readonly\s+)?TaskbarWindow\b", source);
        }

        string integrationSource = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Classes",
            "Coordinators",
            "SystemIntegrationCoordinator.cs"));
        Assert.Contains("IMainWindowHost", integrationSource, StringComparison.Ordinal);

        string taskbarSource = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Classes",
            "Coordinators",
            "TaskbarIntegrationCoordinator.cs"));
        Assert.Contains("ITaskbarWindowHost", taskbarSource, StringComparison.Ordinal);
    }

    [Fact]
    public void ViewModels_RequireTheirSpecializedModelsInsteadOfCreatingFallbacks()
    {
        string projectDirectory = FindProjectDirectory();
        string viewModelsDirectory = Path.Combine(projectDirectory, "ViewModels");
        string[] violations = Directory
            .EnumerateFiles(viewModelsDirectory, "*.cs", SearchOption.AllDirectories)
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(
                File.ReadAllText(path),
                @"\?\?\s*new\s+[A-Za-z0-9_]+Model\s*\("))
            .Select(path => Path.GetRelativePath(projectDirectory, path))
            .ToArray();

        Assert.Empty(violations);
    }

    [Fact]
    public void ViewModels_DoNotConstructSpecializedSurfaceModels()
    {
        string projectDirectory = FindProjectDirectory();
        string viewModelsDirectory = Path.Combine(projectDirectory, "ViewModels");
        string[] violations = Directory
            .EnumerateFiles(viewModelsDirectory, "*.cs", SearchOption.AllDirectories)
            .Where(path => System.Text.RegularExpressions.Regex.IsMatch(
                File.ReadAllText(path),
                @"new\s+[A-Za-z0-9_]+(?:Page|Window|Control)Model\s*\("))
            .Select(path => Path.GetRelativePath(projectDirectory, path))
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

            string viewModelPath = Path.Combine(viewModelDirectory, $"{viewName}ViewModel.cs");
            string viewModelSource = ReadPartialTypeSource(viewModelPath);
            if (!System.Text.RegularExpressions.Regex.IsMatch(
                    viewModelSource,
                    $@"public\s+{viewName}ViewModel\s*\([^)]*\b{viewName}Model\b",
                    System.Text.RegularExpressions.RegexOptions.Singleline))
            {
                violations.Add(
                    $"{viewName}ViewModel: constructor must require {viewName}Model.");
            }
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
    public void EverySurfaceModelAndViewModel_HasACompositionRootPath()
    {
        string projectDirectory = FindProjectDirectory();
        string appSource = File.ReadAllText(Path.Combine(projectDirectory, "App.xaml.cs"));
        string windowManagerSource = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Services",
            "WindowManager.cs"));
        var violations = new List<string>();

        foreach (string xamlPath in Directory.EnumerateFiles(
                     Path.Combine(projectDirectory, "Views"),
                     "*.xaml",
                     SearchOption.AllDirectories))
        {
            string viewName = Path.GetFileNameWithoutExtension(xamlPath);
            if (!appSource.Contains($"<{viewName}Model>", StringComparison.Ordinal))
            {
                violations.Add($"{viewName}Model: missing DI registration.");
            }

            bool registered = appSource.Contains($"<{viewName}ViewModel>", StringComparison.Ordinal);
            bool runtimeFactory = windowManagerSource.Contains(
                $"CreateInstance<{viewName}ViewModel>",
                StringComparison.Ordinal);
            if (!registered && !runtimeFactory)
            {
                violations.Add($"{viewName}ViewModel: missing DI or runtime factory registration.");
            }
        }

        Assert.Empty(violations);
    }

    [Fact]
    public void StatefulControlModels_ShareTheirViewModelScope()
    {
        string projectDirectory = FindProjectDirectory();
        string appSource = File.ReadAllText(Path.Combine(projectDirectory, "App.xaml.cs"));

        Assert.Contains("AddScoped<TaskbarWidgetControlModel>", appSource, StringComparison.Ordinal);
        Assert.Contains("AddScoped<TaskbarWidgetControlViewModel>", appSource, StringComparison.Ordinal);
        Assert.Contains("AddScoped<TaskbarVisualizerControlModel>", appSource, StringComparison.Ordinal);
        Assert.Contains("AddScoped<TaskbarVisualizerControlViewModel>", appSource, StringComparison.Ordinal);
        Assert.Contains("AddSingleton<TaskbarWindowModel>", appSource, StringComparison.Ordinal);
        Assert.Contains("AddSingleton<ColorPickerControlModel>", appSource, StringComparison.Ordinal);
    }

    [Fact]
    public void PresentationCalculations_StayInSpecializedModels()
    {
        string projectDirectory = FindProjectDirectory();
        string taskbarViewModel = File.ReadAllText(Path.Combine(
            projectDirectory,
            "ViewModels",
            "WindowsViewsModels",
            "TaskbarWindowViewModel.cs"));
        string colorPickerViewModel = File.ReadAllText(Path.Combine(
            projectDirectory,
            "ViewModels",
            "ControlsViewsModels",
            "ColorPickerControlViewModel.cs"));

        Assert.DoesNotContain("System.Windows.Rect", taskbarViewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("new Rect(", taskbarViewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("Math.Clamp", colorPickerViewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("public static void RgbToHsv", colorPickerViewModel, StringComparison.Ordinal);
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
    public void MainWindow_HeightHasOneReactiveBindingAuthority()
    {
        string projectDirectory = FindProjectDirectory();
        string xaml = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "MainWindow.xaml"));
        string codeBehind = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "MainWindow.xaml.cs"));

        Assert.Contains("Height=\"{Binding LayoutState.WindowHeight, Mode=OneWay}\"", xaml, StringComparison.Ordinal);
        Assert.DoesNotContain("<Window.Height>", xaml, StringComparison.Ordinal);
        Assert.Contains("ViewModel.UpdateTitleActualHeight(e.NewSize.Height)", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("SetCurrentValue(HeightProperty", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("Dispatcher.BeginInvoke", codeBehind, StringComparison.Ordinal);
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
        Assert.DoesNotContain("ViewModel.UpdateLayout", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("ViewModel.InitializeAsync", codeBehind, StringComparison.Ordinal);
        Assert.Contains(
            "DataTrigger Binding=\"{Binding Layout.IsCompact}\"",
            xaml,
            StringComparison.Ordinal);
        Assert.Contains(
            "FrameworkElementCommandBehavior.LoadedCommand=\"{Binding InitializeViewCommand}\"",
            xaml,
            StringComparison.Ordinal);
        Assert.Contains(
            "FrameworkElementCommandBehavior.ActualWidthChangedCommand=\"{Binding UpdateLayoutCommand}\"",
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
    public void EditTrackWindow_UsesViewModelEventsInsteadOfTheGlobalMessenger()
    {
        string projectDirectory = FindProjectDirectory();
        string codeBehind = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Windows",
            "EditTrackWindow.xaml.cs"));
        string viewModel = File.ReadAllText(Path.Combine(
            projectDirectory,
            "ViewModels",
            "WindowsViewsModels",
            "EditTrackWindowViewModel.cs"));

        Assert.DoesNotContain("WeakReferenceMessenger", codeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("IMessenger", codeBehind, StringComparison.Ordinal);
        Assert.Contains("VisualRefreshRequested", codeBehind, StringComparison.Ordinal);
        Assert.Contains("IMessenger messenger", viewModel, StringComparison.Ordinal);
        Assert.Contains("Register<ThemeChangedMessage>", viewModel, StringComparison.Ordinal);
        Assert.Contains("Register<UpdateAccentColorMessage>", viewModel, StringComparison.Ordinal);
    }

    [Fact]
    public void EditTrackWindow_LeavesWindowAndTextEditingOperationsInTheView()
    {
        string projectDirectory = FindProjectDirectory();
        string codeBehind = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Windows",
            "EditTrackWindow.xaml.cs"));
        string viewModel = File.ReadAllText(Path.Combine(
            projectDirectory,
            "ViewModels",
            "WindowsViewsModels",
            "EditTrackWindowViewModel.cs"));

        Assert.DoesNotContain("System.Windows.Controls", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("Window?", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("File.", viewModel, StringComparison.Ordinal);
        Assert.Contains("CloseRequested", viewModel, StringComparison.Ordinal);
        Assert.Contains("InsertTimestampAtSelection", codeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void SettingsWindow_DelegatesPlatformOperationsToAppShellService()
    {
        string projectDirectory = FindProjectDirectory();
        string viewModel = File.ReadAllText(Path.Combine(
            projectDirectory,
            "ViewModels",
            "SettingsWindowViewModel.cs"));

        Assert.DoesNotContain("Registry.", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("Process.", viewModel, StringComparison.Ordinal);
        Assert.DoesNotContain("Application.Current", viewModel, StringComparison.Ordinal);
        Assert.Contains("_appShellService.SetStartupBehavior", viewModel, StringComparison.Ordinal);
        Assert.Contains("_appShellService.RestartApplication", viewModel, StringComparison.Ordinal);
    }

    [Fact]
    public void EditTrackWindow_SaveButtonUsesTheCentralDynamicAccentResources()
    {
        string projectDirectory = FindProjectDirectory();
        var document = System.Xml.Linq.XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Windows",
            "EditTrackWindow.xaml"));

        var saveButton = document
            .Descendants()
            .Single(element => element.Attribute(
                System.Xml.Linq.XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "SaveChangesButton");

        Assert.Equal("{DynamicResource AccentFillColorDefaultBrush}", saveButton.Attribute("Background")?.Value);
        Assert.Equal("{DynamicResource AccentFillColorDefaultBrush}", saveButton.Attribute("BorderBrush")?.Value);
        Assert.Equal("{DynamicResource TextOnAccentFillColorPrimaryBrush}", saveButton.Attribute("Foreground")?.Value);
    }

    [Fact]
    public void EditTrackWindow_TextInputsUseTheCentralDynamicFocusAccent()
    {
        string projectDirectory = FindProjectDirectory();
        string markup = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Windows",
            "EditTrackWindow.xaml"));

        Assert.Contains("x:Key=\"CentralAccentTextBoxStyle\"", markup, StringComparison.Ordinal);
        Assert.Contains("Property=\"IsKeyboardFocusWithin\"", markup, StringComparison.Ordinal);
        Assert.Contains("Value=\"{DynamicResource AccentFillColorDefaultBrush}\"", markup, StringComparison.Ordinal);
        Assert.Equal(7, markup.Split("Style=\"{StaticResource CentralAccentTextBoxStyle}\"", StringSplitOptions.None).Length - 1);
    }

    [Fact]
    public void LibraryPage_PlayAllButtonUsesTheCentralDynamicAccentResources()
    {
        string projectDirectory = FindProjectDirectory();
        var document = System.Xml.Linq.XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "LibraryPage.xaml"));

        var playAllButton = document
            .Descendants()
            .Single(element => element.Attribute(
                System.Xml.Linq.XName.Get("Name", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value == "PlayAllButton");

        Assert.Equal("{DynamicResource AccentFillColorDefaultBrush}", playAllButton.Attribute("Background")?.Value);
        Assert.Equal("{DynamicResource AccentFillColorDefaultBrush}", playAllButton.Attribute("BorderBrush")?.Value);
        Assert.Equal("{DynamicResource TextOnAccentFillColorPrimaryBrush}", playAllButton.Attribute("Foreground")?.Value);
    }

    [Fact]
    public void ColorPicker_HsvRoundTripPreservesPrimaryColors()
    {
        foreach (Color color in new[] { Colors.Red, Colors.Lime, Colors.Blue })
        {
            var (hue, saturation, value) = ColorPickerControlModel.RgbToHsv(
                color.R,
                color.G,
                color.B);
            var (red, green, blue, _) = ColorPickerControlModel.HsvToRgba(
                hue,
                saturation,
                value);
            Assert.Equal((color.R, color.G, color.B), (red, green, blue));
        }
    }

    [Fact]
    public void ColorPicker_NormalizedInteractionsClampAndUpdateHex()
    {
        var viewModel = new ColorPickerControlViewModel(
            new StrongReferenceMessenger(),
            new ColorPickerControlModel());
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

    private static string ReadPartialTypeSource(string primaryPath)
    {
        string directory = Path.GetDirectoryName(primaryPath)!;
        string prefix = Path.GetFileNameWithoutExtension(primaryPath);
        return string.Join(
            Environment.NewLine,
            Directory.EnumerateFiles(directory, $"{prefix}*.cs")
                .OrderBy(path => path, StringComparer.OrdinalIgnoreCase)
                .Select(File.ReadAllText));
    }

    private sealed class TestLocalizationListener : ILocalizationChangeListener
    {
        public void OnLocalizationChanged()
        {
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
