using System.ComponentModel;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.Models;
using Xunit;

namespace FluentFlyout.Tests;

public class LibraryPageSortingTests
{
    [Theory]
    [InlineData("Artist")]
    [InlineData("Album")]
    [InlineData("Duration")]
    [InlineData("PlayCount")]
    public void GroupedTrackSort_AlwaysAddsTitleAscendingAsSecondaryLayer(string primaryProperty)
    {
        var sortDescriptions = LibraryPageViewModel.BuildTrackSortDescriptions(
            primaryProperty,
            primaryAscending: false);

        Assert.Collection(
            sortDescriptions,
            primary =>
            {
                Assert.Equal(primaryProperty, primary.PropertyName);
                Assert.Equal(ListSortDirection.Descending, primary.Direction);
            },
            secondary =>
            {
                Assert.Equal("Title", secondary.PropertyName);
                Assert.Equal(ListSortDirection.Ascending, secondary.Direction);
            });
    }

    [Fact]
    public void FlatTrackSort_DoesNotAddRedundantSecondaryLayer()
    {
        var sortDescriptions = LibraryPageViewModel.BuildTrackSortDescriptions(
            "Title",
            primaryAscending: true);

        var sort = Assert.Single(sortDescriptions);
        Assert.Equal("Title", sort.PropertyName);
        Assert.Equal(ListSortDirection.Ascending, sort.Direction);
    }

    [Theory]
    [InlineData(0, "Title", true)]
    [InlineData(0, "PlayCount", true)]
    [InlineData(1, "Artist", true)]
    [InlineData(1, "Duration", true)]
    [InlineData(2, "Title", true)]
    [InlineData(2, "Artist", false)]
    [InlineData(2, "PlayCount", true)]
    public void SortOptions_AreLimitedToTheActiveLibrarySection(
        int tabIndex,
        string propertyName,
        bool expected)
    {
        Assert.Equal(
            expected,
            LibraryPageViewModel.IsSortPropertyAvailable(propertyName, tabIndex));
    }

    [Theory]
    [InlineData("Title", true)]
    [InlineData("Artist", true)]
    [InlineData("Album", true)]
    [InlineData("Duration", false)]
    [InlineData("PlayCount", false)]
    public void AlphabetIndex_IsOnlyUsedForTextualSorts(string propertyName, bool expected)
    {
        Assert.Equal(expected, LibraryPageViewModel.UsesAlphabeticalGrouping(propertyName));
    }

    [Fact]
    public void AlbumAndArtist_AggregateDurationAndPlayCountFromTheirSongs()
    {
        var firstTrack = new TrackModel { Duration = TimeSpan.FromMinutes(3), PlayCount = 4 };
        var secondTrack = new TrackModel { Duration = TimeSpan.FromSeconds(45), PlayCount = 7 };

        var album = new LibraryAlbum { Songs = [firstTrack, secondTrack] };
        var artist = new LibraryArtist { Songs = [firstTrack, secondTrack] };

        Assert.Equal(TimeSpan.FromMinutes(3.75), album.Duration);
        Assert.Equal(11, album.PlayCount);
        Assert.Equal(album.Duration, artist.Duration);
        Assert.Equal(album.PlayCount, artist.PlayCount);
    }

    [Fact]
    public void AlbumAndArtist_NotifyWhenAChildPlayCountChanges()
    {
        var track = new TrackModel { PlayCount = 2 };
        using var album = new LibraryAlbum { Songs = [track] };
        using var artist = new LibraryArtist { Songs = [track] };
        var albumNotifications = new List<string?>();
        var artistNotifications = new List<string?>();
        album.PropertyChanged += (_, args) => albumNotifications.Add(args.PropertyName);
        artist.PropertyChanged += (_, args) => artistNotifications.Add(args.PropertyName);

        track.PlayCount++;

        Assert.Equal(3, album.PlayCount);
        Assert.Equal(3, artist.PlayCount);
        Assert.Contains(nameof(LibraryAlbum.PlayCount), albumNotifications);
        Assert.Contains(nameof(LibraryArtist.PlayCount), artistNotifications);
    }

    [Theory]
    [InlineData(0, "Lib_NoSongsForLetterFormat")]
    [InlineData(1, "Lib_NoAlbumsForLetterFormat")]
    [InlineData(2, "Lib_NoArtistsForLetterFormat")]
    public void EmptyAlphabetNotification_UsesTheActiveLibrarySection(
        int tabIndex,
        string expectedResourceKey)
    {
        Assert.Equal(
            expectedResourceKey,
            LibraryPageModel.GetEmptyAlphabetMessageKey(tabIndex));
    }

    [Theory]
    [InlineData("...And Justice for All", "#")]
    [InlineData("72 Seasons", "#")]
    [InlineData("Aerosmith", "A")]
    [InlineData("  álbum", "A")]
    [InlineData("Éxitos", "E")]
    [InlineData("Ñandú", "N")]
    public void AlphabetGroup_NormalizesSymbolsWhitespaceAndDiacritics(
        string value,
        string expectedGroup)
    {
        Assert.Equal(
            expectedGroup,
            LibraryPageModel.GetAlphabetGroupName(value));
    }

    [Theory]
    [InlineData("Arcane", "Mike Shinoda; Emily Armstrong", "Arcane (feat. Mike Shinoda; Emily Armstrong)")]
    [InlineData("Arcane", "", "Arcane")]
    [InlineData("Arcane", null, "Arcane")]
    [InlineData("", "Mike Shinoda; Emily Armstrong", "Mike Shinoda; Emily Armstrong")]
    [InlineData("Unknown Artist", "Mike Shinoda", "Mike Shinoda")]
    [InlineData("Unknown Artist", "", "Unknown Artist")]
    public void TrackModel_FullArtistDisplay_FormatsCorrectly(
        string? artist,
        string? collaborators,
        string expected)
    {
        var track = new TrackModel
        {
            Artist = artist ?? string.Empty,
            Collaborators = collaborators ?? string.Empty
        };

        Assert.Equal(expected, track.FullArtistDisplay);
    }

    [Fact]
    public void TrackModel_GetAllArtists_ExtractsAllUniquePerformers()
    {
        var track = new TrackModel
        {
            Artist = "Arcane",
            Collaborators = "Mike Shinoda; Emily Armstrong; Arcane"
        };

        var artists = track.GetAllArtists().ToArray();

        Assert.Equal(3, artists.Length);
        Assert.Contains("Arcane", artists);
        Assert.Contains("Mike Shinoda", artists);
        Assert.Contains("Emily Armstrong", artists);
    }

    [Fact]
    public void TrackModel_SearchIndex_IncludesCollaborators()
    {
        var track = new TrackModel
        {
            Title = "Heavy Is The Crown",
            Artist = "Arcane",
            Collaborators = "Mike Shinoda; Emily Armstrong",
            Album = "Arcane Season 2"
        };

        Assert.Contains("mike shinoda", track.SearchIndex);
        Assert.Contains("emily armstrong", track.SearchIndex);
        Assert.Contains("arcane", track.SearchIndex);
        Assert.Contains("heavy is the crown", track.SearchIndex);
    }
}
