using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Linq;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FluentFlyoutWPF.Models;

public partial class TrackModel : ObservableObject
{
    private string? _searchIndex;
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
    }

    public string FullArtistDisplay => string.IsNullOrWhiteSpace(Collaborators) ? Artist : $"{Artist} (feat. {Collaborators})";

    public string SearchIndex => _searchIndex ??= BuildSearchIndex();

    private string BuildSearchIndex()
    {
        return string.Join('\n', [Title, Artist, Collaborators, Album]).ToLowerInvariant();
    }

    public void RefreshSearchIndex()
    {
        _searchIndex = null;
    }

    partial void OnTitleChanged(string value) => RefreshSearchIndex();
    partial void OnArtistChanged(string value) => RefreshSearchIndex();
    partial void OnCollaboratorsChanged(string value) => RefreshSearchIndex();
    partial void OnAlbumChanged(string value) => RefreshSearchIndex();

}

public abstract partial class LibraryAggregate : ObservableObject, IDisposable
{
    private List<TrackModel> _songs = new();

    public List<TrackModel> Songs
    {
        get => _songs;
        set
        {
            value ??= new List<TrackModel>();
            if (ReferenceEquals(_songs, value))
            {
                return;
            }

            UnsubscribeFromSongs(_songs);
            _songs = value;
            SubscribeToSongs(_songs);
            OnPropertyChanged(nameof(Songs));
            RecalculateTotals();
        }
    }

    [ObservableProperty]
    private TimeSpan duration;

    [ObservableProperty]
    private int playCount;

    private void SubscribeToSongs(IEnumerable<TrackModel> songs)
    {
        foreach (var song in songs)
        {
            song.PropertyChanged += SongOnPropertyChanged;
        }
    }

    private void UnsubscribeFromSongs(IEnumerable<TrackModel> songs)
    {
        foreach (var song in songs)
        {
            song.PropertyChanged -= SongOnPropertyChanged;
        }
    }

    private void SongOnPropertyChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName is nameof(TrackModel.Duration) or nameof(TrackModel.PlayCount))
        {
            RecalculateTotals();
        }
    }

    private void RecalculateTotals()
    {
        TimeSpan totalDuration = TimeSpan.Zero;
        int totalPlayCount = 0;

        for (int i = 0; i < _songs.Count; i++)
        {
            TrackModel song = _songs[i];
            totalDuration += song.Duration;
            totalPlayCount += song.PlayCount;
        }

        Duration = totalDuration;
        PlayCount = totalPlayCount;
    }

    public virtual void Dispose()
    {
        UnsubscribeFromSongs(_songs);
        _songs.Clear();
    }
}

public partial class LibraryArtist : LibraryAggregate
{
    private string? _searchIndex;
    [ObservableProperty]
    private string name;

    [ObservableProperty]
    private string? artPath;

    [ObservableProperty]
    private bool hasLyrics;

    public LibraryArtist()
    {
        name = TrackModel.UnknownArtist;
    }

    public string SearchIndex => _searchIndex ??= Name.ToLowerInvariant();

    public void RefreshSearchIndex()
    {
        _searchIndex = null;
    }

    partial void OnNameChanged(string value) => RefreshSearchIndex();

}

public partial class LibraryAlbum : LibraryAggregate
{
    private string? _searchIndex;
    [ObservableProperty]
    private string title;

    [ObservableProperty]
    private string artist;

    [ObservableProperty]
    private string? artPath;

    [ObservableProperty]
    private bool hasLyrics;

    public LibraryAlbum()
    {
        title = TrackModel.UnknownAlbum;
        artist = TrackModel.UnknownArtist;
    }

    public string SearchIndex => _searchIndex ??= $"{Title}\n{Artist}".ToLowerInvariant();

    public void RefreshSearchIndex()
    {
        _searchIndex = null;
    }

    partial void OnTitleChanged(string value) => RefreshSearchIndex();
    partial void OnArtistChanged(string value) => RefreshSearchIndex();

}
