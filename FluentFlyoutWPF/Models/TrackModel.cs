using System;
using System.Collections.Generic;
using System.ComponentModel;
using CommunityToolkit.Mvvm.ComponentModel;

namespace FluentFlyoutWPF.Models;

#region Track Domain Model

public partial class TrackModel : ObservableObject
{
    #region Constants

    public const string UnknownArtist = "Unknown Artist";
    public const string UnknownAlbum = "Unknown Album";

    #endregion

    #region Fields

    private string? _searchIndex;

    #endregion

    #region Properties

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

    public string FullArtistDisplay
    {
        get
        {
            bool hasCollaborators = !string.IsNullOrWhiteSpace(Collaborators);
            bool hasValidArtist = !string.IsNullOrWhiteSpace(Artist) &&
                                  !string.Equals(Artist, UnknownArtist, StringComparison.OrdinalIgnoreCase);

            if (hasCollaborators && hasValidArtist)
            {
                return $"{Artist} (feat. {Collaborators})";
            }

            if (hasCollaborators)
            {
                return Collaborators;
            }

            return Artist;
        }
    }

    public IEnumerable<string> GetAllArtists()
    {
        var result = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

        if (!string.IsNullOrWhiteSpace(Artist) &&
            !string.Equals(Artist, UnknownArtist, StringComparison.OrdinalIgnoreCase))
        {
            result.Add(Artist.Trim());
        }

        if (!string.IsNullOrWhiteSpace(Collaborators))
        {
            var parts = Collaborators.Split(
                new[] { ';', ',' },
                StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries);

            foreach (var part in parts)
            {
                if (!string.IsNullOrWhiteSpace(part) &&
                    !string.Equals(part, UnknownArtist, StringComparison.OrdinalIgnoreCase))
                {
                    result.Add(part);
                }
            }
        }

        if (result.Count == 0)
        {
            result.Add(UnknownArtist);
        }

        return result;
    }

    public string SearchIndex =>
        _searchIndex ??= BuildSearchIndex();

    #endregion

    #region Constructors

    public TrackModel()
    {
        artist = UnknownArtist;
        album = UnknownAlbum;
    }

    #endregion

    #region Search

    private string BuildSearchIndex()
    {
        return string.Join(
            '\n',
            [Title, Artist, Collaborators, Album])
            .ToLowerInvariant();
    }

    public void RefreshSearchIndex()
    {
        _searchIndex = null;
    }

    #endregion

    #region Property Change Hooks

    partial void OnTitleChanged(string value) =>
        RefreshSearchIndex();

    partial void OnArtistChanged(string value) =>
        RefreshSearchIndex();

    partial void OnCollaboratorsChanged(string value) =>
        RefreshSearchIndex();

    partial void OnAlbumChanged(string value) =>
        RefreshSearchIndex();

    #endregion
}

#endregion

#region Library Aggregate Base & Metric Aggregator

public abstract partial class LibraryAggregate : ObservableObject, IDisposable
{
    #region Fields

    private List<TrackModel> _songs = new();

    #endregion

    #region Properties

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

    #endregion

    #region Song Tracking

    private void SubscribeToSongs(
        IEnumerable<TrackModel> songs)
    {
        foreach (TrackModel song in songs)
        {
            song.PropertyChanged += SongOnPropertyChanged;
        }
    }

    private void UnsubscribeFromSongs(
        IEnumerable<TrackModel> songs)
    {
        foreach (TrackModel song in songs)
        {
            song.PropertyChanged -= SongOnPropertyChanged;
        }
    }

    private void SongOnPropertyChanged(
        object? sender,
        PropertyChangedEventArgs e)
    {
        if (e.PropertyName is
            nameof(TrackModel.Duration) or
            nameof(TrackModel.PlayCount))
        {
            RecalculateTotals();
        }
    }

    #endregion

    #region Metric Aggregation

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

    #endregion

    #region Disposal

    public virtual void Dispose()
    {
        UnsubscribeFromSongs(_songs);
        _songs.Clear();
    }

    #endregion
}

#endregion

#region Library Artist Group Model

public partial class LibraryArtist : LibraryAggregate
{
    #region Fields

    private string? _searchIndex;

    #endregion

    #region Properties

    [ObservableProperty]
    private string name;

    [ObservableProperty]
    private string? artPath;

    [ObservableProperty]
    private bool hasLyrics;

    public string SearchIndex =>
        _searchIndex ??= Name.ToLowerInvariant();

    #endregion

    #region Constructors

    public LibraryArtist()
    {
        name = TrackModel.UnknownArtist;
    }

    #endregion

    #region Search

    public void RefreshSearchIndex()
    {
        _searchIndex = null;
    }

    #endregion

    #region Property Change Hooks

    partial void OnNameChanged(string value) =>
        RefreshSearchIndex();

    #endregion
}

#endregion

#region Library Album Group Model

public partial class LibraryAlbum : LibraryAggregate
{
    #region Fields

    private string? _searchIndex;

    #endregion

    #region Properties

    [ObservableProperty]
    private string title;

    [ObservableProperty]
    private string artist;

    [ObservableProperty]
    private string? artPath;

    [ObservableProperty]
    private bool hasLyrics;

    public string SearchIndex =>
        _searchIndex ??= $"{Title}\n{Artist}".ToLowerInvariant();

    #endregion

    #region Constructors

    public LibraryAlbum()
    {
        title = TrackModel.UnknownAlbum;
        artist = TrackModel.UnknownArtist;
    }

    #endregion

    #region Search

    public void RefreshSearchIndex()
    {
        _searchIndex = null;
    }

    #endregion

    #region Property Change Hooks

    partial void OnTitleChanged(string value) =>
        RefreshSearchIndex();

    partial void OnArtistChanged(string value) =>
        RefreshSearchIndex();

    #endregion
}

#endregion
