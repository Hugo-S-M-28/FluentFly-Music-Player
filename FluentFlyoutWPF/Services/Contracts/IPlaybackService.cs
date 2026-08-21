using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.Threading.Tasks;

namespace FluentFlyoutWPF.Contracts;

#region Playback Service Contract

public interface IPlaybackService : INotifyPropertyChanged
{
    #region Playback Events

    event EventHandler? QueueChanged;
    event EventHandler? TrackChanged;
    event EventHandler<UpcomingTrackEventArgs>? UpcomingTrackDue;
    event EventHandler<string>? PlaybackError;

    #endregion

    #region Queue State & Properties

    IReadOnlyList<TrackModel> CurrentQueue { get; }
    TrackModel? CurrentTrack { get; }
    int CurrentQueueIndex { get; }
    bool CanUndo { get; }
    QueueUndoActionKind UndoActionKind { get; }
    bool IsShuffleEnabled { get; set; }

    #endregion

    #region Playback State & Transport Properties

    bool IsPlaying { get; set; }
    TimeSpan CurrentPosition { get; set; }
    TimeSpan TotalDuration { get; }
    float Volume { get; set; }
    RepeatMode RepeatMode { get; set; }
    bool CanGoNext { get; }
    bool CanGoPrevious { get; }

    #endregion

    #region Lyrics State

    LyricLine? CurrentLyricLine { get; }
    int CurrentLyricIndex { get; }
    List<LyricLine> CurrentLyrics { get; }

    #endregion

    #region Queue Operations

    void AddToQueue(TrackModel track);
    void ClearQueuePreservingCurrent();
    Task ImportQueueAsync(string filePath);
    void ExportQueue(string filePath);
    void MoveTrack(int oldIndex, int newIndex);
    void MoveTracks(IReadOnlyList<int> oldIndices, int newIndex);
    void Play(TrackModel track);
    void PlayAtIndex(int index);

    /// <summary>
    /// Starts playback from an ordered, read-only queue snapshot.
    /// </summary>
    void PlayQueue(IReadOnlyList<TrackModel> tracks, int startIndex);
    void RemoveFromQueue(TrackModel track);
    void Undo();

    #endregion

    #region Transport Control Operations

    void Play();
    void Pause();
    void Stop();
    bool PlayNext();
    bool PlayPrevious();
    void TogglePlayPause();
    void Seek(TimeSpan position);

    #endregion
}

#endregion
