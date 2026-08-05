using FluentFlyoutWPF.Models.WindowsModels;
using Xunit;

namespace FluentFlyout.Tests;

public class EditTrackWindowModelTests
{
    [Fact]
    public void InsertTimestamp_ReplacesSelectionAndReturnsNewCaretPosition()
    {
        LyricsInsertionResult result = EditTrackWindowModel.InsertTimestamp(
            "alpha beta",
            selectionStart: 6,
            selectionLength: 4,
            position: TimeSpan.FromMinutes(1) + TimeSpan.FromSeconds(2.34));

        Assert.Equal("alpha [01:02.34] ", result.Lyrics);
        Assert.Equal(result.Lyrics.Length, result.CaretIndex);
    }

    [Fact]
    public void TrySynchronizeLyrics_ShiftsEveryTimestampFromFirstDetectedOnset()
    {
        var model = new EditTrackWindowModel();

        bool synchronized = model.TrySynchronizeLyrics(
            "[00:01.00] First\n[00:02.50] Second",
            audioPeakMs: 1500,
            out string lyrics,
            out double offsetMs);

        Assert.True(synchronized);
        Assert.Equal(500, offsetMs);
        Assert.Equal("[00:01.50] First\n[00:03.00] Second", lyrics);
    }

    [Fact]
    public void TrySynchronizeLyrics_WithoutTimestampLeavesLyricsUnchanged()
    {
        var model = new EditTrackWindowModel();

        bool synchronized = model.TrySynchronizeLyrics(
            "Plain lyrics",
            audioPeakMs: 1500,
            out string lyrics,
            out double offsetMs);

        Assert.False(synchronized);
        Assert.Equal("Plain lyrics", lyrics);
        Assert.Equal(0, offsetMs);
    }
}
