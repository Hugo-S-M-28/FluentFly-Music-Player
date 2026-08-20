using System.Globalization;
using System.Windows;
using System.Xml.Linq;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class FlowDirectionBindingTests
{
    private static readonly CultureInfo Culture = CultureInfo.InvariantCulture;

    [Theory]
    [InlineData(LayoutFlowDirection.LeftToRight, FlowDirection.LeftToRight)]
    [InlineData(LayoutFlowDirection.RightToLeft, FlowDirection.RightToLeft)]
    public void Converter_MapsModelDirectionToWpf(
        LayoutFlowDirection source,
        FlowDirection expected)
    {
        var converter = new LayoutFlowDirectionConverter();

        object result = converter.Convert(source, typeof(FlowDirection), null!, Culture);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(FlowDirection.LeftToRight, LayoutFlowDirection.LeftToRight)]
    [InlineData(FlowDirection.RightToLeft, LayoutFlowDirection.RightToLeft)]
    public void Converter_MapsWpfDirectionToModel(
        FlowDirection source,
        LayoutFlowDirection expected)
    {
        var converter = new LayoutFlowDirectionConverter();

        object result = converter.ConvertBack(source, typeof(LayoutFlowDirection), null!, Culture);

        Assert.Equal(expected, result);
    }

    [Fact]
    public void Converter_UsesLeftToRightFallbackForUnexpectedValues()
    {
        var converter = new LayoutFlowDirectionConverter();

        Assert.Equal(
            FlowDirection.LeftToRight,
            converter.Convert(null!, typeof(FlowDirection), null!, Culture));
        Assert.Equal(
            LayoutFlowDirection.LeftToRight,
            converter.ConvertBack(null!, typeof(LayoutFlowDirection), null!, Culture));
    }

    [Fact]
    public void EverySettingsFlowDirectionBinding_UsesTheSharedConverter()
    {
        string projectDirectory = FindProjectDirectory();
        var bindings = Directory
            .EnumerateFiles(Path.Combine(projectDirectory, "Views"), "*.xaml", SearchOption.AllDirectories)
            .SelectMany(path => XDocument.Load(path).Root!.DescendantsAndSelf()
                .Attributes()
                .Where(attribute => attribute.Name.LocalName == "FlowDirection" &&
                                    attribute.Value.Contains("Settings.FlowDirection", StringComparison.Ordinal))
                .Select(attribute => (Path: path, Value: attribute.Value)))
            .ToArray();

        Assert.NotEmpty(bindings);
        Assert.Contains(bindings, binding =>
            Path.GetFileName(binding.Path) == "MainWindow.xaml");
        Assert.All(bindings, binding => Assert.Contains(
            "Converter={StaticResource LayoutFlowDirectionConverter}",
            binding.Value,
            StringComparison.Ordinal));
    }

    [Fact]
    public void MainWindowHost_DoesNotImperativelyReplaceTheFlowDirectionBinding()
    {
        string projectDirectory = FindProjectDirectory();
        string hostSource = File.ReadAllText(Path.Combine(
            projectDirectory, "Services", "MainWindowHostService.cs"));
        string coordinatorSource = File.ReadAllText(Path.Combine(
            projectDirectory, "Services", "Coordinators", "SystemIntegrationCoordinator.cs"));

        Assert.DoesNotContain("SetRightToLeft", hostSource, StringComparison.Ordinal);
        Assert.DoesNotContain("SetRightToLeft", coordinatorSource, StringComparison.Ordinal);
        Assert.DoesNotContain("_window.FlowDirection", hostSource, StringComparison.Ordinal);
    }

    private static string FindProjectDirectory()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);
        while (directory is not null)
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
