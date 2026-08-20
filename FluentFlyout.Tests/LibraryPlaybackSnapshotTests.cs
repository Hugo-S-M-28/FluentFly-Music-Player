using FluentFlyoutWPF.Models;
using FluentFlyoutWPF.ViewModels.PagesViewsModels;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class LibraryPlaybackSnapshotTests
{
    [Fact]
    public void Create_PreservesVisibleOrderAndIndexesByReference()
    {
        var first = Track("First", "first.mp3");
        var second = Track("Second", "second.mp3");
        var third = Track("Third", "third.mp3");

        LibraryPlaybackSnapshot snapshot = LibraryPlaybackSnapshot.Create(
            [third, first, second]);

        Assert.Equal([third, first, second], snapshot.Tracks);
        Assert.True(snapshot.TryGetIndex(first, out int firstIndex));
        Assert.Equal(1, firstIndex);
        Assert.True(snapshot.TryGetIndex(third, out int thirdIndex));
        Assert.Equal(0, thirdIndex);
    }

    [Fact]
    public void TryGetIndex_FallsBackToFilePathWithoutRebuildingSnapshot()
    {
        var visibleTrack = Track("Visible", "same.mp3");
        var equivalentTrack = Track("Equivalent", "same.mp3");
        LibraryPlaybackSnapshot snapshot = LibraryPlaybackSnapshot.Create([visibleTrack]);

        Assert.True(snapshot.TryGetIndex(equivalentTrack, out int index));
        Assert.Equal(0, index);
        Assert.Same(visibleTrack, snapshot.Tracks[index]);
    }

    [Fact]
    public void Lookup_DoesNotReenumerateTheVisibleView()
    {
        int enumerationCount = 0;
        var first = Track("First", "first.mp3");
        var second = Track("Second", "second.mp3");

        IEnumerable<TrackModel> VisibleTracks()
        {
            enumerationCount++;
            yield return first;
            yield return second;
        }

        LibraryPlaybackSnapshot snapshot = LibraryPlaybackSnapshot.Create(VisibleTracks());
        Assert.Equal(1, enumerationCount);

        Assert.True(snapshot.TryGetIndex(second, out int index));
        Assert.Equal(1, index);
        Assert.Equal(1, enumerationCount);
    }

    [Fact]
    public void EmptySnapshot_HasNoPlayableIndex()
    {
        Assert.Empty(LibraryPlaybackSnapshot.Empty.Tracks);
        Assert.False(
            LibraryPlaybackSnapshot.Empty.TryGetIndex(
                Track("Missing", "missing.mp3"),
                out int index));
        Assert.Equal(-1, index);
    }

    private static TrackModel Track(string title, string fileName)
        => new()
        {
            Title = title,
            FilePath = Path.Combine(Path.GetTempPath(), fileName)
        };
}
