using FluentFlyoutWPF.Services;
using System;
using System.Threading.Tasks;
using Xunit;

namespace FluentFlyout.Tests;

public class UpdateCheckerTests
{
    [Fact]
    public async Task CheckForUpdatesAsync_CompletesImmediately_WithoutNetworkRequest()
    {
        // Act
        var task = UpdateChecker.CheckForUpdatesAsync("v1.5.0");

        // Assert - Debería completarse de forma inmediata y síncrona mediante Task.FromResult
        Assert.True(task.IsCompletedSuccessfully);

        var result = await task;
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.False(result.IsUpdateAvailable);
        Assert.Empty(result.NewestVersion);
        Assert.Empty(result.UpdateUrl);
        Assert.True(result.CheckedAt <= DateTime.Now);
    }

    [Theory]
    [InlineData("v1.0.0")]
    [InlineData("debug")]
    [InlineData("")]
    [InlineData(null)]
    public async Task CheckForUpdatesAsync_HandlesVariousVersionStringsGracefully(string? version)
    {
        // Act
        var result = await UpdateChecker.CheckForUpdatesAsync(version!);

        // Assert
        Assert.NotNull(result);
        Assert.False(result.Success);
        Assert.False(result.IsUpdateAvailable);
    }
}
