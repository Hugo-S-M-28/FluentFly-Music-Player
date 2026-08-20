using System.Windows.Threading;
using FluentFlyoutWPF.Helpers;
using Xunit;

namespace FluentFlyout.Tests;

public class PlaybackTimelineSchedulingTests
{
    [Fact]
    public void PositionTimer_RunsAheadOfAlchemyRendering()
    {
        Assert.True(
            MusicPlayerService.PositionTimerPriority > DispatcherPriority.Render,
            "Playback position and lyric updates must not be starved by CompositionTarget.Rendering.");
    }
}
