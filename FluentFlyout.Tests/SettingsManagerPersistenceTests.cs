using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Services;
using FluentFlyoutWPF.ViewModels;
using System.Xml.Linq;
using Xunit;

namespace FluentFlyout.Tests;

public class SettingsServicePersistenceTests
{
    [Fact]
    public void SaveAndRestoreSettings_PreservesUserCustomizations()
    {
        string tempDirectory = Path.Combine(Path.GetTempPath(), "FluentFlyoutTests", Guid.NewGuid().ToString("N"));
        string settingsPath = Path.Combine(tempDirectory, "settings.xml");

        try
        {
            UserSettings settings = new()
            {
                AppTheme = 1,
                AppLanguage = "es",
                LibraryGridItemSize = 210,
                LibraryTrackIconSize = 64,
                LibraryItemCornerRadius = 20,
                CoverArtGlowEnabled = false,
                EqualizerEnabled = false,
                ActiveEqPresetName = "Custom",
                EqualizerGains = [0f, 1f, 2f, 3f, 4f, -1f, -2f, -3f, -4f, -5f]
            };
            settings.MusicLibraryFolders.Clear();
            settings.ExcludedLibraryPaths.Clear();
            settings.MusicLibraryFolders.Add(@"C:\Users\Test\Music");
            settings.ExcludedLibraryPaths.Add(@"C:\Users\Test\Music\Ignored");
            var service = new SettingsService(settingsPath, settings);
            service.Save();
            service.Replace(new UserSettings());
            UserSettings restored = service.Load();

            Assert.Contains(@"C:\Users\Test\Music", restored.MusicLibraryFolders);
            Assert.Contains(@"C:\Users\Test\Music\Ignored", restored.ExcludedLibraryPaths);
            Assert.False(restored.EqualizerEnabled);
            Assert.Equal("Custom", restored.ActiveEqPresetName);
            Assert.Equal(settings.EqualizerGains, restored.EqualizerGains);
            Assert.Equal(1, restored.AppTheme);
            Assert.Equal("es", restored.AppLanguage);
            Assert.Equal(210, restored.LibraryGridItemSize);
            Assert.Equal(64, restored.LibraryTrackIconSize);
            Assert.Equal(20, restored.LibraryItemCornerRadius);
            Assert.False(restored.CoverArtGlowEnabled);
        }
        finally
        {
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }
    }

    [Fact]
    public void RestoreSettings_IgnoresRemovedSecondarySortSetting()
    {
        string tempDirectory = Path.Combine(Path.GetTempPath(), "FluentFlyoutTests", Guid.NewGuid().ToString("N"));
        string settingsPath = Path.Combine(tempDirectory, "settings.xml");

        try
        {
            var service = new SettingsService(settingsPath, new UserSettings
            {
                AppTheme = 1,
                LibrarySortProperty = "Album",
                LibrarySortAscending = false
            });
            service.Save();

            XDocument document = XDocument.Load(settingsPath);
            document.Root!.Add(new XElement("LibrarySecondarySortAscending", "false"));
            document.Save(settingsPath);

            service.Replace(new UserSettings());
            UserSettings restored = service.Load();

            Assert.Equal(1, restored.AppTheme);
            Assert.Equal("Album", restored.LibrarySortProperty);
            Assert.False(restored.LibrarySortAscending);
        }
        finally
        {
            if (Directory.Exists(tempDirectory))
            {
                Directory.Delete(tempDirectory, recursive: true);
            }
        }
    }
}
