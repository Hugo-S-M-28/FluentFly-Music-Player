using FluentFlyoutWPF.Models;
using System;
using System.Collections.Generic;
using System.Threading.Tasks;
using System.Windows.Media.Imaging;

namespace FluentFlyoutWPF.Contracts;

#region Library Service Contract

public interface ILibraryService
{
    #region Collection Properties

    IReadOnlyList<TrackModel> Tracks { get; }
    IReadOnlyList<LibraryAlbum> Albums { get; }
    IReadOnlyList<LibraryArtist> Artists { get; }

    #endregion

    #region Library Update Events

    event EventHandler<TrackModel>? TrackMetadataUpdated;
    event EventHandler<TrackModel>? TrackLyricsUpdated;
    event EventHandler<TrackModel>? TrackPlayCountUpdated;

    #endregion

    #region Lifecycle & Scan Operations

    Task InitializeAsync();
    Task ScanLibraryAsync();
    void CleanAndRefreshLibrary() { }

    #endregion

    #region Track Metadata & Playback Mutation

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

    BitmapImage? GetAlbumArt(
        TrackModel? track,
        int decodeWidth = 0);

    Task<bool> UpdateTrackLyricsAsync(
        TrackModel track,
        string lyrics) => Task.FromResult(false);

    Task<bool> RemoveTrackAsync(
        TrackModel track) => Task.FromResult(false);

    #endregion
}

#endregion
