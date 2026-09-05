using System.Xml.Linq;
using Xunit;

namespace FluentFlyout.Tests;

public class BackgroundVisualStyleContractTests
{
    [Fact]
    public void MediaFlyoutSettings_OffersAlchemyAsFifthBackdropPreset()
    {
        var document = XDocument.Load(Path.Combine(
            FindProjectDirectory(),
            "Views",
            "Pages",
            "SystemPage.xaml"));
        XElement presetList = Assert.Single(
            document.Descendants(),
            element =>
                element.Name.LocalName == "ListBox" &&
                element.Attributes().Any(attribute =>
                    attribute.Name.LocalName == "SelectedIndex" &&
                    attribute.Value.Contains(
                        "MediaFlyoutBackgroundBlur",
                        StringComparison.Ordinal)));
        List<XElement> presetItems = presetList.Elements()
            .Where(element => element.Name.LocalName == "ListBoxItem")
            .ToList();

        Assert.Equal(5, presetItems.Count);
        Assert.Contains(
            presetItems[4].Descendants().Attributes(),
            attribute =>
                attribute.Value.Contains(
                    "BackgroundBlurOption5",
                    StringComparison.Ordinal));
        Assert.Contains(
            presetItems[4].Descendants().Attributes(),
            attribute =>
                attribute.Value.Contains(
                    "MediaFlyout_BackgroundBlurOption5Desc",
                    StringComparison.Ordinal));
    }

    [Theory]
    [InlineData("Views/MainWindow.xaml", "BackgroundImageBackground", "Flyout", "{x:Static services:PageBackdropPositionService.CenteredRenderedBackdropStretch}")]
    // Home renders a bitmap at the exact surface dimensions. Fill prevents a
    // second crop after layout while the generated brush crops artwork around
    // its center.
    [InlineData("Views/Pages/HomePage.xaml", "BackgroundBlurImage", "Home", "Fill")]
    [InlineData("Views/Pages/ExternalHomePage.xaml", "BackgroundBlurImage", "Home", "Fill")]
    [InlineData("Views/Windows/TaskbarWindow.xaml", "TaskbarBackgroundImage", "Taskbar", "{x:Static services:PageBackdropPositionService.CenteredRenderedBackdropStretch}")]
    public void StandardBackgroundSurfaces_UseTheSharedPresetWithoutLocalOverrides(
        string relativePath,
        string imageName,
        string expectedSurface,
        string expectedStretch)
    {
        var document = XDocument.Load(Path.Combine(
            FindProjectDirectory(),
            relativePath.Replace('/', Path.DirectorySeparatorChar)));
        XElement image = Assert.Single(
            document.Descendants(),
            element =>
                element.Name.LocalName == "Image" &&
                element.Attributes().Any(attribute =>
                    attribute.Name.LocalName == "Name" &&
                    attribute.Value == imageName));

        AssertAttributeContains(
            image,
            "Preset",
            "MediaFlyoutBackgroundBlur");
        Assert.Equal(
            expectedSurface,
            image.Attributes()
                .Single(attribute => IsAttribute(attribute, "Surface"))
                .Value);
        Assert.DoesNotContain(
            image.Attributes(),
            attribute => attribute.Name.LocalName == "Opacity");
        Assert.DoesNotContain(
            image.Descendants(),
            element => element.Name.LocalName == "BlurEffect");
        Assert.Equal(
            expectedStretch,
            image.Attributes()
                .Single(attribute => attribute.Name.LocalName == "Stretch")
                .Value);
    }

