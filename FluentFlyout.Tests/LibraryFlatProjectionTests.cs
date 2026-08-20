using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.Models.PagesModels;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class LibraryFlatProjectionTests
{
    [Fact]
    public void AlbumsProjection_FlattensTwoThousandItemsWithoutDuplicateHeaders()
    {
        LibraryAlbumProjectionSnapshot[] source = Enumerable.Range(0, 2_000)
            .Select(index =>
            {
                char letter = (char)('A' + (index % 26));
                var album = new LibraryAlbum
                {
                    Title = $"{letter} Album {index:D4}",
                    Artist = $"Artist {index % 50:D2}",
                    HasLyrics = index % 2 == 0
                };
                return new LibraryAlbumProjectionSnapshot(
                    album,
                    album.Title,
                    album.Artist,
                    album.SearchIndex,
                    album.Duration,
                    album.PlayCount,
                    album.HasLyrics);
            })
            .ToArray();

        List<LibraryItemEntry> result = LibraryPageViewModel.BuildFlatAlbumEntries(
            source,
            "Title",
            ascending: true,
            groupProperty: "Title",
            lyricsFilter: false,
            normalizedSearchText: string.Empty,
            CancellationToken.None);

        Assert.Equal(2_000, result.OfType<LibraryAlbumEntry>().Count());
        LibraryGroupHeaderEntry[] headers = result.OfType<LibraryGroupHeaderEntry>().ToArray();
        Assert.Equal(26, headers.Length);
        Assert.Equal(headers.Length, headers.Select(header => header.Title).Distinct().Count());
        Assert.IsType<LibraryGroupHeaderEntry>(result[0]);
        Assert.Equal("A", ((LibraryGroupHeaderEntry)result[0]).Title);
    }

    [Fact]
    public void ArtistsProjection_FiltersAndSortsTenThousandItems()
    {
        LibraryArtistProjectionSnapshot[] source = Enumerable.Range(0, 10_000)
            .Select(index =>
            {
                var artist = new LibraryArtist
                {
                    Name = $"Artist {index:D5}",
                    HasLyrics = index % 2 == 0
                };
                return new LibraryArtistProjectionSnapshot(
                    artist,
                    artist.Name,
                    artist.SearchIndex,
                    artist.Duration,
                    artist.PlayCount,
                    artist.HasLyrics);
            })
            .ToArray();

        List<LibraryItemEntry> result = LibraryPageViewModel.BuildFlatArtistEntries(
            source,
            "Name",
            ascending: false,
            groupProperty: null,
            lyricsFilter: true,
            normalizedSearchText: "artist 09",
            CancellationToken.None);

        LibraryArtistEntry[] artists = result.OfType<LibraryArtistEntry>().ToArray();
        Assert.Equal(500, artists.Length);
        Assert.Equal("Artist 09998", artists[0].Artist.Name);
        Assert.Equal("Artist 09000", artists[^1].Artist.Name);
        Assert.All(artists, entry => Assert.True(entry.Artist.HasLyrics));
    }

    [Fact]
    public void Projection_ObservesCancellationBeforePublishingResults()
    {
        using var cancellation = new CancellationTokenSource();
        cancellation.Cancel();
        var album = new LibraryAlbum { Title = "A" };
        LibraryAlbumProjectionSnapshot[] source =
        [
            new(album, album.Title, album.Artist, album.SearchIndex, TimeSpan.Zero, 0, false)
        ];

        Assert.Throws<OperationCanceledException>(() =>
            LibraryPageViewModel.BuildFlatAlbumEntries(
                source,
                "Title",
                ascending: true,
                groupProperty: "Title",
                lyricsFilter: false,
                normalizedSearchText: string.Empty,
                cancellation.Token));
    }

    [Fact]
    public void MostPlayedProjection_UsesTitleAsAStableTieBreaker()
    {
        LibraryAlbumProjectionSnapshot[] albums = [
            CreateAlbumSnapshot("Zulu", 12),
            CreateAlbumSnapshot("Alpha", 12),
            CreateAlbumSnapshot("Middle", 3)
        ];

        LibraryAlbumEntry[] result = LibraryPageViewModel.BuildFlatAlbumEntries(
                albums,
                "PlayCount",
                ascending: false,
                groupProperty: null,
                lyricsFilter: false,
                normalizedSearchText: string.Empty,
                CancellationToken.None)
            .OfType<LibraryAlbumEntry>()
            .ToArray();

        Assert.Equal(["Alpha", "Zulu", "Middle"], result.Select(item => item.Album.Title));
    }

    private static LibraryAlbumProjectionSnapshot CreateAlbumSnapshot(string title, int playCount)
    {
        var album = new LibraryAlbum
        {
            Title = title,
            Songs = [new TrackModel { PlayCount = playCount }]
        };
        return new LibraryAlbumProjectionSnapshot(
            album,
            album.Title,
            album.Artist,
            album.SearchIndex,
            album.Duration,
            album.PlayCount,
            album.HasLyrics);
    }
}
