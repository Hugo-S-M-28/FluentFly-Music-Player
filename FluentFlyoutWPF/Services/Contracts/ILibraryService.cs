using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Contracts;

public interface ILibraryService
{
    IReadOnlyList<TrackModel> Tracks { get; }
    IReadOnlyList<LibraryAlbum> Albums { get; }
    IReadOnlyList<LibraryArtist> Artists { get; }
    event EventHandler<TrackModel>? TrackMetadataUpdated;
    event EventHandler<TrackModel>? TrackLyricsUpdated;
    event EventHandler<TrackModel>? TrackPlayCountUpdated;
    Task InitializeAsync();
    Task ScanLibraryAsync();
    void CleanAndRefreshLibrary() { }
    TrackModel ExtractMetadata(string filePath);
    void RecordPlayback(TrackModel track);
    Task<bool> UpdateTrackMetadataAsync(
        TrackModel track,
        string title,
        string artist,
        string collaborators,
        string album,
        string genre,
        int trackNumber = 0,
        string? albumArtPath = null) => Task.FromResult(false);
    BitmapImage? GetAlbumArt(TrackModel? track, int decodeWidth = 0);
    Task<bool> UpdateTrackLyricsAsync(TrackModel track, string lyrics) =>
        Task.FromResult(false);
}
