using FluentFlyoutWPF.Classes;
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
}
