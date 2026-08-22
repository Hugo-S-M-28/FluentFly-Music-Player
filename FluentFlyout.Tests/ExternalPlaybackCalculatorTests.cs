using System;
using FluentFlyoutWPF.Models.PagesModels;
using Xunit;

namespace FluentFlyout.Tests;

public class ExternalPlaybackCalculatorTests
{
    [Fact]
    public void CalculateDuration_WithValidEndTime_ReturnsDifference()
    {
        var startTime = TimeSpan.FromSeconds(10);
        var endTime = TimeSpan.FromMinutes(5);
        var maxSeekTime = TimeSpan.Zero;

        var duration = ExternalHomePageModel.CalculateDuration(startTime, endTime, maxSeekTime);

        Assert.Equal(TimeSpan.FromSeconds(290), duration);
    }

    [Fact]
    public void CalculateDuration_WithZeroEndTime_FallsBackToMaxSeekTime()
    {
        var startTime = TimeSpan.Zero;
        var endTime = TimeSpan.Zero;
        var maxSeekTime = TimeSpan.FromMinutes(14.5);

        var duration = ExternalHomePageModel.CalculateDuration(startTime, endTime, maxSeekTime);

        Assert.Equal(TimeSpan.FromMinutes(14.5), duration);
    }

    [Fact]
    public void CalculatePosition_WhenPlaying_InterpolatesElapsedDelta()
    {
        var startTime = TimeSpan.Zero;
        var endTime = TimeSpan.FromMinutes(14) + TimeSpan.FromSeconds(37); // 14:37 (YouTube video)
        var maxSeekTime = TimeSpan.Zero;
        var initialPosition = TimeSpan.FromSeconds(16); // 00:16
        var lastUpdated = new DateTimeOffset(2026, 8, 21, 12, 0, 0, TimeSpan.Zero);
        var now = lastUpdated.AddMinutes(6).AddSeconds(53); // 6m53s elapsed

        var position = ExternalHomePageModel.CalculatePosition(
            initialPosition,
            startTime,
            endTime,
            maxSeekTime,
            lastUpdated,
            isPlaying: true,
            now: now);

        // 16s + 413s = 429s = 7m 09s (07:09)
        Assert.Equal(TimeSpan.FromMinutes(7) + TimeSpan.FromSeconds(9), position);
    }

    [Fact]
    public void CalculatePosition_WhenPaused_DoesNotAddDelta()
    {
        var startTime = TimeSpan.Zero;
        var endTime = TimeSpan.FromMinutes(14) + TimeSpan.FromSeconds(37);
        var maxSeekTime = TimeSpan.Zero;
        var initialPosition = TimeSpan.FromSeconds(16);
        var lastUpdated = new DateTimeOffset(2026, 8, 21, 12, 0, 0, TimeSpan.Zero);
        var now = lastUpdated.AddMinutes(5);

        var position = ExternalHomePageModel.CalculatePosition(
            initialPosition,
            startTime,
            endTime,
            maxSeekTime,
            lastUpdated,
            isPlaying: false,
            now: now);

        Assert.Equal(TimeSpan.FromSeconds(16), position);
    }

    [Fact]
    public void CalculatePosition_ClampsAtDurationMaximum()
    {
        var startTime = TimeSpan.Zero;
        var endTime = TimeSpan.FromMinutes(5);
        var maxSeekTime = TimeSpan.Zero;
        var initialPosition = TimeSpan.FromMinutes(4);
        var lastUpdated = new DateTimeOffset(2026, 8, 21, 12, 0, 0, TimeSpan.Zero);
        var now = lastUpdated.AddMinutes(3); // 4m + 3m = 7m > 5m

        var position = ExternalHomePageModel.CalculatePosition(
            initialPosition,
            startTime,
            endTime,
            maxSeekTime,
            lastUpdated,
            isPlaying: true,
            now: now);

        Assert.Equal(TimeSpan.FromMinutes(5), position);
    }

    [Fact]
    public void CalculatePosition_ClampsNegativeValuesToZero()
    {
        var startTime = TimeSpan.FromSeconds(30);
        var endTime = TimeSpan.FromMinutes(5);
        var maxSeekTime = TimeSpan.Zero;
        var initialPosition = TimeSpan.FromSeconds(10); // Less than startTime
        var lastUpdated = DateTimeOffset.MinValue;

        var position = ExternalHomePageModel.CalculatePosition(
            initialPosition,
            startTime,
            endTime,
            maxSeekTime,
            lastUpdated,
            isPlaying: false,
            now: DateTimeOffset.UtcNow);

        Assert.Equal(TimeSpan.Zero, position);
    }

    [Theory]
    [InlineData(0, 877, "00:00")]
    [InlineData(16, 877, "00:16")]
    [InlineData(429, 877, "07:09")]
    [InlineData(877, 877, "14:37")]
    public void FormatTime_UnderOneHour_FormatsMinutesAndSeconds(
        double seconds,
        double totalSeconds,
        string expected)
    {
        var time = TimeSpan.FromSeconds(seconds);
        var total = TimeSpan.FromSeconds(totalSeconds);

        var result = ExternalHomePageModel.FormatTime(time, total);

        Assert.Equal(expected, result);
    }

    [Theory]
    [InlineData(429, 4500, "00:07:09")]
    [InlineData(3665, 4500, "01:01:05")]
    [InlineData(4500, 4500, "01:15:00")]
    public void FormatTime_OverOneHour_FormatsHoursMinutesAndSeconds(
        double seconds,
        double totalSeconds,
        string expected)
    {
        var time = TimeSpan.FromSeconds(seconds);
        var total = TimeSpan.FromSeconds(totalSeconds);

        var result = ExternalHomePageModel.FormatTime(time, total);

        Assert.Equal(expected, result);
    }
}
