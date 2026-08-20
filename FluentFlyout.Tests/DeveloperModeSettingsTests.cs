using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.ViewModels;
using System.Xml.Linq;
using System.Xml.Serialization;
using Xunit;

namespace FluentFlyout.Tests;

public class DeveloperModeSettingsTests
{
    [Fact]
    public void DeveloperMode_DefaultsToFalse()
    {
        var settings = new UserSettings();
        Assert.False(settings.DeveloperModeEnabled);
        Assert.False(settings.VerboseLoggingEnabled);
    }

    [Fact]
    public void DeveloperModeAvailability_MatchesBuildConfiguration()
    {
#if DEBUG
        Assert.True(DeveloperModePolicy.IsAvailable);
#else
        Assert.False(DeveloperModePolicy.IsAvailable);
#endif
    }

    [Fact]
    public void DisablingDeveloperMode_ForcesVerboseLoggingToFalse()
    {
        var settings = new UserSettings
        {
            DeveloperModeEnabled = true,
            VerboseLoggingEnabled = true
        };

        Assert.Equal(
            DeveloperModePolicy.IsAvailable,
            settings.DeveloperModeEnabled);
        Assert.Equal(
            DeveloperModePolicy.IsAvailable,
            settings.VerboseLoggingEnabled);

        settings.DeveloperModeEnabled = false;

        Assert.False(settings.VerboseLoggingEnabled);
    }

    [Fact]
    public void EnablingVerboseLoggingWhenDeveloperModeIsDisabled_DoesNotEnableVerbose()
    {
        var settings = new UserSettings
        {
            DeveloperModeEnabled = false,
            VerboseLoggingEnabled = true
        };

        Assert.False(settings.VerboseLoggingEnabled);
    }

    [Fact]
    public void DeveloperSettings_RoundTripThroughXml()
    {
        var serializer = new XmlSerializer(typeof(UserSettings));
        var original = new UserSettings
        {
            DeveloperModeEnabled = true,
            VerboseLoggingEnabled = true
        };

        using var writer = new StringWriter();
        serializer.Serialize(writer, original);
        using var reader = new StringReader(writer.ToString());
        var restored = (UserSettings)serializer.Deserialize(reader)!;

        Assert.Equal(
            DeveloperModePolicy.IsAvailable,
            restored.DeveloperModeEnabled);
        Assert.Equal(
            DeveloperModePolicy.IsAvailable,
            restored.VerboseLoggingEnabled);
    }

    [Fact]
    public void OlderXmlWithoutDeveloperSettings_UsesSafeDefaults()
    {
        const string xml = """
                           <UserSettings>
                             <AppLanguage>es</AppLanguage>
                           </UserSettings>
                           """;
        var serializer = new XmlSerializer(typeof(UserSettings));
        using var reader = new StringReader(xml);

        var restored = (UserSettings)serializer.Deserialize(reader)!;

        Assert.False(restored.DeveloperModeEnabled);
        Assert.False(restored.VerboseLoggingEnabled);
    }

    [Fact]
    public void XmlRequestingDeveloperMode_FollowsBuildPolicy()
    {
        const string xml = """
                           <UserSettings>
                             <DeveloperModeEnabled>true</DeveloperModeEnabled>
                             <VerboseLoggingEnabled>true</VerboseLoggingEnabled>
                           </UserSettings>
                           """;
        var serializer = new XmlSerializer(typeof(UserSettings));
        using var reader = new StringReader(xml);

        var restored = (UserSettings)serializer.Deserialize(reader)!;

        Assert.Equal(
            DeveloperModePolicy.IsAvailable,
            restored.DeveloperModeEnabled);
        Assert.Equal(
            DeveloperModePolicy.IsAvailable,
            restored.VerboseLoggingEnabled);
    }

    [Fact]
    public void AdvancedPage_UsesPageBuildPolicyForDeveloperSection()
    {
        XDocument page = XDocument.Load(Path.Combine(
            GetRepositoryRoot(),
            "FluentFlyoutWPF",
            "Views",
            "Pages",
            "AdvancedPage.xaml"));
        XAttribute? visibility = page
            .Descendants()
            .Attributes("Visibility")
            .SingleOrDefault(attribute =>
                attribute.Value.Contains(
                    "IsDevelopmentBuild",
                    StringComparison.Ordinal));

        Assert.NotNull(visibility);
        Assert.Contains(
            "DataContext.IsDevelopmentBuild",
            visibility.Value,
            StringComparison.Ordinal);
        Assert.Contains(
            "AncestorType=Page",
            visibility.Value,
            StringComparison.Ordinal);
    }

    private static string GetRepositoryRoot()
    {
        DirectoryInfo? current = new(AppContext.BaseDirectory);
        while (current != null &&
               !File.Exists(Path.Combine(current.FullName, "FluentFlyout.sln")))
        {
            current = current.Parent;
        }

        return current?.FullName
            ?? throw new DirectoryNotFoundException(
                "Could not locate FluentFlyout.sln");
    }
}
