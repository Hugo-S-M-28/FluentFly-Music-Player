using System.Globalization;
using System.Windows;
using System.Xml.Linq;
using FluentFlyoutWPF.Helpers.Utils;
using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.ControlsModels;
using FluentFlyoutWPF.Models.PagesModels;
using Xunit;

namespace FluentFlyout.Tests;

public class ResponsiveLayoutTests
{
    [Fact]
    public void ResponsiveViews_AreConnectedToResizeAndOverflowContracts()
    {
        string projectDirectory = FindProjectDirectory();
        var library = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "LibraryPage.xaml"));
        var appearanceControl = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "LibraryAppearanceControl.xaml"));
        var externalHome = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "ExternalHomePage.xaml"));
        var home = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "HomePage.xaml"));
        var settingsWindow = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "SettingsWindow.xaml"));

        Assert.Null(library.Root?.Attribute("SizeChanged"));
        Assert.Null(library.Root?.Attribute("Loaded"));
        Assert.Equal(
            "{Binding InitializeViewCommand}",
            library.Root?.Attribute("{clr-namespace:FluentFlyoutWPF.Behaviors}FrameworkElementCommandBehavior.LoadedCommand")?.Value);
        Assert.Equal(
            "{Binding UpdateLayoutCommand}",
            library.Root?.Attribute("{clr-namespace:FluentFlyoutWPF.Behaviors}FrameworkElementCommandBehavior.ActualWidthChangedCommand")?.Value);
        Assert.Equal(
            4,
            library.Descendants()
                .Single(element => GetXamlName(element) == "LibraryHeaderGrid")
                .Elements()
                .Single(element => element.Name.LocalName == "Grid.RowDefinitions")
                .Elements()
                .Count());
        Assert.Contains(
            library.Descendants(),
            element => GetXamlName(element) == "LibraryViewSettingsButton");
        Assert.Contains(
            library.Descendants(),
            element => GetXamlName(element) == "LibraryFoldersButton");
        XElement appearanceMenu = FindNamedElement(library, "ViewSettingsContextMenu");
        XElement appearanceEditor = Assert.Single(
            appearanceMenu.Descendants(),
            element => element.Name.LocalName == "LibraryAppearanceControl");
        Assert.All(
            new[] { "GridItemSize", "TrackIconSize", "CornerRadius" },
            propertyName =>
            {
                string binding = Assert.IsType<XAttribute>(appearanceEditor.Attribute(propertyName)).Value;
                Assert.Contains("Source={StaticResource PageViewModel}", binding, StringComparison.Ordinal);
                Assert.Contains("Mode=TwoWay", binding, StringComparison.Ordinal);
                Assert.Contains("Delay=90", binding, StringComparison.Ordinal);
            });
        Assert.Contains(
            "Data.ResetAppearanceCommand",
            Assert.IsType<XAttribute>(appearanceEditor.Attribute("ResetCommand")).Value,
            StringComparison.Ordinal);

        XElement[] appearanceSliders = appearanceControl.Descendants()
            .Where(element => element.Name.LocalName == "Slider")
            .ToArray();
        Assert.Equal(3, appearanceSliders.Length);
        Assert.All(
            appearanceSliders,
            slider =>
            {
                Assert.Contains(
                    "LibraryAppearanceRules.Minimum",
                    slider.Attribute("Minimum")?.Value,
                    StringComparison.Ordinal);
                Assert.Contains(
                    "LibraryAppearanceRules.Maximum",
                    slider.Attribute("Maximum")?.Value,
                    StringComparison.Ordinal);
                string? valueBinding = slider.Attribute("Value")?.Value;
                Assert.True(
                    valueBinding?.Contains("TemplatedParent", StringComparison.Ordinal) == true ||
                    valueBinding?.Contains("RootControl", StringComparison.Ordinal) == true);
                Assert.Equal(slider.Attribute("TickFrequency")?.Value, slider.Attribute("SmallChange")?.Value);
            });
        Assert.Equal(1, appearanceControl.Descendants()
            .Count(element => GetXamlName(element) == "PreviewHost"));
        Assert.Contains(
            library.Descendants().Attributes(),
            attribute => attribute.Value.Contains(
                "Layout.ShowPlaylistExclusively",
                StringComparison.Ordinal));
        Assert.Contains(
            library.Descendants().Attributes(),
            attribute => attribute.Value.Contains(
                "Layout.PlaylistWidth",
                StringComparison.Ordinal));
        Assert.Contains(
            library.Descendants().Attributes(),
            attribute => attribute.Value.Contains(
                "Layout.PageMargin",
                StringComparison.Ordinal));
        var librarySongs = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "LibrarySongsControl.xaml"));
        var libraryCards = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "LibraryCardsControl.xaml"));
        var allLibraryElements = library.Descendants()
            .Concat(librarySongs.Descendants())
            .Concat(libraryCards.Descendants());

        Assert.Equal(
            3,
            allLibraryElements.Attributes().Count(attribute =>
                attribute.Name.LocalName == "RoundedClipBehavior.Radius" &&
                attribute.Value.Contains("LibraryItemCornerRadius", StringComparison.Ordinal)));
        XElement[] libraryArtworkImages = allLibraryElements
            .Where(element =>
                element.Name.LocalName == "Image" &&
                element.Attributes().Any(attribute =>
                    attribute.Name.LocalName == "AsyncArtworkBehavior.SourcePath"))
            .ToArray();
        Assert.Equal(3, libraryArtworkImages.Length);
        Assert.All(
            libraryArtworkImages,
            image =>
            {
                XElement artworkHost = Assert.IsType<XElement>(image.Parent?.Parent);
                Assert.Contains(
                    "LibraryItemCornerRadius",
                    Assert.Single(
                        artworkHost.Attributes(),
                        attribute => attribute.Name.LocalName == "CornerRadius").Value,
                    StringComparison.Ordinal);
                Assert.Contains(
                    "LibraryItemCornerRadius",
                    Assert.Single(
                        artworkHost.Attributes(),
                        attribute => attribute.Name.LocalName == "RoundedClipBehavior.Radius").Value,
                    StringComparison.Ordinal);
            });
        Assert.Contains(
            externalHome.Descendants(),
            element =>
                element.Name.LocalName == "ScrollViewer" &&
                element.Attribute("VerticalScrollBarVisibility")?.Value == "Disabled" &&
                element.Attribute("HorizontalScrollBarVisibility")?.Value == "Disabled");
        foreach (XDocument document in new[] { home, externalHome })
        {
            XElement visualizer = document.Descendants()
                .Single(element => GetXamlName(element) is "VisualizerContainer" or "ExternalVisualizerContainer");
            Assert.Contains("VisualizerSource", visualizer.Attribute("Source")?.Value, StringComparison.Ordinal);
            Assert.Equal("Uniform", visualizer.Attribute("Stretch")?.Value);
        }
        Assert.Null(settingsWindow.Root?.Attribute("MinWidth"));
        Assert.Null(settingsWindow.Root?.Attribute("MinHeight"));

        string settingsCodeBehind = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "SettingsWindow.xaml.cs"));
        Assert.Contains("WindowModel.CalculateInitialBounds", settingsCodeBehind, StringComparison.Ordinal);
    }

    [Fact]
    public void SystemPage_UsesTheSharedDebouncedLibraryAppearanceEditor()
    {
        string projectDirectory = FindProjectDirectory();
        var system = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "SystemPage.xaml"));

        XElement editor = Assert.Single(
            system.Descendants(),
            element => element.Name.LocalName == "LibraryAppearanceControl");
        Assert.All(
            new[] { "GridItemSize", "TrackIconSize", "CornerRadius" },
            propertyName =>
            {
                string binding = Assert.IsType<XAttribute>(editor.Attribute(propertyName)).Value;
                Assert.Contains("Mode=TwoWay", binding, StringComparison.Ordinal);
                Assert.Contains("UpdateSourceTrigger=PropertyChanged", binding, StringComparison.Ordinal);
                Assert.Contains("Delay=90", binding, StringComparison.Ordinal);
            });
        Assert.Contains(
            "ResetLibraryLayoutCommand",
            Assert.IsType<XAttribute>(editor.Attribute("ResetCommand")).Value,
            StringComparison.Ordinal);
    }

    [Fact]
    public void HomePageCover_UsesTheSharedLibraryCornerRadiusAndRoundedClip()
    {
        string projectDirectory = FindProjectDirectory();
        var home = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "HomePage.xaml"));

        XElement normalCover = FindNamedElement(home, "NormalCoverView");
        string normalCoverMarkup = normalCover.ToString(SaveOptions.DisableFormatting);
        Assert.Contains("RoundedClipBehavior.Radius", normalCoverMarkup, StringComparison.Ordinal);
        Assert.Contains("DataContext.Settings.LibraryItemCornerRadius", normalCoverMarkup, StringComparison.Ordinal);
        Assert.Contains("DataContext.Settings.LibraryTrackIconSize", normalCoverMarkup, StringComparison.Ordinal);
        Assert.Contains("NormalCoverHost", normalCoverMarkup, StringComparison.Ordinal);

        XElement coverImage = FindNamedElement(home, "NormalCoverImage");
        string coverImageMarkup = coverImage.ToString(SaveOptions.DisableFormatting);
        Assert.Contains("RoundedClipBehavior.Radius", coverImageMarkup, StringComparison.Ordinal);
        Assert.Contains("DataContext.Settings.LibraryItemCornerRadius", coverImageMarkup, StringComparison.Ordinal);
        Assert.Contains("NormalCoverHost", coverImageMarkup, StringComparison.Ordinal);

        XElement coverHost = FindNamedElement(home, "NormalCoverHost");
        string coverHostMarkup = coverHost.ToString(SaveOptions.DisableFormatting);
        Assert.Contains("ProportionalCornerRadiusConverter", coverHostMarkup, StringComparison.Ordinal);
        Assert.Contains("DataContext.Settings.LibraryItemCornerRadius", coverHostMarkup, StringComparison.Ordinal);
        Assert.All(
            normalCover.Elements().Where(element => element.Name.LocalName == "Border"),
            border =>
            {
                string radiusBinding = border.ToString(SaveOptions.DisableFormatting);
                Assert.Contains(
                    "DataContext.Settings.LibraryItemCornerRadius",
                    radiusBinding,
                    StringComparison.Ordinal);
                Assert.Contains("ElementName", radiusBinding, StringComparison.Ordinal);
            });
    }

    [Fact]
    public void HomePageCoverGlow_UsesAccentAndSquareGeometryConsistently()
    {
        string projectDirectory = FindProjectDirectory();
        var home = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "HomePage.xaml"));
        var system = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "SystemPage.xaml"));

        XElement normalGlow = FindNamedElement(home, "NormalCoverGlow");
        Assert.Equal("Grid", normalGlow.Name.LocalName);
        string normalMarkup = normalGlow.ToString(SaveOptions.DisableFormatting);
        Assert.Contains("Settings.CoverArtGlowEnabled", normalMarkup, StringComparison.Ordinal);

        XElement normalAmbient = FindNamedElement(home, "NormalCoverGlowAmbient");
        XElement normalCore = FindNamedElement(home, "NormalCoverGlowCore");
        Assert.Equal("3", normalAmbient.Attribute("BorderThickness")?.Value);
        Assert.Equal("4", normalCore.Attribute("BorderThickness")?.Value);
        Assert.Equal(
            "{StaticResource CoverArtGlowAmbientEffect}",
            normalAmbient.Attribute("Effect")?.Value);
        Assert.Equal(
            "{StaticResource CoverArtGlowCoreEffect}",
            normalCore.Attribute("Effect")?.Value);
        Assert.All(
            new[] { normalAmbient, normalCore },
            layer =>
            {
                Assert.Contains(
                    "ProportionalCornerRadiusConverter",
                    layer.ToString(SaveOptions.DisableFormatting),
                    StringComparison.Ordinal);
                Assert.Contains("Settings.LibraryItemCornerRadius", layer.ToString(SaveOptions.DisableFormatting), StringComparison.Ordinal);
                Assert.Contains("Settings.LibraryTrackIconSize", layer.ToString(SaveOptions.DisableFormatting), StringComparison.Ordinal);
                Assert.Contains(
                    "AccentFillColorDefaultBrush",
                    Assert.IsType<XAttribute>(layer.Attribute("BorderBrush")).Value,
                    StringComparison.Ordinal);
            });

        XElement glowToggle = Assert.Single(
            system.Descendants(),
            element => element.Name.LocalName == "ToggleSwitch" &&
                       element.Attribute("IsChecked")?.Value.Contains(
                           "CoverArtGlowEnabled",
                           StringComparison.Ordinal) == true);
        Assert.Contains("Mode=TwoWay", glowToggle.Attribute("IsChecked")!.Value, StringComparison.Ordinal);
        Assert.DoesNotContain(
            "Settings.CoverArtGlowEnabled",
            glowToggle.Attribute("IsChecked")!.Value,
            StringComparison.Ordinal);
    }

    [Fact]
    public void TurntableMode_StructureAndContracts_HomePageAndExternalHomePage()
    {
        string projectDirectory = FindProjectDirectory();
        var home = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "HomePage.xaml"));
        var external = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "ExternalHomePage.xaml"));
        var playerResources = XDocument.Load(Path.Combine(
            projectDirectory,
            "Resources",
            "Styles",
            "PlayerThemeResources.xaml"));

        // Verify PlayerThemeResources has specular sheen brushes and shadow effect
        Assert.Contains(playerResources.Descendants(), e => e.Attributes().Any(a => a.Name.LocalName == "Key" && a.Value == "PlayerTurntableSheenBrush"));
        Assert.Contains(playerResources.Descendants(), e => e.Attributes().Any(a => a.Name.LocalName == "Key" && a.Value == "PlayerTurntableCrossSheenBrush"));
        Assert.Contains(playerResources.Descendants(), e => e.Attributes().Any(a => a.Name.LocalName == "Key" && a.Value == "PlayerTurntableArmShadowEffect"));

        // Verify HomePage Turntable components
        XElement homeTurntable = FindNamedElement(home, "TurntableModeView");
        Assert.NotNull(homeTurntable);
        XElement homeDisc = FindNamedElement(home, "RotatingDisc");
        Assert.NotNull(homeDisc);
        XElement homeTonearm = FindNamedElement(home, "TonearmRotation");
        Assert.NotNull(homeTonearm);
        Assert.Equal("350", homeTonearm.Attribute("CenterX")?.Value);
        Assert.Equal("40", homeTonearm.Attribute("CenterY")?.Value);

        // Verify ExternalHomePage Turntable components
        XElement externalTurntable = FindNamedElement(external, "ExternalTurntableModeView");
        Assert.NotNull(externalTurntable);
        XElement externalDisc = FindNamedElement(external, "ExternalRotatingDisc");
        Assert.NotNull(externalDisc);
        XElement externalTonearm = FindNamedElement(external, "ExternalTonearmRotation");
        Assert.NotNull(externalTonearm);
        Assert.Equal("350", externalTonearm.Attribute("CenterX")?.Value);
        Assert.Equal("40", externalTonearm.Attribute("CenterY")?.Value);
    }

    [Fact]
    public void ExternalHomePageCover_UsesSharedRadiusAndAccentGlow()
    {
        string projectDirectory = FindProjectDirectory();
        var external = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "ExternalHomePage.xaml"));

        XElement artworkHost = FindNamedElement(external, "DetailArtworkHost");
        string hostRadius = artworkHost.ToString(SaveOptions.DisableFormatting);
        Assert.Contains(
            "DataContext.Player.Settings.LibraryItemCornerRadius",
            hostRadius,
            StringComparison.Ordinal);
        Assert.Contains("ProportionalCornerRadiusConverter", hostRadius, StringComparison.Ordinal);
        Assert.Contains("ElementName", hostRadius, StringComparison.Ordinal);

        XElement artworkImage = FindNamedElement(external, "ExternalCoverImage");
        string roundedClip = artworkImage.ToString(SaveOptions.DisableFormatting);
        Assert.Contains(
            "DataContext.Player.Settings.LibraryItemCornerRadius",
            roundedClip,
            StringComparison.Ordinal);
        Assert.Contains("ProportionalCornerRadiusConverter", roundedClip, StringComparison.Ordinal);
        Assert.Contains("ElementName", roundedClip, StringComparison.Ordinal);

        XElement glow = FindNamedElement(external, "ExternalCoverGlow");
        Assert.Equal("Grid", glow.Name.LocalName);
        Assert.Contains(
            "Player.Settings.CoverArtGlowEnabled",
            Assert.IsType<XAttribute>(glow.Attribute("Visibility")).Value,
            StringComparison.Ordinal);

        XElement externalAmbient = FindNamedElement(external, "ExternalCoverGlowAmbient");
        XElement externalCore = FindNamedElement(external, "ExternalCoverGlowCore");
        XDocument home = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "HomePage.xaml"));
        XElement homeAmbient = FindNamedElement(home, "NormalCoverGlowAmbient");
        XElement homeCore = FindNamedElement(home, "NormalCoverGlowCore");

        Assert.Equal(homeAmbient.Attribute("Margin")?.Value, externalAmbient.Attribute("Margin")?.Value);
        Assert.Equal(homeAmbient.Attribute("BorderThickness")?.Value, externalAmbient.Attribute("BorderThickness")?.Value);
        Assert.Equal(homeAmbient.Attribute("Effect")?.Value, externalAmbient.Attribute("Effect")?.Value);
        Assert.Equal(homeCore.Attribute("BorderThickness")?.Value, externalCore.Attribute("BorderThickness")?.Value);
        Assert.Equal(homeCore.Attribute("Effect")?.Value, externalCore.Attribute("Effect")?.Value);
        Assert.All(
            new[] { externalAmbient, externalCore },
            layer =>
            {
                Assert.Contains(
                    "ProportionalCornerRadiusConverter",
                    layer.ToString(SaveOptions.DisableFormatting),
                    StringComparison.Ordinal);
                Assert.Contains("DataContext.Player.Settings.LibraryItemCornerRadius", layer.ToString(SaveOptions.DisableFormatting), StringComparison.Ordinal);
                Assert.Contains("DataContext.Player.Settings.LibraryTrackIconSize", layer.ToString(SaveOptions.DisableFormatting), StringComparison.Ordinal);
                Assert.Contains(
                    "ElementName",
                    layer.ToString(SaveOptions.DisableFormatting),
                    StringComparison.Ordinal);
                Assert.Contains(
                    "AccentFillColorDefaultBrush",
                    Assert.IsType<XAttribute>(layer.Attribute("BorderBrush")).Value,
                    StringComparison.Ordinal);
            });

        List<XElement> artworkLayers = FindNamedElement(external, "DetailArtworkFrame")
            .Elements()
            .ToList();
        Assert.True(artworkLayers.IndexOf(glow) < artworkLayers.IndexOf(artworkHost));

        var playerResources = XDocument.Load(Path.Combine(
            projectDirectory,
            "Resources",
            "Styles",
            "PlayerThemeResources.xaml"));
        XElement ambientEffect = Assert.Single(
            playerResources.Descendants(),
            element => element.Attributes().Any(
                attribute => attribute.Name.LocalName == "Key" &&
                             attribute.Value == "CoverArtGlowAmbientEffect"));
        XElement coreEffect = Assert.Single(
            playerResources.Descendants(),
            element => element.Attributes().Any(
                attribute => attribute.Name.LocalName == "Key" &&
                             attribute.Value == "CoverArtGlowCoreEffect"));
        Assert.Equal("36", ambientEffect.Attribute("BlurRadius")?.Value);
        Assert.Equal("0.9", ambientEffect.Attribute("Opacity")?.Value);
        Assert.Equal("12", coreEffect.Attribute("BlurRadius")?.Value);
        Assert.Equal("1", coreEffect.Attribute("Opacity")?.Value);
    }

    [Fact]
    public void CoverArtGlow_UsesTheSharedToggleAcrossTaskbarAndMainWindow()
    {
        string projectDirectory = FindProjectDirectory();
        var taskbar = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "TaskbarWidgetControl.xaml"));
        var taskbarWindow = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Windows",
            "TaskbarWindow.xaml"));
        var mainWindow = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "MainWindow.xaml"));
        var resources = XDocument.Load(Path.Combine(
            projectDirectory,
            "Resources",
            "Styles",
            "PlayerThemeResources.xaml"));

        XElement taskbarGlow = FindNamedElement(taskbar, "TaskbarCoverGlow");
        Assert.Contains(
            "Settings.CoverArtGlowEnabled",
            Assert.IsType<XAttribute>(taskbarGlow.Attribute("Visibility")).Value,
            StringComparison.Ordinal);

        XElement flyoutGlow = FindNamedElement(mainWindow, "FlyoutCoverGlow");
        Assert.Contains(
            "Settings.CoverArtGlowEnabled",
            Assert.IsType<XAttribute>(flyoutGlow.Attribute("Visibility")).Value,
            StringComparison.Ordinal);

        foreach (string elementName in new[] { "TaskbarCoverGlowAmbient", "TaskbarCoverGlowCore", "SongImageBorder" })
        {
            string markup = FindNamedElement(taskbar, elementName).ToString(SaveOptions.DisableFormatting);
            Assert.Contains("TaskbarWidgetCornerRadius", markup, StringComparison.Ordinal);
        }

        foreach (string elementName in new[] { "FlyoutCoverGlowAmbient", "FlyoutCoverGlowCore" })
        {
            string markup = FindNamedElement(mainWindow, elementName).ToString(SaveOptions.DisableFormatting);
            Assert.Contains("FlyoutCoverArtGlow", markup, StringComparison.Ordinal);
        }

        Assert.Equal(
            "False",
            taskbarWindow.Root?.Elements().Single(element => element.Name.LocalName == "Grid")
                .Attribute("ClipToBounds")?.Value);

        string settingsCoordinator = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Services", "Coordinators",
            "SettingsChangeCoordinator.cs"));
        Assert.Contains("nameof(UserSettings.CoverArtGlowEnabled)", settingsCoordinator, StringComparison.Ordinal);

        Assert.Equal(
            "18",
            resources.Descendants().Single(element =>
                element.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value ==
                "TaskbarCoverArtGlowAmbientEffect").Attribute("BlurRadius")?.Value);
        Assert.Equal(
            "6",
            resources.Descendants().Single(element =>
                element.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value ==
                "TaskbarCoverArtGlowCoreEffect").Attribute("BlurRadius")?.Value);
        Assert.Equal(
            "22",
            resources.Descendants().Single(element =>
                element.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value ==
                "FlyoutCoverArtGlowAmbientEffect").Attribute("BlurRadius")?.Value);
        Assert.Equal(
            "8",
            resources.Descendants().Single(element =>
                element.Attribute(XName.Get("Key", "http://schemas.microsoft.com/winfx/2006/xaml"))?.Value ==
                "FlyoutCoverArtGlowCoreEffect").Attribute("BlurRadius")?.Value);
    }

    [Fact]
    public void QueueViews_BindTheSharedPlaylistViewModelThroughTheControlContract()
    {
        string projectDirectory = FindProjectDirectory();
        var library = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "LibraryPage.xaml"));
        var home = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "HomePage.xaml"));
        var playlist = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "PlaylistControl.xaml"));

        XElement libraryPlaylist = FindNamedElement(library, "PlaylistControl");
        XElement homePlaylist = FindNamedElement(home, "PlaylistControl");
        XElement playlistItems = FindNamedElement(playlist, "PlaylistListView");

        Assert.Equal(
            "{Binding DataContext.Playlist, ElementName=PageRoot}",
            libraryPlaylist.Attribute("ViewModel")?.Value);
        Assert.Null(libraryPlaylist.Attribute("DataContext"));
        Assert.Equal(
            "{Binding DataContext.Playlist, ElementName=PageRoot}",
            homePlaylist.Attribute("ViewModel")?.Value);
        Assert.Null(homePlaylist.Attribute("DataContext"));
        Assert.Equal(
            "{Binding PlaylistView}",
            playlistItems.Attribute("ItemsSource")?.Value);

        XElement playlistArtwork = Assert.Single(
            playlist.Descendants(),
            element =>
                element.Name.LocalName == "Image" &&
                element.Attributes().Any(attribute =>
                    attribute.Name.LocalName == "AsyncArtworkBehavior.SourcePath" &&
                    attribute.Value.Contains("AlbumArtPath", StringComparison.Ordinal)));
        XElement playlistArtworkHost = Assert.IsType<XElement>(playlistArtwork.Parent?.Parent);
        string playlistArtworkMarkup = playlistArtworkHost.ToString(SaveOptions.DisableFormatting);
        Assert.Contains("ProportionalCornerRadiusConverter", playlistArtworkMarkup, StringComparison.Ordinal);
        Assert.Contains("ViewModel.Settings.LibraryItemCornerRadius", playlistArtworkMarkup, StringComparison.Ordinal);
        Assert.Contains("ViewModel.Settings.LibraryTrackIconSize", playlistArtworkMarkup, StringComparison.Ordinal);
        XElement playlistArtworkOuterHost = Assert.IsType<XElement>(playlistArtworkHost.Parent);
        Assert.Contains(
            "QueueArtworkHost",
            playlistArtworkOuterHost.ToString(SaveOptions.DisableFormatting),
            StringComparison.Ordinal);
        XElement playingIndicator = FindNamedElement(playlist, "PlayingIndicator");
        Assert.Contains(
            "ProportionalCornerRadiusConverter",
            playingIndicator.ToString(SaveOptions.DisableFormatting),
            StringComparison.Ordinal);

        string libraryMarkup = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "LibraryPage.xaml"));
        Assert.DoesNotContain("DataContext.Library", libraryMarkup, StringComparison.Ordinal);

        string playlistCodeBehind = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "PlaylistControl.xaml.cs"));
        Assert.DoesNotContain(
            "control.DataContext =",
            playlistCodeBehind,
            StringComparison.Ordinal);

        XElement libraryShuffle = FindNamedElement(library, "ShuffleBtn");
        XElement libraryOrder = FindNamedElement(library, "OrderBtn");
        XElement homeShuffle = FindNamedElement(home, "ShuffleButton");
        XElement homeOrder = FindNamedElement(home, "OrderButton");

        Assert.Equal(
            "{Binding PlayShuffledCommand}",
            libraryShuffle.Attribute("Command")?.Value);
        Assert.Equal(
            "{Binding PlayInOrderCommand}",
            libraryOrder.Attribute("Command")?.Value);
        Assert.Equal(
            "{Binding PlayShuffledCommand}",
            homeShuffle.Attribute("Command")?.Value);
        Assert.Equal(
            "{Binding PlayInOrderCommand}",
            homeOrder.Attribute("Command")?.Value);
    }

    [Fact]
    public void LibraryResponsiveQueue_HidesContentAndAlphabetOnlyInCompactMode()
    {
        string projectDirectory = FindProjectDirectory();
        var library = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "LibraryPage.xaml"));
        var libraryCards = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Controls",
            "LibraryCardsControl.xaml"));

        XElement alphabet = FindNamedElement(library, "AlphabetIndex");
        XElement alphabetNotification = FindNamedElement(library, "AlphabetNotification");
        XElement albums = FindNamedElement(libraryCards, "AlbumsListView");
        XElement artists = FindNamedElement(libraryCards, "ArtistsListView");
        XElement playlist = FindNamedElement(library, "PlaylistControl");

        Assert.Contains(
            "ShowAlphabetIndex",
            alphabet.Attribute("Visibility")?.Value,
            StringComparison.Ordinal);
        Assert.Contains(
            "Layout.PlaylistWidth",
            playlist.Attribute("Width")?.Value,
            StringComparison.Ordinal);
        Assert.Equal(
            "{Binding IsAlphabetNotificationVisible}",
            alphabetNotification.Attribute("IsOpen")?.Value);
        Assert.Equal(
            "{Binding AlphabetNotificationMessage}",
            alphabetNotification.Attribute("Message")?.Value);
        Assert.Equal(
            "Polite",
            alphabetNotification.Attributes()
                .Single(attribute =>
                    attribute.Name.LocalName == "AutomationProperties.LiveSetting")
                .Value);
        AssertGroupedAlphabetGrid(albums);
        AssertGroupedAlphabetGrid(artists);
        Assert.Contains(
            library.Descendants().Attributes(),
            attribute =>
                attribute.Name.LocalName == "Visibility" &&
                attribute.Value.Contains(
                    "Layout.ShowPlaylistExclusively",
                    StringComparison.Ordinal) &&
                attribute.Value.Contains(
                    "BoolToCollapsedVisibleConverter",
                    StringComparison.Ordinal));
    }

    [Theory]
    [InlineData(240)]
    [InlineData(320)]
    [InlineData(480)]
    [InlineData(768)]
    [InlineData(1024)]
    [InlineData(1366)]
    [InlineData(1920)]
    [InlineData(2560)]
    public void SharedResponsiveWidths_NeverExceedViewport(double width)
    {
        double pageMargin = ResponsiveLayoutMetrics.GetPageMargin(width);
        double available = Math.Max(0, width - (pageMargin * 2));
        var culture = CultureInfo.InvariantCulture;

        double contentWidth = Convert(
            new ResponsivePageContentMaxWidthConverter(),
            width,
            null,
            culture);
        double bannerWidth = Convert(
            new ResponsiveBannerTextWidthConverter(),
            width,
            null,
            culture);
        double searchWidth = Convert(
            new ResponsiveSearchWidthConverter(),
            width,
            null,
            culture);
        double inlineWidth = Convert(
            new ResponsiveInlineControlWidthConverter(),
            width,
            "wide",
            culture);

        AssertFiniteRange(contentWidth, 0, width);
        AssertFiniteRange(bannerWidth, 0, width);
        AssertFiniteRange(searchWidth, 0, available);
        AssertFiniteRange(inlineWidth, 0, available);
    }

    [Theory]
    [InlineData(240, 320)]
    [InlineData(320, 480)]
    [InlineData(480, 800)]
    [InlineData(768, 1024)]
    [InlineData(1366, 768)]
    [InlineData(1920, 1080)]
    public void CoverSize_NeverExceedsTheAvailableDimension(
        double width,
        double height)
    {
        var converter = new ResponsiveCoverSizeConverter();
        double result = System.Convert.ToDouble(
            converter.Convert(
                [width, height],
                typeof(double),
                null!,
                CultureInfo.InvariantCulture),
            CultureInfo.InvariantCulture);

        AssertFiniteRange(result, 0, Math.Max(0, Math.Min(width, height) - 32));
    }

    [Theory]
    [InlineData(320, 480)]
    [InlineData(480, 800)]
    [InlineData(768, 1024)]
    [InlineData(1024, 768)]
    [InlineData(1366, 768)]
    [InlineData(1920, 1080)]
    [InlineData(2560, 1440)]
    public void ExternalHomeLayout_RemainsWithinHorizontalViewport(
        double width,
        double height)
    {
        var layout = new ExternalHomePageModel().CalculateLayout(width, height);
        double innerWidth = Math.Max(0, width - (layout.PagePadding * 2));

        AssertFiniteRange(layout.ArtworkSize, 0, innerWidth);
        AssertFiniteRange(layout.SessionColumnWidth, 0, width);
        AssertFiniteRange(layout.MaxContentWidth, 0, innerWidth);
        Assert.True(layout.ContentHeight > 0);

        if (layout.IsCompact)
        {
            Assert.Equal(0, layout.SessionColumnWidth);
            Assert.True(layout.SessionRowHeight > 0);
        }
    }

    [Theory]
    [InlineData(480, false)]
    [InlineData(480, true)]
    [InlineData(899, true)]
    [InlineData(900, true)]
    [InlineData(1366, true)]
    [InlineData(1920, true)]
    public void LibraryLayout_UsesExclusivePlaylistOnlyWhenCompact(
        double width,
        bool playlistVisible)
    {
        var layout = new LibraryPageModel().CalculateLayout(width, playlistVisible);
        double contentWidth = Math.Max(0, width - (layout.PageMargin * 2));

        AssertFiniteRange(layout.PlaylistWidth, 0, contentWidth);
        Assert.Equal(
            width < 900 && playlistVisible,
            layout.ShowPlaylistExclusively);
        Assert.Equal(width >= 900, layout.ShowAlphabetIndex);

        if (layout.ShowPlaylistExclusively)
        {
            Assert.Equal(contentWidth, layout.PlaylistWidth);
        }
        else if (playlistVisible)
        {
            Assert.Equal(
                PlaylistLayoutRules.GetDesktopPanelWidth(width),
                layout.PlaylistWidth);
        }
    }

    [Theory]
    [InlineData(900, 260)]
    [InlineData(1199, 260)]
    [InlineData(1200, 380)]
    [InlineData(1366, 380)]
    [InlineData(1920, 380)]
    public void QueueHosts_UseTheSameDesktopWidth(double width, double expectedWidth)
    {
        HomePageLayoutState home = new HomePageModel().CalculateLayout(
            width,
            isPlaylistVisible: true);
        LibraryPageLayout library = new LibraryPageModel().CalculateLayout(
            width,
            isPlaylistVisible: true);

        Assert.Equal(expectedWidth, home.HomePlaylistHostColumnWidth.Value);
        Assert.Equal(expectedWidth, library.PlaylistWidth);
    }

    [Fact]
    public void HomePageLayout_DescribesResponsiveVisualStateWithoutViewMutation()
    {
        var model = new HomePageModel();

        HomePageLayoutState compact = model.CalculateLayout(767, isPlaylistVisible: true);
        HomePageLayoutState intermediate = model.CalculateLayout(900, isPlaylistVisible: true);
        HomePageLayoutState desktop = model.CalculateLayout(1200, isPlaylistVisible: true);

        Assert.True(compact.IsCompact);
        Assert.Equal(1, compact.MainContentColumnSpan);
        Assert.Equal(LayoutLengthUnit.Star, compact.HomePlaylistHostColumnWidth.Unit);
        Assert.Equal(0, compact.NowPlayingLyricsColumnWidth.Value);
        // NowPlayingPrimaryRowHeight is now 2* (not Auto) so that Height="*" spacer rows
        // inside NowPlayingCoverSection get actual measured height, enabling centering.
        Assert.Equal(LayoutLengthUnit.Star, compact.NowPlayingPrimaryRowHeight.Unit);
        Assert.Equal(1, compact.NowPlayingPrimaryRowHeight.Value);
        Assert.Equal(LayoutLengthUnit.Star, compact.NowPlayingSecondaryRowHeight.Unit);
        Assert.Equal(1, compact.NowPlayingSecondaryRowHeight.Value);
        Assert.Equal(2, compact.CoverColumnSpan);
        Assert.Equal(new LayoutInsets(12, 4, 12, 4), compact.CoverMargin);

        Assert.False(intermediate.IsCompact);
        Assert.Equal(260, intermediate.HomePlaylistHostColumnWidth.Value);
        Assert.Equal(2, intermediate.MainContentColumnSpan);

        Assert.Equal(380, desktop.HomePlaylistHostColumnWidth.Value);
        Assert.Equal(420, desktop.LyricsMinHeight);

        string projectDirectory = FindProjectDirectory();
        var home = XDocument.Load(Path.Combine(projectDirectory, "Views", "Pages", "HomePage.xaml"));
        string homeCodeBehind = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "HomePage.xaml.cs"));

        Assert.Contains(
            home.Descendants().Attributes(),
            attribute => attribute.Value.Contains(
                "DataContext.Layout.HomeCoverHostColumnWidth",
                StringComparison.Ordinal));
        Assert.DoesNotContain("VisualTreeHelper", homeCodeBehind, StringComparison.Ordinal);
        Assert.DoesNotContain("Grid.Set", homeCodeBehind, StringComparison.Ordinal);
    }

    [Theory]
    [InlineData(1000, 750, 1920, 1080, 1000, 750)]
    [InlineData(1000, 750, 800, 600, 776, 576)]
    [InlineData(1000, 750, 640, 480, 616, 456)]
    [InlineData(1000, 750, 320, 240, 296, 216)]
    public void SettingsWindowSize_FitsInsideWorkArea(
        double requestedWidth,
        double requestedHeight,
        double workAreaWidth,
        double workAreaHeight,
        double expectedWidth,
        double expectedHeight)
    {
        Size result = ResponsiveLayoutMetrics.FitWindowToWorkArea(
            requestedWidth,
            requestedHeight,
            workAreaWidth,
            workAreaHeight);

        Assert.Equal(expectedWidth, result.Width);
        Assert.Equal(expectedHeight, result.Height);
    }

    private static double Convert(
        System.Windows.Data.IValueConverter converter,
        double width,
        object? parameter,
        CultureInfo culture)
        => System.Convert.ToDouble(
            converter.Convert(width, typeof(double), parameter!, culture),
            culture);

    private static void AssertFiniteRange(double value, double minimum, double maximum)
    {
        Assert.True(double.IsFinite(value));
        Assert.InRange(value, minimum, maximum);
    }

    private static string? GetXamlName(XElement element)
        => element.Attributes().FirstOrDefault(attribute => attribute.Name.LocalName == "Name")?.Value;

    private static XElement FindNamedElement(XDocument document, string name)
        => document.Descendants().Single(element => GetXamlName(element) == name);

    private static void AssertGroupedAlphabetGrid(XElement listView)
    {
        Assert.Contains("FilteredFlat", listView.Attribute("ItemsSource")?.Value, StringComparison.Ordinal);
        Assert.Equal("Pixel", listView.Attributes().Single(attribute =>
            attribute.Name.LocalName == "VirtualizingPanel.ScrollUnit").Value);
        Assert.DoesNotContain(
            listView.Elements(),
            element => element.Name.LocalName == "ListView.GroupStyle");
        XElement templateSelectorProperty = listView.Elements().Single(element =>
            element.Name.LocalName == "ListView.ItemTemplateSelector");
        Assert.Contains(
            templateSelectorProperty.Elements(),
            element => element.Name.LocalName == "LibraryItemTemplateSelector");
        Assert.DoesNotContain(
            listView.Elements(),
            element => element.Name.LocalName == "ListView.ItemTemplate");
        Assert.Contains(
            listView.Descendants(),
            element =>
                element.Name.LocalName == "TextBlock" &&
                element.Attribute("Text")?.Value == "{Binding Title}" &&
                element.Attribute("FontSize")?.Value == "20");
        Assert.Contains(
            listView.Elements()
                .Where(element => element.Name.LocalName == "ListView.ItemsPanel")
                .SelectMany(element => element.Descendants()),
            element =>
                element.Name.LocalName == "LibraryGridVirtualizingPanel" &&
                element.Attribute("ItemWidth")?.Value.Contains("LibraryGridItemSize", StringComparison.Ordinal) == true &&
                element.Attribute("CacheRows")?.Value == "2" &&
                element.Attribute("FullWidthMemberPath")?.Value == "IsHeader" &&
                element.Attribute("HeaderHeight")?.Value == "52");
        Assert.Equal(
            "True",
            listView.Attributes().Single(attribute =>
                attribute.Name.LocalName == "LibraryGridKeyboardBehavior.IsEnabled").Value);

        XElement itemStyle = listView.Elements()
            .Single(element => element.Name.LocalName == "ListView.ItemContainerStyle")
            .Elements()
            .Single(element => element.Name.LocalName == "Style");
        Assert.Equal(
            "0",
            itemStyle.Elements().Single(element =>
                element.Name.LocalName == "Setter" &&
                element.Attribute("Property")?.Value == "Padding").Attribute("Value")?.Value);
        Assert.Equal(
            "0",
            itemStyle.Elements().Single(element =>
                element.Name.LocalName == "Setter" &&
                element.Attribute("Property")?.Value == "Margin").Attribute("Value")?.Value);
    }

    [Theory]
    [InlineData(-100.0, 5)]
    [InlineData(0.0, 5)]
    [InlineData(400.0, 1)]
    [InlineData(539.9, 1)]
    [InlineData(540.0, 2)]
    [InlineData(799.9, 2)]
    [InlineData(800.0, 3)]
    [InlineData(1099.9, 3)]
    [InlineData(1100.0, 5)]
    [InlineData(1920.0, 5)]
    public void ResponsiveLayoutMetrics_ResolveGridColumns_ReturnsExpectedColumnCounts(double width, int expectedColumns)
    {
        int actual = ResponsiveLayoutMetrics.ResolveGridColumns(width);
        Assert.Equal(expectedColumns, actual);

        var converter = new FluentFlyoutWPF.Helpers.Converters.ResponsiveColumnsConverter();
        int converted = (int)converter.Convert(width, typeof(int), null!, CultureInfo.InvariantCulture);
        Assert.Equal(expectedColumns, converted);
    }

    [Theory]
    [InlineData(-1.0, true)]
    [InlineData(0.0, true)]
    [InlineData(767.9, true)]
    [InlineData(768.0, false)]
    [InlineData(1200.0, false)]
    public void ResponsiveLayoutMetrics_IsCompactLayout_MatchesBreakpointThreshold(double width, bool expectedCompact)
    {
        Assert.Equal(expectedCompact, ResponsiveLayoutMetrics.IsCompactLayout(width));
        Assert.Equal(expectedCompact, FluentFlyoutWPF.Services.PageBackdropPositionService.IsCompactLayout(width));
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
