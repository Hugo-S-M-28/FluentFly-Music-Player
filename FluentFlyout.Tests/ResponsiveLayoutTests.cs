using System.Globalization;
using System.Windows;
using System.Xml.Linq;
using FluentFlyoutWPF.Classes.Utils;
using FluentFlyoutWPF.Models;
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
        var externalHome = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "Pages",
            "ExternalHomePage.xaml"));
        var settingsWindow = XDocument.Load(Path.Combine(
            projectDirectory,
            "Views",
            "SettingsWindow.xaml"));

        Assert.Null(library.Root?.Attribute("SizeChanged"));
        Assert.Null(library.Root?.Attribute("Loaded"));
        Assert.Equal(
            "{Binding InitializeViewCommand}",
            library.Root?.Attribute("{clr-namespace:FluentFlyoutWPF.Classes.Behaviors}FrameworkElementCommandBehavior.LoadedCommand")?.Value);
        Assert.Equal(
            "{Binding UpdateLayoutCommand}",
            library.Root?.Attribute("{clr-namespace:FluentFlyoutWPF.Classes.Behaviors}FrameworkElementCommandBehavior.ActualWidthChangedCommand")?.Value);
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
        Assert.Contains(
            externalHome.Descendants(),
            element =>
                element.Name.LocalName == "ScrollViewer" &&
                element.Attribute("VerticalScrollBarVisibility")?.Value == "Auto" &&
                element.Attribute("HorizontalScrollBarVisibility")?.Value == "Disabled");
        Assert.Null(settingsWindow.Root?.Attribute("MinWidth"));
        Assert.Null(settingsWindow.Root?.Attribute("MinHeight"));

        string settingsCodeBehind = File.ReadAllText(Path.Combine(
            projectDirectory,
            "Views",
            "SettingsWindow.xaml.cs"));
        Assert.Contains("WindowModel.CalculateInitialBounds", settingsCodeBehind, StringComparison.Ordinal);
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

        XElement alphabet = FindNamedElement(library, "AlphabetIndex");
        XElement alphabetNotification = FindNamedElement(library, "AlphabetNotification");
        XElement albums = FindNamedElement(library, "AlbumsListView");
        XElement artists = FindNamedElement(library, "ArtistsListView");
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
        double sidePanelWidth = ResponsiveSidePanelWidthConverter.GetWidth(width);

        AssertFiniteRange(contentWidth, 0, width);
        AssertFiniteRange(bannerWidth, 0, width);
        AssertFiniteRange(searchWidth, 0, available);
        AssertFiniteRange(inlineWidth, 0, available);
        AssertFiniteRange(sidePanelWidth, 0, available);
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
        Assert.Equal(
            "True",
            listView.Attributes()
                .Single(attribute =>
                    attribute.Name.LocalName ==
                    "VirtualizingPanel.IsVirtualizingWhenGrouping")
                .Value);
        Assert.Contains(
            listView.Descendants(),
            element =>
                element.Name.LocalName == "TextBlock" &&
                element.Attribute("Text")?.Value == "{Binding Name}" &&
                element.Attribute("FontSize")?.Value == "20");
        Assert.Contains(
            listView.Elements()
                .Where(element => element.Name.LocalName == "ListView.GroupStyle")
                .SelectMany(element => element.Descendants()),
            element =>
                element.Name.LocalName == "VirtualizingStackPanel" &&
                element.Attribute("Orientation")?.Value == "Vertical");
        Assert.Contains(
            listView.Descendants()
                .Where(element => element.Name.LocalName == "GroupStyle.ContainerStyle")
                .SelectMany(element => element.Descendants()),
            element =>
                element.Name.LocalName == "StackPanel" &&
                element.Attribute("Orientation")?.Value == "Vertical" &&
                element.Attribute("HorizontalAlignment")?.Value == "Stretch");
        Assert.Contains(
            listView.Descendants()
                .Where(element => element.Name.LocalName == "GroupStyle.ContainerStyle")
                .SelectMany(element => element.Descendants()),
            element =>
                element.Name.LocalName == "ContentPresenter" &&
                element.Attribute("Content")?.Value == "{TemplateBinding Content}" &&
                element.Attribute("ContentTemplate")?.Value ==
                    "{TemplateBinding ContentTemplate}");
        Assert.DoesNotContain(
            listView.Descendants(),
            element =>
                element.Name.LocalName == "ContentPresenter" &&
                element.Attribute("ContentSource")?.Value == "Header");
        Assert.Contains(
            listView.Elements()
                .Where(element => element.Name.LocalName == "ListView.ItemsPanel")
                .SelectMany(element => element.Descendants()),
            element =>
                element.Name.LocalName == "WrapPanel" &&
                element.Attribute("Orientation")?.Value == "Horizontal");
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
