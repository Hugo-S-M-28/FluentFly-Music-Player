using FluentFlyoutWPF.Helpers;
using FluentFlyoutWPF.Models;
using Xunit;

namespace FluentFlyout.Tests;

public class LyricsTimelineModelTests
{
    private readonly LyricsTimelineModel _model = new();

    [Fact]
    public void ResolveActiveLine_AdvancesAtEachTimestamp()
    {
        var first = new LyricLine
        {
            Time = TimeSpan.FromSeconds(2),
            Text = "First"
        };
        var second = new LyricLine
        {
            Time = TimeSpan.FromSeconds(7),
            Text = "Second"
        };
        var third = new LyricLine
        {
            Time = TimeSpan.FromSeconds(12),
            Text = "Third"
        };
        LyricLine[] lines = [first, second, third];

        Assert.Null(_model.ResolveActiveLine(lines, TimeSpan.FromSeconds(1.9)));
        Assert.Same(first, _model.ResolveActiveLine(lines, TimeSpan.FromSeconds(2)));
        Assert.Same(second, _model.ResolveActiveLine(lines, TimeSpan.FromSeconds(10)));
        Assert.Same(third, _model.ResolveActiveLine(lines, TimeSpan.FromSeconds(20)));
    }

    [Fact]
    public void ResolveActiveLine_SelectsLastLineWhenTimestampsMatch()
    {
        var first = new LyricLine { Time = TimeSpan.FromSeconds(5), Text = "A" };
        var second = new LyricLine { Time = TimeSpan.FromSeconds(5), Text = "B" };

        var result = _model.ResolveActiveLine(
            [first, second],
            TimeSpan.FromSeconds(5));

        Assert.Same(second, result);
    }

    [Fact]
    public void ResolveActiveLineIndex_ReturnsAccurateIndex()
    {
        var first = new LyricLine { Time = TimeSpan.FromSeconds(2), Text = "First" };
        var second = new LyricLine { Time = TimeSpan.FromSeconds(7), Text = "Second" };
        var third = new LyricLine { Time = TimeSpan.FromSeconds(12), Text = "Third" };
        LyricLine[] lines = [first, second, third];

        Assert.Equal(-1, LyricsTimelineModel.ResolveActiveLineIndex(lines, TimeSpan.FromSeconds(0)));
        Assert.Equal(-1, LyricsTimelineModel.ResolveActiveLineIndex(lines, TimeSpan.FromSeconds(1.99)));
        Assert.Equal(0, LyricsTimelineModel.ResolveActiveLineIndex(lines, TimeSpan.FromSeconds(2.0)));
        Assert.Equal(0, LyricsTimelineModel.ResolveActiveLineIndex(lines, TimeSpan.FromSeconds(6.99)));
        Assert.Equal(1, LyricsTimelineModel.ResolveActiveLineIndex(lines, TimeSpan.FromSeconds(7.0)));
        Assert.Equal(1, LyricsTimelineModel.ResolveActiveLineIndex(lines, TimeSpan.FromSeconds(11.99)));
        Assert.Equal(2, LyricsTimelineModel.ResolveActiveLineIndex(lines, TimeSpan.FromSeconds(12.0)));
        Assert.Equal(2, LyricsTimelineModel.ResolveActiveLineIndex(lines, TimeSpan.FromSeconds(100.0)));
    }

    [Fact]
    public void ResolveActiveLineIndex_EmptyCollection_ReturnsNegativeOne()
    {
        Assert.Equal(-1, LyricsTimelineModel.ResolveActiveLineIndex([], TimeSpan.FromSeconds(5)));
        Assert.Equal(-1, LyricsTimelineModel.ResolveActiveLineIndex(null!, TimeSpan.FromSeconds(5)));
    }

    [Fact]
    public void ResolveActiveWordIndex_AccurateAndConsistentWithPresenter()
    {
        var word1 = new FluentFlyoutWPF.Services.LyricWord(TimeSpan.FromSeconds(1), "Hello");
        var word2 = new FluentFlyoutWPF.Services.LyricWord(TimeSpan.FromSeconds(3), "World");
        var word3 = new FluentFlyoutWPF.Services.LyricWord(TimeSpan.FromSeconds(5), "!");
        FluentFlyoutWPF.Services.LyricWord[] words = [word1, word2, word3];

        Assert.Equal(-1, LyricsTimelineModel.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(0.5)));
        Assert.Equal(0, LyricsTimelineModel.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(1.0)));
        Assert.Equal(0, LyricsTimelineModel.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(2.9)));
        Assert.Equal(1, LyricsTimelineModel.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(3.0)));
        Assert.Equal(2, LyricsTimelineModel.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(5.0)));
        Assert.Equal(2, LyricsTimelineModel.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(10.0)));

        Assert.Equal(-1, LyricsTimelineModel.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(3.0), isLineActive: false));
        Assert.Equal(-1, LyricsTimelineModel.ResolveActiveWordIndex([], TimeSpan.FromSeconds(3.0)));
        Assert.Equal(-1, LyricsTimelineModel.ResolveActiveWordIndex(null, TimeSpan.FromSeconds(3.0)));

        // Verify presenter delegates identically
        Assert.Equal(1, FluentFlyoutWPF.Helpers.Lyrics.LyricsWordsPresenter.ResolveActiveWordIndex(words, TimeSpan.FromSeconds(3.5), true));
    }
}
