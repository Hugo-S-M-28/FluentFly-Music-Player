using System.Diagnostics;
using FluentFlyoutWPF.Classes.Utils;
using Xunit;

namespace FluentFlyout.Tests;

public class CancellationDelayTests
{
    [Fact]
    public async Task WaitAsync_CompletesNormallyWithoutCancellation()
    {
        Assert.True(await CancellationDelay.WaitAsync(1, CancellationToken.None));
    }

    [Fact]
    public async Task WaitAsync_PreCanceledToken_ReturnsFalseWithoutThrowing()
    {
        using var cts = new CancellationTokenSource();
        cts.Cancel();

        Assert.False(await CancellationDelay.WaitAsync(1000, cts.Token));
    }

    [Fact]
    public async Task WaitAsync_CancelPendingDelay_ReturnsPromptlyWithoutThrowing()
    {
        using var cts = new CancellationTokenSource();
        var stopwatch = Stopwatch.StartNew();
        Task<bool> wait = CancellationDelay.WaitAsync(5000, cts.Token);

        cts.Cancel();

        Assert.False(await wait);
        Assert.True(stopwatch.Elapsed < TimeSpan.FromSeconds(1));
    }
}
