using FluentFlyoutWPF.Classes;
using FluentFlyoutWPF.Models;

namespace FluentFlyoutWPF.Services;

public sealed class LibraryService : ILibraryService
{
    private readonly LibraryManager _manager;

    public LibraryService(LibraryManager manager)
    {
        _manager = manager;
    }

    private LibraryManager Manager => _manager;
    public IReadOnlyList<TrackModel> Tracks => Manager.Tracks;
    public IReadOnlyList<LibraryAlbum> Albums => Manager.Albums;
    public IReadOnlyList<LibraryArtist> Artists => Manager.Artists;

    public event EventHandler<TrackModel>? TrackMetadataUpdated
    {
        add => Manager.TrackMetadataUpdated += value;
        remove => Manager.TrackMetadataUpdated -= value;
    }

    public Task InitializeAsync()
    {
        return Manager.InitializeAsync();
    }

    public Task ScanLibraryAsync()
    {
        return Manager.ScanLibraryAsync();
    }

    public void CleanAndRefreshLibrary()
    {
        Manager.CleanAndRefreshLibrary();
    }

    public Task<bool> UpdateTrackMetadataAsync(
        TrackModel track,
        string title,
        string artist,
        string collaborators,
        string album,
        string genre,
        int trackNumber = 0,
        string? albumArtPath = null) =>
        Manager.UpdateTrackMetadataAsync(
            track,
            title,
            artist,
            collaborators,
            album,
            genre,
            trackNumber,
            albumArtPath);

    public Task<bool> UpdateTrackLyricsAsync(TrackModel track, string lyrics) =>
        Manager.UpdateTrackLyricsAsync(track, lyrics);

    public System.Windows.Media.Imaging.BitmapImage? GetAlbumArt(TrackModel track, int size)
    {
        return Manager.GetAlbumArt(track, size);
    }
}
