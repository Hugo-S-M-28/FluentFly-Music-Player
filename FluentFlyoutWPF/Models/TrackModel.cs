using System;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FluentFlyoutWPF.Models;

public partial class TrackModel : ObservableObject
{
    private string _searchIndex = string.Empty;
    public const string UnknownArtist = "Unknown Artist";
    public const string UnknownAlbum = "Unknown Album";

    [ObservableProperty]
    private string title = string.Empty;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FullArtistDisplay))]
    private string artist;

    [ObservableProperty]
    [NotifyPropertyChangedFor(nameof(FullArtistDisplay))]
    private string collaborators = string.Empty;

    [ObservableProperty]
    private string album;

    [ObservableProperty]
    private TimeSpan duration;

    [ObservableProperty]
    private string filePath = string.Empty;

    [ObservableProperty]
    private string? albumArtPath;

    [ObservableProperty]
    private int trackNumber;

    [ObservableProperty]
    private string genre = string.Empty;

    [ObservableProperty]
    private string coverUrl = string.Empty;

    [ObservableProperty]
    private bool hasLyrics;

    [ObservableProperty]
    private int playCount;

    [ObservableProperty]
    private long fileModifiedUtcTicks;

    /// <summary>
    /// 1-based display position in the playback queue, set by PlaylistControlViewModel.SyncQueue().
    /// Bound directly in PlaylistControl to avoid WPF container-level index bugs
    /// (AlternationIndex / IndexFromContainer fail under VirtualizationMode=Recycling).
    /// </summary>
    [ObservableProperty]
    private int displayIndex;


    public TrackModel()
    {
        artist = UnknownArtist;
        album = UnknownAlbum;
        RefreshSearchIndex();
    }

    public string FullArtistDisplay => string.IsNullOrWhiteSpace(Collaborators) ? Artist : $"{Artist} (feat. {Collaborators})";

    public string SearchIndex => _searchIndex;

    public void RefreshSearchIndex()
    {
        _searchIndex = string.Join('\n', [Title, Artist, Collaborators, Album])
            .ToLowerInvariant();
    }

    partial void OnTitleChanged(string value) => RefreshSearchIndex();
    partial void OnArtistChanged(string value) => RefreshSearchIndex();
    partial void OnCollaboratorsChanged(string value) => RefreshSearchIndex();
    partial void OnAlbumChanged(string value) => RefreshSearchIndex();

}

public partial class LibraryArtist : ObservableObject
{
    private string _searchIndex = string.Empty;
    [ObservableProperty]
    private string name;

    public System.Collections.Generic.List<TrackModel> Songs { get; set; } = new();

    public TimeSpan Duration => TimeSpan.FromTicks(Songs.Sum(song => song.Duration.Ticks));

    public int PlayCount => Songs.Sum(song => song.PlayCount);

    [ObservableProperty]
    private string? artPath;

    [ObservableProperty]
    private bool hasLyrics;

    public LibraryArtist()
    {
        name = TrackModel.UnknownArtist;
        RefreshSearchIndex();
    }

    public string SearchIndex => _searchIndex;

    public void RefreshSearchIndex()
    {
        _searchIndex = Name.ToLowerInvariant();
    }

    partial void OnNameChanged(string value) => RefreshSearchIndex();

}

public partial class LibraryAlbum : ObservableObject
{
    private string _searchIndex = string.Empty;
    [ObservableProperty]
    private string title;

    [ObservableProperty]
    private string artist;

    public System.Collections.Generic.List<TrackModel> Songs { get; set; } = new();

    public TimeSpan Duration => TimeSpan.FromTicks(Songs.Sum(song => song.Duration.Ticks));

    public int PlayCount => Songs.Sum(song => song.PlayCount);

    [ObservableProperty]
    private string? artPath;

    [ObservableProperty]
    private bool hasLyrics;

    public LibraryAlbum()
    {
        title = TrackModel.UnknownAlbum;
        artist = TrackModel.UnknownArtist;
        RefreshSearchIndex();
    }

    public string SearchIndex => _searchIndex;

    public void RefreshSearchIndex()
    {
        _searchIndex = $"{Title}\n{Artist}".ToLowerInvariant();
    }

    partial void OnTitleChanged(string value) => RefreshSearchIndex();
    partial void OnArtistChanged(string value) => RefreshSearchIndex();

}
