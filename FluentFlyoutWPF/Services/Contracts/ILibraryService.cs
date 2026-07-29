using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Contracts;

public interface ILibraryService
{
    IReadOnlyList<TrackModel> Tracks { get; }
    IReadOnlyList<LibraryAlbum> Albums { get; }
    IReadOnlyList<LibraryArtist> Artists { get; }
    event EventHandler<TrackModel>? TrackMetadataUpdated;
    Task InitializeAsync();
    Task ScanLibraryAsync();
    void CleanAndRefreshLibrary() { }
    Task<bool> UpdateTrackMetadataAsync(
        TrackModel track,
        string title,
        string artist,
        string collaborators,
        string album,
        string genre,
        int trackNumber = 0,
        string? albumArtPath = null) => Task.FromResult(false);
    Task<bool> UpdateTrackLyricsAsync(TrackModel track, string lyrics) =>
        Task.FromResult(false);
    System.Windows.Media.Imaging.BitmapImage? GetAlbumArt(TrackModel track, int size);
}
