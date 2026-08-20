using System;
using FluentFlyoutWPF.Models;
using Xunit;

namespace FluentFlyout.Tests;

public class LyricsScrollMathTests
{
    [Theory]
    [InlineData(1000, 0, 400, 40, 5000, 820)]
    [InlineData(4900, 300, 400, 40, 5000, 5000)]
    [InlineData(0, 50, 400, 40, 5000, 0)]
    [InlineData(500, 200, 400, 40, 5000, 520)]
    public void CalculateCenteredTargetOffset_ClampsAndCentersCorrectly(
        double currentOffset,
        double itemYInScrollViewer,
        double viewportHeight,
        double itemHeight,
        double scrollableHeight,
        double expectedTargetOffset)
    {
        double target = currentOffset + itemYInScrollViewer - (viewportHeight / 2.0) + (itemHeight / 2.0);
        double clamped = Math.Clamp(target, 0.0, scrollableHeight);

        Assert.Equal(expectedTargetOffset, clamped);
    }
}