    [Fact]
    public void TaskbarBlur_AddsBlurWithoutControllingBackgroundVisibilityOrSource()
    {
        string projectDirectory = FindProjectDirectory();
        var taskbarWindow = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Windows",
            "TaskbarWindow.xaml"));
        var widgetControl = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "TaskbarWidgetControl.xaml"));
        XElement image = Assert.Single(
            taskbarWindow.Descendants(),
            element =>
                element.Name.LocalName == "Image" &&
                element.Attributes().Any(attribute =>
                    attribute.Name.LocalName == "Name" &&
                    attribute.Value == "TaskbarBackgroundImage"));

        AssertAttributeContains(
            image,
            "AdditionalBlurEnabled",
            "TaskbarWidgetBackgroundBlur");
        AssertAttributeContains(
            image,
            "Source",
            "BackdropImage");
        Assert.DoesNotContain(
            image.Attributes(),
            attribute =>
                (IsAttribute(attribute, "Visibility") ||
                 IsAttribute(attribute, "IsEnabled")) &&
                attribute.Value.Contains(
                    "TaskbarWidgetBackgroundBlur",
                    StringComparison.Ordinal));
        Assert.DoesNotContain(
            widgetControl.Descendants().Attributes(),
            attribute => attribute.Value.Contains(
                "TaskbarWidgetBackgroundBlur",
                StringComparison.Ordinal));
    }

    [Fact]
    public void TaskbarBackdrop_IsPlacedBehindTheCombinedNativeMediaSurface()
    {
        var document = XDocument.Load(Path.Combine(
            FindProjectDirectory(),
            "Views",
            "Windows",
            "TaskbarWindow.xaml"));
        XElement canvas = Assert.Single(
            document.Descendants(),
            element =>
                element.Name.LocalName == "Canvas" &&
                element.Attributes().Any(attribute =>
                    attribute.Name.LocalName == "Name" &&
                    attribute.Value == "WidgetCanvas"));

        XElement backgroundHost = Assert.Single(
            canvas.Elements(),
            element => HasName(element, "TaskbarBackgroundHost"));
        XElement widget = Assert.Single(
            canvas.Elements(),
            element => HasName(element, "Widget"));
        XElement visualizer = Assert.Single(
            canvas.Elements(),
            element => HasName(element, "TaskbarVisualizer"));
        Assert.True(
            canvas.Elements().ToList().IndexOf(backgroundHost) <
            canvas.Elements().ToList().IndexOf(widget));
        Assert.True(
            canvas.Elements().ToList().IndexOf(backgroundHost) <
            canvas.Elements().ToList().IndexOf(visualizer));
        Assert.Single(
            backgroundHost.Descendants(),
            element => HasName(element, "TaskbarBackgroundImage"));
    }

    [Fact]
    public void TaskbarWidgetControl_DoesNotContainInternalProgressLine()
    {
        var widgetDoc = XDocument.Load(Path.Combine(
            FindProjectDirectory(),
            "Views",
            "Controls",
            "TaskbarWidgetControl.xaml"));
        Assert.DoesNotContain(
            widgetDoc.Descendants(),
            element => HasName(element, "ProgressLine"));
    }

    [Fact]
    public void TaskbarWindow_ContainsProgressLineInTaskbarBackgroundHost()
    {
        var document = XDocument.Load(Path.Combine(
            FindProjectDirectory(),
            "Views",
            "Windows",
            "TaskbarWindow.xaml"));

        XElement backgroundHost = Assert.Single(
            document.Descendants(),
            element => HasName(element, "TaskbarBackgroundHost"));

        XElement progressLine = Assert.Single(
            backgroundHost.Descendants(),
            element => HasName(element, "ProgressLine"));

        Assert.Equal("Rectangle", progressLine.Name.LocalName);
        AssertAttributeContains(progressLine, "Fill", "AccentTextFillColorPrimaryBrush");
        AssertAttributeContains(progressLine, "Visibility", "ProgressVisibility");

        XElement scaleTransform = Assert.Single(
            progressLine.Descendants(),
            element => element.Name.LocalName == "ScaleTransform");
        AssertAttributeContains(scaleTransform, "ScaleX", "ProgressRatio");
    }

    [Fact]
    public void ExternalHome_DoesNotOverrideTheStandardBackdropWithLocalTintLayers()
    {
        var document = XDocument.Load(Path.Combine(
            FindProjectDirectory(),
            "Views",
            "Pages",
            "ExternalHomePage.xaml"));
        XElement root = Assert.Single(
            document.Descendants(),
            element => HasName(element, "PageContentRoot"));

        Assert.DoesNotContain(
            root.Elements(),
            element => element.Name.LocalName == "Rectangle");
    }

    [Fact]
    public void HomeBackdrop_CoversThePageOutsideResponsiveContentMargins()
    {
        var document = XDocument.Load(Path.Combine(
            FindProjectDirectory(),
            "Views",
            "Pages",
            "HomePage.xaml"));
        XElement surfaceRoot = Assert.Single(
            document.Descendants(),
            element => HasName(element, "PageSurfaceRoot"));
        XElement backdrop = Assert.Single(
            surfaceRoot.Elements(),
            element => HasName(element, "BackgroundBlurImage"));
        XElement content = Assert.Single(
            surfaceRoot.Elements(),
            element => HasName(element, "RootLayoutGrid"));

        Assert.DoesNotContain(
            backdrop.Attributes(),
            attribute => attribute.Name.LocalName == "Margin");
        Assert.Contains(
            content.Attributes(),
            attribute =>
                attribute.Name.LocalName == "Margin" &&
                attribute.Value.Contains(
                    "ResponsivePageMarginConverter",
                    StringComparison.Ordinal));
        Assert.True(
            surfaceRoot.Elements().ToList().IndexOf(backdrop) <
            surfaceRoot.Elements().ToList().IndexOf(content));
    }

    private static void AssertAttributeContains(
        XElement element,
        string attributeName,
        string expectedToken)
    {
        XAttribute? attribute = element.Attributes()
            .SingleOrDefault(item => IsAttribute(item, attributeName));

        Assert.NotNull(attribute);
        Assert.Contains(
            expectedToken,
            attribute.Value,
            StringComparison.Ordinal);
    }

    private static bool IsAttribute(XAttribute attribute, string name)
        => attribute.Name.LocalName == name ||
           attribute.Name.LocalName.EndsWith(
               $".{name}",
               StringComparison.Ordinal);

    private static bool HasName(XElement element, string name)
        => element.Attributes().Any(attribute =>
            attribute.Name.LocalName == "Name" &&
            attribute.Value == name);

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
