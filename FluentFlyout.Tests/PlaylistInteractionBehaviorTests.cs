using FluentFlyoutWPF.Behaviors;
using Xunit;

namespace FluentFlyout.Tests;

public sealed class PlaylistInteractionBehaviorTests
{
    [Fact]
    public void AutoScrollDelta_IsZeroInTheCenterAndDirectionalAtViewportEdges()
    {
        const double viewportHeight = 400;

        Assert.Equal(0, PlaylistInteractionBehavior.CalculateAutoScrollDelta(200, viewportHeight));
        Assert.True(PlaylistInteractionBehavior.CalculateAutoScrollDelta(20, viewportHeight) < 0);
        Assert.True(PlaylistInteractionBehavior.CalculateAutoScrollDelta(380, viewportHeight) > 0);
    }

    [Fact]
    public void AutoScrollDelta_AcceleratesTowardTheEdge()
    {
        const double viewportHeight = 400;

        double nearTop = Math.Abs(PlaylistInteractionBehavior.CalculateAutoScrollDelta(45, viewportHeight));
        double atTop = Math.Abs(PlaylistInteractionBehavior.CalculateAutoScrollDelta(0, viewportHeight));
        double nearBottom = PlaylistInteractionBehavior.CalculateAutoScrollDelta(355, viewportHeight);
        double atBottom = PlaylistInteractionBehavior.CalculateAutoScrollDelta(400, viewportHeight);

        Assert.True(atTop > nearTop);
        Assert.True(atBottom > nearBottom);
    }

    [Theory]
    [InlineData(5, -24, 500, 0)]
    [InlineData(490, 24, 500, 500)]
    [InlineData(200, 12, 500, 212)]
    public void AutoScrollOffset_ClampsToTheEntireScrollableRange(
        double currentOffset,
        double delta,
        double maximumOffset,
        double expected)
    {
        Assert.Equal(
            expected,
            PlaylistInteractionBehavior.CalculateNextAutoScrollOffset(
                currentOffset,
                delta,
                maximumOffset));
    }
}
